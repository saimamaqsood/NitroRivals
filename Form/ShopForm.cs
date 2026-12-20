using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using NitroRivals.Models;
using NitroRivals.Repositories;
using NitroRivals.Services;

namespace NitroRivals.Forms;

public class ShopForm : Form
{
    private enum StockFilter { All, Available, Owned }

    private readonly GarageRepository _repo = new();
    private readonly Bitmap _artwork;

    private readonly Label _lblCoins;
    private readonly Label _lblOwnedCount;
    private readonly Label _lblCarName;
    private readonly Label _lblCarClass;
    private readonly Label _lblStatus;
    private readonly PictureBox _picCar;
    private readonly Label _empty;

    private readonly Panel _priceBox;
    private readonly Label _lblPrice;
    private readonly Label _lblSpeedVal;
    private readonly Label _lblHandlingVal;
    private readonly Label _lblNitroVal;
    private readonly Panel _trackSpeed;
    private readonly Panel _trackHandling;
    private readonly Panel _trackNitro;
    private readonly Panel _fillSpeed;
    private readonly Panel _fillHandling;
    private readonly Panel _fillNitro;

    private readonly Button _btnAction;
    private readonly Button _btnClose;
    private readonly Label _lblHint;
    private readonly FlowLayoutPanel _strip;
    private readonly Button[] _filters;
    private StockFilter _filter;
    private Vehicle? _previewCar;

    private DataTable? _carsTable;
    private int? _selectedCarId;
    private readonly Dictionary<int, Panel> _tiles = new();

    public ShopForm()
    {
        FormUi.Setup(this, "Nitro Rivals - Shop", 1180, 700);
        MinimumSize = new Size(1020, 688);
        BackColor = Theme.Background;
        _artwork = VehicleArtwork.Load("GarageVehicles");
        Disposed += (_, _) => _artwork.Dispose();
        DoubleBuffered = true;
        Theme.AddStripe(this);

        // Top Header (dealership Orange + Cyan identity)
        var chevL = FormUi.AddLabel(this, "»", 28, 20, 20f, true);
        chevL.ForeColor = Theme.Cyan;

        var h1 = FormUi.AddLabel(this, "CAR", 54, 20, 20f, true);
        h1.ForeColor = Theme.Cyan;

        var h2 = FormUi.AddLabel(this, "SHOP", 54 + h1.PreferredWidth + 4, 20, 20f, true);
        h2.ForeColor = Theme.Orange;

        var chevR = FormUi.AddLabel(this, "«", h2.Left + h2.PreferredWidth + 4, 20, 20f, true);
        chevR.ForeColor = Theme.Orange;

        _btnClose = FormUi.AddButton(this, "BACK  [ESC]", ClientSize.Width - 168, 16, 140, 42, primary: false);
        Theme.StyleButton(_btnClose, Theme.Panel, Theme.Text, Theme.PurpleHover);
        _btnClose.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        _btnClose.Anchor = AnchorStyles.Top | AnchorStyles.Right;

        var coinCard = FormUi.AddRoundedCard(
            this,
            x: ClientSize.Width - 352,
            y: 16,
            width: 172,
            height: 42,
            radius: 10,
            fill: Theme.CardSurface,
            border: Color.FromArgb(110, Theme.Orange));
        coinCard.Anchor = AnchorStyles.Top | AnchorStyles.Right;

        _lblCoins = new Label
        {
            Text = "0 coins",
            ForeColor = Theme.Lime,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter
        };
        coinCard.Controls.Add(_lblCoins);

        // Bottom Car Catalog Strip
        var bottomCard = FormUi.AddRoundedCard(
            this,
            x: 28,
            y: ClientSize.Height - 216,
            width: ClientSize.Width - 56,
            height: 188,
            radius: 14,
            fill: Theme.CardSurface,
            border: Color.FromArgb(65, Theme.Orange));
        bottomCard.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;

        var lblCatalog = FormUi.AddLabel(bottomCard, "DEALERSHIP CATALOG", 18, 12, 10.5f, true);
        lblCatalog.ForeColor = Theme.Orange;

        _lblOwnedCount = new Label
        {
            Text = "0 of 0 owned",
            ForeColor = Theme.Muted,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 9.5f),
            AutoSize = true,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(bottomCard.Width - 130, 14)
        };
        bottomCard.Controls.Add(_lblOwnedCount);

        _strip = new FlowLayoutPanel
        {
            Location = new Point(16, 40),
            Size = new Size(bottomCard.Width - 32, 136),
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoScroll = true,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 4, 0, 0),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
        };
        bottomCard.Controls.Add(_strip);
        _empty = FormUi.AddLabel(bottomCard, "", 24, 78, 11f, muted: true);
        _filters = new[]
        {
            FormUi.AddButton(bottomCard, "All cars", 202, 6, 82, 31, primary: false),
            FormUi.AddButton(bottomCard, "Available", 292, 6, 92, 31, primary: false),
            FormUi.AddButton(bottomCard, "Owned", 392, 6, 82, 31, primary: false)
        };
        for (int i = 0; i < _filters.Length; i++)
        {
            var filter = (StockFilter)i;
            _filters[i].Click += (_, _) =>
            {
                _filter = filter;
                ShowCatalogue();
            };
        }

        // Center Showcase (Left) + Specs/Buy (Right)
        int topAreaHeight = bottomCard.Top - 92;

        var previewCard = FormUi.AddRoundedCard(
            this,
            x: 28,
            y: 76,
            width: (int)((ClientSize.Width - 72) * 0.60),
            height: topAreaHeight,
            radius: 14,
            fill: Theme.CardSurface,
            border: Color.FromArgb(45, 0, 212, 255));
        previewCard.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;

        _lblCarName = FormUi.AddLabel(previewCard, "Select a Car", 24, 20, 20f, true);
        _lblCarName.ForeColor = Theme.Text;

        _lblCarClass = FormUi.AddLabel(previewCard, "CLASS", 26, 56, 9.5f, true);
        _lblCarClass.ForeColor = Theme.Cyan;

        _lblStatus = new Label
        {
            Text = "FOR SALE",
            ForeColor = Theme.Orange,
            BackColor = Color.FromArgb(92, 45, 12),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Size = new Size(124, 30),
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(previewCard.Width - 148, 24),
            Anchor = AnchorStyles.Top | AnchorStyles.Right
        };
        previewCard.Controls.Add(_lblStatus);

        _picCar = new PictureBox
        {
            Location = new Point(24, 96),
            Size = new Size(previewCard.Width - 48, previewCard.Height - 120),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.Transparent,
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
        };
        _picCar.Paint += (_, e) =>
        {
            if (_previewCar != null)
                VehicleArtwork.DrawFront(e.Graphics, _artwork, _picCar.ClientRectangle, _previewCar);
        };
        previewCard.Controls.Add(_picCar);

        int specLeft = previewCard.Right + 16;
        var specCard = FormUi.AddRoundedCard(
            this,
            x: specLeft,
            y: 76,
            width: ClientSize.Width - specLeft - 28,
            height: topAreaHeight,
            radius: 14,
            fill: Theme.CardSurface,
            border: Color.FromArgb(65, Theme.Orange));
        specCard.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

        var lblPerf = FormUi.AddLabel(specCard, "PERFORMANCE", 22, 20, 12f, true);
        lblPerf.ForeColor = Theme.Text;

        _priceBox = new Panel
        {
            Location = new Point(22, 49),
            Size = new Size(specCard.Width - 44, 62),
            BackColor = Color.FromArgb(34, 24, 18),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        var lblPriceTag = new Label
        {
            Text = "STICKER PRICE",
            ForeColor = Theme.Orange,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            Location = new Point(14, 10),
            AutoSize = true
        };
        _lblPrice = new Label
        {
            Text = "0 coins",
            ForeColor = Theme.Orange,
            Font = new Font("Segoe UI", 17f, FontStyle.Bold),
            Location = new Point(14, 25),
            AutoSize = true
        };
        _priceBox.Controls.Add(lblPriceTag);
        _priceBox.Controls.Add(_lblPrice);
        specCard.Controls.Add(_priceBox);

        AddStatBar(specCard, "Top speed", 121, Theme.Orange, out _lblSpeedVal, out _trackSpeed, out _fillSpeed);
        AddStatBar(specCard, "Corner speed", 165, Theme.Cyan, out _lblHandlingVal, out _trackHandling, out _fillHandling);
        AddStatBar(specCard, "Nitro duration", 209, Theme.Orange, out _lblNitroVal, out _trackNitro, out _fillNitro);

        _btnAction = FormUi.AddButton(specCard, "BUY SELECTED CAR  [ENTER]", 22, specCard.Height - 87, specCard.Width - 44, 43);
        Theme.StyleButton(_btnAction, Theme.Orange, Theme.Background, Color.FromArgb(251, 146, 60));
        _btnAction.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        _btnAction.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

        _lblHint = new Label
        {
            Text = "Select a car from the dealership catalog below.",
            ForeColor = Theme.Muted,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Italic),
            Location = new Point(22, specCard.Height - 36),
            Size = new Size(specCard.Width - 44, 28),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
        };
        specCard.Controls.Add(_lblHint);

        // Layout sync on resize
        Resize += (_, _) =>
        {
            _btnClose.Location = new Point(ClientSize.Width - _btnClose.Width - 28, 16);
            coinCard.Location = new Point(_btnClose.Left - coinCard.Width - 12, 16);

            bottomCard.Location = new Point(28, ClientSize.Height - 216);
            bottomCard.Size = new Size(ClientSize.Width - 56, 188);
            _lblOwnedCount.Location = new Point(bottomCard.Width - _lblOwnedCount.Width - 18, 14);
            _strip.Size = new Size(bottomCard.Width - 32, 136);

            int h = Math.Max(340, bottomCard.Top - 92);
            int leftW = (int)((ClientSize.Width - 72) * 0.60);

            previewCard.Location = new Point(28, 76);
            previewCard.Size = new Size(leftW, h);
            _lblStatus.Location = new Point(previewCard.Width - _lblStatus.Width - 24, 24);
            _picCar.Size = new Size(Math.Max(80, previewCard.Width - 48), Math.Max(80, previewCard.Height - 120));

            int rightX = previewCard.Right + 16;
            specCard.Location = new Point(rightX, 76);
            specCard.Size = new Size(Math.Max(260, ClientSize.Width - rightX - 28), h);

            int innerW = Math.Max(180, specCard.Width - 44);
            _priceBox.Width = innerW;
            _btnAction.Width = innerW;
            _lblHint.Width = innerW;
            LayoutStat(_trackSpeed, _lblSpeedVal, innerW);
            LayoutStat(_trackHandling, _lblHandlingVal, innerW);
            LayoutStat(_trackNitro, _lblNitroVal, innerW);
            if (_previewCar != null) UpdateStats(_previewCar);
        };

        AcceptButton = _btnAction;
        CancelButton = _btnClose;

        _btnAction.Click += (_, _) => OpenGarageOrBuy();
        _btnClose.Click += (_, _) => Close();

        LoadData();
    }

    private void AddStatBar(Panel parent, string label, int top, Color barColor, out Label valLbl, out Panel track, out Panel fill)
    {
        var lbl = FormUi.AddLabel(parent, label, 22, top, 10f, true);
        lbl.ForeColor = Theme.Text;

        valLbl = new Label
        {
            Text = "0",
            ForeColor = barColor,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(parent.Width - 60, top)
        };
        parent.Controls.Add(valLbl);

        track = new Panel
        {
            Location = new Point(22, top + 26),
            Size = new Size(parent.Width - 44, 10),
            BackColor = Theme.Panel,
            Tag = lbl
        };
        fill = new Panel
        {
            Location = new Point(0, 0),
            Size = new Size(0, 10),
            BackColor = barColor
        };
        track.Controls.Add(fill);
        parent.Controls.Add(track);
    }

    private static void LayoutStat(Panel track, Label valLbl, int width)
    {
        track.Width = width;
        valLbl.Location = new Point(track.Right - valLbl.Width, track.Top - 26);
        if (track.Tag is Label title) title.Top = valLbl.Top;
    }

    private void ShowPrice(bool available)
    {
        _priceBox.Visible = available;
        int top = available ? 147 : 82;
        _trackSpeed.Top = top;
        _trackHandling.Top = top + 44;
        _trackNitro.Top = top + 88;
        LayoutStat(_trackSpeed, _lblSpeedVal, _trackSpeed.Width);
        LayoutStat(_trackHandling, _lblHandlingVal, _trackHandling.Width);
        LayoutStat(_trackNitro, _lblNitroVal, _trackNitro.Width);
    }

    private void LoadData()
    {
        try
        {
            Session.Coins = _repo.GetCoins(Session.Id);
            DataTable raw = _repo.GetShopCars(Session.Id);

            // Show unowned cars first, then sorted by price
            raw.DefaultView.Sort = "Owned ASC, Price ASC, CarId ASC";
            _carsTable = raw.DefaultView.ToTable();

            _lblCoins.Text = $"{Session.Coins:N0} coins";

            int total = _carsTable.Rows.Count;
            int owned = _carsTable.AsEnumerable().Count(r => r.Field<bool>("Owned"));
            _lblOwnedCount.Text = $"{owned} of {total} owned";

            ShowCatalogue();
        }
        catch (Exception ex)
        {
            ThemedDialog.Show(this, "SHOP ERROR", "Could not load the shop: " + ex.Message, Theme.Orange, "OK");
        }
    }

    private void ShowCatalogue()
    {
        var visible = (_carsTable?.AsEnumerable() ?? Enumerable.Empty<DataRow>()).Where(row => _filter switch
        {
            StockFilter.Available => !row.Field<bool>("Owned"),
            StockFilter.Owned => row.Field<bool>("Owned"),
            _ => true
        }).ToArray();
        for (int i = 0; i < _filters.Length; i++)
        {
            bool active = i == (int)_filter;
            _filters[i].BackColor = active ? Theme.Orange : Theme.Panel;
            _filters[i].ForeColor = active ? Theme.Background : Theme.Text;
        }
        _empty.Text = _filter == StockFilter.Available ? "All catalogue cars are in your Garage."
            : _filter == StockFilter.Owned ? "Your owned cars will appear here." : "No cars available.";
        _empty.Visible = visible.Length == 0;
        _strip.Visible = visible.Length > 0;
        BuildCollectionStrip(visible);
        SelectRow(visible.FirstOrDefault(row => row.Field<int>("CarId") == _selectedCarId) ?? visible.FirstOrDefault());
    }

    private void BuildCollectionStrip(IEnumerable<DataRow> visible)
    {
        _strip.SuspendLayout();
        while (_strip.Controls.Count > 0) _strip.Controls[0].Dispose();
        _tiles.Clear();

        foreach (DataRow row in visible)
        {
            int carId = row.Field<int>("CarId");
            Vehicle car = VehicleFactory.FromRow(row);
            string name = car.ModelName;
            string cls = car.VehicleClass;
            int price = row.Field<int>("Price");
            bool owned = row.Field<bool>("Owned");

            var tile = new Panel
            {
                Size = new Size(172, 118),
                Margin = new Padding(0, 2, 10, 2),
                BackColor = Theme.Panel,
                Cursor = Cursors.Hand,
                Tag = row
            };

            var pic = new PictureBox
            {
                Location = new Point(8, 8),
                Size = new Size(156, 64),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent
            };
            pic.Paint += (_, e) => VehicleArtwork.DrawFront(e.Graphics, _artwork, pic.ClientRectangle, car);

            var lblName = new Label
            {
                Text = name,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Location = new Point(10, 76),
                Size = new Size(152, 20)
            };

            var lblSub = new Label
            {
                Text = owned ? $"In Garage · {cls}" : $"{price:N0} coins",
                ForeColor = owned ? Theme.Cyan : Theme.Orange,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Location = new Point(10, 96),
                Size = new Size(152, 18)
            };

            tile.Paint += (_, e) =>
            {
                bool active = _selectedCarId == carId;
                Color borderCol = active ? Theme.Orange : Color.FromArgb(65, 148, 163, 184);
                using var pen = new Pen(borderCol, active ? 2.5f : 1f);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.DrawRectangle(pen, 1, 1, tile.Width - 2, tile.Height - 2);
            };

            EventHandler onClick = (_, _) => SelectRow(row);
            tile.Click += onClick;
            pic.Click += onClick;
            lblName.Click += onClick;
            lblSub.Click += onClick;

            tile.Controls.Add(pic);
            tile.Controls.Add(lblName);
            tile.Controls.Add(lblSub);

            _tiles[carId] = tile;
            _strip.Controls.Add(tile);
        }

        _strip.ResumeLayout();
    }

    private void SelectRow(DataRow? row)
    {
        if (row == null)
        {
            _selectedCarId = null;
            _previewCar = null;
            _picCar.Invalidate();
            _lblCarName.Text = "Browse cars";
            _lblCarClass.Text = "";
            _lblStatus.Visible = false;
            ShowPrice(false);
            _lblHint.Text = "";
            _btnAction.Text = "SELECT A CAR";
            _btnAction.Enabled = false;
            SetBar(_lblSpeedVal, _trackSpeed, _fillSpeed, 0, 300, "km/h");
            SetBar(_lblHandlingVal, _trackHandling, _fillHandling, 0, 280, "km/h");
            SetBar(_lblNitroVal, _trackNitro, _fillNitro, 0, 20, "s");
            return;
        }

        int carId = row.Field<int>("CarId");
        _selectedCarId = carId;
        Vehicle car = VehicleFactory.FromRow(row);
        int price = row.Field<int>("Price");
        bool owned = row.Field<bool>("Owned");

        _lblCarName.Text = car.ModelName;
        _lblCarClass.Text = car.VehicleClass.ToUpperInvariant();
        _lblStatus.Visible = true;

        ShowPrice(!owned);
        _lblPrice.Text = $"{price:N0} coins";

        _lblStatus.Text = owned ? "IN GARAGE" : "FOR SALE";
        _lblStatus.BackColor = owned ? Color.FromArgb(24, 52, 74) : Color.FromArgb(92, 45, 12);
        _lblStatus.ForeColor = owned ? Theme.Cyan : Theme.Orange;

        _previewCar = car;
        _picCar.Invalidate();
        UpdateStats(car);

        bool canAfford = Session.Coins >= price;
        _btnAction.Enabled = owned || canAfford;

        if (owned)
        {
            _btnAction.Text = "OPEN GARAGE  [ENTER]";
            _btnAction.BackColor = Theme.Cyan;
            _btnAction.ForeColor = Theme.Background;
            _btnAction.FlatAppearance.MouseOverBackColor = Theme.CyanHover;
        }
        else if (!canAfford)
        {
            _btnAction.Text = $"NEED {(price - Session.Coins):N0} MORE COINS";
            _btnAction.BackColor = Color.FromArgb(68, 44, 52);
            _btnAction.ForeColor = Theme.Text;
        }
        else
        {
            _btnAction.Text = $"BUY FOR {price:N0} COINS  [ENTER]";
            _btnAction.BackColor = Theme.Orange;
            _btnAction.ForeColor = Theme.Background;
            _btnAction.FlatAppearance.MouseOverBackColor = Color.FromArgb(251, 146, 60);
        }

        _lblHint.Text = owned ? "Opens this car in the Garage for equipping or upgrades."
            : !canAfford ? $"Need {price - Session.Coins:N0} more coins to unlock this car."
            : $"Balance after purchase: {Session.Coins - price:N0} coins.";

        foreach (var kv in _tiles)
            kv.Value.Invalidate();
        if (_tiles.TryGetValue(carId, out var tile)) _strip.ScrollControlIntoView(tile);
    }

    private void UpdateStats(Vehicle car)
    {
        SetBar(_lblSpeedVal, _trackSpeed, _fillSpeed, car.TopSpeed * 3.6, 300, "km/h");
        SetBar(_lblHandlingVal, _trackHandling, _fillHandling, car.CalculateCornerSpeed(car.TopSpeed) * 3.6, 280, "km/h");
        SetBar(_lblNitroVal, _trackNitro, _fillNitro, car.NitroSeconds, 20, "s");
    }

    private static void SetBar(Label lbl, Panel track, Panel fill, double value, int max, string unit)
    {
        lbl.Text = value == 0 ? "—" : $"{value:F1} {unit}";
        fill.Width = (int)(track.Width * Math.Clamp(value / max, 0, 1));
        LayoutStat(track, lbl, track.Width);
    }

    private void OpenGarageOrBuy()
    {
        if (_selectedCarId is not int carId || _carsTable == null)
        {
            FormUi.Error("Select a car first.");
            return;
        }

        DataRow? row = _carsTable.AsEnumerable().FirstOrDefault(r => r.Field<int>("CarId") == carId);
        if (row == null) return;
        if (row.Field<bool>("Owned"))
        {
            using var garage = new GarageForm(carId) { StartPosition = FormStartPosition.CenterParent };
            garage.ShowDialog(this);
            LoadData();
            return;
        }
        if (row.Field<int>("Price") > Session.Coins) return;
        var confirm = MessageBox.Show(this, $"Buy {row["ModelName"]} for {row.Field<int>("Price"):N0} coins?",
            "Buy car", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (confirm != DialogResult.Yes) return;

        try
        {
            int purchasedCar = _repo.BuyCar(Session.Id, carId);
            var equip = MessageBox.Show(
                this,
                $"You bought the {row["ModelName"]}. Equip it now?",
                "Car purchased",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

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
