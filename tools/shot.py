import sys, glob, os, time
from playwright.sync_api import sync_playwright
url = sys.argv[1]; out = sys.argv[2]; mode = sys.argv[3] if len(sys.argv) > 3 else 'land'
steps = sys.argv[4] if len(sys.argv) > 4 else ''
os.makedirs(out, exist_ok=True)
with sync_playwright() as p:
    b = p.chromium.launch(executable_path="/opt/google/chrome/chrome", headless=True,
        args=["--use-gl=angle", "--use-angle=swiftshader", "--enable-unsafe-swiftshader", "--autoplay-policy=no-user-gesture-required"])
    if mode == 'port':
        ctx = b.new_context(viewport={"width": 390, "height": 844}, device_scale_factor=2, is_mobile=True, has_touch=True,
            user_agent="Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.0 Mobile/15E148 Safari/604.1")
    elif mode == 'mland':
        ctx = b.new_context(viewport={"width": 844, "height": 390}, device_scale_factor=2, is_mobile=True, has_touch=True,
            user_agent="Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Mobile Safari/537.36")
    else:
        ctx = b.new_context(viewport={"width": 1280, "height": 720})
    pg = ctx.new_page()
    logs = []; pg.on("console", lambda m: logs.append(m.type + ": " + m.text)); pg.on("pageerror", lambda e: logs.append("PAGEERROR " + str(e)))
    pg.goto(url, timeout=180000)
    try:
        pg.wait_for_function("window.unityInstance!==undefined", timeout=int(os.environ.get('WAIT','120000')))
    except Exception as e:
        pg.screenshot(path=f"{out}/_timeout.png"); print("TIMEOUT"); print("\n".join(logs[-30:])); b.close(); sys.exit(2)
    pg.wait_for_timeout(2500)
    n = 0
    for st in steps.split(';'):
        st = st.strip()
        if not st: continue
        cmd, _, arg = st.partition(' ')
        if cmd == 'shot': pg.screenshot(path=f"{out}/{arg}.png"); print('shot', arg)
        elif cmd == 'wait': pg.wait_for_timeout(int(arg))
        elif cmd == 'down': pg.keyboard.down(arg)
        elif cmd == 'up': pg.keyboard.up(arg)
        elif cmd == 'press': pg.keyboard.press(arg)
        elif cmd == 'click': x, y = map(float, arg.split(',')); pg.mouse.click(x, y)
        elif cmd == 'tap': x, y = map(float, arg.split(',')); pg.touchscreen.tap(x, y)
        elif cmd == 'js': pg.evaluate(arg)
        elif cmd == 'thold':  # touch-and-hold via CDP: thold x,y,ms
            x, y, ms = map(float, arg.split(','))
            cdp = ctx.new_cdp_session(pg)
            cdp.send('Input.dispatchTouchEvent', {'type': 'touchStart', 'touchPoints': [{'x': x, 'y': y, 'id': 1}]})
            pg.wait_for_timeout(int(ms))
            cdp.send('Input.dispatchTouchEvent', {'type': 'touchEnd', 'touchPoints': []})
    for l in logs:
        if 'DUMP' in l: print(l[l.index('DUMP'):])
    errs = [l for l in logs if ("rror" in l or "xception" in l) and "GL_" not in l]
    print("ERRORS:", len(errs)); print("\n".join(errs[:20]))
    b.close()
