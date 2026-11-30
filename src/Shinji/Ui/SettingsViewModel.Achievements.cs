using System.Windows.Input;
using Shinji.Engine.Filters;

namespace Shinji.Ui;

/// <summary>Which of the Gaming page's pages shows: its hub (a row a feature) or one feature's own page.</summary>
public enum GamingView { Hub, Colours, Filters, Trophies, Achievements }

/// <summary>The Gaming page's pages, and its Steam achievements card (<see cref="AchievementsCard"/>): only where Steam is installed.</summary>
public sealed partial class SettingsViewModel
{
    /// <summary>The render harness: a card seeded with a made-up game.</summary>
    internal static Func<AchievementsCard>? AchievementsForRender;

    public AchievementsCard Achievements => field ??= AchievementsForRender?.Invoke()
        ?? new AchievementsCard(run => System.Windows.Application.Current?.Dispatcher.BeginInvoke(run), SendAsync);

    /// <summary>
    /// The inherited Steam achievement editor (unlock or lock any achievement) is off in Shinji: it is outside Shinji's scope
    /// and editing achievements can break the store's terms. Trophy notifications, which only read them, stay.
    /// The development renders still show it with made-up games (<see cref="AchievementsForRender"/>).
    /// </summary>
    public const bool AchievementEditorEnabled = false;

    public bool AchievementsAvailable => AchievementsForRender != null
        || (AchievementEditorEnabled && (_steamInstalled ??= GameLibrary.SteamFolder() != null));

    /// <summary>In-game filters can be put beside games (<see cref="App.GameFilters.Available"/>): false in Shinji's builds.</summary>
    public bool FiltersAvailable => App.GameFilters.Available;
    bool? _steamInstalled;

    /// <summary>The page showing; the achievements card reads its games only while its own page shows, and lets its game go after.</summary>
    public GamingView GamingView
    {
        get;
        set
        {
            if (value == GamingView.Filters && !FiltersAvailable || value == GamingView.Achievements && !AchievementsAvailable)
                value = GamingView.Hub; // a feature Shinji ships without opens its hub instead
            if (value == field)
                return;
            if (field == GamingView.Achievements)
                Achievements.Leave();
            field = value;
            if (value == GamingView.Achievements && AchievementsAvailable)
                Achievements.Show();
            Raise(nameof(GamingView), nameof(OnGamingHub));
        }
    }

    public bool OnGamingHub => GamingView == GamingView.Hub;

    /// <summary>A hub row, or the back arrow (<see cref="GamingView.Hub"/>): the view or its name.</summary>
    public ICommand OpenGamingCommand => field ??= new RelayCommand(p =>
        GamingView = p as GamingView? ?? Enum.Parse<GamingView>(p?.ToString() ?? nameof(GamingView.Hub)));

    /// <summary>The window shows a page (or closes: false): the Gaming page always opens on its hub.</summary>
    public void GamingPageShown(bool shown)
    {
        GamingView = GamingView.Hub;
        if (!shown)
            _installed = null; // "Add a game" reads the installed games again on the next visit (one installed since shows)
    }
}
