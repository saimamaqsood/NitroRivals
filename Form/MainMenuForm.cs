using System;
using System.Drawing;
using System.Windows.Forms;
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

    public MainMenuForm()
    {
        SoundService.StartBackgroundMusic();

        string[] screens = Session.IsAdmin ? AdminScreens : PlayerScreens;
        int rows = (screens.Length + 1) / 2;
        int gridHeight = rows * 60;
        int cardHeight = gridHeight + 92;
        int totalHeight = 166 + cardHeight + 34;

        FormUi.Setup(this, "Nitro Rivals - Main Menu", 500, totalHeight);
        BackColor = Theme.Background;
        Theme.AddStripe(this);

        // Two-tone Header: » MAIN MENU «
        var chevronLeft = FormUi.AddLabel(this, "»", 104, 22, 20f, true);
        chevronLeft.ForeColor = Theme.Cyan;

        var h1 = FormUi.AddLabel(this, "MAIN", 130, 22, 20f, true);
        h1.ForeColor = Theme.Cyan;

        var h2 = FormUi.AddLabel(this, "MENU", 130 + h1.PreferredWidth + 4, 22, 20f, true);
        h2.ForeColor = Theme.Orange;

        var chevronRight = FormUi.AddLabel(this, "«", h2.Left + h2.PreferredWidth + 4, 22, 20f, true);
        chevronRight.ForeColor = Theme.Orange;

        // Driver Status & Coins Card
        var profileCard = FormUi.AddRoundedCard(
            this,
            x: 34,
            y: 72,
            width: 432,
            height: 64,
            radius: 12,
            fill: Theme.CardSurface,
            border: Theme.CardBorder);

        var lblRole = FormUi.AddLabel(
            profileCard,
            Session.IsAdmin ? "ADMINISTRATOR" : "ACTIVE DRIVER",
            18,
            11,
            8f,
            bold: true,
            muted: true);
        lblRole.ForeColor = Session.IsAdmin ? Theme.Orange : Theme.Cyan;

        var lblWelcome = FormUi.AddLabel(
            profileCard,
            $"🏎  {Session.Username}",
            18,
            29,
            11.5f,
            bold: true);
        lblWelcome.ForeColor = Theme.Text;

        if (!Session.IsAdmin)
        {
            var coinPill = FormUi.AddRoundedCard(
                profileCard,
                x: 274,
                y: 14,
                width: 140,
                height: 36,
                radius: 10,
                fill: Theme.Panel,
                border: Color.FromArgb(90, 163, 255, 18));

            _lblCoins = new Label
            {
                Text = $"🪙 {Session.Coins:N0}",
                ForeColor = Theme.Lime,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                AutoSize = false,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter
            };
            coinPill.Controls.Add(_lblCoins);
        }

        // Navigation Hub Card
        var menuCard = FormUi.AddRoundedCard(
            this,
            x: 34,
            y: 152,
            width: 432,
            height: cardHeight,
            radius: 14,
            fill: Theme.CardSurface,
            border: Color.FromArgb(45, 0, 212, 255));

        Color[] fill = { Theme.Cyan, Theme.Purple, Theme.Lime, Theme.Orange, Theme.Pink };
        Color[] hover =
        {
            Theme.CyanHover,
            Theme.PurpleHover,
            ControlPaint.Light(Theme.Lime),
            Theme.OrangeHover,
            ControlPaint.Light(Theme.Pink)
        };

        for (int i = 0; i < screens.Length; i++)
        {
            string name = screens[i];
            int x = 20 + (i % 2) * 200;
            int y = 20 + (i / 2) * 60;

            var btn = FormUi.AddButton(menuCard, $"{GetScreenIcon(name)}  {name}", x, y, 192, 48);
            int k = i % fill.Length;

            // Purple is dark so it gets white text; the bright colours get dark text
            Color text = k == 1 ? Theme.Text : Theme.Background;
            Theme.StyleButton(btn, fill[k], text, hover[k]);
            btn.Font = new Font("Segoe UI", 10f, FontStyle.Bold);

            btn.Click += (_, _) => Open(name);
        }

        var logout = FormUi.AddButton(menuCard, "LOGOUT    [ESC]", 20, 20 + gridHeight + 10, 392, 42, primary: false);
        Theme.StyleButton(logout, Theme.Panel, Theme.Pink, Color.FromArgb(34, 22, 44));
        logout.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        logout.FlatAppearance.BorderSize = 1;
        logout.FlatAppearance.BorderColor = Theme.Pink;
        logout.Click += (_, _) => Close();

        CancelButton = logout;
    }

    private static string GetScreenIcon(string screen) => screen switch
    {
        "Garage"          => "🔧",
        "Shop"            => "🛒",
        "Levels"          => "🏁",
        "Quick Race"      => "⚡",
        "Time Trial"      => "⏱",
        "Cups"            => "🏆",
        "Leaderboard"     => "📊",
        "Admin Dashboard" => "🛡",
        "Cup Management"  => "⚙",
        _                 => "▶"
    };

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
            _lblCoins.Text = $"🪙 {Session.Coins:N0}";
        }
        catch { /* leave the old value */ }
    }
}
