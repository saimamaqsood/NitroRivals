namespace NitroRivals.Forms;

public static class MenuStyle
{
    public static void Apply(Form f)
    {
        f.BackColor = Theme.Background;
        Theme.AddStripe(f);

        Color[] fill  = { Theme.Cyan, Theme.Purple, Theme.Lime, Theme.Orange, Theme.Pink };
        Color[] hover = { Theme.CyanHover, Theme.PurpleHover,
                          ControlPaint.Light(Theme.Lime), Theme.OrangeHover,
                          ControlPaint.Light(Theme.Pink) };

        // Buttons in reading order: top to bottom, then left to right
        var buttons = f.Controls.OfType<Button>()
            .OrderBy(b => b.Top).ThenBy(b => b.Left).ToList();

        int i = 0;
        foreach (var b in buttons)
        {
            if (b.Text.Contains("logout", StringComparison.OrdinalIgnoreCase))
            {
                Theme.StyleButton(b, Theme.Panel, Theme.Pink, Color.FromArgb(27, 37, 71));
                b.FlatAppearance.BorderSize = 1;
                b.FlatAppearance.BorderColor = Theme.Pink;
                continue;
            }

            int k = i % fill.Length;
            // purple is dark, so it gets white text; the bright colours get dark text
            Color text = k == 1 ? Theme.Text : Theme.Background;
            Theme.StyleButton(b, fill[k], text, hover[k]);
            i++;
        }

        // Texts
        foreach (var l in f.Controls.OfType<Label>())
        {
            if (l.Text.Contains("MAIN MENU", StringComparison.OrdinalIgnoreCase))
                l.ForeColor = Theme.Cyan;
            else if (l.Text.StartsWith("Coins", StringComparison.OrdinalIgnoreCase))
                l.ForeColor = Theme.Lime;
            else if (l.Text.StartsWith("Welcome", StringComparison.OrdinalIgnoreCase))
                l.ForeColor = Theme.Orange;
        }
    }
}