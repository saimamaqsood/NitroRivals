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
    private static readonly Font BigLives = new("Segoe UI", 18f, FontStyle.Bold);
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
    private int _lastHurdlesHit;
    private int _lastCoinsCollected;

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

        FormUi.Setup(this, "Nitro Rivals - " + request.Title, 1020, 720);
        KeyPreview = true;

        _canvas = new RaceCanvas { Dock = DockStyle.Fill };
        _canvas.Paint += (s, e) => Draw(e.Graphics, _canvas.ClientSize);
        Controls.Add(_canvas);

        _timer = new System.Windows.Forms.Timer { Interval = 16 };
        _timer.Tick += OnTick;

        Shown += (s, e) => { _clock.Start(); _timer.Start(); };
        FormClosing += (s, e) => _timer.Stop();
        Deactivate += (s, e) => { _engine.Player.NitroPressed = false; _engine.Player.ReversePressed = false; _engine.Player.ChangeSpeed(-1); };
        KeyUp += (s, e) =>
        {
            if (e.KeyCode == Keys.Space) _engine.Player.NitroPressed = false;
            if (e.KeyCode == Keys.Up) _engine.Player.ChangeSpeed(-1);   // let go = stop
            if (e.KeyCode == Keys.Down) _engine.Player.ReversePressed = false;
        };
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Up:
                // first press starts the car, holding builds up speed
                _engine.Player.ChangeSpeed(_engine.Player.SpeedSetting <= 0 ? 0.45 : 0.04);
                return true;
            case Keys.Down:
                _engine.Player.ReversePressed = true;
                _engine.Player.ChangeSpeed(-0.15);   // brake while moving, reverse when stopped
                return true;
            case Keys.P:
                _paused = !_paused;
                _canvas.Invalidate();
                return true;
            case Keys.M:
                SoundService.IsMuted = !SoundService.IsMuted;
                return true;
            case Keys.D1: case Keys.NumPad1: _engine.Player.SetLimit(1); return true;
            case Keys.D2: case Keys.NumPad2: _engine.Player.SetLimit(2); return true;
            case Keys.D3: case Keys.NumPad3: _engine.Player.SetLimit(3); return true;
            case Keys.D4: case Keys.NumPad4: _engine.Player.SetLimit(4); return true;
            case Keys.D5: case Keys.NumPad5: _engine.Player.SetLimit(5); return true;
            case Keys.J:
                _engine.Player.Jump();
                return true;
            case Keys.Left:
                _engine.Player.MoveLane(-1);
                return true;
            case Keys.Right:
                _engine.Player.MoveLane(1);
                return true;
            case Keys.Space:
                _engine.Player.NitroPressed = true;
                SoundService.PlayNitro();
                return true;
            case Keys.Escape:
                Close();
                return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // ------------------------------------------------------------ game loop
    private bool _paused;

    private void OnTick(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        double dt = Math.Min(now - _lastTime, 0.05);
        _lastTime = now;
        if (_paused) return;

        if (_countdown > 0)
            _countdown -= dt;
        else if (!_engine.IsFinished)
            _engine.Tick(dt);

        if (_engine.Player.HurdlesHit > _lastHurdlesHit)
        {
            _lastHurdlesHit = _engine.Player.HurdlesHit;
            SoundService.PlayHit();
        }

        if (_engine.CoinsCollected < _lastCoinsCollected)
            _lastCoinsCollected = _engine.CoinsCollected;

        if (_engine.CoinsCollected > _lastCoinsCollected)
        {
            _lastCoinsCollected = _engine.CoinsCollected;
            SoundService.PlayCoin();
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
        FormUi.Info($"GAME OVER\n\nYou crashed into a car or lost all 3 lives.\nCoins collected in race: {_engine.CoinsCollected}");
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
        // road keeps winding left and right
        double curve = Math.Sin(distance / 45.0) * 0.85 + Math.Sin(distance / 21.0) * 0.25;
        for (int i = 0; i < track.CornerPositions.Count; i++)
        {
            double start = track.CornerPositions[i];
            double end = start + Track.CornerLength;
            if (distance >= start - 40 && distance <= end + 40)
            {
                double t = (distance - (start - 40)) / (Track.CornerLength + 80);
                double clamped = Math.Clamp(t, 0.0, 1.0);
                double dir = (i % 2 == 0) ? 1.0 : -1.0;
                curve += Math.Sin(clamped * Math.PI) * 0.8 * dir;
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
            _ => (Color.FromArgb(30, 27, 110), Color.FromArgb(56, 130, 246))
        };
    }

    // ------------------------------------------------------------ 3D perspective drawing
    private void Draw(Graphics g, Size size)
    {
        int viewW = size.Width, viewH = size.Height;
        PlayerDriver player = _engine.Player;
        Scene3D.Draw(g, size, _engine);   // the 3D race scene

        if (player.HitFlashTimer > 0)
        {
            using var red = new SolidBrush(Color.FromArgb(90, 255, 0, 0));
            g.FillRectangle(red, 0, 0, size.Width, size.Height);
        }

        DrawHud(g, size);
        g.DrawString("LIVES  " + new string('♥', _engine.Lives), BigLives, System.Drawing.Brushes.Red, 14, 98);
        if (_paused)
            g.DrawString("PAUSED", BigText, System.Drawing.Brushes.Gold, viewW / 2f - 150, viewH / 2f - 50);

        if (_countdown > 0)
        {
            string txt = _countdown > 2.5 ? "3" : _countdown > 1.5 ? "2" : _countdown > 0.5 ? "1" : "GO!";
            SizeF sz = g.MeasureString(txt, BigText);
            g.DrawString(txt, BigText, System.Drawing.Brushes.Gold,
                viewW / 2f - sz.Width / 2f, viewH / 2f - sz.Height / 2f);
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

    private static void DrawBackdrop(Graphics g, int width, float horizon)
    {
        for (int i = 0; i < 90; i++)   // stars
            g.FillEllipse(System.Drawing.Brushes.White, i * 137 % width, i * 71 % (int)horizon, 2, 2);
    }

    private static void DrawWaterTunnel(Graphics g, Size size, float horizon, double distance, float fade)
    {
        using (var water = new LinearGradientBrush(new Point(0, 0), new Point(0, size.Height + 1),
                   Color.FromArgb((int)(255 * fade), 2, 20, 60), Color.FromArgb((int)(255 * fade), 10, 90, 190)))
            g.FillRectangle(water, 0, 0, size.Width, size.Height);

        float cx = size.Width / 2f;
        for (int i = 0; i < 9; i++)   // rings rushing towards the player
        {
            float t = (float)((i + distance / 14.0 % 1.0) / 9.0);
            float r = 40 + t * t * size.Width * 0.75f;
            using var ring = new Pen(Color.FromArgb((int)((40 + t * 150) * fade), 40, 190, 255), 2 + t * 22);
            g.DrawEllipse(ring, cx - r, horizon - r * 0.75f, r * 2, r * 1.5f);
        }
    }

    private static void DrawBridge(Graphics g, float left, float right, float y)
    {
        float w = right - left, h = w * 0.55f;
        if (w < 30f) return;
        var outer = new RectangleF(left, y - h, w, h * 2);
        var inner = RectangleF.Inflate(outer, -w * 0.07f, -w * 0.07f);
        using var steel = new Pen(Color.Gainsboro, Math.Max(1f, w * 0.008f));
        g.DrawArc(steel, outer, 180, 180);
        g.DrawArc(steel, inner, 180, 180);

        PointF On(RectangleF r, double a) => new(
            r.X + r.Width / 2 + (float)Math.Cos(a) * r.Width / 2,
            r.Y + r.Height / 2 + (float)Math.Sin(a) * r.Height / 2);

        for (int i = 0; i < 16; i++)   // zig-zag truss
        {
            double a = Math.PI + i * Math.PI / 16, b = Math.PI + (i + 1) * Math.PI / 16;
            g.DrawLine(steel, On(outer, a), On(inner, b));
            g.DrawLine(steel, On(inner, b), On(outer, b));
        }

        var sign = RectangleF.Inflate(outer, -w * 0.035f, -w * 0.035f);
        using var board = new Pen(Color.FromArgb(25, 25, 35), w * 0.075f);
        using var red = new Pen(Color.Red, w * 0.055f) { DashPattern = new[] { 0.35f, 0.45f } };
        g.DrawArc(board, sign, 240, 60);
        g.DrawArc(red, sign, 242, 56);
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
        float s = Math.Max(0.2f, p * 2.7f);   // big hurdles

        using var shadow = new SolidBrush(Color.FromArgb(120, 0, 0, 0));
        g.FillEllipse(shadow, cx - 34f * s, y - 6f * s, 68f * s, 12f * s);

        void Box(Color top, Color bottom, float x, float up, float w, float h)
        {
            var r = new RectangleF(cx + x * s, y - up * s, w * s, h * s);
            using var fill = new LinearGradientBrush(
                new PointF(r.X, r.Y - 1), new PointF(r.X, r.Bottom + 1), top, bottom);
            using var rim = new Pen(Color.FromArgb(220, 255, 255, 255), Math.Max(1f, 1.5f * s));
            g.FillRectangle(fill, r);
            g.DrawRectangle(rim, r.X, r.Y, r.Width, r.Height);
        }

        void Ball(Color color, float x, float up, float w, float h)
        {
            using var fill = new SolidBrush(color);
            g.FillEllipse(fill, cx + x * s, y - up * s, w * s, h * s);
        }

        void Line(Color color, float width, float x1, float up1, float x2, float up2)
        {
            using var pen = new Pen(color, Math.Max(1f, width * s));
            g.DrawLine(pen, cx + x1 * s, y - up1 * s, cx + x2 * s, y - up2 * s);
        }

        long now = Environment.TickCount64;

        switch (hurdle)
        {
            case BallHurdle ball:
            {
                float up = 50f + (float)Math.Abs(Math.Sin(now / 260.0 + ball.Position)) * 45f;
                Ball(ball.IsFootball ? Color.White : Color.DarkOrange, -24, up, 48, 48);
                if (ball.IsFootball)
                {
                    Ball(Color.Black, -8, up - 16, 16, 16);
                    Ball(Color.Black, -21, up - 7, 10, 10);
                    Ball(Color.Black, 11, up - 30, 10, 10);
                }
                else
                {
                    Line(Color.Black, 2, -24, up - 24, 24, up - 24);
                    Line(Color.Black, 2, 0, up, 0, up - 48);
                }
                break;
            }
            case FanHurdle:
            {
                using (var ring = new Pen(Color.Silver, Math.Max(1f, 4f * s)))
                    g.DrawEllipse(ring, cx - 36f * s, y - 76f * s, 72f * s, 72f * s);
                for (int k = 0; k < 4; k++)
                {
                    double a = now / 300.0 + k * Math.PI / 2;
                    Line(Color.Firebrick, 10, 0, 40, (float)Math.Cos(a) * 33, 40 + (float)Math.Sin(a) * 33);
                }
                Ball(Color.Gainsboro, -8, 48, 16, 16);
                break;
            }
            case TyreHurdle:   // stack of three tyres
                for (int k = 0; k < 3; k++)
                {
                    Ball(Color.FromArgb(20, 22, 28), -24, 20 + 14 * k, 48, 20);
                    Ball(k == 1 ? Color.Crimson : Color.Gainsboro, -11, 16 + 14 * k, 22, 8);
                }
                break;
            case OilPatch:
                Ball(Color.FromArgb(235, 10, 10, 25), -32, 12, 64, 20);
                Ball(Color.FromArgb(180, 168, 85, 247), -18, 9, 30, 9);
                Ball(Color.FromArgb(180, 34, 211, 238), 2, 7, 18, 6);
                break;
            case TruckHurdle:
                Box(Color.Orange, Color.OrangeRed, -31, 72, 62, 58);
                Box(Color.FromArgb(30, 41, 59), Color.Black, -31, 18, 62, 10);
                Box(Color.Black, Color.Black, -29, 9, 13, 9);
                Box(Color.Black, Color.Black, 16, 9, 13, 9);
                Line(Color.White, 2, 0, 70, 0, 18);
                Ball(Color.Red, -27, 17, 9, 7);
                Ball(Color.Red, 18, 17, 9, 7);
                break;
            case StoppedCarHurdle:
                DrawPerspectiveCar(g, cx, y, p * 0.92f, Color.SlateGray, false, false);
                Ball(Color.Orange, -5, 56, 10, 10);
                break;
            case LaserGate:
                Box(Color.Silver, Color.DimGray, -34, 66, 7, 66);
                Box(Color.Silver, Color.DimGray, 27, 66, 7, 66);
                for (int k = 1; k <= 3; k++)
                {
                    Line(Color.FromArgb(90, 255, 0, 90), 10, -27, 18 * k, 27, 18 * k);
                    Line(Color.White, 2, -27, 18 * k, 27, 18 * k);
                }
                break;
            case HammerHurdle:
                Line(Color.Silver, 7, 0, 92, 0, 36);
                Box(Color.Tomato, Color.DarkRed, -26, 44, 52, 36);
                Box(Color.Gold, Color.Orange, -8, 44, 16, 36);
                break;
            case SlidingBarrier:
                Box(Color.Gold, Color.Orange, -32, 36, 64, 26);
                for (int k = -24; k <= 16; k += 20) Line(Color.Black, 8, k, 11, k + 14, 35);
                Box(Color.Gray, Color.DimGray, -28, 10, 7, 10);
                Box(Color.Gray, Color.DimGray, 21, 10, 7, 10);
                break;
            case BoostPad:
                for (int k = 0; k < 3; k++)
                {
                    Line(Color.Lime, 6, -22, 9 * k, 0, 9 * k + 11);
                    Line(Color.Lime, 6, 0, 9 * k + 11, 22, 9 * k);
                }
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

    private void DrawHud(Graphics g, Size size)
    {
        PlayerDriver p = _engine.Player;
        Track track = _engine.Context.Track;
        using var panel = new SolidBrush(Color.FromArgb(170, 10, 18, 45));
        using var white = new SolidBrush(Color.White);
        using var gold = new SolidBrush(Color.Gold);
        using var green = new SolidBrush(Color.LimeGreen);

        g.FillRectangle(panel, 10, 10, 190, 82);
        if (_request.Mode != RaceModes.TimeTrial)
            g.DrawString($"POS  {_engine.GetPosition(p)} / {_engine.Drivers.Count}", HudTitle, white, 20, 16);
        g.DrawString($"Coins {Session.Coins + _engine.CoinsCollected}", HudText, gold, 20, 44);
        g.DrawString($"Time {_engine.Elapsed:F1} s", HudSmall, white, 20, 68);

        g.FillRectangle(panel, size.Width - 200, 10, 190, 82);
        g.DrawString($"{p.Speed * 3.6:F0} km/h", HudTitle, white, size.Width - 188, 16);
        g.DrawString($"Set speed {p.SpeedSetting * 100:F0}%", HudText, gold, size.Width - 188, 44);
        g.DrawString($"Top speed {p.SpeedCap * 100:F0}%  (keys 1-5)", HudSmall, white, size.Width - 188, 98);
        string bonus = (p.ShieldCharges > 0 ? $"SHIELD x{p.ShieldCharges}  " : "")
                     + (p.MagnetActive ? $"MAGNET {p.MagnetSeconds:F0}s  " : "")
                     + (p.ExtraLives > 0 ? $"+{p.ExtraLives} LIFE" : "");
        g.DrawString(bonus, HudText, gold, size.Width - 260, 120);
        float nitro = (float)Math.Clamp(p.NitroRemaining / Math.Max(0.01, p.Vehicle.NitroSeconds), 0, 1);
        g.FillRectangle(System.Drawing.Brushes.DeepSkyBlue, size.Width - 188, 72, 165 * nitro, 10);

        float barW = Math.Max(120, size.Width - 460), barX = (size.Width - barW) / 2f;
        g.FillRectangle(panel, barX, 18, barW, 16);
        g.FillRectangle(green, barX, 18, barW * (float)Math.Clamp(p.Distance / track.LengthMeters, 0, 1), 16);
        foreach (var d in _engine.Drivers)   // little cars on the progress bar
        {
            float dx = barX + barW * (float)Math.Clamp(d.Distance / track.LengthMeters, 0, 1);
            using var dot = new SolidBrush(ReferenceEquals(d, p) ? Color.DeepSkyBlue : Color.OrangeRed);
            g.FillEllipse(dot, dx - 5, 21, 10, 10);
        }
        if (p.HitFlashTimer > 0 && !string.IsNullOrWhiteSpace(p.LastHitHurdle))
            g.DrawString($"HIT: {p.LastHitHurdle}!", HudTitle, gold, barX, 42);

        g.DrawString("Hold Up: drive   Down: brake / reverse   Left/Right: lane   J: jump   1-5: top speed   Space: nitro   P: pause   M: mute   Esc: quit",
            HudSmall, white, 12, size.Height - 24);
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
