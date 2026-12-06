# Deterministic motion capture: world paused (speed 0), stepped 1/30 s per frame via the 'adv' hook.
import sys, os
from playwright.sync_api import sync_playwright
url, out = sys.argv[1], sys.argv[2]; os.makedirs(out, exist_ok=True)
for f in os.listdir(out):
    if f.startswith('f') and f.endswith('.png'): os.remove(os.path.join(out, f))
SCRIPT = [
    ("cmd", "level 1"), ("wait", 1500), ("cmd", "go"), ("wait", 800), ("cmd", "speed 0"),
    ("frames", 12),
    ("cmd", "tap 6.6,0.3"), ("frames", 70),          # accelerate, walk, ease to a stop
    ("cmd", "tap 2.2,0.3"), ("frames", 55),          # turnaround + walk back
    ("cmd", "sneak"), ("cmd", "tap 5.4,0.3"), ("frames", 50), ("cmd", "sneak"),
    ("frames", 10),
    ("cmd", "nbpos 9.5,0"), ("cmd", "catch"), ("frames", 45),   # neighbour running chase
    ("cmd", "level 1"), ("wait", 1200), ("cmd", "go"), ("wait", 600), ("cmd", "speed 0"),
    ("cmd", "pos 1.5,0"), ("cmd", "nbpos 5.2,0"), ("frames", 4),
    ("cmd", "arm"), ("cmd", "prank 0"), ("frames", 95),         # banana slip
]
with sync_playwright() as p:
    b = p.chromium.launch(executable_path="/opt/google/chrome/chrome", headless=True,
        args=["--use-gl=angle", "--use-angle=swiftshader", "--enable-unsafe-swiftshader"])
    ctx = b.new_context(viewport={"width": 844, "height": 390}, device_scale_factor=1, is_mobile=True, has_touch=True)
    pg = ctx.new_page(); logs = []
    pg.on("console", lambda m: logs.append(m.text))
    pg.goto(url, timeout=180000); pg.wait_for_function("window.unityInstance!==undefined", timeout=120000); pg.wait_for_timeout(2500)
    n = 0
    def cmd(c): pg.evaluate(f"unityInstance.SendMessage('Game','Cmd','{c}')")
    for kind, v in SCRIPT:
        if kind == "cmd": cmd(v)
        elif kind == "wait": pg.wait_for_timeout(v)
        else:
            for _ in range(v):
                cmd("adv 0.033333"); pg.wait_for_timeout(70)
                pg.screenshot(path=f"{out}/f{n:04d}.png"); n += 1
    print("frames", n)
    ex = [l for l in logs if "xception" in l]
    print("\n".join(ex[:5]))
    b.close()
