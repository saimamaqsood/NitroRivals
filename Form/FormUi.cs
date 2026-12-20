using System;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace NitroRivals.Forms;

/// <summary>Helpers so every screen has a cohesive HUD/glass racing look. Colours come from Theme.cs.</summary>
public static class FormUi
{
    public static readonly Color Bg = Theme.Background;
    public static readonly Color Field = Theme.FieldFill;
    public static readonly Color CardSurface = Theme.CardSurface;
    public static readonly Color CardBorder = Theme.CardBorder;
    public static readonly Color Border = Theme.FieldBorder;
    public static readonly Color Accent = Theme.Cyan;
    public static readonly Color AccentHover = Theme.CyanHover;
    public static readonly Color Cyan = Theme.Cyan;
    public static readonly Color Muted = Theme.Muted;

    private static readonly Font BaseFont = new("Segoe UI", 10f, FontStyle.Regular);
    private static readonly Font BoldFont = new("Segoe UI", 10f, FontStyle.Bold);
    private static readonly Font InputFont = new("Segoe UI", 10.5f, FontStyle.Regular);
    private static readonly Font NumericFont = new("Segoe UI Semibold", 10f, FontStyle.Regular);
    private static readonly Font ComboFont = new("Segoe UI", 10f, FontStyle.Regular);
    private static readonly Font ComboSelectedFont = new("Segoe UI", 10f, FontStyle.Bold);
    private static readonly Font ButtonFont = new("Segoe UI Semibold", 10f, FontStyle.Bold);
    private static readonly Font GridHeaderFont = new("Segoe UI Semibold", 9.8f, FontStyle.Bold);
    private static readonly Font GridCellFont = new("Segoe UI", 9.6f, FontStyle.Regular);

    private sealed class FullScreenState
    {
        public bool IsFullScreen;
        public FormWindowState PreviousWindowState;
        public Point PreviousLocation;
    }

    private static readonly ConditionalWeakTable<Form, FullScreenState> FullScreenStates = new();

    public static void Setup(Form f, string title, int width, int height, bool startMaximized = false)
    {
        f.Text = title;
        f.ClientSize = new Size(width, height);
        f.StartPosition = FormStartPosition.CenterScreen;
        f.FormBorderStyle = FormBorderStyle.Sizable;
        f.ControlBox = true;
        f.MinimizeBox = true;
        f.MaximizeBox = true;
        f.KeyPreview = true;
        f.BackColor = Bg;
        f.ForeColor = Theme.Text;
        f.Font = BaseFont;

        EnableDoubleBuffer(f);

        if (startMaximized)
            f.WindowState = FormWindowState.Maximized;

        AttachFullScreenToggle(f, width, height);
    }

    public static void EnableDoubleBuffer(Control control)
    {
        try
        {
            typeof(Control).GetProperty("DoubleBuffered",
                BindingFlags.NonPublic | BindingFlags.Instance)?
                .SetValue(control, true, null);
        }
        catch { /* ignore if restricted */ }
    }

    public static void CenterControlsOnResize(Form form, int designWidth, int designHeight)
    {
        if (form.Controls.Count == 0) return;

        var initialLocations = form.Controls
            .Cast<Control>()
            .ToDictionary(c => c, c => c.Location);

        void Realign()
        {
            if (form.WindowState == FormWindowState.Minimized) return;

            int offsetX = Math.Max(0, (form.ClientSize.Width - designWidth) / 2);
            int offsetY = Math.Max(0, (form.ClientSize.Height - designHeight) / 2);

            foreach (var kvp in initialLocations)
            {
                kvp.Key.Location = new Point(kvp.Value.X + offsetX, kvp.Value.Y + offsetY);
            }
        }

        form.Shown += (_, _) => Realign();
        form.Resize += (_, _) => Realign();
    }

    private static void AttachFullScreenToggle(Form form, int normalWidth, int normalHeight)
    {
        if (FullScreenStates.TryGetValue(form, out _)) return;

        var state = new FullScreenState
        {
            IsFullScreen = false,
            PreviousWindowState = form.WindowState,
            PreviousLocation = form.Location
        };
        FullScreenStates.Add(form, state);

        form.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.F11) return;
            e.Handled = true;

            if (!state.IsFullScreen)
            {
                state.PreviousWindowState = form.WindowState;
                state.PreviousLocation = form.Location;
                form.FormBorderStyle = FormBorderStyle.None;
                form.WindowState = FormWindowState.Maximized;
                state.IsFullScreen = true;
            }
            else
            {
                form.FormBorderStyle = FormBorderStyle.Sizable;
                form.WindowState = state.PreviousWindowState == FormWindowState.Maximized
                    ? FormWindowState.Normal
                    : state.PreviousWindowState;
                form.ClientSize = new Size(normalWidth, normalHeight);

                Rectangle workingArea = Screen.FromControl(form).WorkingArea;
                int x = workingArea.Left + Math.Max(0, (workingArea.Width - form.Width) / 2);
                int y = workingArea.Top + Math.Max(0, (workingArea.Height - form.Height) / 2);
                form.Location = new Point(x, y);

                state.IsFullScreen = false;
            }
        };
    }

    public static GraphicsPath CreateRoundedPath(Rectangle rect, int radius) =>
        Theme.CreateRoundPath(rect, radius);

    public static void DrawRoundedBox(Graphics g, Rectangle bounds, int radius,
        Color fill, Color border, float borderWidth = 1.2f, bool accentGradient = false)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(bounds.X, bounds.Y,
            Math.Max(1, bounds.Width - 1), Math.Max(1, bounds.Height - 1));
        using var path = Theme.CreateRoundPath(rect, radius);
        using var brush = new SolidBrush(fill);
        g.FillPath(brush, path);

        if (accentGradient)
        {
            using var grad = new LinearGradientBrush(rect, Theme.Cyan, Theme.Purple, 45f);
            using var pen = new Pen(grad, Math.Max(1.5f, borderWidth));
            g.DrawPath(pen, path);
        }
        else
        {
            using var pen = new Pen(border, borderWidth);
            g.DrawPath(pen, path);
        }
    }

    public static Panel AddRoundedCard(Control parent, int x, int y, int width, int height,
        int radius = 14, Color? fill = null, Color? border = null, bool accentBorder = false)
    {
        Color cardFill = fill ?? Color.FromArgb(228, CardSurface);
        Color cardBorder = border ?? CardBorder;

        var card = new Panel
        {
            Location = new Point(x, y),
            Size = new Size(width, height),
            BackColor = Color.Transparent
        };
        EnableDoubleBuffer(card);
        card.Paint += (_, e) => DrawRoundedBox(e.Graphics, card.ClientRectangle, radius, cardFill, cardBorder, 1.2f, accentBorder);
        card.Resize += (_, _) => card.Invalidate();
        parent.Controls.Add(card);
        return card;
    }

    public static Label AddLabel(Control parent, string text, int x, int y,
        float size = 10f, bool bold = false, bool muted = false)
    {
        Font font = Math.Abs(size - 10f) < 0.01f
            ? (bold ? BoldFont : BaseFont)
            : new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular);

        var l = new Label
        {
            Text = text,
            AutoSize = true,
            Location = new Point(x, y),
            BackColor = Color.Transparent,
            Font = font,
            ForeColor = muted ? Muted : Theme.Text
        };
        if (!ReferenceEquals(font, BaseFont) && !ReferenceEquals(font, BoldFont))
            l.Disposed += (_, _) => font.Dispose();

        parent.Controls.Add(l);
        return l;
    }

    public static TextBox AddTextBox(Control parent, int x, int y, int width = 280, bool password = false)
    {
        var t = new TextBox
        {
            Location = new Point(x, y),
            Width = width,
            BackColor = Field,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            UseSystemPasswordChar = password
        };
        parent.Controls.Add(t);
        return t;
    }

    public static TextBox AddRoundedTextBox(Control parent, int x, int y, int width,
        int height = 40, bool password = false, string? placeholder = null)
    {
        bool focused = false;
        var wrapper = new Panel
        {
            Location = new Point(x, y),
            Size = new Size(width, height),
            BackColor = Color.Transparent,
            Cursor = Cursors.IBeam
        };
        EnableDoubleBuffer(wrapper);

        var box = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Field,
            ForeColor = Theme.Text,
            Font = InputFont,
            Location = new Point(14, 10),
            Width = Math.Max(40, width - 28),
            UseSystemPasswordChar = password
        };
        if (!string.IsNullOrEmpty(placeholder))
            box.PlaceholderText = placeholder;

        void CenterBox()
        {
            box.Left = 14;
            box.Width = Math.Max(40, wrapper.Width - 28);
            box.Top = Math.Max(6, (wrapper.Height - box.PreferredHeight) / 2);
        }

        wrapper.Paint += (_, e) =>
        {
            Color borderColor = focused ? Accent : Border;
            float borderWidth = focused ? 1.5f : 1f;
            DrawRoundedBox(e.Graphics, wrapper.ClientRectangle, 8, Field, borderColor, borderWidth);
        };

        box.Enter += (_, _) => { focused = true; wrapper.Invalidate(); };
        box.Leave += (_, _) => { focused = false; wrapper.Invalidate(); };
        wrapper.Click += (_, _) => box.Focus();
        wrapper.SizeChanged += (_, _) => { CenterBox(); wrapper.Invalidate(); };
        wrapper.HandleCreated += (_, _) => CenterBox();
        CenterBox();

        wrapper.Controls.Add(box);
        parent.Controls.Add(wrapper);
        return box;
    }

    public static NumericUpDown AddNumeric(Control parent, int x, int y, int width,
        int min, int max, int value)
    {
        var n = new NumericUpDown
        {
            Location = new Point(x, y),
            Size = new Size(width, 36),
            Minimum = min,
            Maximum = max,
            Value = Math.Clamp(value, min, max),
            BackColor = Field,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = NumericFont
        };
        parent.Controls.Add(n);
        return n;
    }

    public static ComboBox AddCombo(Control parent, int x, int y, int width, bool customDraw = true)
    {
        var c = new ComboBox
        {
            Location = new Point(x, y),
            Size = new Size(width, 36),
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = Field,
            ForeColor = Theme.Text,
            FlatStyle = FlatStyle.Flat
        };

        if (customDraw)
        {
            c.DrawMode = DrawMode.OwnerDrawFixed;
            c.ItemHeight = 30;
            c.DrawItem += (_, e) =>
            {
                if (e.Index < 0) return;
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

                bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                Color bg = selected ? ColorTranslator.FromHtml("#0B4F6C") : Field;

                using (var brush = new SolidBrush(bg))
                    g.FillRectangle(brush, e.Bounds);

                string text = c.GetItemText(c.Items[e.Index]) ?? string.Empty;
                Font font = selected ? ComboSelectedFont : ComboFont;
                TextRenderer.DrawText(
                    g,
                    text,
                    font,
                    new Rectangle(e.Bounds.X + 10, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 20), e.Bounds.Height),
                    selected ? Theme.CyanHover : Theme.Text,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            };
        }

        parent.Controls.Add(c);
        return c;
    }

    public static Button AddButton(Control parent, string text, int x, int y, int width,
        int height = 44, bool primary = true)
    {
        var b = new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(width, height),
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Font = ButtonFont
        };
        b.FlatAppearance.BorderSize = 0;

        if (primary)
            Theme.StyleGradientButton(b, Theme.Cyan, Theme.TealGlow, Theme.Background, radius: 10, showChevron: false);
        else
            Theme.StyleButton(b, Field, Theme.Text, Theme.PurpleHover);

        parent.Controls.Add(b);
        return b;
    }

    public static LinkLabel AddLink(Control parent, string text, int x, int y)
    {
        var l = new LinkLabel
        {
            Text = text,
            AutoSize = true,
            Location = new Point(x, y),
            BackColor = Color.Transparent,
            LinkColor = Cyan,
            ActiveLinkColor = Theme.Orange,
            VisitedLinkColor = Cyan
        };
        parent.Controls.Add(l);
        return l;
    }

    public static DataGridView AddGrid(Control parent, int x, int y, int width, int height)
    {
        var g = new DataGridView
        {
            Location = new Point(x, y),
            Size = new Size(width, height),
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = Field,
            BorderStyle = BorderStyle.None,
            GridColor = CardBorder,
            EnableHeadersVisualStyles = false
        };
        EnableDoubleBuffer(g);

        g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        g.ColumnHeadersDefaultCellStyle.BackColor = Theme.TitleBar;
        g.ColumnHeadersDefaultCellStyle.ForeColor = Cyan;
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.TitleBar;
        g.ColumnHeadersDefaultCellStyle.SelectionForeColor = Cyan;
        g.ColumnHeadersDefaultCellStyle.Font = GridHeaderFont;
        g.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 6, 8, 6);
        g.ColumnHeadersHeight = 40;

        g.DefaultCellStyle.BackColor = Field;
        g.DefaultCellStyle.ForeColor = Theme.Text;
        g.DefaultCellStyle.SelectionBackColor = ColorTranslator.FromHtml("#0B4F6C");
        g.DefaultCellStyle.SelectionForeColor = Theme.Text;
        g.DefaultCellStyle.Font = GridCellFont;
        g.DefaultCellStyle.Padding = new Padding(8, 4, 8, 4);
        g.AlternatingRowsDefaultCellStyle.BackColor = CardSurface;
        g.RowTemplate.Height = 36;

        parent.Controls.Add(g);
        return g;
    }

    public static void HideColumns(DataGridView grid, params string[] names)
    {
        foreach (string name in names)
            if (grid.Columns.Contains(name))
                grid.Columns[name]!.Visible = false;
    }

    public static void Header(DataGridView grid, string column, string text, float? weight = null)
    {
        if (grid.Columns[column] is not { } item) return;
        item.HeaderText = text;
        if (weight.HasValue) item.FillWeight = weight.Value;
    }

    public static DataRow? SelectedRow(DataGridView grid)
    {
        if (grid.CurrentRow?.DataBoundItem is DataRowView drv)
            return drv.Row;
        if (grid.SelectedRows.Count > 0 && grid.SelectedRows[0].DataBoundItem is DataRowView selected)
            return selected.Row;
        return null;
    }

    public static void Error(string message)
    {
        Form? owner = Form.ActiveForm;
        if (owner != null)
            ThemedDialog.Show(owner, "ERROR", message, Theme.Orange, "OK");
        else
            MessageBox.Show(message, "Nitro Rivals", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    public static void Info(string message, string title = "INFO")
    {
        Form? owner = Form.ActiveForm;
        if (owner != null)
            ThemedDialog.Show(owner, title, message, Theme.Cyan, "OK");
        else
            MessageBox.Show(message, "Nitro Rivals", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
