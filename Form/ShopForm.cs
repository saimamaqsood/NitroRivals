using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using NitroRivals.Repositories;
using NitroRivals.Services;

namespace NitroRivals.Forms;

public class ShopForm : Form
{
    private readonly GarageRepository _repo = new();
    private readonly DataGridView _grid;
    private readonly Label _lblCoins;
    private readonly Label _lblHint;
    private readonly Button _btnBuy;

    public ShopForm()
    {
        FormUi.Setup(this, "Nitro Rivals - Shop", 940, 560);
        BackColor = Theme.Background;
        Theme.AddStripe(this);

        // Two-tone Header: » CAR SHOP «
        var chevL = FormUi.AddLabel(this, "»", 28, 20, 20f, true);
        chevL.ForeColor = Theme.Cyan;

        var h1 = FormUi.AddLabel(this, "CAR", 54, 20, 20f, true);
        h1.ForeColor = Theme.Cyan;

        var h2 = FormUi.AddLabel(this, "SHOP", 54 + h1.PreferredWidth + 4, 20, 20f, true);
        h2.ForeColor = Theme.Orange;

        var chevR = FormUi.AddLabel(this, "«", h2.Left + h2.PreferredWidth + 4, 20, 20f, true);
        chevR.ForeColor = Theme.Orange;

        // Coin Balance Card
        var coinCard = FormUi.AddRoundedCard(
            this,
            x: 726,
            y: 16,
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
            y: 74,
            width: 884,
            height: 364,
            radius: 14,
            fill: Theme.CardSurface,
            border: Color.FromArgb(45, 0, 212, 255));

        _grid = FormUi.AddGrid(gridCard, 16, 16, 852, 332);

        // Action Buttons
        _btnBuy = FormUi.AddButton(this, "BUY SELECTED CAR    [ENTER]", 28, 456, 240, height: 44);
        Theme.StyleButton(_btnBuy, Theme.Cyan, Theme.Background, Theme.CyanHover);
        _btnBuy.Font = new Font("Segoe UI", 10f, FontStyle.Bold);

        var btnClose = FormUi.AddButton(this, "BACK    [ESC]", 282, 456, 160, height: 44, primary: false);
        Theme.StyleButton(btnClose, Theme.Panel, Theme.Text, Theme.PurpleHover);
        btnClose.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);

        _lblHint = FormUi.AddLabel(
            this,
            "Select a car from the roster and press Enter or click Buy.",
            462,
            468,
            9.5f,
            muted: true);
        _lblHint.Font = new Font(_lblHint.Font, FontStyle.Italic);

        AcceptButton = _btnBuy;
        CancelButton = btnClose;

        _btnBuy.Click += (_, _) => Buy();
        btnClose.Click += (_, _) => Close();
        _grid.SelectionChanged += (_, _) => UpdateBuyAction();
        _grid.DataBindingComplete += (_, _) => UpdateBuyAction();
        Shown += (_, _) => UpdateBuyAction();

        LoadData();
    }

    private void LoadData()
    {
        int? selectedId = FormUi.SelectedRow(_grid)?.Field<int>("CarId");
        try
        {
            Session.Coins = _repo.GetCoins(Session.Id);
            _grid.DataSource = _repo.GetShopCars(Session.Id);
            FormUi.HideColumns(_grid, "CarId");
            FormUi.Header(_grid, "ModelName", "Car");
            FormUi.Header(_grid, "VehicleClass", "Class");
            FormUi.Header(_grid, "BaseSpeed", "Speed");
            FormUi.Header(_grid, "BaseHandling", "Handling");
            FormUi.Header(_grid, "BaseNitro", "Nitro");

            if (selectedId is int id)
            {
                foreach (DataGridViewRow item in _grid.Rows)
                {
                    if (item.DataBoundItem is not DataRowView car || car.Row.Field<int>("CarId") != id) continue;
                    _grid.CurrentCell = item.Cells["ModelName"];
                    break;
                }
            }
            _lblCoins.Text = $"Coins: {Session.Coins:N0}";
        }
        catch (Exception ex)
        {
            FormUi.Error("Could not load the shop: " + ex.Message);
        }
        UpdateBuyAction();
    }

    private void UpdateBuyAction()
    {
        DataRow? row = FormUi.SelectedRow(_grid);
        bool owned = row?.Field<bool>("Owned") == true;
        int price = row?.Field<int>("Price") ?? 0;
        _btnBuy.Enabled = row != null && !owned && Session.Coins >= price;
        _btnBuy.Text = owned ? "ALREADY OWNED"
            : row != null && Session.Coins < price ? "NOT ENOUGH COINS"
            : "BUY SELECTED CAR    [ENTER]";
        _lblHint.Text = owned ? "Equip or upgrade this car in the Garage."
            : row != null && Session.Coins < price ? $"You need {price - Session.Coins:N0} more coins."
            : "Select a car and press Enter to buy.";
    }

    private void Buy()
    {
        DataRow? row = FormUi.SelectedRow(_grid);
        if (row == null) { FormUi.Error("Select a car first."); return; }
        if (row.Field<bool>("Owned") || row.Field<int>("Price") > Session.Coins) return;

        try
        {
            int carId = row.Field<int>("CarId");
            _repo.BuyCar(Session.Id, carId);
            var equip = MessageBox.Show(this, $"You bought the {row["ModelName"]}. Equip it now?",
                "Car purchased", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (equip == DialogResult.Yes)
            {
                DataRow? purchased = _repo.GetGarage(Session.Id).AsEnumerable()
                    .FirstOrDefault(car => car.Field<int>("CarId") == carId);
                if (purchased == null)
                    FormUi.Error("The purchase succeeded. Open your Garage to equip the car.");
                else
                    _repo.EquipCar(Session.Id, purchased.Field<int>("PlayerCarId"));
            }
        }
        catch (Exception ex)
        {
            FormUi.Error(ex.Message);
        }
        LoadData();
    }
}
