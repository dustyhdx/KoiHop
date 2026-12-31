// Port of DualMassSystem.cs: two spring-damped masses that push back on the player's velocity.
import { K, clamp, clamp01, lerp, hSpeed, applyCaps } from './physics.js';
const V = () => ({ x: 0, y: 0, z: 0 });
const len = a => Math.sqrt(a.x * a.x + a.y * a.y + a.z * a.z);
const clampMag = (a, m) => { const l = len(a); if (l > m) { const k = m / l; a.x *= k; a.y *= k; a.z *= k; } return a; };
const { max, min, abs, exp, sqrt } = Math;

export class DualMass {
  constructor() { this.upper = { m: 1, o: V(), v: V() }; this.lower = { m: 1, o: V(), v: V() }; this.su = { m: 1, o: V(), v: V() }; this.sl = { m: 1, o: V(), v: V() }; this.reset(V(), true, { torso: 1, glute: 1 }); }
  reset(vel, grounded, s) {
    for (const b of [this.upper, this.lower, this.su, this.sl]) { b.o = V(); b.v = V(); }
    this.prev = { ...vel }; this.borrowed = V(); this.wasG = grounded; this.settle = 0;
    this.armT = this.armS = this.lArmT = this.lArmS = this.prevStrafe = this.whipCd = this.slam = 0;
  }
  get load() { return clamp01(0.5 * (len(this.upper.o) + len(this.lower.o))); }
  step(st, input, ev, s, dt) {
    const out = {}, v = st.vel;
    this.upper.m = this.su.m = max(0.05, 0.3 * s.torso); this.lower.m = this.sl.m = max(0.05, 0.3 * s.glute);
    const un = clamp01((s.torso - 0.5) / 1.5), ln = clamp01((s.glute - 0.5) / 1.5);
    this.whipCd = max(0, this.whipCd - dt);
    this.armT = max(0, this.armT - dt); if (this.armT <= 0) this.armS = 0;
    this.lArmT = max(0, this.lArmT - dt); if (this.lArmT <= 0) this.lArmS = 0;
    this.slam = max(0, this.slam - dt);
    if (!this.wasG && st.grounded) this.borrowed.y = 0;
    if (ev.landed && ev.impact >= 11) this.slam = 0.16;
    if (ev.jump && this.slam > 0) {
      v.y = min(K.MaxUp, K.Jump * (1 + 0.6 * ln * s.slamH));
      const h = 1 + 0.2 * ln * s.slamX; v.x *= h; v.z *= h; this.slam = 0;
      out.slam = true; out.slamStrength = clamp01(ln * s.slamH);
    }
    const ps = hSpeed(v), idle = abs(input.fwd) < 0.05 && abs(input.right) < 0.05;
    const low = 1 - clamp01((ps - 0.35) / (2.0 - 0.35));
    const target = st.grounded && !st.sliding ? clamp01(idle ? max(0.75, low) : low * 0.7) : 0;
    this.settle = lerp(this.settle, target, 1 - exp(-(target > this.settle ? 16 : 24) * dt));
    const S = this.settle;
    const uD = lerp(s.damping, max(s.damping, 0.92), S * 0.8), lK = s.stiffness * lerp(1, 1.75, S), lD = lerp(s.damping, max(s.damping, 0.98), S);
    const dv = { x: v.x - this.prev.x, y: v.y - this.prev.y + ev.gravity, z: v.z - this.prev.z }, B = this.borrowed;
    if (st.grounded && !st.sliding && B.x * B.x + B.y * B.y + B.z * B.z > 1e-6) { const k = K.GroundFriction * dt; dv.x += B.x * k; dv.y += B.y * k; dv.z += B.z * k; }
    clampMag(dv, 10);
    const rx = Math.cos(st.yaw), rz = -Math.sin(st.yaw), lat = a => a.x * rx + a.z * rz;
    const ldv = { ...dv };
    if (S > 0.5 && idle) { const k = lat(ldv) * 0.65 * S; ldv.x -= rx * k; ldv.z -= rz * k; }
    const cs = input.right > 0.1 ? 1 : input.right < -0.1 ? -1 : 0;
    const steady = st.grounded && !st.sliding && cs !== 0 && cs === this.prevStrafe && abs(lat(dv)) < 0.08;
    const up = V(), lp = V(), sub = dt * 0.25;
    body(this.upper, dv, s.stiffness, uD, sub, up);
    body(this.lower, ldv, lK, steady ? max(lD, 0.78) : lD, sub, lp);
    if (S > 0.35 && st.grounded) { const b = exp(-10.5 * clamp(s.landing, 0.85, 1.4) * S * dt), L = this.lower; L.o.x *= b; L.o.z *= b; L.v.x *= b; L.v.z *= b; }
    const lo = lat(this.lower.o), lv = lat(this.lower.v);
    if (s.feedback > 0) {
      const push = { x: up.x + lp.x, y: up.y + lp.y, z: up.z + lp.z }, l = lat(push), k = (st.grounded && !st.sliding ? 0.28 : 0.45) - 1;
      push.x = (push.x + rx * l * k) * s.feedback; push.z = (push.z + rz * l * k) * s.feedback; push.y = st.grounded ? 0 : push.y * 0.15;
      if (st.wallRunning) { const d = push.x * st.wallN.x + push.z * st.wallN.z; push.x -= st.wallN.x * d; push.z -= st.wallN.z * d; }
      const f = dt / 0.3;
      for (const a of ['x', 'y', 'z']) { v[a] += push[a]; B[a] += push[a]; const r = B[a] * f; v[a] -= r; B[a] -= r; }
    } else this.borrowed = V();

    const hs = hSpeed(v), ceil = min(s.whipCap, K.HardCap);
    if (st.grounded) { this.armT = this.armS = 0; }
    else if (this.whipCd <= 0) {
      const uo = lat(this.upper.o), uv = lat(this.upper.v);
      if (abs(uo) > 0.25) { this.armS = uo > 0 ? 1 : -1; this.armT = 0.28; }
      if (this.armT > 0 && this.armS && uv * -this.armS > 0.15 && input.right * -this.armS > 0.1) {
        whip(v, 1 + 0.05 * s.torso * s.whip, s.whip, ceil); this.whipCd = 0.8; this.armT = this.armS = this.lArmT = this.lArmS = 0; out.whip = true;
      }
    }
    if (!out.whip && this.whipCd <= 0 && s.glute >= 1.2) {
      const fast = !st.grounded || hs >= 8.5;
      if (fast && abs(lo) > 0.22 && cs && cs !== this.prevStrafe) { this.lArmS = lo > 0 ? 1 : -1; this.lArmT = 0.28; }
      if (this.lArmT > 0 && this.lArmS && fast && lv * -this.lArmS > 0.25 && input.right * -this.lArmS > 0.1) {
        whip(v, 1 + 0.045 * s.glute * s.whip, s.whip, ceil); this.whipCd = 0.8; this.lArmT = this.lArmS = 0; out.whip = true;
      }
    }
    this.prevStrafe = cs;
    applyCaps(v, dt);
    this.secondary(st, ev, out, dv, rx, rz, sub, dt, un, ln);
    st.peak = max(st.peak, hSpeed(v));
    this.prev = { ...v }; this.wasG = st.grounded;
    return out;
  }
  // Visual only: drives the body follow-through, never the velocity.
  secondary(st, ev, dm, dv, rx, rz, sub, dt, un, ln) {
    const fx = Math.sin(st.yaw), fz = Math.cos(st.yaw), S = this.settle, v = st.vel;
    const go = (b, n, gain, jump, land, sp, fr, hiK, loK, hiD, loD, sK, nD, dvk, bleedDv) => {
      let ix = 0, iy = 0, iz = 0;
      if (ev.jump) iy -= jump * gain * (dm.slam ? 1.45 + 0.55 * dm.slamStrength : 1);
      if (ev.landed) iy -= land * clamp(ev.impact / 12, 0.35, 1.85) * (ev.impact >= 11 ? 1.35 : 1) * gain;
      if (ev.sprintStart) { ix -= fx * sp * gain; iz -= fz * sp * gain; iy += 0.7 * gain; }
      if (ev.sprintStop) { ix += fx * sp * 0.9 * gain; iz += fz * sp * 0.9 * gain; iy -= 0.6 * gain; }
      if (dm.whip) { const l = v.x * rx + v.z * rz >= 0 ? -4 : 4; ix += rx * l * gain; iz += rz * l * gain; iy += 1.1 * gain; }
      b.v.x += ix; b.v.y += iy; b.v.z += iz;
      const k = lerp(hiK, loK, n) * lerp(1, sK, S), d0 = lerp(hiD, loD, n), d = lerp(d0, max(d0, nD), S);
      let q = dvk; if (S > 0.55 && st.grounded) q *= 1 - bleedDv * S;
      body(b, { x: dv.x * q, y: dv.y * q, z: dv.z * q }, k, d, sub, V());
      if (S > 0.35 && st.grounded) { const e = exp(-9.5 * S * dt); for (const a of ['x', 'y', 'z']) { b.o[a] *= e; b.v[a] *= e; } }
    };
    go(this.su, un, lerp(0.24, 1.48, un), 3.6, 4.8, 2.4, 0, 148, 54, 0.76, 0.26, 1.55, 0.94, lerp(0.45, 1.25, un), 0.55);
    go(this.sl, ln, lerp(0.22, 1.5, ln), 3.2, 5.4, 2.2, 0, 152, 56, 0.78, 0.28, 1.65, 0.95, lerp(0.4, 1.25, ln), 0.65);
  }
}
function whip(v, mult, burst, cap) {
  const p = hSpeed(v); if (p <= 0.05) return;
  let t = p * mult; if (burst > 1.2) t = max(t, p + (burst - 1) * 3.2);
  t = min(min(t, max(p, cap)), K.HardCap); v.x *= t / p; v.z *= t / p;
}
function body(b, dv, k, ratio, sub, push) {
  b.v.x -= dv.x; b.v.y -= dv.y; b.v.z -= dv.z;
  const c = 2 * ratio * sqrt(k * b.m);
  for (let i = 0; i < 4; i++) {
    for (const a of ['x', 'y', 'z']) { b.v[a] -= (k * b.o[a] + c * b.v[a]) / b.m * sub; b.o[a] += b.v[a] * sub; }
    clampMag(b.o, 1);
    for (const a of ['x', 'y', 'z']) push[a] += (k * b.o[a] + c * b.v[a]) * sub;
  }
}
