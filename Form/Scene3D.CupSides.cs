using System.Drawing.Drawing2D;
using NitroRivals.Models;

namespace NitroRivals.Forms;

/// <summary>Cup-race only: grandstands with a crowd, pennants and championship banners beside the road.</summary>
internal static partial class Scene3D
{
    private static readonly Color[] CupShirts =
    {
        Color.FromArgb(235, 70, 70), Color.FromArgb(250, 190, 40), Color.FromArgb(60, 190, 250),
        Color.FromArgb(160, 240, 60), Color.FromArgb(190, 120, 250), Color.White
    };

    /// <summary>Call right after Scene3D.Draw. Uses the camera set by that call.</summary>
    public static void DrawCupSides(Graphics g, double time)
    {
        _g = g;
        double length = _track.LengthMeters;
        const double seg = 4;
        double first = Math.Floor(_camZ / seg) * seg;

        for (int i = 44; i >= 0; i--)   // far to near
        {
            double z0 = first + i * seg, z1 = z0 + seg;
            double near = Math.Max(z0, _camZ + 2.1);
            if (near >= z1 || z0 > length) continue;
            int idx = (int)(z0 / seg);

            foreach (int side in new[] { -1, 1 })
            {
                // stand wall and sloped seating
                Poly(Color.FromArgb(24, 26, 46),
                    At(side * 10.2, 0, near), At(side * 10.2, 1.2, near),
                    At(side * 10.2, 1.2, z1), At(side * 10.2, 0, z1));
                Poly(Color.FromArgb(48, 52, 84),
                    At(side * 10.2, 1.2, near), At(side * 15, 5, near),
                    At(side * 15, 5, z1), At(side * 10.2, 1.2, z1));

                // crowd: 3 rows, 3 people per segment, with gaps
            for (int r = 0; r < 3; r++)
                {
                    double x = side * (11.0 + r * 1.2);
                    double y = 1.2 + (Math.Abs(x) - 10.2) * 0.79;
                    for (int k = 0; k < 3; k++)
                    {
                        double z = z0 + (k + 0.5) * seg / 3;
                        if (z < _camZ + 2.5) continue;
                        double bob = Math.Max(0, Math.Sin(time * 7 + idx * 1.7 + k * 2.3 + r)) * 0.25;
                        Color shirt = CupShirts[Math.Abs(idx * 7 + k * 3 + r * 5 + (side > 0 ? 1 : 0)) % CupShirts.Length];
                        Disc(shirt, At(x, y + 0.5 + bob, z), 0.4);
                        Disc(Color.FromArgb(240, 205, 160), At(x, y + 1.05 + bob, z), 0.27);
                    }
                }

                // pennant poles at the back of the stand
                if (idx % 10 == 5)
                {
                    double pz = z0 + 2;
                    Line(Color.Silver, 0.15, At(side * 15, 0, pz), At(side * 15, 7.5, pz));
                    Poly(idx % 20 == 5 ? Color.FromArgb(255, 140, 0) : Color.FromArgb(0, 200, 255),
                        At(side * 15, 7.5, pz), At(side * 11.5, 7.0, pz), At(side * 15, 5.5, pz));
                }
            }
        }

        // championship banners across the road
        for (double gz = Math.Ceiling(_camZ / 160) * 160; gz < _camZ + 224; gz += 160)
        {
            double part = gz / length;
            bool inTunnel = _track.Scenery == TrackScenery.City && part > 0.45 && part < 0.65;
            if (gz > 20 && gz < length - 40 && !inTunnel)
            {
                Gantry(gz, time, null);
                DrawCupBoard(gz);
            }
        }
    }

    /// <summary>Black banner with a gold edge; the text is sized to always fit inside it.</summary>
    private static void DrawCupBoard(double z)
    {
        if (z - _camZ < 9.0 || !Project(At(0, 8.8, z), out var p)) return;

        float h = Math.Max(8f, Px(1.5, z));
        float w = Math.Max(60f, Px(9, z));
        var board = new RectangleF(p.X - w / 2, p.Y - h / 2, w, h);

        using var back = new SolidBrush(Color.FromArgb(240, 10, 10, 16));
        using var edge = new Pen(Color.Gold, Math.Max(1f, h * 0.07f));
        _g.FillRectangle(back, board);
        _g.DrawRectangle(edge, board.X, board.Y, board.Width, board.Height);

        float fontSize = Math.Max(4f, Math.Min(h * 0.5f, w / 12.5f));
        using var font = new Font("Segoe UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel);
        using var text = new SolidBrush(Color.Gold);
        using var centre = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap
        };
        _g.DrawString("CHAMPIONSHIP CUP", font, text, board, centre);
    }
}