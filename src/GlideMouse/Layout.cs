using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace GlideMouse;

internal sealed partial class MainWindow
{
    const int BaseWidth = 954, BaseHeight = 691;
    readonly Dictionary<Control, Rectangle> positions = new();
    readonly Dictionary<int, Font> fonts = new();
    bool reflowing;
    bool ready;
    Font FontAt(int px)
    {
        if (!fonts.TryGetValue(px, out var font))
        {
            font = new Font("Segoe UI", px, FontStyle.Regular, GraphicsUnit.Pixel);
            fonts.Add(px, font);
        }
        return font;
    }

    // Keep the reference rectangles independent from Windows' automatic DPI transforms.
    // Recompute every edge from the original coordinates so dragging never accumulates rounding.
    void SetupSize()
    {
        var area = Screen.FromControl(this).WorkingArea;
        double dpi = Math.Clamp(DeviceDpi / 96d, 1, 3);
        var frame = SizeFromClientSize(Size.Empty);
        var maxW = Math.Max(720, area.Width - frame.Width - 24);
        var maxH = Math.Max(470, area.Height - frame.Height - 24);
        MinimumSize = SizeFromClientSize(new Size(Math.Min(maxW, BaseWidth), Math.Min(maxH, BaseHeight)));
        ClientSize = new Size(Math.Min(maxW, (int)(1070 * (1 + 0.60 * (dpi - 1)))),
            Math.Min(maxH, (int)(759 * (1 + 0.60 * (dpi - 1)))));
    }
    protected override void OnClientSizeChanged(EventArgs e)
    {
        base.OnClientSizeChanged(e);
        if (ready && WindowState != FormWindowState.Minimized)
            Reflow();
    }
    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        if (ready)
            BeginInvoke(Reflow);
    }
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Reflow();
    }
    void Reflow()
    {
        if (!ready || reflowing || IsDisposed || ClientSize.Width == 0 || ClientSize.Height == 0)
            return;
        reflowing = true;
        SuspendLayout();
        try
        {
            double sx = ClientSize.Width / (double)BaseWidth;
            double sy = ClientSize.Height / (double)BaseHeight;
            int px = Math.Clamp((int)Math.Round(Math.Min(sx * 11.9, sy * 13.5)), 11, 24);
            var font = FontAt(px);
            if (!ReferenceEquals(Font, font))
                Font = font;
            int X(int x) => (int)Math.Round(x * sx);
            int Y(int y) => (int)Math.Round(y * sy);
            foreach (var (control, b) in positions)
            {
                if (control.IsDisposed)
                    continue;
                int x = X(b.Left), y = Y(b.Top), w = X(b.Right) - x, h = Y(b.Bottom) - y;
                if (control is MenuStrip strip)
                {
                    strip.Font = font;
                    foreach (ToolStripItem item in strip.Items)
                        item.Font = font;
                    strip.Height = Math.Max(h, font.Height + 7);
                    continue;
                }
                if (control is ComboBox cb)
                {
                    cb.ItemHeight = font.Height + 2;
                    y += (h - cb.PreferredHeight) / 2;
                }
                if (control is MousePicture)
                {
                    int height = Math.Min((int)(w * 135.0 / 222), h);
                    int width = Math.Min(w, (int)(height * 222.0 / 135));
                    x += (w - width) / 2;
                    y += (h - height) / 2;
                    w = width;
                    h = height;
                }
                control.SetBounds(x, y, w, h);
            }
        }
        finally
        {
            ResumeLayout(true);
            reflowing = false;
            Invalidate(true);
        }
    }
    // Hidden native dropdowns ignore WM_PRINT. Render their selected text
    // from the actual controls when exporting the sample window.
    internal void DrawDropDowns(Bitmap client)
    {
        using var g = Graphics.FromImage(client);
        foreach (var c in positions.Keys)
        {
            if (c is not ComboBox combo)
                continue;
            var bounds = combo.Bounds;
            bounds.Offset(combo.Parent!.Location);
            using var fill = new SolidBrush(combo.BackColor);
            g.FillRectangle(fill, bounds);
            var arrow = new Rectangle(bounds.Right - bounds.Height, bounds.Top, bounds.Height, bounds.Height);
            using var button = new SolidBrush(Color.FromArgb(36, 36, 36));
            g.FillRectangle(button, arrow);
            var x = arrow.Left + arrow.Width / 2;
            var y = arrow.Top + arrow.Height / 2;
            g.FillPolygon(Brushes.Gainsboro, new Point[] { new(x - 4, y - 2), new(x + 4, y - 2), new(x, y + 2) });
            bounds.Width -= arrow.Width;
            TextRenderer.DrawText(g, combo.SelectedItem?.ToString(), combo.Font, bounds, combo.ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }
    // Called by offscreen layout tests. Keep controls within their parent and reject
    // collisions between sibling controls, including native, font-sized combo boxes.
    internal List<string> CheckLayout()
    {
        var errors = new List<string>();
        void Check(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                if (!parent.ClientRectangle.Contains(child.Bounds))
                    errors.Add($"Outside {parent.Text}: {child.Text} {child.Bounds}");
                foreach (Control other in parent.Controls)
                {
                    if (ReferenceEquals(child, other))
                        break;
                    var overlap = Rectangle.Intersect(child.Bounds, other.Bounds);
                    if (overlap.Width > 0 && overlap.Height > 0)
                        errors.Add($"{child.Text} collides with {other.Text} in {parent.Text}: {overlap}");
                }
                if (child is ComboBox combo && (combo.Height < combo.Font.Height || combo.SelectedIndex < 0))
                    errors.Add($"Invalid dropdown {combo.SelectedIndex} at {combo.Bounds}");
                if (child is ClassicCheck)
                {
                    int width = TextRenderer.MeasureText(child.Text, child.Font).Width + 4 + Math.Max(12, (int)child.Font.Size);
                    if (width > child.Width)
                        errors.Add($"Short checkbox for {child.Text} by {width - child.Width}px");
                }
                if (child is Section)
                    Check(child);
            }
        }
        Check(this);
        return errors;
    }
}
