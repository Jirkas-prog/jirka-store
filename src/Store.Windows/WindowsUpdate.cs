using System.Diagnostics;
using System.Reflection;

namespace Jirka.Store.Desktop;

// The old process remains alive until the new window is ready. No command line
// accepts a download URL, executable path, target directory or process to stop.
internal static class WindowsUpdate
{
    internal static string Version => Assembly.GetExecutingAssembly().GetName().Version!.ToString(3);
    static string RunningFile => Environment.ProcessPath ?? throw new IOException("Neznámá cesta aplikace.");
    static string Staging(string nonce) => Path.Combine(Path.GetDirectoryName(RunningFile)!, ".jirka-store-" + nonce);
    static string Channel(string nonce) => @"Local\JirkaStore-" + nonce;
    static string Backup(string nonce) => Path.Combine(Staging(nonce),"previous.exe");

    internal static async Task InstallAsync(string version, Action<string> progress, CancellationToken ct)
    {
        if (!CatalogIO.IsNewer(version,Version)) throw new InvalidOperationException("Verze už není novější.");
        string nonce=Guid.NewGuid().ToString("N");
        string dir=Staging(nonce);
        if (Directory.Exists(dir)) throw new IOException("Dočasná složka už existuje.");
        Directory.CreateDirectory(dir);
        try
        {
            string package=await StoreRelease.DownloadAsync(version,dir,progress,ct);
            ct.ThrowIfCancellationRequested();
            progress("Spouštím novou verzi…");
            await ActivateAsync(nonce,package,version,ct);
        }
        finally
        {
            // Never remove a recovery copy, even if restoring it failed.
            TryDelete(Path.Combine(dir,"JirkaStore.exe"));
            RemoveEmpty(dir);
        }
    }

    internal static async Task ActivateAsync(string nonce,string package,string version,CancellationToken ct)
    {
        string target=RunningFile, backup=Backup(nonce);
        if (!Guid.TryParseExact(nonce,"N",out _) || package!=Path.Combine(Staging(nonce),"JirkaStore.exe")
            || !CatalogIO.IsNewer(version,Version) || !target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)
            || FileVersionInfo.GetVersionInfo(package).ProductVersion!=version
            || FileVersionInfo.GetVersionInfo(target).ProductVersion!=Version
            || File.GetAttributes(package).HasFlag(FileAttributes.ReparsePoint)
            || File.GetAttributes(target).HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException("Stažená verze nebo umístění aplikace neodpovídá očekávání.");
        using var ready=new EventWaitHandle(false,EventResetMode.AutoReset,Channel(nonce),out var created);
        using var accept=new EventWaitHandle(false,EventResetMode.AutoReset,Channel(nonce)+"-accept",out var createdAck);
        if (!created || !createdAck) throw new IOException("Aktualizace už probíhá.");
        string mutex=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(target.ToUpperInvariant())));
        using var gate=new EventWaitHandle(false,EventResetMode.ManualReset,Channel(mutex)+"-busy",out var single);
        if (!single || FileVersionInfo.GetVersionInfo(target).ProductVersion!=Version)
            throw new IOException("Store už aktualizuje jiné okno.");
        ct.ThrowIfCancellationRequested();
        try { File.Replace(package,target,backup); }
        catch
        {
            if (!File.Exists(target) && File.Exists(backup)) File.Move(backup,target);
            throw;
        }
        try
        {
            var start=new ProcessStartInfo(target) { UseShellExecute=false, WorkingDirectory=Path.GetDirectoryName(target)! };
            start.ArgumentList.Add("--after-update");
            start.ArgumentList.Add(nonce);
            start.ArgumentList.Add(version);
            using var child=Process.Start(start) ?? throw new IOException("Novou verzi nelze spustit.");
            var timeout=Stopwatch.StartNew();
            while (!ready.WaitOne(0))
            {
                if (child.HasExited || timeout.Elapsed>TimeSpan.FromSeconds(45))
                    throw new IOException("Nová verze nepotvrdila spuštění.");
                await Task.Delay(100,ct);
            }
            ct.ThrowIfCancellationRequested();
            if (child.HasExited || !accept.Set()) throw new IOException("Nová verze se ukončila.");
        }
        catch (Exception error)
        {
            // The previous EXE is still mapped into memory. Move, rather than
            // Replace, can rename it back even when Windows holds the image open.
            string failed=Path.Combine(Staging(nonce),"failed.exe");
            try
            {
                if (File.Exists(target)) File.Move(target,failed);
                File.Move(backup,target);
            }
            catch (Exception rollback)
            {
                throw new IOException($"Obnovení se nezdařilo. Záloha zůstala v {backup}.",rollback);
            }
            TryDelete(failed);
            if (error is OperationCanceledException) throw;
            throw new IOException("Aktualizaci se nepodařilo spustit. Původní verze byla obnovena.",error);
        }
    }

    internal static bool ConfirmStartup(string nonce,string expected)
    {
        if (!Guid.TryParseExact(nonce,"N",out _) || Version!=expected) return false;
        try
        {
            using var ready=EventWaitHandle.OpenExisting(Channel(nonce));
            using var accept=EventWaitHandle.OpenExisting(Channel(nonce)+"-accept");
            ready.Set();
            if (!accept.WaitOne(TimeSpan.FromSeconds(6))) return false;
            _=CleanUpAsync(nonce);
            return true;
        }
        catch (WaitHandleCannotBeOpenedException) { return false; }
    }

    static async Task CleanUpAsync(string nonce)
    {
        string old=Backup(nonce);
        for (int attempt=0;attempt<60;attempt++)
        {
            await Task.Delay(500).ConfigureAwait(false);
            if (!File.Exists(old)) break;
            TryDelete(old);
        }
        RemoveEmpty(Staging(nonce));
    }

    static void TryDelete(string path)
    {
        try { File.Delete(path); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    static void RemoveEmpty(string directory)
    {
        try { Directory.Delete(directory,false); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
