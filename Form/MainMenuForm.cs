using NitroRivals.Models;
using NitroRivals.Repositories;
using NitroRivals.Services;

namespace NitroRivals.Forms;

public class MainMenuForm : Form
{
    private static readonly string[] PlayerScreens =
        { "Garage", "Shop", "Levels", "Quick Race", "Time Trial", "Cups", "Leaderboard" };
    private static readonly string[] AdminScreens =
        { "Admin Dashboard", "Cup Management" };

    private readonly Label? _lblCoins;
    private readonly Panel _menuContainer;
    private readonly int _contentHeight;

    public MainMenuForm()
    {
        NitroRivals.Services.SoundService.StartBackgroundMusic();
        string[] screens = Session.IsAdmin ? AdminScreens : PlayerScreens;
        int rows = (screens.Length + 1) / 2;
        int containerWidth = 620;
        int height = 215 + rows * 72 + 78;
        _contentHeight = height;

        FormUi.Setup(this, "Nitro Rivals - Main Menu", containerWidth, height);
        BackColor = Theme.Background;
        Theme.AddStripe(this);

        // Centered container so everything stays in the middle when resized or maximized
        _menuContainer = new Panel
        {
            Size = new Size(containerWidth, height),
            BackColor = Color.Transparent
        };
        Controls.Add(_menuContainer);

        // Title in two colours
        var h1 = FormUi.AddLabel(_menuContainer, "MAIN", 30, 18, 26f, true);
        h1.ForeColor = Theme.Cyan;
        var h2 = FormUi.AddLabel(_menuContainer, "MENU", 30 + h1.PreferredWidth + 6, 18, 26f, true);
        h2.ForeColor = Theme.Orange;

        var lblWelcome = FormUi.AddLabel(_menuContainer,
            Session.IsAdmin ? $"Administrator: {Session.Username}" : $"Welcome, {Session.Username}",
            32, 76, 12.5f);
        lblWelcome.ForeColor = Theme.Text;

        if (!Session.IsAdmin)
        {
            _lblCoins = FormUi.AddLabel(_menuContainer, $"Coins: {Session.Coins}", 32, 108, 12.5f, bold: true);
            _lblCoins.ForeColor = Theme.Lime;
        }

        Color[] fill  = { Theme.Cyan, Theme.Purple, Theme.Lime, Theme.Orange, Theme.Pink };
        Color[] hover = { Theme.CyanHover, Theme.PurpleHover,
                          ControlPaint.Light(Theme.Lime), Theme.OrangeHover,
                          ControlPaint.Light(Theme.Pink) };

        int btnWidth = 275;
        int btnHeight = 58;
        int colGap = 10;
        int rowGap = 72;

        for (int i = 0; i < screens.Length; i++)
        {
            string name = screens[i];
            int x = 30 + (i % 2) * (btnWidth + colGap);
            int y = 156 + (i / 2) * rowGap;
            var btn = FormUi.AddButton(_menuContainer, name, x, y, btnWidth, btnHeight);
            btn.Font = new Font(btn.Font.FontFamily, 11.5f, FontStyle.Bold);

            int k = i % fill.Length;
            // purple is dark so it gets white text; the bright colours get dark text
            Color text = k == 1 ? Theme.Text : Theme.Background;
            Theme.StyleButton(btn, fill[k], text, hover[k]);

            btn.Click += (s, e) => Open(name);
        }

        var logout = FormUi.AddButton(_menuContainer, "Logout", 30, height - 64, 560, 46, primary: false);
        logout.Font = new Font(logout.Font.FontFamily, 11f, FontStyle.Bold);
        Theme.StyleButton(logout, Theme.Panel, Theme.Pink, Color.FromArgb(27, 37, 71));
        logout.FlatAppearance.BorderSize = 1;
        logout.FlatAppearance.BorderColor = Theme.Pink;
        logout.Click += (s, e) => Close();

        Load += (_, _) => CenterMenu();
        Resize += (_, _) => CenterMenu();
        CenterMenu();
    }

    private void CenterMenu()
    {
        int x = Math.Max(0, (ClientSize.Width - _menuContainer.Width) / 2);
        int y = Math.Max(8, (ClientSize.Height - _contentHeight) / 2);
        _menuContainer.Location = new Point(x, y);
    }

    private void Open(string screen)
    {
        try
        {
            using Form form = screen switch
            {
                "Garage"          => new GarageForm(),
                "Shop"            => new ShopForm(),
                "Levels"          => new LevelsForm(),
                "Quick Race"      => new RaceSetupForm(RaceModes.Quick),
                "Time Trial"      => new RaceSetupForm(RaceModes.TimeTrial),
                "Cups"            => new CupsForm(),
                "Leaderboard"     => new LeaderboardForm(),
                "Admin Dashboard" => new AdminDashboardForm(),
                "Cup Management"  => new CupManagementForm(),
                _ => throw new InvalidOperationException("Unknown screen.")
            };
            form.ShowDialog(this);
        }
        catch (Exception ex)
        {
            FormUi.Error("Could not open " + screen + ": " + ex.Message);
        }
        RefreshCoins();
    }

    private void RefreshCoins()
    {
        if (_lblCoins == null) return;
        try
        {
            Session.Coins = new GarageRepository().GetCoins(Session.Id);
            _lblCoins.Text = $"Coins: {Session.Coins}";
        }
        catch { /* leave the old value */ }
    }
}