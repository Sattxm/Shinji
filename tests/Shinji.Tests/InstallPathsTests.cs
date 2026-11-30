using Shinji.App;
using Shinji.Engine;

namespace Shinji.Tests;

/// <summary>The installed Shinji (Velopack's folder): what is inside it, which processes are its own, where clips may go.</summary>
public static class InstallPathsTests
{
    [Test]
    public static void A_folder_inside_the_install_is_inside()
    {
        const string root = @"C:\U\AppData\Local\Shinji";
        Assert.True(InstallPaths.IsInside(root, @"C:\U\AppData\Local\Shinji\clips"), "a folder in it");
        Assert.True(InstallPaths.IsInside(root, @"c:\u\appdata\local\SHINJI\"), "the folder itself, any case, trailing slash");
        Assert.True(!InstallPaths.IsInside(root, @"C:\U\AppData\Local\ShinjiOther\clips"), "a folder that only starts the same");
        Assert.True(!InstallPaths.IsInside(root, @"D:\Clips"), "elsewhere");
    }

    /// <summary>
    /// A downloaded update never goes in because some Shinji started (the settings window, auto captions, a Start menu
    /// click): Velopack would stop the engine in the middle of a recording. The engine alone decides when it goes in.
    /// </summary>
    [Test]
    public static void Starting_Shinji_never_puts_a_downloaded_update_in()
    {
        var hooks = InstallPaths.VelopackHooks();
        var autoApply = typeof(Velopack.VelopackApp).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Single(f => f.FieldType == typeof(bool) && f.Name.Contains("autoApply", StringComparison.OrdinalIgnoreCase));
        Assert.True(!(bool)autoApply.GetValue(hooks)!, "Velopack's apply-on-start is off");
    }

    /// <summary>The folder Setup replaces whole and an uninstall removes whole is always Shinji's own (a script check: Inno runs it).</summary>
    [Test]
    public static void The_wizard_installs_only_into_a_folder_of_Shinji_own()
    {
        string script = File.ReadAllText(Path.Combine(TestKit.Repo, "installer", "Shinji.iss"));
        string Body(string name)
        {
            int start = script.IndexOf(name, StringComparison.Ordinal);
            return start < 0 ? "" : script[start..script.IndexOf("\nend;", start, StringComparison.Ordinal)];
        }
        Assert.True(Body("function IsShinjiInstall(").Contains(@"'current\Shinji.exe'", StringComparison.Ordinal),
            "another Velopack app's folder is not Shinji's (Setup would replace it whole)");
        string next = Body("function NextButtonClick(");
        Assert.True(next.Contains("AddBackslash(Dir) + '{#PackId}'", StringComparison.Ordinal), "a general folder (D:\\Games) gets a Shinji folder in it: an uninstall takes only that");
        Assert.True(next.Contains("IsShinjiInstall(DefaultDir(''))", StringComparison.Ordinal), "over an install its folder stays: a move left the old copy running and unlisted");
        Assert.True(Body("procedure KeepInstallFolder(").Contains("DirEdit.Enabled := False", StringComparison.Ordinal), "and the page shows it fixed");
    }

    /// <summary>
    /// The wizard run again over the usual install (%LocalAppData%\Shinji, also Shinji's data folder) moves Shinji's own data
    /// aside while Velopack's Setup replaces the folder whole, and back after: the names the uninstall knows as Shinji's own.
    /// </summary>
    [Test]
    public static void The_wizard_keeps_Shinji_own_data_aside_while_Setup_replaces_the_folder()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "Shinji.sln")))
            root = root.Parent;
        string script = File.ReadAllText(Path.Combine(root!.FullName, "installer", "Shinji.iss"));
        string kept = System.Text.RegularExpressions.Regex.Match(script, @"Names := '([^']*),';").Groups[1].Value;
        var own = InstallPaths.LocalLeftovers(@"D:\Shinji", @"C:\Users\Sam\AppData\Local\Shinji").Select(Path.GetFileName);
        Assert.Equal(string.Join(",", own), kept, "the wizard's list is InstallPaths.LocalNames");
        int aside = script.IndexOf("MoveData(ChosenDir(), Aside)", StringComparison.Ordinal), setup = script.IndexOf("-win-Setup.exe'),", StringComparison.Ordinal),
            back = script.IndexOf("MoveData(Aside, ChosenDir())", StringComparison.Ordinal);
        Assert.True(aside > 0 && aside < setup && setup < back, "aside before Setup runs, back after");
    }

    /// <summary>
    /// Installed elsewhere (Velopack's --installto), Shinji's local data stays behind its folder: the uninstall takes it,
    /// named one by one (the clips, their lists and the settings stay).
    /// </summary>
    [Test]
    public static void A_custom_install_folder_takes_its_local_data_on_uninstall()
    {
        const string local = @"C:\Users\Sam\AppData\Local\Shinji";
        var names = InstallPaths.LocalLeftovers(@"D:\Shinji", local).Select(Path.GetFileName).ToList();
        Assert.Equal("WebView,captions,Share,EditTemp,Replay,Drafts,steam-shots,jit,share-links.json,signed-in.txt", string.Join(",", names), "each of Shinji's own");
        Assert.True(InstallPaths.LocalLeftovers(@"D:\Shinji", local).All(p => p.StartsWith(local + @"\", StringComparison.Ordinal)), "only inside the local folder");
        Assert.Equal(0, InstallPaths.LocalLeftovers(local, local).Count, "the usual install: Velopack removes it all");
        Assert.Equal(10, InstallPaths.LocalLeftovers(local + @"\app", local).Count, "installed inside it: Velopack takes only that folder, the data beside it goes by name");
        Assert.Equal(0, InstallPaths.LocalLeftovers(@"C:\Users\Sam\AppData\Local", local).Count, "an install around it: the same");
        Assert.True(!names.Contains("clips.txt") && !names.Contains("kept.txt") && !names.Contains("marks.txt"), "the clip lists stay, like the clips");
    }

    /// <summary>
    /// A test install (its own package id, the same %LocalAppData%\Shinji and %AppData%\Shinji) is removed without the
    /// real Shinji's sign-ins, drafts, rings and voice phrases going with it.
    /// </summary>
    [Test]
    public static void Only_Shinji_own_uninstall_takes_the_shared_data()
    {
        Assert.True(InstallPaths.TakesSharedData("Shinji"), "Shinji's own uninstall");
        Assert.True(!InstallPaths.TakesSharedData("ShinjiTest"), "a test package");
        Assert.True(!InstallPaths.TakesSharedData("shinji"), "another id, whatever its case");
    }

    [Test]
    public static void Uninstall_stops_only_this_installs_processes()
    {
        var running = new (int Id, string? Path)[]
        {
            (1, @"C:\L\Shinji\current\Shinji.exe"), (2, @"D:\Shinji\bin\64bit\Shinji.exe"), (3, null), (9, @"C:\L\Shinji\current\Shinji.exe"),
        };
        Assert.Equal("1", string.Join(",", InstallPaths.OwnProcesses(@"C:\L\Shinji", running, self: 9)), "this install's, not itself, not another copy");
    }

    /// <summary>An uninstall removes the start-with-Windows entry only when it starts this install (not another copy's).</summary>
    [Test]
    public static void Uninstall_removes_only_its_own_autostart()
    {
        Assert.True(Autostart.PointsInto("\"C:\\L\\Shinji\\Shinji.exe\" --background", @"C:\L\Shinji"), "this install's stub");
        Assert.True(!Autostart.PointsInto("\"D:\\Shinji\\bin\\64bit\\Shinji.exe\" --background", @"C:\L\Shinji"), "another copy");
        Assert.True(!Autostart.PointsInto(null, @"C:\L\Shinji"), "none");
    }

    /// <summary>The installed program runs from current\ beside Velopack's Update.exe; anything else is not installed.</summary>
    [Test]
    public static void The_install_root_is_found_from_where_shinji_runs()
    {
        string root = Path.Combine(Path.GetTempPath(), "shinji-tests", "root-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "current"));
            string exe = Path.Combine(root, "current", "Shinji.exe");
            Assert.Equal(null, InstallPaths.RootFor(exe), "no Update.exe: not installed");
            File.WriteAllBytes(Path.Combine(root, "Update.exe"), []);
            Assert.Equal(root, InstallPaths.RootFor(exe), "installed");
            Assert.Equal(Path.Combine(root, "Shinji.exe"), InstallPaths.StubFor(root), "Start menu and autostart point at the stub");
            Assert.Equal(null, InstallPaths.RootFor(Path.Combine(root, "Shinji.exe")), "the stub itself is not the program");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>Uninstalling removes the whole install folder, so clips must never be kept inside it.</summary>
    [Test]
    public static void Clips_are_never_kept_inside_the_install()
    {
        string root = Path.Combine(Path.GetTempPath(), "shinji-tests", "install-" + Guid.NewGuid().ToString("N"));
        string elsewhere = Path.Combine(Path.GetTempPath(), "shinji-tests", "clips-" + Guid.NewGuid().ToString("N"));
        try
        {
            Assert.True(!ClipOrganizer.Usable(Path.Combine(root, "clips"), root, out _), "inside the install: refused");
            Assert.True(ClipOrganizer.Usable(elsewhere, root, out _), "elsewhere: kept");
            Assert.True(ClipOrganizer.Usable(elsewhere, installRoot: null, out _), "a development build has no install");
        }
        finally
        {
            foreach (string dir in new[] { root, elsewhere })
                if (Directory.Exists(dir))
                    Directory.Delete(dir, recursive: true);
        }
    }
}
