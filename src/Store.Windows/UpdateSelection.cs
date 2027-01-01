using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    // Null represents the initial "all matching apps" mode. After a manual choice,
    // a different package version must not silently join the user's batch.
    HashSet<Entry>? selectedUpdates;
    Entry[] VisibleUpdates() => results.Where(e=>e.Update).ToArray();
    bool Included(Entry e) => selectedUpdates?.Contains(e) ?? true;

    void RefreshSelection()
    {
        if (selectedUpdates==null) return;
        if (!updates.Any(e=>e.Update)) selectedUpdates=null;
        else selectedUpdates.IntersectWith(updates.Where(e=>e.Update));
    }

    void SelectVisible(bool include)
    {
        selectedUpdates??=updates.Where(e=>e.Update).ToHashSet();
        if (include) selectedUpdates.UnionWith(VisibleUpdates());
        else selectedUpdates.ExceptWith(VisibleUpdates());
        Invalidate();
    }

    void ToggleUpdate(Entry entry)
    {
        if (Busy || !entry.Update || !results.Contains(entry)) return;
        selectedUpdates??=updates.Where(e=>e.Update).ToHashSet();
        if (!selectedUpdates.Remove(entry)) selectedUpdates.Add(entry);
        Invalidate();
    }

    void SelectionBox(string id,string name,Rectangle hit,bool? tick,Action toggle)
    {
        var state=tick switch { true=>CheckState.Checked,false=>CheckState.Unchecked,null=>CheckState.Indeterminate };
        bool hot=!Busy && Hotspot(id,name,hit,toggle,state);
        var r=new Rectangle(hit.X+7,hit.Y+(hit.Height-18)/2,18,18);
        var color=Busy ? Muted : ActionColor;
        Box(r,tick==false ? hot?Wash:Panel : color,3,tick==false ? hot?Accent:Muted : color);
        if(tick==true) Glyph("\uE73E",r,12,Color.White);
        if(tick==null) Rule(Color.White,r.X+4,r.Y+9,r.Right-4,r.Y+9,2);
    }

    void DrawBatch(int x,int y,int right)
    {
        Label(T("Aktualizace","Updates"),new(x,y,120,34),17,Ink,true);
        Rule(Line,x+128,y+8,x+128,y+26);
        var visible=VisibleUpdates();
        if(visible.Length==0)
        {
            Label(T("Aplikace","Apps")+" · "+results.Count,new(x+144,y,140,34),14,Muted);
            return;
        }
        var batch=visible.Where(Included).ToArray();
        bool all=batch.Length==visible.Length;
        bool? tick=all ? true : batch.Length==0 ? false : null;
        string label=all ? T("Zrušit výběr","Clear selection") : T("Vybrat vše","Select all");
        var toggle=new Rectangle(x+139,y,Math.Min(208,right-x-574),34);
        SelectionBox("select-results",label+" · "+batch.Length+"/"+visible.Length,toggle,tick,()=>SelectVisible(!all));
        string count=T($"Vybráno  {batch.Length} / {visible.Length}",$"{batch.Length} of {visible.Length} selected");
        Label(count,new(toggle.X+34,y,toggle.Width-34,34),14,Ink);
        string caption=all && searchText=="" ? T("Aktualizovat vše","Update all") : T("Aktualizovat výběr","Update selected");
        Button("update-all",caption+" ("+batch.Length+")",new(right-431,y,202,34),()=>Install(batch),
            primary:batch.Length>0,enabled:!Busy && batch.Length>0);
    }
}
