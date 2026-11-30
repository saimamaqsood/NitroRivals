using System.Data;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using NitroRivals.Drivers;
using NitroRivals.Hurdles;
using NitroRivals.Models;
using NitroRivals.Repositories;
using NitroRivals.Services;

namespace NitroRivals.Forms;

/// <summary>The race screen: top-down GDI+ view, timer-driven game loop.</summary>
public class RaceForm : Form
{
    private static readonly Font HudTitle = new("Segoe UI", 12f, FontStyle.Bold);
    private static readonly Font HudText = new("Segoe UI", 11f);
    private static readonly Font HudSmall = new("Segoe UI", 9f);
    private static readonly Font BigText = new("Segoe UI", 64f, FontStyle.Bold);
    private static readonly Color[] RivalColors =
        { Color.DodgerBlue, Color.MediumSeaGreen, Color.MediumOrchid };

    private readonly RaceRequest _request;
    private readonly RaceEngine _engine;
    private readonly int _playerCarId;
    private readonly RaceCanvas _canvas;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly Stopwatch _clock = new();

    private double _lastTime;
    private double _countdown = 3.5;     // seconds before the lights go out
    private bool _saved;
    private int _lastHurdlesHit;

    /// <summary>Result of sp_SaveRaceResult, or null if the race was abandoned.</summary>
    public DataRow? Outcome { get; private set; }

    /// <summary>Builds and shows the race. Returns the saved result, or null.</summary>
    public static DataRow? Launch(IWin32Window owner, RaceRequest request)
    {
        RaceEngine engine;
        int carId;
        try
        {
            engine = RaceSetup.Build(request, out carId);
        }
        catch (Exception ex)
        {
            FormUi.Error("Could not start the race: " + ex.Message);
            return null;
        }

        using var form = new RaceForm(request, engine, carId);
        form.ShowDialog(owner);
        return form.Outcome;
    }

    private RaceForm(RaceRequest request, RaceEngine engine, int playerCarId)
    {
        _request = request;
        _engine = engine;
        _playerCarId = playerCarId;

        FormUi.Setup(this, "Nitro Rivals - " + request.Title, 900, 700);
        KeyPreview = true;

        _canvas = new RaceCanvas { Dock = DockStyle.Fill };
        _canvas.Paint += (s, e) => Draw(e.Graphics, _canvas.ClientSize);
        Controls.Add(_canvas);

        _timer = new System.Windows.Forms.Timer { Interval = 16 };
        _timer.Tick += OnTick;

        Shown += (s, e) => { _clock.Start(); _timer.Start(); };
        FormClosing += (s, e) => _timer.Stop();
        KeyUp += (s, e) =>
        {
            if (e.KeyCode == Keys.Space) _engine.Player.NitroPressed = false;
        };
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Left:   _engine.Player.MoveLane(-1); return true;
            case Keys.Right:  _engine.Player.MoveLane(1);  return true;
            case Keys.Space:  _engine.Player.NitroPressed = true; NitroRivals.Services.SoundService.PlayNitro(); return true;
            case Keys.Escape: Close(); return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // ------------------------------------------------------------ game loop
    private void OnTick(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        double dt = Math.Min(now - _lastTime, 0.05);
        _lastTime = now;

        if (_countdown > 0)
            _countdown -= dt;
        else if (!_engine.IsFinished)
            _engine.Tick(dt);
            if (_engine.Player.HurdlesHit > _lastHurdlesHit) { _lastHurdlesHit = _engine.Player.HurdlesHit; NitroRivals.Services.SoundService.PlayHit(); }

        _canvas.Invalidate();

                if (_engine.IsCrashed && !_saved)
            HandleCrash();
        else if (_engine.IsFinished && !_saved)
            FinishRace();
    }

    private void FinishRace()
    {
        NitroRivals.Services.SoundService.PlayFinish();
        _saved = true;
        _timer.Stop();

        int position = _request.Mode == RaceModes.TimeTrial ? 1 : _engine.GetPosition(_engine.Player);
        double time = _engine.Player.FinishTime;

        try
        {
            Outcome = new RaceRepository().SaveRaceResult(
                _request, Session.Id, _playerCarId, position, time);
            Session.Coins = (int)Outcome["NewCoins"];

            string text = _request.Mode == RaceModes.TimeTrial
                ? $"Time: {time:F2} s"
                : $"You finished {Ordinal(position)} in {time:F2} s";

            text += $"\n\nCoins earned: +{Outcome["CoinsEarned"]}";
            text += _request.Mode == RaceModes.Cup
                ? $"\nCup points: +{Outcome["PointsEarned"]}"
                : $"\nRank points: +{Outcome["PointsEarned"]}  ({Outcome["RankTier"]})";
            if ((bool)Outcome["UnlockedNextLevel"])
                text += "\n\nNext level unlocked!";

            FormUi.Info(text);
        }
        catch (Exception ex)
        {
            FormUi.Error("Your result could not be saved: " + ex.Message);
        }
        Close();
    }

    private static string Ordinal(int n) => n switch { 1 => "1st", 2 => "2nd", 3 => "3rd", _ => n + "th" };

    // ------------------------------------------------------------ drawing
    private static float GetCurveOffset(Track track, double distance)
    {
        float offset = 0f;
        for (int i = 0; i < track.CornerPositions.Count; i++)
        {
            double start = track.CornerPositions[i];
            double end = start + Track.CornerLength;
            if (distance >= start - 35 && distance <= end + 35)
            {
                double t = (distance - (start - 35)) / (Track.CornerLength + 70);
                double clamped = Math.Clamp(t, 0.0, 1.0);
                double dir = (i % 2 == 0) ? 1.0 : -1.0;
                offset += (float)(Math.Sin(clamped * Math.PI) * 58.0 * dir);
            }
        }
        return offset;
    }

    private void RestartRace()
    {
        try
        {
            var freshEngine = RaceSetup.Build(_request, out int freshCarId);
            _timer.Stop();
            Close();
            var dialogResult = MessageBox.Show(
                this,
                "Your car crashed into another racer! Game Out.\n\nDo you want to Play Again from the start?",
                "Game Over - Car Crashed",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (dialogResult == DialogResult.Yes)
            {
                using var nextForm = new RaceForm(_request, freshEngine, freshCarId);
                nextForm.ShowDialog();
                Outcome = nextForm.Outcome;
            }
        }
        catch (Exception ex)
        {
            FormUi.Error("Could not restart race: " + ex.Message);
        }
    }

    private void HandleCrash()
    {
        if (_saved) return;
        _saved = true;
        _timer.Stop();
        NitroRivals.Services.SoundService.PlayHit();
        RestartRace();
    }

    // ------------------------------------------------------------ drawing
    private void Draw(Graphics g, Size size)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.FromArgb(14, 23, 38));

        Track track = _engine.Context.Track;
        PlayerDriver player = _engine.Player;

        const int hudWidth = 230;
        int roadWidth = Math.Min(size.Width - hudWidth - 90, 340);
        int baseRoadX = (size.Width - hudWidth - roadWidth) / 2;
        int laneWidth = roadWidth / Track.LaneCount;
        roadWidth = laneWidth * Track.LaneCount;

        double scale = size.Height / 220.0;
        double camera = player.Distance - 30;

        float Y(double distance) => (float)(size.Height - (distance - camera) * scale);
        float RoadCenterX(double distance) => baseRoadX + roadWidth / 2f + GetCurveOffset(track, distance);

        // Curvy road segments with red/white kerbs and corner zones
        int stepPx = 12;
        for (int py = size.Height; py >= -stepPx; py -= stepPx)
        {
            double dist = camera + (size.Height - py) / scale;
            float cx = RoadCenterX(dist);
            float rx = cx - roadWidth / 2f;

            bool inCorner = track.CornerPositions.Any(st => dist >= st && dist <= st + Track.CornerLength);
            using (var rd = new SolidBrush(inCorner ? Color.FromArgb(46, 52, 66) : Color.FromArgb(36, 42, 54)))
                g.FillRectangle(rd, rx, py - stepPx, roadWidth, stepPx + 1);

            int band = Math.Abs((int)Math.Floor(dist / 6.0));
            Brush kb = (band % 2 == 0) ? System.Drawing.Brushes.Crimson : System.Drawing.Brushes.WhiteSmoke;
            g.FillRectangle(kb, rx - 8, py - stepPx, 8, stepPx + 1);
            g.FillRectangle(kb, rx + roadWidth, py - stepPx, 8, stepPx + 1);

            if (inCorner)
            {
                using var cornerTint = new SolidBrush(Color.FromArgb(42, 255, 115, 29));
                g.FillRectangle(cornerTint, rx, py - stepPx, roadWidth, stepPx + 1);
            }

            using var dash = new Pen(Color.FromArgb(135, 226, 232, 240), 1.8f) { DashStyle = DashStyle.Dash };
            for (int i = 1; i < Track.LaneCount; i++)
            {
                float lx = rx + i * laneWidth;
                g.DrawLine(dash, lx, py, lx, py - stepPx);
            }

            using var edge = new Pen(Color.FromArgb(241, 245, 249), 2f);
            g.DrawLine(edge, rx, py, rx, py - stepPx);
            g.DrawLine(edge, rx + roadWidth, py, rx + roadWidth, py - stepPx);
        }

        // Start and finish lines
        float startY = Y(0);
        if (startY >= -15 && startY <= size.Height + 15)
        {
            float srx = RoadCenterX(0) - roadWidth / 2f;
            using var sb = new SolidBrush(Color.White);
            g.FillRectangle(sb, srx, startY - 4, roadWidth, 8);
        }
        float finY = Y(track.LengthMeters);
        if (finY >= -15 && finY <= size.Height + 15)
        {
            float frx = RoadCenterX(track.LengthMeters) - roadWidth / 2f;
            using var fb = new SolidBrush(Color.Gold);
            g.FillRectangle(fb, frx, finY - 4, roadWidth, 8);
        }

        // Hurdles
        foreach (Hurdle h in _engine.Context.Hurdles)
        {
            double hd = h.Position + Hurdle.Length / 2;
            float y = Y(hd);
            if (y < -40 || y > size.Height + 40) continue;
            float rx = RoadCenterX(hd) - roadWidth / 2f;
            float cx = rx + h.Lane * laneWidth + laneWidth / 2f;
            DrawHurdle(g, h, cx, y);
        }

        // Cars (furthest ahead drawn last)
        foreach (IDriver d in _engine.Drivers.OrderBy(d => d.Distance))
        {
            float y = Y(d.Distance);
            if (y < -60 || y > size.Height + 60) continue;
            float rx = RoadCenterX(d.Distance) - roadWidth / 2f;
            float cx = rx + d.Lane * laneWidth + laneWidth / 2f;

            Color col = d == player
                ? Color.FromArgb(255, 90, 31)
                : RivalColors[Math.Max(0, _engine.Drivers.ToList().IndexOf(d) - 1) % RivalColors.Length];
            DrawCar(g, cx, y, col, d.IsNitroActive);
        }

        DrawHud(g, size, hudWidth);

        if (_countdown > 0)
        {
            string txt = _countdown > 2.5 ? "3" : _countdown > 1.5 ? "2" : _countdown > 0.5 ? "1" : "GO!";
            SizeF sz = g.MeasureString(txt, BigText);
            float centerRoadX = RoadCenterX(player.Distance);
            g.DrawString(txt, BigText, System.Drawing.Brushes.Gold,
                centerRoadX - sz.Width / 2f, size.Height / 2f - sz.Height / 2f);
        }
    }

    private static void DrawHurdle(Graphics g, Hurdle hurdle, float cx, float y)
    {
        switch (hurdle)
        {
            case TyreHurdle:
                using (var sh = new SolidBrush(Color.FromArgb(110, 0, 0, 0)))
                    g.FillEllipse(sh, cx - 23, y - 9, 46, 22);
                using (var outer = new SolidBrush(Color.FromArgb(30, 35, 42)))
                    g.FillEllipse(outer, cx - 22, y - 12, 44, 22);
                using (var rim = new SolidBrush(Color.FromArgb(226, 232, 240)))
                    g.FillEllipse(rim, cx - 12, y - 7, 24, 12);
                using (var hub = new SolidBrush(Color.FromArgb(15, 23, 42)))
                    g.FillEllipse(hub, cx - 6, y - 4, 12, 6);
                break;
            case OilPatch:
                using (var oil = new SolidBrush(Color.FromArgb(235, 15, 23, 42)))
                    g.FillEllipse(oil, cx - 30, y - 15, 60, 30);
                using (var sheen = new SolidBrush(Color.FromArgb(195, 56, 189, 248)))
                    g.FillEllipse(sheen, cx - 18, y - 8, 22, 11);
                break;
            case StoppedCarHurdle:
                using (var carBody = new SolidBrush(Color.FromArgb(100, 116, 139)))
                    g.FillRectangle(carBody, cx - 15, y - 24, 30, 48);
                using (var glass = new SolidBrush(Color.FromArgb(30, 41, 59)))
                    g.FillRectangle(glass, cx - 10, y - 14, 20, 14);
                using (var tail = new SolidBrush(Color.FromArgb(239, 68, 68)))
                {
                    g.FillRectangle(tail, cx - 13, y + 18, 9, 5);
                    g.FillRectangle(tail, cx + 4, y + 18, 9, 5);
                }
                break;
            default:
                using (var redBar = new SolidBrush(Color.FromArgb(239, 68, 68)))
                    g.FillRectangle(redBar, cx - 17, y - 8, 34, 16);
                using (var stripe = new SolidBrush(Color.FromArgb(250, 204, 21)))
                    g.FillRectangle(stripe, cx - 7, y - 8, 14, 16);
                break;
        }
    }

    private static void DrawCar(Graphics g, float cx, float y, Color color, bool nitro)
    {
        using (var sh = new SolidBrush(Color.FromArgb(95, 0, 0, 0)))
            g.FillRectangle(sh, cx - 14, y - 21, 30, 48);

        if (nitro)
        {
            PointF[] outerFlame = { new(cx - 10, y + 24), new(cx + 10, y + 24), new(cx, y + 54) };
            PointF[] innerFlame = { new(cx - 5, y + 24), new(cx + 5, y + 24), new(cx, y + 40) };
            using var f1 = new SolidBrush(Color.FromArgb(235, 255, 90, 31));
            using var f2 = new SolidBrush(Color.FromArgb(255, 253, 224, 71));
            g.FillPolygon(f1, outerFlame);
            g.FillPolygon(f2, innerFlame);
        }

        using (var wheelBrush = new SolidBrush(Color.FromArgb(15, 23, 42)))
        {
            g.FillRectangle(wheelBrush, cx - 17, y - 19, 5, 13);
            g.FillRectangle(wheelBrush, cx + 12, y - 19, 5, 13);
            g.FillRectangle(wheelBrush, cx - 17, y + 7, 5, 13);
            g.FillRectangle(wheelBrush, cx + 12, y + 7, 5, 13);
        }

        using (var body = new SolidBrush(color))
        using (var borderPen = new Pen(Color.FromArgb(248, 250, 252), 1.5f))
        {
            g.FillRectangle(body, cx - 13, y - 24, 26, 48);
            g.DrawRectangle(borderPen, cx - 13, y - 24, 26, 48);
        }

        using (var cabin = new SolidBrush(Color.FromArgb(235, 15, 23, 42)))
            g.FillRectangle(cabin, cx - 9, y - 13, 18, 16);
        using (var glass = new SolidBrush(Color.FromArgb(145, 186, 230, 253)))
            g.FillRectangle(glass, cx - 8, y - 12, 16, 5);

        using (var head = new SolidBrush(Color.FromArgb(255, 254, 240, 138)))
        {
            g.FillRectangle(head, cx - 11, y - 24, 6, 3);
            g.FillRectangle(head, cx + 5, y - 24, 6, 3);
        }
        using (var tail = new SolidBrush(Color.FromArgb(255, 248, 113, 113)))
        {
            g.FillRectangle(tail, cx - 11, y + 21, 6, 3);
            g.FillRectangle(tail, cx + 5, y + 21, 6, 3);
        }
    }

    private void DrawHud(Graphics g, Size size, int hudWidth)
    {
        PlayerDriver p = _engine.Player;
        Track track = _engine.Context.Track;
        int x = size.Width - hudWidth;
        int left = x + 16;
        int barW = hudWidth - 32;
        int y = 16;

        using (var panel = new SolidBrush(Color.FromArgb(245, 15, 23, 42)))
            g.FillRectangle(panel, x, 0, hudWidth, size.Height);
        using (var divider = new Pen(Color.FromArgb(51, 65, 85), 2f))
            g.DrawLine(divider, x, 0, x, size.Height);

        g.DrawString(_request.Title, HudTitle, System.Drawing.Brushes.White, new RectangleF(left, y, hudWidth - 28, 52));
        y += 62;

        using var cyanBrush = new SolidBrush(Color.FromArgb(56, 189, 248));
        using var mutedBrush = new SolidBrush(Color.FromArgb(148, 163, 184));
        using var cardBg = new SolidBrush(Color.FromArgb(30, 41, 59));
        using var hitBrush = new SolidBrush(Color.FromArgb(251, 146, 60));
        using var vehicleBrush = new SolidBrush(Color.FromArgb(203, 213, 225));

        g.DrawString($"Speed       {p.Speed * 3.6:F0} km/h", HudText, cyanBrush, left, y); y += 28;
        if (_request.Mode != RaceModes.TimeTrial)
        {
            g.DrawString($"Position    {_engine.GetPosition(p)} / {_engine.Drivers.Count}", HudText, System.Drawing.Brushes.White, left, y);
            y += 28;
        }
        g.DrawString($"Time        {_engine.Elapsed:F1} s", HudText, System.Drawing.Brushes.White, left, y); y += 28;
        g.DrawString($"Hurdles Hit {p.HurdlesHit}", HudText, System.Drawing.Brushes.White, left, y); y += 28;

        if (p.HitFlashTimer > 0 && !string.IsNullOrWhiteSpace(p.LastHitHurdle))
            g.DrawString($"HIT: {p.LastHitHurdle}!", HudSmall, hitBrush, left, y);
        y += 26;

        g.DrawString("NITRO BOOST", HudSmall, mutedBrush, left, y); y += 19;
        float nitro = (float)(p.NitroRemaining / Math.Max(0.01, p.Vehicle.NitroSeconds));
        g.FillRectangle(cardBg, left, y, barW, 16);
        using (var fill = new SolidBrush(p.IsNitroActive ? Color.FromArgb(255, 90, 31) : Color.FromArgb(56, 189, 248)))
            g.FillRectangle(fill, left, y, barW * Math.Clamp(nitro, 0f, 1f), 16);
        y += 34;

        g.DrawString("RACE PROGRESS", HudSmall, mutedBrush, left, y); y += 19;
        float progress = (float)(p.Distance / track.LengthMeters);
        g.FillRectangle(cardBg, left, y, barW, 16);
        using (var progFill = new SolidBrush(Color.FromArgb(16, 185, 129)))
            g.FillRectangle(progFill, left, y, barW * Math.Clamp(progress, 0f, 1f), 16);
        y += 38;

        g.DrawString(p.Vehicle.ToString(), HudSmall, vehicleBrush, new RectangleF(left, y, hudWidth - 28, 42));

        g.DrawString("Left / Right   Change Lane\nSpace          Nitro Boost\nEsc            Quit Race",
            HudSmall, mutedBrush, left, size.Height - 74);
    }

    /// <summary>Panel with double buffering so the race does not flicker.</summary>
    private class RaceCanvas : Panel
    {
        public RaceCanvas()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Color.FromArgb(14, 23, 38);
        }
    }
}