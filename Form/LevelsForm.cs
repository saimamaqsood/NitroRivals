using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using NitroRivals.Models;
using NitroRivals.Repositories;
using NitroRivals.Services;

namespace NitroRivals.Forms;

public class LevelsForm : Form
{
    private readonly RaceRepository _repo = new();
    private readonly DataGridView _grid;
    private readonly Label _lblCoins;

    public LevelsForm()
    {
        FormUi.Setup(this, "Nitro Rivals - Levels", 940, 570);
        BackColor = Theme.Background;
        Theme.AddStripe(this);

        // Two-tone Header: » CAREER LEVELS «
        var chevL = FormUi.AddLabel(this, "»", 28, 20, 20f, true);
        chevL.ForeColor = Theme.Cyan;

        var h1 = FormUi.AddLabel(this, "CAREER", 54, 20, 20f, true);
        h1.ForeColor = Theme.Cyan;

        var h2 = FormUi.AddLabel(this, "LEVELS", 54 + h1.PreferredWidth + 4, 20, 20f, true);
        h2.ForeColor = Theme.Orange;

        var chevR = FormUi.AddLabel(this, "«", h2.Left + h2.PreferredWidth + 4, 20, 20f, true);
        chevR.ForeColor = Theme.Orange;

        var sub = FormUi.AddLabel(this, "One route, ten environments. Finish in the top 3 to unlock the next level.", 30, 58, 9.5f, muted: true);
        sub.Font = new Font(sub.Font, FontStyle.Italic);

        // Driver Coin Pill
        var coinCard = FormUi.AddRoundedCard(
            this,
            x: 726,
            y: 22,
            width: 186,
            height: 44,
            radius: 11,
            fill: Theme.CardSurface,
            border: Color.FromArgb(95, 163, 255, 18));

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
            this,
            x: 28,
            y: 86,
            width: 884,
            height: 356,
            radius: 14,
            fill: Theme.CardSurface,
            border: Color.FromArgb(45, 0, 212, 255));

        _grid = FormUi.AddGrid(gridCard, 16, 16, 852, 324);

        // Action Buttons
        var btnRace = FormUi.AddButton(this, "RACE SELECTED LEVEL    [ENTER]", 28, 460, 260, height: 44);
        Theme.StyleButton(btnRace, Theme.Cyan, Theme.Background, Theme.CyanHover);
        btnRace.Font = new Font("Segoe UI", 10f, FontStyle.Bold);

        var btnClose = FormUi.AddButton(this, "BACK    [ESC]", 302, 460, 160, height: 44, primary: false);
        Theme.StyleButton(btnClose, Theme.Panel, Theme.Text, Theme.PurpleHover);
        btnClose.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);

        var lblHint = FormUi.AddLabel(
            this,
            "Tip: Double-click an unlocked level row to launch.",
            482,
            472,
            9.5f,
            muted: true);
        lblHint.Font = new Font(lblHint.Font, FontStyle.Italic);

        AcceptButton = btnRace;
        CancelButton = btnClose;

        btnRace.Click += (_, _) => RaceSelected();
        _grid.CellDoubleClick += (_, _) => RaceSelected();
        btnClose.Click += (_, _) => Close();

        LoadData();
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
            FormUi.Error("Could not load levels: " + ex.Message);
        }
    }

    private void RaceSelected()
    {
        DataRow? row = FormUi.SelectedRow(_grid);
        if (row == null) { FormUi.Error("Select a level first."); return; }
        if (!(bool)row["IsUnlocked"]) { FormUi.Error("This level is locked."); return; }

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
