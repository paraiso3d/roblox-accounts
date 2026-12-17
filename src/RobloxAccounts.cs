// Roblox Accounts - an account list on the left, each account's own browser on the right.
//
// You sign in on the real roblox.com page. This program never reads, stores or sends a
// password or login cookie itself: the Microsoft Edge engine keeps each login, encrypted for
// your Windows user, in RobloxAccounts-Data\<account> in your user folder. It never sends clicks or keys to a game.
//
// Written for the C# 5 compiler that ships with Windows (see Build.ps1).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

static class Win
{
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
    public delegate void EventProc(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, EventProc cb, uint pid, uint thread, uint flags);
    [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr hook);
    [StructLayout(LayoutKind.Sequential)] struct MINMAX { public Point Reserved, MaxSize, MaxPos, MinTrack, MaxTrack; }
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, ref MINMAX l, uint flags, uint ms, out IntPtr result);

    // Every change to a game window is sent without waiting, so a busy game can't freeze this app.
    const uint Async = 0x4000, NoActivate = 0x10, NoMoveSize = 0x3;
    public static void Minimize(IntPtr h) { ShowWindowAsync(h, 6); }
    public static void Restore(IntPtr h) { ShowWindowAsync(h, 9); }
    public static void Place(IntPtr h, Rectangle r) { SetWindowPos(h, IntPtr.Zero, r.X, r.Y, r.Width, r.Height, Async | NoActivate | 0x4); }
    public static void Raise(IntPtr h) { SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, Async | NoActivate | NoMoveSize); }
    public static void ShowQuietly(IntPtr h) { ShowWindowAsync(h, 4); }                  // un-minimize without activating
    // To the back as well, so Windows never picks a parked game as the next active window.
    public static void PlaceAtBack(IntPtr h, Rectangle r) { SetWindowPos(h, new IntPtr(1), r.X, r.Y, r.Width, r.Height, Async | NoActivate); }
    public static bool OffScreen(IntPtr h) { return !IsIconic(h) && !SystemInformation.VirtualScreen.IntersectsWith(Bounds(h)); }
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [StructLayout(LayoutKind.Sequential)] struct THUMB { public int Flags; public RECT Dest, Source; public byte Opacity; public int Visible, ClientOnly; }
    [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb);
    [DllImport("dwmapi.dll")] public static extern int DwmUnregisterThumbnail(IntPtr thumb);
    [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr thumb, out Size size);
    [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref THUMB p);
    // Windows itself draws the preview, straight from the game's picture on the graphics card.
    public static IntPtr Preview(IntPtr dest, IntPtr src) { IntPtr t; return DwmRegisterThumbnail(dest, src, out t) == 0 ? t : IntPtr.Zero; }
    public static bool ShowPreview(IntPtr t, Rectangle box, bool visible)
    {
        Size z; if (DwmQueryThumbnailSourceSize(t, out z) != 0) return false;
        if (z.Width > 0 && z.Height > 0)
        {
            double k = Math.Min(box.Width / (double)z.Width, box.Height / (double)z.Height); int w = (int)(z.Width * k), h = (int)(z.Height * k);
            box = new Rectangle(box.X + (box.Width - w) / 2, box.Y + (box.Height - h) / 2, w, h);
        }
        var p = new THUMB { Flags = 1 | 4 | 8 | 16, Opacity = 255, Visible = visible ? 1 : 0, ClientOnly = 1, Dest = new RECT { Left = box.Left, Top = box.Top, Right = box.Right, Bottom = box.Bottom } };
        return DwmUpdateThumbnailProperties(t, ref p) == 0;
    }
    public static void PutBehind(IntPtr h, IntPtr front) { SetWindowPos(h, front, 0, 0, 0, 0, NoActivate | NoMoveSize); }
    public static Rectangle Bounds(IntPtr h) { RECT r; GetWindowRect(h, out r); return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom); }
    // Windows keeps a few invisible pixels around a window; returns how many on each side.
    public static Padding Edges(IntPtr h)
    {
        RECT f; var b = Bounds(h);
        if (IsIconic(h) || DwmGetWindowAttribute(h, 9, out f, 16) != 0) return Padding.Empty;
        var p = new Padding(f.Left - b.Left, f.Top - b.Top, b.Right - f.Right, b.Bottom - f.Bottom);
        return new[] { p.Left, p.Top, p.Right, p.Bottom }.All(v => v >= 0 && v < 40) ? p : Padding.Empty;
    }
    public static Size Smallest(IntPtr h)
    {
        var m = new MINMAX(); IntPtr res;
        return SendMessageTimeout(h, 0x24, IntPtr.Zero, ref m, 2, 300, out res) == IntPtr.Zero ? Size.Empty : new Size(m.MinTrack);
    }

    // Biggest visible top-level window of each process that has one.
    public static Dictionary<int, IntPtr> MainWindows()
    {
        var best = new Dictionary<int, IntPtr>(); var area = new Dictionary<int, long>();
        EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            if (!IsWindowVisible(h) || GetWindow(h, 4) != IntPtr.Zero) return true;
            uint p; GetWindowThreadProcessId(h, out p);
            RECT r; GetWindowRect(h, out r);
            long a = (long)(r.Right - r.Left) * (r.Bottom - r.Top), old;
            if (!area.TryGetValue((int)p, out old) || a > old) { area[(int)p] = a; best[(int)p] = h; }
            return true;
        }, IntPtr.Zero);
        return best;
    }
}

// Adds and removes taskbar buttons. The window itself is not changed.
static class Taskbar
{
    [ComImport, Guid("56FDF342-FD6D-11d0-958A-006097C9A090"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ITaskbarList { void HrInit(); void AddTab(IntPtr h); void DeleteTab(IntPtr h); void ActivateTab(IntPtr h); void SetActiveAlt(IntPtr h); }
    [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090")] class TaskbarList { }
    static ITaskbarList bar;
    static void Do(Action<ITaskbarList> a) { try { if (bar == null) { bar = (ITaskbarList)new TaskbarList(); bar.HrInit(); } a(bar); } catch (COMException) { bar = null; } }
    public static void Add(IntPtr h) { Do(b => b.AddTab(h)); }
    public static void Remove(IntPtr h) { Do(b => b.DeleteTab(h)); }
}

class Account { public string Id; public string Name; public string GameKey; public DateTime? Launching; }
class Game { public string Key; public int Pid; public DateTime Started; public IntPtr Window; public long MemMB; }

// Settings a test run can replace, so tests never touch real accounts or real Roblox.
static class Config
{
    // Short on purpose: the browser engine fails in long paths. Outside Desktop and Documents, so
    // OneDrive never uploads the logins.
    public static string Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "RobloxAccounts-Data");
    public static string Home = "https://www.roblox.com/home";
    public static string Process = "RobloxPlayerBeta";
    public static string[] Locks = { "ROBLOX_singletonEvent", "ROBLOX_singletonMutex" };
    public static string Title = "Roblox Accounts";
    public static string TestLaunch;      // program started instead of Roblox
    public static int HiddenAfter = 60;

    public static bool IsRobloxSite(Uri u)
    {
        if (u == null) return false;
        if (TestLaunch != null && u.Host == "127.0.0.1") return true;
        return u.Scheme == "https" && (u.Host == "roblox.com" || u.Host.EndsWith(".roblox.com"));
    }
}

static class Theme
{
    public static readonly Color Side = Color.FromArgb(24, 26, 32), Card = Color.FromArgb(34, 37, 45), Selected = Color.FromArgb(47, 57, 82),
        Text = Color.FromArgb(238, 240, 245), Dim = Color.FromArgb(160, 166, 180), Accent = Color.FromArgb(66, 112, 235),
        Green = Color.FromArgb(82, 200, 120), Amber = Color.FromArgb(240, 180, 80), Main = Color.FromArgb(17, 19, 24);
    static readonly Color[] Avatars = { Color.FromArgb(66, 112, 235), Color.FromArgb(200, 80, 110), Color.FromArgb(38, 140, 110), Color.FromArgb(150, 90, 210), Color.FromArgb(190, 110, 40), Color.FromArgb(40, 130, 170) };
    public static Color Avatar(int i) { return Avatars[i % Avatars.Length]; }
}

class FlatBtn : Button
{
    public FlatBtn(string text, bool accent, EventHandler click)
    {
        Text = text; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0;
        BackColor = accent ? Theme.Accent : Theme.Card; ForeColor = Theme.Text;
        FlatAppearance.MouseOverBackColor = ControlPaint.Light(BackColor, 0.15f);
        Padding = new Padding(8, 4, 8, 4); Margin = new Padding(0, 0, 6, 6); Cursor = Cursors.Hand; UseMnemonic = false;
        Click += click;
    }
    // Windows draws disabled text in a colour that is unreadable on a dark background.
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Enabled) return;
        using (var b = new SolidBrush(BackColor)) e.Graphics.FillRectangle(b, ClientRectangle);
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, BackColor == Theme.Accent ? Theme.Text : Color.FromArgb(105, 110, 124), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

// One running game on the "All games" screen: a live picture with the account's name below it.
class Tile : Panel
{
    public readonly string Key; public string Status = ""; public Color StatusColor, Avatar; public int Caption;
    IntPtr preview, source; bool hover;
    public Tile(string key)
    {
        Key = key; Cursor = Cursors.Hand; DoubleBuffered = true; BackColor = Theme.Main;
        MouseEnter += delegate { hover = true; Invalidate(); }; MouseLeave += delegate { hover = false; Invalidate(); };
    }
    Rectangle Picture { get { return new Rectangle(3, 3, Width - 6, Height - Caption - 3); } }
    public void UpdatePreview(Form top, IntPtr window, bool live)
    {
        if (preview != IntPtr.Zero && (source != window || !live)) Drop();
        if (!live) return;
        if (preview == IntPtr.Zero) { preview = Win.Preview(top.Handle, window); source = window; }
        if (preview == IntPtr.Zero) return;
        var r = Picture; r.Location = top.PointToClient(PointToScreen(r.Location));
        if (!Win.ShowPreview(preview, r, true)) Drop();
    }
    public void Drop() { if (preview != IntPtr.Zero) Win.DwmUnregisterThumbnail(preview); preview = IntPtr.Zero; }
    protected override void Dispose(bool d) { Drop(); base.Dispose(d); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        using (var b = new SolidBrush(hover ? Theme.Selected : Theme.Card)) g.FillRectangle(b, ClientRectangle);
        using (var b = new SolidBrush(Color.Black)) g.FillRectangle(b, Picture);
        TextRenderer.DrawText(g, "Preview paused", Font, Picture, Theme.Dim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        g.SmoothingMode = SmoothingMode.AntiAlias; int dot = Caption / 4, top = Height - Caption;
        using (var b = new SolidBrush(Avatar)) g.FillEllipse(b, dot, top + (Caption - dot) / 2, dot, dot);
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix; int x = dot * 5 / 2, half = (Width - x) / 2;
        using (var f = new Font("Segoe UI Semibold", 10f)) TextRenderer.DrawText(g, Text, f, new Rectangle(x, top, half, Caption), Theme.Text, flags);
        TextRenderer.DrawText(g, Status, Font, new Rectangle(x + half, top, half - dot, Caption), StatusColor, flags | TextFormatFlags.Right);
    }
}

class CardList : ListBox
{
    public CardList() { DoubleBuffered = true; DrawMode = DrawMode.OwnerDrawFixed; BorderStyle = BorderStyle.None; IntegralHeight = false; }
}

class MainForm : Form
{
    readonly List<Account> accounts = new List<Account>();
    readonly List<Mutex> held = new List<Mutex>();
    List<Game> games = new List<Game>();
    HashSet<string> seenWindows = new HashSet<string>();
    readonly HashSet<string> everSeen = new HashSet<string>();                             // games that have had a window
    readonly Dictionary<string, DateTime> windowless = new Dictionary<string, DateTime>();  // since when a Roblox has had none
    // "Inside" games have no taskbar button. At most one is docked: shown over the right-hand pane.
    readonly HashSet<string> inside = new HashSet<string>();
    // The other inside games are parked: running at their smallest size beside the screen, so previews stay live.
    readonly Panel wall = new Panel { Dock = DockStyle.Fill, Visible = false, Text = "Game wall" };
    readonly Dictionary<string, Tile> tiles = new Dictionary<string, Tile>(); bool live = true;
    readonly List<string> extras = new List<string>();                                      // games no account here started
    string docked, pendingDock, lastParked, stuckFocus; DateTime lastParkedAt; bool paused, ready, refreshing; DateTime settleUntil, dockMissing = DateTime.MaxValue;
    readonly System.Windows.Forms.Timer settle = new System.Windows.Forms.Timer();
    Win.EventProc onEvent; IntPtr hook;
    readonly CardList list = new CardList();
    readonly Panel browserHost = new Panel(), empty = new Panel();
    readonly Label multi, memory, address, emptyText;
    readonly FlatBtn btnMulti, btnPop, btnShow, btnMin, btnClose, btnRename, btnRemove, btnGrid, btnLive, btnWall, btnBack, btnReload, btnHome;
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly float scale;
    WebView2 web; int webToken; string notice; DateTime noticeUntil; bool turnedOff;

    int S(int v) { return (int)Math.Round(v * scale); }
    static Label Lbl(Color c) { return new Label { AutoSize = true, ForeColor = c, Margin = new Padding(0, 4, 8, 6), UseMnemonic = false }; }
    static FlowLayoutPanel Row(params Control[] c)
    {
        var f = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Margin = new Padding(0) };
        f.Controls.AddRange(c); return f;
    }

    public MainForm()
    {
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
        Text = Config.Title; BackColor = Theme.Main; ForeColor = Theme.Text; Font = new Font("Segoe UI", 9.75f);
        StartPosition = FormStartPosition.CenterScreen;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (ArgumentException) { }   // not possible from a network folder
        var area = Screen.PrimaryScreen.WorkingArea;
        ClientSize = new Size(Math.Min(S(1240), area.Width - S(60)), Math.Min(S(760), area.Height - S(80)));
        MinimumSize = new Size(S(860), S(560));

        // ----- left: accounts -----
        var side = new TableLayoutPanel { Dock = DockStyle.Left, Width = S(342), BackColor = Theme.Side, ColumnCount = 1, Padding = new Padding(S(14)) };
        side.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var title = new Label { Text = "Accounts", AutoSize = true, Font = new Font("Segoe UI Semibold", 15f), Margin = new Padding(0, 0, 0, S(8)) };
        var add = new FlatBtn("+  Add account", true, delegate { AddAccount(); }) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, S(10)) };
        list.Dock = DockStyle.Fill; list.BackColor = Theme.Side; list.ItemHeight = S(62); list.Margin = new Padding(0, 0, 0, S(10)); list.AccessibleName = "Account list";
        list.DrawItem += DrawCard;
        list.SelectedIndexChanged += delegate { ShowSelected(); RefreshState(); };
        // Clicking the card that is already selected doesn't count as a change, so leave the preview screen here.
        list.MouseUp += delegate(object o, MouseEventArgs e) { if (wall.Visible && list.SelectedIndex >= 0 && list.IndexFromPoint(e.Location) == list.SelectedIndex) { ShowSelected(); RefreshState(); } };

        btnShow = new FlatBtn("Show game", false, delegate { ShowGame(); });
        btnMin = new FlatBtn("Minimize", false, delegate { var g = SelectedGame(); if (g != null) { Park(g); ShowWall(); } });
        btnClose = new FlatBtn("Close game", false, delegate { CloseGame(); });
        btnPop = new FlatBtn("Pop out", false, delegate { var g = SelectedGame(); if (g != null) PopOut(g, true); });
        btnRename = new FlatBtn("Rename", false, delegate { RenameAccount(); });
        btnRemove = new FlatBtn("Remove", false, delegate { RemoveAccount(); });
        btnGrid = new FlatBtn("Arrange in grid", false, delegate { Arrange(); });
        btnLive = new FlatBtn("Live previews: on", false, delegate
        {
            live = !live; btnLive.Text = "Live previews: " + (live ? "on" : "off"); EnforceParked(); Settle(2); RefreshState();
        });
        btnWall = new FlatBtn("All games", true, delegate { ShowWall(); });
        btnMulti = new FlatBtn("Turn on", false, delegate { ToggleMulti(); });
        multi = Lbl(Theme.Text); memory = Lbl(Theme.Dim);
        multi.Margin = new Padding(0, S(7), S(8), 0);

        var head1 = Lbl(Theme.Dim); head1.Text = "Selected account";
        var head2 = Lbl(Theme.Dim); head2.Text = "All games"; head2.Margin = new Padding(0, S(6), 0, 6);
        var rows = new Control[] { title, add, list, head1, Row(btnShow, btnMin, btnClose, btnPop, btnRename, btnRemove), head2, Row(btnGrid, btnLive), Row(multi, btnMulti), memory };
        side.RowCount = rows.Length;
        for (int i = 0; i < rows.Length; i++)
        {
            side.RowStyles.Add(rows[i] == list ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
            side.Controls.Add(rows[i], 0, i);
        }

        // ----- right: browser -----
        btnBack = new FlatBtn("Back", false, delegate { if (Ready() && web.CoreWebView2.CanGoBack) web.CoreWebView2.GoBack(); });
        btnReload = new FlatBtn("Reload", false, delegate { if (Ready()) web.CoreWebView2.Reload(); });
        btnHome = new FlatBtn("Roblox home", false, delegate
        {
            if (Ready()) { web.CoreWebView2.Navigate(Config.Home); return; }
            var d = Docked(); if (d != null) Park(d);
            OpenBrowser(); RefreshState();
        });
        address = Lbl(Theme.Dim); address.Margin = new Padding(S(6), S(7), 0, 0); address.AutoEllipsis = true;
        var bar = Row(btnWall, btnBack, btnReload, btnHome, address); bar.Dock = DockStyle.Top; bar.WrapContents = false; bar.Padding = new Padding(S(10), S(8), S(10), S(2));
        browserHost.Dock = DockStyle.Fill; browserHost.BackColor = Theme.Main;
        empty.Dock = DockStyle.Fill;
        emptyText = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.Dim, Font = new Font("Segoe UI", 12f), UseMnemonic = false };
        empty.Controls.Add(emptyText); browserHost.Controls.Add(empty); browserHost.Controls.Add(wall);

        Controls.Add(browserHost); Controls.Add(bar); Controls.Add(side);

        LoadAccounts();
        timer.Interval = 1500; timer.Tick += delegate { RefreshState(); };
        Shown += delegate
        {
            // 3 = window activated, 0x0B = drag finished, 0x16/0x17 = minimized/restored. Nothing is put into the game.
            onEvent = GameEvent; hook = Win.SetWinEventHook(0x3, 0x17, IntPtr.Zero, onEvent, 0, 0, 2);
            Scan(); foreach (var g in Open()) if (Win.IsIconic(g.Window) || Win.OffScreen(g.Window)) inside.Add(g.Key);
            RefreshState();
            if (accounts.Count > 0) list.SelectedIndex = 0; else OpenBrowser();
            ready = true; RefreshState(); timer.Start();
        };
        settle.Interval = 200; settle.Tick += delegate { if (DateTime.Now > settleUntil) settle.Stop(); PlaceDocked(); EnforceParked(); };
        Move += delegate { PlaceDocked(); };
        browserHost.Resize += delegate { PlaceDocked(); SyncWall(); };
        Resize += delegate { FollowAppState(); };
        Activated += delegate { var d = Docked(); if (d != null && !paused) Win.Raise(d.Window); LowMemory(false); };
        Deactivate += delegate { LowMemory(true); };
        FormClosing += delegate(object o, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && held.Count > 0 && Open().Count > 0 &&
                !Ask("Close Roblox Accounts? Your games stay open in their own windows, but opening another Roblox may then close one of them.")) e.Cancel = true;
        };
        FormClosed += delegate
        {
            timer.Stop(); settle.Stop(); if (hook != IntPtr.Zero) Win.UnhookWinEvent(hook);
            int n = 0; var scr = Screen.PrimaryScreen.WorkingArea;
            foreach (var g in Open())
            {
                Taskbar.Add(g.Window);
                if (Win.OffScreen(g.Window)) { var b = Win.Bounds(g.Window); Win.Place(g.Window, new Rectangle(scr.X + S(40 + 40 * n), scr.Y + S(30 + 40 * n), b.Width, b.Height)); n++; }
            }
            DropBrowser(); DisableMulti();
        };
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); int on = 1; Win.DwmSetWindowAttribute(Handle, 20, ref on, 4); }

    bool Ask(string q) { return MessageBox.Show(this, q, Config.Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes; }
    void Tell(string t) { MessageBox.Show(this, t, Config.Title, MessageBoxButtons.OK, MessageBoxIcon.Information); }

    // ---------- accounts ----------
    string AccountsFile { get { return Path.Combine(Config.Data, "accounts.txt"); } }
    Account Selected { get { return list.SelectedIndex >= 0 && list.SelectedIndex < accounts.Count ? accounts[list.SelectedIndex] : null; } }

    void LoadAccounts()
    {
        Directory.CreateDirectory(Config.Data);
        if (File.Exists(AccountsFile))
            foreach (var line in File.ReadAllLines(AccountsFile, Encoding.UTF8))
            {
                var p = line.Split(new[] { '\t' }, 2); Guid id;
                if (p.Length == 2 && Guid.TryParseExact(p[0], "N", out id)) { accounts.Add(new Account { Id = id.ToString("N"), Name = p[1] }); list.Items.Add(p[1]); }
            }
        // Which game belongs to whom, so closing and reopening this app doesn't lose track.
        if (File.Exists(LinksFile))
            foreach (var line in File.ReadAllLines(LinksFile))
            {
                var p = line.Split('\t'); var a = accounts.FirstOrDefault(x => x.Id == p[0]);
                if (a != null && p.Length == 2) a.GameKey = p[1];
            }
    }
    string LinksFile { get { return Path.Combine(Config.Data, "games.txt"); } }
    void SaveLinks() { try { File.WriteAllLines(LinksFile, accounts.Where(a => a.GameKey != null).Select(a => a.Id + "\t" + a.GameKey)); } catch (IOException) { } }
    void SaveAccounts()
    {
        var tmp = AccountsFile + ".new";
        File.WriteAllLines(tmp, accounts.Select(a => a.Id + "\t" + a.Name), Encoding.UTF8);
        if (File.Exists(AccountsFile)) File.Replace(tmp, AccountsFile, null); else File.Move(tmp, AccountsFile);
    }

    string AskName(string heading, string value)
    {
        using (var f = new Form { Text = heading, Font = Font, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, BackColor = Theme.Side, ForeColor = Theme.Text, ClientSize = new Size(S(380), S(140)) })
        {
            var l = new Label { Text = "Nickname (like Main or Alt 1). Don't type a password here.", AutoSize = true, Location = new Point(S(16), S(16)) };
            var t = new TextBox { Text = value, MaxLength = 30, Location = new Point(S(16), S(46)), Width = S(348), BackColor = Theme.Card, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle };
            var ok = new FlatBtn("OK", true, null) { DialogResult = DialogResult.OK, Location = new Point(S(16), S(88)) };
            var no = new FlatBtn("Cancel", false, null) { DialogResult = DialogResult.Cancel, Location = new Point(S(76), S(88)) };
            f.Controls.AddRange(new Control[] { l, t, ok, no }); f.AcceptButton = ok; f.CancelButton = no;
            t.SelectAll();
            if (f.ShowDialog(this) != DialogResult.OK) return null;
            var name = t.Text.Replace("\t", " ").Trim();
            return name.Length == 0 ? null : name;
        }
    }
    void AddAccount()
    {
        var name = AskName("Add account", accounts.Count == 0 ? "Main" : "Alt " + accounts.Count);
        if (name == null) return;
        accounts.Add(new Account { Id = Guid.NewGuid().ToString("N"), Name = name }); SaveAccounts();
        list.Items.Insert(accounts.Count - 1, name); list.SelectedIndex = accounts.Count - 1;
    }
    void RenameAccount()
    {
        var a = Selected; if (a == null) return;
        var name = AskName("Rename account", a.Name); if (name == null) return;
        a.Name = name; SaveAccounts(); list.Invalidate();
    }
    void RemoveAccount()
    {
        var a = Selected; if (a == null) return;
        if (!Ask("Remove '" + a.Name + "' from this list and sign it out here?\n\nThe Roblox account itself is not deleted.")) return;
        int i = accounts.IndexOf(a);
        accounts.RemoveAt(i); SaveAccounts();
        DropBrowser(); list.Items.RemoveAt(i);
        if (accounts.Count > 0) list.SelectedIndex = Math.Min(i, accounts.Count - 1); else OpenBrowser();
        SaveLinks(); DeleteProfile(a.Id);
        RefreshState();
    }
    // The browser engine needs a moment to let go of its files.
    async void DeleteProfile(string id)
    {
        var dir = Path.Combine(Config.Data, id);
        for (int n = 0; n < 20; n++)
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); return; } catch (IOException) { } catch (UnauthorizedAccessException) { }
            await Task.Delay(500);
        }
        if (!IsDisposed) Tell("The saved login couldn't be deleted yet. Close this program and delete this folder:\n" + dir);
    }

    void DrawCard(object o, DrawItemEventArgs e)
    {
        using (var b = new SolidBrush(Theme.Side)) e.Graphics.FillRectangle(b, e.Bounds);
        if (e.Index < 0 || e.Index >= list.Items.Count) return;
        var a = e.Index < accounts.Count ? accounts[e.Index] : null; var name = a != null ? a.Name : list.Items[e.Index].ToString(); var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(e.Bounds.X, e.Bounds.Y, e.Bounds.Width - 1, e.Bounds.Height - S(6));
        int d = S(14);
        using (var p = new GraphicsPath())
        {
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
            using (var b = new SolidBrush((e.State & DrawItemState.Selected) != 0 ? Theme.Selected : Theme.Card)) g.FillPath(b, p);
        }
        var av = new Rectangle(r.X + S(10), r.Y + (r.Height - S(36)) / 2, S(36), S(36));
        using (var b = new SolidBrush(Theme.Avatar(e.Index))) g.FillEllipse(b, av);
        using (var f = new Font("Segoe UI Semibold", 12f)) TextRenderer.DrawText(g, name.Substring(0, 1).ToUpper(), f, av, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        int x = av.Right + S(10), w = r.Right - av.Right - S(18);
        var flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter;
        using (var f = new Font("Segoe UI Semibold", 10.5f)) TextRenderer.DrawText(g, name, f, new Rectangle(x, r.Y + S(6), w, S(22)), Theme.Text, flags);
        Color c; var s = Status(a, GameAt(e.Index), out c);
        TextRenderer.DrawText(g, s, Font, new Rectangle(x, r.Y + S(28), w, S(20)), c, flags);
    }
    string Status(Account a, Game g, out Color c)
    {
        if (g != null) { c = Theme.Green; return (Win.IsIconic(g.Window) ? "Minimized" : g.Key == docked ? "Playing here" : inside.Contains(g.Key) ? "Running" : "In its own window") + "  ·  " + g.MemMB + " MB"; }
        if (a != null && a.Launching != null) { c = Theme.Amber; return "Starting Roblox..."; }
        c = Theme.Dim; return "Not playing";
    }

    // ---------- browser ----------
    bool Ready() { return web != null && web.CoreWebView2 != null; }
    void DropBrowser() { webToken++; if (web != null) { browserHost.Controls.Remove(web); web.Dispose(); web = null; } }

    // The browser is a big memory user, so there is at most one, and none while a game is shown.
    void LowMemory(bool low) { try { if (Ready()) web.CoreWebView2.MemoryUsageTargetLevel = low ? CoreWebView2MemoryUsageTargetLevel.Low : CoreWebView2MemoryUsageTargetLevel.Normal; } catch (Exception) { } }
    void PaneText(string t) { HideWall(); DropBrowser(); emptyText.Text = t; empty.Visible = true; ShowAddress(); }
    async void OpenBrowser()
    {
        HideWall(); DropBrowser(); int token = webToken; var a = Selected;
        empty.Visible = true; address.Text = "";
        if (a == null) { emptyText.Text = accounts.Count == 0 ? "Click \"Add account\" to start.\nEach account gets its own Roblox login." : "Choose an account on the left."; return; }
        emptyText.Text = "Opening " + a.Name + "...";
        var v = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Theme.Main };
        web = v; browserHost.Controls.Add(v);
        try
        {
            var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Config.Data, a.Id), null);
            if (token != webToken) return;
            await v.EnsureCoreWebView2Async(env);
            if (token != webToken) return;
        }
        catch (Exception ex)
        {
            if (token == webToken) { DropBrowser(); emptyText.Text = "The browser couldn't open.\n" + ex.Message; }
            return;
        }
        var core = v.CoreWebView2; var set = core.Settings;
        set.AreDevToolsEnabled = false;          // blocks "paste this code" account-stealing tricks
        set.AreHostObjectsAllowed = false; set.IsWebMessageEnabled = false; set.IsPasswordAutosaveEnabled = false; set.IsStatusBarEnabled = false;
        core.NavigationStarting += delegate(object o, CoreWebView2NavigationStartingEventArgs e)
        {
            Uri u; if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out u)) { e.Cancel = true; return; }
            // Roblox's own Play link is checked in LaunchingExternalUriScheme.
            if (u.Scheme == "roblox-player" || u.Scheme == "roblox" || e.Uri == "about:blank" || Config.IsRobloxSite(u)) return;
            e.Cancel = true; Notice("Blocked " + (u.Host.Length > 0 ? u.Host : u.Scheme) + ": not a Roblox site");
        };
        core.NewWindowRequested += delegate(object o, CoreWebView2NewWindowRequestedEventArgs e)
        {
            e.Handled = true; Uri u;
            if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out u)) return;
            if (Config.IsRobloxSite(u)) core.Navigate(e.Uri);
            else Notice("Blocked " + (u.Host.Length > 0 ? u.Host : u.Scheme) + ": not a Roblox site");
        };
        core.LaunchingExternalUriScheme += delegate(object o, CoreWebView2LaunchingExternalUriSchemeEventArgs e)
        {
            e.Cancel = true; Uri page; var link = e.Uri;
            bool fromRoblox = Uri.TryCreate(core.Source, UriKind.Absolute, out page) && Config.IsRobloxSite(page);
            bool isPlay = link.StartsWith("roblox-player:", StringComparison.OrdinalIgnoreCase) || link.StartsWith("roblox:", StringComparison.OrdinalIgnoreCase);
            if (fromRoblox && isPlay) BeginInvoke((Action)delegate { Play(a, link); });
        };
        core.SourceChanged += delegate { ShowAddress(); };
        core.ContentLoading += delegate { empty.Visible = false; };   // big pages can take long to finish
        core.NavigationCompleted += delegate { empty.Visible = false; ShowAddress(); };
        core.ProcessFailed += delegate { Notice("The page crashed. Press Reload."); };
        core.Navigate(Config.Home);
    }
    void Notice(string t) { notice = t; noticeUntil = DateTime.Now.AddSeconds(6); ShowAddress(); }
    void ShowAddress()
    {
        if (notice != null && DateTime.Now < noticeUntil) { address.ForeColor = Theme.Amber; address.Text = notice; return; }
        notice = null; address.ForeColor = Theme.Dim;
        Uri u; address.Text = Ready() && Uri.TryCreate(web.CoreWebView2.Source, UriKind.Absolute, out u) && u.Host.Length > 0 ? u.Host + (u.AbsolutePath.Length > 60 ? u.AbsolutePath.Substring(0, 60) + "..." : u.AbsolutePath) : "";
    }

    // ---------- games ----------
    void Play(Account a, string link)
    {
        RefreshState();
        if (!MultiOn())
        {
            if (games.Count > 0 && Open().Count == 0) CloseHidden(0);
            if (!EnableMulti() && !Ask("Multi-Roblox is off, so this may close the Roblox that is already open. Play anyway?")) return;
        }
        a.Launching = DateTime.Now;
        try
        {
            if (Config.TestLaunch != null) Process.Start(Config.TestLaunch, "game").Dispose();
            else { var p = Process.Start(new ProcessStartInfo(link) { UseShellExecute = true }); if (p != null) p.Dispose(); }
        }
        catch (Exception ex) { a.Launching = null; Tell("Roblox couldn't start: " + ex.Message); }
        RefreshState();
    }
    List<Game> Open() { return games.Where(g => g.Window != IntPtr.Zero).OrderBy(g => g.Started).ToList(); }
    // Roblox leaves a windowless copy behind each time a game closes. One that has had a window gets
    // five times longer, in case it is a game that is only rebuilding its window.
    List<Game> Hidden(int after) { return games.Where(g => g.Window == IntPtr.Zero && windowless.ContainsKey(g.Key) && (DateTime.Now - windowless[g.Key]).TotalSeconds >= after * (everSeen.Contains(g.Key) ? 5 : 1)).ToList(); }
    Game GameOf(Account a) { return a == null || a.GameKey == null ? null : games.FirstOrDefault(g => g.Key == a.GameKey && g.Window != IntPtr.Zero); }
    Game GameAt(int i) { return i < 0 ? null : i < accounts.Count ? GameOf(accounts[i]) : i - accounts.Count < extras.Count ? games.FirstOrDefault(g => g.Key == extras[i - accounts.Count] && g.Window != IntPtr.Zero) : null; }
    Game SelectedGame() { return GameAt(list.SelectedIndex); }

    void Scan()
    {
        var wins = Win.MainWindows(); var now = new List<Game>();
        foreach (var p in Process.GetProcessesByName(Config.Process))
            using (p)
            {
                try
                {
                    IntPtr h; wins.TryGetValue(p.Id, out h);
                    now.Add(new Game { Pid = p.Id, Started = p.StartTime, Key = p.Id + "_" + p.StartTime.Ticks, Window = h, MemMB = p.WorkingSet64 / (1024 * 1024) });
                }
                catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }   // it just closed
            }
        games = now;
        // A window that just appeared belongs to the account that pressed Play first.
        foreach (var g in Open().Where(x => !seenWindows.Contains(x.Key)))
        {
            var a = accounts.Where(x => x.Launching != null).OrderBy(x => x.Launching).FirstOrDefault();
            if (a != null) { a.GameKey = g.Key; a.Launching = null; pendingDock = g.Key; SaveLinks(); }
        }
        seenWindows = new HashSet<string>(Open().Select(g => g.Key)); everSeen.UnionWith(seenWindows);
        foreach (var k in windowless.Keys.ToList()) if (!games.Any(g => g.Key == k && g.Window == IntPtr.Zero)) windowless.Remove(k);
        foreach (var g in games) if (g.Window == IntPtr.Zero && !windowless.ContainsKey(g.Key)) windowless[g.Key] = DateTime.Now < g.Started.AddSeconds(Config.HiddenAfter) ? DateTime.Now : g.Started;
        inside.RemoveWhere(k => !games.Any(g => g.Key == k));
        foreach (var a in accounts) if (a.Launching != null && (DateTime.Now - a.Launching.Value).TotalMinutes > 3) a.Launching = null;
    }
    void RefreshState()
    {
        if (refreshing) return;      // changing the list or selection below can ask for another refresh
        refreshing = true; try { RefreshNow(); } finally { refreshing = false; }
    }
    void RefreshNow()
    {
        Scan();
        // Take the lock, or share it with another Multi-Roblox window, whenever no Roblox holds it. Games started
        // while it was on never held it, so this also works after reopening this app with games running.
        if (!turnedOff && held.Count == 0) EnableMulti();
        if (accounts.All(a => a.Launching == null)) CloseHidden(Config.HiddenAfter);
        SyncExtras(); KeepInside();
        if (wall.Visible && Open().Count == 0) OpenBrowser();
        bool on = MultiOn(); var open = Open(); var sel = Selected; var game = SelectedGame();
        multi.Text = on ? "Multi-Roblox is on" : "Multi-Roblox is off"; multi.ForeColor = on ? Theme.Green : Theme.Amber;
        btnMulti.Text = held.Count > 0 ? "Turn off" : on ? "Take over" : "Turn on";
        btnShow.Enabled = btnClose.Enabled = game != null; btnMin.Enabled = game != null && (game.Key == docked || !inside.Contains(game.Key)); btnWall.Enabled = open.Count > 0; btnPop.Enabled = game != null && inside.Contains(game.Key); btnRename.Enabled = btnRemove.Enabled = sel != null;
        btnGrid.Enabled = open.Count > 0; SyncWall();
        btnBack.Enabled = Ready() && web.CoreWebView2.CanGoBack; btnReload.Enabled = Ready(); btnHome.Enabled = sel != null;
        var info = new Microsoft.VisualBasic.Devices.ComputerInfo(); double free = info.AvailablePhysicalMemory / 1073741824.0;
        memory.Text = open.Count + " open  ·  " + free.ToString("0.0") + " GB memory free" + (free < 2 ? " (low)" : ""); memory.ForeColor = free < 2 ? Theme.Amber : Theme.Dim;
        ShowAddress(); list.Invalidate();
    }
    void ShowGame() { var g = SelectedGame(); if (g != null) { ShowInside(g); RefreshState(); } }

    // ---------- games inside this window ----------
    // A game stays its own normal window; this app only lays it over the right-hand pane and moves it along.
    Game Docked() { return docked == null ? null : games.FirstOrDefault(g => g.Key == docked && g.Window != IntPtr.Zero); }
    string NameOf(Game g) { var a = accounts.FirstOrDefault(x => x.GameKey == g.Key); return a != null ? a.Name : "This Roblox"; }

    void ShowSelected()
    {
        if (!ready) { if (Open().Count > 0) ShowWall(); else OpenBrowser(); return; }
        var g = SelectedGame(); if (g != null) { ShowInside(g); return; }
        var d = Docked(); if (d != null) Park(d);
        OpenBrowser();
    }
    void Settle(int seconds) { var t = DateTime.Now.AddSeconds(seconds); if (t > settleUntil) settleUntil = t; settle.Start(); }

    void ShowInside(Game g)
    {
        var old = Docked(); docked = g.Key; inside.Add(g.Key); paused = false; dockMissing = DateTime.MaxValue;
        if (old != null && old.Key != g.Key) Park(old);
        if (WindowState == FormWindowState.Minimized) Win.ShowWindow(Handle, 9);     // a game reopened with Alt+Tab brings this app back
        PaneText(NameOf(g) + " is playing here.");
        if (Win.IsIconic(g.Window) || Win.IsZoomed(g.Window)) Win.Restore(g.Window);
        MakeRoom(g); PlaceDocked(); Taskbar.Remove(g.Window); Win.SetForegroundWindow(g.Window); Win.Raise(g.Window);
        Settle((DateTime.Now - g.Started).TotalSeconds < 60 ? 12 : 2);               // a starting game may still move its own window
    }
    void Park(Game g)
    {
        inside.Add(g.Key); if (docked == g.Key) { docked = null; paused = false; }
        lastParked = g.Key; lastParkedAt = DateTime.Now;
        Taskbar.Remove(g.Window); EnforceParked(); Settle(2);
    }
    // Puts every parked game where it belongs, and back again if Windows or the game moved it.
    void EnforceParked()
    {
        int n = 0;
        foreach (var g in Open())
        {
            if (!inside.Contains(g.Key) || g.Key == docked || g.Key == pendingDock) continue;
            n++;
            // With previews off a game is really minimized, but only once it had time to load.
            if (!live && (DateTime.Now - g.Started).TotalSeconds > 8) { if (!Win.IsIconic(g.Window)) Win.Minimize(g.Window); continue; }
            if (Win.IsIconic(g.Window)) { if (live) Win.ShowQuietly(g.Window); continue; }
            if (Win.IsZoomed(g.Window)) { Win.ShowQuietly(g.Window); continue; }
            if (!Win.OffScreen(g.Window)) MoveOff(g, n);
        }
    }
    void MoveOff(Game g, int n)
    {
        var v = SystemInformation.VirtualScreen; var size = Win.Smallest(g.Window); if (size.IsEmpty) size = Win.Bounds(g.Window).Size;
        Win.PlaceAtBack(g.Window, new Rectangle(v.Right + 100 + n * 40, v.Top + 20, size.Width, size.Height));
    }

    // ---------- "All games": live previews ----------
    void HideWall() { if (wall.Visible) { wall.Visible = false; foreach (var t in tiles.Values) t.Drop(); } }
    void ShowWall()
    {
        var d = Docked(); if (d != null) Park(d);
        if (Open().Count == 0) { PaneText("No games are running.\nChoose an account and press Play on a game."); return; }
        DropBrowser(); empty.Visible = false; address.Text = ""; wall.Visible = true; wall.BringToFront(); RefreshState(); SyncWall();
    }
    void SyncWall()
    {
        if (!wall.Visible) return;
        var open = Open();
        foreach (var k in tiles.Keys.Where(k => !open.Any(g => g.Key == k)).ToList()) { tiles[k].Dispose(); tiles.Remove(k); }
        if (open.Count == 0 || WindowState == FormWindowState.Minimized) return;
        // Account order, then the rest.
        open = open.OrderBy(g => { int i = accounts.FindIndex(a => a.GameKey == g.Key); return i < 0 ? 999 : i; }).ToList();
        int gap = S(14), cap = S(34), best = 1, bestW = 0;
        for (int c = 1; c <= open.Count; c++)
        {
            int r = (open.Count + c - 1) / c, tw = Math.Min((wall.Width - gap * (c + 1)) / c, ((wall.Height - gap * (r + 1)) / r - cap) * 4 / 3);
            if (tw > bestW) { bestW = tw; best = c; }
        }
        int w = Math.Max(S(90), Math.Min(bestW, S(430))), h = w * 3 / 4 + cap;
        for (int i = 0; i < open.Count; i++)
        {
            var g = open[i]; Tile t; Color c;
            if (!tiles.TryGetValue(g.Key, out t)) { t = new Tile(g.Key); t.MouseUp += TileClicked; tiles[g.Key] = t; wall.Controls.Add(t); }
            int a = accounts.FindIndex(x => x.GameKey == g.Key); var name = a < 0 ? "Other Roblox" : accounts[a].Name; var st = Status(a < 0 ? null : accounts[a], g, out c);
            if (t.Text != name || t.Status != st) { t.Text = name; t.Status = st; t.Invalidate(); }
            t.StatusColor = c; t.Avatar = Theme.Avatar(a < 0 ? accounts.Count + extras.IndexOf(g.Key) : a); t.Caption = cap;
            var box = new Rectangle(gap + i % best * (w + gap), gap + i / best * (h + gap), w, h); if (t.Bounds != box) { t.Bounds = box; t.Invalidate(); }
            t.UpdatePreview(this, g.Window, !Win.IsIconic(g.Window));
        }
    }
    void TileClicked(object o, MouseEventArgs e)
    {
        var t = (Tile)o; if (e.Button != MouseButtons.Left || !t.ClientRectangle.Contains(e.Location)) return;
        var g = games.FirstOrDefault(x => x.Key == t.Key && x.Window != IntPtr.Zero); if (g == null) return;
        BeginInvoke((Action)delegate { SelectGame(g); RefreshState(); });
    }

    // Roblox refuses to get smaller than a certain size, so grow this window when the pane is too small.
    void MakeRoom(Game g)
    {
        if (WindowState != FormWindowState.Normal) return;
        var min = Win.Smallest(g.Window); var area = Screen.FromControl(this).WorkingArea;
        int dw = Math.Max(0, min.Width - browserHost.Width), dh = Math.Max(0, min.Height - browserHost.Height);
        if (dw + dh == 0) return;
        var s = new Size(Math.Min(Width + dw, area.Width), Math.Min(Height + dh, area.Height));
        Bounds = new Rectangle(Math.Max(area.X, Math.Min(Left, area.Right - s.Width)), Math.Max(area.Y, Math.Min(Top, area.Bottom - s.Height)), s.Width, s.Height);
    }
    Rectangle Pane(Game g)
    {
        var r = browserHost.RectangleToScreen(browserHost.ClientRectangle); var e = Win.Edges(g.Window);
        return Rectangle.FromLTRB(r.Left - e.Left, r.Top - e.Top, r.Right + e.Right, r.Bottom + e.Bottom);
    }
    void PlaceDocked()
    {
        var g = Docked();
        if (g == null || paused || WindowState == FormWindowState.Minimized || Win.IsIconic(g.Window) || Win.IsZoomed(g.Window)) return;
        var want = Pane(g); if (Win.Bounds(g.Window) != want) Win.Place(g.Window, want);
    }
    void FollowAppState()
    {
        var g = Docked(); if (g == null) { paused = false; SyncWall(); return; }
        if (WindowState == FormWindowState.Minimized) { if (!paused) 
        {
            paused = true;
            // Really minimize a game that has the keyboard, so it doesn't keep it while out of sight.
            if (Win.GetForegroundWindow() == g.Window) Win.Minimize(g.Window); else MoveOff(g, 0);
        } }
        else if (paused) { paused = false; if (Win.IsIconic(g.Window)) Win.Restore(g.Window); PlaceDocked(); Win.Raise(g.Window); Settle(2); }
    }
    void PopOut(Game g, bool show)
    {
        inside.Remove(g.Key); if (docked == g.Key) docked = null;
        Taskbar.Add(g.Window);
        if (show)
        {
            if (Win.IsIconic(g.Window)) Win.Restore(g.Window);
            var a = Screen.FromControl(this).WorkingArea; var b = Win.Bounds(g.Window); var z = Win.IsIconic(g.Window) ? Win.Smallest(g.Window) : b.Size;
            Win.Place(g.Window, new Rectangle(a.X + Math.Max(0, (a.Width - z.Width) / 2), a.Y + Math.Max(0, (a.Height - z.Height) / 2), z.Width, z.Height));
            Win.SetForegroundWindow(g.Window); Win.Raise(g.Window);
        }
        ShowWall(); RefreshState();
    }
    void GameEvent(IntPtr h0, uint ev, IntPtr h, int obj, int child, uint thread, uint time)
    {
        if (obj != 0 || (ev != 0x3 && ev != 0xB && ev != 0x16)) return;
        var g = games.FirstOrDefault(x => x.Window == h); if (g == null) return;
        bool isDocked = g.Key == docked;
        if (ev == 0x3)
        {
            if (isDocked) { if (paused) Win.ShowWindow(Handle, 9); else Win.PutBehind(Handle, h); }   // bring this app along
            else if (inside.Contains(g.Key) && g.Key != pendingDock)
            {
                ParkedGameActivated(g);
            }
        }
        else if (ev == 0xB && isDocked)                                         // dragged away, or only nudged
        {
            var now = Win.Bounds(h); var want = Pane(g);
            if (Math.Abs(now.X - want.X) + Math.Abs(now.Y - want.Y) > S(60)) PopOut(g, false); else PlaceDocked();
        }
        else if (ev == 0x16 && Win.IsIconic(h))                                  // its own minimize button: back to a preview
        {
            if (inside.Contains(g.Key) && (!isDocked || paused)) return;         // minimized by this app
            Park(g); if (isDocked || SelectedGame() == g) ShowWall(); RefreshState();
            if (isDocked && Win.GetForegroundWindow() == h) Activate();
        }
    }
    // Either the user chose it with Alt+Tab, or Windows picked it because the shown game just closed.
    // A closing game needs a moment to disappear, so look again shortly after.
    async void ParkedGameActivated(Game g)
    {
        // A game being put away can stay the active window for a moment; that isn't the user asking for it.
        bool justParked = lastParked == g.Key && (DateTime.Now - lastParkedAt).TotalMilliseconds < 1000;
        var d = Docked(); await Task.Delay(250);
        if (IsDisposed || g.Key == docked || !inside.Contains(g.Key) || Win.GetForegroundWindow() != g.Window) return;
        if (justParked || (d != null && !Win.IsWindowVisible(d.Window))) { Win.PlaceAtBack(g.Window, Win.Bounds(g.Window)); Activate(); }
        else { SelectGame(g); RefreshState(); }
    }
    void SelectGame(Game g)
    {
        int i = accounts.FindIndex(a => a.GameKey == g.Key); if (i < 0) i = extras.IndexOf(g.Key) + accounts.Count;
        if (i < 0 || i >= list.Items.Count) return;
        if (list.SelectedIndex == i) ShowInside(g); else list.SelectedIndex = i;
    }
    // Runs on every refresh.
    void KeepInside()
    {
        // Wait while a question is open, so a starting game can't cover it.
        if (pendingDock != null && Win.IsWindowEnabled(Handle))
        {
            var g = games.FirstOrDefault(x => x.Key == pendingDock && x.Window != IntPtr.Zero); pendingDock = null;
            if (g != null) { if (SelectedGame() == g && WindowState != FormWindowState.Minimized) ShowInside(g); else Park(g); }
        }
        // Safety net: a hidden game that still has the keyboard on two refreshes in a row gives it up by
        // being minimized for a moment; EnforceParked then brings its preview back.
        var front = Win.GetForegroundWindow(); var stuck = Open().FirstOrDefault(g => g.Window == front && g.Key != docked && inside.Contains(g.Key));
        if (stuck != null && stuckFocus == stuck.Key) { Win.Minimize(stuck.Window); stuck = null; Settle(2); }
        stuckFocus = stuck == null ? null : stuck.Key;
        EnforceParked();
        foreach (var g in Open()) if (inside.Contains(g.Key)) Taskbar.Remove(g.Window);    // Windows adds it back at times
        var d = Docked();
        if (d != null) { dockMissing = DateTime.MaxValue; if (!paused && Win.IsZoomed(d.Window)) PopOut(d, false); }
        else if (docked != null)
        {
            if (dockMissing == DateTime.MaxValue) dockMissing = DateTime.Now;
            bool gone = !games.Any(g => g.Key == docked);
            if (gone || (DateTime.Now - dockMissing).TotalSeconds > 5) { docked = null; paused = false; if (Open().Count > 0) ShowWall(); else if (WindowState == FormWindowState.Minimized) PaneText("The game has closed."); else OpenBrowser(); }
        }
    }
    void SyncExtras()
    {
        var keys = Open().Select(g => g.Key).Where(k => !accounts.Any(a => a.GameKey == k)).ToList();
        for (int i = extras.Count - 1; i >= 0; i--) if (!keys.Contains(extras[i])) { extras.RemoveAt(i); list.Items.RemoveAt(accounts.Count + i); }
        foreach (var k in keys) if (!extras.Contains(k)) { extras.Add(k); list.Items.Add("Other Roblox"); }
    }
    void CloseGame()
    {
        var g = SelectedGame(); if (g == null) return;
        if (Ask("Close the game for '" + NameOf(g) + "'?")) Win.PostMessage(g.Window, 0x10, IntPtr.Zero, IntPtr.Zero);
        RefreshState();
    }
    void CloseHidden(int after)
    {
        var old = Hidden(after); if (old.Count == 0) return;
        long mb = 0; int n = 0;
        foreach (var g in old)
            try { using (var p = Process.GetProcessById(g.Pid)) { if (p.ProcessName == Config.Process && p.StartTime == g.Started) { p.Kill(); p.WaitForExit(3000); mb += g.MemMB; n++; } } }
            catch (ArgumentException) { } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
        Scan(); if (n > 0) Notice("Closed " + n + " leftover Roblox, freed " + mb + " MB");
    }
    void Arrange()
    {
        var open = Open(); if (open.Count == 0) return;
        docked = null; inside.Clear(); foreach (var g in open) Taskbar.Add(g.Window);
        ShowWall();
        var area = Screen.FromControl(this).WorkingArea;
        int cols = (int)Math.Ceiling(Math.Sqrt(open.Count)), rows = (int)Math.Ceiling(open.Count / (double)cols), w = area.Width / cols, h = area.Height / rows;
        for (int i = 0; i < open.Count; i++)
        {
            int c = i % cols, r = i / cols; var win = open[i].Window;
            if (Win.IsIconic(win) || Win.IsZoomed(win)) Win.ShowWindow(win, 9);
            Win.SetWindowPos(win, IntPtr.Zero, area.X + c * w, area.Y + r * h, w, h, 0x10);
            // A game may refuse to get this small. Then overlap evenly instead of running off screen.
            Win.RECT q; Win.GetWindowRect(win, out q); int rw = q.Right - q.Left, rh = q.Bottom - q.Top;
            if (rw > w || rh > h)
                Win.SetWindowPos(win, IntPtr.Zero, area.X + (rw > w && cols > 1 ? c * Math.Max(0, area.Width - rw) / (cols - 1) : c * w), area.Y + (rh > h && rows > 1 ? r * Math.Max(0, area.Height - rh) / (rows - 1) : r * h), 0, 0, 0x11);
        }
        RefreshState();
    }

    // ---------- Multi-Roblox ----------
    // Roblox makes the first name an event. If it is a mutex instead, a Multi-Roblox tool owns it.
    bool MultiOn()
    {
        if (held.Count > 0) return true;
        Mutex m; if (!Mutex.TryOpenExisting(Config.Locks[0], out m)) return false;
        m.Dispose(); return true;
    }
    bool EnableMulti()
    {
        if (held.Count > 0) return true;
        EventWaitHandle roblox; if (EventWaitHandle.TryOpenExisting(Config.Locks[0], out roblox)) { roblox.Dispose(); return false; }
        try { foreach (var n in Config.Locks) held.Add(new Mutex(false, n)); return true; }
        catch (WaitHandleCannotBeOpenedException) { DisableMulti(); return false; }
    }
    void DisableMulti() { foreach (var m in held) m.Dispose(); held.Clear(); }
    void ToggleMulti()
    {
        if (held.Count > 0)
        {
            if (!Ask("Turn Multi-Roblox off? The next Roblox you open may then close another one.")) return;
            DisableMulti(); turnedOff = true;
            if (MultiOn()) Tell("It is still on, because another Multi-Roblox window is open too. Close that one as well.");
        }
        else
        {
            Scan(); turnedOff = false;
            if (!EnableMulti()) Tell("A Roblox that was started without Multi-Roblox is still running. Close every Roblox, then turn this on.");
        }
        RefreshState();
    }
}

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        for (int i = 0; i + 1 < args.Length; i += 2)
            switch (args[i])
            {
                case "--test-data": Config.Data = args[i + 1]; break;
                case "--test-home": Config.Home = args[i + 1]; break;
                case "--test-launch": Config.TestLaunch = args[i + 1]; Config.Process = Path.GetFileNameWithoutExtension(args[i + 1]); Config.HiddenAfter = 2; break;
                case "--test-lock": Config.Locks = new[] { args[i + 1] + "A", args[i + 1] + "B" }; Config.Title = "Accounts Test"; break;
            }
        Win.SetProcessDPIAware(); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        bool first;
        using (var one = new Mutex(true, "RobloxAccounts_single_" + Config.Title, out first))
        {
            if (!first) { MessageBox.Show("Roblox Accounts is already open.", Config.Title); return; }
            Application.Run(new MainForm());
        }
    }
}
