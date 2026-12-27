using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;

namespace ClawdLake
{
    static class Program
    {
        internal static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClawdLake");

        [STAThread]
        static void Main(string[] args)
        {
            using (var one = new Mutex(true, "ClawdLake.Wallpaper", out bool first))
            {
                try { first = first || one.WaitOne(3000); } catch (AbandonedMutexException) { first = true; } // bản cũ đang thoát
                if (!first) { MessageBox.Show("Hình nền đang chạy rồi. Tìm biểu tượng Clawd cạnh đồng hồ.", "Clawd"); return; }
                AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
                {
                    using (var r = Assembly.GetExecutingAssembly().GetManifestResourceStream(new AssemblyName(e.Name).Name + ".dll"))
                    {
                        if (r == null) return null;
                        var b = new byte[r.Length]; r.Read(b, 0, b.Length); return Assembly.Load(b);
                    }
                };
                Directory.CreateDirectory(Dir);
                Unpack("index.html"); Unpack("WebView2Loader.dll");
                Application.EnableVisualStyles();
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (s, e) => Log(e.Exception);
                Run(Array.IndexOf(args, "--window") >= 0);
            }
        }
        // Tách hàm để DLL nhúng chỉ được nạp sau khi AssemblyResolve đã gắn.
        static void Run(bool window) { CoreWebView2Environment.SetLoaderDllFolderPath(Dir); Application.Run(new Wall(window)); }

        static void Unpack(string n)
        {
            using (var r = Assembly.GetExecutingAssembly().GetManifestResourceStream(n))
            using (var f = File.Create(Path.Combine(Dir, n))) r.CopyTo(f);
        }
        internal static void Log(Exception e) { try { File.AppendAllText(Path.Combine(Dir, "log.txt"), DateTime.Now + " " + e + "\r\n"); } catch (IOException) { } }
    }

    sealed class Wall : Form
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "ClawdLake";
        readonly bool window;
        readonly NotifyIcon tray = new NotifyIcon();
        readonly System.Windows.Forms.Timer mouse = new System.Windows.Forms.Timer { Interval = 33 }, watch = new System.Windows.Forms.Timer { Interval = 1000 };
        WebView2 web;
        IntPtr host;
        Rectangle area;
        Point last;
        bool ready, down, userPause, paused, locked;

        public Wall(bool window)
        {
            this.window = window;
            Text = "Hồ nước của Clawd"; BackColor = Color.FromArgb(13, 20, 40); ShowInTaskbar = window; AutoScaleMode = AutoScaleMode.None;
            using (var r = Assembly.GetExecutingAssembly().GetManifestResourceStream("clawd.ico")) Icon = new Icon(r);
            if (window) ClientSize = new Size(1280, 720);
            else { FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Bounds = Screen.PrimaryScreen.Bounds; }
            Tray();
            mouse.Tick += (s, e) => Mouse_();
            watch.Tick += (s, e) => Watch();
        }
        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams { get { var c = base.CreateParams; if (!window) c.ExStyle |= 0x08000080; return c; } } // NOACTIVATE | TOOLWINDOW

        void Tray()
        {
            var m = new ContextMenuStrip();
            m.Items.Add("Cài đặt (giờ, thời tiết, âm thanh…)", null, (s, e) => Js("host.settings()"));
            var p = new ToolStripMenuItem("Tạm dừng") { CheckOnClick = true }; p.CheckedChanged += (s, e) => { userPause = p.Checked; Watch(); }; m.Items.Add(p);
            var a = new ToolStripMenuItem("Chạy cùng Windows") { CheckOnClick = true };
            a.Checked = InitStartup();
            a.CheckedChanged += (s, e) => SetStartup(a.Checked);
            m.Items.Add(a); m.Items.Add(new ToolStripSeparator());
            m.Items.Add("Thoát", null, (s, e) => Close());
            tray.Icon = Icon; tray.Text = "Hồ nước của Clawd"; tray.ContextMenuStrip = m; tray.Visible = true;
        }

        /// Lần mở đầu tiên: tự bật chạy cùng Windows. Những lần sau giữ đúng lựa chọn của người dùng.
        static bool InitStartup()
        {
            try
            {
                using (var own = Registry.CurrentUser.CreateSubKey(@"Software\ClawdLake"))
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    bool on = own.GetValue("StartupSet") == null || k.GetValue(RunName) != null;
                    if (on) SetStartup(true);
                    own.SetValue("StartupSet", 1);
                    return on;
                }
            }
            catch (Exception x) { Program.Log(x); return false; }
        }
        /// Đăng ký một bản sao ở chỗ cố định, để xoá hay dời file tải về cũng không hỏng.
        static void SetStartup(bool on)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (!on) { k.DeleteValue(RunName, false); return; }
                string me = Application.ExecutablePath, copy = Path.Combine(Program.Dir, "Clawd_Wallpaper.exe");
                if (!string.Equals(me, copy, StringComparison.OrdinalIgnoreCase))
                    try { File.Copy(me, copy, true); } catch (Exception x) when (x is IOException || x is UnauthorizedAccessException) { Program.Log(x); if (!File.Exists(copy)) copy = me; }
                k.SetValue(RunName, "\"" + copy + "\"");
            }
        }

        protected override async void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            try
            {
                // Vừa đăng nhập: đợi Explorer dựng xong desktop
                for (int i = 0; !window && i < 60 && Native.FindWindow("Progman", null) == IntPtr.Zero; i++) await System.Threading.Tasks.Task.Delay(500);
                if (!window) Attach();
                var opt = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required --disable-features=CalculateNativeWinOcclusion");
                var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Program.Dir, "data"), opt);
                web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = BackColor };
                Controls.Add(web);
                await web.EnsureCoreWebView2Async(env);
                var c = web.CoreWebView2;
                c.Settings.AreDefaultContextMenusEnabled = c.Settings.AreDevToolsEnabled = c.Settings.IsZoomControlEnabled = c.Settings.IsStatusBarEnabled = c.Settings.AreBrowserAcceleratorKeysEnabled = false;
                c.NavigationCompleted += (s, a) => { ready = true; paused = false; Watch(); };
                c.ProcessFailed += (s, a) => { if (a.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) c.Reload(); };
                c.Navigate(new Uri(Path.Combine(Program.Dir, "index.html")).AbsoluteUri);
                SystemEvents.SessionSwitch += OnSession; SystemEvents.DisplaySettingsChanged += OnDisplay;
                if (!window) mouse.Start();
                watch.Start();
            }
            catch (WebView2RuntimeNotFoundException)
            {
                MessageBox.Show("Máy chưa có Microsoft Edge WebView2 Runtime.\nHãy tải bản Evergreen miễn phí tại:\nhttps://developer.microsoft.com/microsoft-edge/webview2/\nrồi mở lại chương trình.", "Clawd");
                Close();
            }
            catch (Exception x) { Program.Log(x); MessageBox.Show("Không khởi động được hình nền:\n" + x.Message, "Clawd"); Close(); }
        }
        void OnSession(object s, SessionSwitchEventArgs e) { locked = e.Reason == SessionSwitchReason.SessionLock || locked && e.Reason != SessionSwitchReason.SessionUnlock; Watch(); }
        void OnDisplay(object s, EventArgs e) { if (!window) Place(); }

        /// Đặt cửa sổ vào lớp nằm sau biểu tượng desktop.
        void Attach()
        {
            var progman = Native.FindWindow("Progman", null);
            if (progman == IntPtr.Zero) throw new InvalidOperationException("Không tìm thấy desktop của Windows Explorer.");
            Native.SendMessageTimeout(progman, 0x052C, (IntPtr)0xD, (IntPtr)1, 0, 1000, out _);
            IntPtr view = IntPtr.Zero, worker = IntPtr.Zero;
            Native.EnumWindows((h, l) =>
            {
                var v = Native.FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (v != IntPtr.Zero) { view = v; worker = Native.FindWindowEx(IntPtr.Zero, h, "WorkerW", null); }
                return true;
            }, IntPtr.Zero);
            // Windows 11 24H2 trở lên: biểu tượng và WorkerW đều là con của Progman
            bool raised = (Native.GetWindowLong(progman, -20) & 0x00200000) != 0;
            host = raised || worker == IntPtr.Zero ? progman : worker;
            Native.SetWindowLong(Handle, -16, Native.GetWindowLong(Handle, -16) & ~unchecked((int)0x80000000) | 0x40000000); // WS_POPUP -> WS_CHILD
            if (raised) { Native.SetWindowLong(Handle, -20, Native.GetWindowLong(Handle, -20) | 0x80000); Native.SetLayeredWindowAttributes(Handle, 0, 255, 2); }
            Native.SetParent(Handle, host);
            if (host == progman && view != IntPtr.Zero)
            {
                Native.SetWindowPos(Handle, view, 0, 0, 0, 0, 0x13); // ngay dưới lớp biểu tượng
                var under = Native.FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
                if (under != IntPtr.Zero) Native.SetWindowPos(under, (IntPtr)1, 0, 0, 0, 0, 0x13);
            }
            Place();
        }
        void Place()
        {
            area = Screen.PrimaryScreen.Bounds;
            var p = new Native.POINT { X = area.X, Y = area.Y };
            Native.ScreenToClient(host, ref p);
            Native.SetWindowPos(Handle, IntPtr.Zero, p.X, p.Y, area.Width, area.Height, 0x54); // NOZORDER|NOACTIVATE|SHOWWINDOW
        }

        /// Cửa sổ nằm sau biểu tượng không nhận được chuột, nên đọc vị trí chuột khi con trỏ ở trên desktop.
        void Mouse_()
        {
            if (!ready || paused) return;
            Native.GetCursorPos(out var q);
            var p = new Point(q.X, q.Y);
            bool d = (Native.GetAsyncKeyState(Native.GetSystemMetrics(23) != 0 ? 2 : 1) & 0x8000) != 0, hit = d && !down;
            down = d;
            if (p == last && !hit) return;
            last = p;
            if (!area.Contains(p) || !OnDesktop(q)) return;
            string at = string.Format(CultureInfo.InvariantCulture, "({0:0.####},{1:0.####})", (p.X - area.X) / (double)area.Width, (p.Y - area.Y) / (double)area.Height);
            Js((hit ? "host.click" : "host.move") + at);
        }
        static bool OnDesktop(Native.POINT p) { var c = Class(Native.GetAncestor(Native.WindowFromPoint(p), 2)); return c == "Progman" || c == "WorkerW"; }
        static string Class(IntPtr h) { var b = new StringBuilder(64); Native.GetClassName(h, b, 64); return b.ToString(); }

        /// Mỗi giây: dừng hẳn khi khoá máy hoặc có cửa sổ phủ kín màn hình; gắn lại nếu Explorer khởi động lại.
        void Watch()
        {
            if (!ready) return;
            bool p = userPause || locked || !window && Covered();
            if (p == paused) return;
            paused = p; Js("host.pause(" + (p ? 1 : 0) + ")");
        }
        bool Covered()
        {
            var f = Native.GetForegroundWindow();
            if (f == IntPtr.Zero || f == Handle) return false;
            var c = Class(f);
            if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "XamlExplorerHostIslandWindow" || c == "MultitaskingViewFrame" || Native.IsIconic(f)) return false;
            if (!Native.GetWindowRect(f, out var r)) return false;
            if (Native.IsZoomed(f) && Screen.FromHandle(f).Primary) return true;
            return r.L <= area.Left && r.T <= area.Top && r.R >= area.Right && r.B >= area.Bottom;
        }
        void Js(string s) { if (ready && web?.CoreWebView2 != null) _ = web.CoreWebView2.ExecuteScriptAsync("window.host&&" + s); }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x02 && !window && !closing) { closing = true; tray.Visible = false; Restart(); } // Explorer tắt kéo theo cửa sổ con
        }
        bool closing;
        static void Restart()
        {
            // Đợi Explorer dựng lại desktop rồi mở lại chương trình
            for (int i = 0; i < 40 && Native.FindWindow("Shell_TrayWnd", null) == IntPtr.Zero; i++) Thread.Sleep(500);
            Application.Restart(); Environment.Exit(0);
        }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            closing = true; tray.Visible = false; mouse.Stop(); watch.Stop();
            SystemEvents.SessionSwitch -= OnSession; SystemEvents.DisplaySettingsChanged -= OnDisplay;
            base.OnFormClosing(e);
        }
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            tray.Dispose();
            if (!window) Native.SystemParametersInfo(20, 0, null, 0); // vẽ lại hình nền cũ
        }
    }

    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        public delegate bool EnumProc(IntPtr h, IntPtr l);
        const string U = "user32.dll";
        [DllImport(U, CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
        [DllImport(U, CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
        [DllImport(U)] public static extern bool EnumWindows(EnumProc f, IntPtr l);
        [DllImport(U)] public static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint t, out IntPtr r);
        [DllImport(U)] public static extern int GetWindowLong(IntPtr h, int i);
        [DllImport(U)] public static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport(U)] public static extern bool SetLayeredWindowAttributes(IntPtr h, uint k, byte a, uint f);
        [DllImport(U)] public static extern IntPtr SetParent(IntPtr c, IntPtr p);
        [DllImport(U)] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int t, uint f);
        [DllImport(U)] public static extern bool ScreenToClient(IntPtr h, ref POINT p);
        [DllImport(U)] public static extern bool GetCursorPos(out POINT p);
        [DllImport(U)] public static extern short GetAsyncKeyState(int k);
        [DllImport(U)] public static extern int GetSystemMetrics(int i);
        [DllImport(U)] public static extern IntPtr WindowFromPoint(POINT p);
        [DllImport(U)] public static extern IntPtr GetAncestor(IntPtr h, uint f);
        [DllImport(U, CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder b, int n);
        [DllImport(U)] public static extern IntPtr GetForegroundWindow();
        [DllImport(U)] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport(U)] public static extern bool IsZoomed(IntPtr h);
        [DllImport(U)] public static extern bool IsIconic(IntPtr h);
        [DllImport(U, CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(uint a, uint b, string c, uint d);
    }
}
