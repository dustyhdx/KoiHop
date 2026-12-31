#!/usr/bin/env python3
"""Drives the real page at iPhone size in headless Chrome. Usage: play.py scenario [out-prefix]"""
import sys, time, os
from playwright.sync_api import sync_playwright
sc = sys.argv[1]; out = sys.argv[2] if len(sys.argv) > 2 else '/tmp/play'; URL = os.environ.get('URL', 'http://localhost:8123/index.html')
size = {'width': 844, 'height': 390} if 'port' not in sc or sc == 'portraits' else {'width': 390, 'height': 844}
with sync_playwright() as p:
    b = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'])
    cx = b.new_context(viewport=size, has_touch=True, is_mobile=True, device_scale_factor=2); pg = cx.new_page(); seen = set()
    def log(m):
        t = m.text[:400]
        if 'ReadPixels' in t or 'ERR_' in t or 'Failed to load resource' in t or t in seen: return
        seen.add(t); print('LOG', t)
    pg.on('console', log); pg.on('pageerror', lambda e: print('ERR', str(e)[:700])); pg.goto(URL); n = [0]
    def shot(name): f = f'{out}_{name}.png'; pg.screenshot(path=f); return f
    # Advance game time without waiting for the slow software renderer
    pg.wait_for_function("window.game && game.mode==='title'", timeout=180000)
    run = lambda s, r=1: pg.evaluate("([s])=>{const g=game,R=g.r.render;g.r.render=()=>{};for(let i=0;i<s*60;i++)g.tick(1/60);g.r.render=R;g.tick(1/60)}", [s])
    pg.evaluate("game.loop=()=>{}; game.auto=false; game.pr=1; game.r.setPixelRatio(1); game.resize()")
    exec(open(__file__.replace('play.py', 'scenes.py')).read())
    pg.context.browser.close()
