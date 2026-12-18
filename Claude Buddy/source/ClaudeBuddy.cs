// Claude Buddy - a small desktop character that shows what Claude Code is doing.
// C# 5, .NET Framework 4.8 (part of Windows). Build with build.ps1 in this folder.
// He waves "Hey <name>!!!" (name= in settings.txt) when he starts, wakes and every 30 minutes, and types on his laptop only while you use
// the keyboard (only the fact that a key was pressed is noticed, never which key).
//   ClaudeBuddy.exe              start him (or wake him from a nap)
//   ClaudeBuddy.exe quit         close him and put the normal wallpaper back
//   ClaudeBuddy.exe hook <what>  run by Claude Code: passes the event on, prints nothing
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

static class Program
{
    public const string Title = "ClaudeBuddyWindow";

    [STAThread]
    static int Main(string[] a)
    {
        if (a.Length > 1 && a[0] == "hook") { try { Hook(a[1]); } catch { } return 0; }
        if (a.Length > 0 && a[0] == "quit") { Send("quit"); return 0; }
        bool first;
        using (var m = new Mutex(true, "ClaudeBuddy.SingleInstance", out first))
        {
            if (!first) { Send("wake"); return 0; }
            try { Native.SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { }
            Application.EnableVisualStyles();
            Application.Run(new Buddy());
        }
        return 0;
    }

    static void Hook(string what)
    {
        // Only the session id and two paths are used. Prompts and tool contents are cut off and ignored.
        string s = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8).ReadToEnd();
        foreach (string k in new[] { "\"tool_input\"", "\"prompt\"", "\"tool_response\"", "\"last_assistant_message\"" })
        {
            int i = s.IndexOf(k, StringComparison.Ordinal);
            if (i > 0) s = s.Substring(0, i);
        }
        Send(what + "\t" + Get(s, "session_id") + "\t" + Get(s, "cwd") + "\t" + Get(s, "transcript_path"));
    }
    static string Get(string s, string k)
    {
        var m = Regex.Match(s, "\"" + k + "\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
        return m.Success ? Regex.Unescape(m.Groups[1].Value) : "";
    }
    static void Send(string msg)
    {
        IntPtr h = Native.FindWindow(null, Title);
        if (h == IntPtr.Zero) return;
        var d = new Native.COPYDATA(); d.cb = (msg.Length + 1) * 2; d.p = Marshal.StringToHGlobalUni(msg);
        IntPtr r; Native.SendMessageTimeout(h, 0x4A, IntPtr.Zero, ref d, 2, 1000, out r);
        Marshal.FreeHGlobal(d.p);
    }
}

class Session
{
    public string State = "", Cwd = "", Log = "";
    public DateTime At;
    public long Pos = -1;
}

class Buddy : Form
{
    // Wallpaper measurements, in the picture's own 1920 x 1080 pixels.
    const int U = 7, CarX = 1044, CarFeet = 579, CW = 460, CH = 200, OX = 174, Feet = 190;
    static readonly Color Body = Color.FromArgb(217, 119, 86), Ink = Color.FromArgb(17, 13, 11), Cream = Color.FromArgb(255, 225, 200),
        Orange = Color.FromArgb(255, 122, 45), Hot = Color.FromArgb(226, 88, 58), Sweat = Color.FromArgb(143, 211, 255), Red = Color.FromArgb(255, 107, 94);

    readonly string dir = AppDomain.CurrentDomain.BaseDirectory;
    readonly string wallFull, wallEmpty, settingsFile;
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly Dictionary<string, Session> sessions = new Dictionary<string, Session>();

    float S = 1;
    IntPtr dc, dib, oldBmp;
    Bitmap bmp, glow;
    Graphics g;
    Font bubbleFont;
    string mood = "idle", place = "bar", want = "bar", lastKey = "", lastCwd = "", alert = "";
    double since, jumpAt = -9, hearts = -9, lastActive, nextPlace, nextSlow, nextLog, sink, alertUntil = -1, nextHot, nextLow;
    bool jumping, hiddenNow, hasCar, quitting, down, dragging, warnings = true;
    DateTime napUntil = DateTime.MinValue;
    Point jumpFrom, downAt;
    int hotCount, barOffset = 154, downOffset;
    bool greetPending;
    string userName = ""; // from settings.txt "name=", shown in the greeting
    double greetAt = -9, typedAt = -99;

    double Now { get { return clock.Elapsed.TotalSeconds; } }

    public Buddy()
    {
        Text = Program.Title; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual; TopMost = true;
        string tools = Path.GetDirectoryName(dir.TrimEnd('\\'));
        wallFull = Path.Combine(tools, @"Beetle Garage Wallpaper\01 - light 100%.png");
        wallEmpty = Path.Combine(tools, @"Beetle Garage Wallpaper\02 - empty roof.png");
        settingsFile = Path.Combine(dir, "settings.txt");
        LoadSettings(); BuildMenu();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += delegate { BeginInvoke((Action)Setup); };
        timer.Tick += delegate { try { Step(); } catch (Exception e) { Debug.WriteLine(e); } };
    }
    // Layered, tool window, never takes focus, always on top.
    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x80000 | 0x80 | 0x8000000 | 0x8; return p; } }
    protected override bool ShowWithoutActivation { get { return true; } }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e); Setup(); Wallpaper();
        place = "bar"; want = hasCar && !CarCovered() ? "car" : "bar"; // start on the taskbar, then jump up
        greetPending = true;
        lastActive = Now; timer.Interval = 60; timer.Start();
    }

    // ---------- settings and menu ----------
    void LoadSettings()
    {
        try
        {
            foreach (string l in File.ReadAllLines(settingsFile))
            {
                string[] p = l.Split('='); int n;
                if (p[0] == "taskbarOffset" && int.TryParse(p[1], out n)) barOffset = n;
                if (p[0] == "warnings") warnings = p[1] == "1";
                if (p[0] == "name") userName = p[1].Trim();
            }
        }
        catch { }
    }
    void SaveSettings()
    {
        try { File.WriteAllText(settingsFile, "taskbarOffset=" + barOffset + "\r\nwarnings=" + (warnings ? "1" : "0") + "\r\nname=" + userName + "\r\n"); } catch { }
    }
    void BuildMenu()
    {
        var m = new ContextMenuStrip();
        m.Items.Add("Open VS Code", null, delegate { OpenCode(); });
        var w = new ToolStripMenuItem("Memory and battery warnings"); w.Checked = warnings;
        w.Click += delegate { warnings = !warnings; w.Checked = warnings; SaveSettings(); };
        m.Items.Add(w);
        m.Items.Add("Hide for 1 hour", null, delegate { napUntil = DateTime.Now.AddHours(1); SetWall(wallEmpty, wallFull); });
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("Close", null, delegate { Quit(); });
        ContextMenuStrip = m;
    }
    void Quit()
    {
        if (quitting) return;
        quitting = true; timer.Stop(); Hide(); SetWall(wallEmpty, wallFull); Close();
    }

    // ---------- wallpaper ----------
    static string CurrentWall() { var b = new StringBuilder(600); Native.SystemParametersInfo(0x73, 600, b, 0); return b.ToString(); }
    static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
    static void SetWall(string from, string to)
    {
        if (Same(CurrentWall(), from) && File.Exists(to)) Native.SystemParametersInfo(20, 0, new StringBuilder(to), 3);
    }
    // While he is out, use the picture with the empty roof, so there is only one of him.
    void Wallpaper() { SetWall(wallFull, wallEmpty); hasCar = Same(CurrentWall(), wallEmpty); }

    // ---------- screen layout ----------
    Rectangle Scr { get { return Screen.PrimaryScreen.Bounds; } }
    int BarY { get { return Screen.PrimaryScreen.WorkingArea.Bottom; } }
    Point CarPos() // Windows "fill" scaling, centred
    {
        var b = Scr;
        return new Point((int)Math.Round(b.X + (b.Width - 1920 * S) / 2 + (CarX - OX) * S), (int)Math.Round(b.Y + (b.Height - 1080 * S) / 2 + (CarFeet - Feet) * S));
    }
    Point BarPos() { return new Point((int)Math.Round(Scr.Right - (barOffset + OX) * S), (int)Math.Round(BarY - Feet * S)); }
    Point Home(string p) { return p == "car" ? CarPos() : BarPos(); }

    void Setup()
    {
        S = Math.Max(Scr.Width / 1920f, Scr.Height / 1080f);
        if (g != null)
        {
            g.Dispose(); bmp.Dispose(); Native.SelectObject(dc, oldBmp); Native.DeleteObject(dib); Native.DeleteDC(dc);
            bubbleFont.Dispose(); glow.Dispose();
        }
        int w = (int)(CW * S), h = (int)(CH * S);
        var bi = new Native.BMI(); bi.size = 40; bi.w = w; bi.h = -h; bi.planes = 1; bi.bits = 32;
        dc = Native.CreateCompatibleDC(IntPtr.Zero); IntPtr px;
        dib = Native.CreateDIBSection(dc, ref bi, 0, out px, IntPtr.Zero, 0); oldBmp = Native.SelectObject(dc, dib);
        bmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, px);
        g = Graphics.FromImage(bmp); g.PixelOffsetMode = PixelOffsetMode.Half; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        bubbleFont = new Font("Segoe UI Semibold", 22, GraphicsUnit.Pixel);
        glow = MakeGlow(); lastKey = "";
    }
    static Bitmap MakeGlow() // soft orange light around him, drawn once and reused
    {
        const int M = 30, W = 112 + 2 * M, H = 70 + 2 * M;
        var a = new float[W * H];
        var parts = new[] { new Rectangle(14, 0, 84, 56), new Rectangle(0, 21, 112, 14), new Rectangle(21, 56, 7, 14), new Rectangle(35, 56, 7, 14), new Rectangle(70, 56, 7, 14), new Rectangle(84, 56, 7, 14) };
        foreach (var r in parts)
            for (int y = r.Top; y < r.Bottom; y++)
                for (int x = r.Left; x < r.Right; x++) a[(y + M) * W + x + M] = 1;
        for (int pass = 0; pass < 3; pass++)
        {
            var t = new float[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float s = 0;
                    for (int k = -8; k <= 8; k++) { int q = x + k; if (q >= 0 && q < W) s += a[y * W + q]; }
                    t[y * W + x] = s / 17;
                }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float s = 0;
                    for (int k = -8; k <= 8; k++) { int q = y + k; if (q >= 0 && q < H) s += t[q * W + x]; }
                    a[y * W + x] = s / 17;
                }
        }
        var b = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++) b.SetPixel(x, y, Color.FromArgb((int)(a[y * W + x] * 190), Orange));
        return b;
    }

    // ---------- what is on the screen ----------
    bool CarCovered()
    {
        var p = CarPos(); bool hit = false;
        var car = new Rectangle(p.X + (int)(OX * S), p.Y + (int)((Feet - 70) * S), (int)(112 * S), (int)(70 * S));
        Native.EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            if (h == Handle || !Native.IsWindowVisible(h) || Native.IsIconic(h)) return true;
            int ex = Native.GetWindowLong(h, -20);
            if ((ex & 0x80) != 0 || (ex & 0x20) != 0) return true; // tool windows and click-through overlays
            Native.RECT r;
            if (!Native.GetWindowRect(h, out r) || !r.ToRect().IntersectsWith(car)) return true;
            int cloaked; Native.DwmGetWindowAttribute(h, 14, out cloaked, 4);
            if (cloaked != 0) return true;
            string c = Class(h);
            if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Windows.UI.Core.CoreWindow" || c == "XamlExplorerHostIslandWindow") return true;
            hit = true; return false;
        }, IntPtr.Zero);
        return hit;
    }
    static string Class(IntPtr h) { var b = new StringBuilder(100); Native.GetClassName(h, b, 100); return b.ToString(); }
    bool FullScreenApp()
    {
        IntPtr h = Native.GetForegroundWindow();
        if (h == IntPtr.Zero || h == Handle) return false;
        Native.RECT r;
        if (!Native.GetWindowRect(h, out r) || !r.ToRect().Contains(Scr)) return false;
        string c = Class(h);
        return c != "Progman" && c != "WorkerW" && c != "Windows.UI.Core.CoreWindow" && c != "XamlExplorerHostIslandWindow";
    }

    // ---------- news from Claude Code ----------
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x4A)
        {
            var d = (Native.COPYDATA)Marshal.PtrToStructure(m.LParam, typeof(Native.COPYDATA));
            string s = d.cb > 2 && d.cb < 20000 ? Marshal.PtrToStringUni(d.p, d.cb / 2 - 1) : "";
            m.Result = new IntPtr(1);
            BeginInvoke((Action)delegate { Event(s.Split('\t')); });
            return;
        }
        if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; } // do not take focus when clicked
        base.WndProc(ref m);
    }
    void Event(string[] p)
    {
        if (p[0] == "quit") { Quit(); return; }
        if (p[0] == "wake") { napUntil = DateTime.MinValue; Wallpaper(); greetPending = true; lastActive = Now; return; }
        if (p.Length < 4) return;
        if (p[0] == "end") { sessions.Remove(p[1]); return; }
        if (p[0] != "work" && p[0] != "ask" && p[0] != "done") return;
        Session s;
        if (!sessions.TryGetValue(p[1], out s)) sessions[p[1]] = s = new Session();
        s.State = p[0]; s.At = DateTime.Now; s.Cwd = p[2]; s.Log = p[3]; s.Pos = -1;
        lastCwd = p[2];
        if (p[0] == "done") since = Now;
    }
    // Claude Code does not announce "the user pressed stop" or "the question was answered", but its log shows both.
    void WatchLogs()
    {
        foreach (var s in sessions.Values)
        {
            double age = (DateTime.Now - s.At).TotalSeconds;
            if (s.State == "work" && age > 1800 || s.State == "ask" && age > 7200) { s.State = ""; continue; }
            if (s.State != "work" && s.State != "ask" || age < 1.5 && s.Pos < 0 || s.Log == "") continue;
            try
            {
                using (var f = new FileStream(s.Log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (s.Pos < 0 || f.Length < s.Pos) { s.Pos = f.Length; continue; }
                    if (f.Length == s.Pos) continue;
                    int n = (int)Math.Min(f.Length - s.Pos, 262144);
                    f.Seek(-n, SeekOrigin.End);
                    var b = new byte[n]; n = f.Read(b, 0, n); s.Pos = f.Length;
                    string t = Encoding.UTF8.GetString(b, 0, n);
                    if (t.Contains("\"text\":\"[Request interrupted by user")) s.State = "";
                    else
                    {
                        s.At = DateTime.Now;
                        if (s.State == "ask" && t.Contains("\"type\":\"tool_result\"")) s.State = "work";
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
    string ChooseMood()
    {
        bool work = false; double done = 1e9;
        foreach (var s in sessions.Values)
        {
            if (s.State == "ask") return "ask";
            if (s.State == "work") work = true;
            if (s.State == "done") done = Math.Min(done, (DateTime.Now - s.At).TotalSeconds);
        }
        if (Now - greetAt < 6) return "hello";
        if (done < 8) return "done";
        if (Now - typedAt < 3) { lastActive = Now; return "work"; } // you are typing
        if (done < 120) return "done";
        if (Now < alertUntil) return alert;
        return Now - lastActive > 60 ? "sleep" : "idle"; // no keyboard for a minute: nap
    }
    void CheckHealth()
    {
        if (!warnings || Now < alertUntil) return;
        var m = new Native.MEM(); m.len = (uint)Marshal.SizeOf(typeof(Native.MEM)); Native.GlobalMemoryStatusEx(ref m);
        hotCount = m.load >= 92 ? hotCount + 1 : 0;
        var p = SystemInformation.PowerStatus;
        bool low = p.PowerLineStatus == PowerLineStatus.Offline && p.BatteryLifePercent <= .20f;
        if (low && Now >= nextLow) { alert = "low"; alertUntil = Now + 12; nextLow = Now + 600; }
        else if (hotCount >= 5 && Now >= nextHot) { alert = "hot"; alertUntil = Now + 12; nextHot = Now + 1800; }
    }

    // ---------- mouse ----------
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) { down = true; dragging = false; downAt = Cursor.Position; downOffset = barOffset; }
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!down || place != "bar" || jumping) return;
        int dx = Cursor.Position.X - downAt.X;
        if (Math.Abs(dx) > 6) dragging = true;
        if (dragging) { barOffset = Math.Max(112, Math.Min((int)(Scr.Width / S), downOffset - (int)(dx / S))); Step(); }
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (!down || e.Button != MouseButtons.Left) return;
        down = false;
        if (dragging) { dragging = false; SaveSettings(); return; }
        foreach (var s in sessions.Values) if (s.State == mood) lastCwd = s.Cwd;
        foreach (var s in sessions.Values)
        {
            if (s.State == "done") s.State = "";
            else if (s.State == "ask") { s.State = "work"; s.At = DateTime.Now; }
        }
        alertUntil = -1; hearts = lastActive = Now;
        OpenCode();
    }
    void OpenCode()
    {
        var found = new List<KeyValuePair<IntPtr, string>>(); var ids = new HashSet<uint>();
        foreach (var p in Process.GetProcessesByName("Code")) { ids.Add((uint)p.Id); p.Dispose(); }
        Native.EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            uint id; Native.GetWindowThreadProcessId(h, out id);
            if (!ids.Contains(id) || !Native.IsWindowVisible(h)) return true;
            var b = new StringBuilder(400); Native.GetWindowText(h, b, 400); string t = b.ToString();
            if (t.Contains("Visual Studio Code")) found.Add(new KeyValuePair<IntPtr, string>(h, t));
            return true;
        }, IntPtr.Zero);
        if (found.Count == 0)
        {
            string exe = Environment.ExpandEnvironmentVariables(@"%LOCALAPPDATA%\Programs\Microsoft VS Code\Code.exe");
            try { if (File.Exists(exe)) Process.Start(exe); } catch { }
            return;
        }
        IntPtr pick = found[0].Key;
        for (string d = lastCwd; !string.IsNullOrEmpty(d); d = Path.GetDirectoryName(d)) // the window that has this project open
        {
            string n = Path.GetFileName(d); bool ok = false;
            if (n == "") break;
            foreach (var f in found)
                if (f.Value.IndexOf(n + " - Visual Studio Code", StringComparison.OrdinalIgnoreCase) >= 0) { pick = f.Key; ok = true; break; }
            if (ok) break;
        }
        if (Native.IsIconic(pick)) Native.ShowWindow(pick, 9);
        Native.SetForegroundWindow(pick);
    }

    // ---------- every tick ----------
    void Step()
    {
        double t = Now;
        if (t >= nextPlace)
        {
            nextPlace = t + .4;
            bool hide = DateTime.Now < napUntil || FullScreenApp();
            if (hide != hiddenNow) { hiddenNow = hide; Native.ShowWindow(Handle, hide ? 0 : 8); lastKey = ""; }
            string w = hasCar && !CarCovered() ? "car" : "bar";
            if (w == want && w != place && !jumping && !dragging) // two checks in a row must agree
            {
                if (hiddenNow) place = w;
                else { jumpFrom = Home(place); place = w; jumping = true; jumpAt = t; }
            }
            want = w;
            if (!greetPending && greetAt > 0 && t - greetAt >= 1800) greetPending = true; // wave every 30 minutes
            if (greetPending && !jumping && w == place) { greetPending = false; greetAt = t; }
        }
        CheckTyping();
        if (t >= nextLog)
        {
            nextLog = t + 2; WatchLogs();
            if (DateTime.Now >= napUntil) Wallpaper();
            if (!hiddenNow) Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13);
        }
        if (t >= nextSlow) { nextSlow = t + 10; CheckHealth(); }
        string m = ChooseMood();
        if (m != mood) { mood = m; since = t; }
        if (hiddenNow) { timer.Interval = 400; return; }

        Point at = Home(place);
        if (jumping)
        {
            double k = (t - jumpAt) / .95;
            if (k >= 1) { jumping = false; sink = 0; }
            else at = new Point((int)(jumpFrom.X + (at.X - jumpFrom.X) * k), (int)(jumpFrom.Y + (at.Y - jumpFrom.Y) * k - Math.Sin(k * Math.PI) * 260 * S));
        }
        var c = Cursor.Position;
        var me = new Rectangle(at.X + (int)((OX - 8) * S), at.Y + (int)((Feet - 78 + (place == "bar" ? sink : 0)) * S), (int)(128 * S), (int)(80 * S));
        bool peek = place == "bar" && !jumping && (mood == "idle" || mood == "sleep") && !me.Contains(c) && !down && t - hearts > 1.6;
        double target = peek ? (mood == "sleep" ? 45 : 38) : 0;
        bool sliding = Math.Abs(target - sink) > .5;
        sink = sliding ? sink + (target - sink) * .3 : target;
        Draw(t, at, c);
        bool lively = t - hearts < 1.5 || mood == "hello" || mood == "ask" || mood == "hot" || mood == "done" && t - since < 6;
        int iv = jumping ? 15 : sliding ? 30 : lively ? 60 : mood == "sleep" || mood == "done" ? 250 : 110;
        if (timer.Interval != iv) timer.Interval = iv;
    }

    // Is any keyboard key down (or pressed since the last check)? Mouse buttons and the wheel are skipped.
    // Only a yes or no is kept, never which key.
    void CheckTyping()
    {
        for (int k = 8; k < 255; k++)
            if ((Native.GetAsyncKeyState(k) & 0x8001) != 0) { typedAt = Now; return; }
    }

    // ---------- drawing, on the wallpaper's 7-pixel grid ----------
    void R(double x, double y, double w, double h, Color c)
    {
        using (var b = new SolidBrush(c)) g.FillRectangle(b, (float)(x * U), (float)(y * U), (float)(w * U), (float)(h * U));
    }
    static Color Fade(Color c, double a) { return Color.FromArgb((int)(255 * Math.Max(0, Math.Min(1, a))), c); }

    void Draw(double t, Point at, Point cur)
    {
        double T = t - since, dy = 0, aL = 3, aR = 3, look = 0, lean = 0, leg = 2;
        string eye = "open"; bool air = jumping; int extra = 0;
        if (air) { eye = "happy"; aL = aR = 1; leg = 1; }
        else switch (mood)
        {
            case "idle":
                if (t % 4.2 < .15) eye = "shut";
                int mid = at.X + (int)((OX + 56) * S);
                look = cur.X < mid - 90 * S ? -.5 : cur.X > mid + 90 * S ? .5 : 0;
                break;
            case "work": // at his desk, looking at the monitor on his right
                eye = t % 3 < .15 ? "shut" : "down"; look = .5;
                bool b = (int)(t * 6) % 2 == 0; aL = b ? 4 : 4.5; aR = b ? 4.5 : 5.5;
                break;
            case "ask": // lively for 12 seconds, then calmer until you answer
                double q = T % (T < 12 ? 1.5 : 6);
                if (q < .5) dy = -Math.Round(Math.Sin(q / .5 * Math.PI) * 4);
                aR = (int)(t * (T < 12 ? 6 : 2)) % 2 == 0 ? 1 : 0;
                break;
            case "done":
                eye = "happy";
                if (T < 6)
                {
                    int f = (int)(t * 5); bool u = f % 2 == 1;
                    dy = u ? -1 : 0; lean = new[] { -1, 0, 1, 0 }[f % 4]; aL = u ? 1 : 3; aR = u ? 3 : 1; extra = (int)(t * 15);
                }
                break;
            case "hello": // waving with his right arm above his head
                eye = "happy"; aL = 3;
                bool up = (int)(t * 8) % 2 == 0; aR = up ? -1.5 : 0; dy = up ? -1 : 0;
                break;
            case "sleep": eye = "shut"; aL = aR = 4; extra = (int)(t * 2); break;
            case "hot": eye = t % 1.6 < .2 ? "shut" : "open"; aL = aR = 4; extra = (int)(t * 12); break;
            case "low": eye = "half"; aL = aR = 4.5; dy = 1; leg = 1; break;
        }
        bool heart = t - hearts < 1.4;
        if (heart) extra = (int)(t * 15);
        string key = string.Join("|", mood, place, air, eye, dy, aL, aR, look, lean, extra, (int)sink, mood == "work" ? (int)(t * 12) : 0, heart, mood == "done" && T < 20, mood == "ask" && T < 12, at.X, at.Y);
        if (key == lastKey) return; // nothing changed, so no work to do
        lastKey = key;

        g.ResetTransform(); g.ResetClip(); g.Clear(Color.Transparent); g.ScaleTransform(S, S);
        if (place == "bar" && !air) g.SetClip(new RectangleF(0, 0, CW, Feet)); // he sinks behind the taskbar edge
        g.TranslateTransform(OX, (float)(Feet - 70 + (place == "bar" && !air ? sink : 0)));
        var st = g.Save();
        g.TranslateTransform((float)(lean * U), (float)(dy * U));
        if (place == "car" && !air) g.DrawImage(glow, new Rectangle(-30, -30, glow.Width, glow.Height));
        Color body = mood == "hot" && !air ? Hot : Body;
        R(2, 0, 12, 8, body); R(0, aL, 2, 2, body); R(14, aR, 2, 2, body);
        foreach (int l in new[] { 3, 5, 10, 12 }) R(l, 8, 1, leg, body);
        foreach (int e in new[] { 4, 11 })
        {
            double x = e + look;
            if (eye == "open") R(x, 2, 1, 2, Ink);
            else if (eye == "down") R(x, 3, 1, 1.5, Ink);
            else if (eye == "half") R(x, 3, 1, 1, Ink);
            else if (eye == "shut") R(x - .5, 3, 2, .5, Ink);
            else { R(x - .5, 2.5, .5, 1, Ink); R(x, 2, 1, .5, Ink); R(x + 1, 2.5, .5, 1, Ink); }
        }
        g.Restore(st);
        if (!air) Extras(t, T, dy, heart, at);
        g.Flush(FlushIntention.Sync);
        Present(at);
    }
    void Extras(double t, double T, double dy, bool heart, Point at)
    {
        if (mood == "work") // desk, monitor with scrolling code, keyboard
        {
            Color wood = Color.FromArgb(166, 96, 64), dark = Color.FromArgb(141, 74, 52), frame = Color.FromArgb(70, 60, 55), screen = Color.FromArgb(20, 24, 30);
            R(15, 6, 13, .8, wood); R(16, 6.8, .8, 3.2, dark); R(26.2, 6.8, .8, 3.2, dark);   // desk top and legs
            R(20.5, 4.3, 1, 1.7, frame); R(19, 5.6, 4, .4, frame);                            // monitor stand
            R(16.5, -2.2, 9, 6.5, frame); R(17, -1.7, 8, 5.5, screen);                         // monitor
            int s = (int)(t * 4);
            int[] len = { 5, 3, 6, 4, 2, 5, 3, 6, 4 }, ind = { 0, 1, 1, 2, 2, 1, 0, 1, 2 };
            Color[] col = { Orange, Cream, Sweat, Cream, Orange, Sweat };
            for (int i = 0; i < 5; i++)
            {
                int n = s + i, w = len[n % len.Length], x = ind[n % ind.Length];
                R(17.5 + x * .7, -1.2 + i * 1.05, Math.Min(w, 7 - x * .7), .5, col[n % col.Length]);
            }
            if ((int)(t * 3) % 2 == 0) R(17.5 + ind[(s + 4) % ind.Length] * .7 + Math.Min(len[(s + 4) % len.Length], 6), 3, .5, .5, Cream); // cursor
            R(14.6, 5.4, 4.6, .6, Cream); R(14.8, 5.5, 4.2, .2, Color.FromArgb(200, 170, 150)); // keyboard
        }
        if (mood == "done" && T < 6)
        {
            int[] xs = { -2, 1, 5, 9, 13, 17, 15 };
            for (int i = 0; i < 7; i++) { double p = (t * .9 + i * .37) % 1; R(xs[i], -1 - p * 5, .7, .7, Fade(i % 2 == 0 ? Orange : Cream, 1 - p)); }
        }
        if (mood == "sleep")
            for (int i = 0; i < 3; i++)
            {
                double p = ((int)(t * 2) / 2.0 * .35 + i / 3.0) % 1;
                using (var br = new SolidBrush(Fade(Cream, Math.Sin(p * Math.PI))))
                using (var f = new Font("Consolas", (float)(18 + p * 12), FontStyle.Bold, GraphicsUnit.Pixel))
                    g.DrawString("z", f, br, (float)(96 + p * 26), (float)(-24 - p * 44));
            }
        if (mood == "hot")
            for (int i = 0; i < 2; i++) { double p = (t * .8 + i * .5) % 1; R(i == 0 ? 1 : 14.3, 1 + p * 5, .7, 1, Fade(Sweat, 1 - p)); }
        if (heart)
        {
            double p = (t - hearts) / 1.4, y = -3 - p * 6; Color c = Fade(Red, 1 - p);
            foreach (int x in new[] { 3, 8, 12 }) { R(x, y, .7, .7, c); R(x + 1.4, y, .7, .7, c); R(x, y + .7, 2.1, .7, c); R(x + .7, y + 1.4, .7, .7, c); }
            return;
        }
        if (mood == "hello") Bubble(userName == "" ? "Hey there!!!" : "Hey " + userName + "!!!", -2, at);
        else if (mood == "ask") { if (T < 12 || place == "car") Bubble("I need your answer!", Math.Min(0, dy * U) - 2, at); }
        else if (mood == "done" && T < 20) Bubble("All done!", -10, at);
        else if (mood == "hot") Bubble("Memory is nearly full", -2, at);
        else if (mood == "low") Bubble("Please plug me in", 4, at);
    }
    void Bubble(string s, double top, Point at)
    {
        float tw = g.MeasureString(s, bubbleFont, 400, StringFormat.GenericTypographic).Width;
        int w = (int)Math.Ceiling((tw + 32) / U) * U, h = 42;
        float x = 56 - w / 2, y = (float)top - h - 16;
        float over = at.X / S + OX + x + w - (Scr.Right / S - 12);
        if (over > 0) x -= over; // keep it on the screen
        using (var c = new SolidBrush(Cream)) { g.FillRectangle(c, x + U, y, w - 2 * U, h); g.FillRectangle(c, x, y + U, w, h - 2 * U); g.FillRectangle(c, 49, y + h, 14, U); }
        using (var i = new SolidBrush(Ink)) g.DrawString(s, bubbleFont, i, x + (w - tw) / 2, y + 6, StringFormat.GenericTypographic);
    }
    void Present(Point at)
    {
        var pos = new Native.PT(at.X, at.Y); var size = new Native.PT(bmp.Width, bmp.Height); var zero = new Native.PT(0, 0);
        var bl = new Native.BLEND(); bl.alpha = 255; bl.fmt = 1;
        Native.UpdateLayeredWindow(Handle, IntPtr.Zero, ref pos, ref size, dc, ref zero, 0, ref bl, 2);
    }
}

static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct COPYDATA { public IntPtr id; public int cb; public IntPtr p; }
    [StructLayout(LayoutKind.Sequential)] public struct PT { public int x, y; public PT(int a, int b) { x = a; y = b; } }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int l, t, r, b; public Rectangle ToRect() { return Rectangle.FromLTRB(l, t, r, b); } }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLEND { public byte op, flags, alpha, fmt; }
    [StructLayout(LayoutKind.Sequential)] public struct BMI { public int size, w, h; public short planes, bits; public int comp, img, xp, yp, used, imp, pad; }
    [StructLayout(LayoutKind.Sequential)] public struct MEM { public uint len, load; public ulong a, b, c, d, e, f, g; }
    [StructLayout(LayoutKind.Sequential)] public struct LASTINPUT { public uint size, time; }
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool GetLastInputInfo(ref LASTINPUT p);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int k);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr h, int m, IntPtr w, ref COPYDATA l, int f, int t, out IntPtr r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(int a, int b, StringBuilder c, int d);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder b, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder b, int n);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint id);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int z, int f);
    [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr d, ref PT p, ref PT s, IntPtr src, ref PT o, int k, ref BLEND b, int f);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
    [DllImport("kernel32.dll")] public static extern bool GlobalMemoryStatusEx(ref MEM m);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr h);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr h);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr d, IntPtr o);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr d, ref BMI b, int u, out IntPtr p, IntPtr s, int o);
}
