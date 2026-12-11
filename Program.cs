using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--render-preview")
        {
            RenderPreview(args[1]);
            return;
        }

        const string instanceName = @"Local\SpiderManWaterReminder";
        using (EventWaitHandle preview = new EventWaitHandle(false, EventResetMode.AutoReset, instanceName + ".Preview"))
        using (Mutex instance = new Mutex(false, instanceName))
        {
            bool acquired;
            try
            {
                acquired = instance.WaitOne(0);
            }
            catch (AbandonedMutexException)
            {
                acquired = true;
            }
            if (!acquired)
            {
                preview.Set();
                return;
            }

            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (Reminder reminder = new Reminder(preview))
                    Application.Run(reminder);
            }
            finally
            {
                instance.ReleaseMutex();
            }
        }
    }

    private static void RenderPreview(string path)
    {
        using (Bitmap image = new Bitmap(530, 622, PixelFormat.Format32bppPArgb))
        using (Graphics g = Graphics.FromImage(image))
        using (Comic comic = new Comic())
        {
            Motion motion = new Motion(718, 805);
            motion.Step(Motion.ArrivalSeconds);
            comic.Render(g, motion, 1f, 718, 805);
            image.Save(path, ImageFormat.Png);
        }
    }
}

internal sealed class Reminder : ApplicationContext
{
    private const string StartupKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupValue = "SpiderManWaterReminder";
    private static readonly TimeSpan Interval = TimeSpan.FromHours(2);
    private readonly Overlay overlay = new Overlay();
    private readonly System.Windows.Forms.Timer schedule = new System.Windows.Forms.Timer { Interval = 500 };
    private readonly NotifyIcon tray;
    private readonly ContextMenuStrip menu = new ContextMenuStrip();
    private readonly ToolStripMenuItem due = new ToolStripMenuItem { Enabled = false };
    private readonly ToolStripMenuItem startWithWindows = new ToolStripMenuItem("Start with Windows");
    private readonly EventWaitHandle preview;
    private readonly Icon trayIcon;
    private DateTimeOffset next;

    public Reminder(EventWaitHandle previewSignal)
    {
        preview = previewSignal;
        trayIcon = MakeIcon();
        ToolStripMenuItem show = new ToolStripMenuItem("Show reminder now", null, delegate { overlay.Remind(); });
        ToolStripMenuItem dismiss = new ToolStripMenuItem("Dismiss reminder", null, delegate { overlay.Dismiss(); });
        ToolStripMenuItem exit = new ToolStripMenuItem("Exit", null, delegate { ExitThread(); });
        menu.Items.AddRange(new ToolStripItem[] { due, show, dismiss, new ToolStripSeparator(), startWithWindows, exit });
        menu.Opening += delegate
        {
            due.Text = "Next reminder at " + next.ToLocalTime().ToString("t");
            startWithWindows.Checked = StartupEnabled();
        };
        startWithWindows.Click += delegate { ToggleStartup(); };
        tray = new NotifyIcon { Text = "Spider-Man Water Reminder", Icon = trayIcon, ContextMenuStrip = menu, Visible = true };
        tray.DoubleClick += delegate { overlay.Remind(); };
        schedule.Tick += delegate { CheckSchedule(); };
        ShowScheduledReminder(DateTimeOffset.UtcNow);
        schedule.Start();
    }

    private void CheckSchedule()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (now >= next)
            ShowScheduledReminder(now);
        else if (preview.WaitOne(0))
            overlay.Remind();
    }

    private void ShowScheduledReminder(DateTimeOffset now)
    {
        next = now + Interval;
        overlay.Remind();
    }

    private static string StartupCommand
    {
        get { return "\"" + Application.ExecutablePath + "\""; }
    }

    private static bool StartupEnabled()
    {
        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupKey))
            return key != null && String.Equals(key.GetValue(StartupValue) as string, StartupCommand, StringComparison.OrdinalIgnoreCase);
    }

    private void ToggleStartup()
    {
        try
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(StartupKey))
            {
                if (StartupEnabled())
                    key.DeleteValue(StartupValue, false);
                else
                    key.SetValue(StartupValue, StartupCommand);
            }
        }
        catch (Exception ex)
        {
            if (!(ex is UnauthorizedAccessException) && !(ex is System.Security.SecurityException) && !(ex is IOException))
                throw;
            tray.ShowBalloonTip(4000, "Spider-Man Water Reminder", "Windows could not save the sign-in setting.", ToolTipIcon.Warning);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            schedule.Dispose();
            tray.Visible = false;
            tray.Dispose();
            menu.Dispose();
            trayIcon.Dispose();
            overlay.Dispose();
        }
        base.Dispose(disposing);
    }

    private static Icon MakeIcon()
    {
        using (Bitmap image = new Bitmap(32, 32, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(image))
        using (GraphicsPath mask = new GraphicsPath())
        using (SolidBrush red = new SolidBrush(Color.FromArgb(238, 37, 70)))
        using (SolidBrush white = new SolidBrush(Color.FromArgb(229, 250, 255)))
        using (Pen ink = new Pen(Color.FromArgb(26, 20, 44), 2.1f))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            mask.AddBezier(16, 2, 3, 1, 2, 11, 4, 20);
            mask.AddBezier(4, 20, 7, 28, 13, 30, 16, 30);
            mask.AddBezier(16, 30, 19, 30, 25, 28, 28, 20);
            mask.AddBezier(28, 20, 30, 11, 29, 1, 16, 2);
            g.FillPath(red, mask);
            g.DrawPath(ink, mask);
            Point[] left = { new Point(7, 9), new Point(13, 14), new Point(15, 19), new Point(9, 21), new Point(6, 17) };
            Point[] right = { new Point(25, 9), new Point(19, 14), new Point(17, 19), new Point(23, 21), new Point(26, 17) };
            g.FillPolygon(white, left);
            g.FillPolygon(white, right);
            g.DrawPolygon(ink, left);
            g.DrawPolygon(ink, right);
            IntPtr handle = image.GetHicon();
            try
            {
                return (Icon)Icon.FromHandle(handle).Clone();
            }
            finally
            {
                DestroyIcon(handle);
            }
        }
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);
}
