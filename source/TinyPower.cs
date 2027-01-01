// TinyPower: makes FN+Q switch the power mode on the GIGABYTE AERO X16 1VH.
//
//   FN+Q   Eco -> Balanced -> Performance -> Eco
//
// On this keyboard FN reaches Windows as F20. That key is a hotkey, and Q is one
// only while FN is held, so normal typing never goes through here.
//
// Windows' own power mode (Settings > System > Power & battery) is what gets
// switched, and Windows remembers it separately for charger and battery. The
// laptop's firmware mode always follows it, however it was changed.
//
// The icon by the clock is the mode in use. Click it to open the panel with the
// blob and the three modes, right-click it for "Start with Windows" and "Exit".
// Esc or a click elsewhere closes the panel. Nothing runs while it is closed.
//
//   TinyPower.exe          run in the background
//   TinyPower.exe /next    same as pressing FN+Q
//   TinyPower.exe /quit    stop it
//
// Build: build.cmd, which uses the compiler that comes with Windows.
// Remove: untick "Start with Windows", Exit, delete this folder.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("TinyPower")]
[assembly: System.Reflection.AssemblyProduct("TinyPower")]
[assembly: System.Reflection.AssemblyVersion("1.4.0"), System.Reflection.AssemblyFileVersion("1.4.0")]

class Mode
{
    public readonly string Name;
    public readonly Guid Overlay;   // Windows power mode
    public readonly byte Firmware;  // value for the firmware's mode command
    public readonly Color Color;
    Mode(string name, string overlay, byte firmware, Color color)
    {
        Name = name; Overlay = new Guid(overlay); Firmware = firmware; Color = color;
    }
    public static readonly Mode[] All =
    {
        new Mode("Eco",         "961cc777-2547-4f9d-8174-7d86181b8a7a", 0, Color.FromArgb(94, 204, 116)),
        new Mode("Balanced",    "00000000-0000-0000-0000-000000000000", 1, Color.FromArgb(240, 240, 240)),
        new Mode("Performance", "ded574b5-45a0-4f42-8737-46345c09c238", 2, Color.FromArgb(255, 82, 82)),
    };
}

// The round icons: a leaf, scales and a speedometer. Drawn as shapes on a
// 100 x 100 grid, so they are sharp at any size and need no image files.
static class Art
{
    public static readonly Color Dark = Color.FromArgb(32, 32, 32);

    // solid: dark picture on a coloured disc, for the tiny icon by the clock.
    // Otherwise a coloured picture in a coloured ring, for the pop-up and the panel.
    public static void Draw(Graphics g, float x, float y, float size, int mode, Color main, bool solid)
    {
        Color ink = solid ? Dark : main, back = solid ? main : Dark;
        var before = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TranslateTransform(x, y);
        g.ScaleTransform(size / 100, size / 100);
        using (var fill = new SolidBrush(back)) g.FillEllipse(fill, 1, 1, 98, 98);
        if (!solid) using (var ring = new Pen(main, 6)) g.DrawEllipse(ring, 4, 4, 92, 92);
        else
        {
            // Bigger picture, since there is no ring to leave room for.
            g.TranslateTransform(50, 50); g.ScaleTransform(1.1f, 1.1f); g.TranslateTransform(-50, -50);
        }
        using (var b = new SolidBrush(ink))
        using (var p = Line(ink, solid ? 7 : 5))
        {
            if (mode == 0) Leaf(g, b, p, back);
            else if (mode == 1) Scales(g, b, p);
            else Speedometer(g, b, p);
        }
        g.Restore(before);
    }

    public static Pen Line(Color c, float width)
    {
        return new Pen(c, width) { StartCap = LineCap.Round, EndCap = LineCap.Round };
    }

    static void Leaf(Graphics g, Brush b, Pen p, Color back)
    {
        using (var leaf = new GraphicsPath())
        {
            leaf.AddBezier(34, 67, 18, 40, 44, 26, 75, 25);
            leaf.AddBezier(75, 25, 77, 56, 62, 82, 34, 67);
            g.FillPath(b, leaf);
        }
        g.DrawLine(p, 25, 77, 36, 65);
        using (var vein = Line(back, p.Width * 0.8f)) g.DrawLine(vein, 37, 64, 60, 41);
    }

    static void Scales(Graphics g, Brush b, Pen p)
    {
        g.DrawLine(p, 50, 26, 50, 74);
        g.DrawLine(p, 38, 75, 62, 75);
        g.DrawLine(p, 27, 33, 73, 33);
        foreach (int x in new[] { 27, 73 })
        {
            g.DrawLine(p, x, 33, x, 50);
            g.FillPie(b, x - 14, 38, 28, 26, 0, 180);
        }
    }

    static void Speedometer(Graphics g, Brush b, Pen p)
    {
        g.DrawArc(p, 25, 29, 50, 50, 150, 240);
        g.DrawLine(p, 50, 54, 62, 41);
        g.FillEllipse(b, 44, 48, 12, 12);
    }

    public static Icon TrayIcon(int mode)
    {
        int n = SystemInformation.SmallIconSize.Width;
        using (var picture = new Bitmap(n, n))
        {
            using (var g = Graphics.FromImage(picture)) Draw(g, 0, 0, n, mode, Mode.All[mode].Color, true);
            return Icon.FromHandle(picture.GetHicon());  // three in total, kept until exit
        }
    }
}

// The mascot: TinyMix's body and jelly springs, in yellow, with the mode on his head.
class Blob
{
    static readonly Color Ink = Color.FromArgb(58, 42, 18);
    // Four curves on a 100 x 100 grid. His feet rest at (50, 91).
    static readonly float[] Body = { 16, 74, 14, 46, 31, 32, 50, 32, 69, 32, 86, 46, 84, 74, 83, 88, 69, 91, 50, 91, 31, 91, 17, 88, 16, 74 };

    float stretch, stretchSpeed, lean, leanSpeed;
    public bool Moving, Happy, Blink;
    public float EyeX, EyeY;

    public static float Limit(float v, float most) { return Math.Max(-most, Math.Min(most, v)); }

    public void Open()
    {
        stretch = -0.22f;
        stretchSpeed = lean = leanSpeed = 0;
        Happy = Blink = false;
        Kick(0, 1.8f);
    }

    public void Kick(float up, float side)
    {
        stretchSpeed = Limit(stretchSpeed + up, 6);
        leanSpeed = Limit(leanSpeed + side, 5);
        Moving = true;
    }

    public void Step(float seconds)
    {
        for (; seconds > 0; seconds -= 0.008f)
        {
            float t = Math.Min(seconds, 0.008f);
            stretchSpeed += (-260 * stretch - 9 * stretchSpeed) * t;
            stretch = Limit(stretch + stretchSpeed * t, 0.3f);
            leanSpeed += (-170 * lean - 6.5f * leanSpeed) * t;
            lean = Limit(lean + leanSpeed * t, 0.3f);
        }
        if (Math.Abs(stretch) + Math.Abs(lean) < 0.002f && Math.Abs(stretchSpeed) + Math.Abs(leanSpeed) < 0.03f)
        {
            stretch = stretchSpeed = lean = leanSpeed = 0;
            Moving = false;
        }
    }

    // Where a point of the resting blob is right now.
    PointF At(float x, float y)
    {
        float up = (91 - y) / 60;
        return new PointF(50 + (x - 50) * (1 - 0.6f * stretch) + lean * 40 * up * up, 91 - (91 - y) * (1 + stretch));
    }

    static void Dot(Graphics g, Color c, PointF p, float rx, float ry)
    {
        using (var b = new SolidBrush(c)) g.FillEllipse(b, p.X - rx, p.Y - ry, 2 * rx, 2 * ry);
    }
    static void Half(Graphics g, PointF p, float r, float tilt)
    {
        using (var b = new SolidBrush(Ink)) g.FillPie(b, p.X - r, p.Y - r, 2 * r, 2 * r, tilt, 180);
    }
    static void Curve(Graphics g, float width, PointF p, float rx, float ry, float from, float sweep)
    {
        using (var pen = Art.Line(Ink, width)) g.DrawArc(pen, p.X - rx, p.Y - ry, 2 * rx, 2 * ry, from, sweep);
    }

    public void Draw(Graphics g, float x, float y, float size, int mode)
    {
        var before = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(x, y);
        g.ScaleTransform(size / 100, size / 100);

        Headpiece(g, mode);
        var body = new PointF[Body.Length / 2];
        for (int i = 0; i < body.Length; i++) body[i] = At(Body[2 * i], Body[2 * i + 1]);
        using (var path = new GraphicsPath())
        using (var fill = new LinearGradientBrush(At(50, 26), new PointF(At(50, 26).X, 96), Color.FromArgb(255, 236, 158), Color.FromArgb(255, 181, 46)))
        {
            path.AddBeziers(body);
            g.FillPath(fill, path);
        }
        Dot(g, Color.FromArgb(150, 255, 255, 255), At(32, 45), 4, 2.6f);

        for (int side = -1; side <= 1; side += 2)
        {
            Dot(g, Color.FromArgb(180, 255, 120, 100), At(50 + side * 19, 70), 5, 2.6f);
            var eye = At(50 + side * 10 + EyeX / 4, 63 + EyeY / 4);
            if (Happy) Curve(g, 2.2f, new PointF(eye.X, eye.Y + 2), 4, 3.5f, 200, 140);
            else if (Blink) Curve(g, 2.2f, new PointF(eye.X, eye.Y - 1), 4, 3, 20, 140);
            else if (mode == 0)  // sleepy
            {
                Half(g, eye, 3.8f, side * 17);
                // Lids that droop outwards. Straight ones look annoyed.
                using (var lid = Art.Line(Ink, 1.8f)) g.DrawLine(lid, eye.X - side * 3.6f, eye.Y - 1.2f, eye.X + side * 4.4f, eye.Y + 1.2f);
            }
            else
            {
                float r = mode == 2 ? 4.7f : 3.6f;  // wide awake in Performance
                Dot(g, Ink, eye, r, r * (1 + stretch));
                if (mode == 2) Dot(g, Color.White, new PointF(eye.X + 1.5f, eye.Y - 1.6f), 1.4f, 1.4f);
            }
        }
        var mouth = At(50 + EyeX / 8, 67 + EyeY / 8);
        if (Happy || mode == 2) Half(g, new PointF(mouth.X, mouth.Y + 1.5f), 5, 0);
        else if (mode == 0) Curve(g, 2, new PointF(mouth.X, mouth.Y + 1), 3, 2.4f, 25, 130);
        else Curve(g, 2.4f, mouth, 5, 4, 25, 130);
        g.Restore(before);
    }

    // A leaf for Eco, a ball to balance for Balanced and a lightning bolt for Performance.
    void Headpiece(Graphics g, int mode)
    {
        Color c = Mode.All[mode].Color;
        if (mode == 1)
        {
            var ball = At(50 + lean * 22, 24);
            Dot(g, c, ball, 8, 8);
            Dot(g, Color.White, new PointF(ball.X - 2.6f, ball.Y - 2.8f), 2.2f, 1.8f);
            return;
        }
        using (var fill = new SolidBrush(c))
        using (var path = new GraphicsPath())
        {
            if (mode == 0)
            {
                PointF stem = At(52, 23), tip = At(74, 9);
                using (var pen = Art.Line(Color.FromArgb(63, 154, 85), 3)) g.DrawLine(pen, At(50, 34), stem);
                path.AddBeziers(new[] { stem, At(50, 13), At(60, 7), tip, At(73, 19), At(63, 27), stem });
            }
            else path.AddPolygon(new[] { At(54, 4), At(41, 20), At(49, 20), At(45, 34), At(60, 16), At(52, 16) });
            g.FillPath(fill, path);
        }
    }
}

static class Log
{
    static readonly object Gate = new object();
    static readonly string FilePath = Path.ChangeExtension(Application.ExecutablePath, ".log");
    public static void Write(string text)
    {
        lock (Gate)
        {
            try
            {
                var f = new FileInfo(FilePath);
                if (f.Exists && f.Length > 64 * 1024) f.Delete();
                File.AppendAllText(FilePath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + text + "\r\n");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}

// "Start with Windows". The firmware only listens to administrators, and the
// usual startup list can't give those rights, so this is a sign-in task.
static class Startup
{
    const string Task = "TinyPower";

    public static bool On { get { return File.Exists(Environment.SystemDirectory + @"\Tasks\" + Task); } }

    public static void Toggle()
    {
        bool before = On;
        string file = Path.GetTempFileName(), user = "<UserId>" + Environment.UserName + "</UserId>";
        // The defaults would skip or stop the task on battery power.
        File.WriteAllText(file, ("<Task xmlns='http://schemas.microsoft.com/windows/2004/02/mit/task'><Triggers><LogonTrigger>" + user
            + "</LogonTrigger></Triggers><Principals><Principal>" + user + "<LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>"
            + "<Settings><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT0S</ExecutionTimeLimit></Settings>"
            + "<Actions><Exec><Command>" + Application.ExecutablePath + "</Command></Exec></Actions></Task>").Replace("&", "&amp;"), System.Text.Encoding.Unicode);
        var start = new System.Diagnostics.ProcessStartInfo(Environment.SystemDirectory + @"\schtasks.exe",
            (before ? "/delete" : "/create /xml \"" + file + "\"") + " /f /tn " + Task) { UseShellExecute = false, CreateNoWindow = true };
        using (var p = System.Diagnostics.Process.Start(start)) p.WaitForExit(15000);
        File.Delete(file);
        Log.Write("start with Windows: " + (On ? "on" : "off"));
        if (On == before) MessageBox.Show("Windows did not accept the startup setting.", "TinyPower");
    }
}

// The firmware's mode command, called through Windows' own ACPI driver.
// It can't be read back, so the current mode is only known from what was sent.
static class Firmware
{
    const uint SetPowerMode = 0xED;  // the only command this program ever sends

    [DllImport("advapi32.dll")]
    static extern int WmiOpenBlock(ref Guid id, uint access, out IntPtr block);
    [DllImport("advapi32.dll")]
    static extern int WmiCloseBlock(IntPtr block);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    static extern int WmiExecuteMethodW(IntPtr block, string instance, uint method, uint inSize, byte[] input, ref uint outSize, byte[] output);

    static readonly AutoResetEvent Wake = new AutoResetEvent(false);
    static readonly object Gate = new object();
    static int wanted = -1;
    static bool resend;

    // The same command could mean something else on another model.
    public static bool RightLaptop()
    {
        var name = Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS", "SystemProductName", null) as string;
        return name != null && name.Contains("AERO X16 1VH");
    }

    public static void Start()
    {
        var t = new Thread(Run);
        t.IsBackground = true;
        t.Start();
    }

    public static void Want(int mode)
    {
        lock (Gate) wanted = mode;
        Wake.Set();
    }

    // The firmware picks its limits for charger or battery when it gets the
    // command, so the command has to be sent again when the power source changes.
    public static void Resend()
    {
        lock (Gate) resend = true;
        Wake.Set();
    }

    static void Run()
    {
        int applied = -1;
        while (true)
        {
            Wake.WaitOne();
            while (Wake.WaitOne(400)) { }  // wait until the key presses stop
            int mode; bool again;
            lock (Gate) { mode = wanted; again = resend; resend = false; }
            if (mode < 0 || (mode == applied && !again)) continue;
            int rc = Send(Mode.All[mode].Firmware);
            applied = rc == 0 ? mode : -1;
            Log.Write("firmware: " + Mode.All[mode].Name + (rc == 0 ? "" : " FAILED, code " + rc));
        }
    }

    static int Send(byte value)
    {
        var id = new Guid("ABBC0F75-8EA1-11D1-00A0-C90629100000");
        IntPtr block;
        int rc = WmiOpenBlock(ref id, 0x10, out block);  // WMIGUID_EXECUTE
        if (rc != 0) return rc;
        try
        {
            var output = new byte[64];
            uint size = (uint)output.Length;
            return WmiExecuteMethodW(block, @"ACPI\PNP0C14\DCK_0", SetPowerMode, 1, new[] { value }, ref size, output);
        }
        finally { WmiCloseBlock(block); }
    }
}

static class WindowsPower
{
    [StructLayout(LayoutKind.Sequential)]
    struct Status { public byte AC, Flag, Percent, Saver; public int Life, FullLife; }
    delegate void ModeChanged(int mode, IntPtr context);

    [DllImport("kernel32.dll")]
    static extern bool GetSystemPowerStatus(out Status s);
    [DllImport("powrprof.dll")]
    static extern uint PowerGetEffectiveOverlayScheme(out Guid mode);
    [DllImport("powrprof.dll")]
    static extern uint PowerSetActiveOverlayScheme(Guid mode);
    [DllImport("powrprof.dll")]
    static extern int PowerRegisterForEffectivePowerModeNotifications(uint version, ModeChanged callback, IntPtr context, out IntPtr handle);

    [DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr window, uint message, IntPtr w, IntPtr l);

    static readonly ModeChanged Callback = OnModeChanged;  // kept so it isn't garbage collected
    static IntPtr listener;

    public static int PluggedIn() { Status s; return GetSystemPowerStatus(out s) ? s.AC : 255; }
    public static bool EnergySaver() { Status s; return GetSystemPowerStatus(out s) && s.Saver == 1; }

    public static int Current()
    {
        Guid g;
        if (PowerGetEffectiveOverlayScheme(out g) != 0) return 1;
        int i = Array.FindIndex(Mode.All, m => m.Overlay == g);
        return i < 0 ? 1 : i;
    }

    public static uint Set(int mode) { return PowerSetActiveOverlayScheme(Mode.All[mode].Overlay); }

    // Windows calls back once right away and then on every change.
    public static void Follow(IntPtr window)
    {
        listener = window;
        IntPtr handle;
        int rc = PowerRegisterForEffectivePowerModeNotifications(1, Callback, IntPtr.Zero, out handle);
        if (rc != 0) { Log.Write("can't follow Windows' power mode, code " + rc); OnModeChanged(Current() + 1, IntPtr.Zero); }
    }

    static void OnModeChanged(int mode, IntPtr context)
    {
        // 0 energy saver, 1 best efficiency, 2 balanced, 3 better, 4 best performance
        int ours = mode <= 1 ? 0 : mode == 2 ? 1 : 2;
        Firmware.Want(ours);
        PostMessage(listener, Listener.Changed, (IntPtr)ours, (IntPtr)(mode == 0 ? 1 : 0));
    }
}

// A small dark window with rounded corners and no frame.
class DarkWindow : Form
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr h, int attribute, ref int value, int size);

    protected int mode;
    protected readonly float s;  // screen scaling, 1.5 at 150%

    protected DarkWindow()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Art.Dark;
        DoubleBuffered = true;
        using (var g = CreateGraphics()) s = g.DpiX / 96f;
    }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = 2;
        DwmSetWindowAttribute(Handle, 33, ref round, 4);
    }
    protected static void Write(Graphics g, string text, string font, float size, Color c, RectangleF where, StringAlignment vertical)
    {
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
        using (var f = new Font(font, size))
        using (var b = new SolidBrush(c))
        using (var format = new StringFormat { LineAlignment = vertical })
            g.DrawString(text, f, b, where, format);
    }
}

// The pop-up shown for a moment after a key press. Never takes focus or clicks.
class Label : DarkWindow
{
    readonly System.Windows.Forms.Timer hide = new System.Windows.Forms.Timer();
    string text = "";

    public Label()
    {
        Opacity = 0.95;
        hide.Interval = 1500;
        hide.Tick += delegate { hide.Stop(); Hide(); };
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x08000000 | 0x80 | 0x8 | 0x20;  // no activate, tool window, topmost, click-through
            return p;
        }
    }

    public void Display(string what, int icon)
    {
        text = what; mode = icon;
        var area = Screen.PrimaryScreen.WorkingArea;
        var size = new Size((int)(232 * s), (int)(72 * s));
        Bounds = new Rectangle(area.Left + (area.Width - size.Width) / 2, area.Bottom - size.Height - (int)(48 * s), size.Width, size.Height);
        Invalidate();
        if (!Visible) Show();
        hide.Stop();
        hide.Start();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Art.Draw(e.Graphics, 14 * s, 12 * s, 48 * s, mode, Mode.All[mode].Color, false);
        Write(e.Graphics, text, "Segoe UI Semibold", 13, Color.White, new RectangleF(74 * s, 0, Width - 74 * s, Height), StringAlignment.Center);
    }
}

// The panel behind the icon by the clock: the blob, the mode in use and three buttons.
class Panel : DarkWindow
{
    static readonly Random Dice = new Random();
    readonly Blob blob = new Blob();
    readonly System.Windows.Forms.Timer frame = new System.Windows.Forms.Timer();  // only runs while open
    readonly Action<int> pick;
    readonly Rectangle blobArea;
    int hover = -1;  // 0 to 2 a mode, 3 the blob
    int last, closed, blinkAt, happyUntil;

    public Panel(Action<int> pick)
    {
        this.pick = pick;
        TopMost = true;
        KeyPreview = true;
        Size = new Size((int)(300 * s), (int)(196 * s));
        blobArea = new Rectangle(0, 0, (int)(124 * s), (int)(120 * s));
        frame.Tick += delegate { Frame(); };
        KeyDown += (o, e) => { if (e.KeyCode == Keys.Escape) Shut(); };
        Deactivate += delegate { Shut(); };
    }
    protected override CreateParams CreateParams
    {
        get { var p = base.CreateParams; p.ExStyle |= 0x80; return p; }  // keep it out of Alt+Tab
    }

    public void Toggle()
    {
        // Clicking the icon while the panel is open closes it first, because it loses focus.
        if (Visible || Environment.TickCount - closed < 400) { Shut(); return; }
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        int gap = (int)(12 * s);
        Location = new Point(
            Math.Max(area.Left + gap, Math.Min(Cursor.Position.X - Width / 2, area.Right - Width - gap)),
            area.Bottom - Height - gap);
        blob.Open();
        hover = -1;
        last = Environment.TickCount;
        blinkAt = last + 2500;
        Show();
        Activate();
        frame.Interval = 15;
        frame.Start();
    }

    void Shut()
    {
        if (!Visible) return;
        frame.Stop();
        closed = Environment.TickCount;
        Hide();
    }

    public void SetMode(int now)
    {
        bool changed = now != mode;
        mode = now;
        Invalidate();
        if (changed && Visible) blob.Kick(1.2f + mode, mode == 2 ? -3 : 1.4f);
    }

    void Frame()
    {
        int now = Environment.TickCount;
        bool redraw = blob.Moving;
        if (blob.Moving) blob.Step(Math.Min(now - last, 50) / 1000f);
        last = now;

        var mouse = PointToClient(Cursor.Position);
        float x = Blob.Limit((mouse.X / s - 64) * 12 / 140, 12), y = Blob.Limit((mouse.Y / s - 78) * 8 / 90, 8);
        if (Math.Abs(x - blob.EyeX) + Math.Abs(y - blob.EyeY) > 0.3f) { blob.EyeX = x; blob.EyeY = y; redraw = true; }

        if (blob.Happy && now - happyUntil >= 0) { blob.Happy = false; redraw = true; }
        if (now - blinkAt >= 0)
        {
            blob.Blink = !blob.Blink;
            blinkAt = now + (blob.Blink ? 120 : Dice.Next(2500, 7000));
            if (blob.Blink && Dice.Next(4) == 0) blob.Kick(0.5f, Side(1.2f));  // a little idle wiggle
            redraw = true;
        }
        if (redraw) Invalidate(blobArea);
        frame.Interval = blob.Moving ? 15 : 40;  // slower when he is only watching the mouse
    }

    static float Side(float push) { return Dice.Next(2) == 0 ? push : -push; }

    int Hit(Point p)
    {
        for (int i = 0; i < 3; i++) if (Button(i).Contains(p)) return i;
        return new RectangleF(14 * s, 40 * s, 100 * s, 72 * s).Contains(p) ? 3 : -1;
    }
    RectangleF Button(int i) { return new RectangleF((30 + 92 * i) * s, 124 * s, 56 * s, 56 * s); }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int now = Hit(e.Location);
        if (now == hover) return;
        hover = now;
        Cursor = now < 0 ? Cursors.Default : Cursors.Hand;
        if (now == 3) blob.Kick(0.85f, 0.7f);
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        int at = Hit(e.Location);
        if (e.Button != MouseButtons.Left || at < 0) return;
        if (at < 3) { pick(at); return; }
        blob.Happy = true;
        happyUntil = Environment.TickCount + 900;
        blob.Kick(3.2f, Side(2.2f));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (e.ClipRectangle.IntersectsWith(blobArea)) blob.Draw(g, 12 * s, 14 * s, 104 * s, mode);
        if (blobArea.Contains(e.ClipRectangle)) return;  // just an animation frame
        Write(g, Mode.All[mode].Name, "Segoe UI Semibold", 14, Color.White, new RectangleF(124 * s, 34 * s, 176 * s, 40 * s), StringAlignment.Far);
        string detail = WindowsPower.EnergySaver() ? "Energy Saver on" : WindowsPower.PluggedIn() == 1 ? "Plugged in" : "On battery";
        Write(g, detail, "Segoe UI", 10, Color.FromArgb(179, 179, 179), new RectangleF(125 * s, 74 * s, 176 * s, 30 * s), StringAlignment.Near);
        for (int i = 0; i < 3; i++)
        {
            int grey = i == hover ? 190 : 125;
            var r = Button(i);
            Art.Draw(g, r.X, r.Y, r.Width, i, i == mode ? Mode.All[i].Color : Color.FromArgb(grey, grey, grey), false);
        }
    }
}

// Hidden window that receives the key, power changes and the /next and /quit commands.
class Listener : NativeWindow
{
    const int Fn = 0x83, Q = 0x51;  // key codes, also used as the hotkey ids
    const uint NoRepeat = 0x4000;

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, int key);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr window, int id);
    [DllImport("user32.dll")]
    static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll")]
    static extern bool ChangeWindowMessageFilter(uint message, uint how);

    public static readonly uint Next = RegisterWindowMessage("TinyPower.Next");
    public static readonly uint Quit = RegisterWindowMessage("TinyPower.Quit");
    public const uint Changed = 0x8001;  // the mode in use is now w, l is 1 if Energy Saver chose it

    readonly Label label = new Label();
    readonly Panel panel;
    readonly NotifyIcon tray = new NotifyIcon();
    readonly Icon[] icons = { Art.TrayIcon(0), Art.TrayIcon(1), Art.TrayIcon(2) };
    readonly System.Windows.Forms.Timer settle = new System.Windows.Forms.Timer();
    readonly System.Windows.Forms.Timer held = new System.Windows.Forms.Timer();  // only runs while FN is down
    int pluggedIn = WindowsPower.PluggedIn();
    int mode, heldSince;

    public Listener()
    {
        panel = new Panel(i => { if (!WindowsPower.EnergySaver()) Use(i); });
        var startup = new MenuItem("Start with Windows", delegate { Startup.Toggle(); });
        tray.ContextMenu = new ContextMenu(new[] { startup, new MenuItem("Exit", delegate { Application.ExitThread(); }) });
        tray.ContextMenu.Popup += delegate { startup.Checked = Startup.On; };
        // Explorer runs without administrator rights. Let it say that it restarted, or the icon would stay gone.
        ChangeWindowMessageFilter(RegisterWindowMessage("TaskbarCreated"), 1);
        tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) panel.Toggle(); };
        settle.Interval = 2000;  // let the charger or the wake-up settle first
        settle.Tick += delegate { settle.Stop(); Firmware.Resend(); };
        held.Interval = 20;
        held.Tick += delegate
        {
            // Give Q back when FN is let go, or after 5 s in case Windows missed that (going to sleep, for example).
            if (GetAsyncKeyState(Fn) < 0 && Environment.TickCount - heldSince < 5000) return;
            held.Stop();
            UnregisterHotKey(Handle, Q);
        };
        CreateHandle(new CreateParams { Caption = "TinyPower" });
        if (!RegisterHotKey(Handle, Fn, NoRepeat, Fn)) Log.Write("can't use the FN key, code " + Marshal.GetLastWin32Error());
    }

    void HotKey(int key)
    {
        if (key == Q) { Log.Write("FN+Q"); Switch(); }
        else if (RegisterHotKey(Handle, Q, NoRepeat, Q)) { heldSince = Environment.TickCount; held.Start(); }
    }

    void Switch()
    {
        // Windows holds the lowest mode while Energy Saver is on, so say so instead of pretending.
        if (WindowsPower.EnergySaver()) { label.Display("Energy Saver on", 0); return; }
        int next = (WindowsPower.Current() + 1) % Mode.All.Length;
        if (!Use(next)) label.Display("Couldn't switch", mode);
        else if (!panel.Visible) label.Display(Mode.All[next].Name, next);  // an open panel already shows it
    }

    static bool Use(int next)
    {
        uint rc = WindowsPower.Set(next);
        Log.Write("Windows: " + Mode.All[next].Name + (rc == 0 ? "" : " FAILED, code " + rc));
        return rc == 0;
    }

    void ShowInTray(int now, bool energySaver)
    {
        mode = now;
        panel.SetMode(now);
        tray.Icon = icons[now];
        tray.Text = "Power mode: " + (energySaver ? "Eco (Energy Saver)" : Mode.All[now].Name);
        tray.Visible = true;
    }

    public void Close()
    {
        tray.Dispose();  // or the icon would stay behind until the mouse passes over it
        DestroyHandle();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x312) HotKey(m.WParam.ToInt32());  // WM_HOTKEY
        else if (m.Msg == 0x218)                         // WM_POWERBROADCAST
        {
            panel.Invalidate();  // it says whether the laptop is plugged in
            int now = WindowsPower.PluggedIn(), what = m.WParam.ToInt32();
            if (now != pluggedIn || what == 0x12) { pluggedIn = now; settle.Stop(); settle.Start(); }
        }
        else if (m.Msg == Changed) ShowInTray(m.WParam.ToInt32(), m.LParam != IntPtr.Zero);
        else if (m.Msg == Next) Switch();
        else if (m.Msg == Quit) Application.ExitThread();
        base.WndProc(ref m);
    }
}

static class Program
{
    [DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr window, uint message, IntPtr w, IntPtr l);
    [DllImport("user32.dll")]
    static extern bool SetProcessDpiAwarenessContext(IntPtr context);

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length > 0)
        {
            uint message = args[0] == "/next" ? Listener.Next : args[0] == "/quit" ? Listener.Quit : 0;
            if (message == 0) return 2;
            return PostMessage((IntPtr)0xFFFF, message, IntPtr.Zero, IntPtr.Zero) ? 0 : 1;
        }
        bool first;
        using (new Mutex(true, "TinyPower", out first))
        {
            if (!first) return 0;
            if (!Firmware.RightLaptop()) { Log.Write("not an AERO X16 1VH, stopping"); return 3; }
            SetProcessDpiAwarenessContext((IntPtr)(-4));  // sharp on scaled screens
            Log.Write("started");
            Firmware.Start();
            var listener = new Listener();
            WindowsPower.Follow(listener.Handle);
            Application.Run();
            listener.Close();
            Log.Write("stopped");
        }
        return 0;
    }
}
