using System.Drawing.Imaging;
using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal static class Verification
{
    internal static int Run(string folder)
    {
        if (Directory.Exists(folder) || File.Exists(folder)) return 3;
        Directory.CreateDirectory(folder);
        try
        {
            using var form = new StoreWindow(new Library(Path.Combine(folder,"test-profile"), true),true);
            form.CheckLayout(folder);
            File.WriteAllText(Path.Combine(folder,"result.txt"),"OK");
            return 0;
        }
        catch(Exception ex)
        {
            File.WriteAllText(Path.Combine(folder,"result.txt"), ex.ToString());
            return 1;
        }
    }
}

internal sealed partial class StoreWindow
{
    internal void CheckLayout(string folder)
    {
        _=Handle;
        int n=0;
        void Require(bool good, string note) { if (!good) throw new InvalidOperationException(note); n++; }
        void Frame(string name="",int w=1280,int h=820)
        {
            ClientSize=new(w,h); PerformLayout();
            using var b=new Bitmap(ClientSize.Width,ClientSize.Height);
            using var drawing=Graphics.FromImage(b);
            using var paint=new PaintEventArgs(drawing,ClientRectangle);
            OnPaint(paint);
            if (name!="")
            {
                if(!settings && selected=="" && !zoomImage)
                {
                    if(search.Text=="")
                        TextRenderer.DrawText(drawing,search.Hint,search.Font,search.Bounds,search.HintColor,
                            TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
                    else
                    {
                        using var field=new Bitmap(search.Width,search.Height);
                        search.DrawToBitmap(field,search.ClientRectangle);
                        drawing.DrawImageUnscaled(field,search.Location);
                    }
                }
                if (settings)
                {
                    using var field=new Bitmap(address.Width,address.Height);
                    address.DrawToBitmap(field,address.ClientRectangle);
                    drawing.DrawImageUnscaled(field,address.Location);
                }
                b.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);

            }
            Require(targets.All(t=>t.Bounds.Width>0&&t.Bounds.Height>0),"Empty hit area");
            Require(targets.Select(t=>t.Id).Distinct().Count()==targets.Count,"Duplicate action");
        }
        void Hit(string id)
        {
            var item=targets.Find(t=>t.Id==id)??throw new InvalidOperationException("Missing action "+id);
            item.Invoke();
        }
        bool Has(string id)=>targets.Any(t=>t.Id==id);
        static double Contrast(Color a,Color b)
        {
            static double Linear(double v) => v<=.04045 ? v/12.92 : Math.Pow((v+.055)/1.055,2.4);
            static double L(Color c) => .2126*Linear(c.R/255d)+.7152*Linear(c.G/255d)+.0722*Linear(c.B/255d);
            return (Math.Max(L(a),L(b))+.05)/(Math.Min(L(a),L(b))+.05);
        }
        int px(int logical)=>(int)Math.Round(logical*DeviceDpi/96f);
        void Wide(string name="")=>Frame(name,px(1360),px(840));
        Wide("system");
        Require(Prefs.Theme=="system" && dark==SystemDark() && Has("tab-all"),"System default");
        Require(columns==3 && Has("settings") && Has("updates"),"Header and grid");
        Require(AccessibilityObject.GetChildCount()==targets.Count+1,"Accessible controls");
        ChangeLanguage("cs");
        Require(results.Count>0 && results.All(e=>e.App.Kind!="draft"),"Invalid default selection");
        {
            var incompatible = new Catalog { Apps = [new StoreApp { Id="jirka-store-windows", Name="Store", Category="pc", Version="1.1.0" }] };
            try {library.Prepare(incompatible,CatalogIO.DesktopSource); throw new Exception("Stale public catalog accepted");}
            catch(InvalidDataException) {n++;}
            var localPath=Path.Combine(folder,"qa.json");
            var demo = new StoreApp { Id="demo", Name="Demo", Category="pc", Kind="link", InstallUrl="https://example.org/" };
            var mixed = new Catalog { Apps = [demo, demo with {Id="wrong-os", Category="linux", Name="Foreign app"}] };
            CatalogIO.WriteAtomic(localPath,mixed);
            var local=new Library(Path.Combine(folder,"local-test"),true);
            Task.Run(()=>local.RefreshAsync(localPath,CancellationToken.None,true)).GetAwaiter().GetResult();
            Require(local.Entries.Single().App.Id=="demo","Local source");
            string cache = Path.Combine(local.Root,"catalog-cache.json");
            Require(!File.ReadAllText(cache).Contains("wrong-os"),"The cache only contains Windows apps");
            CatalogIO.WriteAtomic(cache,new StoredCatalog(localPath,mixed));
            var offline=new Library(Path.Combine(folder,"local-test"),true);
            offline.StartOffline();
            offline.Settings.Favorites.Add("wrong-os");
            Require(offline.Entries.Single().App.Id=="demo" && offline.Filter("all","Foreign").Count==0 &&
                offline.Filter("favorites","").Count==0 && offline.Settings.Favorites.Contains("wrong-os"),
                "Old mixed cache hides foreign favorites and preserves preferences");
            try {Task.Run(()=>local.RefreshAsync(localPath+".missing",CancellationToken.None,true)).GetAwaiter().GetResult();throw new Exception("Missing source accepted");}
            catch(IOException) {Require(local.Settings.Source==localPath && local.Entries.Single().App.Id=="demo","Previous catalog preserved");}
        }
        var index=library.Entries.FindIndex(e=>e.App.Id=="jirka-store-windows");
        var original=library.Entries[index];
        Require(original.App.DisplayName.StartsWith("Jirka Hub", StringComparison.Ordinal)
            && library.Filter("all","Jirka Hub").Contains(original)
            && library.Filter("all","Jirka Store").Contains(original), "Find the Hub under either name");
        Require(GitHubIndex.MediaPath(original.App, folder, true) == null
            && Artwork("icon/jirka-store-windows.png") != null, "Use bundled Hub logo with old cached catalogs");
        Require(ActionText(original)=="Zkontrolovat aktualizace","Hub card can check for updates");
        var desktop = Directory.CreateDirectory(Path.Combine(library.Root, "test-desktop")).FullName;
        AppMenu(original,new Rectangle(20,90,36,36));Wide();
        Hit("menu-shortcut");Wide();
        var hubLink = Directory.GetFiles(desktop,"*.lnk").Single();
        Require(status.Contains("přidán na plochu") && File.Exists(hubLink),"Create a Hub shortcut on a private desktop");
        AppMenu(original,new Rectangle(20,90,36,36));Wide();
        Hit("menu-shortcut");Wide();
        Require(status.Contains("už na ploše") && Directory.GetFiles(desktop).Length==1,"Repeat shortcut action");
        Require(UseHubRelease("99.1.0")?.App.Version=="99.1.0","Discover release before catalog refresh");
        Require(UseHubRelease(WindowsUpdate.Version)==null && UseHubRelease("1.0.0")==null,"Do not reinstall or downgrade Hub");
        library.Entries[index]=original;
        var offlineCheck=CheckCatalogAsync(_=>Task.FromException<string>(new IOException("Offline catalog")),
            _=>Task.FromResult("98.0.0"));
        Require(offlineCheck.IsCompletedSuccessfully && library.StoreUpdate?.App.Version=="98.0.0" && verifiedRelease,
            "Release detection survives an unavailable catalog");
        library.Entries[index]=original;
        var offlineRelease=CheckCatalogAsync(_=>Task.FromResult("Index online"),
            _=>Task.FromException<string>(new HttpRequestException("Offline release")));
        Require(offlineRelease.IsCompletedSuccessfully && !verifiedRelease && library.Entries[index]==original,
            "Unavailable releases leave the catalog intact");
        var updated=original with {App=original.App with {Version="99.0.0"}};
        library.Entries[index]=updated;
        Require(library.StoreUpdate==updated && library.Filter("updates","").Contains(updated),"Store update offered");
        Require(ActionText(updated)=="Aktualizovat","Store update action");
        library.Entries[index]=updated with {App=updated.App with {SourceRepo="other"}};
        Require(library.StoreUpdate==null,"Foreign Store update rejected");
        library.Entries[index]=original;
        using (var dialog=new UpdatePrompt(Icon!,"99.0.0"))
        {
            StyleDialog(dialog);
            dialog.ShowInTaskbar=false;
            dialog.StartPosition=FormStartPosition.Manual;
            dialog.Location=new Point(-16000,-16000);
            dialog.Show(this);
            using var bitmap=new Bitmap(dialog.Width,dialog.Height);
            dialog.DrawToBitmap(bitmap,new Rectangle(Point.Empty,dialog.Size));
            bitmap.Save(Path.Combine(folder,"store-update.png"),ImageFormat.Png);
            Require(dialog.CancelButton!=null && dialog.AcceptButton!=null,"Update decision");
            dialog.Close();
        }

        var existingRoot=Path.Combine(folder,"saved-layout");
        CatalogIO.WriteAtomic(Path.Combine(existingRoot,"desktop.json"),new { skin="desk",dark=true,tone=2,
            favorites=new[]{"cooltakt"},zoom=110,compact=true,language="cs" });
        bool acknowledged=false;
        using(var child=new StoreWindow(new Library(existingRoot,true),true,()=>{acknowledged=true;return true;}))
        {
            child.ShowInTaskbar=false;
            child.StartPosition=FormStartPosition.Manual;
            child.Location=new Point(-16000,-16000);
            child.Show();
            Application.DoEvents();
            Require(acknowledged,"Update handshake");
            using var frame=new Bitmap(child.Width,child.Height);
            child.DrawToBitmap(frame,child.ClientRectangle);
            Require(child.targets.Any(t=>t.Id=="tab-all"),"Direct catalog access after upgrade");
            Require(child.Prefs.Theme=="system" && child.Prefs.Language=="cs" && child.Prefs.Zoom==110 &&
                child.Prefs.Favorites.Contains("cooltakt"),"Legacy profile");
            child.Close();
        }
        StoreText.Language=Prefs.Language;
        Require(library.Entries.All(e=>e.App.Category=="pc") && library.Filter("all","oleaf-ha").Count==0,
            "Windows catalog contains only Windows apps");
        var resources = typeof(StoreWindow).Assembly.GetManifestResourceNames();
        Require(resources.Where(r=>r.StartsWith("icon/")||r.StartsWith("screen/"))
            .All(r=>library.Entries.Any(e=>e.App.Id==Path.GetFileNameWithoutExtension(r))),"Only Windows artwork");
        FilterType("link"); Wide();
        Require(results.Count>0 && results.All(e=>e.PackageType=="link"),"Links only");
        search.Text="FreeCAD";Wide();
        Require(results.Count==1,"Search by description");
        Hit("card-freecad-fusion");Wide();
        Require(Has("primary"),"Link action");
        Hit("back");Wide();
        Require(results.Count==1,"Search preserved");
        Hit("tab-installed");Wide();Hit("tab-all");Wide();
        Require(results.Single().App.Id=="freecad-fusion" && packageType=="link" && searchText=="FreeCAD","Tab remembers query and packageType");
        Hit("filters");Wide();
        Require(Has("menu-link") && !Has("menu-managed") && targets.Single(t=>t.Id=="menu-all").Name.EndsWith("1"),"Package type counts reflect search");
        Back();Wide();
        Hit("updates");Frame("saved-catalog",940,602);
        Require(library.UsedSavedEntries && Has("recheck") && !Has("reset"),"Offline catalog offers to check again");
        var firstCheck=new TaskCompletionSource<string>();
        var firstTask=CheckCatalogAsync(ct=>firstCheck.Task);Wide();
        Require(Has("stop-check") && !Has("recheck"),"No false all-clear during refresh");
        Hit("stop-check");
        firstCheck.SetResult("obsolete");
        Application.DoEvents();Wide();
        Require(firstTask.IsCompletedSuccessfully && Has("recheck") && status!="obsolete","Stopped status survives late response");
        Navigate("all",clear:true);Wide();
        MoveCard(Keys.Right);Wide();
        Require(focusId=="card-"+results[0].App.Id,"Keyboard navigation");
        var keyMessage=new Message();
        ProcessCmdKey(ref keyMessage, Keys.Shift|Keys.F10);Wide();
        Require(Has("menu-details"),"Keyboard context menu");
        Back();Wide();
        var anchor=targets.Single(t=>t.Id=="action-workflow-media").Bounds;
        OnMouseUp(new MouseEventArgs(MouseButtons.Right,1,(int)((anchor.X+8)*scale),(int)((anchor.Y+9)*scale),0));Wide();
        Require(Has("menu-details") && !Has("menu-remove"),"Right-click over a card button opens the correct menu");
        Back();Wide();
        Hit("more-workflow-media");Wide();
        Require(!Has("menu-remove") && !Has("menu-shortcut"),"Uninstalled apps have no desktop or removal actions");
        Back();Wide();
        Require(popup==null && Has("tab-all"),"Dismiss overlay");
        var managed=library.Entries.Where(e=>e.WindowsApp).ToList();
        Require(managed.Count==7 && managed.Any(e=>e.App.Id=="deskimo") && managed.Any(e=>e.App.Id=="diskrest") && managed.Any(e=>e.App.Id=="jirka-launcher"),"Embedded Windows releases");
        foreach(var e in managed)
        {
            Require(e.Installed=="" && !e.CanUninstall && !CanAddShortcut(e) && Has("action-"+e.App.Id),"Install button");
            var i=library.Entries.IndexOf(e);
            library.Entries[i]=e with {Installed=e.App.Id=="webdeck"?"1.5.0":e.App.Version};
        }
        foreach(var language in new[]{"cs","en"})
        {
            bool english=language=="en";
            selectedUpdates=null;
            ChangeLanguage(language);
            Navigate("all",clear:true);
            Wide();
            foreach(var theme in new[]{"dark","light"})
            {
                Hit("settings");Wide();
                Hit("theme-"+theme);Wide("settings-"+theme+"-"+language);
                Require(Has("check-hub"),"Manual Hub update in Settings");
                Require(dark==(theme=="dark") && settings,"Manual theme");
                foreach(var ink in new[]{Ink,Muted,Accent,Danger})
                    foreach(var bg in new[]{Page,Panel,Header,Hot,Wash})
                        Require(Contrast(ink,bg)>=4.5,"Theme contrast "+theme+" "+ink+" on "+bg);
                Require(Contrast(Color.White,ActionColor)>=4.5,"Action contrast");
                Require(library.Entries.All(e=>Contrast(Brand(e),Panel)>=4.5),"Version and title contrast");
                var prefs=new Library(library.Root,true).Settings;
                Require(prefs.Theme==theme && prefs.Language==language,"Settings persisted");
                Hit("back");Wide("grid-"+theme+"-"+language);
                Frame("catalog-"+theme+"-"+language,px(1360),px(706));
                Require(Has("open-webdeck")&&Has("action-webdeck"),"Split update");
                Require(!targets.Single(t=>t.Id=="open-webdeck").Bounds.IntersectsWith(targets.Single(t=>t.Id=="action-webdeck").Bounds),"Separate actions");
                var deskimo=results.Single(e=>e.App.Id=="deskimo");
                Require((deskimo with { Installed="" }).Status==(english?"Install":"Nainstalovat"),"Direct Deskimo installation");
                Hit("more-deskimo");Wide();
                Require(targets.Single(t=>t.Id=="menu-remove").Name==(english?"Uninstall":"Odinstalovat"),"Direct Deskimo removal");
                Back();Wide();
                Hit("favorite-laptop-power");Wide();
                Require(Prefs.Favorites.Contains("laptop-power") && Has("more-laptop-power"), "Favorite without opening details");
                Hit("favorite-laptop-power");Wide();
                Require(!Prefs.Favorites.Contains("laptop-power"), "Undo quick favorite");
                var power = results.Single(e => e.App.Id == "laptop-power");
                Require(library.Filter("all", power.App.Version).Contains(power), "Find catalog version");
                Require(library.Filter("all", library.Summary(power)).Contains(power), "Find visible short description");
                Hit("more-laptop-power");Wide("menu-"+theme+"-"+language);
                Require(Has("menu-remove") && !Has("action-webdeck") && Has("menu-folder"),"Isolated app menu");
                Require(targets.Single(t=>t.Id=="menu-shortcut").Name==(english?"Add desktop shortcut":"Přidat zástupce na plochu"),
                    "Desktop shortcut command in the selected language");
                Require(!CanAddShortcut(power with { Broken=true }), "Hide shortcuts for a broken installation");
                Hit("menu-favorite");Wide();
                Hit("tab-favorites");Wide();
                Require(results.Single().App.Id=="laptop-power","Favorite");
                Hit("more-laptop-power");Wide();Hit("menu-favorite");Wide();
                Require(results.Count==0 && Has("reset"),"Remove favorite");
                Hit("reset");Wide();
            }
            Hit("tab-installed");Frame("installed-"+language,940,602);
            Require(columns==2 && results.Count==managed.Count,"Compact library");
            Require(Has("action-deskimo"),"Deskimo on small screens");
            ScrollBy(2*Row);Frame("",940,602);
            Require(Has("action-laptop-power"),"Small screen actions after scrolling");
            ResetScroll();
            search.Text="FreeCAD";Wide();
            Require(Has("search-all"),"Suggest broader search outside Installed");
            Hit("search-all");Wide();
            Require(tab=="all" && searchText=="FreeCAD" && results.Single().App.Id=="freecad-fusion","Broader search keeps text");
            Hit("clear");Wide();Hit("tab-installed");Wide();Hit("clear");Wide();
            Frame("library-"+language,px(1240),px(600));
            Hit("more-laptop-power");Frame("remove-"+language,px(1240),px(600));
            Back();Wide();
            Hit("updates");Wide("updates-"+language);
            Require(results.Single().App.Id=="webdeck" && Has("update-all"),"Updates");
            var extra=library.Entries.FindIndex(e=>e.App.Id=="desktop-guardian");
            var current=library.Entries[extra];
            library.Entries[extra]=current with { Installed="1.0.0" };
            UpdateResults();Wide();
            Require(targets.Single(t=>t.Id=="update-all").Name.EndsWith("(2)"),"Update all count");
            Hit("pick-webdeck");Frame("selection-"+language,px(1100),px(590));
            var group=new ItemAccess(this,targets.Single(t=>t.Id=="select-results"));
            Require(group.Role==AccessibleRole.CheckButton && group.State.HasFlag(AccessibleStates.Mixed),"Accessible mixed selection");
            Require(targets.Single(t=>t.Id=="pick-webdeck").Check==CheckState.Unchecked &&
                targets.Single(t=>t.Id=="pick-desktop-guardian").Check==CheckState.Checked,"Per-card checkbox states");
            Frame("selection-compact-"+language,850,560);
            Require(VisibleUpdates().Where(Included).Single().App.Id=="desktop-guardian","Exclude one app from the batch");
            Require(Has("action-webdeck")&&Has("open-webdeck"),"Individual actions still work");
            Hit("pick-desktop-guardian");Frame("",850,560);
            Require(!Has("update-all") && Has("select-results"),"Cannot start an empty batch");
            Hit("select-results");Wide();
            Require(VisibleUpdates().All(Included),"Select all visible updates");
            Hit("pick-desktop-guardian");Wide();
            Hit("tab-all");Wide();Hit("updates");Wide();
            Require(VisibleUpdates().Where(Included).Single().App.Id=="webdeck","Retain selection across sections");
            Hit("pick-desktop-guardian");Wide();
            search.Text="webdeck";Wide();
            Require(targets.Single(t=>t.Id=="update-all").Name.EndsWith("(1)"),"Filtered batch excludes hidden updates");
            Hit("select-results");Wide();
            Require(!Has("update-all") && Included(library.Entries[extra]),"Filtering must not clear an offscreen choice");
            ProcessCmdKey(ref keyMessage,Keys.Control|Keys.A);Wide();
            Require(Has("update-all"),"Select matches using the keyboard");
            var before=library.Entries[extra];
            library.Entries[extra]=before with {App=before.App with {Version="99.1.0"}};
            UpdateResults();Wide();
            Require(!Included(library.Entries[extra]) && Included(results.Single()),"Never add a changed version to a manual selection");
            search.Text="unmatched-update-111";Wide();
            Require(!Has("update-all"),"No batch with zero matches");
            library.Entries[extra]=current;
            search.Clear();Wide();
            var pending=new TaskCompletionSource<string>();
            CancellationToken interrupted=default;
            var checking=CheckCatalogAsync(ct=>{interrupted=ct;return pending.Task;});
            Wide();
            Require(Has("stop-check") && Has("action-webdeck") && Has("open-webdeck") && !pulse.Enabled,"Background check leaves apps available");
            Run("priority",ct=>Task.FromResult("priority completed"));
            pending.SetResult("stale response");
            Application.DoEvents();
            Require(checking.IsCompletedSuccessfully && interrupted.IsCancellationRequested && status=="priority completed","Discard a superseded catalog response");
            using (var simulated=new CancellationTokenSource())
            {
                operation=simulated;
                var report=new Reporter(this,results.Single());
                report.Download(75,0);FlushProgress();
                Require(activeTransfer?.Percent==null,"No percentage for an unknown file length");
                report.Download(63_000_000,100_000_000);FlushProgress();
                Frame("progress-"+language,px(1090),px(590));
                Require(activeTransfer?.Percent==63 && !Has("action-webdeck") && Has("cancel"),"Show real progress and allow cancellation");
                report.Stage("MSI");applyingWindows=true;FlushProgress();Wide();
                Require(activeTransfer?.Percent==null && !Has("cancel"),"Do not cancel an active MSI transaction");
                applyingWindows=false;
                operation=null;
                activeTransfer=null;
                Message(T("Přibalený katalog","Bundled catalog"));
            }
            Wide();
            Hit("card-webdeck");Wide("detail-"+language);
            Require(Has("uninstall")&&Has("primary")&&Has("runOld"),"Detail actions");
            Hit("zoom");Wide();
            Require(Has("closeZoom"),"Preview");
            Hit("closeZoom");Wide();Hit("back");Wide();
            Require(previewKey==null && !art.Keys.Any(k=>k.StartsWith("screen/")),"Free the closed preview");
            Hit("tab-all");Wide();Hit("filters");Wide();Hit("menu-managed");Wide();
            Require(results.Count==managed.Count && results.All(e=>e.WindowsApp),"Managed apps");
            search.Text=english?"laptop power":"spotreba notebooku";Wide();
            Require(results.Single().App.Id=="laptop-power","Search");
            search.Text=english?"spotreba notebooku":"laptop power";Wide();
            Require(results.Single().App.Id=="laptop-power","Cross-language search");
            var exact=results.Single();
            var partial=exact with {App=exact.App with {Name="Spotřeba notebooku Plus",NameEn="Laptop Power Plus",Id="alpha"}};
            var bodyOnly=partial with {App=partial.App with {Name="Jiná aplikace",NameEn="Another app",Id="aaa"}};
            Require(OrderResults([bodyOnly,partial,exact]).SequenceEqual([exact,partial,bodyOnly]),"Rank exact and prefix names before descriptions");
            Hit("clear");Wide();Hit("sort");Wide();Hit("menu-sort-2");Wide();
            Require(OrderMode==2,"Sort");
            Hit("sort");Wide();Hit("menu-sort-0");Wide();Hit("clear-type");Wide();
            Require(packageType=="" && results.Any(e=>e.Portable) && results.All(e=>e.App.Category=="pc"),"Reset type within Windows");
            Frame("",940,602);ScrollBy(2*Row+9);Frame("",940,602);
            int place=offset;
            string item=results[offset/Row*columns].App.Id;
            Require(Has("filters") && Has("sort"),"Sticky filters");
            ProcessCmdKey(ref keyMessage,Keys.Control|Keys.D2);Wide();
            Require(tab=="installed" && offset==0,"Jump to Installed");
            search.Text="webdeck";Wide();
            ProcessCmdKey(ref keyMessage,Keys.Control|Keys.D1);Frame("",940,602);
            Require(offset==place && Has("card-"+item) && searchText=="","Restore app list independently");
            Hit("card-"+item);Wide();Hit("back");Frame("",940,602);
            Require(columns==2 && Has("card-"+item),"Restore the same app at another width");
            Hit("settings");Wide();Hit("back");Wide();
            Require(Has("card-"+item),"Anchor survives settings and a changed column count");
            Hit("tab-installed");Wide();
            Require(searchText=="webdeck" && results.Single().App.Id=="webdeck","Installed keeps its own search");
            Require(!File.ReadAllText(Path.Combine(library.Root,"desktop.json")).Contains("webdeck",StringComparison.OrdinalIgnoreCase),
                "Search terms stay out of preferences");
            Hit("clear");Wide();Hit("tab-all");Wide();
            Frame("",940,602);ScrollBy(limit);Frame("",940,602);
            Require(Has("card-"+results.Last().App.Id),"End of catalog");
            Hit("top");Wide();Require(offset==0 && Has("filters"),"Back to filters");
            Navigate("all",clear:true);Wide();
            Hit("settings");Wide();Hit("plus");Wide();Hit("default-zoom");Wide();
            Hit("draft-on");Wide();
            Require(results.Any(e=>e.App.Kind=="draft"),"Show upcoming apps");
            Hit("draft-off");Wide();
            Require(results.All(e=>e.App.Kind!="draft"),"Hide upcoming apps");
            Hit("theme-system");Wide();Hit("back");Wide();
            Require(Prefs.Zoom==100 && Prefs.Theme=="system" && dark==SystemDark(),"Reset");
            foreach(int zoom in new[]{85,100,125})
            {
                Prefs.Zoom=zoom;
                Frame("",850,560);
                Require(Has("settings") && search.Width>60,"Minimum size");
                Frame("",px(1740),px(930));
                Require(columns>=3 && Has("more-desktop-guardian"),"Large grid");
            }
            Prefs.Zoom=100;
            foreach(var e in library.Entries)
            {
                ShowEntry(e);Frame("",940,602);
                Require(Has("primary") || e.App.Kind=="draft","Primary action "+e.App.Id);
                Back();
            }
        }
        Require(art.Where(x=>x.Key.StartsWith("icon/")).All(x=>x.Value==null ||
            x.Value.Width<=192 && x.Value.Height<=192),"Bound decoded icon memory");
        // Exercise the real two-stage scheduler without starting external apps.
        void Until(Func<bool> ready)
        {
            long deadline = Environment.TickCount64 + 8000;
            while (!ready())
            {
                if (Environment.TickCount64 > deadline) throw new TimeoutException("Queue did not advance");
                Application.DoEvents();
                Thread.Sleep(5);
            }
        }
        ChangeLanguage("cs");
        Prefs.Zoom=100;
        Navigate("all",clear:true); Wide();
        Hit("settings"); Wide(); Hit("theme-dark"); Wide(); Hit("back"); Wide();
        PackageJob Make(string id) => new(library.Entries.Single(e=>e.App.Id==id));
        using var session = new CancellationTokenSource();
        operation = session;
        var one=Make("immich-windows");
        var two=Make("workflow-media");
        var three=Make("cooltakt");
        queue.AddRange([one,two,three]);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSecond = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int concurrent = 0, peak = 0;
        var drain = DrainQueue(session.Token, async j =>
        {
            j.Download(40_000_000,111_000_000);
            if (j==two) await releaseSecond.Task;
            j.Download(111_000_000,111_000_000);
            await j.WaitTurn();
            int running = Interlocked.Increment(ref concurrent);
            peak = Math.Max(peak,running);
            if (j==one) await releaseFirst.Task;
            Interlocked.Decrement(ref concurrent);
            return false;
        });
        Until(()=>one.Applying && two.Sample.Received>0);
        RefreshQueueStatus();
        Frame("queue-cs",px(1360),px(950));
        Require(!Has("drop-immich-windows") && Has("pause-workflow-media") && Has("drop-cooltakt")
            && Has("action-webdeck") && Has("open-webdeck"),"Install, download, queued, and update actions coexist");
        Hit("pause-workflow-media");
        Require(two.Paused,"Pause");
        releaseSecond.SetResult();
        Until(()=>two.Sample.Received==111_000_000);
        Require(!two.Ready.Task.IsCompleted,"Paused before install");
        Wide(); Hit("pause-workflow-media");
        Until(()=>two.Ready.Task.IsCompleted);
        Wide(); Require(!two.Applying && !Has("pause-workflow-media"),"Wait for running installer");
        Hit("drop-cooltakt");
        Require(!queue.Contains(three),"Remove queued package");
        releaseFirst.SetResult();
        Until(()=>drain.IsCompleted);
        Require(drain.IsCompletedSuccessfully && queue.Count==0 && peak==1,"Serial installation");
        var canceled=Make("immich-windows");
        var failed=Make("workflow-media");
        var last=Make("cooltakt");
        queue.AddRange([canceled,failed,last]);
        var recover=DrainQueue(session.Token,async j=>{
            if(j==canceled) await Task.Delay(Timeout.Infinite,j.Stop.Token);
            if(j==failed) throw new IOException("test failure");
            await j.WaitTurn();return false;
        });
        CancelJob(canceled);
        Until(()=>recover.IsCompleted);
        Require(recover.Result.Contains("test failure") && last.Applying && queue.Count==0,"Continue after cancel and error");
        operation=null;
        File.WriteAllText(Path.Combine(folder,"checks.txt"),n.ToString());
    }
}
