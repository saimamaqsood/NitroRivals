using System.Data;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using NitroRivals.Drivers;
using NitroRivals.Hurdles;
using NitroRivals.Models;
using NitroRivals.Repositories;
using NitroRivals.Services;

namespace NitroRivals.Forms;

/// <summary>The race screen: 3D-perspective GDI+ view, timer-driven game loop.</summary>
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
    private readonly List<(double dist, int lane, double timeLeft)> _coinPopups = new();

    private double _lastTime;
    private double _countdown = 3.5;
    private bool _saved;
    private bool _isPaused;
    private bool _isBorderlessFullScreen;
    private FormBorderStyle _prevBorderStyle = FormBorderStyle.Sizable;
    private FormWindowState _prevWindowState = FormWindowState.Normal;
    private Size _normalSize = new(1020, 720);
    private int _lastHurdlesHit;
    private int _lastCoinsCollected;
    private int _throttleDirection; // -1 = slow/brake, 0 = normal, +1 = accelerate

    /// <summary>Result of sp_SaveRaceResult, or null if the race was abandoned or crashed.</summary>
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

        FormUi.Setup(this, "Nitro Rivals - " + request.Title, _normalSize.Width, _normalSize.Height);
        ControlBox = true;
        MinimizeBox = true;
        MaximizeBox = true;
        FormBorderStyle = FormBorderStyle.Sizable;
        WindowState = FormWindowState.Maximized;
        KeyPreview = true;

        _canvas = new RaceCanvas { Dock = DockStyle.Fill };
        _canvas.Paint += (s, e) => Draw(e.Graphics, _canvas.ClientSize);
        Controls.Add(_canvas);

        _timer = new System.Windows.Forms.Timer { Interval = 16 };
        _timer.Tick += OnTick;

        Shown += (s, e) => { _clock.Start(); _timer.Start(); };
        FormClosing += (s, e) =>
        {
            _timer.Stop();
            SetThrottle(0);
            _engine.Player.NitroPressed = false;
        };
        KeyUp += (s, e) =>
        {
            if (e.KeyCode == Keys.Space)
                _engine.Player.NitroPressed = false;
            else if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
                SetThrottle(0);
        };
    }

    private void SetThrottle(int direction)
    {
        _throttleDirection = Math.Clamp(direction, -1, 1);
        _engine.Player.ThrottleInput = _throttleDirection;
    }

    /// <summary>Switches between borderless full screen and normal/chhoti window.</summary>
    public void ToggleFullScreen()
    {
        if (!_isBorderlessFullScreen)
        {
            _prevBorderStyle = FormBorderStyle;
            _prevWindowState = WindowState;
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
            _isBorderlessFullScreen = true;
        }
        else
        {
            FormBorderStyle = _prevBorderStyle == FormBorderStyle.None
                ? FormBorderStyle.Sizable
                : _prevBorderStyle;
            WindowState = FormWindowState.Normal;
            Size = _normalSize;
            CenterToScreen();
            _isBorderlessFullScreen = false;
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Left:
                if (!_isPaused) _engine.Player.MoveLane(-1);
                return true;
            case Keys.Right:
                if (!_isPaused) _engine.Player.MoveLane(1);
                return true;
            case Keys.Up:
                if (!_isPaused) SetThrottle(1);
                return true;
            case Keys.Down:
                if (!_isPaused) SetThrottle(-1);
                return true;
            case Keys.Space:
                if (!_isPaused)
                {
                    _engine.Player.NitroPressed = true;
                    SoundService.PlayNitro();
                }
                return true;
            case Keys.F11:
                ToggleFullScreen();
                return true;
            case Keys.P:
            case Keys.Escape:
                if (_countdown <= 0 && !_engine.IsFinished && !_saved)
                {
                    _isPaused = !_isPaused;
                    SetThrottle(0);
                    _engine.Player.NitroPressed = false;
                    _canvas.Invalidate();
                }
                else
                {
                    Close();
                }
                return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // ------------------------------------------------------------ game loop
    private void OnTick(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        double dt = Math.Min(now - _lastTime, 0.05);
        _lastTime = now;

        if (_isPaused)
        {
            _canvas.Invalidate();
            return;
        }

        if (_countdown > 0)
            _countdown -= dt;
        else if (!_engine.IsFinished)
            _engine.Tick(dt);

        if (_engine.Player.HurdlesHit > _lastHurdlesHit)
        {
            _lastHurdlesHit = _engine.Player.HurdlesHit;
            SoundService.PlayHit();
        }

        if (_engine.CoinsCollected > _lastCoinsCollected)
        {
            _lastCoinsCollected = _engine.CoinsCollected;
            _coinPopups.Add((_engine.Player.Distance + 2.0, _engine.Player.Lane, 0.75));
        }

        for (int i = _coinPopups.Count - 1; i >= 0; i--)
        {
            var item = _coinPopups[i];
            double nextTime = item.timeLeft - dt;
            if (nextTime <= 0)
                _coinPopups.RemoveAt(i);
            else
                _coinPopups[i] = (item.dist + dt * 12.0, item.lane, nextTime);
        }

        _canvas.Invalidate();

        if (_engine.IsCrashed && !_saved)
            HandleCrash();
        else if (_engine.IsFinished && !_saved)
            FinishRace();
    }

    private void FinishRace()
    {
        SoundService.PlayFinish();
        _saved = true;
        _timer.Stop();

        int position = _request.Mode == RaceModes.TimeTrial ? 1 : _engine.GetPosition(_engine.Player);
        double time = _engine.Player.FinishTime;

        try
        {
            Outcome = new RaceRepository().SaveRaceResult(
                _request, Session.Id, _playerCarId, position, time, _engine.CoinsCollected);
            Session.Coins = (int)Outcome["NewCoins"];

            int collected = _engine.CoinsCollected;
            int totalEarned = Convert.ToInt32(Outcome["CoinsEarned"]);
            int positionReward = Math.Max(0, totalEarned - collected);

            string text = _request.Mode == RaceModes.TimeTrial
                ? $"Time: {time:F2} s"
                : $"You finished {Ordinal(position)} in {time:F2} s";

            text += $"\n\nCoins collected in race: +{collected}";
            text += $"\nPosition reward: +{positionReward}";
            text += $"\nTotal coins added: +{totalEarned}";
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

    private void HandleCrash()
    {
        if (_saved) return;
        _saved = true;
        _timer.Stop();
        SoundService.PlayHit();
        FormUi.Info($"GAME OVER\n\nYour car crashed into another racer.\nCoins collected in race: {_engine.CoinsCollected}");
        Close();
    }

    private static string Ordinal(int n) => n switch
    {
        1 => "1st",
        2 => "2nd",
        3 => "3rd",
        _ => n + "th"
    };

    private static double GetCurveFactor(Track track, double distance)
    {
        double curve = 0.0;
        for (int i = 0; i < track.CornerPositions.Count; i++)
        {
            double start = track.CornerPositions[i];
            double end = start + Track.CornerLength;
            if (distance >= start - 40 && distance <= end + 40)
            {
                double t = (distance - (start - 40)) / (Track.CornerLength + 80);
                double clamped = Math.Clamp(t, 0.0, 1.0);
                double dir = (i % 2 == 0) ? 1.0 : -1.0;
                curve += Math.Sin(clamped * Math.PI) * 0.42 * dir;
            }
        }
        return curve;
    }

    private static (Color top, Color bottom) GetSkyColors(RaceRequest request)
    {
        int seed = (request.LevelId ?? request.LevelNumber) + request.TrackId;
        int bucket = Math.Abs(seed) % 3;
        return bucket switch
        {
            1 => (Color.FromArgb(20, 24, 58), Color.FromArgb(124, 58, 132)),
            2 => (Color.FromArgb(12, 38, 52), Color.FromArgb(32, 118, 128)),
            _ => (Color.FromArgb(15, 23, 42), Color.FromArgb(56, 97, 148))
        };
    }

    // ------------------------------------------------------------ 3D perspective drawing
    private void Draw(Graphics g, Size size)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;

        const int hudWidth = 240;
        int viewW = Math.Max(320, size.Width - hudWidth);
        int viewH = size.Height;
        float horizonY = viewH * 0.28f;
        float groundH = viewH - horizonY;

        var (skyTop, skyBottom) = GetSkyColors(_request);
        using (var skyBrush = new LinearGradientBrush(
            new PointF(0, 0), new PointF(0, horizonY + 1),
            skyTop, skyBottom))
        {
            g.FillRectangle(skyBrush, 0, 0, viewW, horizonY + 1);
        }

        using (var groundBrush = new SolidBrush(Color.FromArgb(24, 58, 38)))
            g.FillRectangle(groundBrush, 0, horizonY, viewW, groundH);

        Track track = _engine.Context.Track;
        PlayerDriver player = _engine.Player;

        const double drawRange = 140.0;
        double cameraDist = player.Distance - 16.0;

        float nearRoadHalfW = Math.Min(viewW * 0.42f, 340f);
        float farRoadHalfW = nearRoadHalfW * 0.08f;
        float baseCenterX = viewW * 0.5f;

        (float sx, float sy, float persp) Project(double worldDist, double normX)
        {
            double dz = Math.Max(0.5, worldDist - cameraDist);
            double depthT = Math.Clamp(dz / drawRange, 0.0, 1.0);
            float persp = (float)Math.Pow(1.0 - depthT, 1.65);

            float sy = horizonY + persp * groundH;
            float halfW = farRoadHalfW + persp * (nearRoadHalfW - farRoadHalfW);

            double curveBend = 0.0;
            int steps = 12;
            for (int s = 1; s <= steps; s++)
            {
                double sampleDist = cameraDist + (dz * s / steps);
                double w = (double)s / steps;
                curveBend += GetCurveFactor(track, sampleDist) * w * 0.22;
            }

            float roadCenterX = baseCenterX + (float)(curveBend * viewW * 0.35);
            float sx = roadCenterX + (float)(normX * halfW);
            return (sx, sy, persp);
        }

        const int slices = 65;
        for (int i = slices; i >= 1; i--)
        {
            double dFar = cameraDist + (drawRange * i / slices);
            double dNear = cameraDist + (drawRange * (i - 1) / slices);

            var (cxFar, yFar, pFar) = Project(dFar, 0);
            var (cxNear, yNear, pNear) = Project(dNear, 0);

            float hwFar = farRoadHalfW + pFar * (nearRoadHalfW - farRoadHalfW);
            float hwNear = farRoadHalfW + pNear * (nearRoadHalfW - farRoadHalfW);

            bool inCorner = track.CornerPositions.Any(st => dNear >= st && dNear <= st + Track.CornerLength);
            Color roadCol = inCorner ? Color.FromArgb(52, 59, 75) : Color.FromArgb(39, 45, 58);

            PointF[] roadPoly =
            {
                new(cxFar - hwFar, yFar),
                new(cxFar + hwFar, yFar),
                new(cxNear + hwNear, yNear),
                new(cxNear - hwNear, yNear)
            };
            using (var rb = new SolidBrush(roadCol))
                g.FillPolygon(rb, roadPoly);

            int band = Math.Abs((int)Math.Floor(dNear / 6.0));
            Color kerbCol = (band % 2 == 0) ? Color.Crimson : Color.WhiteSmoke;
            float kerbFar = Math.Max(1.5f, hwFar * 0.07f);
            float kerbNear = Math.Max(2f, hwNear * 0.07f);

            using var kb = new SolidBrush(kerbCol);
            g.FillPolygon(kb, new PointF[]
            {
                new(cxFar - hwFar - kerbFar, yFar),
                new(cxFar - hwFar, yFar),
                new(cxNear - hwNear, yNear),
                new(cxNear - hwNear - kerbNear, yNear)
            });
            g.FillPolygon(kb, new PointF[]
            {
                new(cxFar + hwFar, yFar),
                new(cxFar + hwFar + kerbFar, yFar),
                new(cxNear + hwNear + kerbNear, yNear),
                new(cxNear + hwNear, yNear)
            });

            using var lanePen = new Pen(Color.FromArgb(145, 226, 232, 240), Math.Max(1f, pNear * 2.2f))
            {
                DashStyle = DashStyle.Dash
            };
            for (int lane = 1; lane < Track.LaneCount; lane++)
            {
                double frac = -1.0 + (2.0 * lane / Track.LaneCount);
                g.DrawLine(lanePen,
                    cxFar + (float)(frac * hwFar), yFar,
                    cxNear + (float)(frac * hwNear), yNear);
            }

            if (dNear <= track.LengthMeters && dFar >= track.LengthMeters)
            {
                using var finPen = new Pen(Color.Gold, Math.Max(2f, pNear * 6f));
                g.DrawLine(finPen, cxNear - hwNear, yNear, cxNear + hwNear, yNear);
            }
        }

        var items = new List<(double dist, Action render)>();
        double nowSec = _clock.Elapsed.TotalSeconds;

        foreach (var coin in _engine.Context.Coins)
        {
            if (coin.IsCollected) continue;
            if (coin.Distance <= cameraDist || coin.Distance > cameraDist + drawRange) continue;

            double laneNorm = -1.0 + ((coin.Lane + 0.5) * 2.0 / Track.LaneCount);
            var (sx, sy, persp) = Project(coin.Distance, laneNorm);
            float spin = (float)Math.Max(0.22, Math.Abs(Math.Cos(nowSec * 5.2 + coin.Id * 0.6)));
            items.Add((coin.Distance, () => DrawPerspectiveCoin(g, sx, sy, persp, spin)));
        }

        double firstPost = Math.Floor(cameraDist / 35.0) * 35.0;
        for (double pd = firstPost; pd <= cameraDist + drawRange; pd += 35.0)
        {
            if (pd <= cameraDist) continue;
            var (lx, ly, lp) = Project(pd, -1.28);
            var (rx, ry, rp) = Project(pd, 1.28);
            items.Add((pd, () => DrawRoadsidePost(g, lx, ly, lp)));
            items.Add((pd + 0.01, () => DrawRoadsidePost(g, rx, ry, rp)));
        }

        double firstTree = Math.Floor(cameraDist / 50.0) * 50.0;
        for (double td = firstTree; td <= cameraDist + drawRange; td += 50.0)
        {
            if (td <= cameraDist) continue;
            var (txL, tyL, tpL) = Project(td, -1.65);
            var (txR, tyR, tpR) = Project(td, 1.65);
            items.Add((td + 0.02, () => DrawRoadsideTree(g, txL, tyL, tpL)));
            items.Add((td + 0.03, () => DrawRoadsideTree(g, txR, tyR, tpR)));
        }

        foreach (Hurdle h in _engine.Context.Hurdles)
        {
            double hd = h.Position + Hurdle.Length / 2.0;
            if (hd <= cameraDist || hd > cameraDist + drawRange) continue;

            double laneNorm = -1.0 + ((h.Lane + 0.5) * 2.0 / Track.LaneCount);
            var (sx, sy, persp) = Project(hd, laneNorm);
            items.Add((hd, () => DrawPerspectiveHurdle(g, h, sx, sy, persp)));
        }

        var driverList = _engine.Drivers.ToList();
        for (int idx = 0; idx < driverList.Count; idx++)
        {
            IDriver d = driverList[idx];
            if (d.Distance <= cameraDist - 4.0 || d.Distance > cameraDist + drawRange) continue;

            double laneNorm = -1.0 + ((d.Lane + 0.5) * 2.0 / Track.LaneCount);
            var (sx, sy, persp) = Project(d.Distance, laneNorm);
            bool isPlayer = d == player;
            Color col = isPlayer
                ? Color.FromArgb(255, 90, 31)
                : RivalColors[Math.Max(0, idx - 1) % RivalColors.Length];
            items.Add((d.Distance, () => DrawPerspectiveCar(g, sx, sy, persp, col, d.IsNitroActive, isPlayer)));
        }

        foreach (var popup in _coinPopups)
        {
            if (popup.dist <= cameraDist || popup.dist > cameraDist + drawRange) continue;
            double laneNorm = -1.0 + ((popup.lane + 0.5) * 2.0 / Track.LaneCount);
            var (px, py, pp) = Project(popup.dist, laneNorm);
            float alpha = Math.Clamp((float)(popup.timeLeft / 0.75), 0f, 1f);
            float rise = (1f - alpha) * 24f * Math.Max(0.4f, pp * 2f);
            items.Add((popup.dist + 0.05, () => DrawCoinPopup(g, px, py - rise, pp, alpha)));
        }

        foreach (var item in items.OrderByDescending(x => x.dist))
            item.render();

        DrawHud(g, size, hudWidth);

        if (_countdown > 0)
        {
            string txt = _countdown > 2.5 ? "3" : _countdown > 1.5 ? "2" : _countdown > 0.5 ? "1" : "GO!";
            SizeF sz = g.MeasureString(txt, BigText);
            g.DrawString(txt, BigText, System.Drawing.Brushes.Gold,
                viewW / 2f - sz.Width / 2f, viewH / 2f - sz.Height / 2f);
        }

        if (_isPaused)
        {
            using var dim = new SolidBrush(Color.FromArgb(165, 0, 0, 0));
            g.FillRectangle(dim, 0, 0, viewW, viewH);

            string pauseTitle = "PAUSED";
            string pauseHint = "Press P or Esc to Resume";
            SizeF tSize = g.MeasureString(pauseTitle, HudTitle);
            SizeF hSize = g.MeasureString(pauseHint, HudText);

            g.DrawString(pauseTitle, HudTitle, System.Drawing.Brushes.Gold,
                viewW / 2f - tSize.Width / 2f, viewH / 2f - 28f);
            g.DrawString(pauseHint, HudText, System.Drawing.Brushes.White,
                viewW / 2f - hSize.Width / 2f, viewH / 2f + 4f);
        }
    }

    private static void DrawPerspectiveCoin(Graphics g, float cx, float y, float p, float spin)
    {
        float r = Math.Max(4f, p * 15f);
        float bob = (float)Math.Sin(y * 0.04) * 1.5f * p;
        float cy = y - r * 1.15f + bob;
        float w = Math.Max(2.5f, r * 1.5f * spin);
        float h = r * 2f;

        using var shadow = new SolidBrush(Color.FromArgb(95, 0, 0, 0));
        g.FillEllipse(shadow, cx - r * 0.8f, y - 2f, r * 1.6f, Math.Max(3f, r * 0.45f));

        using var outer = new SolidBrush(Color.FromArgb(255, 250, 204, 21));
        using var inner = new SolidBrush(Color.FromArgb(255, 245, 158, 11));
        using var rimPen = new Pen(Color.FromArgb(240, 254, 249, 195), Math.Max(1f, r * 0.14f));

        g.FillEllipse(outer, cx - w / 2f, cy - h / 2f, w, h);
        g.DrawEllipse(rimPen, cx - w / 2f, cy - h / 2f, w, h);

        if (spin > 0.4f)
        {
            float iw = Math.Max(1.5f, w * 0.45f);
            float ih = h * 0.55f;
            g.FillEllipse(inner, cx - iw / 2f, cy - ih / 2f, iw, ih);
        }
    }

    private static void DrawRoadsidePost(Graphics g, float cx, float y, float p)
    {
        float h = Math.Max(8f, p * 52f);
        float w = Math.Max(3f, p * 7f);

        using var postBrush = new SolidBrush(Color.FromArgb(148, 163, 184));
        using var capBrush = new SolidBrush(Color.FromArgb(248, 113, 113));

        g.FillRectangle(postBrush, cx - w / 2f, y - h, w, h);
        g.FillRectangle(capBrush, cx - w * 0.7f, y - h, w * 1.4f, Math.Max(2f, h * 0.16f));
    }

    private static void DrawRoadsideTree(Graphics g, float cx, float y, float p)
    {
        float s = Math.Max(0.2f, p * 1.6f);
        float trunkW = Math.Max(3f, 7f * s);
        float trunkH = Math.Max(8f, 20f * s);
        float canopyR = Math.Max(6f, 18f * s);

        using var trunkBrush = new SolidBrush(Color.FromArgb(92, 64, 51));
        using var foliageBrush = new SolidBrush(Color.FromArgb(22, 101, 52));
        using var hiBrush = new SolidBrush(Color.FromArgb(34, 197, 94));

        g.FillRectangle(trunkBrush, cx - trunkW / 2f, y - trunkH, trunkW, trunkH);
        g.FillEllipse(foliageBrush, cx - canopyR, y - trunkH - canopyR * 1.4f, canopyR * 2f, canopyR * 1.6f);
        g.FillEllipse(hiBrush, cx - canopyR * 0.65f, y - trunkH - canopyR * 1.3f, canopyR * 1.1f, canopyR * 0.9f);
    }

    private static void DrawCoinPopup(Graphics g, float cx, float y, float p, float alpha)
    {
        float sz = Math.Max(9f, 13f * Math.Clamp(p * 1.8f, 0.6f, 1.3f));
        using var font = new Font("Segoe UI", sz, FontStyle.Bold);
        using var brush = new SolidBrush(Color.FromArgb((int)(alpha * 255), 250, 204, 21));
        string txt = "+1";
        SizeF measured = g.MeasureString(txt, font);
        g.DrawString(txt, font, brush, cx - measured.Width / 2f, y - measured.Height);
    }

    private static void DrawPerspectiveHurdle(Graphics g, Hurdle hurdle, float cx, float y, float p)
    {
        float s = Math.Max(0.18f, p * 1.35f);
        switch (hurdle)
        {
            case TyreHurdle:
                float rx = 20f * s, ry = 12f * s;
                using (var outer = new SolidBrush(Color.FromArgb(30, 35, 42)))
                    g.FillEllipse(outer, cx - rx, y - ry * 1.4f, rx * 2f, ry * 2f);
                using (var rim = new SolidBrush(Color.FromArgb(226, 232, 240)))
                    g.FillEllipse(rim, cx - rx * 0.5f, y - ry * 1.1f, rx, ry * 1.1f);
                break;
            case OilPatch:
                float ox = 28f * s, oy = 11f * s;
                using (var oil = new SolidBrush(Color.FromArgb(230, 15, 23, 42)))
                    g.FillEllipse(oil, cx - ox, y - oy * 0.5f, ox * 2f, oy);
                using (var sheen = new SolidBrush(Color.FromArgb(180, 56, 189, 248)))
                    g.FillEllipse(sheen, cx - ox * 0.5f, y - oy * 0.25f, ox * 0.7f, oy * 0.4f);
                break;
            case StoppedCarHurdle:
                DrawPerspectiveCar(g, cx, y, p * 0.92f, Color.SlateGray, false, false);
                break;
            default:
                float bw = 32f * s, bh = 18f * s;
                using (var bar = new SolidBrush(Color.FromArgb(239, 68, 68)))
                    g.FillRectangle(bar, cx - bw / 2f, y - bh, bw, bh);
                using (var stripe = new SolidBrush(Color.FromArgb(250, 204, 21)))
                    g.FillRectangle(stripe, cx - bw * 0.18f, y - bh, bw * 0.36f, bh);
                break;
        }
    }

    private static void DrawPerspectiveCar(Graphics g, float cx, float y, float p, Color color, bool nitro, bool isPlayer = false)
    {
        float s = Math.Max(0.28f, p * 2.0f);

        float w = 74f * s;
        float h = 38f * s;
        float baseY = y;

        using (var shadow = new SolidBrush(Color.FromArgb(110, 0, 0, 0)))
        {
            g.FillEllipse(shadow, cx - w * 0.54f, baseY - 2.5f * s, w * 1.08f, 9f * s);
        }

        if (nitro)
        {
            float fLen = 30f * s;
            float[] exX = { cx - w * 0.22f, cx + w * 0.22f };
            foreach (float ex in exX)
            {
                using var outerFlame = new GraphicsPath();
                outerFlame.AddPolygon(new PointF[]
                {
                    new(ex - 5.5f * s, baseY - 2f * s),
                    new(ex + 5.5f * s, baseY - 2f * s),
                    new(ex, baseY + fLen)
                });
                using var b1 = new SolidBrush(Color.FromArgb(225, 255, 94, 26));
                g.FillPath(b1, outerFlame);

                using var innerFlame = new GraphicsPath();
                innerFlame.AddPolygon(new PointF[]
                {
                    new(ex - 2.5f * s, baseY - 2f * s),
                    new(ex + 2.5f * s, baseY - 2f * s),
                    new(ex, baseY + fLen * 0.62f)
                });
                using var b2 = new SolidBrush(Color.FromArgb(255, 255, 243, 150));
                g.FillPath(b2, innerFlame);
            }
        }

        float rw = 10f * s;
        float rh = 15f * s;
        using var tyreBrush = new SolidBrush(Color.FromArgb(15, 18, 24));
        using var rimBrush = new SolidBrush(Color.FromArgb(210, 218, 228));

        g.FillRectangle(tyreBrush, cx - w * 0.45f, baseY - rh * 0.92f, rw, rh);
        g.FillRectangle(rimBrush, cx - w * 0.45f + rw * 0.28f, baseY - rh * 0.62f, rw * 0.44f, rw * 0.44f);

        g.FillRectangle(tyreBrush, cx + w * 0.45f - rw, baseY - rh * 0.92f, rw, rh);
        g.FillRectangle(rimBrush, cx + w * 0.45f - rw + rw * 0.28f, baseY - rh * 0.62f, rw * 0.44f, rw * 0.44f);

        float fw = 7.5f * s;
        float fh = 10f * s;
        float fy = baseY - h * 0.56f;
        g.FillRectangle(tyreBrush, cx - w * 0.36f - fw * 0.5f, fy, fw, fh);
        g.FillRectangle(tyreBrush, cx + w * 0.36f - fw * 0.5f, fy, fw, fh);

        Color hi = ControlPaint.Light(color, 0.25f);
        Color lo = ControlPaint.Dark(color, 0.35f);

        using var bodyPath = new GraphicsPath();
        float bottomRearY = baseY - 3.5f * s;
        float shoulderY = baseY - h * 0.62f;
        float topHoodY = baseY - h * 0.72f;

        bodyPath.AddLine(cx - w * 0.44f, bottomRearY, cx - w * 0.48f, shoulderY);
        bodyPath.AddBezier(
            new PointF(cx - w * 0.48f, shoulderY - 4f * s),
            new PointF(cx - w * 0.38f, topHoodY),
            new PointF(cx - w * 0.27f, topHoodY),
            new PointF(cx, topHoodY + 1.5f * s));
        bodyPath.AddBezier(
            new PointF(cx + w * 0.27f, topHoodY),
            new PointF(cx + w * 0.38f, topHoodY),
            new PointF(cx + w * 0.48f, shoulderY - 4f * s),
            new PointF(cx + w * 0.48f, shoulderY));
        bodyPath.AddLine(cx + w * 0.48f, shoulderY, cx + w * 0.44f, bottomRearY);
        bodyPath.AddBezier(
            new PointF(cx + w * 0.22f, bottomRearY + 2f * s),
            new PointF(cx - w * 0.22f, bottomRearY + 2f * s),
            new PointF(cx - w * 0.44f, bottomRearY),
            new PointF(cx - w * 0.44f, bottomRearY));
        bodyPath.CloseFigure();

        using (var bodyGrad = new LinearGradientBrush(
            new PointF(cx, topHoodY), new PointF(cx, bottomRearY + 2f * s), hi, lo))
        using (var bodyOutline = new Pen(Color.FromArgb(200, 10, 14, 22), Math.Max(1f, 1.2f * s)))
        {
            g.FillPath(bodyGrad, bodyPath);
            g.DrawPath(bodyOutline, bodyPath);
        }

        using var cabinPath = new GraphicsPath();
        float cabBaseY = topHoodY + 1f * s;
        float cabTopY = baseY - h;
        float cabHalfW = w * 0.31f;
        float roofHalfW = w * 0.21f;

        cabinPath.AddBezier(
            new PointF(cx - cabHalfW, cabBaseY),
            new PointF(cx - cabHalfW * 0.92f, cabTopY + 2f * s),
            new PointF(cx - roofHalfW, cabTopY),
            new PointF(cx, cabTopY));
        cabinPath.AddBezier(
            new PointF(cx + roofHalfW, cabTopY),
            new PointF(cx + cabHalfW * 0.92f, cabTopY + 2f * s),
            new PointF(cx + cabHalfW, cabBaseY),
            new PointF(cx + cabHalfW, cabBaseY));
        cabinPath.CloseFigure();

        using (var glassGrad = new LinearGradientBrush(
            new PointF(cx, cabTopY), new PointF(cx, cabBaseY),
            Color.FromArgb(235, 38, 56, 78), Color.FromArgb(245, 12, 18, 28)))
        using (var glassRim = new Pen(Color.FromArgb(165, 203, 213, 225), Math.Max(1f, 1.1f * s)))
        {
            g.FillPath(glassGrad, cabinPath);
            g.DrawPath(glassRim, cabinPath);
        }

        using (var shinePen = new Pen(Color.FromArgb(95, 255, 255, 255), Math.Max(1f, 1.5f * s)))
        {
            g.DrawLine(shinePen, cx - roofHalfW * 0.65f, cabTopY + 2.5f * s, cx - cabHalfW * 0.55f, cabBaseY - 2.5f * s);
        }

        float lightY = baseY - h * 0.34f;
        float lightH = Math.Max(2.2f, 3.6f * s);
        using (var tailGlow = new SolidBrush(Color.FromArgb(255, 255, 59, 48)))
        {
            g.FillRectangle(tailGlow, cx - w * 0.40f, lightY, w * 0.80f, lightH);
        }
        using (var tailCenter = new SolidBrush(Color.FromArgb(230, 255, 180, 170)))
        {
            g.FillRectangle(tailCenter, cx - w * 0.24f, lightY + 0.5f * s, w * 0.48f, Math.Max(1.2f, lightH * 0.4f));
        }

        using (var diffuser = new SolidBrush(Color.FromArgb(235, 15, 20, 28)))
        {
            g.FillRectangle(diffuser, cx - w * 0.34f, bottomRearY - 2.5f * s, w * 0.68f, 3.5f * s);
        }

        if (isPlayer)
        {
            float arrowTopY = cabTopY - 22f * s;
            float arrowTipY = cabTopY - 7f * s;
            float arrowHalfW = 7f * s;

            using var arrowPath = new GraphicsPath();
            arrowPath.AddPolygon(new PointF[]
            {
                new(cx - arrowHalfW, arrowTopY),
                new(cx + arrowHalfW, arrowTopY),
                new(cx, arrowTipY)
            });

            using var arrowFill = new SolidBrush(Color.FromArgb(255, 250, 204, 21));
            using var arrowBorder = new Pen(Color.FromArgb(240, 15, 23, 42), Math.Max(1f, 1.3f * s));
            g.FillPath(arrowFill, arrowPath);
            g.DrawPath(arrowBorder, arrowPath);

            using var badgeFont = new Font("Segoe UI", Math.Max(7.5f, 9.5f * s), FontStyle.Bold);
            const string label = "YOU";
            SizeF textSize = g.MeasureString(label, badgeFont);
            float boxW = textSize.Width + 8f * s;
            float boxH = textSize.Height + 2f * s;
            float boxX = cx - boxW / 2f;
            float boxY = arrowTopY - boxH - 2f * s;

            using var pillBrush = new SolidBrush(Color.FromArgb(235, 15, 23, 42));
            using var pillPen = new Pen(Color.FromArgb(255, 250, 204, 21), Math.Max(1f, 1.2f * s));
            using var textBrush = new SolidBrush(Color.FromArgb(250, 204, 21));

            g.FillRectangle(pillBrush, boxX, boxY, boxW, boxH);
            g.DrawRectangle(pillPen, boxX, boxY, boxW, boxH);
            g.DrawString(label, badgeFont, textBrush, cx - textSize.Width / 2f, boxY + 1f * s);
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
        using var goldBrush = new SolidBrush(Color.FromArgb(250, 204, 21));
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
        g.DrawString($"Coins       {Session.Coins + _engine.CoinsCollected}", HudText, goldBrush, left, y); y += 28;
        g.DrawString($"Hurdles Hit {p.HurdlesHit}", HudText, System.Drawing.Brushes.White, left, y); y += 28;

        string throttleState = _throttleDirection > 0 ? "ACCEL (+)"
            : _throttleDirection < 0 ? "BRAKE (-)" : "CRUISE";
        g.DrawString($"Throttle    {throttleState}", HudSmall, mutedBrush, left, y); y += 22;

        if (p.HitFlashTimer > 0 && !string.IsNullOrWhiteSpace(p.LastHitHurdle))
        {
            g.DrawString($"HIT: {p.LastHitHurdle}!", HudSmall, hitBrush, left, y);
            y += 22;
        }

        g.DrawString("NITRO BOOST", HudSmall, mutedBrush, left, y); y += 19;
        float nitro = (float)(p.NitroRemaining / Math.Max(0.01, p.Vehicle.NitroSeconds));
        g.FillRectangle(cardBg, left, y, barW, 16);
        using (var fill = new SolidBrush(p.IsNitroActive ? Color.FromArgb(255, 90, 31) : Color.FromArgb(56, 189, 248)))
            g.FillRectangle(fill, left, y, barW * Math.Clamp(nitro, 0f, 1f), 16);
        y += 30;

        g.DrawString("RACE PROGRESS", HudSmall, mutedBrush, left, y); y += 19;
        float progress = (float)(p.Distance / track.LengthMeters);
        g.FillRectangle(cardBg, left, y, barW, 16);
        using (var progFill = new SolidBrush(Color.FromArgb(16, 185, 129)))
            g.FillRectangle(progFill, left, y, barW * Math.Clamp(progress, 0f, 1f), 16);
        y += 30;

        int controlsTop = size.Height - 114;
        int availVehicleH = Math.Max(20, controlsTop - y - 8);
        g.DrawString(p.Vehicle.ToString(), HudSmall, vehicleBrush, new RectangleF(left, y, hudWidth - 28, availVehicleH));

        g.DrawString("Left / Right   Change Lane\nUp / Down      Speed / Brake\nSpace          Nitro Boost\nF11            Full / Small\nP / Esc        Pause Race",
            HudSmall, mutedBrush, left, controlsTop);
    }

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