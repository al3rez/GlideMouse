using System;
using System.IO;
using System.Threading;
using System.Drawing;
using System.Windows.Forms;


namespace GlideMouse;

class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        bool quiet = args is ["--tray"];
        bool interactive = args.Length == 0;
        try
        {
            if (!interactive)
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Run(args, quiet);
        }
        catch (Exception ex)
        {
            Environment.ExitCode = 1;
            if (interactive)
                MessageBox.Show(ex.Message, "GlideMouse", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
    static void Run(string[] args, bool quiet)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
#pragma warning disable WFO5001
        Application.SetColorMode(SystemColorMode.Dark);
#pragma warning restore WFO5001
        if (args is ["--smoke"] or ["--check-device"])
        {
            using var test = new MainWindow(false, smoke: true);
            if (!test.ListenerReady)
                Environment.ExitCode = 3;
            else if (args[0] == "--check-device" && !test.DriverReady)
                Environment.ExitCode = 4;
            using var timer = new System.Windows.Forms.Timer { Interval = 400 };
            timer.Tick += (_, _) => Application.ExitThread();
            timer.Start();
            Application.Run();
            return;
        }
        if (args.Length is 2 or 4 or 5 && args[0] == "--render")
        {
            using var window = new MainWindow(true);
            void Init(Control c)
            {
                _ = c.Handle;
                foreach (Control child in c.Controls)
                    Init(child);
            }
            Init(window);
            window.PerformLayout();
            if (args.Length >= 4)
            {
                window.MinimumSize = Size.Empty;
                int w = int.Parse(args[2]), h = int.Parse(args[3]);
                if (w is < 480 or > 4096 || h is < 320 or > 3072)
                    throw new ArgumentOutOfRangeException(nameof(args));
                window.ClientSize = new Size(w, h);
                window.PerformLayout();
            }
            if (args.Length == 5)
            {
                int year = int.Parse(args[4]);
                if (year is not (2009 or 2015 or 2024))
                    throw new ArgumentOutOfRangeException(nameof(args));
                window.SelectModel(year);
                Init(window);
            }
            window.PerformLayout();
            var issues = window.CheckLayout();
            if (issues.Count > 0)
            {
                File.WriteAllLines(args[1] + ".issues", issues);
                Environment.ExitCode = 2;
            }
            using var full = new Bitmap(window.Width, window.Height);
            window.DrawToBitmap(full, new Rectangle(Point.Empty, window.Size));
            int edge = (window.Width - window.ClientSize.Width) / 2;
            var rect = new Rectangle(new Point(edge, window.Height - window.ClientSize.Height - edge), window.ClientSize);
            using var client = full.Clone(rect, full.PixelFormat);
            window.DrawDropDowns(client);
            client.Save(args[1], System.Drawing.Imaging.ImageFormat.Png);
            return;
        }

        if (args.Length != 0 && !quiet)
        {
            Environment.ExitCode = 2;
            return;
        }
        using var single = new Mutex(true, @"Local\GlideMouse.Native", out bool first);
        using var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\GlideMouse.Native.Open");
        if (!first)
        {
            if (!quiet)
                show.Set();
            return;
        }
        using var main = new MainWindow(false);
        main.OnOpen = show;
        if (!quiet)
            main.Show();
        Application.Run();
    }
}
