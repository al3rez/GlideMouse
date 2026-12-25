using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GlideMouse;

internal class DarkMenu : ToolStripProfessionalRenderer
{
    class Palette : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Color.FromArgb(46, 46, 46);
        public override Color MenuItemSelected => Color.FromArgb(75, 75, 75);
        public override Color MenuItemSelectedGradientBegin => MenuItemSelected;
        public override Color MenuItemSelectedGradientEnd => MenuItemSelected;
        public override Color MenuItemPressedGradientBegin => MenuItemSelected;
        public override Color MenuItemPressedGradientEnd => MenuItemSelected;
        public override Color MenuItemBorder => Color.FromArgb(90, 90, 90);
        public override Color MenuStripGradientBegin => Color.FromArgb(42, 42, 42);
        public override Color MenuStripGradientEnd => MenuStripGradientBegin;
        public override Color ImageMarginGradientBegin => ToolStripDropDownBackground;
        public override Color ImageMarginGradientMiddle => ToolStripDropDownBackground;
        public override Color ImageMarginGradientEnd => ToolStripDropDownBackground;
    }
    public DarkMenu() : base(new Palette()) { RoundedEdges = false; }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = Color.Gainsboro;
        base.OnRenderItemText(e);
    }
}
internal sealed class Section : GroupBox
{
    public Section()
    {
        DoubleBuffered = true;
        ForeColor = Color.Gainsboro;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        var g = e.Graphics;
        int top = Font.Height / 2 + 1;
        using var pen = new Pen(Color.FromArgb(90, 90, 90));
        g.DrawRectangle(pen, 0, top, Width - 1, Height - top - 1);
        TextRenderer.DrawText(g, Text, Font, new Point(6, 0), ForeColor, BackColor, TextFormatFlags.NoPrefix);
    }
}
internal class MousePicture : Control
{
    public int Style;
    public string Mode = "Side";
    public Touch[] Points = [];
    public MousePicture()
    {
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.ScaleTransform(Width / 222f, Height / 135f);
        bool white = Style is 0 or 2;
        Color high = white ? Color.White : Color.FromArgb(110, 110, 117), low = white ? Color.FromArgb(169, 170, 180) : Color.FromArgb(27, 27, 29);
        if (Mode == "Side")
        {
            for (int i = 0; i < 10; i++)
            {
                using var shadow = new SolidBrush(Color.FromArgb(12, 0, 0, 0));
                g.FillEllipse(shadow, 18 + i * 2, 83 + i / 3, 188 - 4 * i, 13 - i);
            }
            using var basePath = new GraphicsPath();
            basePath.AddBezier(6, 77, 62, 50, 167, 48, 216, 77);
            basePath.AddBezier(216, 77, 211, 91, 17, 91, 6, 77);
            using var shell = new LinearGradientBrush(new Rectangle(0, 54, 222, 34), Color.FromArgb(50, 50, 55), low, 90);
            g.FillPath(shell, basePath);
            using var path = new GraphicsPath();
            path.AddBezier(6, 77, 45, 33, 170, 32, 216, 77);
            path.AddBezier(216, 77, 215, 81, 212, 81, 208, 80);
            path.AddBezier(208, 80, 146, 58, 76, 58, 13, 80);
            path.AddBezier(13, 80, 8, 81, 6, 79, 6, 77);
            path.CloseFigure();
            using var fill = new LinearGradientBrush(new Rectangle(0, 42, 222, 41), high, low, 90);
            g.FillPath(fill, path);
            using var rim = new Pen(Color.FromArgb(150, high), 1.2f);
            g.DrawBezier(rim, 9, 76, 55, 35, 170, 36, 214, 76);
            using var under = new Pen(Color.FromArgb(38, 39, 44), 1.2f);
            g.DrawBezier(under, 13, 81, 74, 59, 148, 59, 209, 81);
            return;
        }
        using var outline = new GraphicsPath();
        outline.AddBezier(111, 3, 77, 3, 74, 25, 74, 66);
        outline.AddBezier(74, 66, 74, 111, 78, 132, 111, 132);
        outline.AddBezier(111, 132, 144, 132, 148, 111, 148, 66);
        outline.AddBezier(148, 66, 148, 25, 145, 3, 111, 3);
        using var face = new LinearGradientBrush(new Rectangle(70, 1, 80, 130), high, low, 20);
        g.FillPath(face, outline);
        if (Mode == "Base")
        {
            g.FillEllipse(Brushes.DimGray, 106, 37, 10, 16);
            g.FillRectangle(Brushes.DimGray, 82, 32, 3, 70);
            g.FillRectangle(Brushes.DimGray, 137, 32, 3, 70);
            g.FillRectangle(Brushes.ForestGreen, 124, 23, 4, 9);
            g.FillRectangle(Brushes.DimGray, 105, 106, 12, 4);
        }
        else
            foreach (var t in Points)
            {
                g.FillEllipse(Brushes.DodgerBlue, Math.Clamp(75 + (t.X + 1100) * 70 / 2358, 76, 136), Math.Clamp(4 + (1589 - t.Y) * 124 / 3636, 5, 119), 9, 9);
            }
    }
}
internal class ClassicCheck : CheckBox
{
    public ClassicCheck()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.Opaque | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Cursor = Cursors.Hand;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        int dim = Math.Max(12, (int)Font.Size), y = (Height - dim) / 2;
        Color color = Enabled ? Color.FromArgb(223, 223, 223) : Color.FromArgb(158, 158, 158);
        using var fill = new SolidBrush(Color.FromArgb(41, 41, 41));
        using var line = new Pen(Enabled ? Color.FromArgb(181, 181, 181) : Color.FromArgb(107, 107, 107));
        e.Graphics.FillRectangle(fill, 1, y + 1, dim - 1, dim - 1);
        e.Graphics.DrawRectangle(line, 0, y, dim - 1, dim - 1);
        if (Checked)
        {
            using var tick = new Pen(color, 1.4f);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.DrawLines(tick, new Point[] { new(2, y + dim / 2), new(dim * 2 / 5, y + dim - 3), new(dim - 2, y + 2) });
        }
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(dim + 4, 0, Width - dim - 4, Height), color, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(e.Graphics, ClientRectangle);
    }
}
internal class ClassicSlider : TrackBar
{
    public ClassicSlider()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.Opaque | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Cursor = Cursors.Hand;
    }
    protected override void OnValueChanged(EventArgs e)
    {
        base.OnValueChanged(e);
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        var g = e.Graphics;
        using var dark = new Pen(Color.FromArgb(32, 32, 32));
        using var shade = new Pen(Color.FromArgb(60, 60, 60));
        using var marker = new Pen(Enabled ? Color.Silver : Color.Gray);
        g.ScaleTransform(1, Height / 31f);
        int w = Width - 16;
        g.DrawLine(dark, 7, 11, Width - 7, 11);
        g.DrawLine(shade, 7, 13, Width - 7, 13);
        for (int i = 0; i <= 10; i++)
        {
            int xx = 8 + i * w / 10;
            g.DrawLine(marker, xx, 23, xx, 25);
        }
        int x = 8 + (int)((long)(Value - Minimum) * w / (Maximum - Minimum));
        using var handle = new SolidBrush(!Enabled ? Color.Gray : Focused ? Color.FromArgb(86, 177, 233) : Color.FromArgb(205, 205, 205));
        g.FillPolygon(handle, new Point[] { new(x - 5, 3), new(x + 5, 3), new(x + 5, 16), new(x, 21), new(x - 5, 16) });
    }
}
