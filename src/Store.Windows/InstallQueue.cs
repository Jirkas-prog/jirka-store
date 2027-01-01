using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    // The form owns the queue. Workers publish immutable progress samples and wait
    // for the UI thread to grant the single installer slot after verification.
    readonly List<PackageJob> queue = [];
    sealed class PackageJob(Entry entry) : IDisposable
    {
        public readonly Entry Entry = entry;
        public readonly CancellationTokenSource Stop = new();
        readonly ManualResetEventSlim resume = new(true);
        public readonly TaskCompletionSource Ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        readonly TaskCompletionSource permit = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<bool>? Work;
        public volatile Transfer Sample = new(entry, 1, 1, T("Připojuji…", "Connecting…"));
        public bool Applying => permit.Task.IsCompleted;
        public bool Paused => !resume.IsSet;
        public bool MayPause => !Applying && !Ready.Task.IsCompleted && Sample.Received > 0 && !Stop.IsCancellationRequested;
        public void Stage(string text) => Sample = new(Entry,1,1,text);
        public void Download(long received, long total)
        {
            Sample = new(Entry,1,1,"",received,total);
            resume.Wait(Stop.Token);
        }
        public void Toggle()
        {
            if (!MayPause) return;
            if (Paused) resume.Set(); else resume.Reset();
        }
        public async Task WaitTurn()
        {
            Ready.TrySetResult();
            await permit.Task.WaitAsync(Stop.Token);
        }
        public void BeginInstall()
        {
            Stage(T("Instaluji…", "Installing…"));
            permit.TrySetResult();
        }
        public void Dispose() { resume.Dispose(); Stop.Dispose(); }
    }

    bool CanAct(Entry e) => e.App.Kind != "draft" &&
        (!Busy || queue.Count != 0 && (e.WindowsApp || e.Portable || !e.Setup && e.App.Kind == "link" && !OwnCard(e)) && !Queued(e));

    bool Queued(Entry e) => queue.Any(j => j.Entry.App.Id == e.App.Id);

    void CancelJob(PackageJob job)
    {
        if (!queue.Contains(job) || job.Applying) return;
        if (job.Work == null)
        {
            queue.Remove(job);
            job.Dispose();
        }
        else job.Stop.Cancel();
        Invalidate();
    }

    void InstallVerified(Entry[] entries)
    {
        var source = library.LoadedSource;
        foreach (var e in entries)
            if (!Queued(e)) queue.Add(new PackageJob(e));
        Invalidate();
        if (Busy) return;
        Run(T("Připravuji instalaci…","Preparing installation…"), ct =>
            DrainQueue(ct, j => InstallPackage(j, source)), true);
    }

    async Task<bool> InstallPackage(PackageJob j, string source)
    {
        var e = j.Entry;
        if (e.WindowsApp)
            return await WindowsPackage.Require(e, source).InstallAsync(e, source, j.Stage, j.Stop.Token,
                () => { }, j.Download, j.WaitTurn);
        await library.Installer.InstallAsync(e.App, source, j.Stage, j.Stop.Token, j.Download, j.WaitTurn);
        return false;
    }

    async Task<string> DrainQueue(CancellationToken ct, Func<PackageJob, Task<bool>> run)
    {
        int done = 0, canceled = 0;
        bool restart = false;
        var errors = new List<string>();
        // Cancel only queued or downloading items on close. A transaction already
        // applying must finish before the form is disposed.
        using var onClose = ct.Register(() =>
        {
            foreach (var j in queue.ToArray()) CancelJob(j);
        });
        while (queue.Count > 0)
        {
            foreach (var job in queue.Where(j => j.Work?.IsCompleted == true).ToArray())
            {
                try { restart |= await job.Work!; done++; }
                catch (OperationCanceledException) when (job.Stop.IsCancellationRequested) { canceled++; }
                catch (Exception ex) { errors.Add(job.Entry.App.DisplayName + " · " + ex.Message); }
                queue.Remove(job);
                job.Dispose();
                if (job.Applying) { library.Reread(); UpdateResults(); }
            }
            if (queue.Count == 0) break;
            var first = queue[0];
            if (!first.Applying && first.Ready.Task.IsCompleted && !first.Stop.IsCancellationRequested)
                first.BeginInstall();
            var download = queue.FirstOrDefault(j => !j.Applying);
            if (download != null && download.Work == null)
                download.Work = Task.Run(() => run(download));
            Invalidate();
            var signals = queue.Where(j => j.Work != null).Select(j => (Task)j.Work!).ToList();
            if (!first.Applying && !first.Stop.IsCancellationRequested) signals.Add(first.Ready.Task);
            await Task.WhenAny(signals);
        }
        string summary = T($"Dokončeno {done}", $"Completed {done}");
        if (canceled > 0) summary += T($"   ·   Zrušeno {canceled}", $"   ·   Canceled {canceled}");
        if (restart) summary += T("   ·   Restartujte Windows.", "   ·   Restart Windows.");
        if (errors.Count != 0) summary += T("   ·   Chyby ", "   ·   Errors ") + errors.Count + "   ·   " + string.Join(" / ", errors);
        return summary;
    }
}
