using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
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
    private readonly Panel _menuContainer;
    private readonly int _contentHeight;

    public MainMenuForm()
    {
        SoundService.StartBackgroundMusic();
        string[] screens = Session.IsAdmin ? AdminScreens : PlayerScreens;
        int rows = (screens.Length + 1) / 2;
        int containerWidth = 640;
        int height = 228 + rows * 74 + 86;
        _contentHeight = height;

        FormUi.Setup(this, "Nitro Rivals - Main Menu", containerWidth + 48, height + 40);
        BackColor = Theme.Background;
        DoubleBuffered = true;
        Theme.AddStripe(this);

        _menuContainer = new Panel
        {
            Size = new Size(containerWidth, height),
            BackColor = Color.Transparent
        };
        FormUi.EnableDoubleBuffer(_menuContainer);
        Controls.Add(_menuContainer);

        var lblWelcome = FormUi.AddLabel(
            _menuContainer,
            Session.IsAdmin ? $"ADMINISTRATOR  //  {Session.Username}" : $"DRIVER  //  {Session.Username}",
            34, 82, 11.5f, bold: true);
        lblWelcome.ForeColor = Theme.CyanHover;

        if (!Session.IsAdmin)
        {
            _lblCoins = FormUi.AddLabel(_menuContainer, $"Coins: {Session.Coins:N0}", 34, 112, 12f, bold: true);
            _lblCoins.ForeColor = Theme.Lime;
        }
        else
        {
            var lblRole = FormUi.AddLabel(_menuContainer, "ACCESS LEVEL: FULL CONTROL", 34, 112, 10f, muted: true);
            lblRole.ForeColor = Theme.Orange;
        }

        Color[] fill = { Theme.Cyan, Theme.Purple, Theme.Lime, Theme.Orange, Theme.Pink };
        Color[] hover =
        {
            Theme.CyanHover,
            Theme.PurpleHover,
            ControlPaint.Light(Theme.Lime, 0.18f),
            Theme.OrangeHover,
            ControlPaint.Light(Theme.Pink, 0.18f)
        };

        int btnWidth = 281;
        int btnHeight = 58;
        int colGap = 14;
        int rowGap = 72;

        for (int i = 0; i < screens.Length; i++)
        {
            string name = screens[i];
            int x = 34 + (i % 2) * (btnWidth + colGap);
            int y = 160 + (i / 2) * rowGap;
            int k = i % fill.Length;

            // Purple is dark so it gets white text; bright neon colors get dark text
            Color textColor = k == 1 ? Theme.Text : Theme.Background;

            var btn = FormUi.AddButton(_menuContainer, name, x, y, btnWidth, btnHeight);
            btn.Font = new Font("Segoe UI Semibold", 11.5f, FontStyle.Bold);
            Theme.StyleGradientButton(
                btn,
                fill[k],
                hover[k],
                textColor,
                radius: 10,
                showChevron: true);
            btn.Click += (_, _) => Open(name);
        }

        int dividerY = 160 + rows * rowGap + 6;
        var divider = new Panel
        {
            Location = new Point(34, dividerY),
            Size = new Size(containerWidth - 68, 2),
            BackColor = Theme.CardBorder
        };
        _menuContainer.Controls.Add(divider);

        var logout = FormUi.AddButton(_menuContainer, "LOGOUT", 34, dividerY + 18, containerWidth - 68, 46, primary: false);
        logout.Font = new Font("Segoe UI Semibold", 10.5f, FontStyle.Bold);
        Theme.StyleButton(logout, Theme.FieldFill, Theme.Pink, ColorTranslator.FromHtml("#2B1A33"));
        logout.FlatAppearance.BorderSize = 1;
        logout.FlatAppearance.BorderColor = Theme.Pink;
        logout.Click += (_, _) => Close();

        _menuContainer.Paint += OnContainerPaint;
        Load += (_, _) => CenterMenu();
        Resize += (_, _) => { CenterMenu(); Invalidate(); };
        CenterMenu();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Theme.DrawHudGrid(e.Graphics, ClientRectangle);
    }

    private void OnContainerPaint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var cardRect = new Rectangle(0, 0, _menuContainer.Width - 1, _menuContainer.Height - 1);
        using var cardPath = Theme.CreateRoundPath(cardRect, 14);
        using (var fill = new SolidBrush(Color.FromArgb(232, Theme.CardSurface)))
            g.FillPath(fill, cardPath);

        using var borderGrad = new LinearGradientBrush(cardRect, Theme.Cyan, Theme.Purple, 45f);
        using (var border = new Pen(borderGrad, 1.5f))
            g.DrawPath(border, cardPath);

        DrawMainMenuHeader(g, new Rectangle(34, 18, _menuContainer.Width - 68, 52));
    }

    private static void DrawMainMenuHeader(Graphics g, Rectangle bounds)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        using var font = new Font("Segoe UI Black", 26f, FontStyle.Italic);
        const string leftWord = "MAIN";
        const string rightWord = "MENU";

        Size leftSize = TextRenderer.MeasureText(g, leftWord, font, bounds.Size, TextFormatFlags.NoPadding);
        Size rightSize = TextRenderer.MeasureText(g, rightWord, font, bounds.Size, TextFormatFlags.NoPadding);
        const int gap = 12;
        int y = bounds.Y + (bounds.Height - leftSize.Height) / 2;

        var leftRect = new Rectangle(bounds.X, y, leftSize.Width + 6, leftSize.Height + 4);
        var rightRect = new Rectangle(bounds.X + leftSize.Width + gap, y, rightSize.Width + 6, rightSize.Height + 4);

        using var leftGrad = new LinearGradientBrush(leftRect, Theme.Cyan, Theme.TealGlow, LinearGradientMode.Vertical);
        using var rightGrad = new LinearGradientBrush(rightRect, Theme.Orange, Theme.Pink, LinearGradientMode.Vertical);

        using var leftPath = new GraphicsPath();
        leftPath.AddString(leftWord, font.FontFamily, (int)font.Style, g.DpiY * font.Size / 72f, leftRect, StringFormat.GenericTypographic);

        using var rightPath = new GraphicsPath();
        rightPath.AddString(rightWord, font.FontFamily, (int)font.Style, g.DpiY * font.Size / 72f, rightRect, StringFormat.GenericTypographic);

        g.FillPath(leftGrad, leftPath);
        g.FillPath(rightGrad, rightPath);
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
            ThemedDialog.Show(this, "OPEN ERROR", "Could not open " + screen + ": " + ex.Message, Theme.Orange, "OK");
        }
        RefreshCoins();
    }

    private void RefreshCoins()
    {
        if (_lblCoins == null) return;
        try
        {
            Session.Coins = new GarageRepository().GetCoins(Session.Id);
            _lblCoins.Text = $"Coins: {Session.Coins:N0}";
        }
        catch { /* leave the old value */ }
    }
}