namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    // One session-only bookmark per section. Never write search terms to desktop.json.
    sealed record Position(string AppId, int RowTop, int Scroll, string Focus);
    sealed record Section(string Query, string PackageType, Position Place);
    readonly Dictionary<string,Section> sections = [];
    Position? pendingPosition;
    bool restoring;

    Position CapturePosition(string? preferred=null)
    {
        if (pendingPosition!=null) return pendingPosition;
        int scroll=pendingScroll>=0 ? pendingScroll : offset;
        int cols=Math.Max(1,columns);
        int first=scroll/Row*cols;
        var index=results.FindIndex(e=>preferred!=null ? e.App.Id==preferred : "card-"+e.App.Id==focusId);
        if (index<0 || index/cols*Row+CardHeight<=scroll) index=first;
        string id=index<results.Count ? results[index].App.Id : "";
        return new(id,index/cols*Row-scroll,scroll,focusId);
    }

    void RememberSection(string? preferred=null)
    {
        if (!settings && selected=="")
            sections[tab]=new(search.Text,packageType,CapturePosition(preferred));
    }

    void Navigate(string target, bool clear=false)
    {
        Dismiss();
        RememberSection();
        if (clear) sections.Remove(target);
        var saved=sections.GetValueOrDefault(target);
        tab=target;
        selected="";
        zoomImage=false;
        ActiveControl=null;
        packageType=saved?.PackageType??"";
        restoring=true;
        try { search.Text=saved?.Query??""; }
        finally { restoring=false; }
        ResetScroll();
        pendingPosition=saved?.Place;
        focusId=pendingPosition?.Focus??"";
        UpdateResults();
    }

    void PrepareGrid(int newColumns)
    {
        if (columns>0 && columns!=newColumns && pendingScroll<0)
            pendingPosition??=CapturePosition();
        columns=newColumns;
        if (pendingPosition is not { } prior) return;
        int index=results.FindIndex(e=>e.App.Id==prior.AppId);
        int maxTop=Math.Max(0,height-Bar-Footer-Filters-Row);
        int rowTop=Math.Clamp(prior.RowTop,-CardHeight+1,maxTop);
        pendingScroll=index<0 ? prior.Scroll : Math.Max(0,index/columns*Row-rowTop);
        pendingPosition=null;
    }

    void ForgetSections()
    {
        sections.Clear();
        selectedUpdates=null;
        restoring=true;
        try { search.Clear(); }
        finally { restoring=false; }
        FilterType("");
    }
}
