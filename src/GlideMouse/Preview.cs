using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
namespace GlideMouse;

internal sealed partial class MainWindow
{
    void TestWindow()
    {
        using var dlg = new Form { Text = $"Magic Mouse {model} · Preview", Font = FontAt(15), StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(570, 355), BackColor = Bg, ForeColor = Fg, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false };
        L(dlg, "Live input from the connected Magic Mouse", 20, 14, 530, 25);
        var count = L(dlg, "", 20, 43, 530, 26);
        var live = L(dlg, "", 20, 72, 530, 25);
        live.ForeColor = Link;
        var panel = Put(dlg, new Section { Text = " Simulated contact report " }, 18, 108, 532, 181);
        L(panel, "Run the selected gesture with this profile. No input is sent.", 15, 26, 500, 25);
        var choose = SelectOne(panel, 15, 60, 360, [
            "Scroll down","Scroll sideways","Scroll while moving the mouse","Two-finger scroll",
            "One-finger tap","Two-finger tap","Three-finger tap","Center press",
            "Two-finger press","Wide two-finger press","Three-finger press","Swipe left","Swipe up with two fingers","Lift while scrolling","Double tap and drag"
        ], 0, _ => { });
        var result = L(panel, "", 15, 105, 500, 65);
        result.ForeColor = Link;
        B(panel, "Run", 391, 58, 119, () => result.Text = Simulate(p, choose.SelectedIndex), 31);
        B(dlg, "Close", 438, 303, 110, dlg.Close, 32);
        using var timer = new Timer { Interval = 125 };
        timer.Tick += (_, _) => { count.Text = raw?.ToString() ?? ""; live.Text = "Last input    " + last; };
        timer.Start();
        dlg.ShowDialog(this);
    }
    internal static string Simulate(Profile profile, int kind)
    {
        int n = kind switch
        {
            3 or 5 or 8 or 9 or 12 => 2,
            6 or 10 => 3,
            _ => 1
        };
        var log = new System.Collections.Generic.List<string>();
        int wheel = 0, horizontal = 0;
        var g = new Gestures((cmd, v) =>
        {
            if (cmd == Command.Wheel)
                wheel += v;
            else if (cmd == Command.Horizontal)
                horizontal += v;
            else
                log.Add(cmd.ToString());
        });
        bool tap = kind is 4 or 5 or 6 or 14;
        bool press = kind is >= 7 and <= 10;
        void Feed(int time, int dx, int dy, bool release = false)
        {
            var pts = release ? Array.Empty<Touch>() : Enumerable.Range(0, n).Select(i => new Touch(i, (i * 2 - n + 1) * (kind == 9 ? 710 : 230) + (tap && n == 1 ? -520 : 0) + dx, 600 + dy)).ToArray();
            g.Feed(new(10000 + time, press && !release ? 1 : 0, kind == 2 ? 6 : 0, 0, pts, kind == 13), profile);
        }
        Feed(0, 0, 0);
        for (int i = 1; i <= 8; i++)
        {
            int t = i * (kind is 11 or 12 || press || tap ? 10 : 26);
            int x = kind switch
            {
                1 => 100 * i,
                11 => -108 * i,
                _ => 0
            };
            int y = kind switch
            {
                0 or 2 or 3 or 13 => -135 * i,
                12 => 95 * i,
                _ => 0
            };
            Feed(t, x, y);
        }
        Feed(tap || press || kind is 11 or 12 ? 90 : 220, 0, 0, true);
        if (kind == 14)
        {
            Feed(210, 0, 0);
            Feed(230, 80, 0);
            Feed(250, 0, 0, true);
        }
        for (int i = 1; i < 30; i++)
            g.Tick(10250 + 10 * i, profile);
        if (wheel != 0)
            log.Add($"Vertical wheel  {wheel:+#;-#}");
        if (horizontal != 0)
            log.Add($"Horizontal wheel  {horizontal:+#;-#}");
        if (log.Count > 0)
            return string.Join("   →   ", log);
        if (press && !profile.Remap)
            return "Native primary click";
        return "No action for this input with the current settings.";
    }
}
