"""Checks phone view with stand-in games, on this PC only (127.0.0.1), never real Roblox.
Usage: python test_phone.py <RobloxAccounts.exe> <StandInGame.exe> [--hold]   (--hold keeps it open to look at the page)"""
import ctypes as C, http.client, os, re, shutil, socket, subprocess, sys, tempfile, time, uuid
from ctypes import wintypes as W
EXE, GAME = sys.argv[1:3]
u = C.WinDLL("user32"); u.SetProcessDPIAware(); PROC = C.WINFUNCTYPE(W.BOOL, W.HWND, W.LPARAM)
u.EnumWindows.argtypes = [PROC, W.LPARAM]; u.EnumChildWindows.argtypes = [W.HWND, PROC, W.LPARAM]; u.PostMessageW.argtypes = [W.HWND, W.UINT, W.WPARAM, W.LPARAM]
u.SendMessageW.argtypes = [W.HWND, W.UINT, W.WPARAM, C.c_void_p]; u.SendMessageW.restype = C.c_ssize_t
fails = 0
def check(name, ok, info=""):
    global fails; fails += not ok; print("PASS" if ok else "FAIL", "", name, "" if ok else info, flush=True)
def until(f, t=15):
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
def press(w, start): h = until(lambda: next((h for h in kids(w) if text(h).startswith(start) and u.IsWindowEnabled(h)), None), 8); u.PostMessageW(h, 0xF5, 0, 0)
def window(t): return next((h for h in tops(app.pid) if text(h) == t), None)
def rect(h): r = W.RECT(); u.GetWindowRect(h, C.byref(r)); return r
PORT = 8765
def ask(path, method="GET", body=None, cookie=None, **head):
    c = http.client.HTTPConnection("127.0.0.1", PORT, timeout=8)
    if cookie: head["Cookie"] = cookie
    try:
        c.request(method, path, body, head); r = c.getresponse(); return r.status, r.read(), dict(r.getheaders())
    except (OSError, http.client.HTTPException) as e: return 0, repr(e).encode(), {}
    finally: c.close()
def closed(): s = socket.socket(); s.settimeout(2); r = s.connect_ex(("127.0.0.1", PORT)); s.close(); return r != 0
def open_dialog():
    press(win, "Phone view:"); d = until(lambda: window("Phone view")); t = [text(h) for h in kids(d)]
    m = [x for x in t if re.fullmatch(r"\d{3} \d{3}", x)]; a = [x for x in t if x.startswith("http://")]
    return d, (m or [""])[0].replace(" ", ""), a
def login(code): return ask("/login", "POST", code)
def raw(data, wait=8):
    s = socket.create_connection(("127.0.0.1", PORT), 5); s.settimeout(wait); t = time.time()
    try: s.sendall(data); got = s.recv(4096)
    except OSError as e: got = repr(e).encode()
    s.close(); return got, time.time() - t
def cpu(): return float(subprocess.run(["powershell", "-NoProfile", "-Command", f"(Get-Process -Id {app.pid}).CPU.ToString([cultureinfo]::InvariantCulture)"], capture_output=True, text=True).stdout)

if not closed(): print("Port 8765 is in use, so phone view is already on somewhere. Nothing was started."); sys.exit(2)
data = tempfile.mkdtemp(prefix="phone"); games = [subprocess.Popen([GAME, "game"]) for _ in range(2)]; app = None
try:
    with open(os.path.join(data, "accounts.txt"), "w", newline="", encoding="utf-8") as f: f.write(f"{uuid.uuid4().hex}\tMain\r\n")
    until(lambda: all(tops(g.pid) for g in games))
    for g in games: u.ShowWindowAsync(tops(g.pid)[0], 6)     # minimized games are taken inside when the app starts
    time.sleep(1)
    app = subprocess.Popen([EXE, "--test-data", data, "--test-home", "http://127.0.0.1:9/", "--test-launch", GAME, "--test-lock", "Phone" + uuid.uuid4().hex[:6]])
    win = until(lambda: window("Accounts Test")); check("app opens", bool(win)); time.sleep(3)
    check("off by default", closed())
    d, code, at = open_dialog(); check("shows address and 6-digit code", at == ["http://127.0.0.1:8765"] and len(code) == 6, (at, [text(h) for h in kids(d)]))
    press(d, "Done"); until(lambda: not window("Phone view"))
    if "--hold" in sys.argv:
        print("CODE", code, flush=True); stop = os.path.join(os.path.dirname(os.path.abspath(__file__)), "stop.tmp")
        until(lambda: os.path.exists(stop), 400); os.path.exists(stop) and os.remove(stop); raise SystemExit
    s, b, h = ask("/"); check("page opens", s == 200 and b"6-digit code" in b, (s, b[:200])); check("page itself gives nothing away", code.encode() not in b and b"Other Roblox" not in b)
    check("page can't be framed or cached", h.get("X-Frame-Options") == "DENY" and h.get("Cache-Control") == "no-store", h)
    for p in ("/games", "/small/1", "/big/1", "/nothing"): check(f"no code: {p} refused", ask(p)[0] == 401)
    check("made-up cookie refused", ask("/games", cookie="watch=" + "A" * 64)[0] == 401)
    bad = "%06d" % ((int(code) + 1) % 1000000)
    check("wrong, empty and odd codes refused", [login(x)[0] for x in (bad, "", "code=" + code, code + "0")] == [403] * 4)
    check("other website can't sign in", ask("/login", "POST", code, Origin="http://evil.example")[0] == 403); check("site name instead of number refused", ask("/", Host="evil.example:8765")[0] == 403)
    check("fifth wrong code", login(bad)[0] == 403); check("then even the right code must wait", login(code)[0] == 429); time.sleep(2.3)
    s, b, h = login(code); ck = h.get("Set-Cookie", ""); check("right code works", s == 200 and "HttpOnly" in ck and "SameSite=Strict" in ck, (s, b, ck)); ck = ck.split(";")[0]
    import json; s, b, h = ask("/games", cookie=ck); gs = json.loads(b) if s == 200 else []; check("lists both games", [g["name"] for g in gs] == ["Other Roblox"] * 2 and all("Running" in g["status"] for g in gs), b)
    check("games are hidden beside the screen", all(rect(tops(g.pid)[0]).left >= u.GetSystemMetrics(78) for g in games))
    for g in gs:
        pics = []
        for _ in range(3): pics.append(ask(f"/small/{g['id']}", cookie=ck)); time.sleep(.5)
        check(f"game {g['id']} live picture", all(p[0] == 200 and p[1][:2] == b"\xff\xd8" and len(p[1]) > 1500 for p in pics) and len({p[1] for p in pics}) == 3, [(p[0], len(p[1])) for p in pics])
        s, b, h = ask(f"/big/{g['id']}", cookie=ck); check(f"game {g['id']} big picture", s == 200 and b[:2] == b"\xff\xd8", s)
    check("unknown game and odd paths", [ask(p, cookie=ck)[0] for p in ("/small/999", "/small/x", "/small/-1", "/big/1/../../x", "/C:/Windows/win.ini", "/accounts.txt")] == [404] * 6)
    check("nothing can be changed from the phone", [ask(p, m, "x", ck)[0] for p, m in (("/games", "POST"), ("/small/1", "DELETE"), ("/close/1", "POST"))] == [404] * 3)
    check("junk request dropped", b"200" not in raw(b"\x00\xff" * 50 + b"\r\n\r\n")[0]); check("giant request dropped", b"200" not in raw(b"GET / HTTP/1.1\r\nHost: " + b"a" * 20000)[0])
    got, t = raw(b"GET / HTTP/1.1\r\n", 12); check("stalled request dropped", b"200" not in got and t < 8, (got, t))
    ss = [socket.create_connection(("127.0.0.1", PORT), 5) for _ in range(60)]; res = C.c_size_t(); check("app stays responsive with 60 stuck connections", bool(u.SendMessageTimeoutW(win, 0, 0, 0, 2, 1500, C.byref(res)))); [x.close() for x in ss]
    check("and recovers", bool(until(lambda: ask("/games", cookie=ck)[0] == 200, 10)))
    c0, t0, n = cpu(), time.time(), 0
    while time.time() - t0 < 8:
        for g in gs: n += ask(f"/small/{g['id']}", cookie=ck)[0] == 200
        time.sleep(.45)
    c1, t1 = cpu(), time.time(); print(f"      while watched: {n / (t1 - t0):.1f} pictures a second, {(c1 - c0) / (t1 - t0) * 100:.0f}% of one processor core")
    u.ShowWindowAsync(tops(games[0].pid)[0], 0); games[0].kill(); check("a closed game disappears", bool(until(lambda: len(json.loads(ask("/games", cookie=ck)[1])) == 1, 8)))
    u.PostMessageW(win, 0x112, 0xF020, 0); time.sleep(2.5); a = ask(f"/small/{gs[1]['id']}", cookie=ck); time.sleep(.6); b = ask(f"/small/{gs[1]['id']}", cookie=ck); check("still live with the app minimized", a[0] == b[0] == 200 and a[1] != b[1], (a[0], b[0])); u.PostMessageW(win, 0x112, 0xF120, 0); time.sleep(1.5)
    d, again, at = open_dialog(); check("same code while on", again == code); press(d, "Turn off"); check("turned off", bool(until(closed, 8)))
    until(lambda: not window("Phone view")); d, new, at = open_dialog(); press(d, "Done"); until(lambda: not window("Phone view"))
    check("new code next time", new != code); check("old sign-in no longer works", ask("/games", cookie=ck)[0] == 401)
    bad = "%06d" % ((int(new) + 1) % 1000000)
    for i in range(25):
        if i and i % 5 == 0: time.sleep(2.2)
        login(bad)
    check("25 wrong codes turn it off", bool(until(closed, 8)))
    d, new, at = open_dialog(); press(d, "Done"); until(lambda: not window("Phone view")); check("can be turned on again", not closed())
    u.PostMessageW(win, 0x10, 0, 0); time.sleep(1)
    for t in tops(app.pid):
        for h in kids(t):
            if text(h).replace("&", "") == "Yes": u.PostMessageW(h, 0xF5, 0, 0)
    check("closing the app closes phone view", bool(until(closed, 8)))
finally:
    for p in games + [app]:
        if p and p.poll() is None: p.kill()
    time.sleep(1.5); shutil.rmtree(data, ignore_errors=True)
print("Failures:", fails)
