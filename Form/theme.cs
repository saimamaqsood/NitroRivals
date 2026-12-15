using System.Drawing;
using System.Windows.Forms;

namespace NitroRivals.Forms;

/// <summary>Single place for the "All Colours" palette. Change a colour here and the whole app follows.</summary>
public static class Theme
{
    public static readonly Color Background = ColorTranslator.FromHtml("#080D1A");
    public static readonly Color TitleBar   = ColorTranslator.FromHtml("#0D1428");
    public static readonly Color Panel      = ColorTranslator.FromHtml("#121A33");
    public static readonly Color Text       = Color.White;
    public static readonly Color Muted      = ColorTranslator.FromHtml("#8A96B2");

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

    public static void Round(Control c, int r)
    {
        if (c.Width <= 0 || c.Height <= 0) return;
        var p = new System.Drawing.Drawing2D.GraphicsPath();
        p.AddArc(0, 0, r, r, 180, 90);
        p.AddArc(c.Width - r, 0, r, r, 270, 90);
        p.AddArc(c.Width - r, c.Height - r, r, r, 0, 90);
        p.AddArc(0, c.Height - r, r, r, 90, 90);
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
        stripe.Paint += (s, e) =>
        {
            Color[] c = { Cyan, Purple, Lime, Orange, Pink };
            int w = stripe.Width / c.Length;
            for (int i = 0; i < c.Length; i++)
            {
                using var b = new SolidBrush(c[i]);
                int width = i == c.Length - 1 ? stripe.Width - i * w : w;
                e.Graphics.FillRectangle(b, i * w, 0, width, stripe.Height);
            }
        };
        stripe.Resize += (s, e) => stripe.Invalidate();
        f.Controls.Add(stripe);
        stripe.BringToFront();
    }
}