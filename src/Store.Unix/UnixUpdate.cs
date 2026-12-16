using System.Buffers.Binary;
using System.ComponentModel;
using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Xml;
using System.Xml.Linq;

namespace Jirka.Store.Desktop;

// No update command accepts a target path. The only installation we can replace is
// the running application, and the staging directory is on the same filesystem.
internal sealed partial class UnixUpdate : IDisposable
{
    const string Name = "JirkaStore";
    const string BundleName = "Jirka Store.app";
    const string MacBinary = "Contents/MacOS/JirkaStore";
    const string MacPlist = "Contents/Info.plist";
    const string LinuxBinary = "bin/JirkaStore";
    const int MiB = 1024 * 1024;
    const UnixFileMode PrivateDirectory = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
    const UnixFileMode DataMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;
    const UnixFileMode ProgramMode = DataMode | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
    static readonly Dictionary<string, int> MacFiles = new(StringComparer.Ordinal)
    {
        [MacBinary] = 320 * MiB, [MacPlist] = 64 * 1024,
        ["Contents/_CodeSignature/CodeResources"] = MiB, ["Contents/Resources/JirkaStore.icns"] = 4 * MiB
    };
    static readonly Dictionary<string, int> LinuxFiles = new(StringComparer.Ordinal)
    {
        [LinuxBinary] = 320 * MiB, ["share/applications/cz.jirkas.store.desktop"] = 64 * 1024,
        ["share/icons/hicolor/256x256/apps/cz.jirkas.store.png"] = 4 * MiB
    };
    readonly string executable, installed, candidate, work;
    readonly FileStream lease;
    bool keepBackup;
    public string DownloadDirectory { get; }
    public static string Version => typeof(UnixUpdate).Assembly.GetName().Version!.ToString(3);

    public static UnixUpdate Open() => new(Environment.ProcessPath ??
        throw new IOException("Nelze zjistit umístění běžící aplikace."));

    UnixUpdate(string executable)
    {
        if (OperatingSystem.IsWindows() || (!OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS()))
            throw new PlatformNotSupportedException("Aktualizace této platformy není podporována.");
        this.executable = executable;
        if (Path.GetFileName(executable) != Name || !File.Exists(executable) || File.GetAttributes(executable).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("Aplikace nebyla spuštěna z přenosné distribuce.");
        installed = executable;
        if (OperatingSystem.IsMacOS())
        {
            var suffix = "/" + BundleName + "/" + MacBinary;
            if (!executable.EndsWith(suffix, StringComparison.Ordinal) || executable.Contains("/AppTranslocation/", StringComparison.Ordinal))
                throw new IOException("Přesuňte původní Jirka Store.app do zapisovatelné složky aplikací a spusťte ji odtud.");
            installed = executable[..^(MacBinary.Length + 1)];
            CheckMacLayout(installed, Version);
        }
        var parent = Path.GetDirectoryName(installed)!;
        if (File.GetAttributes(parent).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("Aktualizaci nelze provést přes symbolický odkaz.");
        work = Path.Combine(parent, ".jirka-store-" + Guid.NewGuid().ToString("N"));
        candidate = Path.Combine(work, Path.GetFileName(installed));
        DownloadDirectory = Path.Combine(work, "release");
        lease = new FileStream(Path.Combine(parent, ".jirka-store-update.lock"), FileMode.CreateNew, FileAccess.Write,
            FileShare.None, 1, FileOptions.DeleteOnClose);
        try
        {
            Directory.CreateDirectory(work, PrivateDirectory);
            Directory.CreateDirectory(DownloadDirectory, PrivateDirectory);
        }
        catch { Dispose(); throw; }
    }

    public void Dispose()
    {
        try
        {
            if (!keepBackup && Directory.Exists(work)) Directory.Delete(work, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        finally { lease.Dispose(); }
    }

    public async Task Prepare(string archive, string version, CancellationToken token)
    {
        if (Path.GetDirectoryName(Path.GetFullPath(archive)) != DownloadDirectory ||
            File.GetAttributes(archive).HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException("Stažený archiv neleží v dočasné složce aktualizace.");
        await using var file = File.OpenRead(archive);
        if (OperatingSystem.IsMacOS())
        {
            await UnpackMac(file, candidate, token);
            CheckMacLayout(candidate, version);
            CheckBinary(Path.Combine(candidate, MacBinary), true);
            await CheckSignature(candidate, token);
        }
        else
        {
            await UnpackLinux(file, candidate, token);
            CheckBinary(candidate, false);
        }
    }

    static async Task CopyEntry(Stream input, string? path, bool program, long length, int limit, CancellationToken token)
    {
        if (length <= 0 || length > limit) throw new InvalidDataException("Neplatná velikost souboru v aktualizaci.");
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = program ? ProgramMode : DataMode;
        await using Stream output = path == null ? Stream.Null : new FileStream(path, options);
        var buffer = new byte[81920];
        long total = 0;
        int n;
        while ((n = await input.ReadAsync(buffer, token)) > 0)
        {
            total += n;
            if (total > length) throw new InvalidDataException("Obsah souboru překročil uvedenou velikost.");
            await output.WriteAsync(buffer.AsMemory(0, n), token);
        }
        if (total != length) throw new InvalidDataException("Neúplný soubor v aktualizaci.");
    }

    static async Task UnpackLinux(Stream archive, string target, CancellationToken token)
    {
        using var gzip = new GZipStream(archive, CompressionMode.Decompress, leaveOpen: true);
        using var tar = new TarReader(gzip, leaveOpen: true);
        var remaining = new Dictionary<string, int>(LinuxFiles);
        while (await tar.GetNextEntryAsync(cancellationToken: token) is { } entry)
        {
            bool program = entry.Name == LinuxBinary;
            if (!remaining.Remove(entry.Name, out int limit) || entry.EntryType != TarEntryType.RegularFile ||
                entry.Mode != (program ? ProgramMode : DataMode) || entry.DataStream == null)
                throw new InvalidDataException("Neočekávaná položka v linuxové aktualizaci.");
            // The executable is self-contained. Leave desktop integration and local customizations intact.
            await CopyEntry(entry.DataStream, program ? target : null, program, entry.Length, limit, token);
        }
        if (remaining.Count != 0) throw new InvalidDataException("V aktualizaci chybí část distribuce.");
    }

    static async Task UnpackMac(Stream archive, string target, CancellationToken token)
    {
        using var zip = new ZipArchive(archive, ZipArchiveMode.Read, leaveOpen: true);
        const string prefix = BundleName + "/";
        var remaining = new Dictionary<string, int>(MacFiles);
        if (zip.Entries.Count != remaining.Count) throw new InvalidDataException("Nesprávný počet souborů aplikace.");
        foreach (var entry in zip.Entries)
        {
            if (!entry.FullName.StartsWith(prefix, StringComparison.Ordinal) ||
                !remaining.Remove(entry.FullName[prefix.Length..], out int limit))
                throw new InvalidDataException("Neočekávaná položka v aktualizaci macOS.");
            var name = entry.FullName[prefix.Length..];
            bool program = name == MacBinary;
            if (((uint)entry.ExternalAttributes >> 16) != (0x8000u | (uint)(program ? ProgramMode : DataMode)))
                throw new InvalidDataException("Nepovolený typ souboru v aplikaci macOS.");
            var path = Path.Combine(target, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await using var input = entry.Open();
            await CopyEntry(input, path, program, entry.Length, limit, token);
        }
    }

    static void CheckMacLayout(string bundle, string expectedVersion)
    {
        // Never retire an existing bundle that contains foreign files, links or user documents.
        var expected = new HashSet<string>(MacFiles.Keys, StringComparer.Ordinal);
        void Walk(string directory)
        {
            if (File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException("Odkaz uvnitř balíčku macOS není povolen.");
            foreach (var path in Directory.EnumerateFileSystemEntries(directory))
            {
                var relative = Path.GetRelativePath(bundle, path).Replace(Path.DirectorySeparatorChar, '/');
                if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                    throw new InvalidDataException("Balíček macOS obsahuje odkaz.");
                if (Directory.Exists(path) && MacFiles.Keys.Any(name => name.StartsWith(relative + "/", StringComparison.Ordinal)))
                    Walk(path);
                else if (!File.Exists(path) || !expected.Remove(relative))
                    throw new InvalidDataException("Balíček macOS obsahuje další soubory. Použijte ruční aktualizaci.");
            }
        }
        Walk(bundle);
        if (expected.Count != 0) throw new InvalidDataException("Balíček aplikace je neúplný.");
        using var xml = XmlReader.Create(Path.Combine(bundle, MacPlist), new XmlReaderSettings
            { XmlResolver = null, DtdProcessing = DtdProcessing.Ignore, MaxCharactersInDocument = 65536 });
        var values = XDocument.Load(xml).Root?.Element("dict")?.Elements().ToArray() ?? [];
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i + 1 < values.Length; i += 2)
        {
            if (values[i].Name != "key" || !fields.TryAdd(values[i].Value, values[i + 1].Value))
                throw new InvalidDataException("Neplatné údaje macOS.");
        }
        if (values.Length % 2 != 0 || fields.GetValueOrDefault("CFBundleIdentifier") != "cz.jirkas.store" ||
            fields.GetValueOrDefault("CFBundleExecutable") != Name || fields.GetValueOrDefault("CFBundlePackageType") != "APPL" ||
            fields.GetValueOrDefault("CFBundleVersion") != expectedVersion ||
            fields.GetValueOrDefault("CFBundleShortVersionString") != expectedVersion)
            throw new InvalidDataException("Identita nebo verze aplikace macOS neodpovídá aktualizaci.");
    }

    static async Task CheckSignature(string bundle, CancellationToken token)
    {
        var info = new ProcessStartInfo("/usr/bin/codesign") { UseShellExecute = false };
        info.ArgumentList.Add("--verify"); info.ArgumentList.Add("--strict"); info.ArgumentList.Add(bundle);
        using var check = Process.Start(info) ?? throw new IOException("Nelze spustit kontrolu podpisu.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        try { await check.WaitForExitAsync(timeout.Token); }
        catch { if (!check.HasExited) check.Kill(); throw; }
        if (check.ExitCode != 0) throw new InvalidDataException("macOS nepotvrdil podpis aplikace.");
    }

    static void CheckBinary(string path, bool mac)
    {
        Span<byte> header = stackalloc byte[20];
        using var stream = File.OpenRead(path);
        stream.ReadExactly(header);
        bool arm = RuntimeInformation.ProcessArchitecture == Architecture.Arm64;
        bool valid = mac
            ? BinaryPrimitives.ReadUInt32LittleEndian(header) == 0xfeedfacf &&
              BinaryPrimitives.ReadUInt32LittleEndian(header[4..]) == (arm ? 0x0100000c : 0x01000007) &&
              BinaryPrimitives.ReadUInt32LittleEndian(header[12..]) == 2
            : header[..6].SequenceEqual("\u007fELF\u0002\u0001"u8) &&
              BinaryPrimitives.ReadUInt16LittleEndian(header[18..]) == (arm ? 183 : 62);
        if (!valid || RuntimeInformation.ProcessArchitecture is not (Architecture.X64 or Architecture.Arm64))
            throw new InvalidDataException("Aktualizace neodpovídá systému nebo procesoru.");
    }

    [DllImport("libc", EntryPoint = "renameat2", SetLastError = true)]
    static extern int ExchangeLinux(int oldFd, string oldPath, int newFd, string newPath, uint flags);

    [DllImport("/usr/lib/libSystem.B.dylib", EntryPoint = "renamex_np", SetLastError = true)]
    static extern int ExchangeMac(string oldPath, string newPath, uint flags);

    void Exchange()
    {
        // RENAME_EXCHANGE (Linux) and RENAME_SWAP (macOS) both use flag 2.
        int result = OperatingSystem.IsMacOS() ? ExchangeMac(installed, candidate, 2)
            : ExchangeLinux(-100, installed, -100, candidate, 2);
        if (result != 0) throw new IOException("Systém nedovolil bezpečnou výměnu aplikace.",
            new Win32Exception(Marshal.GetLastPInvokeError()));
    }

    public async Task Activate(string version, bool verify = false)
    {
        Exchange();
        keepBackup = true;
        try
        {
            await Restart.StartAndConfirm(executable, version, verify ? Path.Combine(work, "check-" + Guid.NewGuid().ToString("N")) : null);
            keepBackup = false;
        }
        catch (Exception failure)
        {
            try { Exchange(); }
            catch (Exception rollback)
            {
                throw new IOException("Automatické obnovení se nezdařilo. Původní verze je uložená v " + candidate,
                    new AggregateException(failure, rollback));
            }
            keepBackup = false;
            throw new IOException("Nová verze se nespustila. Původní verze byla obnovena.", failure);
        }
    }
}
