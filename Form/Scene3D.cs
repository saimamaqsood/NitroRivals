using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.CompilerServices;
using NitroRivals.Drivers;
using NitroRivals.Hurdles;
using NitroRivals.Models;
using NitroRivals.Services;

namespace NitroRivals.Forms;

/// <summary>Small 3D renderer: world points are projected through a chase camera.</summary>
internal partial class Scene3D
{
    private readonly record struct V(double X, double Y, double Z);
    private sealed class Smooth { public double X = double.NaN; }
    private static readonly ConditionalWeakTable<IDriver, Smooth> Lanes = new();

    private const double LaneW = 3.2;

    // Half = half the road width. It follows Track.LaneCount (5 / 4 / 3 lanes) and is set in Draw().
    // Extra = how far everything beside the road moves compared to the old 4-lane road (Half 6.6).
    private static double Half = 6.6, Extra = 0;
    private static double _camX, _camY, _camZ, _slope, _f, _cx, _horizon;
    private static Graphics _g = null!;

    /// <summary>Set by RaceForm: crowd, gantry banner and sunset are used in cup races only.</summary>
    public static bool CupMode;

    // road shape: bends left / right and goes up / down
    private static Track _track = null!;
    private static double Cx(double z) => _track.CenterOffset(z);
    private static double Cy(double z) => 1.5 * Math.Sin(z / 55);
    private static V At(double x, double up, double z) => new(Cx(z) + x, Cy(z) + up, z);
    private static double LaneX(int lane) => (lane - (Track.LaneCount - 1) / 2.0) * LaneW;

    private static bool Project(V v, out PointF p)
    {
        double z = v.Z - _camZ;
        p = default;
        if (z < 0.5) return false;
        double x = v.X - _camX - _slope * z;
        p = new PointF((float)(_cx + _f * x / z), (float)(_horizon + _f * (_camY - v.Y) / z));
        return true;
    }

    private static float Px(double metres, double z) => (float)(_f * metres / Math.Max(0.5, z - _camZ));

    private static void Poly(Color c, params V[] pts)
    {
        var s = new PointF[pts.Length];
        for (int i = 0; i < pts.Length; i++)
            if (!Project(pts[i], out s[i])) return;
        using var b = new SolidBrush(c);
        _g.FillPolygon(b, s);
    }

    private static void Line(Color c, double width, V a, V b)
    {
        if (!Project(a, out var p) || !Project(b, out var q)) return;
        using var pen = new Pen(c, Math.Max(1f, Px(width, a.Z))) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        _g.DrawLine(pen, p, q);
    }

    private static Color Shade(Color c, double k) => Color.FromArgb(c.A,
        (int)Math.Min(255, c.R * k), (int)Math.Min(255, c.G * k), (int)Math.Min(255, c.B * k));

    /// <summary>A solid block; the top can be narrower than the bottom (car shapes).</summary>
    private static void Solid(Color c, double x, double z, double y0, double y1,
        double w0, double w1, double len, double inset = 0)
    {
        V P(double dx, double y, double dz) => At(x + dx, y, z + dz);
        double z0 = -len / 2, z1 = len / 2;
        V a = P(-w0 / 2, y0, z0), b = P(w0 / 2, y0, z0), cc = P(w0 / 2, y0, z1), d = P(-w0 / 2, y0, z1);
        V e = P(-w1 / 2, y1, z0 + inset), f = P(w1 / 2, y1, z0 + inset),
          g = P(w1 / 2, y1, z1 - inset), h = P(-w1 / 2, y1, z1 - inset);
        Poly(Shade(c, 0.8), cc, d, h, g);                                  // far face
        if (Cx(z) + x > _camX + _slope * (z - _camZ)) Poly(Shade(c, 0.65), a, d, h, e);
        else Poly(Shade(c, 0.65), b, cc, g, f);
        Poly(Shade(c, 1.2), e, f, g, h);                                   // top
        Poly(c, a, b, f, e);                                               // near face
    }

    private static void Drum(Color c, double x, double z, double y0, double y1, double r)
    {
        V Rim(int i, double y) => At(x + r * Math.Cos(i * Math.PI / 6), y, z + r * Math.Sin(i * Math.PI / 6));
        foreach (int i in new[] { 2, 3, 1, 4, 0, 5, 11, 6, 10, 7, 9, 8 })  // back to front
            Poly(Shade(c, 0.55 + 0.5 * Math.Abs(Math.Sin(i * Math.PI / 12 + 0.3))),
                Rim(i, y0), Rim(i + 1, y0), Rim(i + 1, y1), Rim(i, y1));
        Poly(Shade(c, 1.3), Enumerable.Range(0, 12).Select(i => Rim(i, y1)).ToArray());
    }

    private static void Disc(Color c, V centre, double r)
    {
        if (!Project(centre, out var p)) return;
        float s = Px(r, centre.Z);
        using var b = new SolidBrush(c);
        _g.FillEllipse(b, p.X - s, p.Y - s, s * 2, s * 2);
    }

    /// <summary>Flickering fire jet: three flame layers, a glow and rising sparks.</summary>
    private static void Flame(V basePoint, double height, double time, double seed)
    {
        if (!Project(basePoint, out var p)) return;
        float w = Px(0.42, basePoint.Z);
        float h = Px(height, basePoint.Z) * (float)(0.8 + 0.2 * Math.Sin(time * 14 + seed) * Math.Sin(time * 5 + seed));
        float sway = (float)Math.Sin(time * 8 + seed * 2) * w * 0.5f;

        using (var glow = new SolidBrush(Color.FromArgb(70, 255, 120, 20)))
            _g.FillEllipse(glow, p.X - w * 2.2f, p.Y - w * 1.2f, w * 4.4f, w * 2f);

        var layers = new[] { (1.0f, Color.FromArgb(200, 235, 70, 0)), (0.62f, Color.FromArgb(235, 255, 150, 10)),
                             (0.3f, Color.FromArgb(255, 255, 240, 150)) };
        foreach (var (k, col) in layers)
        {
            float ww = w * k, hh = h * (0.6f + 0.4f * k);
            using var path = new GraphicsPath();
            path.AddBezier(p.X - ww, p.Y, p.X - ww * 1.3f, p.Y - hh * 0.35f, p.X + sway * 0.5f - ww * 0.5f, p.Y - hh * 0.75f, p.X + sway, p.Y - hh);
            path.AddBezier(p.X + sway, p.Y - hh, p.X + sway * 0.5f + ww * 0.5f, p.Y - hh * 0.75f, p.X + ww * 1.3f, p.Y - hh * 0.35f, p.X + ww, p.Y);
            path.CloseFigure();
            using var b = new SolidBrush(col);
            _g.FillPath(b, path);
        }

        for (int i = 0; i < 7; i++)   // sparks drifting up
        {
            double t = (time * 1.1 + seed * 0.37 + i * 0.143) % 1.0;
            float sx = p.X + (float)Math.Sin(seed * 3 + i * 2.1 + time * 2) * w * 1.8f * (float)t;
            float sy = p.Y - h * (float)t * 1.25f, r = Math.Max(1f, w * 0.18f * (float)(1 - t));
            using var b = new SolidBrush(Color.FromArgb((int)(255 * (1 - t)), 255, 200, 80));
            _g.FillEllipse(b, sx - r, sy - r, r * 2, r * 2);
        }
    }

    private static void Fill(Color top, Color bottom, float y0, float y1, params PointF[] curve)
    {
        using var path = new GraphicsPath();
        path.AddClosedCurve(curve, 0.25f);
        using var brush = new LinearGradientBrush(new PointF(0, y0 - 1), new PointF(0, y1 + 1), top, bottom);
        _g.FillPath(brush, path);
    }

    private static void Oval(Color c, float x, float y, float w, float h)
    {
        using var b = new SolidBrush(c);
        _g.FillEllipse(b, x, y, w, h);
    }

    /// <summary>Rear view of a sports car, 100 units wide, scaled by distance.</summary>
    private static void Car(Color c, double x, double z, double up)
    {
        double drawZ = Math.Max(z - 2, _camZ + 1.5);
        if (!Project(At(x, 0, drawZ), out var ground) || !Project(At(x, up, drawZ), out var at)) return;
        float scale = Px(2.9, drawZ) / 100f;
        var state = _g.Save();
        _g.TranslateTransform(ground.X, ground.Y);
        _g.ScaleTransform(scale, scale);
        Oval(Color.FromArgb(110, 0, 0, 0), -58, -9, 116, 18);
        _g.TranslateTransform(0, (at.Y - ground.Y) / scale);   // lifted while jumping

        static PointF P(float px, float py) => new(px, py);
        Color black = Color.FromArgb(14, 14, 20);
        Fill(black, black, -28, 2, P(-49, -26), P(-31, -26), P(-31, 2), P(-47, 2));
        Fill(black, black, -28, 2, P(31, -26), P(49, -26), P(47, 2), P(31, 2));
        // roof and rear window
        Fill(Shade(c, 1.4), c, -72, -40, P(-35, -40), P(-23, -65), P(-10, -71), P(10, -71), P(23, -65), P(35, -40));
        Fill(Color.FromArgb(120, 150, 200), Color.FromArgb(18, 24, 44), -65, -43,
            P(-27, -44), P(-19, -61), P(0, -65), P(19, -61), P(27, -44), P(0, -42));
        // mirrors and wide body
        Oval(c, -50, -51, 15, 8);
        Oval(c, 35, -51, 15, 8);
        Fill(Shade(c, 1.35), Shade(c, 0.55), -45, -6, P(-50, -22), P(-47, -38), P(-33, -44), P(0, -45),
            P(33, -44), P(47, -38), P(50, -22), P(45, -7), P(0, -5), P(-45, -7));
        Fill(Color.FromArgb(150, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), -43, -36,
            P(-38, -41), P(0, -43), P(38, -41), P(0, -37));
        // bumper, exhausts, number plate
        Fill(Color.FromArgb(40, 42, 56), black, -18, -5, P(-42, -17), P(0, -19), P(42, -17), P(37, -6), P(0, -4), P(-37, -6));
        foreach (float ex in new[] { -28f, 20f })
        {
            Oval(Color.Silver, ex, -13, 8, 7);
            Oval(black, ex + 1.5f, -11.5f, 5, 4);
        }
        Fill(Color.WhiteSmoke, Color.Silver, -30, -21, P(-12, -30), P(12, -30), P(12, -21), P(-12, -21));
        // glowing tail lamps
        foreach (float lx in new[] { -39f, -28f, 20f, 31f })
        {
            Oval(Color.FromArgb(70, 255, 30, 70), lx - 4, -36, 16, 16);
            Oval(Color.FromArgb(255, 45, 70), lx, -32, 8, 8);
            Oval(Color.FromArgb(255, 190, 170), lx + 2, -30, 4, 4);
        }
        _g.Restore(state);
    }

    private static void RaceCar(int artwork, double x, double z, double up)
    {
        double drawZ = Math.Max(z - 2, _camZ + 1.5);
        if (!Project(At(x, 0, drawZ), out var ground) ||
            !Project(At(x, up, drawZ), out var raised))
            return;

        float width = Px(2.85, drawZ);
        Oval(Color.FromArgb(115, 0, 0, 0), ground.X - 0.56f * width,
            ground.Y - 0.06f * width, width * 1.12f, width * 0.14f);
        VehicleArtwork.DrawRear(_g, artwork, raised, width);
    }

    private static void Ball(bool football, double x, double z, double y)
    {
        Disc(Color.FromArgb(80, 0, 0, 0), At(x, 0.05, z), 0.7);
        V c = At(x, y, z);
        Color col = football ? Color.WhiteSmoke : Color.DarkOrange;
        Disc(Shade(col, 0.65), c, 1.3);
        Disc(col, At(x - 0.15, y + 0.15, z), 1.1);
        if (football)
        {
            Disc(Color.Black, c, 0.42);
            for (int i = 0; i < 5; i++)
                Disc(Color.Black, At(x + Math.Cos(i * 1.256) * 0.95, y + Math.Sin(i * 1.256) * 0.95, z), 0.22);
        }
        else
        {
            Line(Color.Black, 0.09, At(x - 1.25, y, z), At(x + 1.25, y, z));
            Line(Color.Black, 0.09, At(x, y - 1.25, z), At(x, y + 1.25, z));
        }
    }

    private static void Cutter(FanHurdle fan, double z)
    {
        const double Hub = FanHurdle.HubHeight;
        V P(double deg, double r) => At(r * Math.Cos(deg * Math.PI / 180),
            Math.Max(0.05, Hub + r * Math.Sin(deg * Math.PI / 180)), z);

        for (int i = 0; i < 36; i++)
            Line(Color.FromArgb(10, 14, 40), 0.55, P(i * 10, 6.4), P(i * 10 + 10, 6.4));
        for (int k = 0; k < 4; k++)
        {
            double a = fan.BladeAngle + k * 90;
            Line(Color.FromArgb(120, 20, 35), 1.25, P(a, 1.2), P(a, 6));
            Line(Color.FromArgb(225, 50, 65), 0.8, P(a, 1.2), P(a, 6));
            Line(Color.Gainsboro, 0.6, P(a, 1.2), P(a + 90, 1.2));
        }
    }

    private static void DrawHurdle(Hurdle h, double time)
    {
        double z = h.Position + 4;
        double x = h is MovingHurdle m ? (m.VisualLane - (Track.LaneCount - 1) / 2.0) * LaneW : LaneX(h.Lane);
        switch (h)
        {
            case BallHurdle ball:
                Ball(ball.IsFootball, x, z, 1.3 + Math.Abs(Math.Sin(time * 4 + z)) * 1.2);
                break;
            case FanHurdle fan:
                Cutter(fan, z);
                break;
            case HammerHurdle:
                Line(Color.Silver, 0.25, At(x, 6, z), At(x, 2, z));
                Drum(Color.Crimson, x, z, 0.3, 2.6, 1.25);
                break;
            case TyreHurdle:
                for (int i = 0; i < 3; i++)
                    Drum(i == 1 ? Color.Crimson : Color.FromArgb(45, 48, 58), x, z, i * 0.6, i * 0.6 + 0.52, 1.1);
                break;
            case TruckHurdle:
                Solid(Color.OrangeRed, x, z + 0.5, 0.6, 3.4, 2.7, 2.7, 5);
                Solid(Color.FromArgb(30, 30, 40), x, z, 0, 0.6, 2.5, 2.5, 4);
                break;
            case StoppedCarHurdle:
                Car(Color.SlateGray, x, z, 0);
                break;
            case LaserGate:
                Drum(Color.Silver, x - 1.4, z, 0, 3.2, 0.18);
                Drum(Color.Silver, x + 1.4, z, 0, 3.2, 0.18);
                for (int i = 1; i <= 3; i++)
                    Line(Color.Red, 0.18, At(x - 1.4, i * 0.85, z), At(x + 1.4, i * 0.85, z));
                break;
            case SlidingBarrier:
                Solid(Color.Gold, x, z, 0.2, 1.7, 2.9, 2.9, 0.7);
                for (double k = -1.1; k < 1; k += 0.8)
                    Line(Color.Black, 0.25, At(x + k, 0.35, z - 0.36), At(x + k + 0.5, 1.55, z - 0.36));
                break;
            case OilPatch:
                Poly(Color.FromArgb(230, 12, 8, 30), Enumerable.Range(0, 10).Select(i =>
                    At(x + 1.4 * Math.Cos(i * 0.628), 0.03, z + 2.2 * Math.Sin(i * 0.628))).ToArray());
                break;
            case BoostPad:
                for (int i = 0; i < 3; i++)
                    Poly(Color.Lime, At(x - 1.2, 0.04, z + i * 1.5), At(x, 0.04, z + i * 1.5 + 1.3),
                        At(x + 1.2, 0.04, z + i * 1.5), At(x, 0.04, z + i * 1.5 + 0.6));
                break;
        }
    }

    // ------------------------------------------------------------ cup trackside crowd
    private static double Hash(int k) => Math.Abs(Math.Sin(k * 12.9898) * 43758.5453) % 1;

    private static readonly Color[] Shirts =
    {
        Color.Crimson, Color.DodgerBlue, Color.Gold, Color.MediumSeaGreen, Color.Orange, Color.MediumOrchid, Color.WhiteSmoke, Color.DeepPink
    };
    private static readonly Color[] Skins =
    {
        Color.FromArgb(241, 194, 150), Color.FromArgb(198, 134, 92), Color.FromArgb(141, 85, 54), Color.FromArgb(255, 219, 180)
    };
    private static readonly Color[] Hairs =
    {
        Color.FromArgb(30, 22, 18), Color.FromArgb(90, 55, 30), Color.FromArgb(200, 160, 70), Color.FromArgb(120, 40, 30), Color.FromArgb(25, 25, 30)
    };

    /// <summary>One spectator: bobbing body, hair, head, and either waving arms or a waving flag.</summary>
    private static void Person(double x, double z, double y, int id, double time)
    {
        Color shirt = Shirts[id % Shirts.Length];
        Color skin = Skins[(id / 3) % Skins.Length];
        Color hair = Hairs[(id / 5) % Hairs.Length];
        double yy = y + Math.Abs(Math.Sin(time * 6 + id)) * 0.18;
        double wave = Math.Sin(time * 8 + id) * 0.4;

        Poly(shirt, At(x - 0.42, yy, z), At(x + 0.42, yy, z), At(x + 0.35, yy + 1.0, z), At(x - 0.35, yy + 1.0, z));
        Poly(Shade(shirt, 0.7), At(x - 0.42, yy, z), At(x + 0.42, yy, z), At(x + 0.4, yy + 0.25, z), At(x - 0.4, yy + 0.25, z));

        int kind = id % 4;
        if (kind == 0)          // waving a flag on a stick
        {
            Line(skin, 0.18, At(x + 0.38, yy + 0.8, z), At(x + 0.75, yy + 1.7, z));
            Line(Color.Silver, 0.07, At(x + 0.75, yy + 1.5, z), At(x + 0.75, yy + 3.2, z));
            double tip = 0.8 + wave * 0.5;
            Poly(Shirts[(id / 2 + 3) % Shirts.Length], At(x + 0.75, yy + 3.2, z), At(x + 0.75 + tip, yy + 2.95, z), At(x + 0.75, yy + 2.6, z));
        }
        else if (kind == 1)     // both arms up
        {
            Line(skin, 0.18, At(x - 0.38, yy + 0.8, z), At(x - 0.8, yy + 1.8 + wave, z));
            Line(skin, 0.18, At(x + 0.38, yy + 0.8, z), At(x + 0.8, yy + 1.8 - wave, z));
        }
        else if (kind == 2)     // one arm up
        {
            Line(skin, 0.18, At(x + 0.38, yy + 0.8, z), At(x + 0.8, yy + 1.8 + wave, z));
        }

        Disc(hair, At(x, yy + 1.52, z), 0.34);
        Disc(skin, At(x, yy + 1.38, z), 0.3);
    }

    /// <summary>Stepped grandstand with three rows of colourful cheering fans, one segment long.</summary>
    private static void Crowd(int side, double z0, double seg, double time)
    {
        double zc = z0 + seg / 2;
        double[] tierX = { 11.6 + Extra, 13.6 + Extra, 15.6 + Extra };
        double[] tierY = { 0.9, 1.8, 2.7 };

        Solid(Color.FromArgb(30, 32, 54), side * (17.4 + Extra), zc, 0, 4.2, 1.2, 1.2, seg);
        Solid(Color.FromArgb(50, 52, 80), side * tierX[2], zc, 0, tierY[2], 2.2, 2.2, seg);
        Solid(Color.FromArgb(58, 60, 92), side * tierX[1], zc, 0, tierY[1], 2.2, 2.2, seg);
        Solid(Color.FromArgb(66, 68, 104), side * tierX[0], zc, 0, tierY[0], 2.2, 2.2, seg);

        int idx = (int)Math.Floor(z0 / seg);
        double flagX = side * (16.6 + Extra);
        Poly(Shirts[((idx % 8) + 8) % 8], At(flagX, 4.2, z0 + 0.4), At(flagX, 4.2, z0 + 1.6), At(flagX, 3.3, z0 + 1.0));

        if (z0 - _camZ > 110) return;   // far away: stand only, keeps the game smooth

        for (int row = 2; row >= 0; row--)      // back row first
            for (int n = 3; n >= 0; n--)
            {
                int id = Math.Abs(idx * 12 + row * 4 + n + (side > 0 ? 5000 : 0));
                double z = z0 + (n + 0.2 + 0.6 * Hash(id)) * seg / 4;
                double x = side * (tierX[row] + (Hash(id + 17) - 0.5) * 1.2);
                Person(x, z, tierY[row], id, time);
            }
    }

    /// <summary>Steel bridge with signal lamps; the board is the CHAMPIONSHIP CUP sign or the FINISH sign.</summary>
    private static void Gantry(double z, double time, string? text)
    {
        if (z - _camZ < 9.0) return;

        double gw = Half + 2.9;   // half length of the bridge beams (9.5 on the old 4-lane road)
        Color steel = Color.FromArgb(28, 32, 52);
        foreach (double x in new[] { -Half - 2.2, Half + 2.2 })
            Line(steel, 0.6, At(x, 0, z), At(x * 0.93, 7.4, z));
        Line(steel, 0.3, At(-gw, 6, z), At(gw, 6, z));
        Line(steel, 0.3, At(-gw, 7.4, z), At(gw, 7.4, z));
        for (double x = -gw; x < gw - 0.5; x += 1.4)
        {
            Line(steel, 0.14, At(x, 6, z), At(x + 0.7, 7.4, z));
            Line(steel, 0.14, At(x + 0.7, 7.4, z), At(x + 1.4, 6, z));
        }
        foreach (double x in new[] { -4.4, 4.4 })
        {
            Poly(Color.Black, At(x - 0.75, 5.4, z), At(x + 0.75, 5.4, z), At(x + 0.75, 7.3, z), At(x - 0.75, 7.3, z));
            for (int r = 0; r < 3; r++)
                for (int k = -1; k <= 1; k++)
                    Disc((int)(time * 2) % 3 == r ? (r == 1 ? Color.Lime : Color.Red) : Color.FromArgb(80, 40, 40),
                        At(x + k * 0.45, 5.75 + r * 0.6, z - 0.1), 0.16);
        }
        if (text == null || !Project(At(0, 8.6, z), out var p)) return;

        bool cup = text.StartsWith("CHAMPIONSHIP");
        float h = Math.Max(6f, Px(cup ? 1.6 : 1.3, z)), w = Math.Max(30f, Px(cup ? 11 : 7, z));
        var board = new RectangleF(p.X - w / 2, p.Y - h / 2, w, h);
        using var font = new Font("Segoe UI", Math.Max(4f, h * (cup ? 0.55f : 0.6f)), FontStyle.Bold, GraphicsUnit.Pixel);
        using var back = new SolidBrush(cup ? Color.FromArgb(245, 10, 10, 12) : Color.FromArgb(225, 190, 20, 60));
        using var textBrush = new SolidBrush(cup ? Color.FromArgb(255, 200, 40) : Color.White);
        using var centre = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
        _g.FillRectangle(back, board);
        if (cup)
        {
            using var edge = new Pen(Color.FromArgb(255, 200, 40), Math.Max(1f, h * 0.06f));
            _g.DrawRectangle(edge, board.X, board.Y, board.Width, board.Height);
        }
        _g.DrawString(text, font, textBrush, board, centre);
    }

    private static void Sky(Size size, double progress, double time)
    {
        float hf = Math.Clamp((float)(_horizon / size.Height), 0.05f, 0.95f);
        var (zenith, horizon, ground) = _track.Scenery switch
        {
            TrackScenery.Coast => (Color.FromArgb(24, 110, 181), Color.FromArgb(190, 232, 244), Color.FromArgb(27, 128, 147)),
            TrackScenery.Desert => (Color.FromArgb(150, 63, 101), Color.FromArgb(255, 190, 119), Color.FromArgb(167, 94, 56)),
            _ => (Color.FromArgb(22, 26, 100), Color.FromArgb(122, 134, 203), Color.FromArgb(26, 31, 68))
        };
        if (CupMode)
            (zenith, horizon, ground) = (Color.FromArgb(6, 8, 36), Color.FromArgb(78, 44, 120), Color.FromArgb(14, 12, 36));

        using (var back = new LinearGradientBrush(new PointF(0, 0), new PointF(0, size.Height),
                   zenith, ground))
        {
            back.InterpolationColors = new ColorBlend(3)
            {
                Colors = new[] { zenith, horizon, ground },
                Positions = new[] { 0f, hf, 1f }
            };
            _g.FillRectangle(back, 0, 0, size.Width, size.Height);
        }

        if (CupMode)
        {
            float y = (float)_horizon;
            // twinkling stars
            for (int i = 0; i < 90; i++)
            {
                float tw = (float)(0.5 + 0.5 * Math.Sin(time * 2 + i));
                using var star = new SolidBrush(Color.FromArgb((int)(120 + 110 * tw), 255, 255, 255));
                _g.FillEllipse(star, i * 137 % size.Width, i * 53 % Math.Max(1, (int)(y * 0.75)), 2, 2);
            }
            // big moon with glow
            float mr = size.Width * 0.04f;
            using (var moonGlow = new SolidBrush(Color.FromArgb(40, 200, 220, 255)))
                _g.FillEllipse(moonGlow, size.Width * 0.78f - mr * 2, y * 0.3f - mr * 2, mr * 4, mr * 4);
            using (var moon = new SolidBrush(Color.FromArgb(255, 245, 250, 255)))
                _g.FillEllipse(moon, size.Width * 0.78f - mr, y * 0.3f - mr, mr * 2, mr * 2);
            // two skyline layers with lit windows and blinking antennas
            for (int layer = 0; layer < 2; layer++)
            {
                Color body = layer == 0 ? Color.FromArgb(38, 30, 80) : Color.FromArgb(20, 16, 50);
                int bw = layer == 0 ? 34 : 46;
                using var bb = new SolidBrush(body);
                for (int x = -10, n = 0; x < size.Width; x += bw + 4, n++)
                {
                    int bh = (layer == 0 ? 40 : 22) + (n * 37 + layer * 19) % (layer == 0 ? 90 : 60);
                    _g.FillRectangle(bb, x, y - bh, bw, bh);
                    if (layer == 0 && n % 5 == 0)
                    {
                        using var pen = new Pen(Color.FromArgb(90, 90, 120), 2);
                        _g.DrawLine(pen, x + bw / 2, y - bh, x + bw / 2, y - bh - 18);
                        if ((int)(time * 2) % 2 == 0)
                            _g.FillEllipse(System.Drawing.Brushes.Red, x + bw / 2 - 2, y - bh - 21, 5, 5);
                    }
                    for (int wy = 6; wy < bh - 4; wy += 9)
                        for (int wx = 5; wx < bw - 4; wx += 9)
                            if ((n * 7 + wx * 3 + wy * 5) % 4 != 0)
                            {
                                Color wc = (n + wx + wy) % 3 == 0 ? Color.FromArgb(255, 210, 90) : Color.FromArgb(120, 210, 255);
                                using var wb = new SolidBrush(Color.FromArgb(layer == 0 ? 220 : 120, wc));
                                _g.FillRectangle(wb, x + wx, y - bh + wy, 4, 5);
                            }
                }
            }
            // sweeping searchlights
            for (int s = 0; s < 3; s++)
            {
                float bx = size.Width * (0.2f + 0.3f * s);
                float ang = (float)Math.Sin(time * 0.7 + s * 2) * 0.5f;
                using var beam = new SolidBrush(Color.FromArgb(28, 200, 230, 255));
                _g.FillPolygon(beam, new PointF[] { new(bx - 6, y), new(bx + 6, y),
                    new(bx + 6 + ang * y * 1.2f + 40, 0), new(bx - 6 + ang * y * 1.2f - 40, 0) });
            }
        }
        else if (_track.Scenery == TrackScenery.City)
        {
            for (int i = 0; i < 80; i++)
                _g.FillEllipse(System.Drawing.Brushes.White, i * 137 % size.Width,
                    i * 53 % Math.Max(1, (int)(_horizon * 0.8)), 2, 2);
            using var skyline = new SolidBrush(Color.FromArgb(22, 25, 58));
            for (int x = 0; x < size.Width; x += 28)
            {
                int height = 12 + x * 7 % 61;
                _g.FillRectangle(skyline, x, (float)_horizon - height, 22, height);
            }
        }
        else
        {
            float y = (float)_horizon;
            using var sun = new SolidBrush(Color.FromArgb(225, Color.LemonChiffon));
            _g.FillEllipse(sun, size.Width * 0.74f, y * 0.31f, 55, 55);
            using var terrain = new SolidBrush(_track.Scenery == TrackScenery.Coast
                ? Color.FromArgb(68, 140, 145)
                : Color.FromArgb(151, 80, 57));
            for (int x = -60; x < size.Width; x += 94)
                _g.FillPolygon(terrain, new PointF[] { new(x, y), new(x + 52, y - 22 - Math.Abs(x % 46)),
                    new(x + 115, y) });
        }

        if (progress >= 0.82) Fireworks(size, time);
    }

    private static void Fireworks(Size size, double time)
    {
        var palette = new[] { Color.Gold, Color.DeepPink, Color.Cyan, Color.Lime, Color.OrangeRed, Color.MediumPurple };
        for (int i = 0; i < 7; i++)
        {
            double cycle = 3.0, local = time + i * 0.43, t = local % cycle;
            int round = (int)(local / cycle);
            double h1 = Math.Abs(Math.Sin((i * 7 + round * 3) * 12.9898) * 43758.5453) % 1;
            double h2 = Math.Abs(Math.Sin((i * 5 + round * 11) * 78.233) * 12345.6789) % 1;
            float fx = (float)(size.Width * (0.1 + 0.8 * h1)), fy = (float)(_horizon * (0.15 + 0.5 * h2));
            Color col = palette[(i + round) % palette.Length];

            if (t < 0.7)
            {
                float ry = (float)(_horizon - (_horizon - fy) * (t / 0.7));
                using var rocket = new Pen(Color.FromArgb(220, 255, 220, 140), 3);
                _g.DrawLine(rocket, fx, ry, fx + (float)Math.Sin(t * 30) * 2, ry + 22);
                continue;
            }

            double tb = t - 0.7, life = 2.2;
            if (tb > life) continue;
            if (tb < 0.12)
                using (var flash = new SolidBrush(Color.FromArgb((int)(200 * (1 - tb / 0.12)), col)))
                    _g.FillEllipse(flash, fx - 12, fy - 12, 24, 24);

            for (int k = 0; k < 40; k++)
            {
                double a = k * Math.PI * 2 / 40 + i, speed = (k % 2 == 0 ? 95 : 62) * 1.3;
                PointF At2(double tt) => new(fx + (float)(Math.Cos(a) * speed * (1 - Math.Exp(-2.4 * tt))),
                    fy + (float)(Math.Sin(a) * speed * (1 - Math.Exp(-2.4 * tt)) + 45 * tt * tt));
                double fade = Math.Max(0, 1 - tb / life);
                for (int j = 0; j < 6; j++)
                {
                    double t0 = tb - j * 0.035, t1 = tb - (j + 1) * 0.035;
                    if (t1 < 0) break;
                    using var pen = new Pen(Color.FromArgb((int)(255 * fade * (1 - j / 6.0)), col), 3.2f - j * 0.45f)
                        { StartCap = LineCap.Round, EndCap = LineCap.Round };
                    _g.DrawLine(pen, At2(t0), At2(t1));
                }
                PointF head = At2(tb);
                bool twinkle = (int)(time * 16 + k) % 4 == 0;
                using var hb = new SolidBrush(Color.FromArgb((int)(255 * fade), twinkle ? Color.White : Color.WhiteSmoke));
                _g.FillEllipse(hb, head.X - 1.8f, head.Y - 1.8f, 3.6f, 3.6f);
            }
        }
    }

    public static void Draw(Graphics g, Size size, RaceEngine engine)
    {
        _g = g;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        PlayerDriver player = engine.Player;
        Track track = engine.Context.Track;
        _track = track;
<<<<<<< HEAD
        CareerScenery? career = engine.Request.Mode == RaceModes.Level
            ? CareerScenery.ForLevel(engine.Request.LevelNumber) : null;
=======

        // Road width follows the number of cars: 5 lanes (Bronze) wider, 4 lanes (Silver) as before,
        // 3 lanes (Gold) a little narrower.
        int laneCount = Track.LaneCount;
        Half = laneCount * LaneW / 2 + (laneCount < 4 ? 0.6 : 0.2);
        Extra = Half - 6.6;

>>>>>>> origin/main
        var (shoulder, barrier) = track.Scenery switch
        {
            TrackScenery.Coast => (Color.FromArgb(70, 190, 176), Color.FromArgb(221, 231, 234)),
            TrackScenery.Desert => (Color.FromArgb(218, 150, 77), Color.FromArgb(159, 84, 43)),
            _ => (Color.FromArgb(60, 180, 245), Color.FromArgb(190, 45, 90))
        };
        if (career != null)
            (shoulder, barrier) = (career.Shoulder, career.Barrier);
        double time = engine.Elapsed, length = track.LengthMeters;
        double progress = player.Distance / length;

        int playerArtwork = VehicleArtwork.Find(player.Vehicle);
        int rivalArtwork = playerArtwork;
        var cars = new List<(IDriver Driver, double Distance, int Artwork)>(engine.Drivers.Count);
        foreach (var d in engine.Drivers)
        {
            var s = Lanes.GetOrCreateValue(d);
            var pose = engine.GetDisplayPosition(d);
            double laneX = LaneX(pose.Lane);
            s.X = engine.IsFinished || d.IsFinished || double.IsNaN(s.X) ? laneX : s.X + (laneX - s.X) * 0.25;
            int artwork = ReferenceEquals(d, player) ? playerArtwork : ++rivalArtwork % VehicleArtwork.Count;
            cars.Add((d, pose.Distance, artwork));
        }

        double px = Lanes.GetOrCreateValue(player).X;
        _camZ = player.Distance - 13.5;
        _camY = Cy(player.Distance) + 5.8;
        _camX = Cx(_camZ) + px * 0.75;
        _slope = (Cx(player.Distance + 30) - Cx(_camZ)) / (player.Distance + 30 - _camZ);
        _f = Math.Min(size.Height * 0.98, size.Width * 0.8);
        _cx = size.Width / 2.0;
        _horizon = size.Height * 0.36;

        if (career == null)
        {
            Sky(size, progress, time);
        }
        else
        {
            career.DrawBackdrop(g, size, (float)_horizon);
            if (career.IsFinale && progress >= 0.75) Fireworks(size, time);
        }

        const double seg = 4;
        double first = Math.Floor(_camZ / seg) * seg;
        for (int step = 111; step >= 0; step--)
        {
            bool road = step >= 56;
            int i = step % 56;
            double z0 = first + i * seg, z1 = z0 + seg;
            bool odd = (int)(z0 / seg) % 2 == 0;
            double part = z0 / length;
            bool tunnel = track.Scenery == TrackScenery.City && part is > 0.45 and < 0.65;
            double near = Math.Max(z0, _camZ + 2.1);
            if (near >= z1) continue;

            void Strip(Color c, double a, double b, double ya, double yb) =>
                Poly(c, At(a, ya, near), At(b, yb, near), At(b, yb, z1), At(a, ya, z1));

            if (road)
            {
                if (tunnel)
                {
                    V Arc(int k, double az) => At((10 + Extra) * Math.Cos((-12 + k * 17) * Math.PI / 180),
                        Math.Max(0, 3 + 10 * Math.Sin((-12 + k * 17) * Math.PI / 180)), az);
                    for (int k = 0; k < 12; k++)
                    {
                        double glow = 0.45 + 0.75 * Math.Abs(k - 5.5) / 5.5;
                        Color tunnelColor = career?.Barrier ?? Color.FromArgb(14, odd ? 80 : 100, odd ? 175 : 200);
                        Poly(Shade(tunnelColor, glow),
                            Arc(k, near), Arc(k + 1, near), Arc(k + 1, z1), Arc(k, z1));
                        if ((int)(z0 / seg) % 5 == 0) Line(career?.Accent ?? Color.DeepSkyBlue, 0.2, Arc(k, z0), Arc(k + 1, z0));
                    }
                }
                else
                {
                    foreach (int side in new[] { -1, 1 })
                    {
                        Strip(shoulder, side * Half, side * (9.2 + Extra), 0, 0);
                        Strip(odd ? barrier : Shade(barrier, 0.78), side * (9.2 + Extra), side * (9.8 + Extra), 0, 1.6);
                        if (part < 0.82 || part > 1.05) continue;
                        Strip(Color.FromArgb(30, 32, 56), side * (9.8 + Extra), side * (14 + Extra), 0, 0);
                        Strip(Color.FromArgb(40, odd ? 125 : 140, 225), side * (10.5 + Extra), side * (11 + Extra), 1.8, 4.5);
                        Strip(Color.FromArgb(14, 16, 34), side * (11 + Extra), side * (14 + Extra), 4.5, 9.5);
                    }
                }

                Color asphalt = career?.Asphalt ?? Color.FromArgb(66, 76, 102);
                Color pavement = tunnel
                    ? career == null ? Color.FromArgb(18, 26, 62) : Shade(asphalt, 0.55)
                    : asphalt;
                Strip(pavement, -Half, Half, 0, 0);
                foreach (int side in new[] { -1, 1 })
                    Strip(odd ? career?.Accent ?? Color.FromArgb(230, 55, 85) : Color.White,
                        side * (Half - 0.8), side * Half, 0.02, 0.02);
                if (odd)
                    for (int lane = 1; lane < Track.LaneCount; lane++)
                        Strip(Color.FromArgb(120, 220, 230, 255), LaneX(lane) - LaneW / 2 - 0.07,
                            LaneX(lane) - LaneW / 2 + 0.07, 0.02, 0.02);
                continue;
            }

            bool In(double z) => z >= z0 && z < z1;

            if (!tunnel && (int)(z0 / seg) % 40 == 8) Gantry(z0, time, CupMode ? "CHAMPIONSHIP CUP" : null);
            if (In(length)) Gantry(length, time, "🏁 FINISH 🏁");
            for (int k = 0; k < 4; k++)
            {
                double jz = length - 95 + k * 22;
                if (!In(jz)) continue;
                foreach (int side in new[] { -1, 1 })
                {
                    double jx = side * (11.6 + Extra);
                    Solid(Color.FromArgb(10, 10, 16), jx, jz, 0, 0.7, 1.7, 1.7, 1.7);
                    Solid(Color.FromArgb(55, 58, 84), jx, jz, 0.7, 0.78, 1.3, 1.3, 1.3);
                    Flame(At(jx, 0.78, jz), 7, time, jz + side);
                }
            }
            if (!tunnel && part <= 0.82 && (int)(z0 / seg) % 6 == 0)
                foreach (int side in new[] { -1, 1 })
                {
<<<<<<< HEAD
                    Line(Color.Silver, 0.12, At(side * 10.5, 0, z0), At(side * 10.5, 4.5, z0));
                    Solid(career?.Accent ?? Color.FromArgb(25, 95, 215), side * 10.5, z0, 2.2, 4.5, 0.9, 0.9, 0.1);
                    if (career != null && (int)(z0 / seg) % 18 == 0)
                        Disc(career.Accent, At(side * 10.5, 4.6, z0), 0.28);
=======
                    double sx = side * (10.5 + Extra);
                    Line(Color.Silver, 0.12, At(sx, 0, z0), At(sx, 4.5, z0));
                    Solid(Color.FromArgb(25, 95, 215), sx, z0, 2.2, 4.5, 0.9, 0.9, 0.1);
>>>>>>> origin/main
                }

            // cup races: grandstand with cheering crowd (the finish area keeps its own stand)
            if (CupMode && !tunnel && (part < 0.82 || part > 1.05) && z0 - _camZ > 3)
                foreach (int cupSide in new[] { -1, 1 })
                    Crowd(cupSide, z0, seg, time);

            foreach (var coin in engine.Context.Coins)
                if (!coin.IsCollected && In(coin.Distance))
                {
                    V c = At(LaneX(coin.Lane), 1.1, coin.Distance);
                    if (!Project(c, out var p)) continue;
                    float r = Px(0.6, c.Z), w = r * (float)Math.Max(0.2, Math.Abs(Math.Cos(time * 4)));
                    g.FillEllipse(System.Drawing.Brushes.Gold, p.X - w, p.Y - r, w * 2, r * 2);
                    g.FillEllipse(System.Drawing.Brushes.Orange, p.X - w / 2, p.Y - r / 2, w, r);
                }

            foreach (var h in engine.Context.Hurdles.Where(item => In(item.Position + 4)))
                DrawHurdle(h, time);
        }

        foreach (var (d, distance, artwork) in cars
            .Where(pose => pose.Distance >= _camZ - 4.0 && pose.Distance <= _camZ + 225.0)
            .OrderByDescending(pose => pose.Distance))
        {
            bool me = ReferenceEquals(d, player);
            double x = Lanes.GetOrCreateValue(d).X;
            double up = me ? player.JumpHeight * 3 : 0;
            RaceCar(artwork, x, distance, up);

            if (me || !Project(At(x, 3, distance), out var tag)) continue;
            int rank = engine.GetPosition(d);
            string label = rank == 1 ? "1st" : rank == 2 ? "2nd" : rank == 3 ? "3rd" : rank + "th";
            float fs = Math.Clamp(Px(0.8, distance), 9f, 26f);
            using var font = new Font("Segoe UI", fs, FontStyle.Bold | FontStyle.Italic, GraphicsUnit.Pixel);
            g.FillRectangle(System.Drawing.Brushes.Black, tag.X - fs * 1.2f, tag.Y - fs, fs * 2.4f, fs * 1.4f);
            g.DrawString(label, font, System.Drawing.Brushes.White, tag.X - fs, tag.Y - fs * 0.95f);
        }
        career?.DrawWeather(g, size, time);
    }
}
