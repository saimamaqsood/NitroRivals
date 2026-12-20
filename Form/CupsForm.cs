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

public class CupsForm : Form
{
    private readonly CupRepository _repo = new();
    private readonly GarageRepository _garage = new();
    private readonly Panel _card;
    private readonly DataGridView _grid;
    private readonly Label _lblCoins;
    private readonly Label _lblHint;
    private readonly Button _btnEnter;
    private readonly Button _btnRace;
    private readonly Button _btnClose;

    public CupsForm()
    {
        FormUi.Setup(this, "Nitro Rivals - Championship Cups", 980, 630);
        BackColor = Theme.Background;
        DoubleBuffered = true;
        Theme.AddStripe(this);

        _card = new Panel
        {
            Size = new Size(924, 566),
            BackColor = Color.Transparent
        };
        FormUi.EnableDoubleBuffer(_card);
        Controls.Add(_card);

        var sub = FormUi.AddLabel(
            _card,
            "Reach a cup's points target to win its prize. Finish each cup to unlock the next.",
            30,
            60,
            9.5f,
            muted: true);
        sub.Font = new Font("Segoe UI", 9.5f, FontStyle.Italic);

        // Coin Balance Card (top-right inside HUD card)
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
            Text = "Coins: 0",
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
            height: 360,
            radius: 12,
            fill: Theme.FieldFill,
            border: Theme.FieldBorder);

        _grid = FormUi.AddGrid(gridCard, 12, 12, 844, 336);
        StyleGrid(_grid);

        // Action Buttons
        _btnEnter = FormUi.AddButton(_card, "ENTER CUP", 28, 472, 190, height: 46);
        Theme.StyleGradientButton(
            _btnEnter,
            Theme.Cyan,
            Theme.TealGlow,
            Theme.Background,
            radius: 10,
            showChevron: true);
        _btnEnter.Font = new Font("Segoe UI Bold", 10f);

        _btnRace = FormUi.AddButton(_card, "RACE NEXT ROUND    [ENTER]", 234, 472, 265, height: 46);
        Theme.StyleGradientButton(
            _btnRace,
            Theme.Lime,
            Theme.TealGlow,
            Theme.Background,
            radius: 10,
            showChevron: true);
        _btnRace.Font = new Font("Segoe UI Bold", 10f);

        _btnClose = FormUi.AddButton(_card, "BACK    [ESC]", 515, 472, 160, height: 46, primary: false);
        Theme.StyleButton(_btnClose, Theme.FieldFill, Theme.Text, Theme.PurpleHover);
        _btnClose.Font = new Font("Segoe UI Semibold", 9.5f);

        _lblHint = FormUi.AddLabel(
            _card,
            "Double-click an entered cup to race its next round.",
            30,
            528,
            9f,
            muted: true);
        _lblHint.Font = new Font("Segoe UI", 9f, FontStyle.Italic);

        AcceptButton = _btnRace;
        CancelButton = _btnClose;

        _btnEnter.Click += (_, _) => EnterSelected();
        _btnRace.Click += (_, _) => RaceNextRound();
        _grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && _btnRace.Enabled) RaceNextRound();
        };
        _grid.SelectionChanged += (_, _) => UpdateActions();
        _grid.DataBindingComplete += (_, _) => UpdateActions();
        Shown += (_, _) => UpdateActions();
        _btnClose.Click += (_, _) => Close();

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
        const string part1 = "» CHAMPIONSHIP ";
        const string part2 = "CUPS «";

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
        int? selectedId = FormUi.SelectedRow(_grid)?.Field<int>("CupId");
        try
        {
            _grid.DataSource = _repo.GetCups(Session.Id);
            FormUi.HideColumns(_grid, "CupId", "EntryId", "CurrentRound", "LegacyPoints",
                "PrevEntryId", "PrevCupName", "LockReason", "QualifyRank", "PlayerRank");
            FormUi.Header(_grid, "CupName", "Cup", 175);
            FormUi.Header(_grid, "TierLevel", "Tier", 55);
            FormUi.Header(_grid, "EntryFee", "Entry fee");
            FormUi.Header(_grid, "PrizePool", "Prize pool");
            FormUi.Header(_grid, "AiDifficulty", "AI", 55);
            FormUi.Header(_grid, "TotalRaces", "Rounds", 70);
            FormUi.Header(_grid, "RequiredPoints", "Target", 65);
            FormUi.Header(_grid, "TotalPoints", "Points");
            if (selectedId is int id)
            {
                foreach (DataGridViewRow item in _grid.Rows)
                {
                    if (item.DataBoundItem is not DataRowView cup || cup.Row.Field<int>("CupId") != id) continue;
                    _grid.CurrentCell = item.Cells["CupName"];
                    break;
                }
            }

            Session.Coins = _garage.GetCoins(Session.Id);
            _lblCoins.Text = $"Coins: {Session.Coins:N0}";
        }
        catch (Exception ex)
        {
            ThemedDialog.Show(this, "LOAD ERROR", "Could not load cups: " + ex.Message, Theme.Orange, "OK");
        }
        UpdateActions();
    }

    private void UpdateActions()
    {
        DataRow? row = FormUi.SelectedRow(_grid);
        string? status = row?.Field<string>("Status");
        // Enter stays clickable on Locked cups too, so it can explain why the cup is locked.
        _btnEnter.Enabled = status == "Open" || status == "Locked";
        _btnRace.Enabled = row != null && !row.IsNull("EntryId") &&
            row.Field<int>("CurrentRound") <= row.Field<int>("TotalRaces");

        // A disabled button looks dimmed so it is clear it cannot be clicked.
        _btnEnter.Invalidate();
        _btnRace.Invalidate();
        _btnEnter.Cursor = _btnEnter.Enabled ? Cursors.Hand : Cursors.Default;
        _btnRace.Cursor = _btnRace.Enabled ? Cursors.Hand : Cursors.Default;

        int oldPoints = row?.Field<int>("LegacyPoints") ?? 0;

        if (status == "Locked")
        {
            int? qualify = row?.Field<int?>("QualifyRank");
            int? myRank = row?.Field<int?>("PlayerRank");
            _lblHint.Text = row?.Field<string>("LockReason") == "Rank" && qualify != null && myRank != null
                ? $"You finished {Ordinal(myRank.Value)} in the cup above. Top {qualify} are needed to unlock this one."
                : "Finish all rounds of the cup above to unlock this one.";
        }
        else if (status == "Open")
        {
            _lblHint.Text = $"Enter this cup for {row!.Field<int>("EntryFee"):N0} coins to unlock round 1.";
        }
        else if (status == "Champion" || status == "Finished")
        {
            _lblHint.Text = "All rounds in this cup are complete.";
        }
        else if (oldPoints > 0)
        {
            _lblHint.Text = $"{oldPoints} points from the previous cup format. This run starts at 0.";
        }
        else if (_btnRace.Enabled)
        {
            _lblHint.Text = "Press RACE NEXT ROUND to race the next round of this cup.";
        }
        else
        {
            _lblHint.Text = "Select a cup to see its status.";
        }
    }

    private static string Ordinal(int n) => n switch
    {
        1 => "1st",
        2 => "2nd",
        3 => "3rd",
        _ => n + "th"
    };

    private void EnterSelected()
    {
        DataRow? row = FormUi.SelectedRow(_grid);
        if (row == null)
        {
            ThemedDialog.Show(this, "SELECT CUP", "Select a cup first.", Theme.Orange, "OK");
            return;
        }

        string status = row.Field<string>("Status") ?? "";
        string name = Convert.ToString(row["CupName"]) ?? "this cup";

        if (status == "Locked")
        {
            int? qualify = row.Field<int?>("QualifyRank");
            int? myRank = row.Field<int?>("PlayerRank");
            string why = row.Field<string>("LockReason") == "Rank" && qualify != null && myRank != null
                ? $"{name} is locked. You finished {Ordinal(myRank.Value)} in the cup above, but the top {qualify} unlock it."
                : $"{name} is locked. Finish all rounds of the cup above it first.";
            ThemedDialog.Show(this, "CUP LOCKED", why, Theme.Orange, "OK");
            return;
        }
        if (status != "Open")
        {
            ThemedDialog.Show(this, "ALREADY ENTERED",
                $"You have already entered {name}. Press RACE NEXT ROUND to continue.", Theme.Cyan, "OK");
            return;
        }

        try
        {
            int fee = Convert.ToInt32(row["EntryFee"]);

            if (Session.Coins < fee)
            {
                ThemedDialog.Show(this, "NOT ENOUGH COINS",
                    $"{name} costs {fee:N0} coins. You have {Session.Coins:N0}.", Theme.Orange, "OK");
                return;
            }

            int balance = _repo.EnterCup(Session.Id, (int)row["CupId"]);
            Session.Coins = balance;
            ThemedDialog.Show(this, "YOU'RE IN",
                $"{fee:N0} coins paid for {name}. Balance: {balance:N0}. Press RACE NEXT ROUND to start round 1.",
                Theme.Cyan, "LET'S GO");
        }
        catch (Exception ex)
        {
            ThemedDialog.Show(this, "ENTER FAILED", ex.Message, Theme.Orange, "OK");
        }
        LoadData();
    }

    private void RaceNextRound()
    {
        DataRow? row = FormUi.SelectedRow(_grid);
        if (row == null)
        {
            ThemedDialog.Show(this, "SELECT CUP", "Select a cup first.", Theme.Orange, "OK");
            return;
        }
        if (row["EntryId"] == DBNull.Value)
        {
            ThemedDialog.Show(this, "NOT ENTERED", "Enter this cup first.", Theme.Orange, "OK");
            return;
        }

        int entryId = (int)row["EntryId"];
        try
        {
            DataRow info = _repo.GetCupEntry(entryId, Session.Id);
            int round = (int)info["CurrentRound"];
            int total = (int)info["TotalRaces"];

            if (round > total)
            {
                ThemedDialog.Show(this, "CUP COMPLETE", "This cup is already complete.", Theme.Cyan, "OK");
                return;
            }

            double length = Convert.ToDouble(info["LengthMeters"]);
            int difficulty = (int)info["AiDifficulty"];

            // Bronze: 5 cars (4 rivals), Silver: 4 cars (3 rivals), Gold: 3 cars (2 rivals).
            string cupName = Convert.ToString(info["CupName"]) ?? "";
            int rivals = cupName.Contains("Bronze", StringComparison.OrdinalIgnoreCase) ? 4
                : cupName.Contains("Gold", StringComparison.OrdinalIgnoreCase) ? 2
                : 3;

            var request = new RaceRequest
            {
                Mode = RaceModes.Cup,
                Title = $"{info["CupName"]} - round {round} of {total}",
                TrackId = (int)info["TrackId"],
                TrackName = (string)info["TrackName"],
                LengthMeters = length,
                CornerCount = (int)info["CornerCount"],
                HurdleCount = Math.Max(4, (int)(length / 180) + round - 1),
                AiDifficulty = difficulty,
                LevelNumber = difficulty,
                CupEntryId = entryId,
                RoundNumber = round,
                Rivals = rivals
            };

            RaceForm.Launch(this, request);
        }
        catch (Exception ex)
        {
            ThemedDialog.Show(this, "RACE ERROR", ex.Message, Theme.Orange, "OK");
        }
        LoadData();
    }
}