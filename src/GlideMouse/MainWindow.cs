using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Threading;
using Timer = System.Windows.Forms.Timer;

namespace GlideMouse;

internal sealed partial class MainWindow : Form
{
    static readonly Color Bg = Color.FromArgb(51, 51, 51), Fg = Color.FromArgb(225, 225, 225), Link = Color.FromArgb(75, 183, 245);
    const string Needs = "Options marked * are saved and can be tested in Preview. Apple’s Windows driver sends wheel and button events but does not expose individual contacts or lift state.";
    Profile connected;
    Profile p = null!;
    int model = 2015;
    bool LiveWindows => model == 2015 && apple;
    const string Mark = " *";
    readonly ToolTip tips = new() { AutoPopDelay = 15000, InitialDelay = 350, ReshowDelay = 100 };
    MousePicture picture = null!;
    readonly Timer tick = new() { Interval = 125 }, save = new() { Interval = 250 };
    readonly bool preview;
    readonly NotifyIcon? tray;
    readonly Timer debounce = new() { Interval = 400 };
    readonly MouseStream? raw;
    Navigation nav = new();
    Label activity = null!, driver = null!, version = null!, connection = null!, status = null!, deviceName = null!;
    bool quitting, paused, loading, apple, saveFailed;
    string name = "", stack = "", fileVersion = "", last = "Waiting for input";

    public EventWaitHandle? OnOpen;
    internal bool ListenerReady => raw != null;
    internal bool DriverReady => apple && raw?.TargetPresent() == true;
    public MainWindow(bool render, bool smoke = false)
    {
        preview = render;
        connected = render || smoke ? new Profile() : Profile.Load();
        p = connected;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.None;
        SuspendLayout();
        BackColor = Bg;
        ForeColor = Fg;
        Font = FontAt(12);
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        SetupSize();
        Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        StartPosition = FormStartPosition.CenterScreen;
        Text = "GlideMouse  1.0.0 RC 1";
        if (render)
            (name, stack, fileVersion, apple) = ("Magic Mouse 2", "Apple Wireless Mouse", "6.1.7700.0", true);
        else
            Identify();
        Build();
        ResumeLayout(true);
        ready = true;
        Reflow();
        if (render)
            return;
        debounce.Tick += (_, _) => { debounce.Stop(); RefreshDevice(); };
        try
        {
            raw = new MouseStream();
            if (!smoke)
                raw.Report += Input;
            raw.DevicesChanged += ScheduleRefresh;
        }
        catch (System.ComponentModel.Win32Exception) { last = "Input unavailable"; }
        if (smoke)
        {
            _ = Handle;
            return;
        }
        var ctx = new ContextMenuStrip { Renderer = new DarkMenu() };
        ctx.Items.Add("Open GlideMouse", null, (_, _) => Open());
        ctx.Items.Add("Pause or resume gestures", null, (_, _) => Pause());
        ctx.Items.Add("Exit", null, (_, _) => Quit());
        tray = new NotifyIcon { Text = "GlideMouse", Icon = Icon, ContextMenuStrip = ctx, Visible = true };
        tray.DoubleClick += (_, _) => Open();
        save.Tick += (_, _) => Save();
        tick.Tick += (_, _) => UpdateStatus();
        _ = Handle;
        tick.Start();
    }
    void Open()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }
    void Quit()
    {
        quitting = true;
        Close();
        Application.ExitThread();
    }
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (save.Enabled || saveFailed)
            Save();
        if (!quitting && e.CloseReason == CloseReason.UserClosing && connected.Tray)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnFormClosing(e);
        if (!e.Cancel)
            Application.ExitThread();
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ready = false;
            tick.Dispose();
            debounce.Dispose();
            save.Dispose();
            tips.Dispose();
            tray?.ContextMenuStrip?.Dispose();
            tray?.Dispose();
            raw?.Dispose();
            foreach (var font in fonts.Values)
                font.Dispose();
            fonts.Clear();
        }
        base.Dispose(disposing);
    }
    void Pause()
    {
        paused = !paused;
        nav = new();
        UpdateStatus();
    }
    void Input(WheelReport report)
    {
        var (buttons, v, h) = report;
        if (v != 0)
            last = v > 0 ? "Scroll up" : "Scroll down";
        else if (h != 0)
            last = h > 0 ? "Scroll right" : "Scroll left";
        else if (buttons != 0)
            last = "Button activity";
        if (paused || !apple || debounce.Enabled || v == 0 && h == 0)
            return;
        if (Output.Modified || Form.ActiveForm != null)
        {
            nav = new();
            return;
        }
        if (nav.Feed(Environment.TickCount64, v, h, connected, Output.Down((int)Keys.F8)) is Command cmd)
        {
            last = cmd switch
            {
                Command.PrevDesk => "Previous desktop",
                Command.NextDesk => "Next desktop",
                Command.TaskView => "Task View",
                _ => cmd.ToString()
            };
            if (!Output.Send(cmd))
                last = "Shortcut blocked";
        }
    }
    void UpdateStatus()
    {
        if (OnOpen?.WaitOne(0) == true)
            Open();
        tick.Interval = Visible ? 125 : 450;
        string state = raw == null ? "Input unavailable" : paused ? "Gestures paused" : apple ? "Apple driver" : "Waiting for Apple driver";
        if (tray != null && tray.Text != "GlideMouse · " + state)
            tray.Text = "GlideMouse · " + state;
        if (!Visible)
            return;
        activity.Text = model != 2015 ? "Preview only" : paused ? "Gestures paused" : last;
        status.Text = saveFailed ? "Profile could not be saved. Try Settings > Save profile." :
            model != 2015 ? $"{model} preview only    |    Live settings stay on the 2015 profile" :
            !apple || paused || raw == null ? state + "    |    * Preview only" :
            $"* Preview only    |    Apple driver    ·    Vertical {raw.Vertical}    ·    Horizontal {raw.Horizontal}";
    }
    void ScheduleRefresh()
    {
        nav = new();
        debounce.Stop();
        debounce.Start();
    }
    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (ready && !preview && m.Msg == 0x218 && m.WParam == 18)
            ScheduleRefresh();
    }
    void Identify()
    {
        try
        {
            (name, stack, fileVersion, apple) = SystemMouse.Identify();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            (name, stack, fileVersion, apple) = ("Magic Mouse 2", "Device unavailable", "", false);
        }
    }
    void RefreshDevice()
    {
        if (preview || IsDisposed)
            return;
        nav = new();
        Identify();
        Rebuild();
        UpdateStatus();
    }
    void Changed()
    {
        if (!loading && !preview)
        {
            save.Stop();
            save.Start();
        }
    }
    void Save()
    {
        save.Stop();
        try
        {
            p.Save(model);
            saveFailed = false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { saveFailed = true; }
    }
    void Info(string text) => MessageBox.Show(this, text, "GlideMouse", MessageBoxButtons.OK, MessageBoxIcon.Information);
    void Try(Action op)
    {
        try
        {
            op();
        }
        catch (Exception ex) { Info(ex.Message); }
    }
    internal void SelectModel(int year)
    {
        if (year == model || loading)
            return;
        if (save.Enabled || saveFailed)
            Save();
        if (saveFailed)
        {
            Info("Could not save this profile. Check the settings folder.");
            Rebuild();
            return;
        }
        model = year;
        p = year == 2015 ? connected : preview ? new Profile() : Profile.Load(year);
        Rebuild();
    }
    void Rebuild()
    {
        if (IsDisposed || Disposing)
            return;
        SuspendLayout();
        ready = false;
        tips.RemoveAll();
        positions.Clear();
        while (Controls.Count > 0)
            Controls[0].Dispose();
        Build();
        ResumeLayout(true);
        ready = true;
        Reflow();
    }
    T Put<T>(Control parent, T child, int x, int y, int w, int h) where T : Control
    {
        var original = new Rectangle(x, y, w, h);
        if (parent == this || parent is Section && parent.Parent == this)
            positions[child] = original;
        child.Bounds = original;
        parent.Controls.Add(child);
        return child;
    }
    Label L(Control c, string text, int x, int y, int w, int h = 20, bool center = false)
    {
        return Put(c, new Label { Text = text, TextAlign = center ? ContentAlignment.MiddleCenter : ContentAlignment.MiddleLeft, AutoEllipsis = true }, x, y, w, h);
    }
    Button B(Control c, string title, int x, int y, int w, Action action, int h = 24)
    {
        var button = Put(c, new Button { Text = title, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(46, 46, 46), ForeColor = Fg, Padding = Padding.Empty, UseVisualStyleBackColor = false }, x, y, w, h);
        button.FlatAppearance.BorderColor = Color.FromArgb(88, 88, 88);
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(64, 75, 85);
        button.Click += (_, _) => Try(action);
        return button;
    }
    Section Box(string title, int x, int y, int w, int h) => Put(this, new Section { Text = " " + title + " " }, x, y, w, h);
    CheckBox C(Control c, string text, int x, int y, int w, bool current, Action<bool> change, bool available = true, string? help = null)
    {
        var b = Put(c, new ClassicCheck { Text = text, BackColor = Bg, UseVisualStyleBackColor = false, Checked = current, AutoSize = false, Enabled = available, FlatStyle = FlatStyle.Standard, TextAlign = ContentAlignment.MiddleLeft }, x, y, w, 22);
        b.CheckedChanged += (_, _) => { if (!loading) { Try(() => change(b.Checked)); Changed(); } };
        if (help != null)
            tips.SetToolTip(b, help);
        return b;
    }
    ComboBox SelectOne(Control c, int x, int y, int w, string[] choices, int value, Action<int> change, bool available = true)
    {
        var b = Put(c, new ComboBox { DrawMode = DrawMode.OwnerDrawFixed, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(47, 47, 47), ForeColor = Fg, Enabled = available }, x, y, w, 23);
        b.DrawItem += (_, e) =>
        {
            bool selected = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using var fill = new SolidBrush(selected ? Color.FromArgb(57, 89, 128) : b.BackColor);
            e.Graphics.FillRectangle(fill, e.Bounds);
            var text = e.Index >= 0 && e.Index < b.Items.Count ? b.Items[e.Index]?.ToString() : b.Text;
            TextRenderer.DrawText(e.Graphics, text, b.Font, e.Bounds, b.Enabled ? Fg : Color.Silver, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        };
        b.Items.AddRange(choices);
        b.SelectedIndex = Math.Clamp(value, 0, choices.Length - 1);
        b.SelectedIndexChanged += (_, _) => { if (!loading) { Try(() => change(b.SelectedIndex)); Changed(); } };
        return b;
    }
    TrackBar Range(Control c, int x, int y, int w, int min, int max, int value, Action<int> change, string desc, bool enabled = true)
    {
        var slider = Put(c, new ClassicSlider { AutoSize = false, Minimum = min, Maximum = max, Value = Math.Clamp(value, min, max), TickFrequency = Math.Max(1, (max - min) / 10), Enabled = enabled, AccessibleName = desc, BackColor = Bg }, x, y, w, 31);
        void Tip() => tips.SetToolTip(slider, desc + "  " + slider.Value);
        Tip();
        slider.ValueChanged += (_, _) => { if (!loading) { Try(() => change(slider.Value)); Tip(); Changed(); } };
        return slider;
    }
    void BuildMenu()
    {
        var menu = Put(this, new MenuStrip { Font = Font, Renderer = new DarkMenu(), AutoSize = false, Dock = DockStyle.Top, Padding = new Padding(1, 1, 0, 1) }, 0, 0, 954, 23);
        MainMenuStrip = menu;
        void Group(string title, params (string, Action)[] items)
        {
            var m = new ToolStripMenuItem(title) { Font = Font, Padding = new Padding(3, 1, 3, 1) };
            if (items.Length == 0)
                m.Click += (_, _) => Quit();
            foreach (var (caption, action) in items)
                m.DropDownItems.Add(caption, null, (_, _) => Try(action));
            menu.Items.Add(m);
        }
        Group("Exit");
        Group("View", ("Side view", () => ViewMouse("Side")), ("Top view", () => ViewMouse("Top")), ("Bottom view", () => ViewMouse("Base")), ("Hide in tray", Hide));
        Group("Driver", ("Refresh device", RefreshDevice), ("Driver details", () => Info(stack + "  " + fileVersion + Environment.NewLine + Environment.NewLine + (raw?.ToString() ?? "") + Environment.NewLine + Environment.NewLine + Needs)), ("Pause or resume gestures", Pause));
        Group("Settings", ("Save profile", Save), ("Open settings folder", () => { Directory.CreateDirectory(Profile.Folder); Process.Start(new ProcessStartInfo(Profile.Folder) { UseShellExecute = true }); }
        ), ("Import original settings", () => { var imported = Profile.Import(); if (imported == null) { Info("No installed Magic Mouse Utilities profile found."); return; } if (Confirm("Replace this model's profile with the imported settings?")) { imported.Save(model); save.Stop(); p = imported; if (model == 2015) connected = p; saveFailed = false; Rebuild(); } }
        ));
        Group("Mouse", ("Bluetooth settings", () => Settings("bluetooth")), ("Mouse settings", () => Settings("mousetouchpad")), ("Switch gesture mode", () => { p.DesktopMode = !p.DesktopMode; Changed(); Rebuild(); }
        ));
        Group("License", ("Open source license", () => Info("GlideMouse 1.0.0 RC 1\\nMIT License · 2026 GlideMouse contributors\\n\\nApple and Magic Utilities are separate products. Their drivers and assets are excluded.".Replace("\\n", "\n"))));
        Group("Windows", ("Mouse properties", () => Settings("mousetouchpad")), ("Touchpad settings", () => Settings("devices-touchpad")));
        Group("Help", ("Gesture guide", Guide), ("About", () => Info("GlideMouse 1.0.0 RC 1 · Windows x64\nFor Apple Magic Mouse 2")));
    }
    void Guide() => Info("Slide a finger up or down to scroll. Swipe sideways quickly to navigate. Hold F8 for the alternate action, or change the default in Mouse.\n\nA lower step count triggers gestures sooner. The driver can also send horizontal scrolling to the active app. Hold Shift to skip navigation.\n\n" + Needs + "\n\nWindows speed, scroll lines and button swap affect every mouse. Native scrolling continues after GlideMouse exits.");
    void Settings(string page) => Process.Start(new ProcessStartInfo("ms-settings:" + page) { UseShellExecute = true });
    bool Confirm(string question) => MessageBox.Show(this, question, "GlideMouse", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK;
    void ViewMouse(string mode)
    {
        picture.Mode = mode;
        picture.Invalidate();
    }


    void Build()
    {
        loading = true;
        BuildMenu();
        var info = Box("Device Info", 17, 33, 262, 359);
        var refresh = B(info, "⟳", 17, 35, 27, RefreshDevice);
        tips.SetToolTip(refresh, "Refresh mouse information");
        deviceName = L(info, model == 2015 ? name : "Magic Mouse " + model, 45, 34, 174, 23, true);
        var bt = B(info, "↓", 222, 35, 24, () => Settings("bluetooth"));
        bt.ForeColor = Link;
        L(info, "Model", 15, 65, 43);
        var models = SelectOne(info, 60, 64, 188, ["Magic Mouse (2009)", "Magic Mouse 2 (2015)", "Magic Mouse USB-C (2024)"],
            model == 2009 ? 0 : model == 2015 ? 1 : 2, i => BeginInvoke(() => SelectModel(new[] { 2009, 2015, 2024 }[i])));
        models.DropDownWidth = 280;
        models.AccessibleName = "Apple mouse model";
        tips.SetToolTip(models, "Edit a separate profile for each model. Choosing a model does not change the paired mouse.");
        L(info, model switch
        {
            2009 => "Two AA batteries",
            2015 => "Rechargeable · Lightning",
            _ => "Rechargeable · USB-C"
        }, 9, 93, 244, 19, true);
        picture = Put(info, new MousePicture { Style = p.ShellColor }, 20, 113, 222, 125);
        picture.Click += (_, _) => ViewMouse(picture.Mode == "Side" ? "Top" : picture.Mode == "Top" ? "Base" : "Side");
        tips.SetToolTip(picture, "Click for another view");
        string[] swatches = ["●", "●", "◒", "◓"];
        for (int i = 0; i < 4; i++)
        {
            int n = i;
            var button = B(info, swatches[i], 83 + i * 25, 244, 22, () => { picture.Style = p.ShellColor = n; picture.Invalidate(); Changed(); }, 22);
            button.ForeColor = i == 1 ? Color.Gray : Color.WhiteSmoke;
            tips.SetToolTip(button, new[] { "White", "Black", "White and silver", "Black and silver" }[n]);
        }
        connection = L(info, model != 2015 ? "Offline model profile" : apple ? "Bluetooth · Apple driver detected" : "Apple driver unavailable", 10, 313, 242, 23, true);

        var drv = Box("Driver Info", 17, 401, 262, 234);
        driver = L(drv, model == 2015 ? stack : "Profile editor", 4, 42, 170, 25, true);
        version = L(drv, model == 2015 ? fileVersion : "No driver change", 8, 68, 160, 22, true);
        var details = B(drv, "Details", 176, 26, 70, () => Info(stack + "  " + fileVersion + Environment.NewLine + (raw?.ToString() ?? "") + Environment.NewLine + Needs), 185);
        details.ForeColor = Link;
        L(drv, "Last action", 9, 144, 160, 23, true);
        activity = L(drv, model == 2015 ? last : "Preview only", 6, 168, 165, 24, true);
        activity.ForeColor = Link;

        var scroll = Box(LiveWindows ? "Scrolling · Windows lines" : "Scrolling *", 295, 33, 310, 304);
        // The Apple driver handles the physical wheel. Keep its Windows setting
        // independent of the preview checkbox, including when changing models.
        C(scroll, "Scrolling in preview *", 15, 36, 160, p.Scroll, v => p.Scroll = v, true,
            LiveWindows ? "Affects simulated gestures only. Windows scrolling stays on." : "Enable scrolling for this profile.");
        var lines = LiveWindows && !preview ? SystemMouse.Lines : 3;
        var lineLabel = L(scroll, LiveWindows ? WheelPolicy.Describe(lines) : "", 178, 36, 121, 22, true);
        lineLabel.ForeColor = Link;
        tips.SetToolTip(lineLabel, "Windows lines per wheel step, shared by all mice");
        C(scroll, "No horizontal scrolling" + Mark, 32, 68, 232, p.VerticalOnly, v => p.VerticalOnly = v);
        B(scroll, "?", 272, 67, 21, () => Info(Needs), 22);
        C(scroll, "Reverse vertical scrolling" + Mark, 32, 92, 235, p.ReverseY, v => p.ReverseY = v);
        B(scroll, "↕", 272, 92, 21, () => Settings("mousetouchpad"), 22);
        C(scroll, "Lock scrolling to one axis" + Mark, 32, 116, 260, p.AxisLock, v => p.AxisLock = v);
        C(scroll, "Stop when the mouse moves" + Mark, 32, 140, 263, p.StopOnMove, v => p.StopOnMove = v);
        C(scroll, "Smooth scrolling" + Mark, 32, 164, 262, p.Smooth, v => p.Smooth = v);
        L(scroll, "Speed", 21, 195, 50);
        var wheel = Range(scroll, 72, 192, 196, 1, LiveWindows ? 12 : 100, LiveWindows ? WheelPolicy.SliderValue(lines) : p.Speed, v =>
        {
            if (!LiveWindows)
                p.Speed = v;
            else
            {
                SystemMouse.SetLines(v);
                lineLabel.Text = WheelPolicy.Describe(SystemMouse.Lines);
            }
        }, LiveWindows ? "Windows lines per notch for all mice" : "Scroll speed");
        B(scroll, "⚙", 272, 193, 21, () => Settings("mousetouchpad"), 22);
        L(scroll, "Accel." + Mark, 18, 230, 54);
        var smooth = Range(scroll, 73, 227, 195, 0, 10, p.Accel ? p.Acceleration : 0, v => { p.Accel = v > 0; p.Acceleration = v; }, "Scroll acceleration");
        B(scroll, "↶", 272, 229, 21, () =>
        {
            if (LiveWindows && wheel.Value == 3)
            {
                SystemMouse.SetLines(3);
                lineLabel.Text = WheelPolicy.Describe(SystemMouse.Lines);
            }
            wheel.Value = LiveWindows ? 3 : 60;
            smooth.Value = 5;
        }, 22);
        L(scroll, "Finger" + Mark, 18, 264, 57);
        SelectOne(scroll, 77, 262, 192, ["Scroll with 1 or 2 fingers", "Scroll with 1 finger", "Scroll with 2 fingers"], p.ScrollFingers, i => p.ScrollFingers = i);
        var clicks = Box("Clicks" + Mark, 295, 346, 310, 121);
        CheckBox? mid = null;
        var pickMiddle = SelectOne(clicks, 110, 38, 156, ["Center click", "Any two fingers", "Two fingers wide", "Three fingers"], (int)p.Middle - 1, i =>
        {
            p.Middle = (ClickMode)(i + 1);
            if (mid != null)
                mid.Checked = true;
        });
        mid = C(clicks, "Middle click", 13, 38, 95, p.Middle != ClickMode.Off, v => p.Middle = v ? (ClickMode)(pickMiddle.SelectedIndex + 1) : ClickMode.Off);
        B(clicks, "?", 272, 38, 21, () => Info(Needs), 22);
        C(clicks, "Press both buttons together", 13, 79, 282, p.Both, v => p.Both = v);
        var taps = Box("Tap to Click" + Mark, 295, 476, 310, 159);
        B(taps, "Filters…", 177, 30, 82, Filters, 23);
        B(taps, "?", 272, 31, 21, () => Info(Needs), 22);
        C(taps, "On 1 finger tap", 13, 31, 130, p.Single, v => p.Single = v);
        void TapRow(int y, string label, Tap val, Action<Tap> set)
        {
            string[] choices = ["Primary click", "Secondary click", "Middle click", "Back", "Forward", "Task View", "Show desktop"];
            CheckBox? box = null;
            var pick = SelectOne(taps, 136, y, 144, choices, val == Tap.Off ? 1 : (int)val - 1, i => { set((Tap)(i + 1)); if (box != null) box.Checked = true; });
            box = C(taps, label, 13, y, 120, val != Tap.Off, v => set(v ? (Tap)(pick.SelectedIndex + 1) : Tap.Off));
        }
        TapRow(76, "On 2 finger tap", p.Two, v => p.Two = v);
        TapRow(119, "On 3 finger tap", p.Three, v => p.Three = v);

        var swipe = Box("Swipe Navigation", 620, 33, 321, 119);
        C(swipe, "Swipe left or right for Back / Forward", 15, 28, 301, p.Left && p.Right, v => p.Left = p.Right = v);
        C(swipe, "Swap swipe direction", 35, 52, 250, p.ReverseNav, v => p.ReverseNav = v);
        L(swipe, "Sense", 35, 79, 44);
        var sense = Range(swipe, 84, 79, 195, 1, 10, 11 - p.SwipeSteps, v => p.SwipeSteps = 11 - v, "Swipe sensitivity");
        B(swipe, "↶", 284, 79, 22, () => sense.Value = 7, 22);

        var desks = Box("Desktop Gestures", 620, 160, 321, 292);
        C(desks, "Swipe left or right to switch desktops", 15, 29, 299, p.DesksLeft && p.DesksRight, v => p.DesksLeft = p.DesksRight = v);
        C(desks, "Swap swipe direction", 35, 54, 262, p.ReverseDesks, v => p.ReverseDesks = v);
        var mode = SelectOne(desks, 35, 79, 242, ["F8 + swipe for desktops", "F8 + swipe for Back / Forward"], p.DesktopMode ? 1 : 0, i => { p.DesktopMode = i == 1; nav = new(); });
        tips.SetToolTip(mode, "Without F8, the other horizontal action runs. Apple does not report finger count.");
        B(desks, "⚙", 284, 79, 22, Guide, 22);
        L(desks, "Sense", 35, 107, 45);
        var sense2 = Range(desks, 84, 107, 195, 1, 10, 11 - p.DeskSteps, v => p.DeskSteps = 11 - v, "Desktop swipe sensitivity");
        B(desks, "↶", 284, 107, 22, () => sense2.Value = 7, 22);
        L(desks, "On F8 + vertical swipe", 15, 141, 288);
        L(desks, "Apple does not report finger count.", 35, 167, 275);
        C(desks, "Swipe up for Task View", 35, 195, 275, p.Up, v => p.Up = v);
        C(desks, "Swipe down to show desktop", 35, 220, 275, p.Down, v => p.Down = v);
        L(desks, "Sense" + Mark, 20, 247, 60);
        var vertical = Range(desks, 84, 247, 195, 20, 200, p.SenseVertical, v => p.SenseVertical = v, "Vertical threshold");
        B(desks, "↶", 284, 247, 22, () => vertical.Value = 40, 22);

        var mouse = Box(LiveWindows ? "Mouse Options · Windows" : "Mouse Options *", 620, 461, 321, 174);
        C(mouse, "Ignore input if mouse is lifted *", 22, 25, 280, p.IgnoreLift, v => p.IgnoreLift = v);
        C(mouse, "Right-click on the right side", 22, 55, 282, LiveWindows && !preview ? SystemMouse.Secondary : p.SecondaryClick, v => { p.SecondaryClick = v; if (LiveWindows) { SystemMouse.Secondary = v; Info("Apple reads the right-click option when the mouse reconnects."); } });
        C(mouse, "Swap primary and secondary clicks", 22, 85, 258, LiveWindows && !preview ? SystemInformation.MouseButtonsSwapped : p.Swap, v => { p.Swap = v; if (LiveWindows) SystemMouse.Swap(v); }, true, "Windows button swap applies to all mice.");
        B(mouse, "⚙", 284, 85, 22, () => Settings("mousetouchpad"), 22);
        L(mouse, "Base speed", 22, 116, 76);
        Range(mouse, 101, 114, 174, LiveWindows ? 1 : 25, LiveWindows ? 20 : 200, LiveWindows ? (preview ? 10 : SystemMouse.Speed) : p.Pointer, v => { if (!LiveWindows) p.Pointer = v; else SystemMouse.SetSpeed(v); }, !LiveWindows ? "Device pointer speed" : "Windows pointer speed for all mice");
        B(mouse, "↶", 284, 114, 22, () => { if (!LiveWindows) { p.Pointer = 100; Changed(); } else SystemMouse.SetSpeed(10); BeginInvoke(Rebuild); }, 22);
        L(mouse, "Slow", 94, 147, 46);
        L(mouse, "Normal", 161, 147, 50);
        L(mouse, "Fast", 237, 147, 36);

        var help = B(this, "?  Help", 17, 654, 62, Guide, 26);
        help.ForeColor = Link;
        B(this, "Preview", 86, 654, 107, TestWindow, 26);
        status = L(this, model != 2015 ? "Offline preview" : apple ? "* Preview only   |   Apple driver   ·   Native wheel input" : "Waiting for Apple driver", 206, 655, 628, 24, true);
        B(this, "Hide", 851, 654, 89, Hide, 26);
        loading = false;
    }
    void Filters()
    {

        using var dlg = new Form { Font = Font, Text = "Tap filters", ClientSize = new Size(480, 360), StartPosition = FormStartPosition.CenterParent, BackColor = Bg, ForeColor = Fg, MaximizeBox = false, MinimizeBox = false };
        L(dlg, "Tap time (ms)", 12, 15, 140);
        Range(dlg, 170, 15, 200, 80, 450, p.TapTime, v => p.TapTime = v, "Tap time");
        L(dlg, "Allowed movement", 12, 49, 150);
        Range(dlg, 170, 49, 200, 20, 250, p.Drift, v => p.Drift = v, "Drift");
        C(dlg, "Double tap to drag", 12, 89, 320, p.Drag, v => p.Drag = v);
        C(dlg, "Reverse horizontal scrolling", 12, 121, 430, p.ReverseX, v => p.ReverseX = v);
        C(dlg, "Momentum for smooth scrolling", 12, 151, 430, p.Inertia, v => p.Inertia = v);
        L(dlg, "Ignore side edges", 12, 184, 160);
        Range(dlg, 180, 184, 270, 0, 600, p.Edge, v => p.Edge = v, "Side margin");
        L(dlg, "Ignore palm area", 12, 219, 160);
        Range(dlg, 180, 219, 270, 0, 1800, p.Bottom, v => p.Bottom = v, "Palm margin");
        L(dlg, "Tap depth", 12, 254, 160);
        Range(dlg, 180, 254, 270, 500, 3700, p.TopArea, v => p.TopArea = v, "Tap depth");
        B(dlg, "Close", 355, 303, 100, dlg.Close, 32);
        dlg.ShowDialog(this);
    }
}
