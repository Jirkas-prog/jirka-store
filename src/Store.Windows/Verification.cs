using System.Drawing.Imaging;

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
                if(!choosing && selected=="" && !zoomImage)
                {
                    using var field=new Bitmap(search.Width,search.Height);
                    search.DrawToBitmap(field,search.ClientRectangle);
                    drawing.DrawImageUnscaled(field,search.Location);
                    if(search.Text=="")
                        TextRenderer.DrawText(drawing,search.Hint,search.Font,search.Bounds,search.HintColor,
                            TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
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
        Frame("welcome",1280,820);
        Require(Artwork("dock/preview-dock.jpg")!=null && Artwork("dock/preview-desk.jpg")!=null,"Missing skin previews");
        Frame("welcome-small",940,602);
        Require(choosing,"Fresh profile must show both skins");
        Hit("choose-dock"); Frame("catalog");
        Require(!choosing && new Library(library.Root,true).Settings.Skin=="dock","Remember Dock");
        Frame("dock",1440,900);
        Frame("dock-small",940,602);
        Hit("next"); Frame("page2"); Require(dockPage==1,"Page 2");
        Hit("prev");Frame();
        Hit("tone1");Frame("lagoon"); Hit("tone2");Frame("peach"); Hit("tone0");Frame();
        Hit("navlinux");Frame();Require(results.Any(e=>e.App.Id=="jirka-store-linux"),"Linux on Dock");
        Hit("navmacos");Frame();Require(results.Any(e=>e.App.Id=="jirka-store-macos"),"macOS on Dock");
        Hit("navall");Frame();
        Require(results.Count>0 && results.All(e=>e.App.Kind!="draft"),"Invalid default selection");
        if (results.Find(e=>e.App.Id=="workflow-media")!=null)
        {
            Frame("desktop",1600,1010);
            var incompatible = new Catalog { Apps = [new StoreApp { Id="jirka-store-windows", Name="Store", Category="pc", Version="1.1.0" }] };
            try {library.Prepare(incompatible,CatalogIO.DesktopSource); throw new Exception("Stale public catalog accepted");}
            catch(InvalidDataException) {n++;}
            var localPath=Path.Combine(library.Root,"qa.json");
            CatalogIO.WriteAtomic(localPath,new Catalog {Apps = [new StoreApp { Id="demo", Name="Demo", Category="pc", Kind="link", InstallUrl="https://example.org/" }]});
            var local=new Library(library.Root,true);
            Task.Run(()=>local.RefreshAsync(localPath,CancellationToken.None,true)).GetAwaiter().GetResult();
            Require(local.Entries.Single().App.Id=="demo","Local source");
            var offline=new Library(library.Root,true);
            offline.StartOffline();
            Require(offline.Entries.Single().App.Id=="demo","Cached offline startup");
            try {Task.Run(()=>local.RefreshAsync(localPath+".missing",CancellationToken.None,true)).GetAwaiter().GetResult();throw new Exception("Missing source accepted");}
            catch(IOException) {Require(local.Settings.Source==localPath && local.Entries.Single().App.Id=="demo","Previous catalog preserved");}
            Hit("starworkflow-media"); Frame(); Hit("navfavorites"); Frame();
            Require(results.Count==1 && results[0].App.Id=="workflow-media","Favorite");
            Hit("cardworkflow-media"); Frame("application");
            Require(Detail!.Portable && !Detail.Update,"Portable EXE");
            Hit("zoom");Frame();Hit("closeZoom");Frame();Hit("back");Frame();
            Hit("starworkflow-media");Frame();
            Require(results.Count==0,"Remove favorite");
            Hit("navall");Frame();Hit("navhomeassistant");Frame("addons");
            Require(results.Count>=13 && results.All(e=>e.App.Kind=="ha-addon"),"Collection");
            search.Text="laTeX";Frame();Require(results.Count==1,"Search");
            Hit("cardoleaf-ha");Frame("oleaf");Require(targets.Any(t=>t.Id=="repository"),"HA action");
            Hit("back"); Frame(); Require(results.Count==1,"Search preserved");
            Hit("navall"); Frame();
            search.Text="teplotu"; Frame();Require(results.Any(e=>e.App.Id=="cooltakt"),"Search text");
            search.Text="fakturace neexistuje123";Frame(); Require(results.Count==0,"Empty");
            Hit("reset"); Frame();
            Hit("list");Frame("list");Hit("sort");Frame(); ScrollBy(1600);Frame("scroll",960,630);
            Hit("sort");Frame();Hit("list"); Frame();
            Hit("navinstalled");Frame();Require(results.Count==0,"Clean test profile");
            Hit("navall");Frame();Hit("starworkflow-media"); Frame();Require(targets.Any(t=>t.Id=="pinworkflow-media"),"Pin in dock");
            Hit("skinDock");Frame();Hit("choose-desk");Frame("desk",1440,900);
            Require(new Library(library.Root,true).Settings.Skin=="desk","Remember desk");
            Hit("navfavorites");Frame();Require(results.Single().App.Id=="workflow-media","Shared favorites");
            Hit("navlinux");Frame();Require(results.Any(e=>e.App.Id=="jirka-store-linux") && results.All(e=>e.App.Category=="linux"),"Linux on desk");
            Hit("navmacos");Frame();Require(results.Any(e=>e.App.Id=="jirka-store-macos") && results.All(e=>e.App.Category=="macos"),"macOS on desk");
            Hit("navdraft");Frame();Require(results.Count>0 && results.All(e=>e.App.Kind=="draft"),"Draft filter");
            Hit("navall");Frame();Hit("cardoleaf-ha");Frame("desk-ha");
            Require(deskSelection=="oleaf-ha" && targets.Any(t=>t.Id=="deskRepository"),"O-Leaf in desk");
            Hit("deskDetail");Frame();Require(Detail?.App.Id=="oleaf-ha","Desk detail");
            Hit("back");Frame();
            DeskOrder(1);Frame(); DeskOrder(2);Frame(); DeskOrder(3);Frame(); DeskOrder(0);Frame();
            Hit("density");Frame("desk-dense");Hit("density");Frame();
            var input=new Message();
            ProcessCmdKey(ref input,Keys.End);Frame();Require(deskSelection==results.Last().App.Id,"Last desk row");
            ProcessCmdKey(ref input,Keys.Home);Frame();Require(deskSelection==results[0].App.Id,"First desk row");
            ProcessCmdKey(ref input,Keys.Down);Frame();Require(deskSelection==results[1].App.Id,"Arrow selection");
            ProcessCmdKey(ref input,Keys.Enter);Frame();Require(Detail?.App.Id==results[1].App.Id,"Enter from desk");
            ProcessCmdKey(ref input,Keys.Escape);Frame();
            DeskMove(50);Frame();
            Prefs.Dark=true;Frame("desk-dark");
            Prefs.Dark=false;Prefs.Alphabetical=false;Prefs.ShowDrafts=true;Navigate("all");
            Frame("compact",940,602);
            foreach(var e in library.Entries)
            {
                ShowEntry(e);Frame("",940,602);ScrollBy(3000);Frame("",940,602);
                Require(targets.Any(t=>t.Id=="primary") || e.App.Kind=="draft","Action offscreen "+e.App.Id);
                Back();
            }
            Prefs.Zoom=125;Frame("scaled",1440,900);
            Hit("skinDesk");Frame();Back();Frame(); Require(!choosing && Prefs.Skin=="desk","Cancel choice");
            using (var config=new Preferences(Prefs,Icon!))
                Require(config.Appearance.SelectedIndex==1 && config.Appearance.Items.Count==2,"Appearance in settings");
            search.Text="laTeX"; Frame(); Hit("skinDesk");Frame();Hit("choose-dock");Frame();
            Require(results.Single().App.Id=="oleaf-ha" && Prefs.Skin=="dock","Cross-skin search");
            using var restart=new StoreWindow(new Library(library.Root,true),true);
            Require(!restart.choosing && restart.Prefs.Skin=="dock" && restart.Prefs.Favorites.Contains("workflow-media"),"Second launch");
            var oldRoot=Path.Combine(folder,"old-profile");
            CatalogIO.WriteAtomic(Path.Combine(oldRoot,"desktop.json"),new { favorites=new [] {"cooltakt"}, list=true, dark=true, zoom=105 });
            using var legacy=new StoreWindow(new Library(oldRoot,true),true);
            Require(legacy.choosing && legacy.Prefs.Favorites.Contains("cooltakt") && legacy.Prefs.Dark,"Existing profile");
            legacy.ApplySkin("desk");
            var stored=new Library(oldRoot,true).Settings;
            Require(stored.Favorites.Contains("cooltakt") && stored.Zoom==105 && stored.Skin=="desk","Migration");
        }
        var index=library.Entries.FindIndex(e=>e.App.Id=="jirka-store-windows");
        var original=library.Entries[index];
        var updated=original with {App=original.App with {Version="99.0.0"}};
        library.Entries[index]=updated;
        Require(library.StoreUpdate==updated && library.Filter("updates","").Contains(updated),"Store update offered");
        Require(ActionText(updated)=="Aktualizovat","Store update action");
        library.Entries[index]=updated with {App=updated.App with {SourceRepo="other"}};
        Require(library.StoreUpdate==null,"Foreign Store update rejected");
        library.Entries[index]=original;
        using (var dialog=new UpdatePrompt(Icon!,"99.0.0"))
        {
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
        File.WriteAllText(Path.Combine(folder,"checks.txt"),n.ToString());
    }
}
