"""Checks low graphics and the FPS limit with a made-up Roblox settings file and stand-in games, never the real ones.
Usage: python test_graphics.py <RobloxAccounts.exe> <StandInGame.exe>"""
import ctypes as C, http.server, os, re, shutil, stat, subprocess, sys, tempfile, threading, time, uuid
from ctypes import wintypes as W
EXE, GAME = sys.argv[1:3]; NAME = os.path.basename(GAME)
u = C.WinDLL("user32"); u.SetProcessDPIAware(); PROC = C.WINFUNCTYPE(W.BOOL, W.HWND, W.LPARAM)
u.EnumWindows.argtypes = [PROC, W.LPARAM]; u.EnumChildWindows.argtypes = [W.HWND, PROC, W.LPARAM]; u.PostMessageW.argtypes = [W.HWND, W.UINT, W.WPARAM, W.LPARAM]
u.SendMessageW.argtypes = [W.HWND, W.UINT, W.WPARAM, C.c_void_p]; u.SendMessageW.restype = C.c_ssize_t
fails = 0
def check(name, ok, info=""):
    global fails; fails += not ok; print("PASS" if ok else "FAIL", "", name, "" if ok else info, flush=True)
def until(f, t=12):
    end = time.time() + t
    while time.time() < end:
        r = f()
        if r: return r
        time.sleep(.1)
    return f()
def text(h): b = C.create_unicode_buffer(400); u.SendMessageW(h, 0x0D, 400, b); return b.value
def tops(p):
    r = []
    def cb(h, l):
        q = W.DWORD(); u.GetWindowThreadProcessId(h, C.byref(q))
        if q.value == p and u.IsWindowVisible(h): r.append(h)
        return True
    u.EnumWindows(PROC(cb), 0); return r
def kids(w): r = []; u.EnumChildWindows(w, PROC(lambda h, l: r.append(h) or True), 0); return r
def has(t): return next((h for h in kids(win) if text(h).replace("&", "") == t), None)
def press(t): h = until(lambda: has(t)); u.PostMessageW(h, 0xF5, 0, 0); time.sleep(.6)
def dialog(): return next((h for h in tops(app.pid) if h != win), None)
def dismiss():
    d = until(dialog, 5); words = " ".join(text(h) for h in kids(d)) if d else ""
    if d: u.PostMessageW(d, 0x10, 0, 0); until(lambda: not dialog(), 5)
    return words
def games(): o = subprocess.run(["tasklist", "/fi", f"imagename eq {NAME}", "/fo", "csv", "/nh"], capture_output=True, text=True).stdout; return [int(l.split('","')[1]) for l in o.splitlines() if l.startswith('"')]
def kill(p): subprocess.run(["taskkill", "/f", "/pid", str(p)], capture_output=True)
if games(): print("A stand-in game is already open. Nothing was started."); sys.exit(2)

cmd = []
class Site(http.server.BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def do_GET(self):
        self.send_response(200); self.send_header("Content-Type", "text/html"); self.end_headers()
        self.wfile.write((cmd.pop(0) if cmd else "").encode() if self.path == "/cmd" else b"<script>setInterval(async()=>{const c=await(await fetch('/cmd')).text();if(c)location.href=c},300)</script>")
srv = http.server.ThreadingHTTPServer(("127.0.0.1", 0), Site); threading.Thread(target=srv.serve_forever, daemon=True).start()
XML = '<roblox version="4">\n\t<Item class="UserGameSettings">\n\t\t<Properties>\n\t\t\t<int name="FramerateCap">%s</int>\n\t\t\t<int name="GraphicsQualityLevel">%s</int>\n\t\t\t<float name="MasterVolume">0.4</float>\n\t\t\t<token name="SavedQualityLevel">%s</token>\n\t\t\t<string name="Other">FramerateCap 99 é</string>\n\t\t</Properties>\n\t</Item>\n</roblox>\n'
MINE, LOW = (-1, 14, 7), (30, 1, 1)
data = tempfile.mkdtemp(prefix="gfx"); F = os.path.join(data, "GlobalBasicSettings_13.xml"); STUDIO = os.path.join(data, "GlobalBasicSettings_13_Studio.xml"); OLD = os.path.join(data, "GlobalBasicSettings_9.xml"); lock = "Gfx" + uuid.uuid4().hex[:6]
def put(v, f=None): open(f or F, "w", encoding="utf-8", newline="").write(XML % v)
def now(f=None):
    try: return open(f or F, encoding="utf-8", newline="").read()
    except OSError: return ""
def notes():             # the app may be saving it at this very moment
    try: return open(os.path.join(data, "settings.txt")).read()
    except OSError: return "Cap Quality"
def start():
    global app, win
    app = subprocess.Popen([EXE, "--test-data", data, "--test-home", f"http://127.0.0.1:{srv.server_port}/", "--test-launch", GAME, "--test-lock", lock]); win = until(lambda: next((h for h in tops(app.pid) if text(h) == "Accounts Test"), None)); time.sleep(2.5)
def stop():
    u.PostMessageW(win, 0x10, 0, 0); time.sleep(.8)
    for t in tops(app.pid):
        for h in kids(t):
            if text(h).replace("&", "") == "Yes": u.PostMessageW(h, 0xF5, 0, 0)
    until(lambda: app.poll() is not None, 8)
def play(): old = games(); cmd.append("roblox-player:1+x"); n = until(lambda: [p for p in games() if p not in old], 15); return n[0] if n else 0
app = None
try:
    open(os.path.join(data, "accounts.txt"), "w", newline="", encoding="utf-8").write(f"{uuid.uuid4().hex}\tMain\r\n"); put(MINE); put(MINE, STUDIO); put(MINE, OLD)
    start(); check("nothing changes by itself", now() == XML % MINE and has("Low graphics: off"))
    press("Low graphics: off"); check("low graphics changes only the two quality values", now() == XML % (-1, 1, 1) and has("Low graphics: on"), now())
    press("30"); check("30 FPS is added", now() == XML % LOW, now()); press("60"); check("another limit", now() == XML % (60, 1, 1), now()); press("30")
    check("Roblox Studio's and older settings are left alone", now(STUDIO) == now(OLD) == XML % MINE)
    put(MINE); g = play(); check("set again right before Play, if another game wrote its own back", g and now() == XML % LOW, now())
    stop(); start(); check("remembered after reopening the app", has("Low graphics: on") and now() == XML % LOW)
    press("Low graphics: on"); press("Default"); check("turning it off puts your own values back", now() == XML % MINE, now())
    put(LOW); kill(g); check("and again after the last low game wrote its values", bool(until(lambda: now() == XML % MINE, 12)), now())
    saved = until(lambda: "Cap" not in notes(), 6); check("old values are then forgotten", bool(saved))
    put((144, 20, 10)); press("15"); check("your new own values count next time", now() == XML % (15, 20, 10), now()); press("Default"); check("and come back", now() == XML % (144, 20, 10), now())
    os.chmod(F, stat.S_IREAD); press("Low graphics: off"); d = dismiss(); check("write-protected file: says so and leaves it", "write-protected" in d and now() == XML % (144, 20, 10), d); os.chmod(F, stat.S_IWRITE)
    g = play(); check("works on the next Play", now() == XML % (144, 1, 1), now()); press("Low graphics: on"); kill(g); until(lambda: not games()); until(lambda: "Quality" not in notes(), 10)
    check("own values back", now() == XML % (144, 20, 10), now())
    for f in (F, STUDIO, OLD): os.remove(f)
    press("Low graphics: off"); d = dismiss(); check("Roblox never opened before: says so", "Open Roblox once" in d, d); g = play(); check("and Play still works", bool(g)); check("no file is made up", not os.path.exists(F))
    check("nothing left behind", not [f for f in os.listdir(data) if f.endswith(".new")], os.listdir(data))
finally:
    for p in games(): kill(p)
    if app and app.poll() is None: app.kill()
    time.sleep(1.5); shutil.rmtree(data, ignore_errors=True)
print("Failures:", fails)
