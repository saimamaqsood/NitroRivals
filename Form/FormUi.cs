using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace NitroRivals.Forms;

/// <summary>Helpers so every screen has a cohesive modern racing look.</summary>
public static class FormUi
{
    public static readonly Color Bg = Color.FromArgb(11, 17, 32);          // Deep carbon navy
    public static readonly Color Field = Color.FromArgb(24, 34, 56);       // Elevated slate surface
    public static readonly Color Border = Color.FromArgb(45, 62, 95);      // Subtle panel/input border
    public static readonly Color Accent = Color.FromArgb(255, 90, 31);     // Vibrant racing orange
    public static readonly Color AccentHover = Color.FromArgb(255, 118, 62);
    public static readonly Color Cyan = Color.FromArgb(56, 189, 248);      // Electric cyan accent
    public static readonly Color Muted = Color.FromArgb(148, 163, 184);    // Clean slate secondary text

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

        if (startMaximized)
            f.WindowState = FormWindowState.Maximized;

        AttachFullScreenToggle(f, width, height);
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

    public static ComboBox AddCombo(Control parent, int x, int y, int width)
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
            ForeColor = Color.FromArgb(248, 250, 252),
            Font = new Font("Segoe UI", 10f, primary ? FontStyle.Bold : FontStyle.Regular),
            Cursor = Cursors.Hand
        };
        b.FlatAppearance.BorderSize = primary ? 0 : 1;
        b.FlatAppearance.BorderColor = primary ? Accent : Border;
        b.FlatAppearance.MouseOverBackColor = hoverColor;
        b.FlatAppearance.MouseDownBackColor = primary ? Color.FromArgb(215, 72, 20) : Color.FromArgb(18, 26, 44);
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
        g.DefaultCellStyle.SelectionBackColor = Accent;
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