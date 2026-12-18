using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NitroRivals.Repositories;

namespace NitroRivals.Forms;

public class LeaderboardForm : Form
{
    private readonly Font _italicSubFont = new("Segoe UI", 9.5f, FontStyle.Italic);
    private readonly Font _badgeFont = new("Segoe UI", 10f, FontStyle.Bold);
    private readonly Font _podiumRankFont = new("Segoe UI", 11f, FontStyle.Bold);
    private readonly Font _podiumNameFont = new("Segoe UI", 9.5f, FontStyle.Bold);
    private readonly Font _podiumMetaFont = new("Segoe UI", 8.5f, FontStyle.Regular);
    private readonly Font _buttonFont = new("Segoe UI", 9.5f, FontStyle.Bold);

    private readonly DataGridView _grid;
    private readonly Label _lblBadge;
    private readonly Label _lblHint;
    private readonly Label[] _podiumLabels = new Label[3];

    public LeaderboardForm()
    {
        FormUi.Setup(this, "Nitro Rivals - Leaderboard", 740, 650);
        BackColor = Theme.Background;
        Theme.AddStripe(this);

        // Two-tone Header: » LEADERBOARD «
        var chevL = FormUi.AddLabel(this, "»", 28, 20, 20f, true);
        chevL.ForeColor = Theme.Cyan;

        var h1 = FormUi.AddLabel(this, "LEADER", 54, 20, 20f, true);
        h1.ForeColor = Theme.Cyan;

        var h2 = FormUi.AddLabel(this, "BOARD", 54 + h1.PreferredWidth + 2, 20, 20f, true);
        h2.ForeColor = Theme.Orange;

        var chevR = FormUi.AddLabel(this, "«", h2.Left + h2.PreferredWidth + 4, 20, 20f, true);
        chevR.ForeColor = Theme.Orange;

        var sub = FormUi.AddLabel(this, "Top 20 verified racers ranked by competitive points.", 30, 58, 9.5f, muted: true);
        sub.Font = _italicSubFont;

        // Championship Top-20 Badge Pill
        var badgeCard = FormUi.AddRoundedCard(
            this,
            x: 556,
            y: 22,
            width: 156,
            height: 40,
            radius: 10,
            fill: Theme.CardSurface,
            border: Color.FromArgb(120, 255, 138, 0));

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
            this,
            x: 28,
            y: 84,
            width: 684,
            height: 76,
            radius: 12,
            fill: Theme.CardSurface,
            border: Color.FromArgb(45, 168, 85, 247));

        (string medal, Color color, int slotX)[] slots =
        [
            ("🥇 #1", Color.Gold, 16),
            ("🥈 #2", Theme.Cyan, 238),
            ("🥉 #3", Theme.Orange, 460)
        ];

        for (int i = 0; i < 3; i++)
        {
            var (medal, accent, sx) = slots[i];
            var slot = FormUi.AddRoundedCard(
                podiumCard,
                x: sx,
                y: 12,
                width: 208,
                height: 52,
                radius: 8,
                fill: Theme.Panel,
                border: Color.FromArgb(55, accent.R, accent.G, accent.B));

            var lblMedal = new Label
            {
                Text = medal,
                ForeColor = accent,
                BackColor = Color.Transparent,
                Font = _podiumRankFont,
                Location = new Point(10, 6),
                Size = new Size(56, 20)
            };

            var lblDetail = new Label
            {
                Text = "Awaiting data...",
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Font = _podiumNameFont,
                Location = new Point(66, 6),
                Size = new Size(134, 20),
                AutoEllipsis = true
            };

            var lblSub = new Label
            {
                Text = "—",
                ForeColor = Theme.Muted,
                BackColor = Color.Transparent,
                Font = _podiumMetaFont,
                Location = new Point(66, 27),
                Size = new Size(134, 18),
                AutoEllipsis = true
            };

            slot.Controls.Add(lblMedal);
            slot.Controls.Add(lblDetail);
            slot.Controls.Add(lblSub);
            _podiumLabels[i] = lblDetail;
            lblDetail.Tag = lblSub;
        }

        // Main Rankings Grid Card
        var gridCard = FormUi.AddRoundedCard(
            this,
            x: 28,
            y: 172,
            width: 684,
            height: 382,
            radius: 14,
            fill: Theme.CardSurface,
            border: Color.FromArgb(55, 0, 212, 255));

        _grid = FormUi.AddGrid(gridCard, 16, 16, 652, 350);
        _grid.CellFormatting += (_, e) => ApplyPodiumFormatting(_grid, e);

        // Action Buttons
        var btnClose = FormUi.AddButton(this, "BACK    [ESC]", 28, 568, 160, height: 42, primary: false);
        Theme.StyleButton(btnClose, Theme.Panel, Theme.Text, Theme.PurpleHover);
        btnClose.Font = _buttonFont;
        btnClose.Click += (_, _) => Close();
        CancelButton = btnClose;

        var btnRefresh = FormUi.AddButton(this, "↻ REFRESH", 198, 568, 130, height: 42, primary: true);
        Theme.StyleButton(btnRefresh, Theme.Cyan, Theme.Background, Theme.CyanHover);
        btnRefresh.Font = _buttonFont;
        btnRefresh.Click += (_, _) => LoadLeaderboard();

        _lblHint = FormUi.AddLabel(
            this,
            "Rankings update automatically after finished races.",
            344,
            580,
            9.5f,
            muted: true);
        _lblHint.Font = _italicSubFont;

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
            FormUi.Error("Could not load the leaderboard: " + ex.Message);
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
