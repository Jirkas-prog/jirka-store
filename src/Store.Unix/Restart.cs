using System.Diagnostics;
using System.Security.Cryptography;
using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

// The child never receives an install path, executable path or command from the environment.
// Its inherited standard streams carry only the nonce and an acknowledgement of the running version.
internal static class Restart
{
    const string Variable = "JIRKA_STORE_RESTART_NONCE";
    static readonly TimeSpan Deadline = TimeSpan.FromSeconds(45);

    internal static async Task StartAndConfirm(string executable, string version, string? verificationDirectory)
    {
        string nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        var info = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardInput = true,
            WorkingDirectory = Path.GetDirectoryName(executable)!
        };
        info.Environment[Variable] = nonce;
        if (verificationDirectory != null)
        {
            info.ArgumentList.Add("--verify-ui");
            info.ArgumentList.Add(verificationDirectory);
        }
        using var child = Process.Start(info) ?? throw new IOException(T("Spuštění aktualizace se nezdařilo.", "Could not start the updated app."));
        using var deadline = new CancellationTokenSource(Deadline);
        try
        {
            string? ready = await child.StandardOutput.ReadLineAsync(deadline.Token);
            if (ready != nonce + " " + version || child.HasExited)
                throw new InvalidDataException(T("Spuštěná aplikace nepotvrdila očekávanou verzi.", "The app did not confirm the expected version."));
            await child.StandardInput.WriteLineAsync(nonce);
            await child.StandardInput.FlushAsync();
            if (await child.StandardOutput.ReadLineAsync(deadline.Token) != "OK " + nonce)
                throw new IOException(T("Spuštění nové verze nebylo dokončeno.", "The new version did not finish starting."));
            if (verificationDirectory != null)
            {
                await child.WaitForExitAsync(deadline.Token);
                if (child.ExitCode != 0) throw new IOException(T("Testovací instance neskončila správně.", "The test instance did not exit successfully."));
            }
        }
        catch
        {
            // Only our own unconfirmed child may be stopped. Never accept a process ID as input.
            if (!child.HasExited)
            {
                try { child.Kill(); await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5)); }
                catch (InvalidOperationException) { }
            }
            throw;
        }
    }

    internal static string? TakeNonce()
    {
        var nonce = Environment.GetEnvironmentVariable(Variable);
        Environment.SetEnvironmentVariable(Variable, null);
        return nonce is { Length: 48 } && nonce.All(Uri.IsHexDigit) &&
            Console.IsInputRedirected && Console.IsOutputRedirected ? nonce : null;
    }

    internal static async Task<bool> NotifyReady(string nonce)
    {
        try
        {
            using var input = new StreamReader(Console.OpenStandardInput());
            using var output = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
            await output.WriteLineAsync(nonce + " " + UnixUpdate.Version);
            if (await input.ReadLineAsync().WaitAsync(Deadline) != nonce) return false;
            await output.WriteLineAsync("OK " + nonce);
            return true;
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or ObjectDisposedException) { return false; }
    }
}
