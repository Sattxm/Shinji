using Shinji.Engine;
using Shinji.Engine.Filters;
using Shinji.Settings;

namespace Shinji.App;

/// <summary>
/// The game filters' files kept right (<see cref="FilterFiles"/>): put back or brought up to date at each start for the
/// games that have them on (not while one runs: its DLL is in use), and taken off every game when Shinji is uninstalled.
/// </summary>
public static class GameFilters
{
    /// <summary>Shinji's copy of the filters (ShinjiFilters64.dll, ShinjiFilters32.dll, Shinji.fx), beside its program.</summary>
    public static string Assets => Path.Combine(AppContext.BaseDirectory, "filters");

    /// <summary>The program whose presence our copy checks: the installed stub (gone after an uninstall), else this exe.</summary>
    public static string ShinjiExe => InstallPaths.LaunchExe;

    /// <summary>Whether the game's program runs now (by name, from one snapshot: nothing is opened).</summary>
    public static bool Running(string exe)
    {
        string name = Path.GetFileNameWithoutExtension(exe);
        return ProcessList.Any((_, n) => n.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Whether in-game filters can be put beside games at all. Shinji ships without the injected ReShade build (its
    /// grading runs on recorded footage instead, never inside a game: SHINJI_MASTER_SPEC.md §15, §38), so this is false
    /// unless a developer stages those DLLs by hand. Taking filters off a game (<see cref="Repair"/>, <see cref="RemoveAll"/>)
    /// always works, so folders an older install touched can be put back as they were.
    /// </summary>
    public static bool Available =>
        File.Exists(Path.Combine(Assets, "ShinjiFilters64.dll")) && File.Exists(Path.Combine(Assets, "ShinjiFilters32.dll"));

    /// <summary>Puts the filters in place for one game (true when they are there). False for a game that is gone, a protected or taken folder.</summary>
    public static bool Put(FilteredGame game, int toggleKey)
    {
        if (!Available)
            return false;
        if (!File.Exists(game.Exe) || GameBinary.Read(game.Exe) is not { Api: not GraphicsApi.Vulkan } binary)
            return false;
        return FilterFiles.Put(game.Exe, binary, Assets, ShinjiExe, game.Values(), toggleKey, game.TakeOver);
    }

    /// <summary>
    /// At start: each game with filters on gets missing files back and an older DLL replaced; one turned off while it ran,
    /// or taken off the list while it ran (<see cref="FilterSettings.Leftovers"/>), loses what its DLL kept there. Games
    /// that run now wait for the next start.
    /// </summary>
    public static void Repair(FilterSettings settings)
    {
        foreach (var game in settings.Games.Where(g => File.Exists(g.Exe) && !Running(g.Exe)))
        {
            try
            {
                // A game on the online list since it was added never gets them again (its row offers only X)
                if (!game.On || FilterGuard.Check(game.Exe) == GameGuard.Online)
                    FilterFiles.Remove(game.Exe);
                else if (!Put(game, settings.ToggleKey))
                    ObsLog.Info($"filters: {Path.GetFileName(game.Exe)} could not be brought up to date (protected, taken or not readable)");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                ObsLog.Warn($"filters: {Path.GetFileName(game.Exe)}: {e.Message}");
            }
        }
        // shortcut: the list is pruned by the window (the next X), not here: the engine never writes the settings, and a
        // leftover already taken off costs one look for a file at each start
        foreach (string exe in Unlisted(settings).Where(e => File.Exists(e) && !Running(e)))
            Quiet(exe, () => FilterFiles.Remove(exe));
    }

    /// <summary>Uninstall: every game's folder back as it was (a running game keeps its DLL, which then loads no effects: Shinji is gone).</summary>
    public static void RemoveAll(FilterSettings settings)
    {
        foreach (string exe in settings.Games.Select(g => g.Exe).Concat(Unlisted(settings)))
            Quiet(exe, () => FilterFiles.Remove(exe));
    }

    /// <summary>The leftovers no listed game has taken back (listed again, its files are its row's).</summary>
    static IEnumerable<string> Unlisted(FilterSettings settings) =>
        settings.Leftovers.Where(exe => !settings.Games.Any(g => string.Equals(g.Exe, exe, StringComparison.OrdinalIgnoreCase)));

    static void Quiet(string exe, Action step)
    {
        try
        {
            step();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ObsLog.Warn($"filters: {Path.GetFileName(exe)}: {e.Message}");
        }
    }
}
