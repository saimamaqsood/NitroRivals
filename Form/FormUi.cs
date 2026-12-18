using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace NitroRivals.Forms;

/// <summary>Helpers so every screen has a cohesive modern racing look. Colours come from Theme.cs.</summary>
public static class FormUi
{
    public static readonly Color Bg = Theme.Background;
    public static readonly Color Field = Theme.Panel;
    public static readonly Color CardSurface = Color.FromArgb(17, 28, 45);
    public static readonly Color CardBorder = Color.FromArgb(30, 50, 74);
    public static readonly Color Border = Color.FromArgb(45, 62, 95);
    public static readonly Color Accent = Theme.Cyan;
    public static readonly Color AccentHover = Theme.CyanHover;
    public static readonly Color Cyan = Theme.Cyan;
    public static readonly Color Muted = Theme.Muted;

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
        f.ForeColor = Color.FromArgb(248, 250, 252);
        f.Font = new Font("Segoe UI", 10f, FontStyle.Regular);

        EnableDoubleBuffer(f);

        if (startMaximized)
            f.WindowState = FormWindowState.Maximized;

        AttachFullScreenToggle(f, width, height);
    }

    public static void EnableDoubleBuffer(Control control)
    {
        typeof(Control).GetProperty("DoubleBuffered",
            BindingFlags.NonPublic | BindingFlags.Instance)?
            .SetValue(control, true, null);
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
        if (form.Tag is bool) return;
        form.Tag = false;

        form.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.F11) return;
            e.Handled = true;

            bool isFull = form.Tag is true;
            if (!isFull)
            {
                form.FormBorderStyle = FormBorderStyle.None;
                form.WindowState = FormWindowState.Maximized;
                form.Tag = true;
            }
            else
            {
                form.FormBorderStyle = FormBorderStyle.Sizable;
                form.WindowState = FormWindowState.Normal;
                form.ClientSize = new Size(normalWidth, normalHeight);
                form.StartPosition = FormStartPosition.CenterScreen;
                form.Tag = false;
            }
        };
    }

    public static GraphicsPath CreateRoundedPath(Rectangle rect, int radius)
    {
        int d = Math.Max(1, radius * 2);
        var path = new GraphicsPath();
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void DrawRoundedBox(Graphics g, Rectangle bounds, int radius,
        Color fill, Color border, float borderWidth = 1.2f)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(bounds.X, bounds.Y,
            Math.Max(1, bounds.Width - 1), Math.Max(1, bounds.Height - 1));
        using var path = CreateRoundedPath(rect, radius);
        using var brush = new SolidBrush(fill);
        using var pen = new Pen(border, borderWidth);
        g.FillPath(brush, path);
        g.DrawPath(pen, path);
    }

    public static Panel AddRoundedCard(Control parent, int x, int y, int width, int height,
        int radius = 12, Color? fill = null, Color? border = null)
    {
        Color cardFill = fill ?? CardSurface;
        Color cardBorder = border ?? CardBorder;

        var card = new Panel
        {
            Location = new Point(x, y),
            Size = new Size(width, height),
            BackColor = Color.Transparent
        };
        EnableDoubleBuffer(card);
        card.Paint += (_, e) => DrawRoundedBox(e.Graphics, card.ClientRectangle, radius, cardFill, cardBorder);
        parent.Controls.Add(card);
        return card;
    }

    public static Label AddLabel(Control parent, string text, int x, int y,
        float size = 10f, bool bold = false, bool muted = false)
    {
        var l = new Label
        {
            Text = text,
            AutoSize = true,
            Location = new Point(x, y),
            Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular),
            ForeColor = muted ? Muted : Color.FromArgb(248, 250, 252)
        };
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
            ForeColor = Color.FromArgb(248, 250, 252),
            BorderStyle = BorderStyle.FixedSingle,
            UseSystemPasswordChar = password
        };
        parent.Controls.Add(t);
        return t;
    }

    public static TextBox AddRoundedTextBox(Control parent, int x, int y, int width,
        int height = 38, bool password = false, string? placeholder = null)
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

        wrapper.Paint += (_, e) =>
        {
            Color borderColor = focused ? Accent : Border;
            DrawRoundedBox(e.Graphics, wrapper.ClientRectangle, 8, Field, borderColor);
        };

        var box = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Field,
            ForeColor = Color.FromArgb(248, 250, 252),
            Location = new Point(12, Math.Max(4, (height - 20) / 2)),
            Width = Math.Max(40, width - 24),
            UseSystemPasswordChar = password
        };
        if (!string.IsNullOrEmpty(placeholder))
            box.PlaceholderText = placeholder;

        box.Enter += (_, _) => { focused = true; wrapper.Invalidate(); };
        box.Leave += (_, _) => { focused = false; wrapper.Invalidate(); };
        wrapper.Click += (_, _) => box.Focus();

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
            Width = width,
            Minimum = min,
            Maximum = max,
            Value = value,
            BackColor = Field,
            ForeColor = Color.FromArgb(248, 250, 252),
            BorderStyle = BorderStyle.FixedSingle
        };
        parent.Controls.Add(n);
        return n;
    }

    public static ComboBox AddCombo(Control parent, int x, int y, int width, bool customDraw = true)
    {
        var c = new ComboBox
        {
            Location = new Point(x, y),
            Width = width,
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = Field,
            ForeColor = Color.FromArgb(248, 250, 252),
            FlatStyle = FlatStyle.Flat
        };

        if (customDraw)
        {
            c.DrawMode = DrawMode.OwnerDrawFixed;
            c.ItemHeight = 30;
            c.DrawItem += (_, e) =>
            {
                if (e.Index < 0) return;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

                bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                Color bg = selected ? Color.FromArgb(26, 48, 76) : Field;

                using (var brush = new SolidBrush(bg))
                    e.Graphics.FillRectangle(brush, e.Bounds);

                using (var pen = new Pen(Accent, 1f))
                    e.Graphics.DrawRectangle(pen, e.Bounds.X, e.Bounds.Y,
                        e.Bounds.Width - 1, e.Bounds.Height - 1);

                string text = c.GetItemText(c.Items[e.Index]);
                TextRenderer.DrawText(
                    e.Graphics,
                    text,
                    new Font("Segoe UI", 10f, FontStyle.Bold),
                    new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 34, e.Bounds.Height),
                    Color.FromArgb(248, 250, 252),
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left);

                int cx = e.Bounds.Right - 16;
                int cy = e.Bounds.Y + e.Bounds.Height / 2;
                using var chevronPen = new Pen(Accent, 2f);
                e.Graphics.DrawLines(chevronPen, new[]
                {
                    new Point(cx - 4, cy - 2),
                    new Point(cx, cy + 2),
                    new Point(cx + 4, cy - 2)
                });
            };
        }

        parent.Controls.Add(c);
        return c;
    }

    public static Button AddButton(Control parent, string text, int x, int y, int width,
        int height = 38, bool primary = true)
    {
        Color baseColor = primary ? Accent : Field;
        Color hoverColor = primary ? AccentHover : Color.FromArgb(36, 50, 80);

        var b = new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(width, height),
            FlatStyle = FlatStyle.Flat,
            BackColor = baseColor,
            // cyan is bright, so the primary button gets dark text for readability
            ForeColor = primary ? Theme.Background : Color.FromArgb(248, 250, 252),
            Font = new Font("Segoe UI", 10f, primary ? FontStyle.Bold : FontStyle.Regular),
            Cursor = Cursors.Hand
        };
        b.FlatAppearance.BorderSize = primary ? 0 : 1;
        b.FlatAppearance.BorderColor = primary ? Accent : Border;
        b.FlatAppearance.MouseOverBackColor = hoverColor;
        b.FlatAppearance.MouseDownBackColor = primary ? Color.FromArgb(0, 170, 210) : Color.FromArgb(18, 26, 44);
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
            LinkColor = Cyan,
            ActiveLinkColor = Color.FromArgb(248, 250, 252),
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
            BorderStyle = BorderStyle.FixedSingle,
            GridColor = Border,
            EnableHeadersVisualStyles = false
        };
        g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(30, 41, 68);
        g.ColumnHeadersDefaultCellStyle.ForeColor = Cyan;
        g.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(30, 41, 68);
        g.ColumnHeadersDefaultCellStyle.SelectionForeColor = Cyan;
        g.DefaultCellStyle.BackColor = Field;
        g.DefaultCellStyle.ForeColor = Color.FromArgb(248, 250, 252);
        g.DefaultCellStyle.SelectionBackColor = Theme.Purple;
        g.DefaultCellStyle.SelectionForeColor = Color.FromArgb(248, 250, 252);
        parent.Controls.Add(g);
        return g;
    }

    public static void HideColumns(DataGridView grid, params string[] names)
    {
        foreach (string name in names)
            if (grid.Columns.Contains(name))
                grid.Columns[name]!.Visible = false;
    }

    public static void Header(DataGridView grid, string column, string text)
    {
        if (grid.Columns.Contains(column))
            grid.Columns[column]!.HeaderText = text;
    }

    public static System.Data.DataRow? SelectedRow(DataGridView grid) =>
        (grid.CurrentRow?.DataBoundItem as System.Data.DataRowView)?.Row;

    public static void Error(string message) =>
        MessageBox.Show(message, "Nitro Rivals", MessageBoxButtons.OK, MessageBoxIcon.Error);

    public static void Info(string message) =>
        MessageBox.Show(message, "Nitro Rivals", MessageBoxButtons.OK, MessageBoxIcon.Information);
}
