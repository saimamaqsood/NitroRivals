using System.Data;
using System.Drawing.Drawing2D;
using NitroRivals.Models;
using NitroRivals.Repositories;
using NitroRivals.Services;

namespace NitroRivals.Forms;

public class GarageForm : Form
{
    private static readonly Color Background = Color.FromArgb(9, 14, 24);
    private static readonly Color Surface = Color.FromArgb(18, 27, 43);
    private static readonly Color Border = Color.FromArgb(43, 61, 86);
    private static readonly Color Muted = Color.FromArgb(163, 182, 207);
    private static readonly Color Cyan = Color.FromArgb(67, 216, 255);
    private static readonly Color Gold = Color.FromArgb(255, 204, 113);

    private readonly GarageRepository _repo = new();
    private readonly Bitmap _artwork;
    private readonly Label _wallet;
    private readonly Label _model;
    private readonly Label _vehicleClass;
    private readonly Label _status;
    private readonly Label _collection;
    private readonly Panel _stage;
    private readonly Panel _preview;
    private readonly Panel _workshop;
    private readonly FlowLayoutPanel _cards;
    private readonly Button _primary;
    private readonly Button _sell;
    private readonly UpgradeCard[] _upgrades;
    private GarageCar? _selected;
    private int _ownedCount;

    private sealed record GarageCar(int Id, Vehicle Vehicle, int Price, DataRow? Owned)
    {
        public bool IsEquipped => Owned?.Field<bool>("IsEquipped") == true;
    }

    public GarageForm()
    {
        FormUi.Setup(this, "Nitro Rivals - Garage", 1136, 654);
        MinimumSize = new Size(890, 656);
        BackColor = Background;
        _artwork = VehicleArtwork.Load("GarageVehicles");
        Disposed += (_, _) => _artwork.Dispose();

        BuildLabel(this, "GARAGE", 26, 17, 350, 42, 26, FontStyle.Bold);
        _wallet = BuildLabel(this, "", 0, 25, 164, 34, 12, FontStyle.Bold, Gold);
        _wallet.BackColor = Surface;
        _wallet.TextAlign = ContentAlignment.MiddleCenter;
        var back = GarageButton(this, "Back  [Esc]", 110);
        CancelButton = back;
        back.Click += (_, _) => Close();

        _stage = Card(this);
        _model = BuildLabel(_stage, "", 18, 8, 320, 36, 23, FontStyle.Bold);
        _vehicleClass = BuildLabel(_stage, "", 20, 45, 300, 20, 10, FontStyle.Bold, Cyan);
        _status = BuildLabel(_stage, "", 0, 20, 132, 31, 10, FontStyle.Bold);
        _status.TextAlign = ContentAlignment.MiddleCenter;

        _preview = new Panel { BackColor = Background };
        FormUi.EnableDoubleBuffer(_preview);
        _preview.Paint += (_, e) => DrawPreview(e.Graphics);
        _stage.Controls.Add(_preview);

        _primary = GarageButton(_stage, "", 185, primary: true);
        _primary.Click += (_, _) => MainAction();
        _sell = GarageButton(_stage, "Sell car", 116);
        _sell.Click += (_, _) => Sell();

        _workshop = Card(this);
        BuildLabel(_workshop, "PERFORMANCE", 17, 13, 290, 30, 15, FontStyle.Bold);
        _upgrades = new[]
        {
            new UpgradeCard("Engine", "EngineCost", "km/h", car => car.EngineLevel,
                car => car.EngineLevel++, car => car.TopSpeed * 3.6),
            new UpgradeCard("Tires", "TireCost", "km/h", car => car.TireLevel,
                car => car.TireLevel++, car => car.CalculateCornerSpeed(car.TopSpeed) * 3.6),
            new UpgradeCard("Nitro", "NitroCost", "s", car => car.NitroLevel,
                car => car.NitroLevel++, car => car.NitroSeconds)
        };
        foreach (var upgrade in _upgrades)
        {
            _workshop.Controls.Add(upgrade);
            upgrade.Upgrade += () => Upgrade(upgrade.Part);
        }

        BuildLabel(this, "CAR COLLECTION", 26, 0, 260, 28, 16, FontStyle.Bold).Name = "CollectionHeading";
        _collection = BuildLabel(this, "", 0, 0, 224, 28, 10, FontStyle.Regular, Muted);
        _collection.TextAlign = ContentAlignment.MiddleRight;
        _cards = new FlowLayoutPanel
        {
            BackColor = Background,
            AutoScroll = true,
            WrapContents = false,
            Padding = Padding.Empty,
            AccessibleName = "Car collection"
        };
        Controls.Add(_cards);
        Resize += (_, _) => Arrange(back);
        Arrange(back);
        LoadCars();
    }

    private void Arrange(Button back)
    {
        const int gutter = 26, gap = 18;
        int width = ClientSize.Width - 2 * gutter;
        int workshopWidth = Math.Clamp(width / 3, 303, 390);
        int top = 77;
        int stageHeight = ClientSize.Height - top - 201;
        int rowTop = top + stageHeight + 12;

        back.Location = new Point(ClientSize.Width - gutter - back.Width, 23);
        _wallet.Location = new Point(back.Left - _wallet.Width - 12, 25);
        _stage.SetBounds(gutter, top, width - workshopWidth - gap, stageHeight);
        _workshop.SetBounds(_stage.Right + gap, top, workshopWidth, stageHeight);
        _model.Width = Math.Max(120, _stage.Width - 165);
        _status.Left = _stage.Width - _status.Width - 15;
        _preview.SetBounds(1, 71, _stage.Width - 2, stageHeight - 131);
        _primary.Location = new Point(16, stageHeight - 49);
        _sell.Location = new Point(_primary.Right + 10, _primary.Top);

        int rowHeight = (stageHeight - 58) / _upgrades.Length;
        for (int i = 0; i < _upgrades.Length; i++)
            _upgrades[i].SetBounds(16, 49 + i * rowHeight, workshopWidth - 32, rowHeight - 8);

        Controls["CollectionHeading"]!.Top = rowTop;
        _collection.Location = new Point(ClientSize.Width - gutter - _collection.Width, rowTop + 1);
        _cards.SetBounds(gutter, rowTop + 34, width, ClientSize.Height - rowTop - 46);
        SizeCards();
    }

    private void SizeCards()
    {
        int cardWidth = Math.Max(149, (_cards.ClientSize.Width - 60) / 6);
        foreach (Control card in _cards.Controls)
            card.Width = cardWidth;
    }

    private void LoadCars(int? selectedId = null)
    {
        try
        {
            var owned = _repo.GetGarage(Session.Id).AsEnumerable().ToDictionary(car => car.Field<int>("CarId"));
            var catalog = _repo.GetShopCars(Session.Id).AsEnumerable();
            Session.Coins = _repo.GetCoins(Session.Id);

            var cars = catalog.Select(row =>
            {
                int id = row.Field<int>("CarId");
                owned.TryGetValue(id, out DataRow? ownedRow);
                return new GarageCar(id, VehicleFactory.FromRow(ownedRow ?? row), row.Field<int>("Price"), ownedRow);
            }).OrderByDescending(car => car.IsEquipped)
              .ThenByDescending(car => car.Owned != null)
              .ThenBy(car => car.Price)
              .ToList();
            _ownedCount = owned.Count;
            _wallet.Text = $"{Session.Coins:N0} coins";
            _collection.Text = $"{_ownedCount} of {cars.Count} owned";

            _cards.SuspendLayout();
            try
            {
                while (_cards.Controls.Count > 0) _cards.Controls[0].Dispose();
                foreach (var car in cars)
                {
                    var tile = new CarTile(car, _artwork);
                    tile.Click += (_, _) => SelectCar(car);
                    _cards.Controls.Add(tile);
                }
                SizeCards();
            }
            finally
            {
                _cards.ResumeLayout();
            }

            SelectCar(cars.Find(car => car.Id == selectedId) ?? cars.FirstOrDefault());
        }
        catch (Exception ex)
        {
            FormUi.Error("Could not load the garage: " + ex.Message);
        }
    }

    private void SelectCar(GarageCar? car)
    {
        _selected = car;
        _model.Text = car?.Vehicle.ModelName ?? "No cars available";
        _vehicleClass.Text = car?.Vehicle.VehicleClass.ToUpperInvariant() ?? string.Empty;

        bool equipped = car?.IsEquipped == true;
        bool owned = car?.Owned != null;
        _status.Text = equipped ? "EQUIPPED" : owned ? "OWNED" : car == null ? "" : "FOR SALE";
        _status.BackColor = equipped ? Color.FromArgb(22, 54, 56) : Surface;
        _status.ForeColor = equipped ? Color.FromArgb(146, 245, 199) : owned ? Muted : Gold;
        _primary.Text = car == null ? "Select a car"
            : equipped ? "Equipped"
            : owned ? "Equip car"
            : Session.Coins < car.Price ? $"{car.Price - Session.Coins:N0} more coins"
            : $"Buy + equip · {car.Price:N0} coins";
        _primary.Enabled = car != null && !equipped && (owned || Session.Coins >= car.Price);
        _sell.Visible = owned;
        _sell.Enabled = owned && _ownedCount > 1;
        _sell.Text = _ownedCount == 1 ? "Last car" : "Sell car";

        foreach (var upgrade in _upgrades) upgrade.ShowCar(car);
        foreach (CarTile tile in _cards.Controls)
        {
            tile.IsSelected = car != null && tile.Car.Id == car.Id;
            if (tile.IsSelected) _cards.ScrollControlIntoView(tile);
            tile.Invalidate();
        }
        _preview.Invalidate();
    }

    private void MainAction()
    {
        if (_selected is not { } car || !_primary.Enabled) return;
        if (car.Owned is { } owned)
        {
            Apply(car, () => _repo.EquipCar(Session.Id, owned.Field<int>("PlayerCarId")));
            return;
        }

        var confirm = MessageBox.Show(this, $"Buy and equip {car.Vehicle.ModelName} for {car.Price:N0} coins?",
            "Buy and equip", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (confirm == DialogResult.Yes)
            Apply(car, () =>
            {
                int bought = _repo.BuyCar(Session.Id, car.Id);
                _repo.EquipCar(Session.Id, bought);
            });
    }

    private void Upgrade(string part)
    {
        if (_selected is not { Owned: { } owned } car) return;
        Apply(car, () => _repo.UpgradeCar(Session.Id, owned.Field<int>("PlayerCarId"), part));
    }

    private void Sell()
    {
        if (_selected is not { Owned: { } owned } car || _ownedCount <= 1) return;
        var confirm = MessageBox.Show(this,
            $"Sell {car.Vehicle.ModelName} for {car.Price / 2:N0} coins?\nThis removes its upgrades.",
            "Sell car", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (confirm == DialogResult.Yes)
            Apply(car, () => _repo.SellCar(Session.Id, owned.Field<int>("PlayerCarId")));
    }

    private void Apply(GarageCar car, Action action)
    {
        try { action(); }
        catch (Exception ex) { FormUi.Error(ex.Message); }
        LoadCars(car.Id);
    }

    private void DrawPreview(Graphics g)
    {
        var rect = _preview.ClientRectangle;
        if (rect.Width <= 0 || rect.Height <= 0 || _selected == null) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var platform = new RectangleF(rect.Width * 0.13f, rect.Height * 0.72f,
            rect.Width * 0.74f, rect.Height * 0.24f);
        using var floor = new LinearGradientBrush(platform, Background, Color.FromArgb(19, 39, 61), 90f);
        using var rim = new Pen(Color.FromArgb(81, Cyan), 2);
        g.FillEllipse(floor, platform);
        g.DrawEllipse(rim, platform);
        DrawVehicle(g, _artwork, rect, _selected.Vehicle);
    }

    private static void DrawVehicle(Graphics g, Bitmap artwork, Rectangle frame, Vehicle car)
    {
        int tile = VehicleArtwork.Find(car);
        int cellWidth = artwork.Width / 2;
        int top = artwork.Height * (tile / 2) / 3;
        int bottom = artwork.Height * (tile / 2 + 1) / 3;
        var source = new Rectangle((tile % 2) * cellWidth, top, cellWidth, bottom - top);
        float scale = Math.Min((float)frame.Width / source.Width, (float)frame.Height / source.Height);
        int w = (int)(source.Width * scale), h = (int)(source.Height * scale);
        var destination = new Rectangle(frame.X + (frame.Width - w) / 2, frame.Y + (frame.Height - h) / 2, w, h);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.DrawImage(artwork, destination, source, GraphicsUnit.Pixel);
    }

    private static Panel Card(Control parent)
    {
        var panel = new Panel { BackColor = Surface };
        FormUi.EnableDoubleBuffer(panel);
        panel.Paint += (_, e) =>
        {
            using var pen = new Pen(Border);
            e.Graphics.DrawRectangle(pen, 0, 0, panel.Width - 1, panel.Height - 1);
        };
        parent.Controls.Add(panel);
        return panel;
    }

    private static Label BuildLabel(Control parent, string text, int x, int y, int width, int height,
        float size, FontStyle style, Color? color = null)
    {
        var label = new Label
        {
            Text = text, Bounds = new Rectangle(x, y, width, height),
            Font = new Font("Segoe UI", size, style), ForeColor = color ?? Color.White,
            BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        parent.Controls.Add(label);
        return label;
    }

    private static Button GarageButton(Control parent, string text, int width, bool primary = false)
    {
        var button = FormUi.AddButton(parent, text, 0, 0, width, 36, primary);
        Color normal = primary ? Cyan : Color.FromArgb(27, 39, 58);
        button.BackColor = normal;
        button.EnabledChanged += (_, _) =>
            button.BackColor = button.Enabled ? normal : Color.FromArgb(34, 47, 66);
        button.ForeColor = primary ? Background : Color.White;
        button.FlatAppearance.BorderSize = primary ? 0 : 1;
        button.FlatAppearance.BorderColor = Border;
        return button;
    }

    private sealed class UpgradeCard : Panel
    {
        private readonly string _costColumn;
        private readonly string _unit;
        private readonly Func<Vehicle, int> _level;
        private readonly Action<Vehicle> _increment;
        private readonly Func<Vehicle, double> _stat;
        private readonly Label _levels;
        private readonly Label _values;
        private readonly Button _buy;
        private int _ticks;
        private bool _owned;

        public string Part { get; }
        public event Action? Upgrade;

        public UpgradeCard(string name, string costColumn, string unit, Func<Vehicle, int> level,
            Action<Vehicle> increment, Func<Vehicle, double> stat)
        {
            Part = name == "Tires" ? "Tire" : name;
            _costColumn = costColumn;
            _unit = unit;
            _level = level;
            _increment = increment;
            _stat = stat;
            BackColor = Color.FromArgb(12, 20, 34);
            FormUi.EnableDoubleBuffer(this);
            BuildLabel(this, name, 11, 5, 98, 27, 12, FontStyle.Bold);
            _levels = BuildLabel(this, "", 0, 5, 90, 27, 9, FontStyle.Bold, Muted);
            _levels.TextAlign = ContentAlignment.MiddleRight;
            _values = BuildLabel(this, "", 11, 29, 140, 22, 9.5f, FontStyle.Regular, Cyan);
            _buy = GarageButton(this, "", 109, true);
            _buy.Height = 29;
            _buy.Click += (_, _) => Upgrade?.Invoke();
            Resize += (_, _) =>
            {
                _levels.Left = Width - _levels.Width - 11;
                _buy.Location = new Point(Width - _buy.Width - 10, Height - _buy.Height - 7);
                _values.Width = _buy.Left - 15;
            };
        }

        public void ShowCar(GarageCar? car)
        {
            _owned = car?.Owned != null;
            _ticks = car == null ? 0 : _level(car.Vehicle);
            _levels.Text = _owned ? $"Level {_ticks} / {Vehicle.MaxUpgradeLevel}" : "";
            _values.Text = car == null ? "—" : $"{_stat(car.Vehicle):F1} {_unit}";
            _buy.Enabled = false;
            _buy.Text = _owned ? "MAX LEVEL" : car == null ? "—" : "OWN CAR FIRST";
            if (car?.Owned is { } row && _ticks < Vehicle.MaxUpgradeLevel)
            {
                var next = car.Vehicle.Clone();
                _increment(next);
                _values.Text = $"{_stat(car.Vehicle):F1} → {_stat(next):F1} {_unit}";
                int cost = row.Field<int>(_costColumn);
                _buy.Enabled = Session.Coins >= cost;
                _buy.Text = $"{cost:N0} coins";
                _buy.AccessibleName = $"Upgrade {Part} for {cost:N0} coins";
            }
            else
            {
                _buy.AccessibleName = _buy.Text;
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using var edge = new Pen(Border);
            e.Graphics.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
            if (!_owned) return;
            int w = Math.Max(3, (_buy.Left - 20 - 4 * 3) / 5);
            using var lit = new SolidBrush(_ticks == Vehicle.MaxUpgradeLevel ? Gold : Cyan);
            using var unlit = new SolidBrush(Border);
            for (int i = 0; i < Vehicle.MaxUpgradeLevel; i++)
                e.Graphics.FillRectangle(i < _ticks ? lit : unlit, 11 + i * (w + 3), Height - 12, w, 4);
        }
    }

    private sealed class CarTile : Button
    {
        private static readonly Font NameFont = new("Segoe UI", 10, FontStyle.Bold);
        private static readonly Font StatusFont = new("Segoe UI", 8.5f, FontStyle.Bold);
        private readonly Bitmap _artwork;
        public GarageCar Car { get; }
        public bool IsSelected { get; set; }

        public CarTile(GarageCar car, Bitmap artwork)
        {
            Car = car;
            _artwork = artwork;
            Text = car.Vehicle.ModelName;
            AccessibleName = $"{Text}, {State}";
            Margin = new Padding(0, 0, 10, 0);
            Height = 124;
            Cursor = Cursors.Hand;
            UseVisualStyleBackColor = false;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }

        private string State => Car.IsEquipped ? "Equipped" : Car.Owned != null ? "Owned" : $"{Car.Price:N0} coins";

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(IsSelected ? Color.FromArgb(22, 39, 59) : Surface);
            var imageArea = new Rectangle(2, 2, Width - 4, 75);
            using var background = new SolidBrush(Background);
            g.FillRectangle(background, imageArea);
            DrawVehicle(g, _artwork, imageArea, Car.Vehicle);
            using var border = new Pen(IsSelected ? Cyan : Border, IsSelected ? 2f : 1f);
            g.DrawRectangle(border, 1, 1, Width - 3, Height - 3);

            TextRenderer.DrawText(g, Text, NameFont, new Rectangle(10, 80, Width - 19, 22), Color.White,
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
            Color accent = Car.IsEquipped ? Color.FromArgb(146, 245, 199) : Car.Owned != null ? Muted : Gold;
            TextRenderer.DrawText(g, State, StatusFont, new Rectangle(10, 103, Width - 19, 17), accent,
                TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, new Rectangle(4, 4, Width - 8, Height - 8), Cyan, Surface);
        }
    }
}
