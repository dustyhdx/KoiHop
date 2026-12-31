if sc in ('basic', 'port'):
    run(.3); shot('title'); pg.touchscreen.tap(200, 200); run(1.2); shot('town')
    pg.evaluate("game.ui.phone(true)"); time.sleep(.5); shot('phone'); pg.evaluate("game.ui.profile('kora')"); time.sleep(.3); shot('profile'); pg.evaluate("game.ui.phone(false)")
    pg.evaluate("game.startRun('solana')"); time.sleep(1); run(.5); shot('start'); pg.evaluate("game.bot={s:6}"); run(6); shot('run1'); run(5); shot('run2'); run(9); shot('run3'); print(pg.evaluate("JSON.stringify([game.run.t,game.run.s,game.run.falls,game.style.score,game.style.peak,game.r.info.render])"))
if sc == 'finish':
    for id in ('solana', 'kora', 'vexa', 'lumi'):
        pg.evaluate("game.enter()") if id == 'solana' else None; pg.evaluate(f"game.bot=null; game.startRun('{id}')"); pg.wait_for_function(f"game.mode==='run' && game.route.id==='{id}' && !game.loading", timeout=60000); time.sleep(.5); pg.evaluate("game.bot={s:6}")
        for k in range(14):
            run(5)
            if k == 2: shot(id + '_mid')
            if pg.evaluate("!!game.finish"): break
        run(1.2); time.sleep(.5); shot(id + '_end'); print(id, pg.evaluate("JSON.stringify({t:game.run.t,falls:game.run.falls,score:game.style.score,peak:game.style.peak,got:game.finish&&game.finish.got})"))
if sc in ('dates', 'dates_port'):
    pg.evaluate("game.enter()")
    for id in ('solana', 'kora', 'vexa', 'lumi'):
        for n in (1, 2, 3):
            pg.evaluate(f"game.startDate('{id}',{n})"); pg.wait_for_function(f"game.date.active && game.date.id==='{id}' && game.date.n==={n} && game.date.cur", timeout=60000); time.sleep(.5); run(.5); pg.evaluate("game.date.tap();game.date.tap()"); 
            if n == 2: pg.evaluate("while(!game.date.cur.choice)game.date.next()")
            run(1.6); time.sleep(.5); shot(f'{id}{n}'); pg.evaluate("game.date.fin=true;game.date.end();game.date.fin=false;game.ui.fade(false);document.querySelector('#vn').classList.remove('on')")

if sc == 'portraits':  # renders assets/portrait_*.webp from the live models
    from PIL import Image; pg.evaluate("game.enter(); document.querySelectorAll('body>*:not(#gl)').forEach(e=>e.style.visibility='hidden')")
    for id in ('solana', 'kora', 'vexa', 'lumi'):
        pg.evaluate(f"(async()=>{{const g=game;await g.setHero('{id}');g.sky('day');g.place(8,-128,3.6);g.mode='x';g.hero.gesture={{lumi:'wave'}}['{id}']||null;g.hero.mood({{solana:'soft',kora:'spacey',vexa:'smirk',lumi:'smile'}}['{id}']);window.ok='{id}'}})()"); pg.wait_for_function(f"window.ok==='{id}'", timeout=60000)
        pg.evaluate("(()=>{const g=game,T=g.hero.root.position;g.chase=()=>{const C=g.camera,h=g.hero.headRaw.getWorldPosition(T.clone()),a=g.hero.yaw+.28;C.position.set(h.x+Math.sin(a)*1.45,h.y+.03,h.z-Math.cos(a)*1.45);C.lookAt(h.x,h.y-.1,h.z);C.fov=42;C.updateProjectionMatrix();g.hero.look.position.copy(C.position);g.hero.look.updateMatrixWorld()};const R=g.r.render;g.r.render=()=>{};for(let i=0;i<70;i++){g.hero.blinkT=3;g.tick(1/60)}g.r.render=R;g.tick(1/60)})()"); f = shot('portrait'); im = Image.open(f).convert('RGB'); w, h = im.size; cw = int(h * .8); im.crop(((w - cw) // 2, 0, (w + cw) // 2, h)).resize((416, 520), Image.LANCZOS).save(f'{__file__[:-13]}assets/portrait_{id}.webp', quality=86)

if sc == 'touch':  # real loop, real touch events
    pg.reload(); pg.wait_for_function("window.game && game.mode==='title'", timeout=180000); pg.evaluate("game.auto=false;game.pr=.4;game.r.setPixelRatio(.4);game.resize()"); pg.touchscreen.tap(300, 200); time.sleep(1); c = cx.new_cdp_session(pg)
    T = lambda t, pts: c.send('Input.dispatchTouchEvent', {'type': t, 'touchPoints': [{'x': x, 'y': y, 'id': i} for i, x, y in pts]}); S = lambda: print(pg.evaluate("JSON.stringify({m:game.mode,v:+Math.hypot(game.st.vel.x,game.st.vel.z).toFixed(1),y:+(game.st.pos.y).toFixed(2),g:game.st.grounded,sl:game.st.sliding,sp:game.st.sprinting,yaw:+game.yaw.toFixed(2)})"))
    S(); T('touchStart', [(1, 150, 260)]); T('touchMove', [(1, 150, 190)]); time.sleep(2); S(); T('touchStart', [(1, 150, 190), (2, 600, 150)])
    for k in range(6): T('touchMove', [(1, 150, 190), (2, 600 + k * 12, 150)]); time.sleep(.05)
    S(); T('touchEnd', [(1, 150, 190)]); T('touchStart', [(1, 150, 190), (3, 772, 314)]); time.sleep(.5); S(); T('touchEnd', [(1, 150, 190)]); time.sleep(1.2); T('touchStart', [(1, 150, 190), (4, 679, 331)]); time.sleep(.4); S(); T('touchEnd', []); time.sleep(1.5); S()
    b0 = pg.locator('#b-phone').bounding_box(); pg.touchscreen.tap(b0['x'] + 20, b0['y'] + 20); time.sleep(.6); S(); pg.locator('.card').nth(3).tap(); time.sleep(.4); pg.locator('.big').tap(); pg.wait_for_function("game.mode==='run'&&!game.loading", timeout=60000); time.sleep(1); S(); pg.evaluate("game.bot={s:6}"); pg.wait_for_function("game.ui&&document.querySelector('#results').classList.contains('on')", timeout=400000); pg.locator('#results .big').tap(); pg.wait_for_function("game.mode==='date'&&game.date.cur", timeout=60000)
    for k in range(400):
        if pg.evaluate("game.mode!=='date'"): break
        if pg.evaluate("!!(game.date.cur&&game.date.cur.choice)"): pg.evaluate("document.querySelector('#vn-choices button').click()")
        else: pg.evaluate("game.date.tap()")
        time.sleep(.05)
    time.sleep(2); S(); print(pg.evaluate("localStorage.getItem('koihop.save.v1')"))
if sc == 'slide':  # the slide and pole buttons reach the physics
    pg.evaluate("game.enter();game.startRun('solana')"); pg.wait_for_function("game.mode==='run'&&!game.loading"); time.sleep(.5)
    print(pg.evaluate("(()=>{const g=game,I=g.input,o=[];I.touch=true;I.stick.id=1;I.stick.y=1;const go=n=>{const R=g.r.render;g.r.render=()=>{};for(let i=0;i<n;i++)g.tick(1/60);g.r.render=R};go(90);o.push(['run',Math.hypot(g.st.vel.x,g.st.vel.z).toFixed(1),g.st.sprinting]);I.held.slide=2;go(50);o.push(['slide',Math.hypot(g.st.vel.x,g.st.vel.z).toFixed(1),g.st.sliding]);delete I.held.slide;const p=g.W.poles[0];{const r=g.route.path,q=r.at(374);g.place(q.x,q.z,r.yaw(374));}I.stick.id=1;I.stick.y=1;I.edge.pole=true;go(4);o.push(['pole',Math.hypot(g.st.vel.x,g.st.vel.z).toFixed(1),g.st.lastPole]);g.st.pos.y=-5;go(3);o.push(['fall',g.st.pos.y.toFixed(1)]);return JSON.stringify(o)})()"))
