// Roblox Accounts - an account list on the left, each account's own browser on the right.
//
// You sign in on the real roblox.com page. This program never reads, stores or sends a
// password or login cookie itself: the Microsoft Edge engine keeps each login, encrypted for
// your Windows user, in RobloxAccounts-Data\<account> in your user folder. It never sends clicks or keys to a game.
// Phone view (off by default) shows live pictures of the games to a phone on the same network that has the code.
//
// Written for the C# 5 compiler that ships with Windows (see Build.ps1).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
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
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] public static extern int SetWindowTheme(IntPtr h, string app, string ids);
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
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
    [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r);
    // A picture of one window, or null if it is minimized, busy or no longer belongs to that program.
    public static Bitmap Picture(IntPtr h, int pid)
    {
        uint p; GetWindowThreadProcessId(h, out p); RECT r;
        if (p != pid || IsIconic(h) || IsHungAppWindow(h) || !GetClientRect(h, out r) || r.Right < 10 || r.Bottom < 10) return null;
        var b = new Bitmap(r.Right, r.Bottom, PixelFormat.Format32bppRgb); bool ok;
        using (var g = Graphics.FromImage(b)) { var dc = g.GetHdc(); try { ok = PrintWindow(h, dc, 3); } finally { g.ReleaseHdc(dc); } }
        if (ok) return b;
        b.Dispose(); return null;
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

// Lets a phone on the same home network watch the games. It can only look: there is no way to click, type or
// change anything from the phone. Off until the user turns it on, and every time with a new code.
class PhoneView
{
    class Item { public int Id, Pid; public string Key, Name, Status; public IntPtr Window; public byte[][] Pictures = new byte[2][]; public DateTime[] Taken = new DateTime[2]; }
    const int MaxConnections = 24;
    readonly object gate = new object(), camera = new object();
    readonly HashSet<string> signedIn = new HashSet<string>();
    readonly TcpListener listener; readonly int port; Item[] items = new Item[0]; int nextId = 1, connections, wrong; DateTime pausedUntil;
    volatile bool stopped;
    public readonly string Code; public volatile bool TooManyWrongCodes;

    public PhoneView()
    {
        var bytes = new byte[4]; using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(bytes);
        Code = (BitConverter.ToUInt32(bytes, 0) % 1000000).ToString("000000");
        for (port = 8765; ; port++)
            try
            {
                // Tests stay on this PC, so they never need a firewall permission.
                listener = new TcpListener(Config.TestLaunch != null ? IPAddress.Loopback : IPAddress.Any, port) { ExclusiveAddressUse = true };
                listener.Start(); break;
            }
            catch (SocketException) { if (port >= 8775) throw; }
        new Thread(Listen) { IsBackground = true }.Start();
    }
    public void Stop() { stopped = true; listener.Stop(); }

    static bool IsTailscale(IPAddress a) { var b = a.GetAddressBytes(); return b[0] == 100 && (b[1] & 0xC0) == 64; }
    static bool IsPrivate(IPAddress a)
    {
        if (a.AddressFamily != AddressFamily.InterNetwork) return false;
        var b = a.GetAddressBytes();
        return b[0] == 10 || b[0] == 127 || (b[0] == 172 && (b[1] & 0xF0) == 16) || (b[0] == 192 && b[1] == 168) || IsTailscale(a);
    }
    // What to type on the phone: first the home network, then Tailscale if this PC uses it.
    public List<string> Addresses()
    {
        var found = new List<IPAddress>();
        if (Config.TestLaunch != null) found.Add(IPAddress.Loopback);
        else foreach (var n in NetworkInterface.GetAllNetworkInterfaces().Where(x => x.OperationalStatus == OperationalStatus.Up))
        {
            var ip = n.GetIPProperties(); bool router = ip.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any));
            found.AddRange(ip.UnicastAddresses.Select(u => u.Address).Where(a => IsPrivate(a) && !IPAddress.IsLoopback(a) && (router || IsTailscale(a))));
        }
        return found.OrderBy(a => IsTailscale(a)).Select(a => "http://" + a + ":" + port + (IsTailscale(a) ? "  (Tailscale)" : "")).ToList();
    }

    public void Update(List<Game> games, Func<Game, string> name, Func<Game, string> status)
    {
        lock (gate)
            items = games.Select(g =>
            {
                var i = items.FirstOrDefault(x => x.Key == g.Key) ?? new Item { Id = nextId++, Key = g.Key, Pid = g.Pid };
                i.Window = g.Window; i.Name = name(g); i.Status = status(g); return i;
            }).ToArray();
    }

    void Listen()
    {
        while (!stopped)
        {
            TcpClient c; try { c = listener.AcceptTcpClient(); } catch (SocketException) { if (stopped) return; Thread.Sleep(100); continue; } catch (ObjectDisposedException) { return; } catch (InvalidOperationException) { return; }
            if (Interlocked.Increment(ref connections) > MaxConnections) { Interlocked.Decrement(ref connections); c.Close(); continue; }
            Task.Run(delegate { try { Serve(c); } catch (IOException) { } catch (SocketException) { } catch (ObjectDisposedException) { } finally { c.Close(); Interlocked.Decrement(ref connections); } });
        }
    }

    void Serve(TcpClient c)
    {
        c.ReceiveTimeout = c.SendTimeout = 4000;
        if (!IsPrivate(((IPEndPoint)c.Client.RemoteEndPoint).Address)) return;
        var s = c.GetStream(); var buf = new byte[8192]; int n = 0, end = -1, need = 0; var until = DateTime.Now.AddSeconds(6); string head = "";
        while (end < 0 || n < end + 4 + need)
        {
            if (n == buf.Length || DateTime.Now > until) return;
            int got = s.Read(buf, n, buf.Length - n); if (got == 0) return; n += got;
            if (end >= 0) continue;
            head = Encoding.ASCII.GetString(buf, 0, n); end = head.IndexOf("\r\n\r\n", StringComparison.Ordinal); if (end < 0) continue;
            head = head.Substring(0, end); int len; if (int.TryParse(Header(head, "Content-Length"), out len)) { if (len < 0 || len > 100) return; need = len; }
        }
        var first = head.Split('\r')[0].Split(' '); if (first.Length != 3) return;
        // Only by number address, so a website can't reach this through a name it controls.
        var host = Header(head, "Host"); IPAddress ip; if (!IPAddress.TryParse(host.Split(':')[0], out ip)) { Reply(s, "403 Forbidden", "text/plain", "No"); return; }
        var origin = Header(head, "Origin"); string method = first[0], path = first[1];
        if (method == "GET" && path == "/") { Reply(s, "200 OK", "text/html; charset=utf-8", Page); return; }
        if (method == "POST" && path == "/login") { if (origin == "" || origin == "http://" + host) Login(s, Encoding.ASCII.GetString(buf, end + 4, need)); else Reply(s, "403 Forbidden", "text/plain", "No"); return; }
        var cookie = Header(head, "Cookie").Split(';').Select(x => x.Trim()).FirstOrDefault(x => x.StartsWith("watch=")); bool ok;
        lock (gate) ok = cookie != null && signedIn.Contains(cookie.Substring(6));
        if (!ok) { Reply(s, "401 Unauthorized", "text/plain", "Code needed"); return; }
        if (method == "GET" && path == "/games")
        {
            string json; lock (gate) json = "[" + string.Join(",", items.Select(i => "{\"id\":" + i.Id + ",\"name\":" + Json(i.Name) + ",\"status\":" + Json(i.Status) + "}")) + "]";
            Reply(s, "200 OK", "application/json", json); return;
        }
        // /small/<number>?<anything> or /big/<number>?<anything>
        var parts = path.Split('?')[0].Split('/'); int id;
        if (method == "GET" && parts.Length == 3 && (parts[1] == "small" || parts[1] == "big") && int.TryParse(parts[2], out id))
        {
            var jpg = Picture(id, parts[1] == "big" ? 1 : 0);
            if (jpg != null) { Reply(s, "200 OK", "image/jpeg", jpg, ""); return; }
        }
        Reply(s, "404 Not Found", "text/plain", "Not available");
    }
    static string Header(string head, string name)
    {
        foreach (var l in head.Split('\n').Skip(1)) if (l.StartsWith(name + ":", StringComparison.OrdinalIgnoreCase)) return l.Substring(name.Length + 1).Trim();
        return "";
    }
    static string Json(string t)
    {
        var b = new StringBuilder("\"");
        foreach (var c in t) if (c < 32 || c > 126 || c == '"' || c == '\\' || c == '<') b.Append("\\u" + ((int)c).ToString("x4")); else b.Append(c);
        return b.Append('"').ToString();
    }
    static void Reply(Stream s, string status, string type, string text) { Reply(s, status, type, Encoding.UTF8.GetBytes(text), ""); }
    static void Reply(Stream s, string status, string type, byte[] body, string extra)
    {
        var h = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + "\r\nContent-Type: " + type + "\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\nCache-Control: no-store\r\n" +
            "X-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\nReferrer-Policy: no-referrer\r\nCross-Origin-Resource-Policy: same-origin\r\n" +
            "Content-Security-Policy: default-src 'none'; img-src 'self'; connect-src 'self'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; base-uri 'none'; form-action 'none'\r\n" + extra + "\r\n");
        s.Write(h, 0, h.Length); s.Write(body, 0, body.Length); s.Flush();
    }
    // Five wrong codes: wait a minute. 25 in total: phone view turns itself off.
    void Login(Stream s, string code)
    {
        string token = null; bool wait;
        lock (gate)
        {
            wait = DateTime.Now < pausedUntil || TooManyWrongCodes;
            if (!wait && code == Code)
            {
                var b = new byte[32]; using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(b);
                token = BitConverter.ToString(b).Replace("-", ""); signedIn.Add(token);
            }
            else if (!wait)
            {
                wrong++; if (wrong % 5 == 0) pausedUntil = DateTime.Now.AddSeconds(Config.TestLaunch != null ? 2 : 60);
                if (wrong >= 25) TooManyWrongCodes = true;
            }
        }
        if (token != null) Reply(s, "200 OK", "text/plain", Encoding.ASCII.GetBytes("ok"), "Set-Cookie: watch=" + token + "; HttpOnly; SameSite=Strict; Path=/\r\n");
        else Reply(s, wait ? "429 Too Many Requests" : "403 Forbidden", "text/plain", wait ? "Too many wrong codes. Wait a minute." : "Wrong code");
        if (TooManyWrongCodes) Stop();
    }
    // Pictures are only taken while a phone is asking for them, one at a time, and shared between phones.
    byte[] Picture(int id, int big)
    {
        Item i; lock (gate) i = items.FirstOrDefault(x => x.Id == id); if (i == null) return null;
        lock (camera)
        {
            if (i.Pictures[big] != null && (DateTime.Now - i.Taken[big]).TotalMilliseconds < (big == 1 ? 120 : 300)) return i.Pictures[big];
            using (var full = Win.Picture(i.Window, i.Pid))
            {
                if (full == null) return null;
                double k = Math.Min(1, (big == 1 ? 960.0 : 480.0) / full.Width);
                using (var b = new Bitmap(Math.Max(1, (int)(full.Width * k)), Math.Max(1, (int)(full.Height * k)), PixelFormat.Format24bppRgb))
                using (var m = new MemoryStream()) using (var q = new EncoderParameters(1))
                {
                    using (var g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.Bilinear; g.DrawImage(full, 0, 0, b.Width, b.Height); }
                    q.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, big == 1 ? 70L : 60L);
                    b.Save(m, ImageCodecInfo.GetImageEncoders().First(x => x.MimeType == "image/jpeg"), q);
                    i.Taken[big] = DateTime.Now; return i.Pictures[big] = m.ToArray();
                }
            }
        }
    }

    const string Page = @"<!DOCTYPE html><html lang='en'><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'><title>Roblox Accounts</title><style>
*{box-sizing:border-box}body{margin:0;background:#111318;color:#eef0f5;font:16px system-ui,sans-serif}[hidden]{display:none!important}
header{padding:14px 16px;font-weight:600;font-size:19px}#note{color:#a0a6b4;padding:0 16px 12px}
#grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(min(100%,300px),1fr));gap:12px;padding:0 12px 24px}
.t{background:#22252d;border:0;border-radius:12px;overflow:hidden;padding:0;color:inherit;font:inherit;text-align:left;width:100%}
.p{position:relative;aspect-ratio:4/3;background:#000;display:flex;align-items:center;justify-content:center;color:#a0a6b4}.p img{position:absolute;inset:0;width:100%;height:100%;object-fit:contain}
.c{display:flex;justify-content:space-between;gap:10px;padding:11px 13px}.c b{overflow:hidden;text-overflow:ellipsis;white-space:nowrap}.c span{color:#52c878;font-size:14px;white-space:nowrap}
#full{position:fixed;inset:0;background:#000;display:flex;flex-direction:column}#full div{flex:1;min-height:0;display:flex}#full img{width:100%;height:100%;object-fit:contain}
#full button,#login button{border:0;background:#4270eb;color:#fff;font:600 16px system-ui,sans-serif;padding:14px;border-radius:10px;margin:10px}
#login{max-width:340px;margin:12vh auto 0;padding:0 20px;display:flex;flex-direction:column}#login button{margin:12px 0}
#code{font-size:30px;letter-spacing:8px;text-align:center;padding:12px;border-radius:10px;border:1px solid #3a3f4c;background:#22252d;color:#fff;width:100%;margin-top:10px}#bad{color:#f0b450;min-height:24px}
</style></head><body>
<form id='login' hidden><label for='code'>Type the 6-digit code shown in Roblox Accounts on the PC</label><input id='code' inputmode='numeric' autocomplete='off' maxlength='7'><button>Watch</button><div id='bad' role='alert'></div></form>
<main id='wall' hidden><header>All games</header><div id='note'></div><div id='grid'></div></main>
<div id='full' hidden><div><img alt='Live picture of the game'></div><button type='button'>Back to all games</button></div>
<script>
const $=i=>document.getElementById(i),tiles={};let big=null;const wait=ms=>new Promise(r=>setTimeout(r,ms));
const load=(img,url)=>new Promise(r=>{img.onload=()=>r(true);img.onerror=()=>r(false);img.src=url+'?'+Date.now()});
function show(login){$('login').hidden=!login;$('wall').hidden=login;if(login){big=null;$('full').hidden=true}}
$('login').onsubmit=async e=>{e.preventDefault();$('bad').textContent='';try{const r=await fetch('/login',{method:'POST',body:$('code').value.replace(/\D/g,'')});
 if(r.ok){$('code').value='';list()}else $('bad').textContent=await r.text()}catch(x){$('bad').textContent='The PC does not answer.'}};
function tile(g){const b=document.createElement('button');b.className='t';b.type='button';b.innerHTML='<div class=p><span>Picture paused on the PC</span><img alt="""" hidden></div><div class=c><b></b><span></span></div>';
 b.onclick=()=>{big=g.id;$('full').hidden=false;$('full').querySelector('img').removeAttribute('src');history.pushState(1,'');watchBig(g.id)};$('grid').append(b);tiles[g.id]=b;watch(g.id,b)}
async function watch(id,b){const img=b.querySelector('img');while(tiles[id]===b){if(document.hidden||big!==null||$('wall').hidden){await wait(300);continue}
 img.hidden=!await load(img,'/small/'+id);await wait(img.hidden?1500:350)}}
async function watchBig(id){const img=$('full').querySelector('img');while(big===id){if(document.hidden){await wait(300);continue}const ok=await load(img,'/big/'+id);if(!tiles[id]&&big===id)history.back();await wait(ok?120:1500)}}
onpopstate=()=>{big=null;$('full').hidden=true};$('full').querySelector('button').onclick=()=>history.back();
async function list(){try{const r=await fetch('/games');if(r.status===401){show(true);return}const games=await r.json();show(false);
 for(const id in tiles)if(!games.some(g=>g.id==id)){tiles[id].remove();delete tiles[id]}
 for(const g of games){if(!tiles[g.id])tile(g);tiles[g.id].querySelector('b').textContent=g.name;tiles[g.id].querySelector('.c span').textContent=g.status}
 $('note').textContent=games.length?'Watch only. Tap a game to see it bigger.':'No games are running.'}catch(x){$('note').textContent='The PC does not answer. Is phone view still on?'}}
list();setInterval(()=>{if(!document.hidden&&$('login').hidden)list()},2500);
</script></body></html>";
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
    public static readonly Color Side = Color.FromArgb(21, 23, 30), Card = Color.FromArgb(32, 35, 45), Hover = Color.FromArgb(43, 47, 60), Selected = Color.FromArgb(38, 48, 78), Line = Color.FromArgb(48, 53, 67),
        Text = Color.FromArgb(238, 240, 245), Dim = Color.FromArgb(154, 161, 178), Off = Color.FromArgb(98, 104, 120), Accent = Color.FromArgb(72, 118, 240),
        Green = Color.FromArgb(82, 200, 120), Amber = Color.FromArgb(240, 180, 80), Red = Color.FromArgb(245, 120, 120), Main = Color.FromArgb(14, 16, 21);
    static readonly Color[] Avatars = { Color.FromArgb(66, 112, 235), Color.FromArgb(200, 80, 110), Color.FromArgb(38, 140, 110), Color.FromArgb(150, 90, 210), Color.FromArgb(190, 110, 40), Color.FromArgb(40, 130, 170) };
    public static Color Avatar(int i) { return Avatars[Math.Max(0, i) % Avatars.Length]; }
    public static void Round(Graphics g, Color c, RectangleF r, float radius) { using (var p = Path(r, radius)) using (var b = new SolidBrush(c)) g.FillPath(b, p); }
    public static void Outline(Graphics g, Color c, RectangleF r, float radius, float width) { r.Inflate(-width / 2, -width / 2); using (var p = Path(r, radius)) using (var n = new Pen(c, width)) g.DrawPath(n, p); }
    static GraphicsPath Path(RectangleF r, float radius)
    {
        float d = Math.Max(1, Math.Min(radius * 2, Math.Min(r.Width, r.Height))); var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
    }
    public static string Memory(long mb) { return mb < 1000 ? mb + " MB" : (mb / 1024.0).ToString("0.0") + " GB"; }
}

class FlatBtn : Button
{
    public bool Accent, Danger; public Color Fill = Theme.Card; public string Glyph;     // Glyph: a picture from Windows' own icon font
    protected bool hover, down; bool chosen;
    public bool Chosen { get { return chosen; } set { if (chosen != value) { chosen = value; Invalidate(); } } }
    public FlatBtn(string text, bool accent, EventHandler click)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Text = text; Accent = accent; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; ForeColor = Theme.Text;
        Margin = new Padding(0, 0, 6, 6); Cursor = Cursors.Hand; UseMnemonic = false;
        Click += click;
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    public override Size GetPreferredSize(Size proposed)
    {
        var t = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPrefix);
        return new Size(t.Width + Font.Height + (Glyph == null ? 0 : Font.Height * 5 / 4), Font.Height * 2);
    }
    protected void Focus(Graphics g, RectangleF r, float radius) { if (Focused && ShowFocusCues) Theme.Outline(g, Theme.Text, r, radius, 1.6f); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Parent == null ? Theme.Side : Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        bool strong = Accent || Chosen; var r = new RectangleF(0, 0, Width - 1, Height - 1); float radius = Font.Height * .45f;
        var fill = strong ? Theme.Accent : Fill; if (Enabled && down) fill = ControlPaint.Dark(fill, .02f); else if (Enabled && hover) fill = strong ? ControlPaint.Light(fill, .25f) : Theme.Hover;
        if (!Enabled) fill = Color.FromArgb(strong ? 90 : 120, fill);
        Theme.Round(g, fill, r, radius); Focus(g, r, radius);
        var c = !Enabled ? Theme.Off : Danger && hover ? Theme.Red : strong ? Color.White : Theme.Text;
        var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine; var box = ClientRectangle;
        if (Glyph != null)
        {
            int w = Font.Height * 5 / 4; using (var f = new Font("Segoe MDL2 Assets", Font.Size)) TextRenderer.DrawText(g, Glyph, f, new Rectangle(Font.Height / 2, 1, w, Height), c, flags);
            box = new Rectangle(w + Font.Height / 3, 0, Width - w - Font.Height / 3, Height);
        }
        TextRenderer.DrawText(g, Text, Font, box, c, flags);
    }
}

// A settings line with an on/off switch. Text holds the full state ("Live previews: on") for screen readers.
class Switch : FlatBtn
{
    public string Label; public bool On, Warn;
    public Switch(string label, string text, EventHandler click) : base(text, false, click) { Label = label; Margin = new Padding(0); Dock = DockStyle.Fill; }
    public void Set(bool on, string text, bool warn) { if (On == on && Text == text && Warn == warn) return; On = on; Warn = warn; Text = text; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; int h = Font.Height;
        var r = new RectangleF(0, 0, Width - 1, Height - 1); if (hover) Theme.Round(g, Theme.Hover, r, h * .4f); Focus(g, r, h * .4f);
        TextRenderer.DrawText(g, Label, Font, new Rectangle(h / 2, 0, Width - h * 4, Height), Warn ? Theme.Amber : Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        float ph = h * 1.05f, pw = h * 1.95f, x = Width - pw - h * .5f, y = (Height - ph) / 2, k = ph * .2f;
        Theme.Round(g, On ? Theme.Accent : Color.FromArgb(74, 80, 97), new RectangleF(x, y, pw, ph), ph / 2);
        using (var b = new SolidBrush(On ? Color.White : Color.FromArgb(200, 205, 216))) g.FillEllipse(b, On ? x + pw - ph + k : x + k, y + k, ph - 2 * k, ph - 2 * k);
    }
}

// Rounded box behind the settings.
class Box : TableLayoutPanel
{
    public Box() { DoubleBuffered = true; BackColor = Theme.Card; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; Dock = DockStyle.Fill; ColumnCount = 1; ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); }
    protected override void OnPaintBackground(PaintEventArgs e) { e.Graphics.Clear(Parent.BackColor); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; Theme.Round(e.Graphics, Theme.Card, new RectangleF(0, 0, Width - 1, Height - 1), Font.Height * .6f); }
    protected override void OnResize(EventArgs e) { base.OnResize(e); Invalidate(); }
}

// "2.1 GB memory free" with a thin bar that shows how full the memory is.
class MemoryBar : Label
{
    public double Used;
    public MemoryBar() { AutoSize = false; Dock = DockStyle.Fill; DoubleBuffered = true; UseMnemonic = false; }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; int h = Font.Height; float y = h * 1.45f, t = Math.Max(3, h * .25f);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, h + 2), ForeColor, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        Theme.Round(g, Theme.Card, new RectangleF(1, y, Width - 3, t), t / 2);
        Theme.Round(g, ForeColor == Theme.Amber ? Theme.Amber : Theme.Accent, new RectangleF(1, y, (float)((Width - 3) * Math.Max(.02, Math.Min(1, Used))), t), t / 2);
    }
}

// Low graphics and the FPS limit. Both are Roblox's own settings, the ones in its in-game menu. Roblox reads them
// from this file when a game starts and writes them back when it closes, so they are set again before every Play.
static class RobloxSettings
{
    static readonly string[] Keys = { "FramerateCap", "GraphicsQualityLevel", "SavedQualityLevel" };
    public static bool Low; public static int Fps;                                        // Fps 0: leave it alone
    static readonly Dictionary<string, string> before = new Dictionary<string, string>();  // the user's own values, to put back
    static string Saved { get { return Path.Combine(Config.Data, "settings.txt"); } }

    public static void Load()
    {
        if (!File.Exists(Saved)) return;
        foreach (var l in File.ReadAllLines(Saved))
        {
            var p = l.Split('='); int v; if (p.Length != 2 || !int.TryParse(p[1], out v)) continue;
            if (p[0] == "low") Low = v == 1; else if (p[0] == "fps") Fps = v == 15 || v == 30 || v == 60 ? v : 0; else if (Keys.Contains(p[0])) before[p[0]] = p[1];
        }
    }
    public static void Save()
    {
        var l = new List<string> { "low=" + (Low ? 1 : 0), "fps=" + Fps }; l.AddRange(before.Select(b => b.Key + "=" + b.Value));
        File.WriteAllLines(Saved + ".new", l); if (File.Exists(Saved)) File.Replace(Saved + ".new", Saved, null); else File.Move(Saved + ".new", Saved);
    }
    static string Wanted(string key) { return key == "FramerateCap" ? (Fps > 0 ? Fps.ToString() : null) : Low ? "1" : null; }
    public static bool Restoring { get { return before.Keys.Any(k => Wanted(k) == null); } }

    static string Find()
    {
        var dir = Config.TestLaunch != null ? Config.Data : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox");
        if (!Directory.Exists(dir)) return null;
        return Directory.GetFiles(dir, "GlobalBasicSettings_*.xml").Where(f => Regex.IsMatch(Path.GetFileName(f), @"^GlobalBasicSettings_\d+\.xml$")).OrderByDescending(f => int.Parse(Regex.Match(f, @"_(\d+)\.xml$").Groups[1].Value)).FirstOrDefault();
    }
    // Returns a reason if it couldn't be done. noneOpen: no Roblox is left that could write its low settings back.
    public static string Apply(bool noneOpen)
    {
        if (!Low && Fps == 0 && before.Count == 0) return null;
        for (int attempt = 0; ; attempt++)
            try
            {
                var file = Find(); if (file == null) return "Open Roblox once first, so it creates its settings";
                if ((File.GetAttributes(file) & FileAttributes.ReadOnly) != 0) return "Roblox's settings file is write-protected";
                string text = File.ReadAllText(file), now = text; bool missing = false;
                foreach (var k in Keys)
                {
                    var m = Regex.Match(now, "(<(int|token) name=\"" + k + "\">)(-?\\d+)(</\\2>)"); var want = Wanted(k);
                    if (!m.Success) { missing |= want != null; continue; }
                    if (want != null && !before.ContainsKey(k)) before[k] = m.Groups[3].Value;
                    if (want == null && !before.TryGetValue(k, out want)) continue;
                    now = now.Substring(0, m.Groups[3].Index) + want + now.Substring(m.Groups[3].Index + m.Groups[3].Length);
                }
                Save();                                                                   // first the old values, then the change
                if (now != text) { File.WriteAllText(file + ".new", now, new UTF8Encoding(false)); File.Replace(file + ".new", file, null); }
                if (noneOpen && Restoring) { foreach (var k in before.Keys.Where(k => Wanted(k) == null).ToList()) before.Remove(k); Save(); }
                return missing ? "This Roblox version keeps its settings in another way" : null;
            }
            catch (IOException ex) { if (attempt == 4) return ex.Message; Thread.Sleep(80); }
            catch (UnauthorizedAccessException ex) { if (attempt == 4) return ex.Message; Thread.Sleep(80); }      // also what a file in use can look like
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
    int Edge { get { return Caption / 5; } }
    Rectangle Picture { get { return new Rectangle(Edge, Edge, Width - 2 * Edge, Height - Caption - Edge); } }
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
        var g = e.Graphics; g.Clear(Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; var all = new RectangleF(0, 0, Width - 1, Height - 1); float round = Caption * .28f;
        Theme.Round(g, hover ? Theme.Hover : Theme.Card, all, round); if (hover) Theme.Outline(g, Theme.Accent, all, round, 2);
        using (var b = new SolidBrush(Color.Black)) g.FillRectangle(b, Picture);
        TextRenderer.DrawText(g, "Preview paused", Font, Picture, Theme.Dim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        int d = Caption * 3 / 5, top = Height - Caption, x = Edge + d + Caption / 4; var av = new Rectangle(Edge, top + (Caption - d) / 2, d, d);
        using (var b = new SolidBrush(Avatar)) g.FillEllipse(b, av);
        using (var f = new Font("Segoe UI Semibold", 9f)) TextRenderer.DrawText(g, Text.Length == 0 ? "" : Text.Substring(0, 1).ToUpper(), f, av, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix; int right = Math.Min(TextRenderer.MeasureText(Status, Font).Width + 4, (Width - x - Edge) * 2 / 3), left = Width - x - Edge - right;
        using (var f = new Font("Segoe UI Semibold", 10f)) TextRenderer.DrawText(g, Text, f, new Rectangle(x, top, left, Caption), Theme.Text, flags);
        TextRenderer.DrawText(g, Status, Font, new Rectangle(x + left, top, right, Caption), StatusColor, flags | TextFormatFlags.Right);
    }
}

class CardList : ListBox
{
    public CardList() { DoubleBuffered = true; DrawMode = DrawMode.OwnerDrawFixed; BorderStyle = BorderStyle.None; IntegralHeight = false; }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Win.SetWindowTheme(Handle, "DarkMode_Explorer", null); }     // dark scroll bar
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
    readonly Label address, emptyText, count, settingsTitle; readonly MemoryBar memory = new MemoryBar();
    readonly Switch swLow, swLive, swPhone, swMulti; readonly FlatBtn[] fps; readonly ToolTip tips = new ToolTip();
    readonly FlatBtn btnPop, btnShow, btnMin, btnClose, btnRename, btnRemove, btnGrid, btnWall, btnBack, btnReload, btnHome;
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly float scale;
    WebView2 web; int webToken; string notice; DateTime noticeUntil; bool turnedOff;

    PhoneView phone;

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
        MinimumSize = new Size(S(960), S(640));

        // ----- left: accounts -----
        var side = new TableLayoutPanel { Dock = DockStyle.Left, Width = S(342), BackColor = Theme.Side, ColumnCount = 1, Padding = new Padding(S(14)) };
        side.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var title = new Label { Text = "Accounts", AutoSize = true, Font = new Font("Segoe UI Semibold", 15f), Margin = new Padding(0) };
        count = Lbl(Theme.Green); count.Anchor = AnchorStyles.Right; count.Margin = new Padding(0, S(6), 0, 0);
        var head = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0, 0, 0, S(10)) };
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); head.Controls.Add(title, 0, 0); head.Controls.Add(count, 1, 0);
        var add = new FlatBtn("+  Add account", false, delegate { AddAccount(); }) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, S(10)) };
        list.Dock = DockStyle.Fill; list.BackColor = Theme.Side; list.ItemHeight = S(60); list.Margin = new Padding(0, 0, 0, S(10)); list.AccessibleName = "Account list";
        list.DrawItem += DrawCard;
        list.SelectedIndexChanged += delegate { ShowSelected(); RefreshState(); };
        // Clicking the card that is already selected doesn't count as a change, so leave the preview screen here.
        list.MouseUp += delegate(object o, MouseEventArgs e) { if (wall.Visible && list.SelectedIndex >= 0 && list.IndexFromPoint(e.Location) == list.SelectedIndex) { ShowSelected(); RefreshState(); } };

        btnShow = new FlatBtn("Show game", true, delegate { ShowGame(); });
        btnMin = new FlatBtn("Minimize", false, delegate { var g = SelectedGame(); if (g != null) { Park(g); ShowWall(); } });
        btnClose = new FlatBtn("Close game", false, delegate { CloseGame(); });
        btnPop = new FlatBtn("Pop out", false, delegate { var g = SelectedGame(); if (g != null) PopOut(g, true); });
        btnRename = new FlatBtn("Rename", false, delegate { RenameAccount(); });
        btnRemove = new FlatBtn("Remove", false, delegate { RemoveAccount(); });
        btnGrid = new FlatBtn("Arrange in grid", false, delegate { Arrange(); });
        swLow = new Switch("Low graphics", "Low graphics: off", delegate { RobloxSettings.Low = !RobloxSettings.Low; SettingsChanged(); });
        fps = new[] { 0, 15, 30, 60 }.Select(v =>
        {
            var b = new FlatBtn(v == 0 ? "Default" : v.ToString(), false, delegate { RobloxSettings.Fps = v; SettingsChanged(); }) { Tag = v, Fill = Theme.Side, Margin = new Padding(S(3), S(2), 0, S(2)), AccessibleName = v == 0 ? "FPS limit: Roblox default" : "FPS limit: " + v, Font = new Font("Segoe UI", 9f) };
            return b;
        }).ToArray();
        swLive = new Switch("Live previews", "Live previews: on", delegate { live = !live; EnforceParked(); Settle(2); RefreshState(); });
        swPhone = new Switch("Phone view", "Phone view: off", delegate { ShowPhone(); });
        swMulti = new Switch("Multi-Roblox", "Multi-Roblox is off", delegate { ToggleMulti(); });
        tips.SetToolTip(swLow, "Opens games with Roblox's lowest graphics. Less heat and lag. Applies to the next game you open.");
        foreach (var b in fps) tips.SetToolTip(b, "Highest frames per second. Applies to the next game you open.");
        tips.SetToolTip(swLive, "Off: hidden games are really minimized, which uses less power, and their pictures pause.");
        tips.SetToolTip(swPhone, "Watch your games from a phone on the same Wi-Fi."); tips.SetToolTip(swMulti, "Lets several Robloxes run at the same time.");

        Func<string, Label> section = delegate(string t) { var l = Lbl(Theme.Dim); l.Text = t; l.Font = new Font("Segoe UI Semibold", 9f); l.Margin = new Padding(S(2), S(4), 0, S(6)); return l; };
        var actions = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2, Margin = new Padding(0, 0, 0, S(6)) };
        var six = new[] { btnShow, btnMin, btnPop, btnRename, btnRemove, btnClose }; btnClose.Danger = btnRemove.Danger = true;
        for (int i = 0; i < 6; i++)
        {
            if (i < 3) actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100 / 3f));
            six[i].Dock = DockStyle.Fill; six[i].Margin = new Padding(i % 3 == 0 ? 0 : S(3), 0, i % 3 == 2 ? 0 : S(3), S(6)); actions.Controls.Add(six[i], i % 3, i / 3);
        }
        var speed = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 5, Margin = new Padding(0), Padding = new Padding(0, 0, S(6), 0) };
        speed.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); var speedLabel = Lbl(Theme.Text); speedLabel.Text = "FPS limit"; speedLabel.Anchor = AnchorStyles.Left; speedLabel.Margin = new Padding(S(9), 0, 0, 0); speed.Controls.Add(speedLabel, 0, 0);
        for (int i = 0; i < 4; i++) { speed.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); speed.Controls.Add(fps[i], i + 1, 0); }
        var box = new Box { Padding = new Padding(S(5)), Margin = new Padding(0, 0, 0, S(12)) }; foreach (var c in new Control[] { swLow, speed, swLive, swPhone, swMulti }) { box.RowStyles.Add(new RowStyle(SizeType.AutoSize)); box.Controls.Add(c); }
        memory.Height = S(30); memory.Margin = new Padding(S(2), 0, 0, 0);
        var rows = new Control[] { head, add, list, section("Selected account"), actions, settingsTitle = section("Settings"), box, memory };
        side.RowCount = rows.Length;
        for (int i = 0; i < rows.Length; i++)
        {
            side.RowStyles.Add(rows[i] == list ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
            side.Controls.Add(rows[i], 0, i);
        }

        // ----- right: browser -----
        btnWall = new FlatBtn("All games", false, delegate { ShowWall(); });
        btnBack = new FlatBtn("Back", false, delegate { if (Ready() && web.CoreWebView2.CanGoBack) web.CoreWebView2.GoBack(); });
        btnReload = new FlatBtn("Reload", false, delegate { if (Ready()) web.CoreWebView2.Reload(); });
        btnHome = new FlatBtn("Roblox home", false, delegate
        {
            if (Ready()) { web.CoreWebView2.Navigate(Config.Home); return; }
            var d = Docked(); if (d != null) Park(d);
            OpenBrowser(); RefreshState();
        });
        address = Lbl(Theme.Dim); address.Margin = new Padding(S(6), S(7), 0, 0); address.AutoEllipsis = true;
        btnWall.Glyph = "\uE8A9"; btnGrid.Glyph = "\uE80A"; btnBack.Glyph = "\uE72B"; btnReload.Glyph = "\uE72C"; btnHome.Glyph = "\uE80F"; btnHome.Margin = btnWall.Margin; btnGrid.Margin = new Padding(0, 0, S(18), 6);
        tips.SetToolTip(btnGrid, "Gives every game its own window, side by side.");
        var bar = Row(btnWall, btnGrid, btnBack, btnReload, btnHome, address); bar.Dock = DockStyle.Top; bar.WrapContents = false; bar.Padding = new Padding(S(14), S(12), S(10), S(6));
        browserHost.Dock = DockStyle.Fill; browserHost.BackColor = Theme.Main;
        empty.Dock = DockStyle.Fill;
        emptyText = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.Dim, Font = new Font("Segoe UI", 12f), UseMnemonic = false };
        empty.Controls.Add(emptyText); browserHost.Controls.Add(empty); browserHost.Controls.Add(wall);

        Controls.Add(browserHost); Controls.Add(bar); Controls.Add(side);

        LoadAccounts(); RobloxSettings.Load();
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
            if (phone != null) phone.Stop();
            DropBrowser(); DisableMulti();
        };
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); int on = 1, color = ColorTranslator.ToWin32(Theme.Side); Win.DwmSetWindowAttribute(Handle, 20, ref on, 4); Win.DwmSetWindowAttribute(Handle, 35, ref color, 4); }     // dark title bar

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
        var r = new Rectangle(e.Bounds.X, e.Bounds.Y, e.Bounds.Width - 1, e.Bounds.Height - S(6)); bool chosen = (e.State & DrawItemState.Selected) != 0; var mine = GameAt(e.Index);
        Theme.Round(g, chosen ? Theme.Selected : Theme.Card, r, S(9)); if (chosen) Theme.Outline(g, Theme.Accent, r, S(9), S(1) * 1.4f);
        var av = new Rectangle(r.X + S(10), r.Y + (r.Height - S(34)) / 2, S(34), S(34));
        using (var b = new SolidBrush(Theme.Avatar(e.Index))) g.FillEllipse(b, av);
        using (var f = new Font("Segoe UI Semibold", 11.5f)) TextRenderer.DrawText(g, name.Substring(0, 1).ToUpper(), f, av, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        if (mine != null || (a != null && a.Launching != null))          // dot on the picture: playing or starting
        {
            var dot = new Rectangle(av.Right - S(10), av.Bottom - S(10), S(12), S(12));
            using (var b = new SolidBrush(chosen ? Theme.Selected : Theme.Card)) g.FillEllipse(b, dot); dot.Inflate(-S(2), -S(2));
            using (var b = new SolidBrush(mine != null ? Theme.Green : Theme.Amber)) g.FillEllipse(b, dot);
        }
        int x = av.Right + S(10), w = r.Right - av.Right - S(18);
        var flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter;
        using (var f = new Font("Segoe UI Semibold", 10.5f)) TextRenderer.DrawText(g, name, f, new Rectangle(x, r.Y + S(6), w, S(22)), Theme.Text, flags);
        Color c; var s = Status(a, mine, out c);
        TextRenderer.DrawText(g, s, Font, new Rectangle(x, r.Y + S(28), w, S(20)), c, flags);
    }
    string Status(Account a, Game g, out Color c)
    {
        if (g != null) { c = Theme.Green; return (Win.IsIconic(g.Window) ? "Minimized" : g.Key == docked ? "Playing here" : inside.Contains(g.Key) ? "Running" : "In its own window") + "  ·  " + Theme.Memory(g.MemMB); }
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
        var problem = RobloxSettings.Apply(false); if (problem != null) Notice("Graphics settings not changed: " + problem);
        a.Launching = DateTime.Now;
        try
        {
            if (Config.TestLaunch != null) Process.Start(Config.TestLaunch, "game").Dispose();
            else { var p = Process.Start(new ProcessStartInfo(link) { UseShellExecute = true }); if (p != null) p.Dispose(); }
        }
        catch (Exception ex) { a.Launching = null; Tell("Roblox couldn't start: " + ex.Message); }
        RefreshState();
    }
    void SettingsChanged()
    {
        try { RobloxSettings.Save(); } catch (IOException) { } catch (UnauthorizedAccessException) { }      // Apply tries again
        Scan(); var problem = RobloxSettings.Apply(games.Count == 0); RefreshState();
        if (problem != null) Tell("Roblox's graphics settings couldn't be changed yet: " + problem + ".\n\nThis app tries again the next time you press Play.");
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
        swMulti.Set(on, "Multi-Roblox is " + (on ? "on" : "off"), !on); swLive.Set(live, "Live previews: " + (live ? "on" : "off"), false);
        if (RobloxSettings.Restoring && games.Count == 0 && accounts.All(a => a.Launching == null)) RobloxSettings.Apply(true);      // the last low-graphics game has closed
        swLow.Set(RobloxSettings.Low, "Low graphics: " + (RobloxSettings.Low ? "on" : "off"), false); foreach (var b in fps) b.Chosen = (int)b.Tag == RobloxSettings.Fps;
        settingsTitle.Text = RobloxSettings.Low || RobloxSettings.Fps > 0 ? "Settings  ·  graphics apply to the next game" : "Settings";
        count.Text = open.Count == 0 ? "" : open.Count + " playing";
        btnShow.Enabled = btnClose.Enabled = game != null; btnMin.Enabled = game != null && (game.Key == docked || !inside.Contains(game.Key)); btnWall.Enabled = open.Count > 0; btnPop.Enabled = game != null && inside.Contains(game.Key); btnRename.Enabled = btnRemove.Enabled = sel != null;
        btnGrid.Enabled = open.Count > 0; btnWall.Chosen = wall.Visible; SyncWall();
        btnBack.Enabled = Ready() && web.CoreWebView2.CanGoBack; btnReload.Enabled = Ready(); btnHome.Enabled = sel != null;
        var info = new Microsoft.VisualBasic.Devices.ComputerInfo(); double free = info.AvailablePhysicalMemory / 1073741824.0;
        memory.Text = free.ToString("0.0") + " GB memory free" + (free < 2 ? " (low)" : ""); memory.Used = 1 - info.AvailablePhysicalMemory / (double)info.TotalPhysicalMemory; memory.Invalidate(); memory.ForeColor = free < 2 ? Theme.Amber : Theme.Dim;
        SyncPhone(); ShowAddress(); list.Invalidate();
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
        int gap = S(16), cap = S(42), best = 1, bestW = 0;
        for (int c = 1; c <= open.Count; c++)
        {
            int r = (open.Count + c - 1) / c, tw = Math.Min((wall.Width - gap * (c + 1)) / c, ((wall.Height - gap * (r + 1)) / r - cap) * 4 / 3);
            if (tw > bestW) { bestW = tw; best = c; }
        }
        int w = Math.Max(S(90), Math.Min(bestW, S(720))), h = w * 3 / 4 + cap;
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

    // ---------- phone view ----------
    void SyncPhone()
    {
        if (phone != null && phone.TooManyWrongCodes) { StopPhone(); Notice("Phone view turned off: someone typed too many wrong codes"); }
        if (phone == null) return;
        Color c; phone.Update(Open().OrderBy(g => { int i = accounts.FindIndex(a => a.GameKey == g.Key); return i < 0 ? 999 : i; }).ToList(),
            g => { var a = accounts.FirstOrDefault(x => x.GameKey == g.Key); return a != null ? a.Name : "Other Roblox"; }, g => Status(null, g, out c));
    }
    void StopPhone() { if (phone != null) phone.Stop(); phone = null; swPhone.Set(false, "Phone view: off", false); }
    void ShowPhone()
    {
        if (phone == null)
        {
            try { phone = new PhoneView(); } catch (SocketException ex) { Tell("Phone view couldn't start: " + ex.Message); return; }
            swPhone.Set(true, "Phone view: on", false); SyncPhone();
        }
        var at = phone.Addresses();
        using (var f = new Form { Text = "Phone view", Font = Font, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, BackColor = Theme.Side, ForeColor = Theme.Text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(S(16)) })
        using (var big = new Font("Segoe UI Semibold", 17f))
        {
            var rows = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.TopDown, WrapContents = false, Location = new Point(S(16), S(12)) };
            Action<string, Font, Color> line = delegate(string t, Font font, Color color) { var l = Lbl(color); l.Text = t; l.Font = font; l.MaximumSize = new Size(S(440), 0); rows.Controls.Add(l); };
            if (at.Count == 0) line("This PC isn't connected to a home network right now.", Font, Theme.Amber);
            else line("1.  On your phone, use the same Wi-Fi as this PC and open this in the browser:", Font, Theme.Dim);
            foreach (var a in at) line(a, big, Theme.Text);
            line("2.  Type this code:", Font, Theme.Dim); line(phone.Code.Insert(3, " "), big, Theme.Green);
            line("If Windows asks about network access, choose Allow. If the phone can't open the page, that permission is usually missing.", Font, Theme.Dim);
            line("The phone can only watch. Anyone with this code on your network can watch too, until you turn this off or close the app.", Font, Theme.Dim);
            var ok = new FlatBtn("Done", true, null) { DialogResult = DialogResult.OK }; var off = new FlatBtn("Turn off", false, null) { DialogResult = DialogResult.Abort };
            var buttons = Row(ok, off); buttons.Dock = DockStyle.None; buttons.Margin = new Padding(0, S(10), 0, 0); rows.Controls.Add(buttons);
            f.Controls.Add(rows); f.AcceptButton = ok; f.CancelButton = ok;
            if (f.ShowDialog(this) == DialogResult.Abort) StopPhone();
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
