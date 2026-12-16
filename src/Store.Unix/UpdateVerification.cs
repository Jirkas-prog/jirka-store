using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;

namespace Jirka.Store.Desktop;

internal sealed partial class UnixUpdate
{
    // Tests construct all input locally. No catalog, URL, caller-selected binary or installed file is executed.
    internal static async Task VerifyInIsolation(Action<bool, string> check)
    {
        if (Program.CheckDirectory == null) throw new InvalidOperationException();
        var root = Directory.CreateTempSubdirectory("jirka-store-check-");
        try
        {
            static void Add(TarWriter writer, string name, Stream content)
            {
                var entry = new UstarTarEntry(TarEntryType.RegularFile, name)
                    { Mode = name == LinuxBinary ? ProgramMode : DataMode, DataStream = content };
                writer.WriteEntry(entry);
            }
            var output = Path.Combine(root.FullName, "unexpected");
            using (var buffer = new MemoryStream())
            {
                using (var gzip = new GZipStream(buffer, CompressionLevel.Fastest, true))
                using (var tar = new TarWriter(gzip, TarEntryFormat.Ustar, true))
                using (var data = new MemoryStream([1]))
                    Add(tar, "../unexpected", data);
                buffer.Position = 0;
                bool rejected = false;
                try { await UnpackLinux(buffer, output, default); }
                catch (InvalidDataException) { rejected = true; }
                check(rejected && !File.Exists(output), "Linux odmítne cizí cestu v archivu");
            }
            using (var buffer = new MemoryStream())
            {
                using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
                {
                    foreach (var name in MacFiles.Keys)
                    {
                        var entry = zip.CreateEntry(BundleName + "/" + name);
                        entry.ExternalAttributes = unchecked((int)0xa1ff0000); // Unix symbolic link
                        using var data = entry.Open();
                        data.WriteByte(1);
                    }
                }
                buffer.Position = 0;
                bool rejected = false;
                try { await UnpackMac(buffer, output, default); }
                catch (InvalidDataException) { rejected = true; }
                check(rejected && !Directory.Exists(output), "macOS odmítne symbolické odkazy v balíčku");
            }
            if (!OperatingSystem.IsLinux() || Environment.ProcessPath is not { } running ||
                Path.GetFileName(running) != Name || new FileInfo(running).Length < MiB) return;
            var target = Path.Combine(root.FullName, Name);
            byte[] previous = "previous installation"u8.ToArray();
            await File.WriteAllBytesAsync(target, previous);
            using (var update = new UnixUpdate(target))
            {
                string archive = Path.Combine(update.DownloadDirectory, "test.tar.gz");
                await Task.Run(() =>
                {
                    using var file = File.Create(archive);
                    using var packed = new GZipStream(file, CompressionLevel.NoCompression);
                    using var writer = new TarWriter(packed, TarEntryFormat.Ustar);
                    using var host = File.OpenRead(running);
                    Add(writer, LinuxBinary, host);
                    foreach (var name in LinuxFiles.Keys.Where(n => n != LinuxBinary))
                    {
                        using var data = new MemoryStream([1]);
                        Add(writer, name, data);
                    }
                });
                await update.Prepare(archive, Version, default);
                check(File.GetUnixFileMode(update.candidate).HasFlag(UnixFileMode.UserExecute),
                    "Ověřený linuxový balíček obsahuje spustitelný soubor");
                bool restored = false;
                try { await update.Activate("0.0.0", verify: true); }
                catch (IOException) { restored = true; }
                check(restored && File.ReadAllBytes(target).SequenceEqual(previous) && File.Exists(update.candidate),
                    "Chybné potvrzení nové verze vrátí původní soubor");
                await update.Activate(Version, verify: true);
                await using var oldExe = File.OpenRead(running);
                await using var newExe = File.OpenRead(target);
                check((await SHA256.HashDataAsync(oldExe)).SequenceEqual(await SHA256.HashDataAsync(newExe)) &&
                    File.ReadAllBytes(update.candidate).SequenceEqual(previous),
                    "Atomická výměna a potvrzený restart aplikace v novém procesu");
            }
            check(Directory.EnumerateFileSystemEntries(root.FullName).Single() == target,
                "Po ověřeném restartu se odstraní dočasné soubory");
        }
        finally { root.Delete(true); }
    }
}
