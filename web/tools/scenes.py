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

# ---- movement feel ----
# A bare test strip so poses can be judged without scenery: FEEL_ARENA(side, dir) puts one long wall beside a flat floor.
FEEL_JS = r"""window.feel={
 async hero(id){ await game.setHero(id); game.mode='roam'; document.body.dataset.mode='roam'; game.input.on=true; game.route=null; game.run=null; },
 arena(wall,dir=1){ const {prepBox}=feel.P; const b=wall?[prepBox({minX:-0.4,maxX:0.4,minZ:-400,maxZ:400,minY:-5,maxY:60,wall:true,yaw:0,id:'w'})]:[]; return {floor:true,boxes:b,ramps:[],poles:[],bounds:null}; },
 // bone world positions in physics space, relative to her: r = to her right, f = forward, u = up
 look(){ const h=game.hero; h.root.updateMatrixWorld(true); const o=h.root.getWorldPosition(new feel.T.Vector3()), y=h.yaw, g=n=>{const p=h.vrm.humanoid.getNormalizedBoneNode(n); const q=(h.vrm.humanoid.getRawBoneNode(n)||p).getWorldPosition(new feel.T.Vector3()); const x=q.x-o.x, z=-(q.z-o.z); return {r:x*Math.cos(y)-z*Math.sin(y), f:x*Math.sin(y)+z*Math.cos(y), u:q.y-o.y, X:q.x, Y:q.y, Z:-q.z};}; const out={}; for(const n of ['head','hips','leftHand','rightHand','leftFoot','rightFoot','leftUpperArm','rightUpperArm']) out[n]=g(n); return out; }
}"""
def feel_boot():
    pg.evaluate(FEEL_JS); pg.evaluate("(async()=>{feel.P=await import('./src/physics.js'); feel.T=await import('three');})()")
if sc == 'wallside':
    # Runs along a wall on each side, in both directions, for all four heroines, and measures where hand and head are.
    feel_boot(); bad = 0
    for h in ['solana', 'kora', 'vexa', 'lumi']:
        for side in (-1, 1):
            for d in (1, -1):
                r = pg.evaluate("""async([h,side,d])=>{ await feel.hero(h); const st=feel.P.createState({x:0,y:1.2,z:0}); const keep=game.W.arena, A=feel.arena(true); game.W.arena=A; const cy=d>0?0:Math.PI, X=-side*d*0.95-0.4*side*d; const wallX=0; st.pos.x=wallX-side*d*(0.4+0.95); st.pos.y=1.6; st.grounded=false; st.vel={x:0,y:2,z:11*d}; st.yaw=cy; game.yaw=cy; game.hero.yaw=cy; let seen=0;
                  for(let i=0;i<34;i++){ const i2={fwd:1,right:0,sprint:true,jump:false,crouch:false,interact:false}; let ev={}; for(let k=0;k<2;k++){const e=feel.P.step(st,i2,A,1/120,game.mods); Object.assign(ev,Object.fromEntries(Object.entries(e).filter(q=>q[1])));} game.hero.root.position.set(st.pos.x,st.pos.y,-st.pos.z); game.hero.update(1/60,st,game.dm,cy,{ev}); if(st.wallRunning) seen++; }
                  const L=feel.look(); game.W.arena=keep; return {seen,side:st.wallSide,L}; }""", [h, side, d])
                L = r['L']; near, far = ('rightHand', 'leftHand') if side > 0 else ('leftHand', 'rightHand'); nr = L[near]['r'] * side; lean = (L['head']['r'] - (L['leftFoot']['r'] + L['rightFoot']['r']) / 2) * side
                ok = r['seen'] > 20 and r['side'] == side and nr > 0.3 and lean < -0.1; bad += not ok
                print('ok  ' if ok else 'FAIL', h.ljust(7), 'wall', 'right' if side > 0 else 'left ', 'dir', '+' if d > 0 else '-', f"near hand towards wall {nr:+.2f} m, head vs feet towards wall {lean:+.2f} m, physics side {r['side']}")
    print('wall sides wrong:', bad)
if sc in ('hold', 'hold_port'):
    # Real multitouch through Chrome's touch input: stick held, jump held, and the jump thumb slides off the button to turn the camera
    import math
    feel_boot(); pg.evaluate("(async()=>{await feel.hero('vexa'); save.set.bhop=true; save.set.strafe=true;})()"if False else "(async()=>{await feel.hero('vexa'); const s=(await import('./src/store.js')).save; feel.save=s; s.set.bhop=true; s.set.strafe=true;})()")
    pg.evaluate("""()=>{ game.enter(); document.body.classList.add('touch'); game.W.killed=()=>false; feel.keep=game.W.arena; const o=game.sim.bind(game); feel.log=[]; game.sim=dt=>{ o(dt); feel.log.push([game.st.grounded,Math.hypot(game.st.vel.x,game.st.vel.z),game.st.wallRunning,game.st.poleCd,game.st.vel.y]); };
      feel.start=(A,v=0,o={})=>{ game.input.clear(); game.W.arena={...A,query:()=>A.boxes}; game.place(0,0,0,0); Object.assign(game.st.pos,o.pos||{}); if(o.air) game.st.grounded=false; game.st.vel.z=v; game.st.vel.y=o.vy||0; game.acc=0; feel.log.length=0; };
      feel.go=(n,fps)=>{ const R=game.post.render; game.post.render=()=>{}; for(let i=0;i<n;i++) game.tick(1/fps); game.post.render=R; };
      feel.sum=()=>{ let land=0,ground=0,first=-1; const L=feel.log; for(let i=1;i<L.length;i++){ if(L[i][0]&&!L[i-1][0]) land++; } const h=L.findIndex((q,i)=>i>5&&!q[0]); for(let i=h;i<L.length;i++) if(L[i][0]) ground++; return {land,ticksPerLanding:land?+(ground/land).toFixed(2):null,speed:+L.at(-1)[1].toFixed(1),top:+Math.max(...L.map(q=>q[1])).toFixed(1),held:game.input.held.jump!=null,stick:game.input.stick.id!==null,down:document.querySelector('#k-jump').classList.contains('down')}; }; }""")
    c = cx.new_cdp_session(pg); bx, by, bw = pg.evaluate("(()=>{const r=document.querySelector('#k-jump').getBoundingClientRect();return [r.x+r.width/2,r.y+r.height/2,r.width]})()"); W, H = size['width'], size['height']; sx, sy = 95 if W < 500 else 150, H - 130
    print('jump button', round(bw), 'px at', round(bx), round(by), 'of', W, H)
    T = lambda kind, pts: c.send('Input.dispatchTouchEvent', {'type': kind, 'touchPoints': [{'x': x, 'y': y, 'id': i} for i, x, y in pts]})
    st1 = (0, sx, sy - 70); res = lambda: pg.evaluate('feel.sum()'); go = lambda n, f: pg.evaluate(f'feel.go({n},{f})'); start = lambda js: pg.evaluate(f'feel.start({js})')
    def stick(): T('touchStart', [(0, sx, sy)]); T('touchMove', [st1])
    def off(): T('touchCancel', []); T('touchEnd', []) if False else None
    for fps in (60, 30):
        start('feel.arena(false),9.5'); stick(); go(2, fps); T('touchStart', [st1, (1, bx, by)]); n = 9 * fps; amp = bw * 0.9
        for i in range(n):
            x = bx - amp + amp * math.cos(2 * math.pi * 0.62 * i / fps); T('touchMove', [st1, (1, x, by - 14)]); go(1, fps)
        print(f'{fps} fps hold + move + camera swing 9 s:', res()); pg.screenshot(path=f'{out}_held_{fps}.png') if fps == 60 else None; off(); print('   after touchcancel:', pg.evaluate('({held:game.input.held.jump!=null,stick:game.input.stick.id!==null})'))
    start('feel.arena(false),9.5'); stick(); T('touchStart', [st1, (1, bx, by)]); go(2, 60); T('touchEnd', [(1, bx, by)]); go(150, 60); r = res(); print('quick tap: landings', r['land'], '(want 1), stick still held', r['stick']); off()
    pg.evaluate("feel.save.set.bhop=false"); start('feel.arena(false),9.5'); stick(); T('touchStart', [st1, (1, bx, by)]); go(180, 60); print('Auto bhop off, held 3 s: landings', res()['land'], '(want 1)'); off(); pg.evaluate("feel.save.set.bhop=true")
    start("feel.arena(true),11,{pos:{x:1.3,y:0}}"); stick(); T('touchStart', [st1, (1, bx, by)]); go(50, 60); print('hold into a wall run: on wall', pg.evaluate("feel.log.some(q=>q[2])"), ', kicked off by holding', pg.evaluate("game.st.wallCd>0")); T('touchEnd', [(1, bx, by)]); go(1, 60); T('touchStart', [st1, (2, bx, by)]); go(2, 60); print('   fresh press kicks:', pg.evaluate("game.st.wallCd>0")); off()
    start("{...feel.arena(false),poles:[{id:'t',x:1,y:0,z:14,height:9}]},11"); stick(); T('touchStart', [st1, (1, bx, by)]); go(110, 60); print('hold past a pole: launched by holding', pg.evaluate("feel.log.some(q=>q[3]>0)")); off()
    start("{...feel.arena(false),poles:[{id:'t2',x:1,y:0,z:9,height:9}]},11"); stick(); T('touchStart', [st1, (1, bx, by)]); go(4, 60); T('touchEnd', [(1, bx, by)]); go(26, 60); T('touchStart', [st1, (2, bx, by)]); go(6, 60); print('   fresh press in the air launches:', pg.evaluate("feel.log.some(q=>q[3]>0)")); off()
    H2 = lambda: pg.evaluate("({held:game.input.held.jump!=null,stick:game.input.stick.id!==null,down:!!document.querySelector('#pad .down')})")
    for name, js in [('app switch (hidden)', "Object.defineProperty(document,'hidden',{value:true,configurable:true});document.dispatchEvent(new Event('visibilitychange'));delete document.hidden"), ('window blur', "dispatchEvent(new Event('blur'))"), ('phone menu', "game.mode='roam';game.ui.phone(true)"), ('pause', "game.mode='run';game.ui.pause(true)")]:
        pg.evaluate("game.mode='roam';game.input.on=true;document.body.dataset.mode='roam'"); start('feel.arena(false),9'); stick(); T('touchStart', [st1, (1, bx, by)]); a = H2(); pg.evaluate(js); print(name.ljust(20), 'before', a['held'], 'after', H2()); off(); pg.evaluate("document.querySelectorAll('.on').forEach(e=>e.id==='pause'&&e.classList.remove('on')); game.ui.phone(false)")
    pg.evaluate("game.mode='roam';game.input.on=true;document.body.dataset.mode='roam';game.W.arena=feel.keep"); start('feel.keep,0') if False else None; stick(); T('touchStart', [st1, (1, bx, by)]); a = H2(); pg.evaluate("(async()=>{await game.startDate('vexa',1)})()"); print('date'.ljust(20), 'before', a['held'], 'after', H2()); off()
    pg.evaluate("(async()=>{game.date.end();game.toTown();})()"); start('feel.arena(false),9.5'); pg.evaluate("game.input.touch=false"); pg.keyboard.down('w'); pg.keyboard.down('Space'); go(180, 60); r = res(); print('desktop, W + Space held 3 s: landings', r['land'], '(want 1)')
if sc == 'gait':
    # Foot skating, arm/leg pattern, lean into turns, pops between states, and 30 vs 60 fps, on a flat test floor
    feel_boot()
    print(pg.evaluate(r"""async()=>{ const out=[], P=feel.P, keep=game.W.arena; const sim=(h,o)=>{ const st=P.createState({x:0,y:0,z:0}), H=game.hero; st.vel.z=o.v0||0; H.yaw=0; H.phase=0; H.t=0; H.hand=0; if(H.w){ for(const q in H.w) H.w[q]=q==='idle'?1:0; for(const q of ['v','lean','up','crouch','wallShift','stretch','legLead','dip','dipIn']) { H[q]=0; H['_'+q]=0; } H.lead=1; H.poleT=H.kickT=0; H.state='idle'; } const n=Math.round(120/o.fps), fr=[]; let t=0; const A=o.arena||feel.arena(false); if(o.init)o.init(st);
        for(let i=0;i<o.sec*o.fps;i++){ let ev={}; for(let k=0;k<n;k++){ const inp={fwd:1,right:0,sprint:true,jump:false,crouch:false,interact:false,...o.plan(t,st)}; if(o.yaw)st.yaw=o.yaw(t); const e=P.step(st,inp,A,1/120,game.mods); for(const q in e) if(e[q]) ev[q]=e[q]; t+=1/120; } H.root.position.set(st.pos.x,st.pos.y,-st.pos.z); H.update(1/o.fps,st,null,st.yaw,{ev}); fr.push({t,v:P.hSpeed(st.vel),L:feel.look(),g:st.grounded,lean:H.squash.rotation.z}); } return fr; };
      for(const id of ['solana','kora','vexa','lumi']){ await feel.hero(id); game.W.arena=feel.arena(false); let line=id.padEnd(7);
        for(const [name,plan,sec] of [['jog',()=>({sprint:false}),3],['sprint',()=>({}),4]]){ const f=sim(id,{fps:60,sec,plan}).slice(-90); let sk=0,n=0,minY=9,low=9; for(const s of ['leftFoot','rightFoot']) for(const q of f) low=Math.min(low,q.L[s].u); for(const s of ['leftFoot','rightFoot']) for(let i=1;i<f.length;i++) if(f[i].L[s].u<low+0.035&&f[i-1].L[s].u<low+0.035){ sk+=(f[i].L[s].Z-f[i-1].L[s].Z)*60; n++; }
          let c=0; for(const q of f) c+=(q.L.leftHand.f-q.L.rightHand.f)*(q.L.rightFoot.f-q.L.leftFoot.f); const v=f.at(-1).v; line+=` | ${name} ${v.toFixed(1)} m/s: planted foot slides ${(sk/n).toFixed(1)} m/s, sole ${(low*100).toFixed(0)} cm, arms ${c>0?'opposite legs':'SAME SIDE AS LEGS'}`; }
        const tr=sim(id,{fps:60,sec:3,plan:()=>({}),yaw:t=>t>2?(t-2)*1.6:0}).at(-1); line+=` | right turn: head leans ${tr.L.head.r-(tr.L.leftFoot.r+tr.L.rightFoot.r)/2>0?'right (in)':'left (OUT)'}`; out.push(line); }
      // pops: biggest jump of any tracked joint relative to the hips-root in one 60 fps frame while the state changes, minus normal running motion
      await feel.hero('vexa'); const wall=feel.arena(true); const cases={ 'run>jump>land':{plan:t=>({jump:Math.abs(t-2)<0.005})}, 'hop loop':{plan:(t,s)=>({jump:t>1.5&&s.grounded})}, 'run>slide>run':{plan:t=>({crouch:t>2&&t<2.5})}, 'slide>jump':{plan:(t,s)=>({crouch:t>2&&t<2.3,jump:Math.abs(t-2.3)<0.005})}, 'wall run>kick':{arena:wall,init:s=>{s.pos.x=1.2;s.pos.y=2;s.grounded=false;s.vel.z=11;s.vel.y=3},plan:t=>({jump:Math.abs(t-0.8)<0.005})}, 'pole':{arena:{...feel.arena(false),poles:[{id:'p',x:1,y:0,z:22,height:9}]},plan:(t,s)=>({interact:s.pos.z>21&&s.pos.z<23})}, 'run>stop':{plan:t=>({fwd:t<2?1:0})} };
      const J=['head','hips','leftHand','rightHand','leftFoot','rightFoot']; cases['(steady sprint)']={plan:()=>({})}; for(const k in cases){ const c={sec:3.6,...cases[k]}, a=sim('vexa',{...c,fps:60}), b=sim('vexa',{...c,fps:30}); let jerk=0,at='',diff=0; const pos=(q,j)=>[q.L[j].r,q.L[j].f,q.L[j].u]; for(let i=k.startsWith('wall')?24:66;i<a.length;i++) for(const j of J){ const p=[0,1,2,3].map(n=>pos(a[i-n],j)); let s=0; for(let d=0;d<3;d++) s+=(p[0][d]-2*p[1][d]+p[2][d])**2; s=Math.sqrt(s); if(s>jerk){jerk=s;at=j+' '+a[i].t.toFixed(2);} } let m=0; for(let i=12;i<b.length;i++) for(const j of ['head','hips']){ const p=pos(b[i],j),q=pos(a[i*2+1],j); m=Math.max(m,Math.hypot(p[0]-q[0],p[1]-q[1],p[2]-q[2])); } out.push(`${k.padEnd(14)} biggest one-frame snap ${(jerk*100).toFixed(1)} cm (${at}s), 30 vs 60 fps differ by at most ${(m*100).toFixed(1)} cm`); }
      game.W.arena=keep; return out.join('\n'); }"""))

if sc in ('poses', 'air', 'airlong', 'airclose'):
    # Contact sheets: wall run on both sides for all four, and strips through the main transitions
    from PIL import Image, ImageDraw
    feel_boot(); pg.evaluate("""()=>{ game.enter(); game.W.killed=()=>false; feel.keep=game.W.arena; document.querySelector('#hud').style.display='none'; document.querySelector('#pad').style.display='none'; document.querySelector('#b-phone').style.display='none';
      feel.wall=null; feel.show=on=>{ if(!feel.wall){ const g=new feel.T.BoxGeometry(0.8,9,120), m=new feel.T.MeshLambertMaterial({color:'#b9a98c'}); feel.wall=new feel.T.Mesh(g,m); feel.wall.receiveShadow=true; feel.floor=new feel.T.Mesh(new feel.T.BoxGeometry(40,0.1,240),new feel.T.MeshLambertMaterial({color:'#8d9a7a'})); feel.floor.receiveShadow=true; game.scene.add(feel.wall,feel.floor);} feel.wall.visible=on; };
      feel.sim=(A,o,frames,plan,fps=60)=>{ const Y=150, B={...A,query:()=>A.boxes}; game.input.clear(); game.W.arena=B; game.place(0,0,0,Y); A.floorY=Y; for(const b of A.boxes){b.minY+=Y;b.maxY+=Y;} B.floor=false; B.boxes=A.boxes; const fl=feel.P.prepBox({minX:-20,maxX:20,minZ:-120,maxZ:120,minY:Y-5,maxY:Y,wall:false,yaw:0}); A.boxes.push(fl); feel.floor.position.set(0,Y-0.05,0); feel.wall.position.set(0,Y+4.5,0); const st=game.st; Object.assign(st.pos,{x:0,y:Y,z:0}); st.pos.x+=o.x||0; st.pos.y+=o.y||0; st.pos.z=o.z||0; if(o.air)st.grounded=false; st.vel.z=o.v||0; st.vel.y=o.vy||0; st.yaw=o.yaw||0; game.hero.yaw=st.yaw; feel.t=0; feel.plan=plan; feel.A=B; feel.adv(frames,fps); };
      feel.adv=(n,fps=60)=>{ const st=game.st; for(let i=0;i<n;i++){ let ev={}; for(let k=0;k<120/fps;k++){ const I={fwd:1,right:0,sprint:true,jump:false,crouch:false,interact:false,...feel.plan(feel.t,st)}, e=feel.P.step(st,I,feel.A,1/120,game.mods); for(const q in e) if(e[q]) ev[q]=e[q]; game.dm.step(st,I,e,game.spr,1/120); feel.t+=1/120; } game.hero.root.position.set(st.pos.x,st.pos.y,-st.pos.z); game.hero.update(1/fps,st,game.dm,st.yaw,{ev,land:game.landIn(st)}); } };
      feel.shoot=(az,dist=3.4,h=1.05)=>{ const C=game.camera,P=game.hero.root.position; const a=game.hero.yaw+az; C.position.set(P.x+Math.sin(a)*dist,P.y+h+0.25,P.z-Math.cos(a)*dist); C.lookAt(P.x,P.y+h-0.1,P.z); C.fov=46; C.updateProjectionMatrix(); game.hero.root.visible=true; game.fol.update(C.position); game.r.setRenderTarget(null); game.atmo.follow(P); game.post.render(game.scene,C,0); }; }""")
    def cell(name, w=250): pg.evaluate; f = shot('cell'); im = Image.open(f).convert('RGB'); W0, H0 = im.size; q = H0; im = im.crop(((W0 - q) // 2, 0, (W0 + q) // 2, H0)).resize((w, w)); ImageDraw.Draw(im).text((8, 6), name, fill='white', stroke_width=2, stroke_fill='black'); return im
    def sheet(cells, cols, f): w = cells[0].width; r = -(-len(cells) // cols); S = Image.new('RGB', (w * cols, w * r)); [S.paste(c, (i % cols * w, i // cols * w)) for i, c in enumerate(cells)]; S.save(f); print(f)
if sc == 'poses':
    cells = []
    for h in os.environ.get('WHO', 'solana kora vexa lumi').split():
        pg.evaluate(f"feel.hero('{h}')"); pg.evaluate("feel.show(true)")
        for side in (-1, 1): pg.evaluate(f"feel.sim(feel.arena(true),{{x:{-side * 1.25},y:1.2,v:11,vy:4,air:true}},26,()=>({{}}));feel.shoot(Math.PI)"); cells.append(cell(f'{h}: wall {"right" if side > 0 else "left"}, from behind'))
        pg.evaluate("feel.sim(feel.arena(true),{x:-1.25,y:1.2,v:11,vy:4,air:true},33,()=>({}));feel.shoot(-0.5)"); cells.append(cell('wall right, from the front'))
        pg.evaluate("feel.sim(feel.arena(true),{x:1.25,y:1.2,z:0,v:-11,vy:4,air:true,yaw:Math.PI},26,()=>({}));feel.shoot(Math.PI)"); cells.append(cell('other direction, wall right'))
    sheet(cells, 4, out + '_walls.png')
    pg.evaluate("feel.hero('vexa')"); cells = []
    strips = {'hop loop': ("feel.arena(false)", "{v:10}", 20, "(t,s)=>({jump:s.grounded})", 7, 0.0), 'jump and land': ("feel.arena(false)", "{v:10}", 20, "t=>({jump:Math.abs(t-0.4)<0.005})", 9, 0), 'run to slide': ("feel.arena(false)", "{v:10}", 28, "t=>({crouch:t>0.5&&t<0.95})", 5, 0), 'wall run to kick': ("feel.arena(true)", "{x:1.25,y:1.2,v:11,vy:4,air:true}", 16, "t=>({jump:Math.abs(t-0.45)<0.005})", 5, 1), 'pole': ("{...feel.arena(false),poles:[{id:'z',x:1.2,y:150,z:9,height:9}]}", "{v:10}", 40, "(t,s)=>({interact:s.pos.z>7.5&&s.pos.z<10})", 5, 0)}
    for k, (A, o, n0, plan, dn, wall) in strips.items():
        pg.evaluate(f"feel.show({'true' if wall else 'false'});feel.sim({A},{o},{n0},{plan})")
        for i in range(8): pg.evaluate(f"feel.shoot({'2.5' if wall else '1.35'})"); cells.append(cell(f'{k} {i * dn * 16.7:.0f} ms', 190)); pg.evaluate(f'feel.adv({dn})')
    sheet(cells, 8, out + '_strips.png')
if sc in ('ingame', 'ingame_port'):  # the bot on Vexa's route with the touch buttons showing: before, on and after the long wall
    pg.evaluate("game.enter();document.body.classList.add('touch');game.startRun('vexa')"); time.sleep(1.5); pg.evaluate("game.bot={s:6}")
    for name, js in [('approach', 'game.run.s>108'), ('wall', 'game.st.wallRunning&&game.run.s>120'), ('hop', '!game.st.grounded&&!game.st.wallRunning&&game.run.s>170')]:
        pg.evaluate("(js)=>{const f=new Function('game','return '+js),R=game.post.render;game.post.render=()=>{};for(let i=0;i<3000&&!f(game);i++)game.tick(1/60);for(let i=0;i<8;i++)game.tick(1/60);game.post.render=R;document.querySelector('#k-jump').classList.toggle('down',true);game.tick(1/60)}", js); shot(name)

# ---- PC and touch input ----
if sc in ('stick', 'stick_port', 'pc', 'modes', 'pcroutes'):
    import math
    feel_boot(); pg.evaluate("""async()=>{ feel.save=(await import('./src/store.js')).save; await feel.hero('vexa'); game.enter(); feel.kill=game.W.killed; game.W.killed=()=>false; feel.keep=game.W.arena; const o=game.sim.bind(game); feel.log=[]; game.sim=dt=>{ o(dt); feel.log.push([game.st.grounded,Math.hypot(game.st.vel.x,game.st.vel.z),game.st.vel.y,game.st.pos.y]); };
      feel.start=(v=0)=>{ const A=feel.arena(false); game.input.clear(); game.W.arena={...A,query:()=>[]}; game.mode='roam'; game.input.on=true; game.place(0,0,0,0); game.st.vel.z=v; game.acc=0; feel.log.length=0; };
      feel.go=(n,fps=60)=>{ const R=game.post.render; game.post.render=()=>{}; for(let i=0;i<n;i++) game.tick(1/fps); game.post.render=R; };
      feel.jumps=()=>{ let n=0; for(let i=1;i<feel.log.length;i++) if(feel.log[i-1][0]&&!feel.log[i][0]) n++; return n; };
      feel.state=()=>({touch:document.body.classList.contains('touch'),jumpBtn:getComputedStyle(document.querySelector('#k-jump')).display!=='none',keys:!!document.querySelector('#keys')&&getComputedStyle(document.querySelector('#keys')).display!=='none',held:Object.keys(game.input.held).length,stick:game.input.stick.id!==null,keysHeld:game.input.keys.size,down:document.querySelectorAll('#pad .down').length}); }""")
    c = cx.new_cdp_session(pg); W, H = size['width'], size['height']; sx, sy = (95, H - 160) if W < 500 else (170, H - 150)
    T = lambda kind, pts: c.send('Input.dispatchTouchEvent', {'type': kind, 'touchPoints': [{'x': x, 'y': y, 'id': i} for i, x, y in pts]}); go = lambda n, f=60: pg.evaluate(f'feel.go({n},{f})')
    def start(v=0): [pg.keyboard.up(k) for k in ('w', 'ShiftLeft', 'Space')]; pg.evaluate(f'feel.start({v})'); go(1)
    bx, by = pg.evaluate("(()=>{document.body.classList.add('touch');const r=document.querySelector('#k-jump').getBoundingClientRect();return [r.x+r.width/2,r.y+r.height/2]})()")
if sc in ('stick', 'stick_port'):
    B = lambda: pg.evaluate("(()=>{const r=document.querySelector('#stick').getBoundingClientRect(),n=document.querySelector('#nub').getBoundingClientRect(),s=game.input.stick;return {x:r.x+r.width/2,y:r.y+r.height/2,nx:n.x+n.width/2-r.x-r.width/2,ny:n.y+n.height/2-r.y-r.height/2,sx:s.x,sy:s.y,on:s.id!==null}})()")
    start(); T('touchStart', [(0, sx, sy)]); b0 = B(); worst = 0; dirs = 0; print('base at', (b0['x'], b0['y']), 'finger landed at', (sx, sy))
    def far(a, d, extra=()):
        T('touchMove', [(0, sx + d * math.cos(a), sy - d * math.sin(a)), *extra]); b = B(); return b, max(abs(b['x'] - b0['x']), abs(b['y'] - b0['y'])), abs(math.hypot(b['nx'], b['ny']) - 58), abs(math.atan2(math.sin(math.atan2(b['sy'], b['sx']) - a), math.cos(math.atan2(b['sy'], b['sx']) - a))), math.hypot(b['sx'], b['sy'])
    for k in range(8):
        for d in (70, 130, 260): b, s, kn, da, m = far(k * math.pi / 4, d); worst = max(worst, s); dirs += s == 0 and kn < 0.6 and da < 0.01 and abs(m - 1) < 0.001
    print(f'8 directions x 3 distances past the ring: {dirs} of 24 locked, knob on the ring, right direction, full strength; base moved {worst} px')
    w = 0; e = 0
    for i in range(72): b, s, kn, da, m = far(i * math.pi / 12, 200 + 60 * math.sin(i)); w = max(w, s); e = max(e, da)
    print(f'3 circles far outside: base moved {w} px, direction error at most {math.degrees(e):.2f} deg')
    T('touchStart', [(0, sx, sy - 200), (1, bx, by)]); w = 0
    for i in range(24): b, s, *_ = far(math.pi / 2, 200, [(1, bx - 9 * i, by - 4 * i)]); w = max(w, s, abs(b['sx']) + abs(b['sy'] - 1))
    print('jump finger dragged across towards the stick: stick or base changed by', round(w, 4), '| camera turned', pg.evaluate('game.input.dx!==0'))
    pg.evaluate("(()=>{window.scrollTo(0,120);document.documentElement.scrollTop=90;document.body.scrollTop=90;dispatchEvent(new Event('scroll'))})()"); b = B(); print('page scroll attempt: base moved', max(abs(b['x'] - b0['x']), abs(b['y'] - b0['y'])), 'px')
    for dh in (-60, 0): pg.set_viewport_size({'width': W, 'height': H + dh}); time.sleep(.3); b = B(); print(f'viewport {dh or "back to 0"} px high (Safari bars): base moved', max(abs(b['x'] - b0['x']), abs(b['y'] - b0['y'])), 'px, still held', b['on'])
    T('touchCancel', []); print('touchcancel: held', B()['on'], 'knob', B()['nx'], B()['ny'])
    for name, js in [('pause', "game.mode='run';game.ui.pause(true)"), ('app switch', "Object.defineProperty(document,'hidden',{value:true,configurable:true});document.dispatchEvent(new Event('visibilitychange'));delete document.hidden")]:
        pg.evaluate("game.mode='pause';game.ui.pause(false)"); start(); T('touchStart', [(0, sx, sy)]); T('touchMove', [(0, sx + 90, sy)]); a = B()['on']; pg.evaluate(js); print(name + ':', 'held before', a, 'after', B()['on']); T('touchCancel', [])
if sc == 'pc':
    pg.keyboard.press('KeyQ'); start(9.5); pg.keyboard.down('w'); pg.keyboard.down('ShiftLeft'); pg.keyboard.down('Space')
    for i in range(50): pg.keyboard.down('Space'); go(6)
    print('Space held 5 s with key repeat: jumps', pg.evaluate('feel.jumps()'), '(want 1)')
    for i in range(20): pg.evaluate("dispatchEvent(new KeyboardEvent('keydown',{code:'Space',key:' ',repeat:false}))"); go(6)
    print('20 more keydowns not marked as repeats, key never released: jumps', pg.evaluate('feel.jumps()'), '(want 1)'); pg.keyboard.up('Space')
    for bh in ('true', 'false'): pg.evaluate(f'feel.save.set.bhop={bh}'); start(9.5); pg.keyboard.down('w'); pg.keyboard.down('Space'); go(180); print(f'Auto bhop setting {bh}, Space held 3 s: jumps', pg.evaluate('feel.jumps()')); pg.keyboard.up('Space')
    pg.evaluate('feel.save.set.bhop=true')
    # one real press per landing, early or late by a set time (negative = before touching down)
    for ms in (-100, -60, -40, -20, 0, 33, 67, 100, 150):
        start(10.2); pg.keyboard.down('w'); pg.keyboard.down('ShiftLeft'); go(2); pg.keyboard.press('Space'); go(1); hops = 0
        for k in range(6):
            f = pg.evaluate("(()=>{const s=game.st;const g=22*game.mods.gravity;return s.grounded?0:(s.vel.y+Math.sqrt(s.vel.y**2+2*g*s.pos.y))/g})()"); n = round((f + ms / 1000) * 60); go(max(0, n)); pg.keyboard.press('Space'); go(max(1, round(-ms / 1000 * 60) + 2)); hops += not pg.evaluate('game.st.grounded')
        L = pg.evaluate("(()=>{const L=feel.log,g=[];let n=0;for(let i=1;i<L.length;i++){if(L[i][0])n++;else if(n){g.push(n);n=0}}return {ground:g.slice(1),v:Math.min(...L.slice(20).map(q=>q[1]))}})()"); print(f'press {ms:+4d} ms from landing: {hops} of 6 hops, physics steps on the ground {L["ground"]}, lowest speed {L["v"]:.2f}')
if sc == 'modes':
    S = lambda n: print(n.ljust(44), pg.evaluate('feel.state()'))
    start(9); T('touchStart', [(0, sx, sy)]); T('touchMove', [(0, sx, sy - 90)]); T('touchStart', [(0, sx, sy - 90), (1, bx, by)]); go(20); S('touch: stick and jump held')
    pg.keyboard.down('w'); go(1); S('key W while both fingers are down'); T('touchMove', [(0, sx, sy - 60), (1, bx - 30, by)]); go(10); S('  old fingers still moving'); T('touchCancel', []); pg.keyboard.down('ShiftLeft'); go(30); print('   running on keys at', pg.evaluate('+Math.hypot(game.st.vel.x,game.st.vel.z).toFixed(1)'))
    T('touchStart', [(0, sx, sy)]); go(1); S('touch again while W is still down'); T('touchEnd', []); go(60); print('   speed after letting go', pg.evaluate('+Math.hypot(game.st.vel.x,game.st.vel.z).toFixed(1)')); pg.keyboard.up('w'); pg.keyboard.up('ShiftLeft')
    pg.evaluate("for(const t of ['mousemove','mousedown','mouseup'])document.querySelector('#pad').dispatchEvent(new MouseEvent(t,{bubbles:true,clientX:200,clientY:200,movementX:9}))"); S('fake mouse events right after the touch'); pg.touchscreen.tap(400, 120); S('real tap with its own fake mouse events')
    time.sleep(1.1); pg.mouse.move(300, 200); pg.mouse.move(340, 220); S('real mouse moved'); pg.evaluate("game.ui.phone(true);game.ui.settings()"); vis = lambda: pg.evaluate("(()=>{const e=document.querySelector('#s-bhop').closest('label');return getComputedStyle(e).display!=='none'})()"); a = vis(); pg.touchscreen.tap(5, 5); print('Auto bhop toggle visible: PC', a, '| mobile', vis()); pg.evaluate("game.ui.phone(false)")
    pg.keyboard.press('KeyQ'); pg.evaluate('game.time+=0'); shot('pc')
if sc == 'pcroutes':
    # The bot steers; every jump is one real Space press through the browser's key events: down, held 90 ms, up
    print(pg.evaluate("""async()=>{ const {botInput}=await import('./src/bot.js'), out=[]; game.W.arena=feel.keep; game.W.killed=feel.kill; const read=game.input.read.bind(game.input); feel.save.set.bhop=true; const key=t=>dispatchEvent(new KeyboardEvent(t,{code:'Space',key:' '}));
      for(const plain of (feel.only?[true]:[true,false])) for(const id of (feel.only||['solana','kora','vexa','lumi'])){ await game.startRun(id); const mem={s:game.route.startS,plain}; let held=0,wait=0,n=0; game.input.read=st=>{ if(held>0&&--held===0){key('keyup');wait=6;} else if(wait>0)wait--; const b=botInput(st,game.route,mem); game.yaw=st.yaw; if(b.jump&&!held&&!wait){key('keydown');held=11;n++;} const k=read(st); return {...b,jump:k.jump,buffer:k.buffer}; };
        const R=game.post.render; game.post.render=()=>{}; for(let i=0;i<60*150&&!game.finish;i++) game.tick(1/60); game.post.render=R; game.input.read=read; key('keyup'); out.push(`${id.padEnd(7)} ${plain?'run and jump only':'with slides     '} ${game.finish?'finished '+game.run.t.toFixed(1)+' s':'NOT FINISHED'}, falls ${game.run.falls}, ${game.finish?'':'at '+game.run.s+' h '+(game.st.pos.y-game.route.path.at(game.run.s).y).toFixed(2)+', '}${n} Space presses, mode ${document.body.classList.contains('touch')?'mobile':'PC'}, stars ${game.finish?.got}, score ${game.style.score}`); game.toTown(); }
      return out.join('\\n'); }"""))
if sc == 'pcview':  # keyboard hints in roam and on a route
    pg.keyboard.press('KeyQ'); pg.evaluate("game.enter()"); pg.keyboard.press('KeyQ'); run(1); shot('roam'); pg.evaluate("game.startRun('solana')"); time.sleep(1.5); pg.evaluate("game.bot={s:6}"); run(4); shot('run')

# ---- airborne pose ----
if sc == 'airnum':
    # Pose numbers through one jump and through a hop chain: hand height above the shoulders, how straight the body is, foot spread
    feel_boot(); print(pg.evaluate(r"""async()=>{ const P=feel.P,out=[]; game.W.arena=feel.arena(false); for(const id of ['solana','kora','vexa','lumi']){ await feel.hero(id); const H=game.hero;
      for(const [name,plan] of [['single jump',t=>({jump:Math.abs(t-1)<0.005})],['hop chain',(t,s)=>({jump:t>1&&s.grounded})]]){ const st=P.createState({x:0,y:0,z:0}); st.vel.z=10; H.yaw=0; let t=0, air=0; const row=[]; for(let i=0;i<60*4;i++){ let ev={}; for(let k=0;k<2;k++){ const e=P.step(st,{fwd:1,right:0,sprint:true,jump:false,crouch:false,interact:false,...plan(t,st)},game.W.arena,1/120,game.mods); for(const q in e) if(e[q]) ev[q]=e[q]; t+=1/120; } if(ev.jump) air++; H.root.position.set(st.pos.x,st.pos.y,-st.pos.z); H.update(1/60,st,null,0,{ev}); if(air===(name[0]==='s'?1:3)&&!st.grounded&&row.length<48){ const L=feel.look(), sh=(L.leftUpperArm.u+L.rightUpperArm.u)/2; row.push([st.vel.y,(L.leftHand.u+L.rightHand.u)/2-sh,(L.leftHand.f+L.rightHand.f)/2-(L.leftUpperArm.f+L.rightUpperArm.f)/2,Math.abs(L.leftFoot.f-L.rightFoot.f),L.head.u-Math.min(L.leftFoot.u,L.rightFoot.u)]); } }
        out.push(id.padEnd(7)+name.padEnd(12)+[0,4,9,14,20,24,30,36,42].map(i=>row[i]?`${(row[i][1]*100).toFixed(0)}/${(row[i][2]*100).toFixed(0)}/${(row[i][3]*100).toFixed(0)}/${(row[i][4]*100).toFixed(0)}`:'').map(x=>x.padEnd(17)).join('')); } } return 'cm: hands above shoulders / hands ahead of shoulders / feet apart / head to lowest foot, at frame 0 4 9 14 20 24 30 36 42\n'+out.join('\n'); }"""))

if sc == 'air':
    # Reference check: side view of a standing jump, a running jump and the third hop of a chain, for all four
    pg.evaluate("feel.show(false)"); rows = []
    J = {'standing': ("{v:0}", 30, "t=>({fwd:0,sprint:false,jump:Math.abs(t-0.55)<0.005})", [0, 3, 3, 3, 4, 6, 7, 8, 8, 4]), 'hop 3': ("{v:10}", 0, "(t,s)=>({jump:t>0.3&&s.grounded})", [0, 2, 3, 3, 4, 6, 7, 8, 8, 5])}
    for h in os.environ.get('WHO', 'solana kora vexa lumi').split():
        pg.evaluate(f"feel.hero('{h}')")
        for k, (o, n0, plan, steps) in J.items():
            pg.evaluate(f"feel.sim(feel.arena(false),{o},{n0},{plan})"); want = 1 if k == 'standing' else 3; n = 0
            for i in range(400):
                pg.evaluate("feel.wasJ=game.st.vel.y;feel.adv(1)")
                if pg.evaluate("game.st.vel.y>feel.wasJ+4"): n += 1
                if n == want: break
            tot = 0
            for i, dn in enumerate(steps): pg.evaluate(f'feel.adv({dn})'); tot += dn; pg.evaluate("feel.shoot(1.571,3.3,0.95)"); rows.append(cell(f'{h} {k} {tot * 16.7:.0f} ms', int(os.environ.get('CELL', 200))))
    sheet(rows, 10, out + '_air.png')
if sc == 'airlong':
    pg.evaluate("feel.show(false)"); rows = []; T0 = "()=>({jump:false})"
    for h in os.environ.get('WHO', 'solana vexa').split():
        pg.evaluate(f"feel.hero('{h}')"); pg.evaluate(f"feel.sim(feel.arena(false),{{y:26,v:12,vy:7,air:true}},4,{T0})"); tot = 4
        for dn in [0, 12, 14, 16, 18, 16, 10, 5, 3, 6]: pg.evaluate(f'feel.adv({dn})'); tot += dn; pg.evaluate("feel.shoot(1.1,3.3,0.95)"); rows.append(cell(f'{h} fall {tot * 16.7:.0f} ms vy {pg.evaluate("game.st.vel.y"):.0f}', 200))
        pg.evaluate("feel.sim(feel.arena(false),{v:12},20,(t,s)=>({crouch:t>0.4&&t<0.8,jump:Math.abs(t-0.75)<0.005}))")
        for i in range(10): pg.evaluate("feel.shoot(1.2,3.3,0.95)"); rows.append(cell(f'{h} slide jump {i * 83} ms', 200)); pg.evaluate('feel.adv(5)')
        pg.evaluate("feel.show(true)"); pg.evaluate("feel.sim(feel.arena(true),{x:1.25,y:3,v:11,vy:4,air:true},20,t=>({jump:Math.abs(t-0.45)<0.005}))")
        for i in range(10): pg.evaluate("feel.shoot(2.3,3.6,0.95)"); rows.append(cell(f'{h} wall kick {i * 83} ms', 200)); pg.evaluate('feel.adv(5)')
        pg.evaluate("feel.show(false)"); pg.evaluate("feel.sim(feel.arena(false),{v:10},14,(t,s)=>({jump:t>0.2&&s.grounded}));feel.yr=0"); pg.evaluate("(()=>{const o=feel.plan;feel.plan=(t,s)=>{s.yaw=0.62*Math.sin(3.9*t);return {...o(t,s),...(s.grounded?{}:{fwd:0,right:Math.sign(Math.cos(3.9*t))})}}})()")
        for i in range(10): pg.evaluate("feel.shoot(3.14,3.8,0.95)"); rows.append(cell(f'{h} strafe {i * 133} ms', 200)); pg.evaluate('feel.adv(8)')
    sheet(rows, 10, out + '_long.png')
if sc == 'skirt':
    pg.evaluate(FEEL_JS); pg.evaluate("(async()=>{feel.P=await import('./src/physics.js'); feel.T=await import('three'); await feel.hero('solana');})()"); from PIL import Image; o = []
    pg.evaluate("game.enter()"); pg.evaluate("feel.shot=(az)=>{const C=game.camera,P=game.hero.root.position,a=game.hero.yaw+az;C.position.set(P.x+Math.sin(a)*3.3,P.y+1.2,P.z-Math.cos(a)*3.3);C.lookAt(P.x,P.y+0.85,P.z);C.fov=40;C.updateProjectionMatrix();game.post.render(game.scene,C,0);}")
    for w in ('stand', 'run'):
        if w == 'run': pg.evaluate("game.input.keys.add('KeyW');game.input.keys.add('ShiftLeft')")
        run(2); pg.evaluate("feel.shot(1.4)"); im = Image.open(shot('sk')).convert('RGB'); W0, H0 = im.size; o.append(im.crop(((W0 - H0) // 2, 0, (W0 + H0) // 2, H0)).resize((330, 330)))
    S = Image.new('RGB', (660, 330)); S.paste(o[0], (0, 0)); S.paste(o[1], (330, 0)); S.save(out + '_skirt.png')
if sc == 'airclose':
    # Front and back close-ups of the stretch and the strut: look for clipping and twisted shoulders
    pg.evaluate("feel.show(false)"); rows = []
    for h in ['solana', 'kora', 'vexa', 'lumi']:
        pg.evaluate(f"feel.hero('{h}')")
        for v0 in (0, 12):
            pg.evaluate(f"feel.sim(feel.arena(false),{{v:{v0}}},24,t=>({{fwd:{1 if v0 else 0},sprint:{'true' if v0 else 'false'},jump:Math.abs(t-0.45)<0.005}}))")
            for k, dn in (('back', 5), ('stretch', 13), ('strut', 11)): 
                pg.evaluate(f'feel.adv({dn})')
                if v0 == 0 or k != 'back':
                    for az in (0.45, 2.7): pg.evaluate(f"feel.shoot({az},2.3,1.2)"); rows.append(cell(f'{h} {k}', 250))
    sheet(rows, 10, out + '_close.png')
if sc == 'aircheck':
    # Frame by frame over whole flights: snaps, T-poses, frozen frames, broken numbers, and what each hop reaches
    feel_boot(); print(pg.evaluate(r"""async()=>{ const P=feel.P,out=[],keep=game.W.arena,J=['head','leftHand','rightHand','leftFoot','rightFoot']; const cases={ '(sprint)':[2.6,()=>feel.arena(false),{},()=>({})], 'single jump':[2.6,()=>feel.arena(false),{},t=>({jump:Math.abs(t-1)<0.005})], '10 hops':[9.6,()=>feel.arena(false),{},(t,s)=>({jump:t>1&&s.grounded})], 'long fall':[3.2,()=>feel.arena(false),{y:60,v:12,air:true},()=>({})], 'slide jump':[2.6,()=>feel.arena(false),{},t=>({crouch:t>1&&t<1.35,jump:Math.abs(t-1.3)<0.005})], 'wall kick':[1.8,()=>feel.arena(true),{x:1.25,y:5,v:11,vy:4,air:true},t=>({jump:Math.abs(t-0.5)<0.005})] };
      for(const id of ['solana','kora','vexa','lumi']){ await feel.hero(id); const H=game.hero; for(const k in cases){ const [sec,A,o,plan]=cases[k], ar=A(); game.W.arena={...ar,query:()=>ar.boxes}; const st=P.createState({x:o.x||0,y:o.y||0,z:0}); st.vel.z=o.v??10; st.vel.y=o.vy||0; if(o.air) st.grounded=false; H.yaw=0; H.warp(); for(const q in H.w) if(q[0]!=='_') H.w[q]=0, H.w['_'+q]=0; H.w[o.air?'air':'run']=1; let t=0,snap=0,tp=0,still=9,nan=0,hops=0,hi=-9,lo=9,split=0,best=[]; const h=[]; for(let i=0;i<sec*60;i++){ let ev={}; for(let q=0;q<2;q++){ const e=P.step(st,{fwd:1,right:0,sprint:true,jump:false,crouch:false,interact:false,...plan(t,st)},game.W.arena,1/120,game.mods); for(const w in e) if(e[w]) ev[w]=e[w]; t+=1/120; }
            H.root.position.set(st.pos.x,st.pos.y,-st.pos.z); H.update(1/60,st,null,0,{ev,land:st.grounded?0:Math.min(0.4,(st.vel.y+Math.sqrt(st.vel.y**2+2*22*game.mods.gravity*Math.max(0,st.pos.y)))/(22*game.mods.gravity))}); const L=feel.look(); h.push(L); const sh=(L.leftUpperArm.u+L.rightUpperArm.u)/2, n=h.length; if(J.some(j=>!isFinite(L[j].u+L[j].r))) nan++;
            if(n>12){ let mv=0; for(const j of J){ const a=['r','f','u'].map(c=>h[n-1][j][c]-2*h[n-2][j][c]+h[n-3][j][c]); snap=Math.max(snap,Math.hypot(...a)); mv=Math.max(mv,Math.hypot(...['r','f','u'].map(c=>h[n-1][j][c]-h[n-2][j][c]))); } if(!st.grounded) still=Math.min(still,mv); const flat=s=>Math.abs(L[s+'Hand'].u-sh)<0.07&&Math.abs(L[s+'Hand'].r)>0.55; if(!st.grounded&&flat('left')&&flat('right')&&Math.abs(L.leftFoot.f-L.rightFoot.f)<0.12) tp++; }
            if(ev.jump){ if(hops) best.push([hi,lo,split]); hops++; hi=-9; lo=9; split=0; } if(!st.grounded){ hi=Math.max(hi,(L.leftHand.u+L.rightHand.u)/2-sh); lo=Math.min(lo,L.head.u-Math.min(L.leftFoot.u,L.rightFoot.u)); split=Math.max(split,Math.abs(L.leftFoot.f-L.rightFoot.f)); } }
          out.push(id.padEnd(7)+k.padEnd(12)+`snap ${(snap*100).toFixed(0).padStart(2)} cm, T-pose frames ${tp}, slowest air frame moves ${(still*1000).toFixed(1)} mm, broken ${nan}`+(k==='10 hops'?`, ${hops} hops, every hop: hands up to ${(Math.min(...best.map(b=>b[0]))*100).toFixed(0)} cm over shoulders, squash to ${(Math.max(...best.map(b=>b[1]))*100).toFixed(0)} cm, strut ${(Math.min(...best.map(b=>b[2]))*100).toFixed(0)} cm`:'')); } } game.W.arena=keep; return out.join('\n'); }"""))
if sc == 'airgame':  # the real game camera: one hop on Kora's route, touch buttons showing
    pg.evaluate("game.enter();document.body.classList.add('touch');game.startRun('kora')"); time.sleep(1.5); pg.evaluate("game.bot={s:6}"); run(3); pg.evaluate("feel=0;game.bot=null;game.input.touch=true;game.input.stick.id=9;game.input.stick.y=1;game.input.held.jump=5")
    pg.evaluate("(()=>{const R=game.post.render;game.post.render=()=>{};for(let i=0;i<200&&!(game.st.vel.y>7);i++)game.tick(1/60);game.post.render=R})()")
    for i, n in enumerate((3, 10, 9, 14)): pg.evaluate(f"(()=>{{const R=game.post.render;game.post.render=()=>{{}};for(let i=0;i<{n - 1};i++)game.tick(1/60);game.post.render=R;game.tick(1/60)}})()"); shot(f'g{i}')
