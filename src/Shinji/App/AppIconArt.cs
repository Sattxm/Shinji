using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Shinji.Settings;

namespace Shinji.App;

/// <summary>
/// Shinji's mark (assets/branding/shinji-mark.svg): a broken ring of two arcs with 180-degree symmetry, and an S made of
/// two opposing arcs, on a charcoal plate. Drawn for the settings window, the tray and app.ico (<c>Shinji.exe --write-icon</c>);
/// the geometry is the SVG's, on its 256-unit grid.
/// </summary>
public static class AppIconArt
{
    public static readonly int[] Sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];

    /// <summary>The ring's arcs (start, sweep; degrees clockwise from 3 o'clock): radius 100 around the grid's centre.</summary>
    static readonly (float Start, float Sweep)[] Arcs = [(330f, 90f), (150f, 90f)];

    /// <summary>The ring, its centre line on <paramref name="box"/> (the circle of radius 100 on the 256 grid).</summary>
    public static void DrawRing(Graphics g, Pen pen, RectangleF box)
    {
        pen.StartCap = pen.EndCap = LineCap.Round;
        foreach (var (start, sweep) in Arcs)
            g.DrawArc(pen, box, start, sweep);
    }

    /// <summary>
    /// The S on the 256-unit grid mapped onto <paramref name="grid"/>: an arc of radius 40 around (128, 88) from the right
    /// round the top to the centre, then one around (128, 168) from the centre round the bottom to the left.
    /// </summary>
    public static void DrawS(Graphics g, Pen pen, RectangleF grid)
    {
        float k = grid.Width / 256f;
        RectangleF Around(float cx, float cy) => new(grid.X + (cx - 40) * k, grid.Y + (cy - 40) * k, 80 * k, 80 * k);
        pen.StartCap = pen.EndCap = LineCap.Round;
        using var path = new GraphicsPath();
        path.AddArc(Around(128, 88), 2.86f, -272.86f);
        path.AddArc(Around(128, 168), 270f, 272.86f);
        g.DrawPath(pen, path);
    }

    /// <summary>The ring's box for a 256-unit grid placed at <paramref name="grid"/>.</summary>
    public static RectangleF RingBox(RectangleF grid)
    {
        float k = grid.Width / 256f;
        return new RectangleF(grid.X + 28 * k, grid.Y + 28 * k, 200 * k, 200 * k);
    }

    public const uint Ivory = 0xF2EFF7;

    public static Bitmap Draw(int size, uint accent)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);
        float w = size - 1;
        using (var plate = GdiShapes.Rounded(new RectangleF(0, 0, w, w), size * 0.21f))
        {
            using var fill = new SolidBrush(TrayMenu.Rgb(ThemeColors.BrandPlate));
            g.FillPath(fill, plate);
        }
        // The mark at 80% of the plate; small sizes use the heavier tray strokes (shinji-tray.svg) to stay legible.
        var grid = new RectangleF(size * 0.1f, size * 0.1f, size * 0.8f, size * 0.8f);
        float k = grid.Width / 256f;
        bool small = size <= 32;
        using (var ring = new Pen(TrayMenu.Rgb(accent), (small ? 26 : 15) * k))
            DrawRing(g, ring, RingBox(grid));
        using (var s = new Pen(TrayMenu.Rgb(Ivory), (small ? 30 : 19) * k))
            DrawS(g, s, grid);
        return bmp;
    }

    /// <summary>An .ico file (PNG frames) with the mark at every size in <see cref="Sizes"/>.</summary>
    public static byte[] Ico(uint accent = ThemeColors.Brand)
    {
        var frames = Sizes.Select(s =>
        {
            using var bmp = Draw(s, accent);
            using var png = new MemoryStream();
            bmp.Save(png, ImageFormat.Png);
            return png.ToArray();
        }).ToList();
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write((ushort)0);
        w.Write((ushort)1);
        w.Write((ushort)Sizes.Length);
        int offset = 6 + 16 * Sizes.Length;
        for (int i = 0; i < Sizes.Length; i++)
        {
            byte side = (byte)(Sizes[i] >= 256 ? 0 : Sizes[i]);
            w.Write(side);
            w.Write(side);
            w.Write((byte)0);
            w.Write((byte)0);
            w.Write((ushort)1);
            w.Write((ushort)32);
            w.Write((uint)frames[i].Length);
            w.Write((uint)offset);
            offset += frames[i].Length;
        }
        foreach (var f in frames)
            w.Write(f);
        w.Flush();
        return ms.ToArray();
    }

}
