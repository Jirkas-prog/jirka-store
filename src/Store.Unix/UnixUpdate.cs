using System.Buffers.Binary;
using System.ComponentModel;
using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Xml;
using System.Xml.Linq;
using static Jirka.Store.StoreText;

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
        throw new IOException(T("Nelze zjistit umístění běžící aplikace.", "Could not locate the running app.")));

    UnixUpdate(string executable)
    {
        if (OperatingSystem.IsWindows() || (!OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS()))
            throw new PlatformNotSupportedException(T("Aktualizace této platformy není podporována.", "Updates are not supported on this platform."));
        this.executable = executable;
        if (Path.GetFileName(executable) != Name || !File.Exists(executable) || File.GetAttributes(executable).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException(T("Aplikace nebyla spuštěna z přenosné distribuce.", "Start the app from the portable distribution to update it."));
        installed = executable;
        if (OperatingSystem.IsMacOS())
        {
            var suffix = "/" + BundleName + "/" + MacBinary;
            if (!executable.EndsWith(suffix, StringComparison.Ordinal) || executable.Contains("/AppTranslocation/", StringComparison.Ordinal))
                throw new IOException(T("Přesuňte původní Jirka Store.app do zapisovatelné složky aplikací a spusťte ji odtud.", "Move the original Jirka Store.app to an Applications folder you can write to and launch it there."));
            installed = executable[..^(MacBinary.Length + 1)];
            CheckMacLayout(installed, Version);
        }
        var parent = Path.GetDirectoryName(installed)!;
        if (File.GetAttributes(parent).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException(T("Aktualizaci nelze provést přes symbolický odkaz.", "Cannot update through a symbolic link."));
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
            throw new InvalidDataException(T("Stažený archiv neleží v dočasné složce aktualizace.", "The downloaded archive is outside the temporary update folder."));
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
        if (length <= 0 || length > limit) throw new InvalidDataException(T("Neplatná velikost souboru v aktualizaci.", "The update contains a file with an invalid size."));
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = program ? ProgramMode : DataMode;
        await using Stream output = path == null ? Stream.Null : new FileStream(path, options);
        var buffer = new byte[81920];
        long total = 0;
        int n;
        while ((n = await input.ReadAsync(buffer, token)) > 0)
        {
            total += n;
            if (total > length) throw new InvalidDataException(T("Obsah souboru překročil uvedenou velikost.", "A file exceeded its declared size."));
            await output.WriteAsync(buffer.AsMemory(0, n), token);
        }
        if (total != length) throw new InvalidDataException(T("Neúplný soubor v aktualizaci.", "The update contains an incomplete file."));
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
                throw new InvalidDataException(T("Neočekávaná položka v linuxové aktualizaci.", "Unexpected entry in the Linux update."));
            // The executable is self-contained. Leave desktop integration and local customizations intact.
            await CopyEntry(entry.DataStream, program ? target : null, program, entry.Length, limit, token);
        }
        if (remaining.Count != 0) throw new InvalidDataException(T("V aktualizaci chybí část distribuce.", "The update is missing part of the distribution."));
    }

    static async Task UnpackMac(Stream archive, string target, CancellationToken token)
    {
        using var zip = new ZipArchive(archive, ZipArchiveMode.Read, leaveOpen: true);
        const string prefix = BundleName + "/";
        var remaining = new Dictionary<string, int>(MacFiles);
        if (zip.Entries.Count != remaining.Count) throw new InvalidDataException(T("Nesprávný počet souborů aplikace.", "The app contains an unexpected number of files."));
        foreach (var entry in zip.Entries)
        {
            if (!entry.FullName.StartsWith(prefix, StringComparison.Ordinal) ||
                !remaining.Remove(entry.FullName[prefix.Length..], out int limit))
                throw new InvalidDataException(T("Neočekávaná položka v aktualizaci macOS.", "Unexpected entry in the macOS update."));
            var name = entry.FullName[prefix.Length..];
            bool program = name == MacBinary;
            if (((uint)entry.ExternalAttributes >> 16) != (0x8000u | (uint)(program ? ProgramMode : DataMode)))
                throw new InvalidDataException(T("Nepovolený typ souboru v aplikaci macOS.", "The macOS app contains an unsupported file type."));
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
                throw new InvalidDataException(T("Odkaz uvnitř balíčku macOS není povolen.", "Links inside the macOS app bundle are not allowed."));
            foreach (var path in Directory.EnumerateFileSystemEntries(directory))
            {
                var relative = Path.GetRelativePath(bundle, path).Replace(Path.DirectorySeparatorChar, '/');
                if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                    throw new InvalidDataException(T("Balíček macOS obsahuje odkaz.", "The macOS app bundle contains a link."));
                if (Directory.Exists(path) && MacFiles.Keys.Any(name => name.StartsWith(relative + "/", StringComparison.Ordinal)))
                    Walk(path);
                else if (!File.Exists(path) || !expected.Remove(relative))
                    throw new InvalidDataException(T("Balíček macOS obsahuje další soubory. Použijte ruční aktualizaci.", "The macOS app bundle contains extra files. Update the app manually."));
            }
        }
        Walk(bundle);
        if (expected.Count != 0) throw new InvalidDataException(T("Balíček aplikace je neúplný.", "The app bundle is incomplete."));
        using var xml = XmlReader.Create(Path.Combine(bundle, MacPlist), new XmlReaderSettings
            { XmlResolver = null, DtdProcessing = DtdProcessing.Ignore, MaxCharactersInDocument = 65536 });
        var values = XDocument.Load(xml).Root?.Element("dict")?.Elements().ToArray() ?? [];
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i + 1 < values.Length; i += 2)
        {
            if (values[i].Name != "key" || !fields.TryAdd(values[i].Value, values[i + 1].Value))
                throw new InvalidDataException(T("Neplatné údaje macOS.", "The macOS app metadata is invalid."));
        }
        if (values.Length % 2 != 0 || fields.GetValueOrDefault("CFBundleIdentifier") != "cz.jirkas.store" ||
            fields.GetValueOrDefault("CFBundleExecutable") != Name || fields.GetValueOrDefault("CFBundlePackageType") != "APPL" ||
            fields.GetValueOrDefault("CFBundleVersion") != expectedVersion ||
            fields.GetValueOrDefault("CFBundleShortVersionString") != expectedVersion)
            throw new InvalidDataException(T("Identita nebo verze aplikace macOS neodpovídá aktualizaci.", "The macOS app identity or version does not match the update."));
    }

    static async Task CheckSignature(string bundle, CancellationToken token)
    {
        var info = new ProcessStartInfo("/usr/bin/codesign") { UseShellExecute = false };
        info.ArgumentList.Add("--verify"); info.ArgumentList.Add("--strict"); info.ArgumentList.Add(bundle);
        using var check = Process.Start(info) ?? throw new IOException(T("Nelze spustit kontrolu podpisu.", "Could not start signature verification."));
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        try { await check.WaitForExitAsync(timeout.Token); }
        catch { if (!check.HasExited) check.Kill(); throw; }
        if (check.ExitCode != 0) throw new InvalidDataException(T("macOS nepotvrdil podpis aplikace.", "macOS could not verify the app signature."));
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
            throw new InvalidDataException(T("Aktualizace neodpovídá systému nebo procesoru.", "The update does not match this operating system or processor."));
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
        if (result != 0) throw new IOException(T("Systém nedovolil bezpečnou výměnu aplikace.", "The system prevented a safe replacement of the app."),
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
                throw new IOException(T("Automatické obnovení se nezdařilo. Původní verze je uložená v ", "Automatic recovery failed. The original version is stored in ") + candidate,
                    new AggregateException(failure, rollback));
            }
            keepBackup = false;
            throw new IOException(T("Nová verze se nespustila. Původní verze byla obnovena.", "The new version did not start. The original version was restored."), failure);
        }
    }
}
