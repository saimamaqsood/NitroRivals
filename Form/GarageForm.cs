using System.Data;
using System.Drawing.Drawing2D;
using NitroRivals.Models;
using NitroRivals.Repositories;
using NitroRivals.Services;

namespace NitroRivals.Forms;

public class GarageForm : Form
{
    private readonly Panel _pnlCarPreview;
    private readonly Panel _pnlStats;
    private Color _previewColor = Color.FromArgb(25, 95, 235);
    private readonly GarageRepository _repo = new();
    private readonly DataGridView _grid;
    private readonly Label _lblCoins;
    private readonly Label _lblInfo;
    private readonly Button _btnEquip, _btnEngine, _btnTire, _btnNitro, _btnSell;

    // Animation: one timer drives the stat bars, car bobbing and nitro flames.
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 30 };
    private int _tick;
    private Vehicle? _car;   // car currently selected in the grid (used by the preview painter)

    private static readonly Color Accent = Color.FromArgb(0, 210, 255);
    private static readonly Color Gold   = Color.FromArgb(255, 200, 40);

    /// <summary>One animated stat bar (Engine / Tires / Nitro).</summary>
    private sealed class StatBar
    {
        public string Label = "";
        public string Unit = "";
        public int Level;
        public double Current, Next;
        public double Shown;                       // animated fill (0..1)
        public double Target => Level / (double)Vehicle.MaxUpgradeLevel;
        public double Ghost => Math.Min(1.0, (Level + 1) / (double)Vehicle.MaxUpgradeLevel);
        public bool IsMax => Level >= Vehicle.MaxUpgradeLevel;
    }

    private readonly StatBar[] _bars = { new(), new(), new() };

    public GarageForm()
    {
        FormUi.Setup(this, "Nitro Rivals - Garage", 900, 600);

        FormUi.AddLabel(this, "GARAGE", 20, 15, 20f, true);
        _lblCoins = FormUi.AddLabel(this, "Coins: 0", 720, 24, 13f, true);

        _grid = FormUi.AddGrid(this, 20, 70, 860, 220);
        _lblInfo = FormUi.AddLabel(this, "", 20, 300, 10.5f);

        // Stat bars panel (replaces the old text block)
        _pnlStats = new Panel
        {
            Location = new Point(20, 345),
            Size = new Size(480, 115),
            BackColor = Color.Transparent
        };
        EnableDoubleBuffer(_pnlStats);
        _pnlStats.Paint += (s, e) => DrawStats(e.Graphics, _pnlStats.ClientRectangle);
        Controls.Add(_pnlStats);

        _pnlCarPreview = new Panel
        {
            Location = new Point(520, 305),
            Size = new Size(360, 145),
            BackColor = Color.FromArgb(24, 28, 36),
            BorderStyle = BorderStyle.FixedSingle
        };
        EnableDoubleBuffer(_pnlCarPreview);
        _pnlCarPreview.Paint += (s, e) => DrawCarPreview(e.Graphics, _pnlCarPreview.ClientRectangle);
        Controls.Add(_pnlCarPreview);

        const int actionHeight = 54;
        _btnEquip  = FormUi.AddButton(this, "Equip car", 20, 470, 150, height: actionHeight);
        _btnEngine = FormUi.AddButton(this, "Upgrade Engine", 185, 470, 170, height: actionHeight);
        _btnTire   = FormUi.AddButton(this, "Upgrade Tires", 370, 470, 170, height: actionHeight);
        _btnNitro  = FormUi.AddButton(this, "Upgrade Nitro", 555, 470, 170, height: actionHeight);
        _btnSell   = FormUi.AddButton(this, "Sell car", 740, 470, 140, height: actionHeight, primary: false);
        var btnClose = FormUi.AddButton(this, "Back", 20, 540, 150, primary: false);

        foreach (var upgrade in new[] { _btnEngine, _btnTire, _btnNitro })
            upgrade.UseCompatibleTextRendering = true;

        // Equipped column is shown as a text badge instead of a checkbox.
        _grid.CellFormatting += Grid_CellFormatting;

        _grid.SelectionChanged += (_, _) => UpdatePreview();
        _grid.DataBindingComplete += (_, _) => UpdatePreview();
        Shown += (_, _) => UpdatePreview();
        _btnEquip.Click  += (s, e) => Act(r => _repo.EquipCar(Session.Id, (int)r["PlayerCarId"]));
        _btnEngine.Click += (s, e) => Act(r => _repo.UpgradeCar(Session.Id, (int)r["PlayerCarId"], "Engine"));
        _btnTire.Click   += (s, e) => Act(r => _repo.UpgradeCar(Session.Id, (int)r["PlayerCarId"], "Tire"));
        _btnNitro.Click  += (s, e) => Act(r => _repo.UpgradeCar(Session.Id, (int)r["PlayerCarId"], "Nitro"));
        _btnSell.Click   += (s, e) => Sell();
        btnClose.Click   += (s, e) => Close();

        _timer.Tick += (s, e) => OnTick();
        _timer.Start();
        FormClosed += (s, e) => { _timer.Stop(); _timer.Dispose(); };

        LoadData();
    }

    private static void EnableDoubleBuffer(Panel p)
    {
        typeof(Panel).InvokeMember("DoubleBuffered",
            System.Reflection.BindingFlags.SetProperty | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
            null, p, new object[] { true });
    }

    private void OnTick()
    {
        _tick++;
        foreach (var b in _bars)
            b.Shown += (b.Target - b.Shown) * 0.18;   // ease towards the real level
        _pnlStats.Invalidate();
        _pnlCarPreview.Invalidate();
    }

    private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0) return;
        if (_grid.Rows[e.RowIndex].DataBoundItem is not DataRowView drv) return;

        bool equipped = drv.Row.Table.Columns.Contains("IsEquipped")
                        && drv["IsEquipped"] != DBNull.Value
                        && Convert.ToBoolean(drv["IsEquipped"]);

        if (_grid.Columns[e.ColumnIndex].Name == "Status")
        {
            e.Value = equipped ? "✔ EQUIPPED" : "";
            e.FormattingApplied = true;
        }
        if (equipped && e.CellStyle is { } style)
            style.ForeColor = Color.FromArgb(80, 220, 130);
    }

    private void LoadData()
    {
        int? selectedId = FormUi.SelectedRow(_grid)?.Field<int>("PlayerCarId");
        try
        {
            DataTable cars = _repo.GetGarage(Session.Id);
            cars.DefaultView.Sort = "IsEquipped DESC, ModelName ASC";
            Session.Coins = _repo.GetCoins(Session.Id);
            _grid.DataSource = cars;
            FormUi.HideColumns(_grid, "PlayerId", "PlayerCarId", "CarId", "Price", "BaseSpeed", "BaseHandling",
                "BaseNitro", "EngineCost", "TireCost", "NitroCost", "IsEquipped");
            FormUi.Header(_grid, "ModelName", "Car");
            FormUi.Header(_grid, "VehicleClass", "Class");
            FormUi.Header(_grid, "EngineLevel", "Engine");
            FormUi.Header(_grid, "TireLevel", "Tires");
            FormUi.Header(_grid, "NitroLevel", "Nitro");

            if (!_grid.Columns.Contains("Status"))
                _grid.Columns.Add("Status", "Equipped");

            if (selectedId is int id)
            {
                foreach (DataGridViewRow item in _grid.Rows)
                {
                    if (item.DataBoundItem is not DataRowView car || car.Row.Field<int>("PlayerCarId") != id)
                        continue;
                    _grid.CurrentCell = item.Cells["ModelName"];
                    break;
                }
            }
            _lblCoins.Text = $"Coins: {Session.Coins:N0}";
        }
        catch (Exception ex)
        {
            FormUi.Error("Could not load your garage: " + ex.Message);
        }
        UpdatePreview();
    }

    private void Act(Action<DataRow> action)
    {
        DataRow? row = FormUi.SelectedRow(_grid);
        if (row == null) { FormUi.Error("Select a car first."); return; }

        try { action(row); }
        catch (Exception ex) { FormUi.Error(ex.Message); }
        LoadData();
    }

    private void Sell()
    {
        DataRow? row = FormUi.SelectedRow(_grid);
        if (row == null) { FormUi.Error("Select a car first."); return; }

        if (!CanSellCar)
        {
            FormUi.Error("You can't sell your last car.");
            return;
        }

        int refund = Convert.ToInt32(row["Price"]) / 2;
        var answer = MessageBox.Show(
            $"Sell the {row["ModelName"]} for {refund} coins?\nIts upgrades are lost.",
            "Nitro Rivals", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes) return;

        Act(r => _repo.SellCar(Session.Id, (int)r["PlayerCarId"]));
    }

    private bool CanSellCar => _grid.DataSource is DataTable { Rows.Count: > 1 };

    /// <summary>Refreshes buttons, info text and stat bars for the selected car.</summary>
    private void UpdatePreview()
    {
        DataRow? row = FormUi.SelectedRow(_grid);
        bool equipped = row?.Field<bool>("IsEquipped") == true;
        _btnEquip.Text = equipped ? "Equipped" : "Equip car";
        _btnEquip.Enabled = row != null && !equipped;
        _btnSell.Enabled = row != null && CanSellCar;

        if (row == null)
        {
            _car = null;
            _lblInfo.Text = "";
            _previewColor = Color.FromArgb(25, 95, 235);
            _btnEngine.Enabled = _btnTire.Enabled = _btnNitro.Enabled = false;
            foreach (var b in _bars) { b.Level = 0; b.Shown = 0; }
            _pnlStats.Invalidate();
            _pnlCarPreview.Invalidate();
            return;
        }

        Vehicle car = VehicleFactory.FromRow(row);
        _car = car;
        _previewColor = GetCarColor(car);

        _lblInfo.Text = CanSellCar ? car.ToString() : $"{car}   (your last car can't be sold)";

        FillBar(_bars[0], "Engine (top speed)", "km/h", car, c => c.EngineLevel, c => c.EngineLevel++,
            c => c.TopSpeed * 3.6);
        FillBar(_bars[1], "Tires (corner speed)", "km/h", car, c => c.TireLevel, c => c.TireLevel++,
            c => c.CalculateCornerSpeed(c.TopSpeed) * 3.6);
        FillBar(_bars[2], "Nitro (duration)", "s", car, c => c.NitroLevel, c => c.NitroLevel++,
            c => c.NitroSeconds);

        SetUpgradeButton(_btnEngine, "Engine", _bars[0], row, "EngineCost");
        SetUpgradeButton(_btnTire,   "Tires",  _bars[1], row, "TireCost");
        SetUpgradeButton(_btnNitro,  "Nitro",  _bars[2], row, "NitroCost");

        _pnlStats.Invalidate();
        _pnlCarPreview.Invalidate();
    }

    /// <summary>Button text shows the cost; disabled at MAX level or when coins are short.</summary>
    private static void SetUpgradeButton(Button btn, string name, StatBar stat, DataRow row, string costColumn)
    {
        if (stat.IsMax)
        {
            btn.Text = $"{name} MAX";
            btn.Enabled = false;
            return;
        }

        int cost = row[costColumn] == DBNull.Value ? 0 : Convert.ToInt32(row[costColumn]);
        btn.Enabled = Session.Coins >= cost;
        string price = btn.Enabled ? $"{cost:N0} coins" : $"{cost:N0} coins · need {cost - Session.Coins:N0}";
        btn.Text = $"{name} +{stat.Next - stat.Current:F1} {stat.Unit}\r\n{price}";
    }

    private static void FillBar(StatBar bar, string label, string unit, Vehicle car,
        Func<Vehicle, int> level, Action<Vehicle> upgrade, Func<Vehicle, double> stat)
    {
        bar.Label = label;
        bar.Unit = unit;
        bar.Level = level(car);
        bar.Current = stat(car);

        if (bar.IsMax)
        {
            bar.Next = bar.Current;
            return;
        }

        Vehicle preview = car.Clone();      // copy constructor: the real car is untouched
        upgrade(preview);
        bar.Next = stat(preview);
    }

    private void DrawStats(Graphics g, Rectangle rect)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var labelFont = new Font("Segoe UI", 9f, FontStyle.Bold);
        using var valueFont = new Font("Segoe UI", 9f);
        using var labelBrush = new SolidBrush(Color.FromArgb(200, 210, 230));
        using var trackBrush = new SolidBrush(Color.FromArgb(32, 38, 54));

        int barW = rect.Width - 10;
        for (int i = 0; i < _bars.Length; i++)
        {
            var b = _bars[i];
            if (string.IsNullOrEmpty(b.Label)) continue;

            int y = 4 + i * 37;
            g.DrawString(b.Label, labelFont, labelBrush, 0, y);

            string value = b.IsMax
                ? $"{b.Current:F1} {b.Unit}   MAX"
                : $"{b.Current:F1} -> {b.Next:F1} {b.Unit}";
            using (var vb = new SolidBrush(b.IsMax ? Gold : Accent))
            {
                SizeF sz = g.MeasureString(value, valueFont);
                g.DrawString(value, valueFont, vb, barW - sz.Width, y);
            }

            var track = new Rectangle(0, y + 19, barW, 10);
            g.FillRectangle(trackBrush, track);

            // ghost bar = where the bar will be after the next upgrade
            if (!b.IsMax)
            {
                int ghostW = (int)(barW * b.Ghost);
                using var ghost = new SolidBrush(Color.FromArgb(70, Accent));
                g.FillRectangle(ghost, 0, track.Y, ghostW, track.Height);
            }

            int fillW = (int)(barW * Math.Clamp(b.Shown, 0, 1));
            if (fillW > 0)
            {
                using var fill = new SolidBrush(b.IsMax ? Gold : Accent);
                g.FillRectangle(fill, 0, track.Y, fillW, track.Height);
            }

            // level notches (5 segments)
            using var notch = new Pen(Color.FromArgb(18, 22, 32), 2f);
            for (int n = 1; n < Vehicle.MaxUpgradeLevel; n++)
            {
                int x = barW * n / Vehicle.MaxUpgradeLevel;
                g.DrawLine(notch, x, track.Y, x, track.Bottom);
            }
        }
    }

    private static Color GetCarColor(Vehicle car)
    {
        string model = car.ModelName.Trim().ToLowerInvariant();
        if (model.Contains("falcon") || model.Contains("turbo")) return Color.FromArgb(230, 55, 70);
        if (model.Contains("interceptor") || model.Contains("gt")) return Color.FromArgb(25, 145, 235);
        if (model.Contains("muscle")) return Color.FromArgb(220, 45, 45);
        if (model.Contains("truck")) return Color.FromArgb(245, 130, 20);

        return car.VehicleClass switch
        {
            "Muscle" => Color.FromArgb(215, 35, 55),
            "Truck"  => Color.FromArgb(245, 130, 20),
            _        => Color.FromArgb(25, 95, 235)
        };
    }

    private void DrawCarPreview(Graphics g, Rectangle rect)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (var bgBrush = new LinearGradientBrush(rect,
            Color.FromArgb(18, 24, 38), Color.FromArgb(30, 38, 56), 90f))
        {
            g.FillRectangle(bgBrush, rect);
        }

        int horizonY = rect.Y + 56;
        Point[] road =
        {
            new Point(rect.X + 95, horizonY),
            new Point(rect.Right - 95, horizonY),
            new Point(rect.Right - 20, rect.Bottom),
            new Point(rect.X + 20, rect.Bottom)
        };
        using (var roadBrush = new SolidBrush(Color.FromArgb(38, 42, 52)))
            g.FillPolygon(roadBrush, road);

        using (var edgePen = new Pen(Color.FromArgb(255, 110, 40), 2f))
        {
            g.DrawLine(edgePen, rect.X + 95, horizonY, rect.X + 20, rect.Bottom);
            g.DrawLine(edgePen, rect.Right - 95, horizonY, rect.Right - 20, rect.Bottom);
        }

        DataRow? row = FormUi.SelectedRow(_grid);
        string title = row != null ? $"{row["ModelName"]}" : "No Car Selected";
        string carClass = row != null ? row["VehicleClass"].ToString() ?? "Sports" : "";
        bool isEquipped = row != null && row["IsEquipped"] != DBNull.Value && Convert.ToBoolean(row["IsEquipped"]);

        using var titleBrush = new SolidBrush(Color.White);
        using var titleFont = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        g.DrawString(title, titleFont, titleBrush, 12, 10);

        if (!string.IsNullOrEmpty(carClass))
        {
            string badge = isEquipped ? $"{carClass.ToUpper()} • EQUIPPED" : carClass.ToUpper();
            using var badgeFont = new Font("Segoe UI", 8f, FontStyle.Bold);
            using var badgeBrush = new SolidBrush(isEquipped ? Color.FromArgb(80, 220, 130) : Color.FromArgb(160, 180, 210));
            g.DrawString(badge, badgeFont, badgeBrush, 12, 30);
        }

        if (row == null) return;

        int cx = rect.X + rect.Width / 2;
        int bob = (int)Math.Round(Math.Sin(_tick * 0.12) * 2);   // gentle idle bobbing
        int baseY = rect.Bottom - 12 + bob;

        // Draw the car in its own local units (origin = bottom centre, y negative = up), then scale.
        var saved = g.Save();
        g.TranslateTransform(cx, baseY);
        g.ScaleTransform(0.62f, 0.62f);

        // Golden pulsing aura when every upgrade is maxed
        bool allMax = _car != null
            && _car.EngineLevel >= Vehicle.MaxUpgradeLevel
            && _car.TireLevel   >= Vehicle.MaxUpgradeLevel
            && _car.NitroLevel  >= Vehicle.MaxUpgradeLevel;
        if (allMax)
        {
            int alpha = 70 + (int)(50 * (Math.Sin(_tick * 0.15) + 1) / 2);
            using var auraPen = new Pen(Color.FromArgb(alpha, Gold), 5f);
            g.DrawEllipse(auraPen, -130, -160, 260, 180);
        }

        DrawRearCar(g, _previewColor);

        // Nitro flames: longer with each Nitro level, blue from level 3 up
        if (_car != null && _car.NitroLevel > 0)
        {
            int flicker = (_tick % 4) * 3;
            int len = 14 + _car.NitroLevel * 9 + flicker;
            Color outer = _car.NitroLevel >= 3 ? Color.FromArgb(190, 60, 150, 255) : Color.FromArgb(190, 255, 140, 30);
            Color inner = _car.NitroLevel >= 3 ? Color.FromArgb(230, 190, 230, 255) : Color.FromArgb(230, 255, 230, 120);
            foreach (int px in new[] { -60, 60 })
            {
                using var ob = new SolidBrush(outer);
                using var ib = new SolidBrush(inner);
                g.FillPolygon(ob, new[] { new Point(px - 8, -22), new Point(px + 8, -22), new Point(px, -22 + len) });
                g.FillPolygon(ib, new[] { new Point(px - 4, -22), new Point(px + 4, -22), new Point(px, -22 + len / 2) });
            }
        }

        g.Restore(saved);
    }

    // ---------- Rear-view 3D-style car (same look as the race cars) ----------

    private static GraphicsPath RoundRect(float x, float y, float w, float h, float r)
    {
        float d = r * 2;
        var p = new GraphicsPath();
        p.AddArc(x, y, d, d, 180, 90);
        p.AddArc(x + w - d, y, d, d, 270, 90);
        p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        p.AddArc(x, y + h - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    private static void FillGradient(Graphics g, GraphicsPath path, Color top, Color bottom)
    {
        RectangleF b = path.GetBounds();
        b.Inflate(1, 1);
        using var br = new LinearGradientBrush(b, top, bottom, 90f);
        g.FillPath(br, path);
    }

    /// <summary>Draws a car seen from behind. Local units: x -105..105, y 0 (ground) to -142 (roof).</summary>
    private static void DrawRearCar(Graphics g, Color body)
    {
        Color light = ControlPaint.Light(body, 0.35f);
        Color dark  = ControlPaint.Dark(body, 0.2f);

        // ground shadow
        using (var sh = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
            g.FillEllipse(sh, -108, -14, 216, 28);

        // wheels
        using (var wb = new SolidBrush(Color.FromArgb(16, 18, 22)))
        {
            foreach (float x in new[] { -98f, 72f })
            {
                using var w = RoundRect(x, -64, 26, 64, 8);
                g.FillPath(wb, w);
            }
        }

        // side mirrors
        using (var mb = new SolidBrush(dark))
        {
            g.FillEllipse(mb, -104, -96, 28, 15);
            g.FillEllipse(mb, 76, -96, 28, 15);
        }

        // cabin (rounded roof)
        using (var roof = new GraphicsPath())
        {
            roof.AddBezier(-68, -78, -64, -128, -40, -142, 0, -142);
            roof.AddBezier(0, -142, 40, -142, 64, -128, 68, -78);
            roof.CloseFigure();
            FillGradient(g, roof, light, body);
        }

        // rear window
        using (var win = new GraphicsPath())
        {
            win.AddBezier(-54, -84, -50, -120, -34, -132, 0, -132);
            win.AddBezier(0, -132, 34, -132, 50, -120, 54, -84);
            win.CloseFigure();
            FillGradient(g, win, Color.FromArgb(78, 98, 135), Color.FromArgb(20, 28, 46));
        }

        // lower body
        using (var lower = RoundRect(-92, -80, 184, 60, 24))
            FillGradient(g, lower, light, dark);

        // glossy highlight line
        using (var gloss = new Pen(Color.FromArgb(110, 255, 255, 255), 3f))
            g.DrawLine(gloss, -66, -74, 66, -74);

        // bumper
        using (var bump = RoundRect(-84, -36, 168, 30, 10))
            FillGradient(g, bump, Color.FromArgb(44, 48, 60), Color.FromArgb(14, 16, 22));

        // tail lights (two pairs, with glow)
        using (var glow = new SolidBrush(Color.FromArgb(90, 255, 60, 70)))
        using (var core = new SolidBrush(Color.FromArgb(235, 40, 50)))
        using (var spec = new SolidBrush(Color.FromArgb(200, 255, 200, 200)))
        {
            foreach (int side in new[] { -1, 1 })
            {
                foreach (float x in new[] { 50f, 74f })
                {
                    float lx = side * x;
                    g.FillEllipse(glow, lx - 13, -72, 26, 26);
                    g.FillEllipse(core, lx - 7, -66, 14, 14);
                    g.FillEllipse(spec, lx - 3, -63, 5, 5);
                }
            }
        }

        // number plate
        using (var plate = RoundRect(-24, -56, 48, 16, 4))
        using (var pb = new SolidBrush(Color.FromArgb(235, 235, 242)))
            g.FillPath(pb, plate);

        // exhaust pipes
        using (var ring = new SolidBrush(Color.FromArgb(200, 204, 214)))
        using (var hole = new SolidBrush(Color.FromArgb(20, 22, 28)))
        {
            foreach (int side in new[] { -1, 1 })
            {
                g.FillEllipse(ring, side * 60 - 9, -30, 18, 11);
                g.FillEllipse(hole, side * 60 - 5, -28, 10, 6);
            }
        }
    }
}
