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
if sc == 'look':  # the same views on every tier: look.py style sheet for art checks
    import json; tiers = [int(x) for x in os.environ.get('TIERS', '2').split(',')]; pg.evaluate("game.enter()"); views = json.loads(os.environ.get('VIEWS', '["town","run","quarry","date"]'))
    V = {'town': "game.setHero('solana').then(()=>{game.spawnTown();window.ok=1})", 'run': "game.setHero('kora').then(()=>{const r=game.W.routes.kora,p=r.path.at(250);game.place(p.x,p.z,r.path.yaw(250));window.ok=1})", 'quarry': "game.setHero('vexa').then(()=>{const r=game.W.routes.vexa,p=r.path.at(90);game.place(p.x,p.z,r.path.yaw(90));window.ok=1})", 'beach': "game.setHero('lumi').then(()=>{game.place(-92,-192,3.3);game.pitch=-.12;window.ok=1})", 'pier': "game.setHero('solana').then(()=>{game.place(18,-226,.25,2.6);game.pitch=-.05;window.ok=1})", 'sun': "game.setHero('kora').then(()=>{const r=game.W.routes.kora,p=r.path.at(600);game.place(p.x,p.z,-1.25);game.pitch=.05;window.ok=1})", 'air': "game.setHero('lumi').then(()=>{const r=game.W.routes.lumi,p=r.path.at(105);game.place(p.x,p.z,r.path.yaw(105));game.pitch=-.35;window.ok=1})", 'speed': "game.setHero('solana').then(()=>{save_fx=1;const r=game.W.routes.solana,p=r.path.at(30);game.place(p.x,p.z,r.path.yaw(30));window.ok=1})", 'grove': "game.setHero('solana').then(()=>{game.place(60,-60,-1.9);window.ok=1})", 'date': "game.startDate('kora',3).then(()=>{window.ok=1})", 'date1': "game.startDate('solana',1).then(()=>{window.ok=1})", 'rain': "game.setHero('vexa').then(()=>{game.spawnTown();game.sky('rain');window.ok=1})", 'night': "game.setHero('lumi').then(()=>{game.spawnTown();game.sky('night');window.ok=1})"}
    for q in tiers:
        pg.evaluate(f"game.q={q};game.applyQuality();game.pr=1;game.r.setPixelRatio(1);game.resize()")
        for n in views:
            pg.evaluate("window.ok=0;if(game.date.active){game.date.end();game.toTown()}game.sky('gold');document.querySelector('#vn').classList.remove('on');game.ui.clear()"); pg.evaluate(V[n]); pg.wait_for_function("window.ok===1", timeout=60000); time.sleep(.6); run(1.2)
            if n in ('run', 'quarry'): pg.evaluate("game.input.stick.id=1;game.input.stick.y=1;game.input.touch=true"); run(1.1); pg.evaluate("game.input.clear()")
            if n == 'air': pg.evaluate("game.st.pos.y+=4.5;game.st.vel.y=3;game.st.grounded=false;game.input.stick.id=1;game.input.stick.y=1;game.input.touch=true"); run(.35); pg.evaluate('game.input.clear()')
            if n == 'speed': pg.evaluate("game.post.config({blur:game.q===2});game.route=game.W.routes.solana;game.bot={s:30}"); run(2.2); pg.evaluate("game.tick(1/60);game.tick(1/60);game.bot=null;game.route=null")
            pg.evaluate("game.post.update(9)"); pg.evaluate("game.tick(1/60)"); shot(f'{n}{q}'); print(n, q, pg.evaluate("JSON.stringify({main:game.post.sceneInfo||{calls:game.r.info.render.calls,triangles:game.r.info.render.triangles},prog:game.r.info.programs.length,tex:game.r.info.memory.textures})"))
if sc == 'marker':
    pg.evaluate("game.enter();game.q=1;game.applyQuality();game.setHero('lumi').then(()=>{const r=game.W.routes.lumi,p=r.path.at(105);game.place(p.x,p.z,r.path.yaw(105));game.pitch=-.5;window.ok=1})"); pg.wait_for_function("window.ok===1"); run(.5)
    pg.evaluate("game.st.pos.y+=4.5;game.st.vel.y=5;game.st.grounded=false"); run(.3); print(pg.evaluate("(()=>{const b=game.fx.blob;return JSON.stringify([game.st.grounded,game.st.wallRunning,game.hero.root.position.y,game.fx.floor(game.hero.root.position),b.visible,b.position.toArray(),b.scale.x,b.material.uniforms.a.value,b.material.uniforms.ring.value])})()")); shot('m')

if sc == 'perf':  # cost per tier along Kora's route: CPU frame time (render submission included), draw calls, triangles
    pg.evaluate("game.enter();game.startRun('kora')"); pg.wait_for_function("game.mode==='run'&&!game.loading"); time.sleep(.5)
    for q in (2, 1, 0):
        print(['Low', 'Medium', 'High'][q], pg.evaluate("([q])=>{const g=game;g.q=q;g.applyQuality();g.pr=.25;g.r.setPixelRatio(.25);g.resize();g.respawn(false);g.bot={s:g.route.startS};const T=[],C=[],K=[];const gl=g.r.getContext();for(let i=0;i<150;i++){const t=performance.now();g.tick(1/30);if(i>20){T.push(performance.now()-t);const n=g.post.active?g.post.sceneInfo:{calls:g.r.info.render.calls,triangles:g.r.info.render.triangles};C.push(n.calls);K.push(n.triangles)}}g.bot=null;const a=x=>x.reduce((p,c)=>p+c,0)/x.length;T.sort((a,b)=>a-b);return `cpu median ${T[T.length>>1].toFixed(1)} ms, draws avg ${a(C).toFixed(0)} max ${Math.max(...C)}, tris avg ${(a(K)/1e3).toFixed(0)}k max ${(Math.max(...K)/1e3).toFixed(0)}k`}", [q]))
if sc == 'bench':
    pg.reload(); pg.wait_for_function("window.game && game.mode==='title'", timeout=180000); pg.evaluate("game.enter();game.pr=.3;window.B=0;game.benchmark().then(r=>{window.B=r})"); pg.wait_for_function("window.B", timeout=180000); time.sleep(1.5); print(pg.evaluate("JSON.stringify([game.q,save_q=game.mode,B.map(r=>[r.q,+r.fps.toFixed(1)])])")); shot('bench'); pg.locator('.bres .line').last.tap(); pg.evaluate("game.ui.phone(true);game.ui.settings()"); time.sleep(.5); pg.evaluate("document.querySelector('#ph-body').scrollTop=420"); time.sleep(.3); shot('settings')
