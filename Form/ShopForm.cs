using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
<<<<<<< HEAD
using System.IO;
=======
using System.Drawing.Text;
>>>>>>> origin/main
using System.Linq;
using System.Windows.Forms;
using NitroRivals.Repositories;
using NitroRivals.Services;

namespace NitroRivals.Forms;

public class ShopForm : Form
{
    private readonly GarageRepository _repo = new();
<<<<<<< HEAD

=======
    private readonly Panel _card;
    private readonly DataGridView _grid;
>>>>>>> origin/main
    private readonly Label _lblCoins;
    private readonly Label _lblOwnedCount;
    private readonly Label _lblCarName;
    private readonly Label _lblCarClass;
    private readonly Label _lblStatus;
    private readonly PictureBox _picCar;
    private readonly Label _lblNoArt;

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

    private readonly Button _btnBuy;
    private readonly Button _btnClose;
<<<<<<< HEAD
    private readonly Label _lblHint;
    private readonly FlowLayoutPanel _strip;

    private DataTable? _carsTable;
    private int? _selectedCarId;
    private readonly Dictionary<int, Panel> _tiles = new();
    private readonly Dictionary<int, int> _carIndices = new();

    private static Bitmap[]? _garageSprites;

    public ShopForm()
    {
        FormUi.Setup(this, "Nitro Rivals - Shop", 1180, 700);
        MinimumSize = new Size(1020, 640);
=======

    public ShopForm()
    {
        FormUi.Setup(this, "Nitro Rivals - Shop", 980, 610);
>>>>>>> origin/main
        BackColor = Theme.Background;
        DoubleBuffered = true;
        Theme.AddStripe(this);

<<<<<<< HEAD
        // Top Header (dealership Orange + Cyan identity)
        var chevL = FormUi.AddLabel(this, "»", 28, 20, 20f, true);
        chevL.ForeColor = Theme.Cyan;

        var h1 = FormUi.AddLabel(this, "CAR", 54, 20, 20f, true);
        h1.ForeColor = Theme.Cyan;

        var h2 = FormUi.AddLabel(this, "SHOP", 54 + h1.PreferredWidth + 4, 20, 20f, true);
        h2.ForeColor = Theme.Orange;

        var chevR = FormUi.AddLabel(this, "«", h2.Left + h2.PreferredWidth + 4, 20, 20f, true);
        chevR.ForeColor = Theme.Orange;

        _btnClose = FormUi.AddButton(this, "BACK  [ESC]", Width - 168, 16, 140, 42, primary: false);
        Theme.StyleButton(_btnClose, Theme.Panel, Theme.Text, Theme.PurpleHover);
        _btnClose.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        _btnClose.Anchor = AnchorStyles.Top | AnchorStyles.Right;

        var coinCard = FormUi.AddRoundedCard(
            this,
            x: Width - 352,
            y: 16,
            width: 172,
            height: 42,
            radius: 10,
            fill: Theme.CardSurface,
            border: Color.FromArgb(110, Theme.Orange));
        coinCard.Anchor = AnchorStyles.Top | AnchorStyles.Right;
=======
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
>>>>>>> origin/main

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

<<<<<<< HEAD
        // Bottom Car Catalog Strip
        var bottomCard = FormUi.AddRoundedCard(
            this,
            x: 28,
            y: Height - 216,
            width: Width - 56,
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

        // Center Showcase (Left) + Specs/Buy (Right)
        int topAreaHeight = bottomCard.Top - 92;

        var previewCard = FormUi.AddRoundedCard(
            this,
            x: 28,
            y: 76,
            width: (int)((Width - 72) * 0.60),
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
        previewCard.Controls.Add(_picCar);

        _lblNoArt = new Label
        {
            Text = "No preview image in Assets/GarageVehicles.png",
            ForeColor = Theme.Muted,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 10f, FontStyle.Italic),
            AutoSize = true,
            Visible = false
        };
        previewCard.Controls.Add(_lblNoArt);

        int specLeft = previewCard.Right + 16;
        var specCard = FormUi.AddRoundedCard(
            this,
            x: specLeft,
            y: 76,
            width: Width - specLeft - 28,
            height: topAreaHeight,
            radius: 14,
            fill: Theme.CardSurface,
            border: Color.FromArgb(65, Theme.Orange));
        specCard.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

        var lblPerf = FormUi.AddLabel(specCard, "PERFORMANCE", 22, 20, 12f, true);
        lblPerf.ForeColor = Theme.Text;

        _priceBox = new Panel
        {
            Location = new Point(22, 58),
            Size = new Size(specCard.Width - 44, 72),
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
            Location = new Point(14, 30),
            AutoSize = true
        };
        _priceBox.Controls.Add(lblPriceTag);
        _priceBox.Controls.Add(_lblPrice);
        specCard.Controls.Add(_priceBox);

        AddStatBar(specCard, "Speed", 152, Theme.Orange, out _lblSpeedVal, out _trackSpeed, out _fillSpeed);
        AddStatBar(specCard, "Handling", 218, Theme.Cyan, out _lblHandlingVal, out _trackHandling, out _fillHandling);
        AddStatBar(specCard, "Nitro", 284, Theme.Orange, out _lblNitroVal, out _trackNitro, out _fillNitro);

        _btnBuy = FormUi.AddButton(specCard, "BUY SELECTED CAR  [ENTER]", 22, 354, specCard.Width - 44, 46);
        Theme.StyleButton(_btnBuy, Theme.Orange, Theme.Background, Color.FromArgb(251, 146, 60));
        _btnBuy.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        _btnBuy.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

        _lblHint = new Label
        {
            Text = "Select a car from the dealership catalog below.",
            ForeColor = Theme.Muted,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Italic),
            Location = new Point(22, 412),
            Size = new Size(specCard.Width - 44, 44),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        specCard.Controls.Add(_lblHint);

        // Layout sync on resize
        Resize += (_, _) =>
        {
            _btnClose.Location = new Point(Width - _btnClose.Width - 28, 16);
            coinCard.Location = new Point(_btnClose.Left - coinCard.Width - 12, 16);

            bottomCard.Location = new Point(28, Height - 216);
            bottomCard.Size = new Size(Width - 56, 188);
            _lblOwnedCount.Location = new Point(bottomCard.Width - _lblOwnedCount.Width - 18, 14);
            _strip.Size = new Size(bottomCard.Width - 32, 136);

            int h = Math.Max(340, bottomCard.Top - 92);
            int leftW = (int)((Width - 72) * 0.60);

            previewCard.Location = new Point(28, 76);
            previewCard.Size = new Size(leftW, h);
            _lblStatus.Location = new Point(previewCard.Width - _lblStatus.Width - 24, 24);
            _picCar.Size = new Size(Math.Max(80, previewCard.Width - 48), Math.Max(80, previewCard.Height - 120));
            CenterNoArtLabel();

            int rightX = previewCard.Right + 16;
            specCard.Location = new Point(rightX, 76);
            specCard.Size = new Size(Math.Max(260, Width - rightX - 28), h);

            int innerW = Math.Max(180, specCard.Width - 44);
            _priceBox.Width = innerW;
            _btnBuy.Width = innerW;
            _lblHint.Width = innerW;
            LayoutStat(_trackSpeed, _lblSpeedVal, innerW);
            LayoutStat(_trackHandling, _lblHandlingVal, innerW);
            LayoutStat(_trackNitro, _lblNitroVal, innerW);
        };
=======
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
>>>>>>> origin/main

        AcceptButton = _btnBuy;
        CancelButton = _btnClose;

        _btnBuy.Click += (_, _) => Buy();
        _btnClose.Click += (_, _) => Close();
<<<<<<< HEAD
=======
        _grid.SelectionChanged += (_, _) => UpdateBuyAction();
        _grid.DataBindingComplete += (_, _) => UpdateBuyAction();
        Shown += (_, _) => UpdateBuyAction();
>>>>>>> origin/main

        _card.Paint += OnCardPaint;
        Load += (_, _) => CenterCard();
        Resize += (_, _) => { CenterCard(); Invalidate(); };
        CenterCard();

        LoadData();
    }

<<<<<<< HEAD
    private void CenterNoArtLabel()
    {
        _lblNoArt.Location = new Point(
            _picCar.Left + Math.Max(0, (_picCar.Width - _lblNoArt.Width) / 2),
            _picCar.Top + Math.Max(0, (_picCar.Height - _lblNoArt.Height) / 2));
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
            BackColor = Theme.Panel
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
=======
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
>>>>>>> origin/main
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

            BuildCollectionStrip();

            DataRow? target = null;
            if (_selectedCarId is int id)
                target = _carsTable.AsEnumerable().FirstOrDefault(r => r.Field<int>("CarId") == id);
            target ??= _carsTable.AsEnumerable().FirstOrDefault(r => !r.Field<bool>("Owned"))
                     ?? _carsTable.AsEnumerable().FirstOrDefault();

            SelectRow(target);
        }
        catch (Exception ex)
        {
            ThemedDialog.Show(this, "SHOP ERROR", "Could not load the shop: " + ex.Message, Theme.Orange, "OK");
        }
    }

    private void BuildCollectionStrip()
    {
        _strip.SuspendLayout();
        _strip.Controls.Clear();
        _tiles.Clear();
        _carIndices.Clear();

        if (_carsTable == null)
        {
            _strip.ResumeLayout();
            return;
        }

        for (int i = 0; i < _carsTable.Rows.Count; i++)
        {
            DataRow row = _carsTable.Rows[i];
            int carId = row.Field<int>("CarId");
            string name = row["ModelName"]?.ToString() ?? "Car";
            string cls = row["VehicleClass"]?.ToString() ?? "";
            int price = row.Field<int>("Price");
            bool owned = row.Field<bool>("Owned");

            _carIndices[carId] = i;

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
                BackColor = Color.Transparent,
                Image = LoadCarArt(name, i)
            };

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
            _btnBuy.Enabled = false;
            return;
        }

        int carId = row.Field<int>("CarId");
        _selectedCarId = carId;
        int idx = _carIndices.TryGetValue(carId, out int foundIdx) ? foundIdx : -1;

        string name = row["ModelName"]?.ToString() ?? "Car";
        string cls = row["VehicleClass"]?.ToString() ?? "";
        int speed = Convert.ToInt32(row["BaseSpeed"]);
        int handling = Convert.ToInt32(row["BaseHandling"]);
        int nitro = Convert.ToInt32(row["BaseNitro"]);
        int price = row.Field<int>("Price");
        bool owned = row.Field<bool>("Owned");

        _lblCarName.Text = name;
        _lblCarClass.Text = cls.ToUpperInvariant();

        _priceBox.BackColor = owned ? Color.FromArgb(18, 34, 48) : Color.FromArgb(34, 24, 18);
        _lblPrice.Text = owned ? "IN GARAGE" : $"{price:N0} coins";
        _lblPrice.ForeColor = owned ? Theme.Cyan : Theme.Orange;

        _lblStatus.Text = owned ? "IN GARAGE" : "FOR SALE";
        _lblStatus.BackColor = owned ? Color.FromArgb(24, 52, 74) : Color.FromArgb(92, 45, 12);
        _lblStatus.ForeColor = owned ? Theme.Cyan : Theme.Orange;

        var art = LoadCarArt(name, idx);
        _picCar.Image = art;
        _lblNoArt.Visible = art == null;
        CenterNoArtLabel();

        SetBar(_lblSpeedVal, _trackSpeed, _fillSpeed, speed, 240);
        SetBar(_lblHandlingVal, _trackHandling, _fillHandling, handling, 150);
        SetBar(_lblNitroVal, _trackNitro, _fillNitro, nitro, 200);

        bool canAfford = Session.Coins >= price;
        _btnBuy.Enabled = !owned && canAfford;

        if (owned)
        {
            _btnBuy.Text = "ALREADY OWNED";
            _btnBuy.BackColor = Color.FromArgb(30, 41, 59);
            _btnBuy.ForeColor = Color.FromArgb(203, 213, 225);
        }
        else if (!canAfford)
        {
            _btnBuy.Text = $"NEED {(price - Session.Coins):N0} MORE COINS";
            _btnBuy.BackColor = Color.FromArgb(68, 44, 52);
            _btnBuy.ForeColor = Theme.Text;
        }
        else
        {
            _btnBuy.Text = $"BUY FOR {price:N0} COINS  [ENTER]";
            _btnBuy.BackColor = Theme.Orange;
            _btnBuy.ForeColor = Theme.Background;
        }

        bool allOwned = _carsTable is { Rows.Count: > 0 } &&
                        _carsTable.AsEnumerable().All(r => r.Field<bool>("Owned"));

        _lblHint.Text = allOwned
            ? "All cars are owned. Manage, equip, or upgrade them in the Garage."
            : owned
                ? "Already in your Garage. Switch to Garage to equip or tune it."
                : !canAfford
                    ? $"Need {price - Session.Coins:N0} more coins to unlock this car."
                    : "Press Enter or click Buy to unlock this car for your Garage.";

        foreach (var kv in _tiles)
            kv.Value.Invalidate();
    }

    private static void SetBar(Label lbl, Panel track, Panel fill, int value, int max)
    {
        lbl.Text = value.ToString();
        double ratio = Math.Clamp((double)value / Math.Max(1, max), 0.05, 1.0);
        fill.Width = Math.Max(8, (int)(track.Width * ratio));
    }

    private void Buy()
    {
<<<<<<< HEAD
        if (_selectedCarId is not int carId || _carsTable == null)
        {
            FormUi.Error("Select a car first.");
            return;
        }

        DataRow? row = _carsTable.AsEnumerable().FirstOrDefault(r => r.Field<int>("CarId") == carId);
        if (row == null) return;
=======
        DataRow? row = FormUi.SelectedRow(_grid);
        if (row == null)
        {
            ThemedDialog.Show(this, "SELECT CAR", "Select a car first.", Theme.Orange, "OK");
            return;
        }
>>>>>>> origin/main
        if (row.Field<bool>("Owned") || row.Field<int>("Price") > Session.Coins) return;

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
<<<<<<< HEAD

    private static Image? LoadCarArt(string carName, int index = -1)
    {
        string[] paths =
        {
            Path.Combine(AppContext.BaseDirectory, "Assets", "GarageVehicles.png"),
            Path.Combine(Directory.GetCurrentDirectory(), "Assets", "GarageVehicles.png"),
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Assets", "GarageVehicles.png")
        };

        string? sheetPath = paths.Select(Path.GetFullPath).FirstOrDefault(File.Exists);
        if (sheetPath == null)
            return null;

        if (_garageSprites == null)
        {
            byte[] bytes = File.ReadAllBytes(sheetPath);
            using var ms = new MemoryStream(bytes);
            using var sheet = new Bitmap(ms);

            const int cols = 2;
            const int rows = 3;
            int cellW = Math.Max(1, sheet.Width / cols);
            int cellH = Math.Max(1, sheet.Height / rows);

            _garageSprites = new Bitmap[cols * rows];
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int x = c * cellW;
                    int y = r * cellH;
                    int w = (c == cols - 1) ? Math.Max(1, sheet.Width - x) : cellW;
                    int h = (r == rows - 1) ? Math.Max(1, sheet.Height - y) : cellH;

                    int padX = (int)(w * 0.06);
                    int padY = (int)(h * 0.08);
                    var rect = new Rectangle(
                        x + padX,
                        y + padY,
                        Math.Max(1, w - padX * 2),
                        Math.Max(1, h - padY * 2));

                    using var cropped = sheet.Clone(rect, sheet.PixelFormat);
                    _garageSprites[r * cols + c] = new Bitmap(cropped);
                }
            }
        }

        string lower = carName.ToLowerInvariant();
        int cellIndex = lower switch
        {
            var n when n.Contains("street") => 0,
            var n when n.Contains("turbo") => 1,
            var n when n.Contains("iron") => 2,
            var n when n.Contains("rally") => 3,
            var n when n.Contains("vortex") => 4,
            var n when n.Contains("apex") => 5,
            _ => Math.Clamp(index, 0, _garageSprites.Length - 1)
        };

        return _garageSprites[Math.Clamp(cellIndex, 0, _garageSprites.Length - 1)];
    }
=======
>>>>>>> origin/main
}