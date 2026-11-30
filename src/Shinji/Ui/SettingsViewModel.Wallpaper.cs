// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji. Copyright (C) 2026 The Shinji developers.
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Shinji.Settings;

namespace Shinji.Ui;

/// <summary>Appearance: Shinji's three built-in looks and the Home wallpaper (spec §33).</summary>
public sealed partial class SettingsViewModel
{
    /// <summary>The built-in look worn (captain-purple, captain-gold, obsidian), or "custom".</summary>
    public string ThemePreset => ThemeChoice.IsCustom(_s.Appearance) ? "custom" : ThemeChoice.BuiltInSeed(_s.Appearance.Theme).Id switch
    {
        "captain-gold" => "captain-gold",
        "obsidian" => "obsidian",
        _ => "captain-purple",
    };

    ICommand? _themePresetCommand;

    /// <summary>Wears a built-in look at once (no restart): its parameter is the look's id.</summary>
    public ICommand ThemePresetCommand => _themePresetCommand ??= new RelayCommand(p =>
    {
        string id = p?.ToString() switch { "captain-gold" => "captain-gold", "obsidian" => "obsidian", _ => "shinji" };
        Set(() =>
        {
            _s.Appearance.Theme = id;
            _s.Appearance.Second = null;
        });
        ApplyTheme(now: true);
    });

    // ------------------------------------------------------------------ Home wallpaper

    /// <summary>The decoded wallpaper for Home's stage (cached, decoded once); null: the neutral background.</summary>
    public ImageSource? HomeWallpaperImage => HomeWallpaper.Load(_s.Appearance);

    public bool HasHomeWallpaper => HomeWallpaperImage != null;

    /// <summary>
    /// Home's stage shows the wallpaper only while there is no live picture: never behind a capture preview (spec §26),
    /// and the preview's own layer keeps its full GPU budget.
    /// </summary>
    public bool ShowHomeWallpaper => Preview == null && HasHomeWallpaper;

    /// <summary>The file shown, for the card's line ("none" when Home shows its neutral background).</summary>
    public string WallpaperName => HomeWallpaper.Resolve(_s.Appearance) is { } path ? Path.GetFileName(path) : App.Text.Get("wallpaper.none");

    public bool WallpaperEnabled
    {
        get => _s.Appearance.WallpaperEnabled;
        set => Set(() => _s.Appearance.WallpaperEnabled = value);
    }

    public double WallpaperOpacity
    {
        get => _s.Appearance.WallpaperOpacity;
        set => Set(() => _s.Appearance.WallpaperOpacity = value);
    }

    public double WallpaperBrightness
    {
        get => _s.Appearance.WallpaperBrightness;
        set => Set(() => _s.Appearance.WallpaperBrightness = value);
    }

    /// <summary>The black veil that lowers the picture's brightness (1 - brightness), so text over it stays readable.</summary>
    public double WallpaperDim => 1 - _s.Appearance.WallpaperBrightness;

    /// <summary>"right", "left" or "center": where the picture's subject sits, so Home's actions keep to the other side.</summary>
    public string WallpaperAnchor
    {
        get => _s.Appearance.WallpaperAnchor;
        set => Set(() => _s.Appearance.WallpaperAnchor = value);
    }

    public HorizontalAlignment WallpaperAlignment => _s.Appearance.WallpaperAnchor switch
    {
        "left" => HorizontalAlignment.Left,
        "center" => HorizontalAlignment.Center,
        _ => HorizontalAlignment.Right,
    };

    /// <summary>The readability gradient runs from the side Home's actions sit on (the side away from the subject).</summary>
    public Point WallpaperFadeStart => _s.Appearance.WallpaperAnchor == "left" ? new Point(1, 0) : new Point(0, 0);
    public Point WallpaperFadeEnd => _s.Appearance.WallpaperAnchor == "left" ? new Point(0, 0) : new Point(1, 0);

    ICommand? _chooseWallpaperCommand, _removeWallpaperCommand, _wallpaperAnchorCommand;

    /// <summary>Picks a local image and keeps a copy of it as Home's wallpaper.</summary>
    public ICommand ChooseWallpaperCommand => _chooseWallpaperCommand ??= new RelayCommand(_ =>
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = $"{App.Text.Get("wallpaper.images")}|*.png;*.jpg;*.jpeg;*.webp;*.bmp",
            CheckFileExists = true,
        };
        if (dialog.ShowDialog() != true)
            return;
        try
        {
            string copy = HomeWallpaper.Import(dialog.FileName);
            Set(() =>
            {
                _s.Appearance.Wallpaper = copy;
                _s.Appearance.WallpaperEnabled = true;
            });
        }
        catch (Exception e) when (e is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(e.Message, App.Text.Get("wallpaper.title"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    });

    /// <summary>Home goes back to its neutral background (or a staged wallpaper); the imported copy stays on disk.</summary>
    public ICommand RemoveWallpaperCommand => _removeWallpaperCommand ??= new RelayCommand(_ => Set(() => _s.Appearance.Wallpaper = null),
        _ => _s.Appearance.Wallpaper != null);

    public ICommand WallpaperAnchorCommand => _wallpaperAnchorCommand ??= new RelayCommand(p => WallpaperAnchor = p?.ToString() ?? "right");
}
