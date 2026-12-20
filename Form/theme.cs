using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NitroRivals.Forms;

/// <summary>Single place for the "All Colours" palette and WinForms HUD styling helpers.</summary>
public static class Theme
{
    public static readonly Color Background  = ColorTranslator.FromHtml("#070C18");
    public static readonly Color TitleBar    = ColorTranslator.FromHtml("#0D1428");
    public static readonly Color Panel       = ColorTranslator.FromHtml("#111A30");
    public static readonly Color CardSurface = ColorTranslator.FromHtml("#0E1629");
    public static readonly Color CardBorder  = ColorTranslator.FromHtml("#22345A");
    public static readonly Color FieldFill   = ColorTranslator.FromHtml("#141E36");
    public static readonly Color FieldBorder = ColorTranslator.FromHtml("#334975");
    public static readonly Color Text        = Color.White;
    public static readonly Color Muted       = ColorTranslator.FromHtml("#8E9BB8");

    public static readonly Color Cyan     = ColorTranslator.FromHtml("#00D4FF");
    public static readonly Color TealGlow = ColorTranslator.FromHtml("#00F0C8");
    public static readonly Color Purple   = ColorTranslator.FromHtml("#7C3AED");
    public static readonly Color Lime     = ColorTranslator.FromHtml("#A3FF12");
    public static readonly Color Orange   = ColorTranslator.FromHtml("#FF8A1F");
    public static readonly Color Pink     = ColorTranslator.FromHtml("#FF4D6D");

    public static readonly Color CyanHover   = ColorTranslator.FromHtml("#5CE5FF");
    public static readonly Color PurpleHover = ColorTranslator.FromHtml("#9F67FF");
    public static readonly Color OrangeHover = ColorTranslator.FromHtml("#FFB05C");

    public static void StyleButton(Button b, Color back, Color fore, Color hover)
    {
        b.BackColor = back;
        b.ForeColor = fore;
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = hover;
        b.FlatAppearance.MouseDownBackColor = back;
        b.Cursor = Cursors.Hand;
        b.Font = new Font("Segoe UI Semibold", 11f);
        Round(b, 10);
        b.SizeChanged -= OnButtonResize;
        b.SizeChanged += OnButtonResize;
    }

    private static void OnButtonResize(object? sender, EventArgs e)
    {
        if (sender is Control c)
            Round(c, 10);
    }

    public static void StyleGradientButton(
        Button b,
        Color left,
        Color right,
        Color fore,
        int radius = 10,
        bool showChevron = false)
    {
        FormUi.EnableDoubleBuffer(b);
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 0;
        b.Cursor = Cursors.Hand;
        b.Font = new Font("Segoe UI Bold", 11.5f);

        bool hovered = false;
        bool pressed = false;

        b.MouseEnter += (_, _) => { hovered = true; b.Invalidate(); };
        b.MouseLeave += (_, _) => { hovered = false; pressed = false; b.Invalidate(); };
        b.MouseDown  += (_, _) => { pressed = true; b.Invalidate(); };
        b.MouseUp    += (_, _) => { pressed = false; b.Invalidate(); };
        b.SizeChanged += (_, _) => { Round(b, radius); b.Invalidate(); };

        Round(b, radius);

        b.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(b.Parent?.BackColor ?? Background);

            var rect = new Rectangle(0, 0, Math.Max(1, b.Width - 1), Math.Max(1, b.Height - 1));
            using var path = CreateRoundPath(rect, radius);

            Color c1 = hovered ? ControlPaint.Light(left, 0.12f) : left;
            Color c2 = hovered ? ControlPaint.Light(right, 0.12f) : right;
            if (pressed)
            {
                c1 = ControlPaint.Dark(left, 0.12f);
                c2 = ControlPaint.Dark(right, 0.12f);
            }

            using (var grad = new LinearGradientBrush(rect, c1, c2, LinearGradientMode.Horizontal))
                g.FillPath(grad, path);

            using (var borderPen = new Pen(Color.FromArgb(110, Color.White), 1f))
                g.DrawPath(borderPen, path);

            TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(g, b.Text, b.Font, rect, fore, flags);

            if (showChevron)
            {
                int cx = b.Width - 28;
                int cy = b.Height / 2;
                using var chevPen = new Pen(Color.FromArgb(210, fore), 2.5f)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round
                };

                for (int offset = 0; offset <= 9; offset += 9)
                {
                    var pts = new[]
                    {
                        new Point(cx + offset - 5, cy - 6),
                        new Point(cx + offset + 1, cy),
                        new Point(cx + offset - 5, cy + 6)
                    };
                    g.DrawLines(chevPen, pts);
                }
            }
        };
    }

    public static void StyleInputContainer(Panel container, TextBox input, string placeholder, bool isPassword = false)
    {
        FormUi.EnableDoubleBuffer(container);
        container.BackColor = FieldFill;
        container.Padding = new Padding(12, 0, 12, 0);

        input.BorderStyle = BorderStyle.None;
        input.BackColor = FieldFill;
        input.ForeColor = Text;
        input.Font = new Font("Segoe UI", 10.5f);
        if (isPassword)
            input.UseSystemPasswordChar = true;

        // Make sure the textbox lives inside the container, then size and centre it.
        if (input.Parent != container)
            container.Controls.Add(input);
        input.BringToFront();

        void LayoutInput()
        {
            int left = container.Padding.Left;
            int width = Math.Max(10, container.Width - container.Padding.Left - container.Padding.Right);
            input.Width = width;
            input.Left = left;
            input.Top = Math.Max(0, (container.Height - input.Height) / 2);
        }

        bool focused = false;
        input.GotFocus += (_, _) => { focused = true; container.Invalidate(); };
        input.LostFocus += (_, _) => { focused = false; container.Invalidate(); };
        input.TextChanged += (_, _) => container.Invalidate();

        // Clicking the rounded box (outside the textbox) focuses the textbox.
        container.Click += (_, _) => input.Focus();
        container.MouseDown += (_, _) => input.Focus();

        container.SizeChanged += (_, _) =>
        {
            Round(container, 8);
            LayoutInput();
            container.Invalidate();
        };

        Round(container, 8);
        LayoutInput();

        // Everything is painted on the container: fill, border and placeholder.
        // Nothing sits on top of the textbox, so clicks and the caret reach it directly.
        container.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Math.Max(1, container.Width - 1), Math.Max(1, container.Height - 1));
            using var path = CreateRoundPath(rect, 8);

            using (var fill = new SolidBrush(FieldFill))
                g.FillPath(fill, path);

            Color borderColor = focused ? Cyan : FieldBorder;
            float borderWidth = focused ? 1.5f : 1f;
            using (var pen = new Pen(borderColor, borderWidth))
                g.DrawPath(pen, path);

            if (string.IsNullOrEmpty(input.Text) && !string.IsNullOrEmpty(placeholder))
            {
                var phRect = new Rectangle(input.Left, 0, Math.Max(10, input.Width), container.Height);
                using var phFont = new Font("Segoe UI", 10f, FontStyle.Italic);
                TextRenderer.DrawText(
                    g,
                    placeholder,
                    phFont,
                    phRect,
                    Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            }
        };

        // The textbox is opaque, so it hides the placeholder behind it once there is text
        // or focus. Keep it transparent-looking by sending it to the back of the paint order
        // only while empty and unfocused.
        void UpdatePlaceholderVisibility()
        {
            container.Invalidate();
        }
        input.TextChanged += (_, _) => UpdatePlaceholderVisibility();
        input.GotFocus += (_, _) => UpdatePlaceholderVisibility();
        input.LostFocus += (_, _) => UpdatePlaceholderVisibility();
    }

    public static void DrawBrandWordmark(Graphics g, Rectangle bounds, float fontSize = 30f)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        using var font = new Font("Segoe UI Black", fontSize, FontStyle.Italic);
        const string leftWord = "NITRO";
        const string rightWord = "RIVALS";

        Size leftSize = TextRenderer.MeasureText(g, leftWord, font, bounds.Size, TextFormatFlags.NoPadding);
        Size rightSize = TextRenderer.MeasureText(g, rightWord, font, bounds.Size, TextFormatFlags.NoPadding);
        const int gap = 14;
        int totalWidth = leftSize.Width + gap + rightSize.Width;
        int startX = bounds.X + (bounds.Width - totalWidth) / 2;
        int y = bounds.Y + (bounds.Height - leftSize.Height) / 2;

        var leftRect = new Rectangle(startX, y, leftSize.Width + 6, leftSize.Height + 4);
        var rightRect = new Rectangle(startX + leftSize.Width + gap, y, rightSize.Width + 6, rightSize.Height + 4);

        using var leftGrad = new LinearGradientBrush(leftRect, Cyan, ColorTranslator.FromHtml("#2563EB"), LinearGradientMode.Vertical);
        using var rightGrad = new LinearGradientBrush(rightRect, Orange, Pink, LinearGradientMode.Vertical);

        using var leftPath = new GraphicsPath();
        leftPath.AddString(leftWord, font.FontFamily, (int)font.Style, g.DpiY * font.Size / 72f, leftRect, StringFormat.GenericTypographic);

        using var rightPath = new GraphicsPath();
        rightPath.AddString(rightWord, font.FontFamily, (int)font.Style, g.DpiY * font.Size / 72f, rightRect, StringFormat.GenericTypographic);

        g.FillPath(leftGrad, leftPath);
        g.FillPath(rightGrad, rightPath);
    }

    public static void DrawHudGrid(Graphics g, Rectangle bounds)
    {
        g.SmoothingMode = SmoothingMode.None;
        using var gridPen = new Pen(Color.FromArgb(18, Cyan), 1f);
        const int step = 36;

        for (int x = bounds.Left; x < bounds.Right; x += step)
            g.DrawLine(gridPen, x, bounds.Top, x, bounds.Bottom);

        for (int y = bounds.Top; y < bounds.Bottom; y += step)
            g.DrawLine(gridPen, bounds.Left, y, bounds.Right, y);
    }

    public static void Round(Control c, int radius)
    {
        if (c.Width <= 0 || c.Height <= 0) return;
        var rect = new Rectangle(0, 0, c.Width, c.Height);
        using var path = CreateRoundPath(rect, radius);
        c.Region = new Region(path);
    }

    public static GraphicsPath CreateRoundPath(Rectangle rect, int radius)
    {
        int r = Math.Max(1, Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2));
        int d = r * 2;
        var p = new GraphicsPath();
        p.AddArc(rect.X, rect.Y, d, d, 180, 90);
        p.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        p.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        p.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    /// <summary>Adds the 5-colour stripe along the top edge of a form.</summary>
    public static void AddStripe(Form f)
    {
        var stripe = new Panel
        {
            Location = new Point(0, 0),
            Size = new Size(f.ClientSize.Width, 5),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = Background
        };
        FormUi.EnableDoubleBuffer(stripe);
        stripe.Paint += (_, e) =>
        {
            Color[] c = { Cyan, Purple, Lime, Orange, Pink };
            int w = stripe.Width / c.Length;
            for (int i = 0; i < c.Length; i++)
            {
                using var b = new SolidBrush(c[i]);
                int width = i == c.Length - 1 ? stripe.Width - i * w : w;
                e.Graphics.FillRectangle(b, i * w, 0, Math.Max(1, width), stripe.Height);
            }
        };
        stripe.Resize += (_, _) => stripe.Invalidate();
        f.Controls.Add(stripe);
        stripe.BringToFront();
    }
}