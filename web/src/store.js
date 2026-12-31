// Saves, settings and style scoring (StyleComboTracker.cs and the star rules from RouteRunManager.cs)
const KEY = 'koihop.save.v1'; const base = () => ({ hero: 'solana', runs: {}, dates: {}, set: { sens: 1, strafe: true, bhop: true, follow: true, voice: 1, quality: 'auto', left: false, inv: false, fps: false, fx: { blur: false } }, seen: {} });
export const save = base(); try { const d = JSON.parse(localStorage.getItem(KEY)); if (d) { Object.assign(save, d); save.set = { ...base().set, ...d.set, fx: { ...base().set.fx, ...d.set?.fx } }; } } catch { }
export const persist = () => { try { localStorage.setItem(KEY, JSON.stringify(save)); } catch { } };
export const stars = id => save.runs[id]?.stars || 0, hearts = id => save.dates[id] || 0;
// Date n opens once date n-1 is done and the route has n stars
export const nextDate = id => { const n = hearts(id) + 1; return n > 3 ? null : { n, open: stars(id) >= n }; };

export const RANKS = ['D', 'C', 'B', 'A', 'S', 'SS', 'SSS'], TITLES = ['Drifting', 'Cruise', 'Breezy', 'Apex flow', 'Stylish', 'Super stylish', 'Untouchable'];
const TH = [0, 200, 450, 750, 1100, 1450, 1800], DECAY = [26, 42, 60, 82, 108, 138, 175], PTS = { slam: 250, whip: 250, pole: 175, kick: 145, wall: 125, slide: 120, carve: 120, land: 100 };
export const LABEL = { slam: 'Slam bounce', whip: 'Inertia whip', pole: 'Speed pole', kick: 'Wall kick', wall: 'Wall run', slide: 'Slide boost', carve: 'Air carve', land: 'Clean landing' };
export class Style {
  constructor() { this.reset(); }
  reset() { this.h = []; this.t = this.meter = this.hold = this.score = this.combo = this.rank = this.peak = this.same = 0; this.last = null; this.cd = {}; this.air = null; this.fast = 0; this.lastLand = this.lastSlide = -9; }
  rankFor(m) { let r = 0; TH.forEach((v, i) => { if (m >= v) r = i; }); return r; }
  hit(k) { while (this.h.length && this.t - this.h[0][1] > 10) this.h.shift(); const rep = this.last === k && this.h.length; this.same = rep ? this.same + 1 : 0; const prior = this.h.filter(q => q[0] === k).length, stale = this.same === 1 ? 0.32 : this.same === 2 ? 0.1 : this.same >= 3 ? 0 : prior === 0 ? 1 : prior === 1 ? 0.85 : 0.62;
    if (this.h.length >= 6) this.h.shift(); this.h.push([k, this.t]); const d = new Set(this.h.map(q => q[0])).size, mult = this.same ? 1 : 1 + 0.25 * Math.max(0, d - 1), pts = Math.round(PTS[k] * mult * stale);
    if (!this.same) { this.combo++; this.hold = Math.max(this.hold, 2.3 + 1.5 * Math.min(1, (d - 1) / 5)); } else if (this.same === 1) this.hold = Math.max(this.hold, 0.3); this.last = k; this.score += pts; let m = Math.min(2100, this.meter + pts); if (d <= 1) m = Math.min(m, TH[2] - 15); this.meter = m; this.rank = this.rankFor(m); this.peak = Math.max(this.peak, this.rank); return { k, pts, mult, stale: stale < 0.7 }; }
  step(dt, v) { this.t += dt; if (v > 18) { this.fast += dt; if (this.fast >= 1) { this.fast -= 1; this.score += 50; if (this.meter > 0) this.hold = Math.max(this.hold, 0.35); } } if (this.hold > 0) { this.hold -= dt; return; } if (this.meter <= 0) return; const f = v >= 18 ? 0.55 : v >= 8 ? 1 - 0.45 * (v - 8) / 10 : v >= 4 ? 1.35 - 0.35 * (v - 4) / 4 : 1.45; this.meter = Math.max(0, this.meter - DECAY[this.rank] * f * dt); this.rank = this.rankFor(this.meter); if (!this.meter) { this.combo = this.same = 0; this.last = null; } }
  fall() { const t = Math.max(0, this.rank - 2); this.meter = t ? Math.min(this.meter * 0.3, TH[t] + 25) : 0; this.hold = this.combo = this.same = 0; this.last = null; this.h = []; this.rank = this.rankFor(this.meter); }
  // Turn physics events into scored moves
  feed(ev, dm, st, dt) { const out = [], v = Math.hypot(st.vel.x, st.vel.z), once = (key, cd) => { if (this.t - (this.cd[key] ?? -9) < cd) return false; this.cd[key] = this.t; return true; }, cell = a => a + Math.round(st.pos.x / 3) + '_' + Math.round(st.pos.z / 8); this.step(dt, v);
    if (ev.wallRun && once(cell('w'), 2.5)) out.push(this.hit('wall')); if (ev.wallJump && once(cell('k'), 2)) out.push(this.hit('kick')); if (ev.pole && once('p' + st.lastPole, 2.5)) out.push(this.hit('pole')); if (ev.slide && v >= 5.8 && this.t - this.lastSlide >= 0.75) { this.lastSlide = this.t; out.push(this.hit('slide')); }
    if (dm.slam) out.push(this.hit('slam')); if (dm.whip) out.push(this.hit('whip')); if (ev.landed && !dm.slam && v >= 9.5 && ev.impact >= 5 && this.t - this.lastLand >= 1.25) { this.lastLand = this.t; out.push(this.hit('land')); }
    if (st.grounded) this.air = null; else if (!this.air) this.air = { v, x: st.vel.x / (v || 1), z: st.vel.z / (v || 1), done: false }; else if (!this.air.done && !ev.pole) { const a = this.air, c = v >= 10.5 ? Math.acos(Math.max(-1, Math.min(1, a.x * st.vel.x / v + a.z * st.vel.z / v))) * 57.3 : 0; if (v >= a.v + 1.8 || c >= 28) { a.done = true; out.push(this.hit('carve')); } } return out; }
  stars(time, r, falls) { const par = time <= r.par, two = time <= r.two; if (par && this.peak >= 4 && this.score >= r.style && !falls) return 3; if ((two && (this.peak >= 3 || this.score >= r.style * 0.6)) || (par && this.score >= r.style * 0.45)) return 2; return 1; }
}
