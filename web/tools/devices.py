#!/usr/bin/env python3
"""First guess and live switching on awkward devices. Needs the server on port 8123."""
from playwright.sync_api import sync_playwright
import time
MAC = 'Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/26.0 Safari/605.1.15'
with sync_playwright() as p:
    b = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'])
    for name, o in {'iPhone': dict(viewport={'width': 844, 'height': 390}, has_touch=True, is_mobile=True), 'iPad that says it is a Mac': dict(viewport={'width': 1180, 'height': 820}, has_touch=True, is_mobile=True, user_agent=MAC), 'laptop with touchscreen': dict(viewport={'width': 1366, 'height': 768}, has_touch=True, is_mobile=False), 'desktop PC': dict(viewport={'width': 1366, 'height': 768})}.items():
        cx = b.new_context(**o)
        if 'laptop' in name: cx.add_init_script("const T={'(pointer: coarse)':false,'(any-pointer: fine)':true},M=matchMedia.bind(window); window.matchMedia=q=>q in T?{matches:T[q],media:q}:M(q)") # headless Chrome has no trackpad, so report what a real one does
         pg = cx.new_page(); pg.goto('http://localhost:8123/index.html'); pg.wait_for_function("window.game && game.mode==='title'", timeout=180000); pg.evaluate("game.loop=()=>{};game.enter()")
        m = lambda: 'mobile' if pg.evaluate("document.body.classList.contains('touch')&&getComputedStyle(document.querySelector('#k-jump')).display!=='none'") else 'PC'
        out = ['starts as ' + m()]
        if o.get('has_touch'): pg.touchscreen.tap(400, 200); out.append('after a touch ' + m()); time.sleep(1.1)
        pg.keyboard.press('KeyW'); out.append('after a key ' + m())
        if o.get('has_touch'): pg.touchscreen.tap(400, 200); out.append('touch again ' + m()); time.sleep(1.1); pg.mouse.move(100, 100); pg.mouse.move(160, 130); out.append('mouse moved ' + m())
        print(name.ljust(28), ', '.join(out)); cx.close()
    b.close()
