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
            else if (args.Length >= 2 && args[0] == "--render")
            {
                try
                {
                    File.WriteAllText(args[1] + ".issues", ex.ToString());
                }
                catch (Exception io) when (io is IOException or UnauthorizedAccessException) { }
            }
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
            // Top-level forms can be constrained to the runner's virtual desktop.
            // Host the sample as a borderless child so the requested client size
            // is independent of the current screen resolution and frame metrics.
            using var host = new Panel();
            using var window = new MainWindow(true)
            {
                TopLevel = false,
                FormBorderStyle = FormBorderStyle.None,
                MinimumSize = Size.Empty
            };
            host.Controls.Add(window);
            _ = host.Handle;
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
                int w = int.Parse(args[2]), h = int.Parse(args[3]);
                if (w is < 480 or > 4096 || h is < 320 or > 3072)
                    throw new ArgumentOutOfRangeException(nameof(args));
                window.ClientSize = new Size(w, h);
                window.PerformLayout();
                if (window.ClientSize != new Size(w, h))
                    throw new InvalidOperationException($"Requested {w}x{h}, got {window.ClientSize}");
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
            using var client = new Bitmap(window.ClientSize.Width, window.ClientSize.Height);
            window.DrawToBitmap(client, window.ClientRectangle);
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
