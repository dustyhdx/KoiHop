// Touch controls on phones and tablets, keyboard and mouse on PC. Produces the exact MovementInput the C# controller builds.
import { save } from './store.js';
import { clamp } from './physics.js';
export const PC_BUFFER = 0.05; // seconds a Space press waits for the ground. Short, so hops on PC need timing. Touch keeps the longer K.Buffer.
// First guess only: a coarse main pointer without hover is a phone or tablet, also an iPad that calls itself a Mac. A touchscreen laptop has a mouse or trackpad as its main pointer.
const guess = () => { const q = m => matchMedia(m).matches; return q('(pointer: coarse)') || (navigator.maxTouchPoints > 0 && !q('(any-pointer: fine)')); };
export class Input {
  constructor(el) { this.el = el; this.keys = new Set(); this.stick = { x: 0, y: 0, id: null }; this.held = {}; this.edge = {}; this.dx = this.dy = 0; this.idle = 9; this.touch = guess(); this.down = new Set(); this.fingers = new Set(); this.lastTouch = -1e4; this.moved = 0; this.on = false; this.looks = new Map(); this.yr = 0; const $ = q => document.querySelector(q), pad = $('#pad'), base = $('#stick'), nub = $('#nub');
    const opt = { passive: false }; for (const t of ['gesturestart', 'gesturechange', 'dblclick', 'contextmenu', 'selectstart']) document.addEventListener(t, e => e.preventDefault(), opt); document.addEventListener('touchmove', e => { if (!e.target.closest?.('.scroll')) e.preventDefault(); }, opt);
    // What the player really uses decides the mode. Runs before everything else. Mouse events right after a touch are the browser's fake ones.
    const finger = e => { if (e.pointerType === 'mouse') return; this.lastTouch = performance.now(); if (e.type === 'pointerdown') { this.fingers.add(e.pointerId); this.setTouch(true); } else if (e.type !== 'pointermove') this.fingers.delete(e.pointerId); };
    const mouse = e => { if (e.pointerType !== 'mouse' || !this.touch || this.faked()) return; this.moved = e.type === 'pointerdown' ? 99 : this.moved + Math.abs(e.movementX) + Math.abs(e.movementY); if (this.moved > 6) this.setTouch(false); };
    for (const t of ['pointerdown', 'pointermove', 'pointerup', 'pointercancel']) addEventListener(t, e => { finger(e); mouse(e); }, true);
    pad.addEventListener('pointerdown', e => { if (e.pointerType === 'mouse') return; e.preventDefault(); if (!this.on) return; const b = e.target.closest?.('[data-b]'), left = (e.clientX < innerWidth * 0.45) !== save.set.left;
      if (b) { const n = b.dataset.b; this.held[n] = e.pointerId; this.edge[n] = 'touch'; b.classList.add('down'); this.looks.set(e.pointerId, { x: e.clientX, y: e.clientY, b }); }
      else if (left && this.stick.id === null) { this.stick.id = e.pointerId; this.stick.ox = e.clientX; this.stick.oy = e.clientY; base.style.transform = `translate(${e.clientX}px,${e.clientY}px)`; base.classList.add('on'); // locked here until this finger lifts
        this.move(e, base, nub); }
      else this.looks.set(e.pointerId, { x: e.clientX, y: e.clientY }); }, opt); // no explicit capture: a touch stays with the pad by itself, and handing it over can end the hold early on iOS
    pad.addEventListener('touchstart', e => e.preventDefault(), opt); // stops iOS text selection, magnifier, long-press menu and double-tap zoom
    pad.addEventListener('pointermove', e => { if (e.pointerId === this.stick.id) return this.move(e, base, nub); const l = this.looks.get(e.pointerId); if (!l) return; const s = save.set.sens * 0.0052 * (innerWidth < 600 ? 1.15 : 1); this.dx += (e.clientX - l.x) * s; this.dy += (e.clientY - l.y) * s * (save.set.inv ? -1 : 1); l.x = e.clientX; l.y = e.clientY; if (e.clientX - l.x || 1) this.idle = 0; }, opt);
    const up = e => { if (e.pointerId === this.stick.id) { this.stick.id = null; this.stick.x = this.stick.y = 0; base.classList.remove('on'); nub.style.transform = ''; } const l = this.looks.get(e.pointerId); if (l?.b) { l.b.classList.remove('down'); if (this.held[l.b.dataset.b] === e.pointerId) delete this.held[l.b.dataset.b]; } this.looks.delete(e.pointerId); }; for (const t of ['pointerup', 'pointercancel']) addEventListener(t, up, true);
    for (const t of ['touchend', 'touchcancel']) addEventListener(t, e => { if (!e.touches.length) this.lift(); }, true); // no finger left on the glass: nothing may stay held
    document.addEventListener('visibilitychange', () => { if (document.hidden) this.clear(); }); addEventListener('pagehide', () => this.clear());
    addEventListener('keydown', e => { const c = e.code; if (!c || /^(Audio|Volume|Media|Browser|Launch|Power|Sleep|WakeUp)/.test(c)) return; if (this.on && ['Space', 'ArrowUp', 'ArrowDown', 'Tab'].includes(c)) e.preventDefault();
      if (e.repeat || this.down.has(c)) return; this.down.add(c); this.setTouch(false); this.keys.add(c); // one press counts once, until the key really comes up
      if (this.on && c === 'Space') this.edge.jump = 'key'; if (this.on && c === 'KeyE') this.edge.pole = 'key'; this.onkey?.(c); });
    addEventListener('keyup', e => { this.keys.delete(e.code); this.down.delete(e.code); if (/^Meta/.test(e.code)) { this.down.clear(); this.keys.clear(); } }); // macOS sends no keyup for keys released while Cmd is held
    addEventListener('blur', () => { this.down.clear(); this.fingers.clear(); this.clear(); }); addEventListener('orientationchange', () => this.clear());
    pad.addEventListener('mousedown', () => { if (this.faked()) return; if (this.on) { try { const p = pad.requestPointerLock?.(); p?.catch?.(() => { }); } catch { } this.drag = true; } }); addEventListener('mouseup', () => { this.drag = false; }); addEventListener('mousemove', e => { if (!this.on || this.touch || !(document.pointerLockElement || this.drag)) return; const s = save.set.sens * 1.8 * 0.022 * Math.PI / 180 * (document.pointerLockElement ? 1 : 3); this.dx += e.movementX * s; this.dy += e.movementY * s; this.idle = 0; }); }
  faked() { return this.fingers.size > 0 || performance.now() - this.lastTouch < 900; }
  setTouch(t) { this.moved = 0; if (this.touch === t) return; this.touch = t; document.body.classList.toggle('touch', t); this.clear(); if (t) { try { document.exitPointerLock?.(); } catch { } } this.onmode?.(t); }
  // Only the knob moves. Past the ring it stays on the edge at full strength, and the direction still follows the thumb from the locked centre.
  move(e, base, nub) { const R = 58, x = e.clientX - this.stick.ox, y = e.clientY - this.stick.oy, l = Math.hypot(x, y), k = Math.min(1, l / R) / (l || 1); this.stick.x = x * k; this.stick.y = -y * k; nub.style.transform = `translate(${this.stick.x * R}px,${-this.stick.y * R}px)`; }
  clear() { this.keys.clear(); this.edge = {}; this.drag = false; this.dx = this.dy = this.yr = 0; this.lift(); }
  lift() { this.held = {}; this.stick.id = null; this.stick.x = this.stick.y = 0; this.looks.clear(); document.querySelectorAll('#pad .down').forEach(b => b.classList.remove('down')); document.querySelector('#stick').classList.remove('on'); document.querySelector('#nub').style.transform = ''; }
  look(dt) { const o = [this.dx, this.dy]; this.dx = this.dy = 0; this.idle += dt; const r = o[0] / Math.max(dt, 0.004); this.yr += (r - this.yr) * (1 - Math.exp(-18 * dt)); return o; }
  read(st) { const K = c => this.keys.has(c), s = this.stick; let f = 0, r = 0, sprint = K('ShiftLeft'); if (s.id !== null) { const m = Math.hypot(s.x, s.y); if (m > 0.16) { f = s.y; r = s.x; sprint = m > 0.82; if (m > 0.82) { f /= m; r /= m; } if (Math.abs(r) < 0.24 * Math.abs(f)) r = 0; } } else { f = (K('KeyW') || K('ArrowUp') ? 1 : 0) - (K('KeyS') || K('ArrowDown') ? 1 : 0); r = (K('KeyD') || K('ArrowRight') ? 1 : 0) - (K('KeyA') || K('ArrowLeft') ? 1 : 0); }
    const i = { fwd: f, right: r, sprint, jump: !!this.edge.jump, buffer: this.edge.jump === 'key' ? PC_BUFFER : undefined, crouch: K('KeyC') || K('ControlLeft') || this.held.slide != null, interact: !!this.edge.pole, leanL: K('KeyQ'), leanR: K('KeyE') };
    // Auto bhop belongs to the touch button alone: held.jump is only ever set by a finger on it, never by a key, whatever mode is showing.
    // It jumps on the first physics step after touching down, before any ground friction. Only from the ground, so wall kicks and poles need a fresh press.
    if (save.set.bhop && st.grounded && this.held.jump != null) i.jump = true;
    // Touch strafe assist: turning the camera mid-air steers like a mouse player tapping A or D with the turn
    if (save.set.strafe && this.touch && !st.grounded && !st.wallRunning && f > 0.3 && Math.abs(this.yr) > 0.5) { i.right = clamp(this.yr * 1.5, -1, 1); i.fwd = 0; }
    this.edge = {}; return i; }
}
