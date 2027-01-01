using System.Diagnostics;
using System.Runtime.InteropServices;
using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal static class DesktopShortcut
{
    static string LinkName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var safe = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim().TrimEnd('.', ' ');
        return (safe.Length == 0 ? "App" : safe) + ".lnk";
    }

    // Both desktop folders are visible in Explorer. Only write to the user's folder.
    internal static bool Create(StoreApp app, ProcessStartInfo info, string desktop, string shared)
    {
        if (!Path.IsPathFullyQualified(desktop) || !Directory.Exists(desktop))
            throw new IOException(T("Složka plochy není dostupná.", "The desktop folder is unavailable."));
        if (!Path.IsPathFullyQualified(info.FileName) || !File.Exists(info.FileName) ||
            !info.FileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            throw new IOException(T("Chybí spustitelný soubor aplikace.", "The application executable is missing."));

        string title = app.IsHub ? "Jirka Hub" : app.DisplayName;
        string destination = Path.Combine(desktop, LinkName(title));
        var names = new[] { title, app.Name, app.NameEn ?? "" }
            .Where(s => !string.IsNullOrWhiteSpace(s)).Select(LinkName).Distinct(StringComparer.OrdinalIgnoreCase);
        object? shell = null;
        try
        {
            shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true)!)!;
            foreach (var folder in new[] { desktop, shared }.Where(Directory.Exists))
            foreach (var name in names)
            {
                var existing = Path.Combine(folder, name);
                if (!File.Exists(existing) || File.GetAttributes(existing).HasFlag(FileAttributes.ReparsePoint)) continue;
                dynamic link = ((dynamic)shell).CreateShortcut(existing);
                try
                {
                    if (info.FileName.Equals((string)link.TargetPath, StringComparison.OrdinalIgnoreCase) &&
                        info.Arguments == (string)link.Arguments) return false;
                }
                finally { Marshal.ReleaseComObject(link); }
            }

            if (Path.Exists(destination) || Directory.Exists(shared) && Path.Exists(Path.Combine(shared, Path.GetFileName(destination))))
                throw new IOException(T("Na ploše je jiná položka se stejným názvem. Přejmenujte ji a zkuste to znovu.",
                    "Another desktop item has the same name. Rename it and try again."));

            // Save away from the desktop and publish without replacing a concurrent file.
            var temp = Directory.CreateTempSubdirectory("JirkaHub-");
            string staged = Path.Combine(temp.FullName, "app.lnk");
            try
            {
                dynamic link = ((dynamic)shell).CreateShortcut(staged);
                try
                {
                    link.TargetPath = info.FileName;
                    link.Arguments = info.Arguments;
                    link.WorkingDirectory = info.WorkingDirectory;
                    link.IconLocation = info.FileName + ",0";
                    link.Save();
                }
                finally { Marshal.ReleaseComObject(link); }
                File.Move(staged, destination, overwrite: false);
                return true;
            }
            finally { File.Delete(staged); temp.Delete(); }
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or IOException)
        {
            throw new IOException(T("Zástupce se nepodařilo vytvořit. ", "Could not create the shortcut. ") + ex.Message, ex);
        }
        finally { if (shell != null) Marshal.ReleaseComObject(shell); }
    }
}
