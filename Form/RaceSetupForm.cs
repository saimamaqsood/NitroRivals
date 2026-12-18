using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using NitroRivals.Models;
using NitroRivals.Repositories;
using NitroRivals.Services;

namespace NitroRivals.Forms;

public class RaceSetupForm : Form
{
    private readonly string _mode;

    private ComboBox _cmbTrack = null!;
    private NumericUpDown _numAi = null!;
    private Label _lblTrackInfo = null!;

    private readonly List<DataRow> _tracks = new();

    private Label? _lblTrackName;
    private Label? _lblTrackDistance;
    private Panel? _trackPreview;

    public RaceSetupForm(string mode)
    {
        _mode = mode;

        if (_mode == RaceModes.TimeTrial)
            BuildTimeTrialUI();
        else
            BuildQuickRaceUI();

        LoadTracks();
    }

    // ==========================================
    // QUICK RACE MODE
    // ==========================================

    private void BuildQuickRaceUI()
    {
        FormUi.Setup(this, "Nitro Rivals - Quick Race", 480, 470);
        BackColor = Theme.Background;
        Theme.AddStripe(this);

        // Two-tone Header: » QUICK RACE «
        var chevL = FormUi.AddLabel(this, "»", 84, 22, 20f, true);
        chevL.ForeColor = Theme.Cyan;

        var h1 = FormUi.AddLabel(this, "QUICK", 110, 22, 20f, true);
        h1.ForeColor = Theme.Cyan;

        var h2 = FormUi.AddLabel(this, "RACE", 110 + h1.PreferredWidth + 4, 22, 20f, true);
        h2.ForeColor = Theme.Orange;

        var chevR = FormUi.AddLabel(this, "«", h2.Left + h2.PreferredWidth + 4, 22, 20f, true);
        chevR.ForeColor = Theme.Orange;

        var sub = FormUi.AddLabel(this, "Race 3 AI drivers on your chosen circuit.", 112, 62, 9.5f, muted: true);
        sub.Font = new Font(sub.Font, FontStyle.Italic);

        var card = FormUi.AddRoundedCard(
            this,
            x: 34,
            y: 92,
            width: 412,
            height: 344,
            radius: 14,
            fill: Theme.CardSurface,
            border: Color.FromArgb(45, 0, 212, 255));

        var lblTrack = FormUi.AddLabel(card, "🏁  TRACK", 24, 20, 9.5f, bold: true);
        lblTrack.ForeColor = Theme.Cyan;

        _cmbTrack = FormUi.AddCombo(card, 24, 46, 364, customDraw: true);
        _cmbTrack.Font = new Font("Segoe UI", 11f, FontStyle.Bold);

        _lblTrackInfo = FormUi.AddLabel(card, "Select a track to view stats.", 24, 84, 9.5f, muted: true);

        var lblAi = FormUi.AddLabel(card, "🤖  AI DIFFICULTY (1–10)", 24, 122, 9.5f, bold: true);
        lblAi.ForeColor = Theme.Orange;

        _numAi = FormUi.AddNumeric(card, 24, 148, 120, 1, 10, 5);
        _numAi.Font = new Font("Segoe UI", 11f, FontStyle.Bold);

        var btnStart = FormUi.AddButton(card, "START RACE    [ENTER]", 24, 206, 364, height: 46);
        Theme.StyleButton(btnStart, Theme.Cyan, Theme.Background, Theme.CyanHover);
        btnStart.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);

        var btnClose = FormUi.AddButton(card, "BACK    [ESC]", 24, 264, 364, height: 42, primary: false);
        Theme.StyleButton(btnClose, Theme.Panel, Theme.Text, Theme.PurpleHover);
        btnClose.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);

        AcceptButton = btnStart;
        CancelButton = btnClose;

        _cmbTrack.SelectedIndexChanged += (_, _) => ShowTrackInfo();
        btnStart.Click += (_, _) => Start();
        btnClose.Click += (_, _) => Close();
    }

    // ==========================================
    // TIME TRIAL MODE
    // ==========================================

    private void BuildTimeTrialUI()
    {
        FormUi.Setup(this, "Nitro Rivals - Time Trial", 1050, 720);
        BackColor = Theme.Background;
        MinimumSize = new Size(920, 660);
        Theme.AddStripe(this);

        // Top Header Card
        var headerCard = FormUi.AddRoundedCard(
            this,
            x: 32,
            y: 20,
            width: 986,
            height: 96,
            radius: 14,
            fill: Theme.CardSurface,
            border: Theme.CardBorder);
        headerCard.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

        var chevL = FormUi.AddLabel(headerCard, "»", 24, 16, 20f, true);
        chevL.ForeColor = Theme.Cyan;

        var h1 = FormUi.AddLabel(headerCard, "NITRO", 48, 16, 20f, true);
        h1.ForeColor = Theme.Cyan;

        var h2 = FormUi.AddLabel(headerCard, "RIVALS", 48 + h1.PreferredWidth + 6, 16, 20f, true);
        h2.ForeColor = Theme.Orange;

        var chevR = FormUi.AddLabel(headerCard, "«", h2.Left + h2.PreferredWidth + 6, 16, 20f, true);
        chevR.ForeColor = Theme.Orange;

        var modeSub = FormUi.AddLabel(headerCard, "TIME TRIAL", 24, 54, 13f, bold: true);
        modeSub.ForeColor = Theme.Cyan;

        FormUi.AddLabel(headerCard, "Master the track. Beat your best time.", 142, 57, 9.5f, muted: true);

        var badgeCard = FormUi.AddRoundedCard(
            headerCard,
            x: 822,
            y: 28,
            width: 138,
            height: 38,
            radius: 10,
            fill: Theme.Panel,
            border: Color.FromArgb(100, 163, 255, 18));
        badgeCard.Anchor = AnchorStyles.Top | AnchorStyles.Right;

        var badge = new Label
        {
            Text = "⚡ SOLO RACING",
            ForeColor = Theme.Lime,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter
        };
        badgeCard.Controls.Add(badge);

        // Left Selection Card
        var selectionCard = FormUi.AddRoundedCard(
            this,
            x: 32,
            y: 136,
            width: 420,
            height: 400,
            radius: 14,
            fill: Theme.CardSurface,
            border: Color.FromArgb(45, 0, 212, 255));

        var selectionTitle = FormUi.AddLabel(selectionCard, "SELECT YOUR TRACK", 24, 22, 14f, bold: true);
        selectionTitle.ForeColor = Theme.Text;

        var availableLabel = FormUi.AddLabel(selectionCard, "AVAILABLE TRACKS", 24, 72, 9.5f, bold: true);
        availableLabel.ForeColor = Theme.Cyan;

        _cmbTrack = FormUi.AddCombo(selectionCard, 24, 98, 372, customDraw: true);
        _cmbTrack.Font = new Font("Segoe UI", 11f, FontStyle.Bold);

        var infoTitle = FormUi.AddLabel(selectionCard, "TRACK INFORMATION", 24, 152, 9.5f, bold: true);
        infoTitle.ForeColor = Theme.Cyan;

        _lblTrackInfo = FormUi.AddLabel(selectionCard, "Select a track to see its details.", 24, 180, 10.5f, muted: true);
        _lblTrackInfo.MaximumSize = new Size(372, 65);

        var divider = new Panel
        {
            Location = new Point(24, 266),
            Size = new Size(372, 1),
            BackColor = Theme.FieldBorder
        };
        selectionCard.Controls.Add(divider);

        var modeTitle = FormUi.AddLabel(selectionCard, "RACE MODE", 24, 288, 9.5f, bold: true);
        modeTitle.ForeColor = Theme.Orange;

        var modeValue = FormUi.AddLabel(selectionCard, "SOLO TIME TRIAL", 24, 314, 13f, bold: true);
        modeValue.ForeColor = Theme.Lime;

        // AI is not required for Time Trial
        _numAi = new NumericUpDown
        {
            Visible = false,
            Minimum = 1,
            Maximum = 10,
            Value = 5
        };
        Controls.Add(_numAi);

        // Right Preview Card
        var previewCard = FormUi.AddRoundedCard(
            this,
            x: 476,
            y: 136,
            width: 542,
            height: 400,
            radius: 14,
            fill: Theme.CardSurface,
            border: Theme.CardBorder);
        previewCard.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

        var previewTitle = FormUi.AddLabel(previewCard, "TRACK PREVIEW", 24, 22, 14f, bold: true);
        previewTitle.ForeColor = Theme.Text;

        _trackPreview = new Panel
        {
            Location = new Point(24, 60),
            Size = new Size(494, 215),
            BackColor = Theme.Background
        };
        FormUi.EnableDoubleBuffer(_trackPreview);
        _trackPreview.Paint += DrawTrackPreview;
        previewCard.Controls.Add(_trackPreview);

        var challenge = FormUi.AddLabel(previewCard, "YOUR NEXT CHALLENGE", 24, 290, 9.5f, bold: true);
        challenge.ForeColor = Theme.Cyan;

        _lblTrackName = FormUi.AddLabel(previewCard, "WAITING FOR TRACK...", 24, 316, 15f, bold: true);
        _lblTrackName.ForeColor = Theme.Text;

        _lblTrackDistance = FormUi.AddLabel(previewCard, "Choose a track to begin.", 24, 350, 9.5f, muted: true);

        // Bottom Buttons
        var btnBack = FormUi.AddButton(this, "BACK    [ESC]", 32, 560, 420, height: 52, primary: false);
        Theme.StyleButton(btnBack, Theme.Panel, Theme.Text, Theme.PurpleHover);
        btnBack.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);

        var btnStart = FormUi.AddButton(this, "START TIME TRIAL  >>    [ENTER]", 476, 560, 542, height: 52);
        Theme.StyleButton(btnStart, Theme.Cyan, Theme.Background, Theme.CyanHover);
        btnStart.Font = new Font("Segoe UI", 11.5f, FontStyle.Bold);
        btnStart.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

        // Footer
        var footer = FormUi.AddLabel(this, "NITRO RIVALS  |  RACE AGAINST THE CLOCK", 32, 636, 9f, bold: true, muted: true);
        footer.ForeColor = Theme.Muted;

        AcceptButton = btnStart;
        CancelButton = btnBack;

        _cmbTrack.SelectedIndexChanged += (_, _) =>
        {
            ShowTrackInfo();
            _trackPreview?.Invalidate();
        };

        btnStart.Click += (_, _) => Start();
        btnBack.Click += (_, _) => Close();
    }

    // ==========================================
    // TRACK PREVIEW
    // ==========================================

    private void DrawTrackPreview(object? sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        int w = _trackPreview?.Width ?? 494;
        int h = _trackPreview?.Height ?? 215;

        using (var background = new LinearGradientBrush(
            new Rectangle(0, 0, w, h),
            Color.FromArgb(13, 35, 55),
            Theme.Background,
            90f))
        {
            g.FillRectangle(background, 0, 0, w, h);
        }

        using (var glow = new SolidBrush(Color.FromArgb(35, 0, 212, 255)))
        {
            g.FillEllipse(glow, w / 2 - 150, 40, 300, 120);
        }

        Point[] road =
        {
            new Point(w / 2 - 20, 50),
            new Point(w / 2 + 20, 50),
            new Point(w - 25, h),
            new Point(25, h)
        };

        using (var roadBrush = new SolidBrush(Color.FromArgb(40, 48, 62)))
        {
            g.FillPolygon(roadBrush, road);
        }

        using (var edgePen = new Pen(Theme.Cyan, 2))
        {
            g.DrawLine(edgePen, w / 2 - 20, 50, 25, h);
            g.DrawLine(edgePen, w / 2 + 20, 50, w - 25, h);
        }

        using (var centerPen = new Pen(Theme.Text, 2))
        {
            centerPen.DashPattern = new float[] { 5, 7 };
            g.DrawLine(centerPen, w / 2, 55, w / 2, h);
        }

        using (var font = new Font("Segoe UI", 10, FontStyle.Bold))
        using (var brush = new SolidBrush(Theme.Cyan))
        {
            g.DrawString("RACE TRACK", font, brush, 15, 12);
        }

        int carX = w / 2 - 19;
        int carY = h - 55;

        Point[] carBody =
        {
            new Point(carX + 8, carY),
            new Point(carX + 30, carY),
            new Point(carX + 38, carY + 15),
            new Point(carX + 35, carY + 48),
            new Point(carX + 3, carY + 48),
            new Point(carX, carY + 15)
        };

        using (var carBrush = new SolidBrush(Theme.Cyan))
        {
            g.FillPolygon(carBrush, carBody);
        }

        Point[] carWindow =
        {
            new Point(carX + 9, carY + 9),
            new Point(carX + 29, carY + 9),
            new Point(carX + 32, carY + 22),
            new Point(carX + 6, carY + 22)
        };

        using (var windowBrush = new SolidBrush(Color.FromArgb(10, 22, 38)))
        {
            g.FillPolygon(windowBrush, carWindow);
        }
    }

    // ==========================================
    // DATABASE: LOAD TRACKS
    // ==========================================

    private void LoadTracks()
    {
        try
        {
            foreach (DataRow row in new RaceRepository().GetTracks().Rows)
            {
                _tracks.Add(row);
                _cmbTrack.Items.Add(row["TrackName"]!);
            }

            if (_cmbTrack.Items.Count > 0)
                _cmbTrack.SelectedIndex = 0;
        }
        catch (Exception ex)
        {
            FormUi.Error("Could not load tracks: " + ex.Message);
        }
    }

    // ==========================================
    // TRACK INFORMATION
    // ==========================================

    private void ShowTrackInfo()
    {
        if (_cmbTrack.SelectedIndex < 0)
            return;

        DataRow t = _tracks[_cmbTrack.SelectedIndex];
        int corners = t.Field<int>("CornerCount");
        string cornerText = $"{corners} {(corners == 1 ? "corner" : "corners")}";

        _lblTrackInfo.Text =
            $"{t["LengthMeters"]} m  |  " +
            $"{cornerText}  |  " +
            $"{t["SurfaceType"]}";

        if (_mode == RaceModes.TimeTrial)
        {
            if (_lblTrackName != null)
            {
                _lblTrackName.Text =
                    Convert.ToString(t["TrackName"])?.ToUpperInvariant()
                    ?? "SELECTED TRACK";
            }

            if (_lblTrackDistance != null)
            {
                _lblTrackDistance.Text =
                    $"{t["LengthMeters"]} METERS  |  " +
                    $"{cornerText.ToUpperInvariant()}  |  " +
                    $"{t["SurfaceType"]}";
            }
        }
    }

    // ==========================================
    // START RACE
    // ==========================================

    private void Start()
    {
        if (_cmbTrack.SelectedIndex < 0)
        {
            FormUi.Error("Choose a track.");
            return;
        }

        DataRow t = _tracks[_cmbTrack.SelectedIndex];
        double length = Convert.ToDouble(t["LengthMeters"]);
        int difficulty = _mode == RaceModes.TimeTrial ? 1 : (int)_numAi.Value;

        var request = new RaceRequest
        {
            Mode = _mode,
            Title = (_mode == RaceModes.TimeTrial ? "Time Trial - " : "Quick Race - ") + t["TrackName"],
            TrackId = (int)t["TrackId"],
            TrackName = (string)t["TrackName"],
            LengthMeters = length,
            CornerCount = (int)t["CornerCount"],
            HurdleCount = Math.Max(0, (int)t["HurdleCount"] + (_mode == RaceModes.TimeTrial ? 0 : difficulty - 5)),
            AiDifficulty = difficulty,
            LevelNumber = difficulty
        };

        if (_mode == RaceModes.TimeTrial)
        {
            try
            {
                request.PersonalBestMs = new RaceRepository().GetTimeTrialBest(Session.Id, request.TrackId);
            }
            catch (Exception ex)
            {
                FormUi.Error("Could not load your personal best: " + ex.Message);
                return;
            }
        }
        RaceForm.Launch(this, request);
    }
}
