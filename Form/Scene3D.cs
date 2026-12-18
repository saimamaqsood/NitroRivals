using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using NitroRivals.Drivers;
using NitroRivals.Hurdles;
using NitroRivals.Models;
using NitroRivals.Services;

namespace NitroRivals.Forms;

internal static class Scene3D
{
    private readonly record struct V(double X, double Y, double Z);

    private sealed class Smooth
    {
        public double X = double.NaN;
    }

    private static readonly ConditionalWeakTable<IDriver, Smooth> Lanes = new();
    private const double LaneW = 3.2;
    private const double Half = 6.6;

    private const double DesertLaneW = 4.5;
    private const double DesertHalf = 9.6;

    private static double LaneSpacing =>
    _desertMode ? DesertLaneW : LaneW;

    private static double _camX, _camY, _camZ, _slope, _f, _cx, _horizon;
    private static Graphics _g = null!;

    // Level 2 terrain mode. Level 1 keeps its original track curves.
    private static bool _desertMode;

    // ============================================================
    // TRACK CURVES AND ELEVATION
    // ============================================================

    private static double Cx(double z)
    {
        if (!_desertMode)
            return 8 * Math.Sin(z / 75) + 3 * Math.Sin(z / 33);

        // Level 2: wide bends mixed with tighter turns.
        // The different wavelengths create winding S-shaped sections.
        return
            15.0 * Math.Sin(z / 150.0) +
            8.5 * Math.Sin(z / 64.0) +
            3.2 * Math.Sin(z / 27.0) +
            1.2 * Math.Sin(z / 13.0);
    }

    private static double Cy(double z)
    {
        if (!_desertMode)
            return 1.5 * Math.Sin(z / 55);

        // Level 2: long hills, steep climbs and descents,
        // with smaller bumps layered over the main terrain.
        return
            6.4 * Math.Sin(z / 185.0) +
            2.8 * Math.Sin(z / 77.0) +
            0.75 * Math.Sin(z / 19.0) +
            0.22 * Math.Sin(z / 7.5);
    }

    private static V At(double x, double up, double z) =>
        new(Cx(z) + x, Cy(z) + up, z);

    private static double LaneX(int lane) =>
    (lane - (Track.LaneCount - 1) / 2.0) * LaneSpacing;
    private static bool Project(V v, out PointF p)
    {
        double z = v.Z - _camZ;
        p = default;

        if (z < 2)
            return false;

        double x = v.X - _camX - _slope * z;

        p = new PointF(
            (float)(_cx + _f * x / z),
            (float)(_horizon + _f * (_camY - v.Y) / z));

        return true;
    }

    private static float Px(double metres, double z) =>
        (float)(_f * metres / Math.Max(2, z - _camZ));

    private static void Poly(Color c, params V[] pts)
    {
        var s = new PointF[pts.Length];

        for (int i = 0; i < pts.Length; i++)
            if (!Project(pts[i], out s[i]))
                return;

        using var b = new SolidBrush(c);
        _g.FillPolygon(b, s);
    }

    private static void Line(Color c, double width, V a, V b)
    {
        if (!Project(a, out var p) || !Project(b, out var q))
            return;

        using var pen = new Pen(c, Math.Max(1f, Px(width, a.Z)))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };

        _g.DrawLine(pen, p, q);
    }

    private static Color Shade(Color c, double k) =>
        Color.FromArgb(
            c.A,
            (int)Math.Clamp(c.R * k, 0, 255),
            (int)Math.Clamp(c.G * k, 0, 255),
            (int)Math.Clamp(c.B * k, 0, 255));

    private static void Solid(
        Color c,
        double x,
        double z,
        double y0,
        double y1,
        double w0,
        double w1,
        double len,
        double inset = 0)
    {
        V P(double dx, double y, double dz) =>
            At(x + dx, y, z + dz);

        double z0 = -len / 2;
        double z1 = len / 2;

        V a = P(-w0 / 2, y0, z0);
        V b = P(w0 / 2, y0, z0);
        V cc = P(w0 / 2, y0, z1);
        V d = P(-w0 / 2, y0, z1);

        V e = P(-w1 / 2, y1, z0 + inset);
        V f = P(w1 / 2, y1, z0 + inset);
        V gg = P(w1 / 2, y1, z1 - inset);
        V h = P(-w1 / 2, y1, z1 - inset);

        Poly(Shade(c, 0.8), cc, d, h, gg);

        if (Cx(z) + x > _camX + _slope * (z - _camZ))
            Poly(Shade(c, 0.65), a, d, h, e);
        else
            Poly(Shade(c, 0.65), b, cc, gg, f);

        Poly(Shade(c, 1.2), e, f, gg, h);
        Poly(c, a, b, f, e);
    }

    private static void Drum(
        Color c, double x, double z,
        double y0, double y1, double r)
    {
        V Rim(int i, double y) =>
            At(
                x + r * Math.Cos(i * Math.PI / 6),
                y,
                z + r * Math.Sin(i * Math.PI / 6));

        foreach (int i in new[]
        {
            2, 3, 1, 4, 0, 5, 11, 6, 10, 7, 9, 8
        })
        {
            Poly(
                Shade(c, 0.55 + 0.5 *
                    Math.Abs(Math.Sin(i * Math.PI / 12 + 0.3))),
                Rim(i, y0),
                Rim(i + 1, y0),
                Rim(i + 1, y1),
                Rim(i, y1));
        }

        Poly(
            Shade(c, 1.3),
            Enumerable.Range(0, 12)
                .Select(i => Rim(i, y1)).ToArray());
    }

    private static void Disc(Color c, V centre, double r)
    {
        if (!Project(centre, out var p))
            return;

        float s = Px(r, centre.Z);

        using var b = new SolidBrush(c);

        _g.FillEllipse(
            b,
            p.X - s,
            p.Y - s,
            s * 2,
            s * 2);
    }

    private static void Fill(
        Color top,
        Color bottom,
        float y0,
        float y1,
        params PointF[] curve)
    {
        using var path = new GraphicsPath();
        path.AddClosedCurve(curve, 0.25f);

        using var brush = new LinearGradientBrush(
            new PointF(0, y0 - 1),
            new PointF(0, y1 + 1),
            top,
            bottom);

        _g.FillPath(brush, path);
    }

    private static void Oval(Color c, float x, float y, float w, float h)
    {
        using var b = new SolidBrush(c);
        _g.FillEllipse(b, x, y, w, h);
    }

    // ============================================================
    // ORIGINAL LEVEL 1 CAR + ANIMATED LEVEL 2 JEEP
    // ============================================================

   
// Animated rugged 4x4 Jeep.
// Level 2 Jeep follows road curves AND uphill/downhill slopes.
private static void JeepCar(
    Color c,
    double x,
    double z,
    double up,
    double time,
    double spin)
{
    if (!Project(At(x, 0, z - 2), out var ground) ||
        !Project(At(x, up, z - 2), out var at))
        return;

    float scale = Px(3.5, z - 2) / 100f;

    if (scale <= 0)
        return;

    // Suspension movement over uneven desert terrain.
    double roadBump =
        Cy(z + 2) - 2 * Cy(z) + Cy(z - 2);

    float bounce = (float)(
        Math.Sin(time * 8 + z * 0.13) * 1.5 +
        Math.Abs(roadBump) * 2.0);

    // Natural vehicle movement.
    float tilt = (float)(
        Math.Sin(time * 2.3 + z * 0.025) * 1.5);

    // Follow horizontal road curves.
    double curveSlope =
        (Cx(z + 8) - Cx(z - 8)) / 16.0;

    double curveBend =
        (Cx(z + 5) - 2 * Cx(z) + Cx(z - 5)) / 25.0;

    float roadTurn = (float)Math.Clamp(
        Math.Atan(curveSlope) * 180.0 / Math.PI * 0.45,
        -13.0,
        13.0);

    float roadBank = (float)Math.Clamp(
        curveBend * 32.0,
        -4.5,
        4.5);

    // NEW: Calculate uphill/downhill slope.
    double elevationSlope =
        (Cy(z + 7) - Cy(z - 7)) / 14.0;

    // Positive and negative values represent opposite slopes.
    float roadPitch = (float)Math.Clamp(
        Math.Atan(elevationSlope) * 180.0 / Math.PI * 0.75,
        -16.0,
        16.0);

    // Slight vertical compression on steep slopes
    // gives the Jeep a more natural 3D suspension appearance.
    float pitchScale = (float)Math.Clamp(
    1.0 - Math.Abs(elevationSlope) * 0.045,
    0.88,
    1.0);

// Keep all Jeeps straight at the race starting point.
// Gradually enable road alignment as the race progresses.
double startBlend = Math.Clamp(z / 28.0, 0.0, 1.0);

           tilt *= (float)startBlend;
           roadTurn *= (float)startBlend;
           roadBank *= (float)startBlend;
           roadPitch *= (float)startBlend;

          pitchScale = 1f - (1f - pitchScale) * (float)startBlend;

        var state = _g.Save();

    _g.TranslateTransform(ground.X, ground.Y);
    _g.ScaleTransform(scale, scale);

    _g.TranslateTransform(
        0,
        (at.Y - ground.Y) / scale + bounce);

    // Align Jeep body with road direction and elevation.
    _g.RotateTransform(
        tilt + roadTurn + roadBank - roadPitch);

    _g.ScaleTransform(1f, pitchScale);

    static PointF P(float a, float b) => new(a, b);

    Color black = Color.FromArgb(16, 17, 19);
    Color tyre = Color.FromArgb(23, 24, 26);

    // Ground shadow.
    Oval(Color.FromArgb(125, 0, 0, 0),
        -65, -7, 130, 19);

    // Moving dust behind the Jeep.
    for (int i = 0; i < 7; i++)
    {
        double phase = time * 3.2 + i * 1.7 + z * 0.04;

        float dx = -68 -
            (float)(Math.Abs(Math.Sin(phase)) * 23);

        float dy = -3 +
            (float)Math.Sin(phase * 1.4) * 8;

        float radius = 5 + (i % 3) * 3;

        Oval(
            Color.FromArgb(35 + (i % 3) * 8, 194, 145, 91),
            dx,
            dy,
            radius * 2,
            radius);
    }

    // Four large off-road tyres.
    foreach (float tx in new[] { -48f, 34f })
    {
        Oval(black, tx - 10, -37, 23, 47);
        Oval(tyre, tx - 8, -34, 19, 41);

        Oval(Color.FromArgb(65, 68, 70),
            tx - 5, -30, 13, 31);

        Oval(Color.FromArgb(135, 140, 140),
            tx - 3, -25, 9, 21);

        Oval(Color.FromArgb(35, 36, 38),
            tx - 1, -20, 5, 11);

        // Rotating wheel spokes.
        for (int spoke = 0; spoke < 6; spoke++)
        {
            double angle =
                spin * 2.8 + spoke * Math.PI / 3;

            float sx1 =
                tx + (float)Math.Cos(angle) * 3;

            float sy1 =
                -18 + (float)Math.Sin(angle) * 7;

            float sx2 =
                tx + (float)Math.Cos(angle) * 8;

            float sy2 =
                -18 + (float)Math.Sin(angle) * 15;

            using var spokePen = new Pen(
                Color.FromArgb(175, 190, 190, 185), 2f);

            _g.DrawLine(
                spokePen,
                sx1, sy1,
                sx2, sy2);
        }
    }

    // Main Jeep body.
    Fill(Shade(c, 1.3), Shade(c, 0.65), -48, -5,
        P(-58, -13), P(-53, -40), P(-42, -48),
        P(43, -48), P(55, -38), P(59, -12),
        P(52, -5), P(-52, -5));

    // Rear cabin.
    Fill(Shade(c, 1.35), Shade(c, 0.7), -92, -43,
        P(-42, -44), P(-35, -82), P(-25, -91),
        P(25, -91), P(35, -82), P(42, -44));

    // Rear window.
    Fill(Color.FromArgb(115, 160, 175),
        Color.FromArgb(24, 39, 48), -85, -51,
        P(-29, -52), P(-24, -82), P(24, -82),
        P(29, -52));

    // Roof.
    Fill(Shade(c, 1.55), Shade(c, 0.95), -98, -86,
        P(-38, -87), P(-30, -98),
        P(30, -98), P(38, -87));

    // Rear bumper.
    Fill(Color.FromArgb(65, 68, 70),
        Color.FromArgb(25, 27, 30), -18, -7,
        P(-58, -17), P(58, -17),
        P(55, -7), P(-55, -7));

    // Spare wheel.
    Oval(black, -15, -61, 30, 35);

    Oval(Color.FromArgb(60, 62, 65),
        -11, -57, 22, 27);

    Oval(Color.FromArgb(150, 150, 145),
        -5, -49, 10, 10);

    // Tail lights.
    Oval(Color.DarkRed, -51, -40, 12, 15);
    Oval(Color.DarkRed, 39, -40, 12, 15);

    Oval(Color.Red, -49, -37, 7, 8);
    Oval(Color.Red, 41, -37, 7, 8);

    // Rear grille.
    Fill(Color.FromArgb(35, 37, 40),
        Color.FromArgb(12, 13, 15), -35, -23,
        P(-23, -34), P(23, -34),
        P(23, -23), P(-23, -23));

    for (int i = -2; i <= 2; i++)
    {
        using var grillePen = new Pen(
            Color.Silver, 1.5f);

        _g.DrawLine(
            grillePen,
            i * 7, -33,
            i * 7, -24);
    }

    // Rugged wheel arches.
    Oval(Color.FromArgb(45, 47, 48),
        -58, -32, 21, 20);

    Oval(Color.FromArgb(45, 47, 48),
        37, -32, 21, 20);

    _g.Restore(state);
}


      
// ============================================================
// CAR METHOD — LEVEL 1 SPORTS CAR / LEVEL 2 JEEP
// ============================================================

private static void Car(
    Color c,
    double x,
    double z,
    double up,
    bool jeep,
    double time,
    double spin)
{
    // Level 2 vehicles use the animated Jeep renderer.
    if (jeep)
    {
        JeepCar(c, x, z, up, time, spin);
        return;
    }

    // Level 1 sports car renderer.
    if (!Project(At(x, 0, z - 2), out var ground) ||
        !Project(At(x, up, z - 2), out var at))
        return;

    float scale = Px(3.5, z - 2) / 100f;

    if (scale <= 0)
        return;

    var state = _g.Save();

    _g.TranslateTransform(ground.X, ground.Y);
    _g.ScaleTransform(scale, scale);
    _g.TranslateTransform(0, (at.Y - ground.Y) / scale);

    static PointF P(float a, float b) => new(a, b);

    Color dark = Color.FromArgb(20, 22, 28);

    // Shadow
    Oval(Color.FromArgb(110, 0, 0, 0),
        -60, -5, 120, 17);

    // Rear tyres
    Oval(dark, -48, -25, 25, 38);
    Oval(dark, 25, -25, 25, 38);

    // Main sports car body
    Fill(Shade(c, 1.25), Shade(c, 0.65), -48, -4,
        P(-58, -12), P(-52, -34),
        P(-35, -44), P(35, -44),
        P(52, -34), P(58, -12),
        P(48, -4), P(-48, -4));

    // Rear windshield and cabin
    Fill(Color.FromArgb(110, 175, 205),
        Color.FromArgb(25, 40, 55), -78, -40,
        P(-34, -42), P(-23, -76),
        P(23, -76), P(34, -42));

    // Roof
    Fill(Shade(c, 1.4), Shade(c, 0.85), -85, -74,
        P(-25, -75), P(-17, -85),
        P(17, -85), P(25, -75));

    // Rear lights
    Oval(Color.Red, -48, -35, 15, 10);
    Oval(Color.Red, 33, -35, 15, 10);

    // Rear bumper
    Fill(Color.FromArgb(55, 58, 65),
        Color.FromArgb(20, 22, 26), -15, -5,
        P(-52, -15), P(52, -15),
        P(49, -5), P(-49, -5));

    // Spoiler
    using (var spoilerPen = new Pen(Color.Black, 4f))
    {
        _g.DrawLine(spoilerPen, -37, -48, -37, -57);
        _g.DrawLine(spoilerPen, 37, -48, 37, -57);
        _g.DrawLine(spoilerPen, -47, -57, 47, -57);
    }

    _g.Restore(state);
}

// Overload used by StoppedCarHurdle.
private static void Car(
    Color c,
    double x,
    double z,
    double up)
{
    Car(c, x, z, up, false, 0, 0);
}


    // ============================================================
    // DESERT TERRAIN AND CANYON
    // ============================================================

    private static void DrawDesertTrack(
        double near,
        double far,
        bool odd,
        bool tunnel,
        double time)
    {
        // Wide sandy desert floor.
        Poly(
            odd
                ? Color.FromArgb(198, 145, 78)
                : Color.FromArgb(215, 164, 91),
            At(-75, -0.25, near),
            At(75, -0.25, near),
            At(75, -0.25, far),
            At(-75, -0.25, far));

        // Sandy off-road path.
        // No asphalt and no lane markings.
        Color path = odd
            ? Color.FromArgb(173, 119, 62)
            : Color.FromArgb(188, 133, 72);

        Poly(path,
       At(-DesertHalf, 0.02, near),
       At(DesertHalf, 0.02, near),
       At(DesertHalf, 0.02, far),
       At(-DesertHalf, 0.02, far));
        // Animated sand grooves and tyre marks.
        for (int i = 0; i < 4; i++)
        {
            double offset = i * 1.65;

            double drift =
                (time * (1.8 + i * 0.25) + offset) % 4;

            double grooveX =
                -4.5 + i * 2.8;

            double grooveZ =
                near + drift;

            Line(
                Color.FromArgb(75, 115, 76, 39),
                0.055,
                At(grooveX, 0.055, grooveZ),
                At(grooveX + 0.5, 0.055, grooveZ + 1.8));

            Line(
                Color.FromArgb(45, 245, 194, 123),
                0.045,
                At(grooveX + 0.7, 0.06, grooveZ + 0.2),
                At(grooveX + 0.9, 0.06, grooveZ + 1.5));
        }

        // Rocky edges on both sides of the track.
        foreach (int side in new[] { -1, 1 })
        {
            double edge = side * DesertHalf;

            Poly(Color.FromArgb(145, 91, 49),
                At(edge, 0.02, near),
                At(side * 11.2, 0.02, near),
                At(side * 11.2, 0.02, far),
                At(edge, 0.02, far));

            // Canyon walls follow the same winding centreline.
            double wallX = side * 16.0;
            double topX = side * 20.0;

            Poly(
                odd
                    ? Color.FromArgb(130, 78, 47)
                    : Color.FromArgb(148, 89, 50),
                At(wallX, 0, near),
                At(topX, 8.0, near),
                At(topX, 8.0, far),
                At(wallX, 0, far));

            Poly(Color.FromArgb(179, 116, 63),
                At(topX, 8.0, near),
                At(side * 23, 10.5, near),
                At(side * 23, 10.5, far),
                At(topX, 8.0, far));

            // Rocky canyon cliff faces.
            for (int r = 0; r < 3; r++)
            {
                double rz = near + (far - near) * (0.18 + r * 0.3);
                double rx = side * (10.5 + r * 1.2);

                Poly(
                    Color.FromArgb(
                        115 + r * 8,
                        68 + r * 5,
                        40 + r * 4),
                    At(rx - side * 2.2, 0.2, rz),
                    At(rx, 3.2 + r, rz),
                    At(rx + side * 1.8, 0.2, rz));
            }

            // Scattered rocks outside the driving path.
            double rockZ = near + (far - near) * 0.55;

            Solid(
                Color.FromArgb(115, 76, 48),
                side *12.8,
                rockZ,
                0,
                1.5,
                2.2,
                1.4,
                2.2);

            Solid(
                Color.FromArgb(145, 94, 55),
                side * 14.5,
                rockZ + 2,
                0,
                2.3,
                2.8,
                1.8,
                2.5);
        }

        // Sand dune shapes in the distant desert.
        foreach (int side in new[] { -1, 1 })
        {
            double x = side * 32;

            Poly(Color.FromArgb(205, 155, 83),
                At(x - 12, 0, near),
                At(x, 8, near),
                At(x + 12, 0, near));

            Poly(Color.FromArgb(225, 174, 98),
                At(x - 15, 0, far),
                At(x, 6, far),
                At(x + 15, 0, far));
        }

        if (tunnel)
            DrawCaveTunnel(near, far, odd);
    }

    // Tunnel roof and cave walls.
    private static void DrawCaveTunnel(
        double near,
        double far,
        bool odd)
    {
        Color rock = Color.FromArgb(63, 43, 34);
        Color inner = Color.FromArgb(35, 29, 27);

        Poly(inner,
            At(-10, 0, near),
            At(10, 0, near),
            At(10, 11, near),
            At(-10, 11, near));

        Poly(rock,
            At(-10, 0, near),
            At(-8, 0, near),
            At(-8, 7, near),
            At(-10, 7, near));

        Poly(rock,
            At(8, 0, near),
            At(10, 0, near),
            At(10, 7, near),
            At(8, 7, near));

        for (int k = 0; k < 12; k++)
        {
            double a0 = Math.PI - k * Math.PI / 12;
            double a1 = Math.PI - (k + 1) * Math.PI / 12;

            V A(double a, double z) =>
                At(
                    8 * Math.Cos(a),
                    3.2 + 5.5 * Math.Sin(a),
                    z);

            Poly(
                Shade(rock, 0.8 + 0.35 * (k % 3) / 3.0),
                A(a0, near),
                A(a1, near),
                A(a1, far),
                A(a0, far));
        }

        // Cave entrance rim.
        for (int k = 0; k < 12; k++)
        {
            double a0 = Math.PI - k * Math.PI / 12;
            double a1 = Math.PI - (k + 1) * Math.PI / 12;

            V A(double a) =>
                At(
                    8.4 * Math.Cos(a),
                    3.2 + 5.8 * Math.Sin(a),
                    near);

            Poly(
                odd
                    ? Color.FromArgb(94, 58, 43)
                    : Color.FromArgb(112, 69, 49),
                A(a0),
                A(a1),
                At(8.0 * Math.Cos(a1),
                    3.2 + 5.5 * Math.Sin(a1), near),
                At(8.0 * Math.Cos(a0),
                    3.2 + 5.5 * Math.Sin(a0), near));
        }

        Solid(Color.FromArgb(75, 50, 38),
            -8.7, near + 5, 0, 1.2, 2, 1.3, 2);

        Solid(Color.FromArgb(75, 50, 38),
            8.7, near + 5, 0, 1.2, 2, 1.3, 2);
    }

    // ============================================================
    // LEVEL 2 HAZARDS
    // ============================================================

    private static void Ball(bool football, double x, double z, double y)
    {
        Disc(Color.FromArgb(80, 0, 0, 0),
            At(x, 0.05, z), 0.7);

        V c = At(x, y, z);
        Color col = football ? Color.WhiteSmoke : Color.DarkOrange;

        Disc(Shade(col, 0.65), c, 1.3);
        Disc(col, At(x - 0.15, y + 0.15, z), 1.1);

        if (football)
        {
            Disc(Color.Black, c, 0.42);

            for (int i = 0; i < 5; i++)
            {
                Disc(Color.Black,
                    At(
                        x + Math.Cos(i * 1.256) * 0.95,
                        y + Math.Sin(i * 1.256) * 0.95,
                        z),
                    0.22);
            }
        }
        else
        {
            Line(Color.Black, 0.09,
                At(x - 1.25, y, z),
                At(x + 1.25, y, z));

            Line(Color.Black, 0.09,
                At(x, y - 1.25, z),
                At(x, y + 1.25, z));
        }
    }

    private static void Cutter(FanHurdle fan, double z)
    {
        const double Hub = FanHurdle.HubHeight;

        V P(double deg, double r) =>
            At(
                r * Math.Cos(deg * Math.PI / 180),
                Math.Max(0.05,
                    Hub + r * Math.Sin(deg * Math.PI / 180)),
                z);

        for (int i = 0; i < 36; i++)
        {
            Line(Color.FromArgb(10, 14, 40), 0.55,
                P(i * 10, 6.4),
                P(i * 10 + 10, 6.4));
        }

        for (int k = 0; k < 4; k++)
        {
            double a = fan.BladeAngle + k * 90;

            Line(Color.FromArgb(120, 20, 35), 1.25,
                P(a, 1.2), P(a, 6));

            Line(Color.FromArgb(225, 50, 65), 0.8,
                P(a, 1.2), P(a, 6));

            Line(Color.Gainsboro, 0.6,
                P(a, 1.2), P(a + 90, 1.2));
        }
    }

    private static void DrawFallingRock(
        double x, double z, double time)
    {
        double fall = Math.Abs(Math.Sin(time * 2.5 + z)) * 3.5;

        Disc(Color.FromArgb(90, 45, 25, 10),
            At(x, 0.08, z), 1.5);

        Solid(
            Color.FromArgb(115, 75, 48),
            x, z,
            1.5 + fall,
            3.2 + fall,
            2.4, 1.5, 2.5);

        Line(Color.FromArgb(190, 160, 115), 0.12,
            At(x - 0.7, 2.4 + fall, z - 0.8),
            At(x, 3.0 + fall, z - 0.8));
    }

    private static void DrawSandstorm(
        double x, double z, double time)
    {
        for (int i = 0; i < 24; i++)
        {
            double offset = i * 1.37;

            double px = x + Math.Sin(time * 2 + offset) * 4.5;
            double py = 0.5 + (i % 6) * 0.65;
            double pz = z + Math.Cos(time * 1.5 + offset) * 3.5;

            Disc(
                Color.FromArgb(125, 235, 190, 115),
                At(px, py, pz),
                0.16 + (i % 3) * 0.08);
        }
    }

    // ============================================================
    // HURDLE RENDERING
    // ============================================================

    private static void DrawHurdle(Hurdle h, double time)
    {
        double z = h.Position + 4;

        double x = h is MovingHurdle m
            ? (m.VisualLane - (Track.LaneCount - 1) / 2.0) * LaneSpacing
            : LaneX(h.Lane);

        switch (h)
        {
            case BallHurdle ball:
                Ball(
                    ball.IsFootball,
                    x,
                    z,
                    1.3 + Math.Abs(Math.Sin(time * 4 + z)) * 1.2);
                break;

            case FanHurdle fan:
                Cutter(fan, z);
                break;

            case FallingRockHurdle:
                DrawFallingRock(x, z, time);
                break;

            case SandstormHurdle:
                DrawSandstorm(x, z, time);
                break;

            case CaveHurdle:
                break;

            case PickUp:
            {
                double y = 1.7 + 0.25 * Math.Sin(time * 3 + z);

                Color orb = h is ShieldPickup
                    ? Color.DeepSkyBlue
                    : h is MagnetPickup
                        ? Color.MediumPurple
                        : Color.HotPink;

                Disc(Color.FromArgb(70, orb), At(x, y, z), 1.7);
                Disc(orb, At(x, y, z), 1.1);

                Disc(Color.FromArgb(150, 255, 255, 255),
                    At(x - 0.35, y + 0.4, z), 0.3);

                double f = z - 0.1;

                if (h is ShieldPickup)
                {
                    Poly(Color.White,
                        At(x - 0.5, y + 0.45, f),
                        At(x + 0.5, y + 0.45, f),
                        At(x + 0.5, y - 0.05, f),
                        At(x, y - 0.55, f),
                        At(x - 0.5, y - 0.05, f));
                }
                else if (h is MagnetPickup)
                {
                    Line(Color.White, 0.2,
                        At(x - 0.4, y + 0.45, f),
                        At(x - 0.4, y - 0.2, f));

                    Line(Color.White, 0.2,
                        At(x + 0.4, y + 0.45, f),
                        At(x + 0.4, y - 0.2, f));

                    Line(Color.White, 0.2,
                        At(x - 0.4, y - 0.2, f),
                        At(x + 0.4, y - 0.2, f));

                    Line(Color.Red, 0.22,
                        At(x - 0.4, y + 0.45, f),
                        At(x - 0.4, y + 0.25, f));

                    Line(Color.Red, 0.22,
                        At(x + 0.4, y + 0.45, f),
                        At(x + 0.4, y + 0.25, f));
                }
                else
                {
                    Disc(Color.White,
                        At(x - 0.22, y + 0.2, f), 0.28);

                    Disc(Color.White,
                        At(x + 0.22, y + 0.2, f), 0.28);

                    Poly(Color.White,
                        At(x - 0.48, y + 0.12, f),
                        At(x + 0.48, y + 0.12, f),
                        At(x, y - 0.5, f));
                }

                break;
            }

            case HammerHurdle:
                Line(Color.Silver, 0.25,
                    At(x, 6, z), At(x, 2, z));

                Drum(Color.Crimson, x, z, 0.3, 2.6, 1.25);
                break;

            case TyreHurdle:
                for (int i = 0; i < 3; i++)
                {
                    Drum(
                        i == 1
                            ? Color.Crimson
                            : Color.FromArgb(45, 48, 58),
                        x, z,
                        i * 0.6,
                        i * 0.6 + 0.52,
                        1.1);
                }
                break;

            case TruckHurdle:
                Solid(Color.OrangeRed,
                    x, z + 0.5, 0.6, 3.4, 2.7, 2.7, 5);

                Solid(Color.FromArgb(30, 30, 40),
                    x, z, 0, 0.6, 2.5, 2.5, 4);
                break;

            case StoppedCarHurdle:
                Car(Color.SlateGray, x, z, 0);
                break;

            case LaserGate:
                Drum(Color.Silver, x - 1.4, z, 0, 3.2, 0.18);
                Drum(Color.Silver, x + 1.4, z, 0, 3.2, 0.18);

                for (int i = 1; i <= 3; i++)
                {
                    Line(Color.Red, 0.18,
                        At(x - 1.4, i * 0.85, z),
                        At(x + 1.4, i * 0.85, z));
                }
                break;

            case SlidingBarrier:
                Solid(Color.Gold,
                    x, z, 0.2, 1.7, 2.9, 2.9, 0.7);

                for (double k = -1.1; k < 1; k += 0.8)
                {
                    Line(Color.Black, 0.25,
                        At(x + k, 0.35, z - 0.36),
                        At(x + k + 0.5, 1.55, z - 0.36));
                }
                break;

            case OilPatch:
                Poly(Color.FromArgb(230, 12, 8, 30),
                    Enumerable.Range(0, 10)
                        .Select(i => At(
                            x + 1.4 * Math.Cos(i * 0.628),
                            0.03,
                            z + 2.2 * Math.Sin(i * 0.628)))
                        .ToArray());
                break;

            case BoostPad:
                for (int i = 0; i < 3; i++)
                {
                    Poly(Color.Lime,
                        At(x - 1.2, 0.04, z + i * 1.5),
                        At(x, 0.04, z + i * 1.5 + 1.3),
                        At(x + 1.2, 0.04, z + i * 1.5),
                        At(x, 0.04, z + i * 1.5 + 0.6));
                }
                break;
        }
    }

    // ============================================================
    // ORIGINAL GANTRY
    // ============================================================

    private static void Gantry(
        double z,
        double time,
        string? text)
    {
        Color steel = Color.FromArgb(28, 32, 52);

        foreach (double x in new[] { -Half - 2.2, Half + 2.2 })
            Line(steel, 0.6,
                At(x, 0, z),
                At(x * 0.93, 7.4, z));

        Line(steel, 0.3,
            At(-9.5, 6, z), At(9.5, 6, z));

        Line(steel, 0.3,
            At(-9.5, 7.4, z), At(9.5, 7.4, z));

        for (double x = -9.5; x < 9; x += 1.4)
        {
            Line(steel, 0.14,
                At(x, 6, z), At(x + 0.7, 7.4, z));

            Line(steel, 0.14,
                At(x + 0.7, 7.4, z), At(x + 1.4, 6, z));
        }

        foreach (double x in new[] { -5.5, 5.5 })
        {
            Poly(Color.Black,
                At(x - 1, 5, z),
                At(x + 1, 5, z),
                At(x + 1, 7.6, z),
                At(x - 1, 7.6, z));

            for (int r = 0; r < 3; r++)
            {
                for (int k = -1; k <= 1; k++)
                {
                    Disc(
                        (int)(time * 2) % 3 == r
                            ? (r == 1 ? Color.Lime : Color.Red)
                            : Color.FromArgb(80, 40, 40),
                        At(x + k * 0.6, 5.5 + r * 0.8, z - 0.1),
                        0.24);
                }
            }
        }

        if (text == null ||
            !Project(At(0, 8.6, z), out var p))
            return;

        float h = Math.Max(6f, Px(1.3, z));
        float w = Math.Max(30f, Px(7, z));

        var board = new RectangleF(
            p.X - w / 2,
            p.Y - h / 2,
            w,
            h);

        using var font = new Font(
            "Segoe UI",
            Math.Max(4f, h * 0.6f),
            FontStyle.Bold,
            GraphicsUnit.Pixel);

        using var back = new SolidBrush(
            Color.FromArgb(225, 190, 20, 60));

        using var centre = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        };

        _g.FillRectangle(back, board);

        _g.DrawString(
            text,
            font,
            System.Drawing.Brushes.White,
            board,
            centre);
    }

    // ============================================================
    // ORIGINAL LEVEL 1 SKY
    // ============================================================

    private static void Sky(
        Size size,
        double progress,
        double time)
    {
        float hf = Math.Clamp(
            (float)(_horizon / size.Height),
            0.05f,
            0.95f);

        using (var back = new LinearGradientBrush(
            new PointF(0, 0),
            new PointF(0, size.Height),
            Color.FromArgb(38, 40, 160),
            Color.FromArgb(55, 60, 140)))
        {
            back.InterpolationColors = new ColorBlend(3)
            {
                Colors = new[]
                {
                    Color.FromArgb(38, 40, 160),
                    Color.FromArgb(170, 195, 250),
                    Color.FromArgb(55, 60, 140)
                },
                Positions = new[] { 0f, hf, 1f }
            };

            _g.FillRectangle(
                back, 0, 0, size.Width, size.Height);
        }

        for (int i = 0; i < 80; i++)
        {
            _g.FillEllipse(
                System.Drawing.Brushes.White,
                i * 137 % size.Width,
                i * 53 % (int)(_horizon * 0.8),
                2, 2);
        }

        if (progress < 0.82)
            return;

        var palette = new[]
        {
            Color.Gold,
            Color.DeepPink,
            Color.Cyan,
            Color.Lime,
            Color.OrangeRed,
            Color.MediumPurple
        };

        for (int i = 0; i < 7; i++)
        {
            double cycle = 3.0;
            double local = time + i * 0.43;
            double t = local % cycle;
            int round = (int)(local / cycle);

            double h1 = Math.Abs(Math.Sin(
                (i * 7 + round * 3) * 12.9898)
                * 43758.5453) % 1;

            double h2 = Math.Abs(Math.Sin(
                (i * 5 + round * 11) * 78.233)
                * 12345.6789) % 1;

            float fx = (float)(
                size.Width * (0.1 + 0.8 * h1));

            float fy = (float)(
                _horizon * (0.15 + 0.5 * h2));

            Color col = palette[
                (i + round) % palette.Length];

            if (t < 0.7)
            {
                float ry = (float)(
                    _horizon -
                    (_horizon - fy) * (t / 0.7));

                using var rocket = new Pen(
                    Color.FromArgb(220, 255, 220, 140), 3);

                _g.DrawLine(
                    rocket,
                    fx,
                    ry,
                    fx + (float)Math.Sin(t * 30) * 2,
                    ry + 22);

                continue;
            }

            double tb = t - 0.7;
            double life = 2.2;

            if (tb > life)
                continue;

            if (tb < 0.12)
            {
                using var flash = new SolidBrush(
                    Color.FromArgb(
                        (int)(200 * (1 - tb / 0.12)),
                        col));

                _g.FillEllipse(
                    flash,
                    fx - 12,
                    fy - 12,
                    24,
                    24);
            }

            for (int k = 0; k < 40; k++)
            {
                double a = k * Math.PI * 2 / 40 + i;
                double speed = (k % 2 == 0 ? 95 : 62) * 1.3;

                PointF At2(double tt) => new(
                    fx + (float)(
                        Math.Cos(a) * speed *
                        (1 - Math.Exp(-2.4 * tt))),
                    fy + (float)(
                        Math.Sin(a) * speed *
                        (1 - Math.Exp(-2.4 * tt)) +
                        45 * tt * tt));

                double fade = Math.Max(0, 1 - tb / life);

                for (int j = 0; j < 6; j++)
                {
                    double t0 = tb - j * 0.035;
                    double t1 = tb - (j + 1) * 0.035;

                    if (t1 < 0)
                        break;

                    using var pen = new Pen(
                        Color.FromArgb(
                            (int)(255 * fade * (1 - j / 6.0)),
                            col),
                        3.2f - j * 0.45f)
                    {
                        StartCap = LineCap.Round,
                        EndCap = LineCap.Round
                    };

                    _g.DrawLine(
                        pen,
                        At2(t0),
                        At2(t1));
                }

                PointF head = At2(tb);

                bool twinkle =
                    (int)(time * 16 + k) % 4 == 0;

                using var hb = new SolidBrush(
                    Color.FromArgb(
                        (int)(255 * fade),
                        twinkle
                            ? Color.White
                            : Color.WhiteSmoke));

                _g.FillEllipse(
                    hb,
                    head.X - 1.8f,
                    head.Y - 1.8f,
                    3.6f,
                    3.6f);
            }
        }
    }

    // ============================================================
    // LEVEL 2 DESERT SKY
    // ============================================================

    private static void DesertSky(Size size)
    {
        using var sky = new LinearGradientBrush(
            new PointF(0, 0),
            new PointF(0, size.Height),
            Color.FromArgb(245, 170, 100),
            Color.FromArgb(255, 220, 155));

        _g.FillRectangle(
            sky, 0, 0, size.Width, size.Height);

        float sunX = size.Width * 0.78f;
        float sunY = size.Height * 0.19f;
        float sunSize = Math.Min(
            size.Width, size.Height) * 0.12f;

        using var glow = new SolidBrush(
            Color.FromArgb(45, 255, 240, 170));

        using var sun = new SolidBrush(
            Color.FromArgb(255, 255, 225, 145));

        _g.FillEllipse(
            glow,
            sunX - sunSize * 0.7f,
            sunY - sunSize * 0.7f,
            sunSize * 2.4f,
            sunSize * 2.4f);

        _g.FillEllipse(
            sun,
            sunX - sunSize / 2,
            sunY - sunSize / 2,
            sunSize,
            sunSize);
    }

    // ============================================================
    // MAIN DRAW METHOD
    // ============================================================

    public static void Draw(
        Graphics g,
        Size size,
        RaceEngine engine)
    {
        _g = g;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        PlayerDriver player = engine.Player;
        Track track = engine.Context.Track;

        double time = engine.Elapsed;
        double length = track.LengthMeters;
        double progress = player.Distance / length;

        int level = engine.Request.LevelNumber;

        // Set terrain mode before camera and objects use Cx/Cy.
        // Level 1 uses the exact original Cx/Cy formulas.
        _desertMode = level == 2;

        foreach (var d in engine.Drivers)
        {
            var s = Lanes.GetOrCreateValue(d);

            s.X = double.IsNaN(s.X)
                ? LaneX(d.Lane)
                : s.X + (LaneX(d.Lane) - s.X) * 0.25;
        }

        double px = Lanes.GetOrCreateValue(player).X;

        _camZ = player.Distance - 13.5;

        // Keep the original Level 1 camera height.
        // Level 2 camera follows the road height behind the Jeep.
        _camY = level == 2
            ? Cy(_camZ) + 5.8
            : Cy(player.Distance) + 5.8;

        _camX = Cx(_camZ) + px * 0.75;

        _slope =
            (Cx(player.Distance + 30) - Cx(_camZ)) /
            (player.Distance + 30 - _camZ);

        _f = Math.Min(
            size.Height * 0.98,
            size.Width * 0.8);

        _cx = size.Width / 2.0;
        _horizon = size.Height * 0.36;

        double shake = player.HitFlashTimer > 0
            ? Math.Sin(time * 70) *
                Math.Min(1, player.HitFlashTimer)
            : 0;

        _cx += shake * 7;
        _horizon += shake * 4;

        if (level == 2)
            DesertSky(size);
        else
            Sky(size, progress, time);

        const double seg = 4;

        double first = Math.Floor(_camZ / seg) * seg;

        for (int step = 111; step >= 0; step--)
        {
            bool road = step >= 56;
            int i = step % 56;

            double z0 = first + i * seg;
            double z1 = z0 + seg;

            bool odd = (int)(z0 / seg) % 2 == 0;
            double part = z0 / length;

            bool tunnel = level == 2 &&
                engine.Context.Hurdles
                    .OfType<CaveHurdle>()
                    .Any(c =>
                        z0 >= c.Position &&
                        z0 < c.Position + 85);

            double near = Math.Max(z0, _camZ + 2.1);

            if (near >= z1)
                continue;

            void Strip(
                Color c,
                double a,
                double b,
                double ya,
                double yb) =>
                Poly(c,
                    At(a, ya, near),
                    At(b, yb, near),
                    At(b, yb, z1),
                    At(a, ya, z1));

            // ----------------------------------------------------
            // LEVEL 2: DESERT TERRAIN INSTEAD OF ROAD
            // ----------------------------------------------------

            if (level == 2 && road)
            {
                DrawDesertTrack(
                    near,
                    z1,
                    odd,
                    tunnel,
                    time);

                continue;
            }

            // ----------------------------------------------------
            // ORIGINAL LEVEL 1 ROAD
            // ----------------------------------------------------

            if (road)
            {
                if (tunnel)
                {
                    V Arc(int k, double az) =>
                        At(
                            10 * Math.Cos(
                                (-12 + k * 17) * Math.PI / 180),
                            Math.Max(
                                0,
                                3 + 10 * Math.Sin(
                                    (-12 + k * 17) * Math.PI / 180)),
                            az);

                    for (int k = 0; k < 12; k++)
                    {
                        double glow =
                            0.45 + 0.75 *
                            Math.Abs(k - 5.5) / 5.5;

                        Poly(
                            Shade(
                                Color.FromArgb(
                                    14,
                                    odd ? 80 : 100,
                                    odd ? 175 : 200),
                                glow),
                            Arc(k, near),
                            Arc(k + 1, near),
                            Arc(k + 1, z1),
                            Arc(k, z1));

                        if ((int)(z0 / seg) % 5 == 0)
                        {
                            Line(
                                Color.DeepSkyBlue,
                                0.2,
                                Arc(k, z0),
                                Arc(k + 1, z0));
                        }
                    }
                }
                else
                {
                    foreach (int side in new[] { -1, 1 })
                    {
                        Strip(
                            Color.FromArgb(60, 180, 245),
                            side * Half,
                            side * 9.2,
                            0, 0);

                        Strip(
                            odd
                                ? Color.FromArgb(190, 45, 90)
                                : Color.FromArgb(165, 35, 75),
                            side * 9.2,
                            side * 9.8,
                            0, 1.6);

                        if (part < 0.82 || part > 1.05)
                            continue;

                        Strip(Color.FromArgb(30, 32, 56),
                            side * 9.8, side * 14, 0, 0);

                        Strip(
                            Color.FromArgb(40,
                                odd ? 125 : 140, 225),
                            side * 10.5, side * 11,
                            1.8, 4.5);

                        Strip(Color.FromArgb(14, 16, 34),
                            side * 11, side * 14,
                            4.5, 9.5);
                    }
                }

                Color roadColor = tunnel
                    ? Color.FromArgb(18, 26, 62)
                    : Color.FromArgb(66, 76, 102);

                Strip(roadColor, -Half, Half, 0, 0);

                foreach (int side in new[] { -1, 1 })
                {
                    Color borderColor = odd
                        ? Color.FromArgb(230, 55, 85)
                        : Color.White;

                    Strip(
                        borderColor,
                        side * (Half - 0.8),
                        side * Half,
                        0.02,
                        0.02);

                    for (int lane = 1;
                        lane < Track.LaneCount;
                        lane++)
                    {
                        Strip(
                            Color.FromArgb(120, 220, 230, 255),
                            LaneX(lane) - LaneW / 2 - 0.07,
                            LaneX(lane) - LaneW / 2 + 0.07,
                            0.02,
                            0.02);
                    }
                }

                continue;
            }

            // ----------------------------------------------------
            // OBJECTS, HAZARDS, CARS AND COINS
            // ----------------------------------------------------

            bool In(double z) =>
                z >= z0 && z < z1;

            if (!tunnel &&
                (int)(z0 / seg) % 40 == 8 &&
                level != 2)
            {
                Gantry(z0, time, null);
            }

            if (In(length) && level != 2)
                Gantry(length, time, "★ FINISH ★");

            // Original Level 1 finish flames.
            if (level != 2)
            {
                for (int k = 0; k < 4; k++)
                {
                    double jz = length - 95 + k * 22;

                    if (!In(jz))
                        continue;

                    foreach (int side in new[] { -1, 1 })
                    {
                        Solid(Color.FromArgb(10, 10, 16),
                            side * 11.6, jz,
                            0, 0.7, 1.7, 1.7, 1.7);

                        Solid(Color.FromArgb(55, 58, 84),
                            side * 11.6, jz,
                            0.7, 0.78, 1.3, 1.3, 1.3);

                        FlameEffect(
                            At(side * 11.6, 0.78, jz),
                            7, time, jz + side);
                    }
                }

                if (!tunnel &&
                    part <= 0.82 &&
                    (int)(z0 / seg) % 6 == 0)
                {
                    foreach (int side in new[] { -1, 1 })
                    {
                        Line(Color.Silver, 0.12,
                            At(side * 10.5, 0, z0),
                            At(side * 10.5, 4.5, z0));

                        Solid(Color.FromArgb(25, 95, 215),
                            side * 10.5, z0,
                            2.2, 4.5, 0.9, 0.9, 0.1);
                    }
                }
            }

            // Coins.
            foreach (var coin in engine.Context.Coins)
            {
                if (coin.IsCollected || !In(coin.Distance))
                    continue;

                V c = At(
                    LaneX(coin.Lane),
                    1.1,
                    coin.Distance);

                if (!Project(c, out var p))
                    continue;

                float r = Px(0.6, c.Z);

                float w = r *
                    (float)Math.Max(
                        0.2,
                        Math.Abs(Math.Cos(time * 4)));

                g.FillEllipse(
                    System.Drawing.Brushes.Gold,
                    p.X - w,
                    p.Y - r,
                    w * 2,
                    r * 2);

                g.FillEllipse(
                    System.Drawing.Brushes.Orange,
                    p.X - w / 2,
                    p.Y - r / 2,
                    w,
                    r);
            }

            // All existing hurdles.
            foreach (var h in engine.Context.Hurdles
                .Where(item => In(item.Position + 4)))
            {
                DrawHurdle(h, time);
            }

            // Player and AI vehicles.
            foreach (var d in engine.Drivers
                .Where(o => In(o.Distance))
                .OrderByDescending(o => o.Distance))
            {
                bool me = ReferenceEquals(d, player);

                double x = Lanes.GetOrCreateValue(d).X;

                double up = me
                    ? player.JumpHeight * 3
                    : 0;

                Color paint = Color.FromArgb(25, 95, 235);

                if (!me)
                {
                    paint = new[]
                    {
                        Color.FromArgb(245, 170, 20),
                        Color.WhiteSmoke,
                        Color.FromArgb(215, 35, 55),
                        Color.SeaGreen
                    }[
                        Math.Abs(d.Name.Sum(ch => (int)ch)) % 4
                    ];
                }

                // Level 2: every vehicle is a Jeep.
                // Level 1: original sports car remains.
                Car(
                    paint,
                    x,
                    d.Distance,
                    up,
                    level == 2,
                    time,
                    d.Distance * 2.8);

                if (me && player.ShieldCharges > 0)
                {
                    Disc(
                        Color.FromArgb(55, 70, 190, 255),
                        At(x, 1.4, d.Distance),
                        3.1);

                    Disc(
                        Color.FromArgb(70, 200, 240, 255),
                        At(x - 0.4, 1.9, d.Distance),
                        2.2);
                }

                if (me ||
                    !Project(At(x, 3, d.Distance), out var tag))
                    continue;

                int rank = engine.GetPosition(d);

                string label = rank == 1 ? "1st"
                    : rank == 2 ? "2nd"
                    : rank == 3 ? "3rd"
                    : rank + "th";

                float fs = Math.Clamp(
                    Px(0.8, d.Distance),
                    9f,
                    26f);

                using var font = new Font(
                    "Segoe UI",
                    fs,
                    FontStyle.Bold | FontStyle.Italic,
                    GraphicsUnit.Pixel);

                g.FillRectangle(
                    System.Drawing.Brushes.Black,
                    tag.X - fs * 1.2f,
                    tag.Y - fs,
                    fs * 2.4f,
                    fs * 1.4f);

                g.DrawString(
                    label,
                    font,
                    System.Drawing.Brushes.White,
                    tag.X - fs,
                    tag.Y - fs * 0.95f);
            }
        }
    }

    // ============================================================
    // ORIGINAL LEVEL 1 FLAME EFFECT
    // ============================================================

    private static void FlameEffect(
        V basePoint,
        double height,
        double time,
        double seed)
    {
        if (!Project(basePoint, out var p))
            return;

        float w = Px(0.42, basePoint.Z);

        float h = Px(height, basePoint.Z) *
            (float)(
                0.8 +
                0.2 *
                Math.Sin(time * 14 + seed) *
                Math.Sin(time * 5 + seed));

        float sway =
            (float)Math.Sin(time * 8 + seed * 2) *
            w * 0.5f;

        using (var glow = new SolidBrush(
            Color.FromArgb(70, 255, 120, 20)))
        {
            _g.FillEllipse(
                glow,
                p.X - w * 2.2f,
                p.Y - w * 1.2f,
                w * 4.4f,
                w * 2f);
        }

        var layers = new[]
        {
            (1.0f, Color.FromArgb(200, 235, 70, 0)),
            (0.62f, Color.FromArgb(235, 255, 150, 10)),
            (0.3f, Color.FromArgb(255, 255, 240, 150))
        };

        foreach (var (k, col) in layers)
        {
            float ww = w * k;
            float hh = h * (0.6f + 0.4f * k);

            using var path = new GraphicsPath();

            path.AddBezier(
                p.X - ww, p.Y,
                p.X - ww * 1.3f,
                p.Y - hh * 0.35f,
                p.X + sway * 0.5f - ww * 0.5f,
                p.Y - hh * 0.75f,
                p.X + sway,
                p.Y - hh);

            path.AddBezier(
                p.X + sway, p.Y,
                p.X + sway * 0.5f + ww * 0.5f,
                p.Y - hh * 0.75f,
                p.X + ww * 1.3f,
                p.Y - hh * 0.35f,
                p.X + ww,
                p.Y);

            path.CloseFigure();

            using var b = new SolidBrush(col);
            _g.FillPath(b, path);
        }

        for (int i = 0; i < 7; i++)
        {
            double t =
                (time * 1.1 + seed * 0.37 + i * 0.143) % 1.0;

            float sx = p.X +
                (float)Math.Sin(
                    seed * 3 + i * 2.1 + time * 2) *
                w * 1.8f * (float)t;

            float sy = p.Y - h * (float)t * 1.25f;

            float r = Math.Max(
                1f,
                w * 0.18f * (float)(1 - t));

            using var b = new SolidBrush(
                Color.FromArgb(
                    (int)(255 * (1 - t)),
                    255, 200, 80));

            _g.FillEllipse(
                b,
                sx - r,
                sy - r,
                r * 2,
                r * 2);
        }
    }
}