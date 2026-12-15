using System.Data;
using System.Drawing.Drawing2D;
using NitroRivals.Models;
using NitroRivals.Repositories;
using NitroRivals.Services;

namespace NitroRivals.Forms;

public class GarageForm : Form
{
    private readonly Panel _pnlCarPreview;
    private Color _previewColor = Color.FromArgb(25, 95, 235);
    private readonly GarageRepository _repo = new();
    private readonly DataGridView _grid;
    private readonly Label _lblCoins;
    private readonly Label _lblInfo;
    private readonly Button _btnEquip, _btnEngine, _btnTire, _btnNitro, _btnSell;

    public GarageForm()
    {
        FormUi.Setup(this, "Nitro Rivals - Garage", 900, 600);

        FormUi.AddLabel(this, "GARAGE", 20, 15, 20f, true);
        _lblCoins = FormUi.AddLabel(this, "Coins: 0", 720, 24, 13f, true);

        _grid = FormUi.AddGrid(this, 20, 70, 860, 220);
        _lblInfo = FormUi.AddLabel(this, "", 20, 305, 10.5f);

        _pnlCarPreview = new Panel
        {
            Location = new Point(520, 305),
            Size = new Size(360, 145),
            BackColor = Color.FromArgb(24, 28, 36),
            BorderStyle = BorderStyle.FixedSingle
        };
        typeof(Panel).InvokeMember("DoubleBuffered",
            System.Reflection.BindingFlags.SetProperty | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
            null, _pnlCarPreview, new object[] { true });

        _pnlCarPreview.Paint += (s, e) => DrawCarPreview(e.Graphics, _pnlCarPreview.ClientRectangle);
        Controls.Add(_pnlCarPreview);

        _btnEquip  = FormUi.AddButton(this, "Equip car", 20, 470, 150);
        _btnEngine = FormUi.AddButton(this, "Upgrade Engine", 185, 470, 170);
        _btnTire   = FormUi.AddButton(this, "Upgrade Tires", 370, 470, 170);
        _btnNitro  = FormUi.AddButton(this, "Upgrade Nitro", 555, 470, 170);
        _btnSell   = FormUi.AddButton(this, "Sell car", 740, 470, 140, primary: false);
        var btnClose = FormUi.AddButton(this, "Back", 20, 530, 150, primary: false);

        _grid.SelectionChanged += (s, e) => UpdatePreview();
        _btnEquip.Click  += (s, e) => Act(r => _repo.EquipCar(Session.Id, (int)r["PlayerCarId"]));
        _btnEngine.Click += (s, e) => Act(r => _repo.UpgradeCar(Session.Id, (int)r["PlayerCarId"], "Engine"));
        _btnTire.Click   += (s, e) => Act(r => _repo.UpgradeCar(Session.Id, (int)r["PlayerCarId"], "Tire"));
        _btnNitro.Click  += (s, e) => Act(r => _repo.UpgradeCar(Session.Id, (int)r["PlayerCarId"], "Nitro"));
        _btnSell.Click   += (s, e) => Sell();
        btnClose.Click   += (s, e) => Close();

        LoadData();
    }

    private void LoadData()
    {
        try
        {
            _grid.DataSource = _repo.GetGarage(Session.Id);
            FormUi.HideColumns(_grid, "PlayerCarId", "CarId", "Price", "BaseSpeed", "BaseHandling",
                "BaseNitro", "EngineCost", "TireCost", "NitroCost");
            FormUi.Header(_grid, "ModelName", "Car");
            FormUi.Header(_grid, "VehicleClass", "Class");
            FormUi.Header(_grid, "EngineLevel", "Engine");
            FormUi.Header(_grid, "TireLevel", "Tires");
            FormUi.Header(_grid, "NitroLevel", "Nitro");
            FormUi.Header(_grid, "IsEquipped", "Equipped");

            Session.Coins = _repo.GetCoins(Session.Id);
            _lblCoins.Text = $"Coins: {Session.Coins}";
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

        int refund = Convert.ToInt32(row["Price"]) / 2;
        var answer = MessageBox.Show(
            $"Sell the {row["ModelName"]} for {refund} coins?\nIts upgrades are lost.",
            "Nitro Rivals", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes) return;

        Act(r => _repo.SellCar(Session.Id, (int)r["PlayerCarId"]));
    }

    /// <summary>Shows what each upgrade would change, using a copy of the car (copy constructor).</summary>
    private void UpdatePreview()
    {
        DataRow? row = FormUi.SelectedRow(_grid);
        bool has = row != null;
        _btnEquip.Enabled = _btnSell.Enabled = has;
        _btnEngine.Enabled = _btnTire.Enabled = _btnNitro.Enabled = has;

        if (row == null)
        {
            _lblInfo.Text = "";
            _previewColor = Color.FromArgb(25, 95, 235);
            _pnlCarPreview.Invalidate();
            return;
        }

        Vehicle car = VehicleFactory.FromRow(row);
        _previewColor = GetCarColor(car);
        _pnlCarPreview.Invalidate();

        _btnEngine.Enabled = car.EngineLevel < Vehicle.MaxUpgradeLevel;
        _btnTire.Enabled   = car.TireLevel   < Vehicle.MaxUpgradeLevel;
        _btnNitro.Enabled  = car.NitroLevel  < Vehicle.MaxUpgradeLevel;

        _lblInfo.Text =
            $"{car}\n" +
            $"Top speed {car.TopSpeed * 3.6:F0} km/h   |   Corner speed {car.CalculateCornerSpeed(car.TopSpeed) * 3.6:F0} km/h   |   Nitro {car.NitroSeconds:F1} s\n\n" +
            Describe(car, row, "Engine (top speed)", "EngineCost", c => c.EngineLevel, c => c.EngineLevel++,
                c => c.TopSpeed * 3.6, "km/h") + "\n" +
            Describe(car, row, "Tires (corner speed)", "TireCost", c => c.TireLevel, c => c.TireLevel++,
                c => c.CalculateCornerSpeed(c.TopSpeed) * 3.6, "km/h") + "\n" +
            Describe(car, row, "Nitro (duration)", "NitroCost", c => c.NitroLevel, c => c.NitroLevel++,
                c => c.NitroSeconds, "s");
    }

    private static string Describe(Vehicle car, DataRow row, string label, string costColumn,
        Func<Vehicle, int> level, Action<Vehicle> upgrade, Func<Vehicle, double> stat, string unit)
    {
        if (level(car) >= Vehicle.MaxUpgradeLevel)
            return $"{label}: MAX level";

        Vehicle preview = car.Clone();      // copy constructor: the real car is untouched
        upgrade(preview);
        return $"{label}: {stat(car):F1} -> {stat(preview):F1} {unit}   (cost {row[costColumn]} coins)";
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
        int baseY = rect.Bottom - 16;

        Color baseColor = _previewColor;
        Color darkShade = ControlPaint.Dark(baseColor, 0.25f);
        Color lightHighlight = ControlPaint.Light(baseColor, 0.25f);

        using (var shadowBrush = new SolidBrush(Color.FromArgb(140, 0, 0, 0)))
            g.FillEllipse(shadowBrush, cx - 82, baseY - 8, 164, 16);

        using (var tireBrush = new SolidBrush(Color.FromArgb(16, 18, 22)))
        {
            g.FillRectangle(tireBrush, cx - 72, baseY - 26, 22, 26);
            g.FillRectangle(tireBrush, cx + 50, baseY - 26, 22, 26);
        }

        Point[] roof =
        {
            new Point(cx - 38, baseY - 62),
            new Point(cx + 38, baseY - 62),
            new Point(cx + 54, baseY - 38),
            new Point(cx - 54, baseY - 38)
        };
        using (var roofBrush = new SolidBrush(darkShade))
            g.FillPolygon(roofBrush, roof);

        Point[] glass =
        {
            new Point(cx - 32, baseY - 58),
            new Point(cx + 32, baseY - 58),
            new Point(cx + 45, baseY - 40),
            new Point(cx - 45, baseY - 40)
        };
        using (var glassBrush = new SolidBrush(Color.FromArgb(22, 32, 48)))
            g.FillPolygon(glassBrush, glass);

        if (carClass != "Truck")
        {
            using var wingBrush = new SolidBrush(darkShade);
            if (carClass == "Sports")
            {
                g.FillRectangle(wingBrush, cx - 44, baseY - 46, 5, 8);
                g.FillRectangle(wingBrush, cx + 39, baseY - 46, 5, 8);
                g.FillRectangle(wingBrush, cx - 58, baseY - 50, 116, 5);
            }
            else
            {
                g.FillRectangle(wingBrush, cx - 62, baseY - 41, 124, 5);
            }
        }

        Point[] body =
        {
            new Point(cx - 60, baseY - 38),
            new Point(cx + 60, baseY - 38),
            new Point(cx + 68, baseY - 12),
            new Point(cx - 68, baseY - 12)
        };
        using (var bodyBrush = new SolidBrush(baseColor))
            g.FillPolygon(bodyBrush, body);

        using (var hiPen = new Pen(lightHighlight, 2f))
            g.DrawLine(hiPen, cx - 58, baseY - 37, cx + 58, baseY - 37);

        using (var bumperBrush = new SolidBrush(Color.FromArgb(24, 28, 36)))
            g.FillRectangle(bumperBrush, cx - 64, baseY - 14, 128, 10);

        using (var glowBrush = new SolidBrush(Color.FromArgb(90, 255, 50, 50)))
        using (var tailBrush = new SolidBrush(Color.FromArgb(255, 55, 55)))
        {
            g.FillRectangle(glowBrush, cx - 61, baseY - 32, 30, 11);
            g.FillRectangle(glowBrush, cx + 31, baseY - 32, 30, 11);
            g.FillRectangle(tailBrush, cx - 58, baseY - 30, 24, 7);
            g.FillRectangle(tailBrush, cx + 34, baseY - 30, 24, 7);
        }

        using (var pipeBrush = new SolidBrush(Color.Silver))
        {
            g.FillEllipse(pipeBrush, cx - 44, baseY - 11, 10, 6);
            g.FillEllipse(pipeBrush, cx + 34, baseY - 11, 10, 6);
        }
    }
}