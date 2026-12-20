using System.Drawing.Drawing2D;

namespace NitroRivals.Forms;

/// <summary>Career scenery changes the view while the road geometry stays in Track.</summary>
internal sealed class CareerScenery
{
    private enum Landscape { City, Coast, Canyon, Forest, Snow, Industrial, Neon, Storm, Aurora, Stadium }

    private static readonly CareerScenery[] Levels =
    {
        new("City Sunrise",      Landscape.City,       "#426C9D", "#F5AA86", "#525568", "#6998AF", "#98586C", "#FF9772"),
        new("Coastal Morning",   Landscape.Coast,      "#227BB3", "#BBF0F0", "#378594", "#51A9A6", "#DFEDF2", "#69E7D9"),
        new("Red Canyon",        Landscape.Canyon,     "#B95C42", "#FBD08B", "#A46746", "#C68956", "#9E5A4A", "#FFAF5E"),
        new("Forest Mist",       Landscape.Forest,     "#467B6F", "#B9CEAA", "#42655C", "#4D866C", "#647A51", "#B8E4AB"),
        new("Snow Summit",       Landscape.Snow,       "#669CD0", "#E8F5FF", "#9DAFCA", "#90B6D5", "#E1F1FA", "#A8EEFF"),
        new("Industrial Sunset", Landscape.Industrial, "#55374E", "#F3A058", "#585366", "#9C7554", "#745970", "#FFA95D"),
        new("Neon Midnight",     Landscape.Neon,      "#121836", "#582D82", "#292749", "#5164A1", "#843EA7", "#F070E9"),
        new("Thunder City",      Landscape.Storm,     "#202A3D", "#8193A9", "#415266", "#536881", "#64778D", "#B4DAFF"),
        new("Aurora Night",      Landscape.Aurora,    "#0C2345", "#4BA4A1", "#234456", "#477E87", "#478289", "#84FFCB"),
        new("Golden Finale",     Landscape.Stadium,   "#53204A", "#E69D4A", "#553746", "#B28152", "#B04E58", "#FFD681")
    };

    private const int Width = 1100;
    private const int Horizon = 264;
    private readonly Landscape _landscape;
    private readonly Color _top;
    private readonly Color _haze;
    private readonly Color _ground;
    private readonly Lazy<Bitmap> _backdrop;

    private CareerScenery(string name, Landscape landscape, string top, string haze, string ground,
        string shoulder, string barrier, string accent)
    {
        Name = name;
        _landscape = landscape;
        _top = ColorTranslator.FromHtml(top);
        _haze = ColorTranslator.FromHtml(haze);
        _ground = ColorTranslator.FromHtml(ground);
        Shoulder = ColorTranslator.FromHtml(shoulder);
        Barrier = ColorTranslator.FromHtml(barrier);
        Accent = ColorTranslator.FromHtml(accent);
        Asphalt = Color.FromArgb((62 * 4 + _ground.R) / 5, (71 * 4 + _ground.G) / 5, (88 * 4 + _ground.B) / 5);
        _backdrop = new Lazy<Bitmap>(BuildBackdrop);
    }

    public string Name { get; }
    public Color Shoulder { get; }
    public Color Barrier { get; }
    public Color Accent { get; }
    public Color Asphalt { get; }
    public bool IsFinale => _landscape == Landscape.Stadium;
    public static CareerScenery ForLevel(int level) => Levels[Math.Clamp(level, 1, Levels.Length) - 1];

    public void DrawBackdrop(Graphics g, Size size, float horizon)
    {
        int skyHeight = Math.Max(1, (int)Math.Ceiling(horizon));
        g.DrawImage(_backdrop.Value, new Rectangle(0, 0, size.Width, skyHeight));
        if (skyHeight >= size.Height) return;
        var terrain = new Rectangle(0, skyHeight, size.Width, size.Height - skyHeight);
        using var fill = new LinearGradientBrush(terrain, _ground, ControlPaint.Dark(_ground, 0.22f), 90);
        g.FillRectangle(fill, terrain);
    }

    public void DrawWeather(Graphics g, Size size, double time)
    {
        if (_landscape is not (Landscape.Storm or Landscape.Snow)) return;
        var state = g.Save();
        g.SetClip(new Rectangle(Point.Empty, size), CombineMode.Intersect);
        bool rain = _landscape == Landscape.Storm;
        using var rainPen = new Pen(Color.FromArgb(68, Accent), 1.1f);
        using var snow = new SolidBrush(Color.FromArgb(155, Color.White));
        for (int i = 0; i < (rain ? 100 : 55); i++)
        {
            float rate = 0.8f + (i % 9) * 0.06f;
            float x = (float)((i * 181 + time * (rain ? 145 : 19) * rate) % Math.Max(1, size.Width));
            float y = (float)((i * 101 + time * (rain ? 830 : 58) * rate) % Math.Max(1, size.Height));
            if (rain)
                g.DrawLine(rainPen, x, y, x - 9 - rate * 4, y - 20 - rate * 7);
            else
                g.FillEllipse(snow, x, y, 1 + i % 3, 1 + i % 3);
        }
        g.Restore(state);
    }

    private Bitmap BuildBackdrop()
    {
        var bitmap = new Bitmap(Width, Horizon + 1);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var sky = new LinearGradientBrush(new Rectangle(0, 0, Width, Horizon + 1), _top, _haze, 90))
            g.FillRectangle(sky, 0, 0, Width, Horizon + 1);
        var random = new Random((int)_landscape + 32);
        switch (_landscape)
        {
            case Landscape.City:
                Sun(g, 770, 122, 46);
                CloudBand(g, 105, Color.FromArgb(85, Color.PeachPuff));
                Skyline(g, random, Color.FromArgb(69, 76, 111), Color.FromArgb(92, 102, 136), 32, 20, false);
                Skyline(g, random, Color.FromArgb(41, 49, 78), Accent, 49, 50, true);
                break;
            case Landscape.Coast:
                Sun(g, 852, 91, 37);
                CloudBand(g, 108, Color.FromArgb(120, Color.White));
                Ridge(g, random, 210, 68, 130, Color.FromArgb(60, 134, 151));
                using (var water = new SolidBrush(_ground))
                    g.FillRectangle(water, 0, 211, Width, 54);
                using (var shimmer = new Pen(Color.FromArgb(128, Accent), 1))
                    for (int i = 0; i < 32; i++)
                    {
                        int x = random.Next(Width), y = random.Next(214, Horizon);
                        g.DrawLine(shimmer, x, y, x + random.Next(12, 92), y);
                    }
                Palm(g, 72, Horizon, 92);
                Palm(g, 1014, Horizon, 116);
                Palm(g, 963, Horizon, 64);
                break;
            case Landscape.Canyon:
                Sun(g, 816, 111, 53);
                Ridge(g, random, Horizon, 83, 140, Color.FromArgb(185, 88, 56));
                Mesas(g, random);
                break;
            case Landscape.Forest:
                Ridge(g, random, Horizon, 76, 105, Color.FromArgb(117, 157, 139));
                Ridge(g, random, Horizon, 64, 74, Color.FromArgb(75, 124, 105));
                CloudBand(g, 196, Color.FromArgb(78, Color.Azure));
                Pines(g, random, Color.FromArgb(38, 89, 78), 24, 42, 102);
                Pines(g, random, Color.FromArgb(29, 64, 55), 42, 37, 135);
                break;
            case Landscape.Snow:
                Sun(g, 805, 77, 39);
                Ridge(g, random, Horizon, 128, 120, Color.FromArgb(100, 133, 177));
                SnowPeaks(g, random);
                Pines(g, random, Color.FromArgb(51, 81, 110), 32, 16, 49);
                break;
            case Landscape.Industrial:
                Sun(g, 794, 147, 57);
                CloudBand(g, 114, Color.FromArgb(90, Color.MistyRose));
                Skyline(g, random, Color.FromArgb(74, 51, 73), Accent, 63, 18, false);
                Factories(g);
                break;
            case Landscape.Neon:
                Stars(g, random, 95);
                Sun(g, 810, 110, 46);
                Skyline(g, random, Color.FromArgb(56, 38, 96), Color.MediumSlateBlue, 23, 30, false);
                Skyline(g, random, Color.FromArgb(21, 24, 48), Accent, 53, 69, true);
                using (var neon = new Pen(Color.FromArgb(175, 103, 245, 254), 2))
                    for (int x = 61; x < Width; x += 157)
                        g.DrawRectangle(neon, x, Horizon - 54 - x % 32, 28, 9);
                break;
            case Landscape.Storm:
                CloudBand(g, 63, Color.FromArgb(180, 35, 42, 62));
                CloudBand(g, 114, Color.FromArgb(125, 59, 72, 90));
                using (var bolt = new Pen(Color.FromArgb(203, Accent), 2.5f))
                    g.DrawLines(bolt, new Point[] { new(808, 65), new(775, 121), new(814, 111), new(783, 161) });
                Skyline(g, random, Color.FromArgb(50, 65, 86), Color.FromArgb(154, 186, 211), 62, 28, true);
                break;
            case Landscape.Aurora:
                Stars(g, random, 120);
                Aurora(g);
                Ridge(g, random, Horizon, 72, 126, Color.FromArgb(40, 75, 99));
                Pines(g, random, Color.FromArgb(23, 52, 67), 30, 23, 68);
                break;
            case Landscape.Stadium:
                Stars(g, random, 60);
                Stadium(g, random);
                break;
        }
        return bitmap;
    }

    private void Sun(Graphics g, int x, int y, int radius)
    {
        using var halo = new SolidBrush(Color.FromArgb(50, Accent));
        using var sun = new SolidBrush(Color.FromArgb(228, _landscape == Landscape.Neon ? Accent : Color.LemonChiffon));
        g.FillEllipse(halo, x - radius * 1.2f, y - radius * 1.2f, radius * 2.4f, radius * 2.4f);
        g.FillEllipse(sun, x - radius, y - radius, radius * 2, radius * 2);
    }

    private static void CloudBand(Graphics g, int y, Color color)
    {
        using var brush = new SolidBrush(color);
        for (int i = 0; i < 8; i++)
            g.FillEllipse(brush, i * 202 - 104, y + (i * 23 % 38), 275 - i % 3 * 52, 18 + i % 3 * 12);
    }

    private static void Skyline(Graphics g, Random random, Color shape, Color lights, int spacing, int minHeight,
        bool windows)
    {
        using var building = new SolidBrush(shape);
        using var window = new SolidBrush(Color.FromArgb(145, lights));
        for (int x = -10; x < Width; x += spacing)
        {
            int w = spacing - random.Next(3, 10);
            int top = Horizon - random.Next(minHeight, minHeight + 81);
            g.FillRectangle(building, x, top, w, Horizon - top + 1);
            if (!windows) continue;
            for (int y = top + 8; y < Horizon - 8; y += 11)
                for (int left = x + 7; left < x + w - 6; left += 10)
                    if (random.Next(4) == 0) g.FillRectangle(window, left, y, 4, 3);
        }
    }

    private static void Ridge(Graphics g, Random random, int foot, int height, int stride, Color shade)
    {
        using var brush = new SolidBrush(shade);
        var vertices = new List<Point> { new(-stride, foot), new(-stride, foot - height / 3) };
        for (int x = 0; x <= Width + stride; x += stride / 2)
            vertices.Add(new Point(x, foot - random.Next(height / 4, height)));
        vertices.Add(new Point(Width + stride, foot));
        g.FillPolygon(brush, vertices.ToArray());
    }

    private static void Palm(Graphics g, int x, int y, int height)
    {
        var leaves = new Point(x + height / 5, y - height);
        using var trunk = new Pen(Color.FromArgb(30, 83, 89), height / 14f);
        using var leaf = new Pen(Color.FromArgb(30, 83, 89), height / 18f);
        g.DrawLine(trunk, x, y, leaves.X, leaves.Y);
        for (int i = -2; i <= 2; i++)
            g.DrawBezier(leaf, leaves, new Point(leaves.X + i * height / 9, leaves.Y - height / 4),
                new Point(leaves.X + i * height / 4, leaves.Y - height / 8),
                new Point(leaves.X + i * height / 3, leaves.Y + height / 5));
    }

    private static void Mesas(Graphics g, Random random)
    {
        using var rock = new SolidBrush(Color.FromArgb(137, 58, 44));
        using var edge = new SolidBrush(Color.FromArgb(197, 101, 59));
        for (int x = -65; x < Width; x += 230)
        {
            int peak = Horizon - random.Next(48, 111);
            g.FillPolygon(rock, new Point[] { new(x, Horizon), new(x + 44, peak + 34), new(x + 56, peak),
                new(x + 139, peak), new(x + 157, peak + 36), new(x + 215, Horizon) });
            g.FillPolygon(edge, new Point[] { new(x + 52, peak + 19), new(x + 56, peak), new(x + 139, peak),
                new(x + 148, peak + 19) });
        }
    }

    private static void Pines(Graphics g, Random random, Color color, int step, int min, int max)
    {
        using var brush = new SolidBrush(color);
        for (int x = -14; x < Width + 15; x += step)
        {
            int h = random.Next(min, max);
            int w = Math.Max(8, h / 4);
            g.FillPolygon(brush, new Point[] { new(x, Horizon - h), new(x + w / 2, Horizon - h / 2),
                new(x + w, Horizon), new(x - w, Horizon), new(x - w / 2, Horizon - h / 2) });
        }
    }

    private static void SnowPeaks(Graphics g, Random random)
    {
        using var rock = new SolidBrush(Color.FromArgb(86, 122, 160));
        using var powder = new SolidBrush(Color.FromArgb(224, 239, 250));
        for (int x = -40; x < Width + 175; x += 151)
        {
            int y = Horizon - random.Next(95, 156);
            g.FillPolygon(rock, new Point[] { new(x - 132, Horizon), new(x, y), new(x + 137, Horizon) });
            g.FillPolygon(powder, new Point[] { new(x - 54, y + 55), new(x, y), new(x + 52, y + 57),
                new(x + 15, y + 43), new(x - 13, y + 53) });
        }
    }

    private static void Factories(Graphics g)
    {
        using var dark = new SolidBrush(Color.FromArgb(47, 39, 57));
        using var smoke = new SolidBrush(Color.FromArgb(91, 86, 65, 83));
        using var crane = new Pen(Color.FromArgb(47, 39, 57), 3);
        for (int x = 20; x < Width; x += 210)
        {
            g.FillRectangle(dark, x, Horizon - 42, 112, 43);
            g.FillRectangle(dark, x + 78, Horizon - 121, 16, 121);
            g.FillEllipse(smoke, x + 82, Horizon - 141, 62, 18);
            g.FillEllipse(smoke, x + 114, Horizon - 149, 73, 20);
            g.DrawLine(crane, x + 142, Horizon, x + 142, Horizon - 106);
            g.DrawLines(crane, new Point[] { new(x + 121, Horizon - 103), new(x + 181, Horizon - 105), new(x + 142, Horizon - 126) });
            g.DrawLine(crane, x + 177, Horizon - 105, x + 177, Horizon - 69);
        }
    }

    private static void Aurora(Graphics g)
    {
        for (int i = 0; i < 34; i++)
        {
            using var pen = new Pen(Color.FromArgb(13 + i / 2, i < 17 ? Color.MediumSpringGreen : Color.Cyan), 3);
            g.DrawBezier(pen, -35, 151 + i, 253, -70 + i, 670, 226 + i, Width + 65, 33 + i);
        }
    }

    private static void Stars(Graphics g, Random random, int count)
    {
        using var star = new SolidBrush(Color.FromArgb(177, Color.White));
        for (int i = 0; i < count; i++)
        {
            int size = i % 9 == 0 ? 2 : 1;
            g.FillEllipse(star, random.Next(Width), random.Next(3, Horizon / 2 + 25), size, size);
        }
    }

    private void Stadium(Graphics g, Random random)
    {
        using var stand = new SolidBrush(Color.FromArgb(70, 37, 60));
        using var row = new Pen(Color.FromArgb(110, 76, 100), 2);
        using var bulbs = new SolidBrush(Accent);
        using var pole = new Pen(Color.FromArgb(57, 43, 69), 4);
        for (int x = -20; x < Width; x += 215)
        {
            g.FillPolygon(stand, new Point[] { new(x, Horizon), new(x + 12, Horizon - 67),
                new(x + 195, Horizon - 67), new(x + 218, Horizon) });
            for (int y = Horizon - 58; y < Horizon; y += 13)
            {
                g.DrawLine(row, x + 11, y, x + 197, y);
                for (int i = 0; i < 18; i++)
                {
                    int j = x + random.Next(14, 192);
                    g.FillEllipse(bulbs, j, y - random.Next(1, 6), 2, 2);
                }
            }
            int lightY = Horizon - 134;
            g.DrawLine(pole, x + 93, Horizon, x + 93, lightY);
            for (int k = 0; k < 4; k++) g.FillEllipse(bulbs, x + 75 + 9 * k, lightY - 4, 7, 6);
        }
    }
}
