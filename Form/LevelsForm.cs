using System;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using NitroRivals.Models;
using NitroRivals.Repositories;
using NitroRivals.Services;

namespace NitroRivals.Forms;

public class LevelsForm : Form
{
    private readonly RaceRepository _repo = new();
    private readonly Panel _card;
    private readonly DataGridView _grid;
    private readonly Label _lblCoins;

    public LevelsForm()
    {
        FormUi.Setup(this, "Nitro Rivals - Levels", 980, 620);
        BackColor = Theme.Background;
        DoubleBuffered = true;
        Theme.AddStripe(this);

        _card = new Panel
        {
            Size = new Size(924, 558),
            BackColor = Color.Transparent
        };
        FormUi.EnableDoubleBuffer(_card);
        Controls.Add(_card);

        var sub = FormUi.AddLabel(
            _card,
            "Finish in the top 3 to unlock the next level. Each level adds two hurdles.",
            30,
            60,
            9.5f,
            muted: true);
        sub.Font = new Font("Segoe UI", 9.5f, FontStyle.Italic);

<<<<<<< HEAD
        var h2 = FormUi.AddLabel(this, "LEVELS", 54 + h1.PreferredWidth + 4, 20, 20f, true);
        h2.ForeColor = Theme.Orange;

        var chevR = FormUi.AddLabel(this, "«", h2.Left + h2.PreferredWidth + 4, 20, 20f, true);
        chevR.ForeColor = Theme.Orange;

        var sub = FormUi.AddLabel(this, "One route, ten environments. Finish in the top 3 to unlock the next level.", 30, 58, 9.5f, muted: true);
        sub.Font = new Font(sub.Font, FontStyle.Italic);

        // Driver Coin Pill
=======
        // Driver Coin Pill (top-right inside HUD card)
>>>>>>> origin/main
        var coinCard = FormUi.AddRoundedCard(
            _card,
            x: 708,
            y: 22,
            width: 188,
            height: 44,
            radius: 10,
            fill: Theme.FieldFill,
            border: Color.FromArgb(130, Theme.Lime));

        _lblCoins = new Label
        {
            Text = $"Coins: {Session.Coins:N0}",
            ForeColor = Theme.Lime,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter
        };
        coinCard.Controls.Add(_lblCoins);

        // Grid Container Card
        var gridCard = FormUi.AddRoundedCard(
            _card,
            x: 28,
            y: 94,
            width: 868,
            height: 364,
            radius: 12,
            fill: Theme.FieldFill,
            border: Theme.FieldBorder);

        _grid = FormUi.AddGrid(gridCard, 12, 12, 844, 340);
        StyleGrid(_grid);

        // Action Buttons
        var btnRace = FormUi.AddButton(_card, "RACE SELECTED LEVEL    [ENTER]", 28, 476, 285, height: 46);
        Theme.StyleGradientButton(
            btnRace,
            Theme.Cyan,
            Theme.TealGlow,
            Theme.Background,
            radius: 10,
            showChevron: true);
        btnRace.Font = new Font("Segoe UI Bold", 10f);

        var btnClose = FormUi.AddButton(_card, "BACK    [ESC]", 329, 476, 165, height: 46, primary: false);
        Theme.StyleButton(btnClose, Theme.FieldFill, Theme.Text, Theme.PurpleHover);
        btnClose.Font = new Font("Segoe UI Semibold", 9.5f);

        var lblHint = FormUi.AddLabel(
            _card,
            "Tip: Double-click an unlocked level row to launch.",
            512,
            489,
            9.5f,
            muted: true);
        lblHint.Font = new Font("Segoe UI", 9.5f, FontStyle.Italic);

        AcceptButton = btnRace;
        CancelButton = btnClose;

        btnRace.Click += (_, _) => RaceSelected();
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) RaceSelected(); };
        btnClose.Click += (_, _) => Close();

        _card.Paint += OnCardPaint;
        Load += (_, _) => CenterCard();
        Resize += (_, _) => { CenterCard(); Invalidate(); };
        CenterCard();

        LoadData();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Theme.DrawHudGrid(e.Graphics, ClientRectangle);
    }

    private void OnCardPaint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var cardRect = new Rectangle(0, 0, _card.Width - 1, _card.Height - 1);
        using var cardPath = Theme.CreateRoundPath(cardRect, 14);
        using (var fill = new SolidBrush(Color.FromArgb(228, Theme.CardSurface)))
            g.FillPath(fill, cardPath);

        using var borderGrad = new LinearGradientBrush(cardRect, Theme.Cyan, Theme.Purple, 45f);
        using (var border = new Pen(borderGrad, 1.5f))
            g.DrawPath(border, cardPath);

        using var font = new Font("Segoe UI Black", 22f, FontStyle.Italic);
        const string part1 = "» CAREER ";
        const string part2 = "LEVELS «";

        Size s1 = TextRenderer.MeasureText(g, part1, font, Size.Empty, TextFormatFlags.NoPadding);
        Size s2 = TextRenderer.MeasureText(g, part2, font, Size.Empty, TextFormatFlags.NoPadding);

        var r1 = new Rectangle(28, 18, s1.Width + 8, s1.Height + 4);
        var r2 = new Rectangle(28 + s1.Width - 4, 18, s2.Width + 8, s2.Height + 4);

        using var b1 = new LinearGradientBrush(r1, Theme.Cyan, Theme.TealGlow, LinearGradientMode.Vertical);
        using var b2 = new LinearGradientBrush(r2, Theme.Orange, Theme.Pink, LinearGradientMode.Vertical);

        using var p1 = new GraphicsPath();
        p1.AddString(part1, font.FontFamily, (int)font.Style, g.DpiY * font.Size / 72f, r1, StringFormat.GenericTypographic);
        using var p2 = new GraphicsPath();
        p2.AddString(part2, font.FontFamily, (int)font.Style, g.DpiY * font.Size / 72f, r2, StringFormat.GenericTypographic);

        g.FillPath(b1, p1);
        g.FillPath(b2, p2);
    }

    private static void StyleGrid(DataGridView grid)
    {
        grid.BackgroundColor = Theme.FieldFill;
        grid.BorderStyle = BorderStyle.None;
        grid.GridColor = Theme.CardBorder;
        grid.EnableHeadersVisualStyles = false;
        grid.RowHeadersVisible = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = false;

        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.TitleBar;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Cyan;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.TitleBar;
        grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Theme.Cyan;
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        grid.ColumnHeadersHeight = 40;

        grid.DefaultCellStyle.BackColor = Theme.FieldFill;
        grid.DefaultCellStyle.ForeColor = Theme.Text;
        grid.DefaultCellStyle.Font = new Font("Segoe UI", 9.5f);
        grid.DefaultCellStyle.SelectionBackColor = ColorTranslator.FromHtml("#0B4F6C");
        grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
        grid.AlternatingRowsDefaultCellStyle.BackColor = Theme.CardSurface;
        grid.RowTemplate.Height = 36;
    }

    private void CenterCard()
    {
        int x = Math.Max(0, (ClientSize.Width - _card.Width) / 2);
        int y = Math.Max(12, (ClientSize.Height - _card.Height) / 2);
        _card.Location = new Point(x, y);
    }

    private void LoadData()
    {
        try
        {
            DataTable levels = _repo.GetLevels(Session.Id);
            DataColumn environment = levels.Columns.Add("Environment", typeof(string));
            environment.SetOrdinal(levels.Columns["TrackName"]!.Ordinal);
            foreach (DataRow level in levels.Rows)
                level[environment] = CareerScenery.ForLevel(level.Field<int>("LevelNumber")).Name;
            _grid.DataSource = levels;
            FormUi.HideColumns(_grid, "LevelId", "TrackId", "TrackName", "RewardRankPts", "TimesCompleted");
            FormUi.Header(_grid, "LevelNumber", "Level", 55);
            FormUi.Header(_grid, "LevelTitle", "Level name", 190);
            FormUi.Header(_grid, "Environment", "Environment", 180);
            FormUi.Header(_grid, "LengthMeters", "Length (m)", 88);
            FormUi.Header(_grid, "CornerCount", "Corners", 74);
            FormUi.Header(_grid, "HurdleCount", "Hurdles", 74);
            FormUi.Header(_grid, "AiDifficulty", "AI", 48);
            FormUi.Header(_grid, "RewardCoins", "Reward", 70);
            FormUi.Header(_grid, "IsUnlocked", "Unlocked");
            FormUi.Header(_grid, "BestScore", "Best score");
            FormUi.Header(_grid, "BestTimeSec", "Best time (s)", 100);
            FormUi.Header(_grid, "StarsEarned", "Stars", 60);

            Session.Coins = new GarageRepository().GetCoins(Session.Id);
            _lblCoins.Text = $"Coins: {Session.Coins:N0}";
        }
        catch (Exception ex)
        {
            ThemedDialog.Show(this, "LOAD ERROR", "Could not load levels: " + ex.Message, Theme.Orange, "OK");
        }
    }

    private void RaceSelected()
    {
        DataRow? row = FormUi.SelectedRow(_grid);
        if (row == null)
        {
            ThemedDialog.Show(this, "SELECT LEVEL", "Select a level first.", Theme.Orange, "OK");
            return;
        }
        if (!(bool)row["IsUnlocked"])
        {
            ThemedDialog.Show(this, "LOCKED", "This level is locked.", Theme.Orange, "OK");
            return;
        }

        var request = new RaceRequest
        {
            Mode = RaceModes.Level,
            Title = $"Level {row["LevelNumber"]} - {row["Environment"]}",
            TrackId = (int)row["TrackId"],
            TrackName = (string)row["TrackName"],
            LengthMeters = Convert.ToDouble(row["LengthMeters"]),
            CornerCount = (int)row["CornerCount"],
            HurdleCount = (int)row["HurdleCount"],
            AiDifficulty = (int)row["AiDifficulty"],
            LevelNumber = (int)row["LevelNumber"],
            LevelId = (int)row["LevelId"]
        };

        RaceForm.Launch(this, request);
        LoadData();
    }
}