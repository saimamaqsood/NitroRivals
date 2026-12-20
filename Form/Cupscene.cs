using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace NitroRivals.Forms;

/// <summary>Extra scenery drawn only during Championship Cup races.</summary>
internal static partial class Scene3D
{
    public static bool IsCup;

    // Soft, pretty sunset sky and city skyline
    private static void CupSky(Size size)
    {
        float horizon = (float)_horizon;
        var area = new RectangleF(0, 0, size.Width, horizon + 20);
        using (var sky = new LinearGradientBrush(
                   new PointF(0, 0),
                   new PointF(0, horizon + 21),
                   Color.Black,
                   Color.Black))
        {
            sky.InterpolationColors = new ColorBlend(4)
            {
                Colors = new[]
                {
                    Color.FromArgb(34, 28, 78),
                    Color.FromArgb(124, 72, 138),
                    Color.FromArgb(236, 138, 132),
                    Color.FromArgb(255, 214, 156)
                },
                Positions = new[] { 0f, 0.42f, 0.78f, 1f }
            };
            _g.FillRectangle(sky, area);
        }

        using var wall = new SolidBrush(Color.FromArgb(28, 24, 56));
        using var window = new SolidBrush(Color.FromArgb(255, 224, 146));
        for (int i = 0; i * 48 < size.Width; i++)
        {
            float x = i * 48, h = 35 + i * 53 % 75, top = horizon + 20 - h;
            _g.FillRectangle(wall, x, top, 42, h);
            for (float wy = top + 8; wy < horizon; wy += 14)
                for (int k = 0; k < 3; k++)
                    if ((i + k + (int)wy) % 3 == 0)
                        _g.FillRectangle(window, x + 7 + k * 12, wy, 5, 6);
        }
    }

    // Grandstands, cheering audience and floodlights on both sides
    private static void CupSide(double z0, double seg, double time)
    {
        double near = Math.Max(z0, _camZ + 2.1), z1 = z0 + seg;
        if (near >= z1) return;
        int index = (int)(z0 / seg);
        Color[] shirts = { Color.Cyan, Color.Yellow, Color.HotPink, Color.Lime, Color.Orange, Color.White };

        foreach (int side in new[] { -1, 1 })
        {
            Poly(index % 2 == 0 ? Color.FromArgb(37, 42, 92) : Color.FromArgb(46, 52, 108),
                At(side * 10, 1.4, near), At(side * 15, 5.6, near), At(side * 15, 5.6, z1), At(side * 10, 1.4, z1));

            if (z0 - _camZ < 120)
                for (int row = 2; row >= 0; row--)
                    for (int k = 0; k < 2; k++)
                    {
                        double z = z0 + 1 + k * 2;
                        double x = side * (10.6 + row * 1.6);
                        double jump = 0.25 * Math.Abs(Math.Sin(time * 6 + index + row * 2 + k));
                        double y = 2.2 + row * 1.35 + jump;
                        Color shirt = shirts[Math.Abs(index * 3 + row + k * 2 + side) % shirts.Length];
                        Line(shirt, 0.18, At(x, y, z), At(x - 0.5, y + 0.8, z));   // raised arms
                        Line(shirt, 0.18, At(x, y, z), At(x + 0.5, y + 0.8, z));
                        Disc(shirt, At(x, y, z), 0.38);
                        Disc(Color.FromArgb(255, 209, 168), At(x, y + 0.55, z), 0.24);
                    }

            if (index % 5 == 0)
            {
                Line(Color.Gainsboro, 0.18, At(side * 9.8, 0, z0), At(side * 9.8, 9, z0));
                Disc(Color.FromArgb(60, 255, 245, 200), At(side * 9.8, 9, z0), 1.5);
                Disc(Color.FromArgb(255, 251, 230), At(side * 9.8, 9, z0), 0.5);
            }
        }
    }

    // Black banner with gold text above the gates
    private static void CupBanner(double z)
    {
        if (z - _camZ < 9.0 || !Project(At(0, 9, z), out var p)) return;
        float w = Math.Max(60f, Px(13, z)), h = Math.Max(10f, Px(1.8, z));
        var board = new RectangleF(p.X - w / 2, p.Y - h / 2, w, h);

        _g.SmoothingMode = SmoothingMode.AntiAlias;
        _g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        using var back = new SolidBrush(Color.Black);
        using var border = new Pen(Color.Gold, 2);
        using var font = new Font("Segoe UI", Math.Max(4f, Math.Min(h * 0.55f, w / 13f)), FontStyle.Bold, GraphicsUnit.Pixel);
        using var goldText = new SolidBrush(Color.Gold);
        using var centre = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        _g.FillRectangle(back, board);
        _g.DrawRectangle(border, board.X, board.Y, board.Width, board.Height);
        _g.DrawString("CHAMPIONSHIP CUP", font, goldText, board, centre);
    }
}