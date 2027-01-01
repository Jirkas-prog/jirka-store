using System.Diagnostics;
using System.Runtime.InteropServices;
using Jirka.Store;
using Jirka.Store.Desktop;

internal static class ShortcutChecks
{
    public static void Run(string root)
    {
        static void Check(bool ok, string step)
        {
            if (!ok) throw new InvalidOperationException("Shortcut: " + step);
        }
        string desktop = Directory.CreateDirectory(Path.Combine(root, "Mock desktop")).FullName;
        string common = Directory.CreateDirectory(Path.Combine(root, "Shared desktop")).FullName;
        string folder = Directory.CreateDirectory(Path.Combine(root, "Testovací aplikace")).FullName;
        string exe = Path.Combine(folder, "StudioLink.exe");
        File.WriteAllBytes(exe, []);
        var start = new ProcessStartInfo(exe, "--settings") { WorkingDirectory=folder };
        var app = new StoreApp { Id="jirka-launcher", Name="Spouštěč", NameEn="Launcher" };
        var language = StoreText.Language;
        try
        {
            StoreText.Language="cs";
            Check(DesktopShortcut.Create(app,start,desktop,common),"first click");
            string path=Path.Combine(desktop,"Spouštěč.lnk");
            byte[] original=File.ReadAllBytes(path);
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true)!)!;
            dynamic link=shell.CreateShortcut(path);
            try
            {
                Check(link.TargetPath==exe && link.Arguments=="--settings","target and arguments");
                Check(link.WorkingDirectory==folder && ((string)link.IconLocation).Replace(", ",",")==exe+",0","icon and working directory");
            }
            finally { Marshal.ReleaseComObject(link); Marshal.ReleaseComObject(shell); }
            StoreText.Language="en";
            Check(!DesktopShortcut.Create(app,start,desktop,common),"language change");
            Check(Directory.GetFiles(desktop).Length==1 && File.ReadAllBytes(path).SequenceEqual(original),"no duplicate or rewrite");
            File.Move(path,Path.Combine(common,Path.GetFileName(path)));
            Check(!DesktopShortcut.Create(app,start,desktop,common) && !Directory.EnumerateFiles(desktop).Any(),"common desktop");
            start.Arguments="--other";
            StoreText.Language="cs";
            try { DesktopShortcut.Create(app,start,desktop,common); throw new Exception("Different arguments accepted"); }
            catch(IOException) { Check(!File.Exists(path),"unrelated shared link preserved"); }
            File.WriteAllText(path,"unchanged");
            try { DesktopShortcut.Create(app,start,desktop,common); throw new Exception("Overwrote a file"); }
            catch(IOException) { Check(File.ReadAllText(path)=="unchanged","unrelated local file preserved"); }
            var unusual = new StoreApp { Id="test-app", Name=@"..\outside/test:app" };
            Check(DesktopShortcut.Create(unusual,start,desktop,common) && Directory.GetFiles(desktop).Length==2,
                "catalog name stays inside desktop");
            File.Delete(exe);
            try { DesktopShortcut.Create(app,start,desktop,common); throw new Exception("Accepted a missing target"); }
            catch(IOException) { Check(Directory.GetFiles(desktop).Length==2,"no broken link"); }
            Console.WriteLine("Desktop shortcut checks passed.");
        }
        finally { StoreText.Language=language; }
    }
}
