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

    private static readonly Random Rng = new();

    // Funny Game Over messages (one is picked at random each time).
    private static readonly string[] HurdleReasons =
    {
        "Teeno lives khatam! Hurdles jeet gaye.",
        "3 hurdles, 3 lives, 0 dimaagh!",
        "Hurdles 3 . Better luck next time!"
    };

    private static readonly string[] HurdleJokes =
    {
        "(Hurdle ko dekha nahi ya dekh ke bhi takra gaye? 😂)",
        "(Hurdle bola: \"Main yahin tha, bhai!\" 🚧)",
        "(Brakes sirf decoration nahi hote! 😅)"
    };

    private static readonly string[] CarReasons =
    {
        "Teeno lives khatam! Racers se bohat takkar hui.",
        "Aakhri life bhi racer ke naam ho gayi!",
        "Game Over! Car ab scrap ban chuki hai."
    };

    private static readonly string[] CarJokes =
    {
        "(Paint isn't armor—brakes are a thing! 😂)",
        "(Rival bola: \"Sorry, rasta mera tha!\" 🚗)",
        "(Driving school dobara join karo! 😆)"
    };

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

        // Last life lost to a hurdle or to another racer?
        bool hitHurdles = !_engine.OutOfLivesFromCar;

        string[] reasons = hitHurdles ? HurdleReasons : CarReasons;
        string[] jokes = hitHurdles ? HurdleJokes : CarJokes;

        string reason = reasons[Rng.Next(reasons.Length)];
        string jokeLine = jokes[Rng.Next(jokes.Length)];

        ShowCrashDialog(reason, jokeLine, _engine.CoinsCollected);
        Close();
    }

    private void ShowCrashDialog(string reason, string jokeLine, int coinsCollected)
    {
        using var dlg = new Form();
        FormUi.Setup(dlg, "Nitro Rivals", 480, 232);
        dlg.BackColor = Theme.Background;
        dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
        dlg.MaximizeBox = false;
        dlg.MinimizeBox = false;
        Theme.AddStripe(dlg);

        var card = FormUi.AddRoundedCard(
            dlg,
            x: 18,
            y: 14,
            width: 444,
            height: 142,
            radius: 14,
            fill: Theme.CardSurface,
            border: Theme.Pink);

        var lblTitle = new Label
        {
            Text = "💥 BONK! GAME OVER 💥",
            ForeColor = Theme.Pink,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 14f, FontStyle.Bold),
            Location = new Point(16, 12),
            Size = new Size(412, 30),
            TextAlign = ContentAlignment.MiddleCenter
        };
        card.Controls.Add(lblTitle);

        var lblReason = new Label
        {
            Text = $"{reason}  🚗💨💥",
            ForeColor = Theme.Orange,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            Location = new Point(16, 46),
            Size = new Size(412, 22),
            TextAlign = ContentAlignment.MiddleCenter
        };
        card.Controls.Add(lblReason);

        var lblJoke = new Label
        {
            Text = jokeLine,
            ForeColor = Theme.Cyan,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold | FontStyle.Italic),
            Location = new Point(16, 70),
            Size = new Size(412, 22),
            TextAlign = ContentAlignment.MiddleCenter
        };
        card.Controls.Add(lblJoke);

        var coinsPanel = new Panel
        {
            Location = new Point(16, 100),
            Size = new Size(412, 30),
            BackColor = Color.Transparent
        };

        var lblCoinsText = new Label
        {
            Text = "🪙 Coins collected in race:",
            ForeColor = Color.FromArgb(216, 180, 254),
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(66, 4)
        };

        var lblCoinsValue = new Label
        {
            Text = $" {coinsCollected} 💰",
            ForeColor = Theme.Lime,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(lblCoinsText.Left + lblCoinsText.PreferredWidth, 2)
        };

        coinsPanel.Controls.Add(lblCoinsText);
        coinsPanel.Controls.Add(lblCoinsValue);
        card.Controls.Add(coinsPanel);

        var btnOk = FormUi.AddButton(dlg, "OK    [ENTER]", 140, 170, 200, height: 38);
        Theme.StyleButton(btnOk, Theme.Pink, Theme.Text, Color.FromArgb(255, 115, 140));
        btnOk.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        btnOk.Click += (_, _) => dlg.Close();
        dlg.AcceptButton = btnOk;
        dlg.CancelButton = btnOk;

        dlg.ShowDialog(this);
    }

    private static string Ordinal(int n) => n switch
    {
        1 => "1st",
        2 => "2nd",
        3 => "3rd",
        _ => n + "th"
    };

    // ------------------------------------------------------------ 3D scene & HUD drawing
    private void Draw(Graphics g, Size size)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;

        const int hudWidth = 240;
        int viewW = Math.Max(320, size.Width - hudWidth);
        int viewH = size.Height;
        Size viewSize = new(viewW, viewH);

        Scene3D.Draw(g, viewSize, _engine);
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

    private void DrawHud(Graphics g, Size size, int hudWidth)
    {
        PlayerDriver p = _engine.Player;
        Track track = _engine.Context.Track;

        int hudX = Math.Max(0, size.Width - hudWidth);
        int actualHudW = size.Width - hudX;

        using var panelBrush = new SolidBrush(Color.FromArgb(15, 23, 42));
        using var divider = new Pen(Color.FromArgb(51, 65, 85), 1.5f);
        using var cyanBrush = new SolidBrush(Color.FromArgb(56, 189, 248));
        using var goldBrush = new SolidBrush(Color.FromArgb(250, 204, 21));
        using var mutedBrush = new SolidBrush(Color.FromArgb(148, 163, 184));
        using var hitBrush = new SolidBrush(Color.FromArgb(251, 146, 60));
        using var vehicleBrush = new SolidBrush(Color.FromArgb(203, 213, 225));

        g.FillRectangle(panelBrush, hudX, 0, actualHudW, size.Height);
        g.DrawLine(divider, hudX, 0, hudX, size.Height);

        float left = hudX + 14f;
        float y = 16f;

        g.DrawString(_request.Title, HudTitle, System.Drawing.Brushes.White,
            new RectangleF(left, y, Math.Max(40f, actualHudW - 28f), 52f));
        y += 58f;

        g.DrawString($"Speed       {p.Speed * 3.6:F0} km/h", HudText, cyanBrush, left, y); y += 28f;
        if (_request.Mode != RaceModes.TimeTrial)
        {
            g.DrawString($"Position    {_engine.GetPosition(p)} / {_engine.Drivers.Count}", HudText,
                System.Drawing.Brushes.White, left, y);
            y += 28f;
        }
        g.DrawString($"Time        {_engine.Elapsed:F1} s", HudText, System.Drawing.Brushes.White, left, y); y += 28f;
        g.DrawString($"Coins       {Session.Coins + _engine.CoinsCollected}", HudText, goldBrush, left, y); y += 28f;
        g.DrawString($"Hurdles Hit {p.HurdlesHit}", HudText, System.Drawing.Brushes.White, left, y); y += 28f;
        g.DrawString($"Lives       {_engine.Lives} / {RaceEngine.MaxLives}", HudText, System.Drawing.Brushes.White, left, y); y += 28f;

        string throttleState = _throttleDirection > 0 ? "ACCEL (+)"
            : _throttleDirection < 0 ? "BRAKE (-)" : "CRUISE";
        g.DrawString($"Throttle    {throttleState}", HudSmall, mutedBrush, left, y); y += 22f;

        if (p.HitFlashTimer > 0 && !string.IsNullOrWhiteSpace(p.LastHitHurdle))
        {
            g.DrawString($"HIT: {p.LastHitHurdle}!", HudSmall, hitBrush, left, y);
            y += 22f;
        }

        y += 8f;
        g.DrawString("NITRO BOOST", HudSmall, mutedBrush, left, y); y += 19f;
        float barW = Math.Max(40f, actualHudW - 28f);
        float nitroRatio = p.Vehicle.NitroSeconds > 0
            ? Math.Clamp((float)(p.NitroRemaining / p.Vehicle.NitroSeconds), 0f, 1f)
            : 0f;
        using (var bgBar = new SolidBrush(Color.FromArgb(30, 41, 59)))
        using (var fgNitro = new SolidBrush(Color.FromArgb(56, 189, 248)))
        {
            g.FillRectangle(bgBar, left, y, barW, 12f);
            g.FillRectangle(fgNitro, left, y, barW * nitroRatio, 12f);
        }
        y += 22f;

        g.DrawString("RACE PROGRESS", HudSmall, mutedBrush, left, y); y += 19f;
        float progressRatio = track.LengthMeters > 0
            ? Math.Clamp((float)(p.Distance / track.LengthMeters), 0f, 1f)
            : 0f;
        using (var bgBar = new SolidBrush(Color.FromArgb(30, 41, 59)))
        using (var fgProg = new SolidBrush(Color.FromArgb(34, 197, 94)))
        {
            g.FillRectangle(bgBar, left, y, barW, 12f);
            g.FillRectangle(fgProg, left, y, barW * progressRatio, 12f);
        }
        y += 24f;

        float availVehicleH = Math.Max(40f, size.Height - y - 108f);
        g.DrawString(p.Vehicle.ToString(), HudSmall, vehicleBrush,
            new RectangleF(left, y, barW, availVehicleH));

        float controlsY = Math.Max(y + 24f, size.Height - 98f);
        g.DrawString("Left / Right   Change Lane\nUp / Down      Speed / Brake\nSpace          Nitro Boost\nF11            Full / Small\nP / Esc        Pause Race",
            HudSmall, mutedBrush, new RectangleF(left, controlsY, barW, 92f));
    }

    internal sealed class RaceCanvas : Panel
    {
        public RaceCanvas()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Color.Black;
        }
    }
}