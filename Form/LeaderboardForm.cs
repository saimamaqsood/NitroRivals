using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using NitroRivals.Repositories;

namespace NitroRivals.Forms;

public class LeaderboardForm : Form
{
    private readonly Font _italicSubFont = new("Segoe UI", 9.5f, FontStyle.Italic);
    private readonly Font _badgeFont = new("Segoe UI", 9.5f, FontStyle.Bold);
    private readonly Font _podiumRankFont = new("Segoe UI Black", 13f, FontStyle.Italic);
    private readonly Font _podiumNameFont = new("Segoe UI Semibold", 9.8f, FontStyle.Bold);
    private readonly Font _podiumMetaFont = new("Segoe UI", 8.5f, FontStyle.Regular);
    private readonly Font _buttonFont = new("Segoe UI Semibold", 9.5f, FontStyle.Bold);

    private readonly Panel _card;
    private readonly DataGridView _grid;
    private readonly Label _lblBadge;
    private readonly Label _lblHint;
    private readonly Label[] _podiumLabels = new Label[3];

    public LeaderboardForm()
    {
        FormUi.Setup(this, "Nitro Rivals - Leaderboard", 790, 690);
        BackColor = Theme.Background;
        DoubleBuffered = true;
        Theme.AddStripe(this);

        _card = new Panel
        {
            Size = new Size(740, 630),
            BackColor = Color.Transparent
        };
        FormUi.EnableDoubleBuffer(_card);
        Controls.Add(_card);

        var sub = FormUi.AddLabel(_card, "Top 20 verified racers ranked by competitive points.", 30, 58, 9.5f, muted: true);
        sub.Font = _italicSubFont;

        // Championship Top-20 Badge Pill
        var badgeCard = FormUi.AddRoundedCard(
            _card,
            x: 546,
            y: 22,
            width: 166,
            height: 40,
            radius: 10,
            fill: Theme.FieldFill,
            border: Color.FromArgb(140, Theme.Orange));

        _lblBadge = new Label
        {
            Text = "RANKED RACERS",
            ForeColor = Theme.Orange,
            BackColor = Color.Transparent,
            Font = _badgeFont,
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter
        };
        badgeCard.Controls.Add(_lblBadge);

        // Podium Spotlight Strip (1st / 2nd / 3rd)
        var podiumCard = FormUi.AddRoundedCard(
            _card,
            x: 28,
            y: 88,
            width: 684,
            height: 76,
            radius: 12,
            fill: Theme.FieldFill,
            border: Color.FromArgb(90, Theme.Purple));

        (string rank, Color color, int slotX)[] slots =
        [
            ("#1", Color.Gold, 14),
            ("#2", Theme.Cyan, 238),
            ("#3", Theme.Orange, 462)
        ];

        for (int i = 0; i < 3; i++)
        {
            var (rank, accent, sx) = slots[i];
            var slot = FormUi.AddRoundedCard(
                podiumCard,
                x: sx,
                y: 12,
                width: 208,
                height: 52,
                radius: 8,
                fill: Theme.CardSurface,
                border: Color.FromArgb(130, accent));

            var lblRank = new Label
            {
                Text = rank,
                ForeColor = accent,
                BackColor = Color.Transparent,
                Font = _podiumRankFont,
                Location = new Point(10, 12),
                Size = new Size(44, 28),
                TextAlign = ContentAlignment.MiddleCenter
            };

            var lblDetail = new Label
            {
                Text = "Awaiting data...",
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Font = _podiumNameFont,
                Location = new Point(58, 7),
                Size = new Size(142, 20),
                AutoEllipsis = true
            };

            var lblSub = new Label
            {
                Text = "—",
                ForeColor = Theme.Muted,
                BackColor = Color.Transparent,
                Font = _podiumMetaFont,
                Location = new Point(58, 28),
                Size = new Size(142, 18),
                AutoEllipsis = true
            };

            slot.Controls.Add(lblRank);
            slot.Controls.Add(lblDetail);
            slot.Controls.Add(lblSub);
            _podiumLabels[i] = lblDetail;
            lblDetail.Tag = lblSub;
        }

        // Main Rankings Grid Card
        var gridCard = FormUi.AddRoundedCard(
            _card,
            x: 28,
            y: 178,
            width: 684,
            height: 368,
            radius: 12,
            fill: Theme.FieldFill,
            border: Theme.FieldBorder);

        _grid = FormUi.AddGrid(gridCard, 12, 12, 660, 344);
        StyleGrid(_grid);
        _grid.CellFormatting += (_, e) => ApplyPodiumFormatting(_grid, e);

        // Action Buttons
        var btnClose = FormUi.AddButton(_card, "BACK    [ESC]", 28, 564, 160, height: 44, primary: false);
        Theme.StyleButton(btnClose, Theme.FieldFill, Theme.Text, Theme.PurpleHover);
        btnClose.Font = _buttonFont;
        btnClose.Click += (_, _) => Close();
        CancelButton = btnClose;

        var btnRefresh = FormUi.AddButton(_card, "REFRESH", 200, 564, 145, height: 44, primary: true);
        Theme.StyleGradientButton(
            btnRefresh,
            Theme.Cyan,
            Theme.TealGlow,
            Theme.Background,
            radius: 10,
            showChevron: true);
        btnRefresh.Font = new Font("Segoe UI Bold", 9.8f);
        btnRefresh.Click += (_, _) => LoadLeaderboard();

        _lblHint = FormUi.AddLabel(
            _card,
            "Rankings update automatically after finished races.",
            362,
            577,
            9.5f,
            muted: true);
        _lblHint.Font = _italicSubFont;

        _card.Paint += OnCardPaint;
        Load += (_, _) => CenterCard();
        Resize += (_, _) => { CenterCard(); Invalidate(); };
        CenterCard();

        FormClosed += (_, _) =>
        {
            _italicSubFont.Dispose();
            _badgeFont.Dispose();
            _podiumRankFont.Dispose();
            _podiumNameFont.Dispose();
            _podiumMetaFont.Dispose();
            _buttonFont.Dispose();
        };

        LoadLeaderboard();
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
        const string part1 = "» LEADER";
        const string part2 = "BOARD «";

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
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9.8f, FontStyle.Bold);
        grid.ColumnHeadersHeight = 40;

        grid.DefaultCellStyle.BackColor = Theme.FieldFill;
        grid.DefaultCellStyle.ForeColor = Theme.Text;
        grid.DefaultCellStyle.Font = new Font("Segoe UI", 9.6f);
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

    private void LoadLeaderboard()
    {
        try
        {
            object? data = new RaceRepository().GetLeaderboard();
            _grid.DataSource = null;
            _grid.DataSource = data;

            FormUi.Header(_grid, "Position", "#");
            FormUi.Header(_grid, "RacerName", "Racer");
            FormUi.Header(_grid, "RankTier", "Tier");
            FormUi.Header(_grid, "RankPoints", "Rank points");

            List<Dictionary<string, string>> rows = ExtractRows(data);
            int count = rows.Count > 0 ? rows.Count : _grid.Rows.Count;
            _lblBadge.Text = count switch
            {
                0 => "NO RANKED RACERS",
                1 => "1 RANKED RACER",
                _ => $"TOP {count} RACERS"
            };

            UpdatePodiumStrip(rows);
            _lblHint.Text = $"Synced at {DateTime.Now:HH:mm:ss}";
        }
        catch (Exception ex)
        {
            _lblHint.Text = "Could not refresh leaderboard.";
            ThemedDialog.Show(this, "LOAD ERROR", "Could not load the leaderboard: " + ex.Message, Theme.Orange, "OK");
        }
    }

    private static List<Dictionary<string, string>> ExtractRows(object? data)
    {
        var result = new List<Dictionary<string, string>>();
        if (data is DataTable dt)
        {
            foreach (DataRow row in dt.Rows)
            {
                var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (DataColumn col in dt.Columns)
                    map[col.ColumnName] = row[col]?.ToString() ?? string.Empty;
                result.Add(map);
            }
            return result;
        }

        if (data is System.Collections.IEnumerable seq and not string)
        {
            foreach (var item in seq)
            {
                if (item == null) continue;
                var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var prop in item.GetType().GetProperties())
                {
                    if (prop.GetIndexParameters().Length == 0)
                        map[prop.Name] = prop.GetValue(item)?.ToString() ?? string.Empty;
                }
                if (map.Count > 0) result.Add(map);
            }
        }

        return result;
    }

    private void UpdatePodiumStrip(List<Dictionary<string, string>> rows)
    {
        for (int i = 0; i < 3; i++)
        {
            var nameLbl = _podiumLabels[i];
            var metaLbl = nameLbl.Tag as Label;

            if (i >= rows.Count)
            {
                nameLbl.Text = "Open spot";
                if (metaLbl != null) metaLbl.Text = "No racer";
                continue;
            }

            var r = rows[i];
            string racer = FirstNonEmpty(r, "Username", "PlayerName", "RacerName", "Name", "Email") ?? $"Racer #{i + 1}";
            string tier = FirstNonEmpty(r, "RankTier", "Tier") ?? "Unranked";
            string points = FirstNonEmpty(r, "RankPoints", "Points", "Score") ?? "0";

            nameLbl.Text = racer;
            if (metaLbl != null) metaLbl.Text = $"{tier} • {points} pts";
        }
    }

    private static string? FirstNonEmpty(Dictionary<string, string> row, params string[] keys) =>
        keys.Select(k => row.TryGetValue(k, out var v) ? v.Trim() : null)
            .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

    private static void ApplyPodiumFormatting(DataGridView grid, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= grid.Rows.Count || e.ColumnIndex < 0) return;

        int pos = e.RowIndex + 1;
        if (grid.Columns.Contains("Position"))
        {
            object? posRaw = grid.Rows[e.RowIndex].Cells["Position"]?.Value;
            if (posRaw != null && int.TryParse(posRaw.ToString(), out int parsed))
                pos = parsed;
        }

        Color? accent = pos switch
        {
            1 => Color.Gold,
            2 => Theme.Cyan,
            3 => Theme.Orange,
            _ => null
        };

        string? colName = grid.Columns[e.ColumnIndex]?.Name;
        if (accent.HasValue && colName is "Position" or "RankTier" or "RankPoints" && e.CellStyle != null)
        {
            e.CellStyle.ForeColor = accent.Value;
        }
    }
}