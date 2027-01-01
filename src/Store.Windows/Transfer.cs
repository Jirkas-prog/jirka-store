using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    sealed record Transfer(Entry Entry, int Index, int Count, string Stage, long Received=0, long Total=0)
    {
        public int? Percent => Total>0 ? (int)Math.Clamp(100L*Received/Total,0,100) : null;
        public string Caption => Received==0 ? Stage :
            T("Stahuji ", "Downloading ")+$"{Received/1000000d:F1} MB"+
            (Total>0 ? $" / {Total/1000000d:F1} MB" : "");
        public string Status => (Count>1 ? $"{Index}/{Count}   " : "")+Entry.App.DisplayName+"   ·   "+Caption;
    }

    // Only the latest sample is needed when the UI repaints. No timer runs while browsing.
    sealed class Reporter(StoreWindow window, Entry entry, int index=1, int count=1)
    {
        public void Stage(string text) => window.Report(new Transfer(entry,index,count,text));
        public void Download(long received,long total) =>
            window.Report(new Transfer(entry,index,count,"",received,total));
    }

    void Report(Transfer sample) => Interlocked.Exchange(ref progress,sample);

    void FlushProgress()
    {
        if (Interlocked.Exchange(ref progress,null) is not { } latest) return;
        activeTransfer=latest;
        Message(latest.Status);
    }

    void RefreshQueueStatus()
    {
        var running = queue.Where(j => j.Work != null).Select(j =>
            j.Entry.App.DisplayName + " · " + JobCaption(j, false));
        Message(string.Join("     /     ", running));
    }

    static string JobCaption(PackageJob j, bool compact)
    {
        if (j.Work == null) return T("Čeká na stažení…", "Waiting to download…");
        if (j.Stop.IsCancellationRequested) return T("Ruším…", "Canceling…");
        if (j.Applying) return j.Sample.Stage;
        if (j.Ready.Task.IsCompleted) return T("Čeká na instalaci…", "Waiting to install…");
        var sample = j.Sample;
        if (sample.Received == 0) return sample.Stage;
        static string Mb(long bytes) => bytes < 1_000_000 ? $"{bytes/1e6:0.0}" : $"{bytes/1e6:0}";
        string verb = j.Paused ? T("Pozastaveno", "Paused") : compact ? "" : T("Stahuji", "Downloading");
        string size = Mb(sample.Received) + " MB";
        if (sample.Percent is int percent)
            size += (compact ? " / " : T(" z ", " of ")) + Mb(sample.Total) + " MB · " + percent + " %";
        return compact && j.Paused ? verb + " · " + (sample.Percent?.ToString() is string p ? p + " %" : size)
            : (verb + " " + size).TrimStart();
    }

    void DrawJob(PackageJob job, Rectangle bounds)
    {
        string id = job.Entry.App.Id;
        var color = Brand(job.Entry);
        int right = bounds.Right;
        void Control(string key, string label, string glyph, Action action)
        {
            var r = new Rectangle(right-36, bounds.Y+1, 36, 36);
            bool hot = Hotspot(key+"-"+id, label+" · "+job.Entry.App.DisplayName, r, action);
            Box(r,hot?Wash:Panel,0,hot?color:Edge);
            Glyph(glyph,r,15,hot?color:Ink);
            right -= 44;
        }
        if (!job.Applying && !job.Stop.IsCancellationRequested)
            Control("drop",T("Zrušit","Cancel"),"\uE711",()=>CancelJob(job));
        if (job.MayPause)
            Control("pause",job.Paused?T("Pokračovat","Resume"):T("Pozastavit","Pause"),
                job.Paused?"\uE768":"\uE769",()=>{ if (queue.Contains(job)) job.Toggle(); Invalidate(); });
        int span = right-bounds.Left;
        Label(JobCaption(job, span < 258), new(bounds.X,bounds.Y,span,24),13,Ink,true);
        int top = bounds.Bottom - 5;
        Box(new(bounds.Left,top,span,4),Edge);
        if (job.Sample.Percent is int percent)
        {
            if (percent > 0) Box(new(bounds.Left,top,Math.Max(1,span*percent/100),4),color);
        }
        else
        {
            int length = span*3/10;
            double offset = SystemInformation.IsMenuAnimationEnabled ?
                (1 - Math.Cos(Environment.TickCount64 * Math.PI / 1100)) / 2 : 0.5;
            Box(new(bounds.Left+(int)((span-length)*offset),top,length,4),color);
        }
    }

    bool DrawTransfer(Entry e,Rectangle bounds)
    {
        if (queue.Find(j => j.Entry.App.Id == e.App.Id) is { } job)
        {
            DrawJob(job,bounds);
            return true;
        }
        if (activeTransfer is not { } item || e.App.Id!=item.Entry.App.Id) return false;
        Box(bounds,Hot,0,Edge);
        int right=12;
        if (item.Percent is int percent)
        {
            right=68;
            Label(percent+" %",new(bounds.Right-right,bounds.Y,right-10,bounds.Height),14,Accent,true,StringAlignment.Far);
            Box(new(bounds.X,bounds.Bottom-3,bounds.Width*percent/100,3),Accent);
        }
        else
        {
            right=38;
            Glyph("\uE895",new(bounds.Right-right,bounds.Y,32,bounds.Height),16,Accent);
        }
        Label(item.Caption,new(bounds.X+10,bounds.Y,bounds.Width-right-12,bounds.Height),13,Ink,true);
        return true;
    }
}
