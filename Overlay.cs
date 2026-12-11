using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class Overlay : Form
{
    private readonly Comic comic = new Comic();
    private readonly Timer frames = new Timer { Interval = 16 };
    private readonly Stopwatch clock = new Stopwatch();
    private Surface surface;
    private Motion motion;
    private float scale;
    private Rectangle area;
    private double lastFrame;

    public Overlay()
    {
        Text = "Spider-Man Water Reminder";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        frames.Tick += delegate { Advance(); };
        MouseDown += StartDrag;
        MouseUp += delegate(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
                ReleaseDrag();
        };
    }

    protected override bool ShowWithoutActivation
    {
        get { return true; }
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            parameters.ExStyle |= 0x00080000 | 0x08000000 | 0x00000080; // layered, no activate, tool window
            return parameters;
        }
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == 0x0021) // WM_MOUSEACTIVATE
        {
            message.Result = new IntPtr(3); // MA_NOACTIVATE
            return;
        }
        base.WndProc(ref message);
    }

    public void Remind()
    {
        if (motion != null && !motion.Returning)
            return;

        Finish();
        Rectangle screen = Screen.PrimaryScreen.Bounds;
        float nativeScale = DisplayScale(screen.Location);
        scale = Math.Min(nativeScale, Math.Min(screen.Width / 568f, screen.Height / 708f));
        area = new Rectangle(screen.Location, new Size(
            Math.Min(screen.Width, (int)Math.Ceiling(718f * scale)),
            Math.Min(screen.Height, (int)Math.Ceiling(805f * scale))));
        Bounds = area;
        surface = new Surface(area.Width, area.Height);
        motion = new Motion(area.Width / scale, area.Height / scale);
        lastFrame = 0;
        Render();
        Show();
        clock.Restart();
        frames.Start();
    }

    public void Dismiss()
    {
        if (motion == null)
            return;

        ReleaseDrag();
        motion.Dismiss();
    }

    private void Advance()
    {
        double now = clock.Elapsed.TotalSeconds;
        if (motion.Dragging)
        {
            if ((GetAsyncKeyState(1) & 0x8000) != 0)
            {
                Point cursor = Cursor.Position;
                motion.MoveDrag(new PointF((cursor.X - area.X) / scale, (cursor.Y - area.Y) / scale));
            }
            else
            {
                ReleaseDrag();
            }
        }

        motion.Step((float)(now - lastFrame));
        lastFrame = now;
        if (motion.Finished)
        {
            Finish();
            return;
        }

        if (motion.Returning && Capture)
            Capture = false;
        Render();
    }

    private void Render()
    {
        using (Graphics g = Graphics.FromImage(surface.Image))
            comic.Render(g, motion, scale, area.Width / scale, area.Height / scale);

        surface.Present(Handle, area);
    }

    private void StartDrag(object sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right)
            Dismiss();
        else if (e.Button == MouseButtons.Left && motion != null)
        {
            PointF point = new PointF(e.X / scale, e.Y / scale);
            // Drawing and hit testing both use logical pixels. The layered window omits
            // transparent pixels from native hit testing, including gaps in the artwork.
            if (point.X <= motion.X + 70 || point.Y < motion.Y + 72)
            {
                motion.BeginDrag(point);
                if (motion.Dragging)
                    Capture = true;
            }
        }
    }

    private void ReleaseDrag()
    {
        if (motion != null && motion.Dragging)
            motion.EndDrag();
        if (Capture)
            Capture = false;
    }

    private void Finish()
    {
        frames.Stop();
        clock.Reset();
        if (motion == null)
            return;

        ReleaseDrag();
        Hide();
        motion = null;
        surface.Dispose();
        surface = null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Finish();
            frames.Dispose();
            comic.Dispose();
        }
        base.Dispose(disposing);
    }

    private static float DisplayScale(Point point)
    {
        try
        {
            IntPtr monitor = MonitorFromPoint(point, 2);
            uint x;
            uint y;
            if (GetDpiForMonitor(monitor, 0, out x, out y) == 0 && x > 0)
                return x / 96f;
        }
        catch (DllNotFoundException)
        {
            // Older Windows versions still expose the system DPI through GDI+.
        }
        using (Graphics display = Graphics.FromHwnd(IntPtr.Zero))
            return display.DpiX / 96f;
    }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(Point point, int flags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint x, out uint y);
}

internal sealed class Surface : IDisposable
{
    private IntPtr dc;
    private IntPtr buffer;
    private IntPtr selected;
    public Bitmap Image { get; private set; }

    public Surface(int width, int height)
    {
        dc = CreateCompatibleDC(IntPtr.Zero);
        if (dc == IntPtr.Zero)
            throw new Win32Exception();

        try
        {
            BitmapInfo info = new BitmapInfo();
            info.HeaderSize = 40;
            info.Width = width;
            info.Height = -height;
            info.Planes = 1;
            info.BitCount = 32;
            IntPtr pixels;
            buffer = CreateDIBSection(dc, ref info, 0, out pixels, IntPtr.Zero, 0);
            if (buffer == IntPtr.Zero)
                throw new Win32Exception();

            selected = SelectObject(dc, buffer);
            if (selected == IntPtr.Zero)
                throw new Win32Exception();

            Image = new Bitmap(width, height, width * 4, PixelFormat.Format32bppPArgb, pixels);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Present(IntPtr window, Rectangle area)
    {
        Point destination = area.Location;
        Point source = Point.Empty;
        Size size = area.Size;
        Blend blend = new Blend { Alpha = 255, Format = 1 };
        if (!UpdateLayeredWindow(window, IntPtr.Zero, ref destination, ref size, dc, ref source, 0, ref blend, 2))
            throw new Win32Exception();
    }

    public void Dispose()
    {
        if (Image != null)
            Image.Dispose();
        if (selected != IntPtr.Zero)
            SelectObject(dc, selected);
        if (buffer != IntPtr.Zero)
            DeleteObject(buffer);
        if (dc != IntPtr.Zero)
            DeleteDC(dc);
        Image = null;
        selected = buffer = dc = IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public uint HeaderSize;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint Size;
        public int PixelsPerMeterX;
        public int PixelsPerMeterY;
        public uint UsedColors;
        public uint ImportantColors;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct Blend
    {
        public byte Operation;
        public byte Flags;
        public byte Alpha;
        public byte Format;
    }

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateCompatibleDC(IntPtr dc);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo bitmapInfo, uint usage,
        out IntPtr pixels, IntPtr section, uint offset);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr SelectObject(IntPtr dc, IntPtr item);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr item);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr dc);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(IntPtr window, IntPtr targetDc, ref Point destination,
        ref Size size, IntPtr sourceDc, ref Point source, int colorKey, ref Blend blend, uint flags);
}
