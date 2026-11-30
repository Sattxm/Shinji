// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji. Copyright (C) 2026 The Shinji developers.
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Shinji.Settings;

namespace Shinji.Ui;

/// <summary>
/// The Home page's wallpaper (spec §19, §25, §34). Only local images are ever shown: one the user imported (copied into
/// Shinji's data folder so it survives the original moving), else one staged beside the program for a personal build.
/// Nothing is downloaded and nothing is generated in its place: without an image, Home shows its neutral background.
/// An image is decoded once, at most <see cref="MaxDecodeWidth"/> wide, frozen and kept until it changes on disk.
/// </summary>
public static class HomeWallpaper
{
    /// <summary>Decode width cap: sharp on a 1440p window's stage, a fraction of a 4K PNG's memory.</summary>
    public const int MaxDecodeWidth = 2560;

    /// <summary>Largest file accepted (a wallpaper, not a photo library).</summary>
    public const long MaxBytes = 60L * 1024 * 1024;

    static readonly string[] Extensions = [".png", ".jpg", ".jpeg", ".webp", ".bmp"];

    /// <summary>Where imported wallpapers are kept: %LOCALAPPDATA%\Shinji\wallpapers.</summary>
    public static string Folder => Path.Combine(SettingsStore.AppDataDir, "wallpapers");

    /// <summary>The staged wallpapers of a personal build, beside the program (ASSET_MANIFEST.md), in their documented order.</summary>
    public static readonly string[] Staged = ["shinji-captain-01.png", "shinji-captain-02.png", "shinji-captain-03.png"];

    static (string Path, DateTime Written, BitmapSource Image)? _cached;
    static readonly object Gate = new();

    /// <summary>The file Home shows for these settings, or null (neutral background).</summary>
    public static string? Resolve(AppearanceSettings a)
    {
        if (!a.WallpaperEnabled)
            return null;
        if (a.Wallpaper is { Length: > 0 } chosen)
            return File.Exists(chosen) ? chosen : null; // an imported copy deleted by hand: neutral, never a substitute
        string staged = Path.Combine(AppContext.BaseDirectory, "wallpapers", Staged[0]);
        return File.Exists(staged) ? staged : null;
    }

    /// <summary>The decoded picture (cached), or null when there is none or it cannot be read.</summary>
    public static ImageSource? Load(AppearanceSettings a)
    {
        string? path = Resolve(a);
        if (path == null)
            return null;
        try
        {
            var written = File.GetLastWriteTimeUtc(path);
            lock (Gate)
            {
                if (_cached is { } c && c.Path == path && c.Written == written)
                    return c.Image;
            }
            var image = Decode(path);
            lock (Gate)
                _cached = (path, written, image);
            return image;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException
                                       or System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            Engine.ObsLog.Warn($"wallpaper: {Path.GetFileName(path)} could not be read: {e.Message}");
            return null;
        }
    }

    static BitmapSource Decode(string path)
    {
        // Read the size first (no pixels), then decode at most MaxDecodeWidth wide: a 4K PNG is not held at full size.
        int width;
        using (var probe = File.OpenRead(path))
            width = BitmapFrame.Create(probe, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).PixelWidth;
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad; // the file is not kept open
        image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        image.UriSource = new Uri(path, UriKind.Absolute);
        if (width > MaxDecodeWidth)
            image.DecodePixelWidth = MaxDecodeWidth;
        image.EndInit();
        image.Freeze();
        return image;
    }

    /// <summary>Why a file cannot be a wallpaper (null: it can).</summary>
    public static string? Problem(string path)
    {
        if (!File.Exists(path))
            return App.Text.Get("wallpaper.missing");
        if (!Extensions.Contains(Path.GetExtension(path).ToLowerInvariant()))
            return App.Text.Get("wallpaper.format");
        if (new FileInfo(path).Length > MaxBytes)
            return App.Text.Get("wallpaper.tooLarge");
        return null;
    }

    /// <summary>
    /// Copies the image into <see cref="Folder"/> (the original is only read) and returns the copy's path. The copy keeps
    /// the picture exactly as given: no resizing, cropping or filtering is written into it.
    /// </summary>
    public static string Import(string source)
    {
        if (Problem(source) is { } why)
            throw new InvalidOperationException(why);
        Directory.CreateDirectory(Folder);
        string name = Path.GetFileNameWithoutExtension(source);
        foreach (char ch in Path.GetInvalidFileNameChars())
            name = name.Replace(ch, '_');
        string target = Path.Combine(Folder, $"{name}-{DateTime.UtcNow:yyyyMMddHHmmss}{Path.GetExtension(source).ToLowerInvariant()}");
        File.Copy(source, target, overwrite: false);
        return target;
    }
}
