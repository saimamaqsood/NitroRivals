using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NitroRivals.Forms;

/// <summary>Single place for the "All Colours" palette. Change a colour here and the whole app follows.</summary>
public static class Theme
{
    public static readonly Color Background  = ColorTranslator.FromHtml("#080D1A");
    public static readonly Color TitleBar    = ColorTranslator.FromHtml("#0D1428");
    public static readonly Color Panel       = ColorTranslator.FromHtml("#121A33");
    public static readonly Color CardSurface = ColorTranslator.FromHtml("#10182E");
    public static readonly Color CardBorder  = ColorTranslator.FromHtml("#223154");
    public static readonly Color FieldBorder = ColorTranslator.FromHtml("#2E416B");
    public static readonly Color Text        = Color.White;
    public static readonly Color Muted       = ColorTranslator.FromHtml("#8A96B2");

    public static readonly Color Cyan   = ColorTranslator.FromHtml("#00D4FF");
    public static readonly Color Purple = ColorTranslator.FromHtml("#7C3AED");
    public static readonly Color Lime   = ColorTranslator.FromHtml("#A3FF12");
    public static readonly Color Orange = ColorTranslator.FromHtml("#FF8A1F");
    public static readonly Color Pink   = ColorTranslator.FromHtml("#FF4D6D");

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
        Round(b, 12);
        b.SizeChanged += (s, e) => Round(b, 12);
    }

    public static void StyleGradientButton(Button b, Color left, Color right, Color fore, int radius = 12)
    {
        FormUi.EnableDoubleBuffer(b);
        b.BackColor = left;
        b.ForeColor = fore;
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = right;
        b.FlatAppearance.MouseDownBackColor = left;
        b.Cursor = Cursors.Hand;
        b.Font = new Font("Segoe UI Semibold", 11f);
        Round(b, radius);
        b.SizeChanged += (s, e) => { Round(b, radius); b.Invalidate(); };

        b.Paint += (s, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, System.Math.Max(1, b.Width), System.Math.Max(1, b.Height));
            using var grad = new LinearGradientBrush(rect, left, right, LinearGradientMode.Horizontal);
            e.Graphics.FillRectangle(grad, rect);

            TextRenderer.DrawText(
                e.Graphics,
                b.Text,
                b.Font,
                rect,
                fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
    }

    public static void Round(Control c, int r)
    {
        if (c.Width <= 0 || c.Height <= 0) return;
        int d = System.Math.Max(1, r);
        using var p = new GraphicsPath();
        p.AddArc(0, 0, d, d, 180, 90);
        p.AddArc(c.Width - d, 0, d, d, 270, 90);
        p.AddArc(c.Width - d, c.Height - d, d, d, 0, 90);
        p.AddArc(0, c.Height - d, d, d, 90, 90);
        p.CloseFigure();
        c.Region = new Region(p);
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
        stripe.Paint += (s, e) =>
        {
            Color[] c = { Cyan, Purple, Lime, Orange, Pink };
            int w = stripe.Width / c.Length;
            for (int i = 0; i < c.Length; i++)
            {
                using var b = new SolidBrush(c[i]);
                int width = i == c.Length - 1 ? stripe.Width - i * w : w;
                e.Graphics.FillRectangle(b, i * w, 0, System.Math.Max(1, width), stripe.Height);
            }
        };
        stripe.Resize += (s, e) => stripe.Invalidate();
        f.Controls.Add(stripe);
        stripe.BringToFront();
    }
}
