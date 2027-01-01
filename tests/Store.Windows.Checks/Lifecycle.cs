using Jirka.Store.Desktop;
using System.Diagnostics;

internal static class Lifecycle
{
    // Opt-in test: register only a fresh, per-user WiX product with a random
    // UpgradeCode, a text payload, no shortcuts, no code and no custom actions.
    internal static async Task Run(string root)
    {
        string id = "JirkaStoreCheck" + Guid.NewGuid().ToString("N");
        string upgrade = Guid.NewGuid().ToString("B").ToUpperInvariant();
        string component = Guid.NewGuid().ToString("D");
        var fixture = new WindowsPackage(id, id, id, upgrade);
        if (Directory.Exists(fixture.DirectoryPath) || fixture.Registered() != null) throw new IOException("Unexpected existing fixture");
        string Make(string version)
        {
            string wix = Path.Combine(root, version + ".wxs");
            string msi = Path.Combine(root, version + ".msi");
            File.WriteAllText(Path.Combine(root,"sample.txt"), version);
            File.WriteAllText(wix, $$"""
                <Wix xmlns="http://wixtoolset.org/schemas/v4/wxs">
                  <Package Name="{{id}}" Manufacturer="Jirkas-prog" Version="{{version}}" UpgradeCode="{{upgrade}}" Scope="perUser">
                    <MajorUpgrade DowngradeErrorMessage="No downgrade" />
                    <MediaTemplate EmbedCab="yes" />
                    <StandardDirectory Id="LocalAppDataFolder"><Directory Id="Programs" Name="Programs"><Directory Id="INSTALLDIR" Name="{{id}}">
                      <Component Id="Fixture" Guid="{{component}}">
                        <File Id="Sample" Name="{{id}}.exe" Source="sample.txt" />
                        <RemoveFolder Id="Folder" On="uninstall" />
                        <RegistryValue Root="HKCU" Key="Software\{{id}}" Name="Version" Value="{{version}}" Type="string" KeyPath="yes"/>
                      </Component>
                    </Directory></Directory></StandardDirectory>
                    <Feature Id="Main"><ComponentRef Id="Fixture"/></Feature>
                  </Package>
                </Wix>
                """);
            using var tool = Process.Start(new ProcessStartInfo("wix.exe") {
                WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true,
                ArgumentList = { "build", wix, "-arch", "x64", "-intermediateFolder", Path.Combine(root, version), "-o", msi }
            })!;
            tool.WaitForExit();
            if (tool.ExitCode != 0) throw new IOException("WiX build failed");
            return msi;
        }
        var first = Make("1.0.0");
        var next = Make("2.0.0");
        try
        {
            try { fixture.VerifyMsi(first,"2.0.0"); throw new Exception("Wrong version accepted"); }
            catch (InvalidDataException) { }
            try { (fixture with { UpgradeCode = Guid.Empty.ToString("B") }).VerifyMsi(first,"1.0.0"); throw new Exception("Wrong family accepted"); }
            catch (InvalidDataException) { }
            try { await fixture.ChangeAsync("", "1.0.0", first, Console.WriteLine, new CancellationToken(true)); throw new Exception("Cancellation failed"); }
            catch (OperationCanceledException) { }
            await fixture.ChangeAsync("", "1.0.0", first, Console.WriteLine, default);
            if (File.ReadAllText(fixture.Executable) != "1.0.0") throw new Exception("First install");
            File.Delete(fixture.Executable);
            await fixture.ChangeAsync("1.0.0", "1.0.0", first, Console.WriteLine, default);
            if (File.ReadAllText(fixture.Executable) != "1.0.0") throw new Exception("Repair");
            await fixture.ChangeAsync("1.0.0", "2.0.0", next, Console.WriteLine, default);
            if (File.ReadAllText(fixture.Executable) != "2.0.0") throw new Exception("Upgrade");
            try { await fixture.ChangeAsync("2.0.0", "1.0.0", first, Console.WriteLine, default); throw new Exception("Downgrade accepted"); }
            catch (IOException) { }
            await fixture.ChangeAsync("2.0.0", "2.0.0", null, Console.WriteLine, default);
            if (File.Exists(fixture.Executable) || fixture.Registered() != null) throw new Exception("Removal");
            Console.WriteLine("Install, repair, upgrade and removal passed.");
        }
        finally
        {
            if (fixture.Registered() is { } remaining)
                await fixture.ChangeAsync(remaining.Version, remaining.Version, null, Console.WriteLine, default);
        }
    }
}
