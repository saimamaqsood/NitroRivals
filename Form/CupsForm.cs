using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using NitroRivals.Models;
using NitroRivals.Repositories;
using NitroRivals.Services;

namespace NitroRivals.Forms;

public class CupsForm : Form
{
    private readonly CupRepository _repo = new();
    private readonly GarageRepository _garage = new();
    private readonly DataGridView _grid;
    private readonly Label _lblCoins;

    public CupsForm()
    {
        FormUi.Setup(this, "Nitro Rivals - Championship Cups", 940, 585);
        BackColor = Theme.Background;
        Theme.AddStripe(this);

        // Two-tone Header: » CHAMPIONSHIP CUPS «
        var chevL = FormUi.AddLabel(this, "»", 28, 20, 20f, true);
        chevL.ForeColor = Theme.Cyan;

        var h1 = FormUi.AddLabel(this, "CHAMPIONSHIP", 54, 20, 20f, true);
        h1.ForeColor = Theme.Cyan;

        var h2 = FormUi.AddLabel(this, "CUPS", 54 + h1.PreferredWidth + 4, 20, 20f, true);
        h2.ForeColor = Theme.Orange;

        var chevR = FormUi.AddLabel(this, "«", h2.Left + h2.PreferredWidth + 4, 20, 20f, true);
        chevR.ForeColor = Theme.Orange;

        var sub = FormUi.AddLabel(
            this,
            "Pay the entry fee, race every round, win prize coins. Higher tiers unlock after a podium.",
            30,
            58,
            9.5f,
            muted: true);
        sub.Font = new Font(sub.Font, FontStyle.Italic);

        // Coin Balance Card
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
            Text = "🪙 Coins: 0",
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
        var btnEnter = FormUi.AddButton(this, "ENTER CUP", 28, 460, 175, height: 44);
        Theme.StyleButton(btnEnter, Theme.Cyan, Theme.Background, Theme.CyanHover);
        btnEnter.Font = new Font("Segoe UI", 10f, FontStyle.Bold);

        var btnRace = FormUi.AddButton(this, "RACE NEXT ROUND    [ENTER]", 217, 460, 245, height: 44);
        Theme.StyleButton(btnRace, Theme.Lime, Theme.Background, ControlPaint.Light(Theme.Lime));
        btnRace.Font = new Font("Segoe UI", 10f, FontStyle.Bold);

        var btnClose = FormUi.AddButton(this, "BACK    [ESC]", 476, 460, 160, height: 44, primary: false);
        Theme.StyleButton(btnClose, Theme.Panel, Theme.Text, Theme.PurpleHover);
        btnClose.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);

        var lblHint = FormUi.AddLabel(
            this,
            "Double-click an entered cup to race its next round.",
            650,
            472,
            9f,
            muted: true);
        lblHint.Font = new Font(lblHint.Font, FontStyle.Italic);

        AcceptButton = btnRace;
        CancelButton = btnClose;

        btnEnter.Click += (_, _) => EnterSelected();
        btnRace.Click += (_, _) => RaceNextRound();
        _grid.CellDoubleClick += (_, _) => RaceNextRound();
        btnClose.Click += (_, _) => Close();

        LoadData();
    }

    private void LoadData()
    {
        try
        {
            _grid.DataSource = _repo.GetCups(Session.Id);
            FormUi.HideColumns(_grid, "CupId", "EntryId", "CurrentRound");
            FormUi.Header(_grid, "CupName", "Cup");
            FormUi.Header(_grid, "TierLevel", "Tier");
            FormUi.Header(_grid, "EntryFee", "Entry fee");
            FormUi.Header(_grid, "PrizePool", "Prize pool");
            FormUi.Header(_grid, "AiDifficulty", "AI");
            FormUi.Header(_grid, "TotalRaces", "Rounds");
            FormUi.Header(_grid, "TotalPoints", "Points");

            Session.Coins = _garage.GetCoins(Session.Id);
            _lblCoins.Text = $"🪙 Coins: {Session.Coins:N0}";
        }
        catch (Exception ex)
        {
            FormUi.Error("Could not load cups: " + ex.Message);
        }
    }

    private void EnterSelected()
    {
        DataRow? row = FormUi.SelectedRow(_grid);
        if (row == null) { FormUi.Error("Select a cup first."); return; }

        try
        {
            _repo.EnterCup(Session.Id, (int)row["CupId"]);
            FormUi.Info("You are in! Press \"Race next round\" to start round 1.");
        }
        catch (Exception ex)
        {
            FormUi.Error(ex.Message);
        }
        LoadData();
    }

    private void RaceNextRound()
    {
        DataRow? row = FormUi.SelectedRow(_grid);
        if (row == null) { FormUi.Error("Select a cup first."); return; }
        if (row["EntryId"] == DBNull.Value) { FormUi.Error("Enter this cup first."); return; }

        int entryId = (int)row["EntryId"];
        try
        {
            DataRow info = _repo.GetCupEntry(entryId, Session.Id);
            int round = (int)info["CurrentRound"];
            int total = (int)info["TotalRaces"];

            if (round <= total)
            {
                double length = Convert.ToDouble(info["LengthMeters"]);
                int difficulty = (int)info["AiDifficulty"];

                var request = new RaceRequest
                {
                    Mode = RaceModes.Cup,
                    Title = $"{info["CupName"]} - round {round} of {total}",
                    TrackId = (int)info["TrackId"],
                    TrackName = (string)info["TrackName"],
                    LengthMeters = length,
                    CornerCount = (int)info["CornerCount"],
                    HurdleCount = Math.Max(2, (int)(length / 500)),
                    AiDifficulty = difficulty,
                    LevelNumber = difficulty,
                    CupEntryId = entryId,
                    RoundNumber = round
                };

                try { Scene3D.IsCup = true; if (RaceForm.Launch(this, request) == null) { LoadData(); return; } }
                finally { Scene3D.IsCup = false; }
                info = _repo.GetCupEntry(entryId, Session.Id);
                round = (int)info["CurrentRound"];
            }

            if (round > total)
                FinishCup(entryId);
        }
        catch (Exception ex)
        {
            FormUi.Error(ex.Message);
        }
        LoadData();
    }

    private void FinishCup(int entryId)
    {
        DataRow result = _repo.FinishCup(entryId, Session.Id);
        int rank = (int)result["FinalRank"];
        int prize = (int)result["PrizeCoins"];

        FormUi.Info(
            $"Cup finished!\n\nPoints: {result["TotalPoints"]} / {result["MaxPoints"]}\n" +
            $"Final rank: {rank}\nPrize: {prize} coins" +
            (rank <= 3 ? "\n\nPodium! The next tier is now unlocked." : ""));
    }
}
