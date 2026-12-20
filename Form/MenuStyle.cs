using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace NitroRivals.Forms;

public static class MenuStyle
{
    private static readonly ConditionalWeakTable<Form, object> HookedForms = new();

    public static void Apply(Form f)
    {
        f.BackColor = Theme.Background;
        FormUi.EnableDoubleBuffer(f);
        Theme.AddStripe(f);

        if (!HookedForms.TryGetValue(f, out _))
        {
            HookedForms.Add(f, new object());
            f.Paint += OnFormPaint;
            f.Resize += OnFormResize;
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

        var allControls = GetAllControls(f).ToList();

        // Buttons in reading order: top to bottom, then left to right
        var buttons = allControls.OfType<Button>()
            .Where(b => !string.Equals(b.Tag as string, "skip-menustyle", StringComparison.OrdinalIgnoreCase))
            .OrderBy(GetScreenTop)
            .ThenBy(GetScreenLeft)
            .ToList();

        int i = 0;
        foreach (var b in buttons)
        {
            if (b.Text.Contains("logout", StringComparison.OrdinalIgnoreCase))
            {
                Theme.StyleButton(b, Theme.FieldFill, Theme.Pink, ColorTranslator.FromHtml("#2B1A33"));
                b.FlatAppearance.BorderSize = 1;
                b.FlatAppearance.BorderColor = Theme.Pink;
                continue;
            }

            int k = i % fill.Length;
            // Purple is dark, so it gets white text; bright neon colors get dark text
            Color text = k == 1 ? Theme.Text : Theme.Background;
            Theme.StyleGradientButton(b, fill[k], hover[k], text, radius: 10, showChevron: true);
            b.Font = new Font("Segoe UI Semibold", 11.5f, FontStyle.Bold);
            i++;
        }

        // Texts
        foreach (var l in allControls.OfType<Label>())
        {
            if (l.Text.Contains("MAIN MENU", StringComparison.OrdinalIgnoreCase))
                l.ForeColor = Theme.Cyan;
            else if (l.Text.StartsWith("Coins", StringComparison.OrdinalIgnoreCase))
                l.ForeColor = Theme.Lime;
            else if (l.Text.StartsWith("Welcome", StringComparison.OrdinalIgnoreCase)
                     || l.Text.StartsWith("DRIVER", StringComparison.OrdinalIgnoreCase)
                     || l.Text.StartsWith("ADMINISTRATOR", StringComparison.OrdinalIgnoreCase))
                l.ForeColor = Theme.Orange;
        }
    }

    private static void OnFormPaint(object? sender, PaintEventArgs e)
    {
        if (sender is Form f)
            Theme.DrawHudGrid(e.Graphics, f.ClientRectangle);
    }

    private static void OnFormResize(object? sender, EventArgs e)
    {
        if (sender is Form f)
            f.Invalidate();
    }

    private static IEnumerable<Control> GetAllControls(Control root)
    {
        foreach (Control c in root.Controls)
        {
            yield return c;
            foreach (Control child in GetAllControls(c))
                yield return child;
        }
    }

    private static int GetScreenTop(Control c) => c.Parent?.PointToScreen(c.Location).Y ?? c.Top;
    private static int GetScreenLeft(Control c) => c.Parent?.PointToScreen(c.Location).X ?? c.Left;
}