using Jirka.Store;
using Jirka.Store.Desktop;
using System.Security.Cryptography;

// Run only in the throwaway directory prepared by run.ps1.
string self=Environment.ProcessPath!;
string root=Path.GetDirectoryName(self)!;
string marker=Path.Combine(root,"fixture");
if (!File.Exists(marker) || Path.GetFileName(self)!="HubUpdateChecks.exe") return 2;
string log=Path.Combine(root,"steps.log");
void Report(string message) => File.AppendAllText(log,message+Environment.NewLine);
string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
try
{
    if (args is ["--after-update",var token,var version])
    {
        if (File.Exists(Path.Combine(root,"fail"))) return 3;
        if (!WindowsUpdate.ConfirmStartup(token,version)) return 4;
        Report("Confirmed "+WindowsUpdate.Version);
        await Task.Delay(1800);
        return 0;
    }
    if (WindowsUpdate.Version!="2.8.4") return 5;
    if (args is ["--live"])
        Report("Stable release "+await StoreRelease.LatestWindowsAsync(default));
    try
    {
        await WindowsUpdate.InstallAsync("2.3.0",Report,default);
        return 6;
    }
    catch (InvalidOperationException) { Report("Downgrade rejected"); }

    string expected=Hash(self);
    async Task Activate()
    {
        string nonce=Guid.NewGuid().ToString("N");
        string dir=Directory.CreateDirectory(Path.Combine(root,".jirka-store-"+nonce)).FullName;
        string package=Path.Combine(dir,"JirkaStore.exe");
        File.Copy(Path.Combine(root,"next.exe"),package);
        await WindowsUpdate.ActivateAsync(nonce,package,"2.8.5",default);
    }
    File.WriteAllText(Path.Combine(root,"fail"),"");
    try { await Activate(); return 7; }
    catch (IOException) when (Hash(self)==expected) { Report("Restored previous image"); }
    File.Delete(Path.Combine(root,"fail"));
    await Activate();
    return Hash(self)==Hash(Path.Combine(root,"next.exe")) ? 0 : 8;
}
catch (Exception error) { Report(error.ToString()); return 9; }
