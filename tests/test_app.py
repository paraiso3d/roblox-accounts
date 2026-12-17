"""Drives the real RobloxAccounts.exe (docked games, parked games, wall of live previews) with a fake local site and
stand-in game windows. Usage: python test_app.py <RobloxAccounts.exe> <StandInGame.exe> <shot.ps1>
The stand-in must be built from StandInGame.cs, whose picture keeps changing."""
import ctypes as C, http.server, os, re, shutil, subprocess, sys, tempfile, threading, time, uuid
from ctypes import wintypes as W

EXE, GAME, SHOT = sys.argv[1:4]
OUT = os.path.dirname(os.path.abspath(sys.argv[0]))
u = C.WinDLL("user32", use_last_error=True)
u.SetProcessDPIAware()
PROC = C.WINFUNCTYPE(W.BOOL, W.HWND, W.LPARAM)
class MONITORINFO(C.Structure): _fields_ = [("size", W.DWORD), ("all", W.RECT), ("work", W.RECT), ("flags", W.DWORD)]
u.EnumWindows.argtypes = [PROC, W.LPARAM]; u.EnumChildWindows.argtypes = [W.HWND, PROC, W.LPARAM]
u.PostMessageW.argtypes = [W.HWND, W.UINT, W.WPARAM, W.LPARAM]
u.SendMessageW.argtypes = [W.HWND, W.UINT, W.WPARAM, C.c_void_p]; u.SendMessageW.restype = C.c_ssize_t
u.SetWindowPos.argtypes = [W.HWND, W.HWND, C.c_int, C.c_int, C.c_int, C.c_int, W.UINT]
u.NotifyWinEvent.argtypes = [W.DWORD, W.HWND, W.LONG, W.LONG]; u.NotifyWinEvent.restype = None
u.MonitorFromRect.argtypes = [C.POINTER(W.RECT), W.DWORD]; u.MonitorFromRect.restype = W.HANDLE
u.GetMonitorInfoW.argtypes = [W.HANDLE, C.POINTER(MONITORINFO)]
u.WindowFromPoint.argtypes = [W.POINT]; u.WindowFromPoint.restype = W.HWND
u.GetAncestor.argtypes = [W.HWND, W.UINT]; u.GetAncestor.restype = W.HWND
u.FindWindowW.argtypes = [W.LPCWSTR, W.LPCWSTR]; u.FindWindowW.restype = W.HWND
for f in (u.IsIconic, u.IsWindowVisible, u.IsWindowEnabled, u.IsHungAppWindow, u.SetForegroundWindow, u.GetDpiForWindow): f.argtypes = [W.HWND]
u.ShowWindowAsync.argtypes = [W.HWND, C.c_int]; u.GetWindowRect.argtypes = [W.HWND, C.POINTER(W.RECT)]
k = C.WinDLL("kernel32", use_last_error=True); k.OpenMutexW.restype = W.HANDLE; k.CloseHandle.argtypes = [W.HANDLE]

cmd = []; seen = []
class Site(http.server.BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def do_GET(self):
        who = (self.headers.get("Cookie") or "").replace("who=", "")
        self.send_response(200)
        if self.path == "/cmd":
            body = cmd.pop(0) if cmd else ""
            self.end_headers(); self.wfile.write(body.encode()); return
        if self.path == "/favicon.ico": self.end_headers(); return
        new = not who
        if new:
            who = uuid.uuid4().hex[:6]; self.send_header("Set-Cookie", f"who={who}; Max-Age=999999")
        seen.append((self.path, who, new))
        self.send_header("Content-Type", "text/html"); self.end_headers()
        self.wfile.write(f"""<body style="background:#222;color:#fff;font:24px Segoe UI"><h1>Test site, login {who}</h1><script>
setInterval(async()=>{{const c=await(await fetch('/cmd')).text(); if(c.startsWith('open ')) window.open(c.slice(5)); else if(c) location.href=c;}},300)</script>""".encode())

srv = http.server.ThreadingHTTPServer(("127.0.0.1", 0), Site); threading.Thread(target=srv.serve_forever, daemon=True).start()

# ---------- checks ----------
fails = 0; away = False     # away: the app window is meant to be minimized right now
def check(name, ok, info=""):      # info may be a function, called only on failure
    global fails; fails += not ok
    if ok: print("PASS", "", name, "" if callable(info) else info, flush=True); return
    info = str(info()) if callable(info) else str(info)
    if app and win and not away and u.IsIconic(win):
        info = "!! THE APP WINDOW IS MINIMIZED (maybe by the user; restoring it) !! " + info
        u.PostMessageW(win, 0x112, 0xF120, 0); time.sleep(1.5)
    print("FAIL", "", name, info, flush=True)
def until(fn, t=20):
    end = time.time() + t
    while time.time() < end:
        r = fn()
        if r: return r
        time.sleep(.2)
    return fn()
def ok(name, fn, info=None, t=10):  # waits for fn to become true
    r = bool(until(fn, t)); check(name, r, "" if r else info or state); return r

# ---------- windows ----------
def text(h): b = C.create_unicode_buffer(300); u.SendMessageW(h, 0x0D, 300, b); return b.value
def cls(h): b = C.create_unicode_buffer(200); u.GetClassNameW(h, b, 200); return b.value
def pid(h): p = W.DWORD(); u.GetWindowThreadProcessId(h, C.byref(p)); return p.value
def tops(p):
    r = []; u.EnumWindows(PROC(lambda h, l: r.append(h) or True if u.IsWindowVisible(h) and pid(h) == p else True), 0); return r
def kids(w): r = []; u.EnumChildWindows(w, PROC(lambda h, l: r.append(h) or True), 0); return r
def btn(w, t): return next((h for h in kids(w) if "BUTTON" in cls(h).upper() and text(h).replace("&", "") == t), None)   # not a label with the same text
def click(w, t, wait=.5):
    if not w: raise Exception(f"no window for {t!r}")
    h = until(lambda: btn(w, t), 3)
    if not h: raise Exception(f"no button {t!r}; have {[text(x) for x in kids(w)]}")
    if not until(lambda: u.IsWindowEnabled(h), 4): raise Exception(f"button {t!r} is disabled; {state()}")
    u.PostMessageW(h, 0xF5, 0, 0); time.sleep(wait)
def dialog(t=5): return until(lambda: next((h for h in tops(app.pid) if h != win and text(h)), None), t)
def answer(b): d = dialog(); click(d, b)
def name(button, value):
    click(win, button); d = dialog()
    if not d: raise Exception(f"{button!r} opened no window; {state()}")
    e = next(h for h in kids(d) if "EDIT" in cls(h).upper()); u.SendMessageW(e, 0x0C, 0, C.create_unicode_buffer(value)); click(d, "OK")
def lst(): return next((h for h in kids(win) if "LISTBOX" in cls(h).upper()), None)
def sel(): return u.SendMessageW(lst(), 0x188, 0, None)
def items(): return u.SendMessageW(lst(), 0x18B, 0, None)
def pick(i):
    lb = lst(); ih = u.SendMessageW(lb, 0x1A1, 0, None)
    pt = ((i * ih + ih // 2) << 16) | 60; u.PostMessageW(lb, 0x201, 1, pt); u.PostMessageW(lb, 0x202, 0, pt); time.sleep(.3)
def says(t): return any(t in text(h) for h in kids(win))
def on(b): return bool(u.IsWindowEnabled(btn(win, b)))
def syscmd(h, c): u.PostMessageW(h, 0x112, c, 0)
MIN, RESTORE, CLOSE = 0xF020, 0xF120, 0xF060

# ---------- games ----------
def games():
    out = subprocess.run(["tasklist", "/fi", f"imagename eq {os.path.basename(GAME)}", "/fo", "csv", "/nh"], capture_output=True, text=True).stdout
    return [int(l.split('","')[1]) for l in out.splitlines() if l.startswith('"')]
def gwin(p): return next(iter(tops(p)), None)
def rect(h): q = W.RECT(); u.GetWindowRect(h, C.byref(q)); return (q.left, q.top, q.right, q.bottom)
def size(h): r = rect(h); return r[2] - r[0], r[3] - r[1]
def monitor(h): r = rect(h); return u.MonitorFromRect(C.byref(W.RECT(*r)), 0)    # None when no part of it is on any screen
def mini(p): return bool(u.IsIconic(gwin(p)))
def visible(p): h = gwin(p); return bool(h) and not u.IsIconic(h) and bool(monitor(h))
def smallest(p):        # 816x638, in this process's pixels
    s = u.GetDpiForSystem() / (u.GetDpiForWindow(gwin(p)) or 96); return round(816 * s), round(638 * s)
def parked(p):          # live, off every screen, at its smallest size
    h = gwin(p)
    return bool(h) and not u.IsIconic(h) and not monitor(h) and all(abs(x - y) <= 2 for x, y in zip(size(h), smallest(p)))
def fullyon(p):         # whole window on one screen (Windows keeps a few invisible pixels around it)
    if not visible(p): return False
    i = MONITORINFO(); i.size = C.sizeof(i); u.GetMonitorInfoW(monitor(gwin(p)), C.byref(i)); g = rect(gwin(p))
    return g[0] >= i.all.left - 12 and g[1] >= i.all.top - 12 and g[2] <= i.all.right + 12 and g[3] <= i.all.bottom + 12
def inpane(p):          # inside the area right of the list and under the bar
    if not visible(p) or u.IsIconic(win): return False
    g, w, side = rect(gwin(p)), rect(win), rect(lst())
    return g[0] >= side[2] - 12 and g[1] > w[1] + 40 and g[2] <= w[2] + 12 and g[3] <= w[3] + 12
def above(a, b):        # is window a in front of b?
    o = []; u.EnumWindows(PROC(lambda h, l: o.append(h) or True), 0); return a in o and b in o and o.index(a) < o.index(b)
def play():
    old = games(); time.sleep(1); cmd.append("roblox-player:1+x"); n = until(lambda: [p for p in games() if p not in old], 12)
    if not n: cmd.clear(); raise Exception("Play started no game; " + state())
    mine.append(n[0]); until(lambda: gwin(n[0])); return n[0]
def kill(p): subprocess.run(["taskkill", "/f", "/pid", str(p)], capture_output=True)

# ---------- what the pane shows ----------
def browser(): return any("Chrome" in cls(h) for h in kids(win))
def wall(): return next((h for h in kids(win) if text(h) == "Game wall"), None)
def walled(): h = wall(); return bool(h) and bool(u.IsWindowVisible(h))
def docked(p): return inpane(p) and not walled() and not browser()
def onwall(*ps): return walled() and not browser() and all(parked(p) for p in ps)
def onbrowser(): return browser() and not walled()
KNOWN = {"Main", "Alt 1", "Big Main", "Alt One", "Other Roblox"}
def tiles(): h = wall(); return sorted(t for t in map(text, kids(h)) if t in KNOWN) if h else []
def tile(n): h = wall(); return next((x for x in kids(h) if text(x) == n), None) if h else None
def login(who, n): return len(seen) > n and seen[-1][1] == who and not seen[-1][2]     # a page opened since n, with that saved login

def state():
    if not app or not win or app.poll() is not None: return f"(app not running, exit code {app and app.poll()}) seen={len(seen)}"
    s = f"sel={sel()} items={items()} app={rect(win)}{' APP MINIMIZED' if u.IsIconic(win) else ''} wall={walled()} tiles={tiles()} browser={browser()} list={rect(lst())}"
    for p in mine:
        h = gwin(p); s += f" [game {p} " + (f"mini={mini(p)} parked={parked(p)} inpane={inpane(p)} {rect(h)}]" if h else "no window]")
    return s + f" seen={len(seen)}"

# ---------- taskbar, memory, pictures ----------
def ps1(f, *a): return subprocess.run(["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", os.path.join(OUT, f), *a], capture_output=True, text=True)
def taskbar(): return ps1("taskbar.ps1").stdout.strip()
def buttons():          # windows with a taskbar button; Windows may fold several into one button that says how many
    return sum(int((re.search(r"(\d+) running", b) or [0, 1])[1]) for b in taskbar().split("|") if b)
def barinfo(): return f"taskbar={taskbar()!r} {state()}"
def nobuttons(name): return ok(name, lambda: taskbar() == "", barinfo)
def mem():
    ps = f"$a={app.pid}; $ids=@($a); $all=Get-CimInstance Win32_Process; do {{ $n=$ids.Count; $ids=@($a)+@($all|?{{$ids -contains $_.ParentProcessId -and $_.Name -eq 'msedgewebview2.exe'}}|%{{$_.ProcessId}}) }} while ($ids.Count -ne $n); [int](($all|?{{$ids -contains $_.ProcessId}}|measure WorkingSetSize -Sum).Sum/1MB)"
    return int(subprocess.run(["powershell", "-NoProfile", "-Command", ps], capture_output=True, text=True).stdout.strip() or 0)
def shot(f): subprocess.run(["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", SHOT, "-Handle", str(win), "-Out", os.path.join(OUT, f)], capture_output=True)
def screenshot(f): ps1("screen.ps1", "-Handle", str(win), "-Out", os.path.join(OUT, f))
def covered(r):         # the window lying over any of five points of r if it isn't the app, else ""
    x, y, dx, dy = (r[0] + r[2]) // 2, (r[1] + r[3]) // 2, (r[2] - r[0]) // 2 - 1, (r[3] - r[1]) // 2 - 1
    for px, py in ((x, y), (x - dx, y - dy), (x + dx, y - dy), (x - dx, y + dy), (x + dx, y + dy)):
        t = u.GetAncestor(u.WindowFromPoint(W.POINT(px, py)), 2)
        if t != win:
            b = C.create_unicode_buffer(200); u.GetWindowTextW(W.HWND(t), b, 200); return f"{b.value!r} ({cls(W.HWND(t))}) at {px},{py}"
    return ""
def ontop(yes): u.SetWindowPos(win, W.HWND(-1 if yes else -2), 0, 0, 0, 0, 0x13)    # never activates it
def middle(h): l, t, r, b = rect(h); return l + (r - l) // 4, t + (b - t) // 4, r - (r - l) // 4, b - (b - t) // 4
def tap(n):             # click a tile; Windows Forms ignores a click on a covered control, so uncover it first
    h = until(lambda: walled() and tile(n), 5)
    if not h: raise Exception(f"no tile {n!r}; {state()}")
    if covered(middle(h)): ontop(True); ontop(False); time.sleep(.3)
    if covered(middle(h)): print("     note: tile", n, "is covered by", covered(middle(h)), flush=True)
    l, t, r, b = rect(h); pt = ((b - t) // 2 << 16) | ((r - l) // 2); u.PostMessageW(h, 0x201, 1, pt); u.PostMessageW(h, 0x202, 0, pt); time.sleep(.3)
def changed(a, b):      # share of sampled pixels that differ between two .bmp files
    with open(a, "rb") as f: a = f.read()
    with open(b, "rb") as f: b = f.read()
    at = int.from_bytes(a[10:14], "little"); bpp = a[28] // 8; pts = range(at, len(a) - 3, bpp * 5)
    return 0 if len(a) != len(b) else sum(any(abs(a[i + c] - b[i + c]) > 24 for c in range(3)) for i in pts) / max(1, len(pts))
def live(name, n, p):   # does the tile of parked game p really move?
    why = ""; files = [os.path.join(tempfile.gettempdir(), f"{lock}-{i}.bmp") for i in (1, 2)]
    try:
        for _ in range(3):
            h = until(lambda: walled() and tile(n), 5)
            if not h: why = f"no tile {n!r}"; continue
            ontop(True); time.sleep(.4); r = middle(h); before = parked(p), covered(r)
            e = ps1("tileshot.ps1", "-Rect", f"at {r[0]} {r[1]} {r[2] - r[0]} {r[3] - r[1]}", "-Out1", files[0], "-Out2", files[1], "-Gap", "700").stderr.strip()
            after = parked(p), covered(r)
            if e: why = e[:300]; continue
            part = changed(*files); why = f"changed pixels={part:.0%} area={r} (parked, covered by) before={before} after={after}"
            if part > .1 and before == after == (True, ""): check(name, True, f"({part:.0%} of the picture changed)"); return
        for i, f in enumerate(files):
            if os.path.exists(f): shutil.copy(f, os.path.join(OUT, f"out-tile-{i + 1}.bmp"))
        check(name, False, lambda: why + " " + state())
    finally:
        ontop(False)
        for f in files:
            if os.path.exists(f): os.remove(f)

# ---------- steps ----------
def locked():
    h = k.OpenMutexW(0x100000, False, lock + "A")
    if h: k.CloseHandle(h)
    return bool(h)
def start():
    global app, win
    win = None; app = subprocess.Popen([EXE, "--test-data", data, "--test-home", f"http://127.0.0.1:{srv.server_port}/home", "--test-launch", GAME, "--test-lock", lock])
    win = until(lambda: next((h for h in tops(app.pid) if text(h) == "Accounts Test"), None))
    if not win: raise Exception(f"the app showed no window (exit code {app.poll()})")
    until(lst, 5); time.sleep(1)
def need(p, i, other):  # get game p of account i docked, whatever an earlier failed check left behind
    if until(lambda: docked(p), 3): return
    pick(other); time.sleep(1); pick(i)
    if not until(lambda: docked(p), 10): raise Exception(f"can't get game {p} docked; {state()}")
def visit(i, other, who):   # the same for the browser of an account without a game
    n = len(seen); pick(i)
    if until(lambda: onbrowser() and login(who, n), 15): return
    pick(other); time.sleep(1.5); n = len(seen); pick(i)
    if not until(lambda: onbrowser() and login(who, n), 15): raise Exception(f"can't open the browser of account {i}; {state()}")
def gallery(): click(win, "All games")
def activate(p):        # what Alt+Tab does: really bring it to the front
    h = gwin(p); me = k.GetCurrentThreadId(); u.GetForegroundWindow.restype = W.HWND
    for _ in range(5):
        t = u.GetWindowThreadProcessId(u.GetForegroundWindow(), None); u.AttachThreadInput(me, t, True); u.keybd_event(0xE8, 0, 0, 0); u.keybd_event(0xE8, 0, 2, 0); u.SetForegroundWindow(h); u.AttachThreadInput(me, t, False)
        if until(lambda: u.GetForegroundWindow() == h, .5): return
    print("      (Windows did not let the test bring the game to the front)")
def accounts():
    with open(os.path.join(data, "accounts.txt"), encoding="utf-8-sig") as f: return f.read()

app = win = None; mine = []; hid = other = None
if games() or u.FindWindowW(None, "Accounts Test"):
    print("Another test run (stand-in game or 'Accounts Test' window) is still open. Nothing was started."); sys.exit(2)
data = tempfile.mkdtemp(prefix="acct"); lock = "AcctTest" + uuid.uuid4().hex[:6]
try:
    # ----- accounts and browser -----
    start(); check("opens", bool(win)); ok("Multi-Roblox on by itself", locked)
    check("no wall when nothing is open", not walled(), state); check("'Minimize all' is gone", not btn(win, "Minimize all"))
    check("'All games' and 'Live previews: on' are there", btn(win, "All games") and btn(win, "Live previews: on"), lambda: [text(h) for h in kids(win)])
    name("+  Add account", "Main"); ok("first account loads site", lambda: len(seen) == 1, t=20)
    name("+  Add account", "Alt 1"); ok("second account loads site", lambda: len(seen) == 2, t=20)
    if len(seen) < 2: raise Exception("the accounts' browsers didn't load; " + state())
    a, b = seen[0][1], seen[1][1]; check("separate logins", a != b and seen[1][2], seen)
    time.sleep(1); cmd.append("https://example.com/"); ok("outside site blocked", lambda: says("Blocked example.com"), t=5)

    # ----- docking -----
    m1 = mem(); g1 = play(); ok("new game opens inside the app", lambda: docked(g1) and above(gwin(g1), win))
    ok("browser and wall are gone while playing", lambda: not browser() and not walled())
    m2 = [m1]; ok("that frees memory", lambda: m2.__setitem__(0, mem()) or m2[0] < m1, lambda: f"{m1} MB -> {m2[0]} MB", 15); print(f"     {m1} MB -> {m2[0]} MB")
    nobuttons("no taskbar button while inside"); shot("out-inside.png"); screenshot("out-inside-screen.png")
    home = r = rect(win); u.SetWindowPos(win, None, r[0] - 60, r[1] + 30, 0, 0, 0x15)
    ok("game moves along with the app", lambda: rect(win)[0] == r[0] - 60 and docked(g1) and rect(gwin(g1))[2] > rect(win)[2] - 20)
    r = rect(win); u.SetWindowPos(win, None, r[0], r[1], r[2] - r[0] + 80, r[3] - r[1] + 40, 0x14)
    ok("game resizes along with the app", lambda: docked(g1) and rect(gwin(g1))[2] > rect(win)[2] - 20)
    u.SetWindowPos(win, None, home[0], home[1], home[2] - home[0], home[3] - home[1], 0x14); until(lambda: docked(g1), 5)
    away = True; syscmd(win, MIN); ok("minimizing the app takes the game off the screen", lambda: u.IsIconic(win) and gwin(g1) and not visible(g1))
    syscmd(win, RESTORE); ok("restoring the app puts it back in the pane", lambda: not u.IsIconic(win) and docked(g1)); away = False

    # ----- parking and the wall -----
    need(g1, 1, 0); syscmd(gwin(g1), MIN); ok("game's own minimize button parks it and shows the wall", lambda: onwall(g1))
    ok("the wall has that game's tile", lambda: tiles() == ["Alt 1"]); nobuttons("a parked game has no taskbar button")
    time.sleep(2); check("it stays parked", onwall(g1), state); live("the tile is live", "Alt 1", g1)
    tap("Alt 1"); ok("clicking the tile docks its game", lambda: docked(g1) and sel() == 1); ok("in front of the app", lambda: above(gwin(g1), win))
    need(g1, 1, 0); click(win, "Minimize"); ok("the Minimize button parks it and shows the wall", lambda: onwall(g1))
    click(win, "Show game"); ok("Show game brings it back inside", lambda: docked(g1))
    need(g1, 1, 0); gallery(); ok("All games parks it and shows the wall", lambda: onwall(g1))
    pick(1); ok("choosing the already selected account leaves the wall for its game", lambda: docked(g1))
    need(g1, 1, 0); n = len(seen); pick(0); ok("choosing an account without a game parks the docked one", lambda: parked(g1) and not walled())
    ok("and opens that account's own login", lambda: onbrowser() and login(a, n), t=20)
    gallery(); ok("All games replaces the browser with the wall", lambda: onwall(g1) and tiles() == ["Alt 1"])
    n = len(seen); pick(0); r = ok("choosing the already selected account leaves the wall for its browser", lambda: onbrowser() and login(a, n), t=20)
    if not r: visit(0, 1, a)

    # ----- two games -----
    g2 = play(); ok("second game docks, the first stays parked", lambda: docked(g2) and parked(g1)); check("both are running", sorted(games()) == sorted([g1, g2]), games)
    pick(1); ok("one click switches games", lambda: docked(g1) and parked(g2)); need(g1, 1, 0)
    gallery(); ok("the wall shows both games, once each, under their names", lambda: onwall(g1, g2) and tiles() == ["Alt 1", "Main"])
    nobuttons("neither has a taskbar button"); live("first game's tile is live", "Alt 1", g1); live("second game's tile is live", "Main", g2)
    ontop(True); time.sleep(.4); screenshot("out-wall-screen.png"); ontop(False)
    tap("Main"); ok("a tile selects its own account", lambda: docked(g2) and sel() == 0 and parked(g1)); need(g2, 0, 1)

    # ----- live previews off and on -----
    click(win, "Live previews: on"); ok("the button now says off", lambda: btn(win, "Live previews: off") and not btn(win, "Live previews: on"))
    ok("off really minimizes the parked game, not the docked one", lambda: mini(g1) and docked(g2))
    gallery(); ok("off: All games minimizes the docked game too", lambda: walled() and not browser() and mini(g1) and mini(g2))
    time.sleep(2); check("off: their tiles stay", walled() and mini(g1) and mini(g2) and tiles() == ["Alt 1", "Main"], state); nobuttons("off: no taskbar buttons")
    tap("Alt 1"); ok("off: a tile still docks its game", lambda: docked(g1) and sel() == 1 and mini(g2)); need(g1, 1, 0)
    u.ShowWindowAsync(gwin(g2), 9); time.sleep(.5); activate(g2); ok("off: Alt+Tab docks a minimized game", lambda: docked(g2) and sel() == 0 and mini(g1)); need(g2, 0, 1)
    gallery(); until(lambda: mini(g2), 5); click(win, "Live previews: off"); ok("on again: the button says so", lambda: btn(win, "Live previews: on") and not btn(win, "Live previews: off"))
    ok("on again: both are parked live off-screen", lambda: onwall(g1, g2)); nobuttons("on again: no taskbar buttons"); live("on again: the tile is live", "Alt 1", g1)

    # ----- Alt+Tab, Pop out, dragging, grid -----
    activate(g1); ok("Alt+Tab to a parked game docks it", lambda: docked(g1) and sel() == 1 and parked(g2))
    need(g1, 1, 0); activate(g2); ok("Alt+Tab swaps it with the docked one", lambda: docked(g2) and sel() == 0 and parked(g1))
    pick(1); need(g1, 1, 0); click(win, "Pop out"); ok("Pop out gives its own window", lambda: visible(g1) and not inpane(g1) and not on("Pop out"))
    ok("with a taskbar button, the parked game has none", lambda: buttons() == 1, barinfo); check("the parked game stays parked", parked(g2), state)
    gallery(); ok("a popped-out game has a tile and keeps its window", lambda: onwall(g2) and tiles() == ["Alt 1", "Main"] and visible(g1))
    syscmd(gwin(g1), MIN); ok("minimizing a popped-out game parks it", lambda: parked(g1)); nobuttons("and drops its taskbar button")
    pick(0); time.sleep(1); pick(1); need(g1, 1, 0); time.sleep(2.5)
    for _ in range(3):      # the app may be putting the game in place at that very moment
        u.SetWindowPos(gwin(g1), None, 5, 5, 0, 0, 0x15); u.NotifyWinEvent(0xB, gwin(g1), 0, 0)
        if until(lambda: rect(gwin(g1))[:2] == (5, 5) and not on("Pop out"), 3): break
    time.sleep(1); check("dragging it out pops it out", rect(gwin(g1))[:2] == (5, 5) and not on("Pop out"), state); ok("with a taskbar button", lambda: buttons() == 1, barinfo)
    click(win, "Arrange in grid"); ok("grid shows both on screen", lambda: fullyon(g1) and fullyon(g2) and rect(gwin(g1))[:2] != rect(gwin(g2))[:2])
    ok("both with a taskbar button", lambda: buttons() == 2, barinfo); check("grid keeps the browser closed", not browser(), state)
    syscmd(gwin(g1), MIN); ok("minimizing one grid window parks only that one", lambda: parked(g1) and fullyon(g2))
    syscmd(gwin(g2), MIN); ok("then the other", lambda: parked(g1) and parked(g2)); nobuttons("and no taskbar buttons are left")

    # ----- closing games, leftovers, Roblox started elsewhere -----
    pick(1); time.sleep(1); pick(0); need(g2, 0, 1); click(win, "Close game"); answer("No"); time.sleep(1); check("Close, No keeps it", g2 in games(), state)
    n = len(seen); click(win, "Close game"); answer("Yes"); ok("Close, Yes closes only that one", lambda: g2 not in games() and g1 in games())
    ok("closing a game goes back to the others on the wall", lambda: onwall(g1) and tiles() == ["Alt 1"], t=10)
    hid = subprocess.Popen([GAME, "hidden"]); ok("leftover Roblox closed by itself", lambda: hid.poll() is not None, t=15); check("without touching the real game", g1 in games() and parked(g1), state)
    other = subprocess.Popen([GAME, "game"]); mine.append(other.pid); ok("a game opened elsewhere is listed", lambda: gwin(other.pid) and items() == 3)
    gallery(); ok("and has a tile", lambda: walled() and tiles() == ["Alt 1", "Other Roblox"])
    tap("Other Roblox"); ok("its tile docks it", lambda: docked(other.pid) and sel() == 2 and parked(g1))
    gallery(); ok("it parks like the others", lambda: onwall(g1, other.pid)); live("its tile is live", "Other Roblox", other.pid)
    other.kill(); ok("it leaves the list when closed", lambda: items() == 2); gallery(); ok("and the wall", lambda: walled() and tiles() == ["Alt 1"])
    check("the app keeps running", app.poll() is None and not u.IsHungAppWindow(win))

    # ----- renaming -----
    pick(1); time.sleep(1); visit(0, 1, a); name("Rename", "Big Main"); ok("rename saved", lambda: "Big Main" in accounts() and "Alt 1" in accounts(), accounts)
    pick(1); need(g1, 1, 0); name("Rename", "Alt One"); ok("renaming while playing", lambda: "Alt One" in accounts() and docked(g1), lambda: accounts() + state())
    gallery(); ok("the tile follows the new name", lambda: tiles() == ["Alt One"])

    # ----- closing and reopening the app -----
    visit(0, 1, a); g3 = play(); ok("game for the closing test docks", lambda: docked(g3) and parked(g1))
    syscmd(win, CLOSE); answer("No"); time.sleep(1); check("warns before closing while playing", app.poll() is None and g1 in games() and g3 in games(), state)
    gs = lambda: f"app exit code={app.poll()} " + " ".join(f"[{p} mini={mini(p)} {rect(gwin(p))}]" for p in (g1, g3)) + f" taskbar={taskbar()!r}"     # works without the app
    syscmd(win, CLOSE); answer("Yes"); ok("closes, games stay", lambda: app.poll() is not None and {g1, g3} <= set(games()), gs)
    ok("both games are back fully on-screen", lambda: fullyon(g1) and fullyon(g3), gs); ok("both with a taskbar button", lambda: buttons() == 2, gs)
    names = ["Alt One", "Big Main"]; n = len(seen); start(); ok("with games open the app starts on the wall", lambda: walled() and not browser())
    ok("and still knows whose games they are", lambda: tiles() == names); check("no browser was opened", len(seen) == n, seen)
    tap("Big Main"); ok("a tile docks the right one", lambda: docked(g3) and sel() == 0); ok("Close game works for it", lambda: on("Close game"))
    pick(1); ok("so does the list", lambda: docked(g1) and parked(g3)); gallery(); ok("both are parked again", lambda: onwall(g1, g3))

    app.kill(); app.wait(); time.sleep(2); check("app killed: parked games stay alive off-screen", parked(g1) and parked(g3), gs)
    n = len(seen); start(); ok("started again it shows the wall with their tiles", lambda: onwall(g1, g3) and tiles() == names); check("again without a browser", len(seen) == n, seen)
    nobuttons("still no taskbar buttons"); live("the tile is live again", "Alt One", g1)
    tap("Alt One"); ok("a parked game docks again", lambda: docked(g1) and sel() == 1 and parked(g3)); need(g1, 1, 0)
    gallery(); ok("and parks again", lambda: onwall(g1, g3)); tap("Big Main"); ok("so does the other, under its own account", lambda: docked(g3) and sel() == 0 and parked(g1))
    syscmd(win, CLOSE); until(lambda: app.poll() is not None or dialog(.1), 6)      # it asks only while it holds the Multi-Roblox lock
    if app.poll() is None: answer("Yes")
    ok("closing after that brings both back on-screen", lambda: app.poll() is not None and fullyon(g1) and fullyon(g3), gs)
    kill(g1); kill(g3); until(lambda: not games(), 10); n = len(seen)

    # ----- no games: browser, logins kept, remove -----
    start(); ok("without games the app starts on the first account's browser", lambda: onbrowser() and sel() == 0 and len(seen) > n, t=20)
    ok("still signed in after restart", lambda: login(a, n), lambda: seen); n = len(seen); pick(1); ok("the other login is kept too", lambda: login(b, n), lambda: seen, 20)
    visit(0, 1, a); ids = [l.split("\t")[0] for l in accounts().splitlines()]; time.sleep(1); click(win, "Remove"); answer("Yes")
    ok("Remove deletes only that login", lambda: not os.path.exists(os.path.join(data, ids[0])) and os.path.exists(os.path.join(data, ids[1])), lambda: os.listdir(data), 15)
    ok("and only that account", lambda: ids[0] not in accounts() and ids[1] in accounts() and items() == 1)
    syscmd(win, CLOSE); ok("exits cleanly", lambda: app.poll() is not None); ok("Multi-Roblox lock released", lambda: not locked())
except Exception as e:
    fails += 1; print("ERROR", type(e).__name__, e, "line", e.__traceback__.tb_lineno, flush=True)
    try: print("    ", state(), flush=True)
    except Exception as e2: print("     no state:", e2)
    if app and app.poll() is None and win: shot("out-error.png"); screenshot("out-error-screen.png")
finally:
    if app and app.poll() is None: app.kill()
    for p in (hid, other):
        if p and p.poll() is None: p.kill()
    for p in games(): kill(p)       # none were open when this test started
    time.sleep(2); shutil.rmtree(data, ignore_errors=True)
print("Failures:", fails); sys.exit(1 if fails else 0)
