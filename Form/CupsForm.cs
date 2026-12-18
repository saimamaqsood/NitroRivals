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
    private readonly Label _lblHint;
    private readonly Button _btnEnter;
    private readonly Button _btnRace;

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
            "Reach a cup's points target to win its prize. Higher cups unlock with rank points.",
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
        _btnEnter = FormUi.AddButton(this, "ENTER CUP", 28, 460, 175, height: 44);
        Theme.StyleButton(_btnEnter, Theme.Cyan, Theme.Background, Theme.CyanHover);
        _btnEnter.Font = new Font("Segoe UI", 10f, FontStyle.Bold);

        _btnRace = FormUi.AddButton(this, "RACE NEXT ROUND    [ENTER]", 217, 460, 245, height: 44);
        Theme.StyleButton(_btnRace, Theme.Lime, Theme.Background, ControlPaint.Light(Theme.Lime));
        _btnRace.Font = new Font("Segoe UI", 10f, FontStyle.Bold);

        var btnClose = FormUi.AddButton(this, "BACK    [ESC]", 476, 460, 160, height: 44, primary: false);
        Theme.StyleButton(btnClose, Theme.Panel, Theme.Text, Theme.PurpleHover);
        btnClose.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);

        _lblHint = FormUi.AddLabel(
            this,
            "Double-click an entered cup to race its next round.",
            28,
            518,
            9f,
            muted: true);
        _lblHint.Font = new Font(_lblHint.Font, FontStyle.Italic);

        AcceptButton = _btnRace;
        CancelButton = btnClose;

        _btnEnter.Click += (_, _) => EnterSelected();
        _btnRace.Click += (_, _) => RaceNextRound();
        _grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && _btnRace.Enabled) RaceNextRound();
        };
        _grid.SelectionChanged += (_, _) => UpdateActions();
        _grid.DataBindingComplete += (_, _) => UpdateActions();
        Shown += (_, _) => UpdateActions();
        btnClose.Click += (_, _) => Close();

        LoadData();
    }

    private void LoadData()
    {
        int? selectedId = FormUi.SelectedRow(_grid)?.Field<int>("CupId");
        try
        {
            _grid.DataSource = _repo.GetCups(Session.Id);
            FormUi.HideColumns(_grid, "CupId", "EntryId", "CurrentRound", "LegacyPoints");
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
            FormUi.Error("Could not load cups: " + ex.Message);
        }
        UpdateActions();
    }

    private void UpdateActions()
    {
        DataRow? row = FormUi.SelectedRow(_grid);
        string? status = row?.Field<string>("Status");
        _btnEnter.Enabled = status == "Open";
        _btnRace.Enabled = row != null && !row.IsNull("EntryId") &&
            row.Field<int>("CurrentRound") <= row.Field<int>("TotalRaces");
        int oldPoints = row?.Field<int>("LegacyPoints") ?? 0;
        _lblHint.Text = status switch
        {
            "Locked" => $"Reach tier {row!.Field<int>("TierLevel")} to enter this cup.",
            "Open" => "Enter this cup to unlock round 1.",
            "Champion" or "Finished" => "All rounds in this cup are complete.",
            _ when oldPoints > 0 => $"{oldPoints} points from the previous cup format. This run starts at 0.",
            _ when _btnRace.Enabled => "Double-click the selected cup to race its next round.",
            _ => "Select a cup to see its status."
        };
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

            if (round > total)
            {
                FormUi.Info("This cup is already complete.");
                return;
            }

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
                HurdleCount = Math.Max(4, (int)(length / 180) + round - 1),
                AiDifficulty = difficulty,
                LevelNumber = difficulty,
                CupEntryId = entryId,
                RoundNumber = round
            };

            RaceForm.Launch(this, request);
        }
        catch (Exception ex)
        {
            FormUi.Error(ex.Message);
        }
        LoadData();
    }
}
