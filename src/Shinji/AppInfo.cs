using System.Reflection;
using System.Text.RegularExpressions;

namespace Shinji;

/// <summary>Every name the app registers with Windows, in one place so a rename is a single edit.</summary>
public static class AppInfo
{
    public const string Name = "Shinji";
    public const string EngineMutex = @"Local\Shinji.Engine";

    /// <summary>
    /// The engine's one-at-a-time lock: a test run with a pipe of its own (SHINJI_PIPE) has a lock of its own too, so it
    /// runs beside the installed Shinji instead of handing over to it.
    /// </summary>
    public static string EngineLock(string? pipe) => string.IsNullOrEmpty(pipe) ? EngineMutex : $"{EngineMutex}.{pipe}";
    public const string SettingsMutex = @"Local\Shinji.Settings";
    public const string SettingsShowEvent = @"Local\Shinji.Settings.Show";
    /// <summary>
    /// The engine's pipe in this Windows session, like its lock (Local\): pipe names are shared by the whole PC, so with
    /// one name a second person signed in at the same time had a Shinji whose window could not reach its engine.
    /// </summary>
    public static string PipeName { get; } = PipeFor(System.Diagnostics.Process.GetCurrentProcess().SessionId);

    public static string PipeFor(int session) => $"Shinji.{session}";
    public const string RunValueName = "Shinji";
    /// <summary>
    /// Shinji's public help page (issues, discussions). Empty until the project publishes one: the help tile and the
    /// support page then show nothing rather than sending people to another project's community.
    /// </summary>
    public const string DiscordUrl = "";
    /// <summary>The project's support page. Empty: Shinji asks for no donations; the page keeps only its report tools.</summary>
    public const string DonateUrl = "";
    /// <summary>
    /// The GitHub repository whose releases carry Shinji's own signed updates ("https://github.com/owner/repo"). Empty
    /// until Shinji publishes releases: no update is looked for, and nothing is ever fetched from the upstream project.
    /// </summary>
    public const string ReleaseRepository = "";
    /// <summary>Shinji is a modified version of Kairos (GPL-2.0-or-later); its upstream, for the About text and notices.</summary>
    public const string UpstreamProject = "Kairos 1.2.1 by BasilForge (https://github.com/BasilForge/Kairos, commit fb2a125)";

    /// <summary>The full version, a prerelease part included ("1.0.0-beta.1"), without the build details after "+".</summary>
    public static string Version { get; } =
        (typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0").Split('+')[0];

    /// <summary>A version as people read it: "1.0.0-beta.3" is "1.0.0 beta 3" in their language; any other stays as it is.</summary>
    public static string Display(string version) => Regex.Match(version, @"^(\d+\.\d+\.\d+)-beta\.(\d+)$") is { Success: true } m
        ? App.Text.Format("version.beta", m.Groups[1].Value, m.Groups[2].Value)
        : version;
}
