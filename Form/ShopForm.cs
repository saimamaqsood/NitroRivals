using System;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using NitroRivals.Repositories;
using NitroRivals.Services;

namespace NitroRivals.Forms;

public class ShopForm : Form
{
    private readonly GarageRepository _repo = new();
    private readonly Panel _card;
    private readonly DataGridView _grid;
    private readonly Label _lblCoins;
    private readonly Label _lblHint;
    private readonly Button _btnBuy;
    private readonly Button _btnClose;

    public ShopForm()
    {
        FormUi.Setup(this, "Nitro Rivals - Shop", 980, 610);
        BackColor = Theme.Background;
        DoubleBuffered = true;
        Theme.AddStripe(this);

        _card = new Panel
        {
            Size = new Size(924, 544),
            BackColor = Color.Transparent
        };
        FormUi.EnableDoubleBuffer(_card);
        Controls.Add(_card);

        // Coin Balance Card (top-right inside HUD card)
        var coinCard = FormUi.AddRoundedCard(
            _card,
            x: 708,
            y: 20,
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
            y: 82,
            width: 868,
            height: 360,
            radius: 12,
            fill: Theme.FieldFill,
            border: Theme.FieldBorder);

        _grid = FormUi.AddGrid(gridCard, 12, 12, 844, 336);
        StyleGrid(_grid);

        // Action Buttons
        _btnBuy = FormUi.AddButton(_card, "BUY SELECTED CAR    [ENTER]", 28, 458, 275, height: 46);
        Theme.StyleGradientButton(
            _btnBuy,
            Theme.Cyan,
            Theme.TealGlow,
            Theme.Background,
            radius: 10,
            showChevron: true);
        _btnBuy.Font = new Font("Segoe UI Bold", 10f);

        _btnClose = FormUi.AddButton(_card, "BACK    [ESC]", 319, 458, 165, height: 46, primary: false);
        Theme.StyleButton(_btnClose, Theme.FieldFill, Theme.Text, Theme.PurpleHover);
        _btnClose.Font = new Font("Segoe UI Semibold", 9.5f);

        _lblHint = FormUi.AddLabel(
            _card,
            "Select a car from the roster and press Enter or click Buy.",
            502,
            471,
            9.5f,
            muted: true);
        _lblHint.Font = new Font("Segoe UI", 9.5f, FontStyle.Italic);

        AcceptButton = _btnBuy;
        CancelButton = _btnClose;

        _btnBuy.Click += (_, _) => Buy();
        _btnClose.Click += (_, _) => Close();
        _grid.SelectionChanged += (_, _) => UpdateBuyAction();
        _grid.DataBindingComplete += (_, _) => UpdateBuyAction();
        Shown += (_, _) => UpdateBuyAction();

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
        const string part1 = "» CAR ";
        const string part2 = "SHOP «";

        Size s1 = TextRenderer.MeasureText(g, part1, font, Size.Empty, TextFormatFlags.NoPadding);
        Size s2 = TextRenderer.MeasureText(g, part2, font, Size.Empty, TextFormatFlags.NoPadding);

        var r1 = new Rectangle(28, 20, s1.Width + 8, s1.Height + 4);
        var r2 = new Rectangle(28 + s1.Width - 4, 20, s2.Width + 8, s2.Height + 4);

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
            ThemedDialog.Show(this, "SHOP ERROR", "Could not load the shop: " + ex.Message, Theme.Orange, "OK");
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
            : row != null ? $"BUY FOR {price:N0} COINS    [ENTER]" : "BUY SELECTED CAR";
        bool allOwned = _grid.DataSource is DataTable { Rows.Count: > 0 } cars &&
            cars.AsEnumerable().All(car => car.Field<bool>("Owned"));
        _lblHint.Text = allOwned ? "All cars are owned. Equip or upgrade them in the Garage."
            : owned ? "Equip or upgrade this car in the Garage."
            : row != null && Session.Coins < price ? $"You need {price - Session.Coins:N0} more coins."
            : "Select a car and press Enter to buy.";
    }

    private void Buy()
    {
        DataRow? row = FormUi.SelectedRow(_grid);
        if (row == null)
        {
            ThemedDialog.Show(this, "SELECT CAR", "Select a car first.", Theme.Orange, "OK");
            return;
        }
        if (row.Field<bool>("Owned") || row.Field<int>("Price") > Session.Coins) return;

        try
        {
            int carId = row.Field<int>("CarId");
            int purchasedCar = _repo.BuyCar(Session.Id, carId);
            var equip = MessageBox.Show(this, $"You bought the {row["ModelName"]}. Equip it now?",
                "Car purchased", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (equip == DialogResult.Yes)
                _repo.EquipCar(Session.Id, purchasedCar);
        }
        catch (Exception ex)
        {
            ThemedDialog.Show(this, "PURCHASE ERROR", ex.Message, Theme.Orange, "OK");
        }
        LoadData();
    }
}