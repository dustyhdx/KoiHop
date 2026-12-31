// Port of KinetaPhysics.cs (120 Hz). Physics space matches Unity: +Z forward, +X right, yaw turns right.
// Added for the web world: arena.terrain, an optional heightfield sampler that behaves like one big ramp.
export const DT = 1 / 120;
export const K = {
  Gravity: 22, Walk: 7.5, GroundAccel: 14, GroundFriction: 6, StopSpeed: 1.8,
  MaxAirWish: 3.2, AirAccel: 28, Jump: 8.6, Coyote: 0.11, Buffer: 0.12,
  Sprint: 1.4, SprintAccel: 1.25, FovPulseMax: 12,
  Stand: 1.8, Crouch: 0.9, StandEye: 1.62, CrouchEye: 0.78, Radius: 0.42,
  SlideEntry: 5.8, SlideBoost: 14.2, SlideFriction: 0.95, SlideMin: 3.6, SlideDownhill: 42, SlideMax: 34,
  CrouchWalk: 4.2, LeanAngle: 15, LeanOffset: 0.42,
  WallDetect: 1, WallMin: 5, WallFall: -1.5, WallEntry: 1.15, WallOut: 11.5, WallUp: 8.8, WallTilt: 12, WallCooldown: 0.24,
  PoleRadius: 5.5, PoleMult: 1.18, PoleMin: 16.5, PoleMax: 22, PoleUp: 9.2, PoleUpAssist: 6.2, PoleMaxUp: 21, PoleCooldown: 0.45, PoleChain: 0.08,
  SoftCap: 32, HardCap: 36, SoftDrag: 4.5, MaxUp: 23, Terminal: -42,
};
// Web movement balance: bunny hopping is the fastest way to travel, everything else keeps or redirects speed.
// Set FEEL.on = false to get the unmodified C# behaviour back (tools/parity.mjs does).
export const FEEL = {
  on: true,
  slideGain: 1.1,         // m/s a fresh slide adds on flat ground...
  slideGainCap: 1.06,     // ...but never past this multiple of her own run speed, and nothing if she is already faster
  slideFresh: 2.2,        // seconds until a slide is fully fresh again; sooner means less boost and more friction
  slideFriction: 1.0,     // flat slide friction (C#: 0.95), still scaled per heroine
  slideStale: 3.2,        // extra friction multiplier for a completely stale slide
  slideDownAccel: 16,     // downhill pull (C#: 42)
  slideDownCap: 17,       // m/s a downhill slide can reach by itself, scaled a little per heroine
  airPickup: 9,           // m/s2 towards run speed while airborne and slower than it, so held hops work from a standstill
  wallGainCap: 14,        // wall runs speed her up to about this, then only keep what she brings
};
const { sin, cos, sqrt, abs, min, max, exp } = Math;
export const clamp = (v, a, b) => (v < a ? a : v > b ? b : v);
export const clamp01 = v => clamp(v, 0, 1);
export const lerp = (a, b, t) => a + (b - a) * clamp01(t);
export const hSpeed = v => sqrt(v.x * v.x + v.z * v.z);
const D2R = Math.PI / 180;

export const DEFAULT_MODS = {
  gravity: 1, downhill: 1, slideFric: 1, groundAccel: 1, groundFric: 1, airAccel: 1, turnRate: 14,
  sprint: 1, zeroStart: 1, braking: 1, turnControl: 1, jump: 1, airControl: 1, airCarry: 1, flatCoast: 1,
  uphill: 1, poleSpeed: 1, poleUp: 1, wallMomentum: 1, wallKick: 1, wallCooldown: 1, landing: 1,
};

export function box(minX, maxX, minY, maxY, minZ, maxZ, wall = false, yaw = 0, id = '') {
  return prepBox({ id, minX, maxX, minY, maxY, minZ, maxZ, wall, yaw });
}
export function prepBox(b) {
  b.cx = (b.minX + b.maxX) / 2; b.cz = (b.minZ + b.maxZ) / 2;
  b.hx = (b.maxX - b.minX) / 2; b.hz = (b.maxZ - b.minZ) / 2;
  b.c = cos(b.yaw * D2R); b.s = sin(b.yaw * D2R); b.r = Math.hypot(b.hx, b.hz);
  return b;
}
export function prepRamp(r) { prepBox(r); r.bankTan = r.bank ? Math.tan(r.bank * D2R) : 0; return r; }

export function createState(pos, yaw = 0) {
  return {
    pos: { ...pos }, vel: { x: 0, y: 0, z: 0 }, yaw, pitch: 0, grounded: true, coyote: K.Coyote, buffer: 0,
    height: K.Stand, eye: K.StandEye, sliding: false, crouching: false, sprinting: false, sprintBlend: 0,
    lean: 0, leanOffset: 0, roll: 0, slideCd: 0, slideFresh: 1, slideStale: 0, fovPulse: 0, wallRunning: false, wallN: { x: 0, z: 0 }, wallSide: 0,
    wallCd: 0, poleCd: 0, lastPole: null, nearPole: null, slingshot: 0, peak: 0,
  };
}

function applyCaps(v, dt) {
  const h = hSpeed(v);
  if (h > K.SoftCap) {
    const excess = h - K.SoftCap, t = clamp01(excess / (K.HardCap - K.SoftCap));
    let n = max(K.SoftCap, h - excess * (K.SoftDrag * (0.35 + 0.65 * t * t)) * max(0, dt));
    if (n > K.HardCap) n = K.HardCap;
    v.x *= n / h; v.z *= n / h;
  }
  v.y = clamp(v.y, K.Terminal, K.MaxUp);
}
export { applyCaps };

function friction(v, f, dt) {
  const s = hSpeed(v);
  if (s < 0.001) { v.x = v.z = 0; return; }
  const k = max(s - max(s, K.StopSpeed) * f * dt, 0) / s;
  v.x *= k; v.z *= k;
}
function accelerate(v, wx, wz, wish, accel, dt) {
  const add = wish - (v.x * wx + v.z * wz);
  if (add <= 0) return;
  const a = min(accel * wish * dt, add);
  v.x += wx * a; v.z += wz * a;
}

// Local frame helpers: local = R(yaw) * (world - centre)
const toLX = (b, dx, dz) => dx * b.c - dz * b.s;
const toLZ = (b, dx, dz) => dx * b.s + dz * b.c;

function rampSurface(r, lx, lz) {
  const alongX = r.dir === 'x+' || r.dir === 'x-';
  const run = max(0.0001, (alongX ? r.hx : r.hz) * 2);
  const l = alongX ? lx : lz, h = alongX ? r.hx : r.hz, plus = r.dir[1] === '+';
  const t = clamp01((plus ? l + h : h - l) / run), down = plus ? -1 : 1;
  const rise = r.topY - r.baseY, cross = alongX ? lz : lx;
  const y = r.baseY + t * rise + cross * r.bankTan;
  let gx = alongX ? down * rise / run : 0, gz = alongX ? 0 : down * rise / run;
  if (r.bankTan) { if (alongX) gz -= r.bankTan; else gx -= r.bankTan; }
  const g = sqrt(gx * gx + gz * gz);
  let dx = alongX ? down : 0, dz = alongX ? 0 : down, slope = rise / sqrt(run * run + rise * rise);
  if (g > 1e-5) { dx = gx / g; dz = gz / g; slope = g / sqrt(1 + g * g); }
  return { y, downX: dx * r.c + dz * r.s, downZ: -dx * r.s + dz * r.c, slope };
}

function sampleRamp(x, z, arena, footY = Infinity) {
  let best = null;
  if (arena.terrain) {
    const t = arena.terrain.surface(x, z);
    // Ignore the ground far below: the player is on a bridge or in the air over it.
    if (footY === Infinity || footY - t.y < 2.5) best = t;
  }
  for (const r of arena.ramps) {
    const dx = x - r.cx, dz = z - r.cz;
    if (abs(dx) > r.r || abs(dz) > r.r) continue;
    const lx = toLX(r, dx, dz), lz = toLZ(r, dx, dz);
    if (lx < -r.hx || lx > r.hx || lz < -r.hz || lz > r.hz) continue;
    const s = rampSurface(r, lx, lz);
    if (!best || s.y > best.y) best = s;
  }
  return best;
}
// On a box deck the terrain underneath must not count as a slope.
function slopeUnder(st, arena) {
  const s = sampleRamp(st.pos.x, st.pos.z, arena, st.pos.y);
  if (s && arena.terrain && st.pos.y - s.y > 0.6 && st.grounded) return null;
  return s;
}

// Speed when a slide starts, shared by "crouch while running" and "land into a slide"
function slideStart(st, speed, m, legacy) {
  if (!FEEL.on) return legacy;
  const run = K.Walk * K.Sprint * m.sprint, f = st.slideFresh; st.slideStale = 1 - f; st.slideFresh = 0;
  return speed >= run ? speed : max(speed, min(speed + FEEL.slideGain * f, run * FEEL.slideGainCap));
}
function near(arena, x, z) { return arena.query ? arena.query(x, z) : arena.boxes; }

function canStand(p, boxes) {
  const r = K.Radius * 0.9, head = p.y + K.Stand;
  for (const b of boxes) {
    if (b.minY < p.y + 0.5 || b.minY >= head) continue;
    const dx = p.x - b.cx, dz = p.z - b.cz, lx = toLX(b, dx, dz), lz = toLZ(b, dx, dz);
    if (lx + r > -b.hx && lx - r < b.hx && lz + r > -b.hz && lz - r < b.hz) return false;
  }
  return true;
}

function probeWall(p, dx, dz, py, dist, arena, boxes) {
  const x = p.x + dx * dist, z = p.z + dz * dist;
  for (const b of boxes) {
    if (!b.wall || py < b.minY + 0.2 || py > b.maxY - 0.1) continue;
    const plx = toLX(b, x - b.cx, z - b.cz), plz = toLZ(b, x - b.cx, z - b.cz);
    if (plx < -b.hx || plx > b.hx || plz < -b.hz || plz > b.hz) continue;
    const lx = toLX(b, p.x - b.cx, p.z - b.cz), lz = toLZ(b, p.x - b.cx, p.z - b.cz);
    const a = abs(lx + b.hx), c = abs(lx - b.hx), d = abs(lz + b.hz), e = abs(lz - b.hz), m = min(a, c, d, e);
    const nx = m === a ? -1 : m === c ? 1 : 0, nz = nx ? 0 : m === d ? -1 : 1;
    return { x: nx * b.c + nz * b.s, z: -nx * b.s + nz * b.c, d: m }; // d: distance to the wall, only used to place her hand and feet
  }
  if (arena.terrain && arena.terrain.cliff) return arena.terrain.cliff(p, x, z, py);
  return null;
}
function detectWall(st, arena, boxes, prevN, prevSide) {
  const rx = cos(st.yaw), rz = -sin(st.yaw), py = st.pos.y + st.height * 0.55, dist = K.Radius + K.WallDetect;
  let n = probeWall(st.pos, rx, rz, py, dist, arena, boxes);
  if (n) return { n, side: 1 };
  n = probeWall(st.pos, -rx, -rz, py, dist, arena, boxes);
  if (n) return { n, side: -1 };
  if (prevN && (prevN.x || prevN.z)) {
    n = probeWall(st.pos, -prevN.x, -prevN.z, py, dist + 0.12, arena, boxes);
    if (n) {
      const d = rx * -n.x + rz * -n.z;
      return { n, side: abs(d) > 0.12 ? (d >= 0 ? 1 : -1) : prevSide === -1 ? -1 : 1 };
    }
  }
  return null;
}
function nearestPole(p, poles) {
  let best = null, bd = K.PoleRadius * K.PoleRadius;
  for (const q of poles) {
    if (p.y < q.y - 3.5 || p.y > q.y + q.height + 3.5) continue;
    const d = (p.x - q.x) ** 2 + (p.z - q.z) ** 2;
    if (d < bd) { bd = d; best = q; }
  }
  return best;
}

// input: {fwd, right, jump, crouch, sprint, leanL, leanR, interact}; jump and interact are edge presses. buffer: optional, seconds this jump press may wait for the ground.
export function step(st, input, arena, rawDt = DT, m = DEFAULT_MODS) {
  const dt = clamp(rawDt, 0.0001, 0.05), v = st.vel, ev = { impact: 0, gravity: 0 };
  const boxes = near(arena, st.pos.x, st.pos.z);
  st.slideCd = max(0, st.slideCd - dt); if (!st.sliding) st.slideFresh = min(1, st.slideFresh + dt / FEEL.slideFresh); st.wallCd = max(0, st.wallCd - dt);
  st.poleCd = max(0, st.poleCd - dt); st.slingshot = max(0, st.slingshot - dt);
  st.fovPulse *= exp(-7.5 * dt); if (st.fovPulse < 0.05) st.fovPulse = 0;
  st.buffer = input.jump ? input.buffer ?? K.Buffer : max(0, st.buffer - dt);
  st.coyote = st.grounded ? K.Coyote : max(0, st.coyote - dt);

  const sy = sin(st.yaw), cy = cos(st.yaw);
  let wx = sy * input.fwd + cy * input.right, wz = cy * input.fwd - sy * input.right;
  const wl = sqrt(wx * wx + wz * wz);
  let wm = 0;
  if (wl < 1e-6) wx = wz = 0; else { wx /= wl; wz /= wl; wm = min(wl, 1); }
  const prevSpeed = hSpeed(v);

  // 1. Speed poles
  const pole = nearestPole(st.pos, arena.poles);
  st.nearPole = pole;
  const poleReady = st.poleCd <= 0 || (pole && pole.id !== st.lastPole && st.poleCd <= K.PoleCooldown - K.PoleChain);
  const wantsPole = input.interact || ((input.jump || st.buffer > 0) && !st.grounded && !st.wallRunning);
  if (pole && poleReady && wantsPole) {
    const cp = cos(st.pitch), ay = sin(st.pitch);
    const top = min(K.HardCap, K.PoleMax * m.poleSpeed);
    let launch = min(top, max(prevSpeed * K.PoleMult * lerp(1, m.poleSpeed, 0.5), K.PoleMin * m.poleSpeed));
    if (FEEL.on) launch = max(launch, min(prevSpeed, K.HardCap)); // a pole never slows down a fast hop chain
    v.x = sy * cp * launch; v.z = cy * cp * launch;
    const minUp = st.pitch >= -0.05 ? K.PoleUp * m.poleUp : 3.5;
    v.y = min(min(K.MaxUp, K.PoleMaxUp * m.poleUp), max(ay * launch + K.PoleUpAssist * m.poleUp, minUp));
    st.grounded = st.sliding = st.wallRunning = false; st.coyote = st.buffer = 0;
    st.poleCd = K.PoleCooldown; st.lastPole = pole.id; st.slingshot = 0.45;
    st.fovPulse = max(st.fovPulse, K.FovPulseMax); ev.pole = true;
  }

  // 2. Crouch and slide
  const stand = canStand(st.pos, boxes), under = slopeUnder(st, arena);
  const downhill = !!under && (v.x * under.downX + v.z * under.downZ >= -0.25 || wx * under.downX + wz * under.downZ > 0.15) && under.slope > (arena.terrain ? 0.06 : -1);
  const pre = hSpeed(v);
  if (input.crouch || !stand) {
    if (st.grounded && !st.sliding && ((!st.crouching && pre >= K.SlideEntry) || (input.crouch && downhill && pre >= 2))) {
      st.sliding = true; ev.slide = true;
      const dx = pre > 0.1 ? v.x / pre : sy, dz = pre > 0.1 ? v.z / pre : cy;
      const s = slideStart(st, pre, m, st.slideCd <= 0 ? min(K.SlideMax, max(pre * 1.12, K.SlideBoost)) : pre);
      v.x = dx * s; v.z = dz * s; st.slideCd = 0.35;
    }
    st.crouching = true; st.height = K.Crouch;
  } else { st.crouching = st.sliding = false; st.height = K.Stand; }
  if (st.sliding && (!st.grounded || (!downhill && hSpeed(v) < K.SlideMin))) st.sliding = false;

  // 3. Sprint
  const was = st.sprinting;
  st.sprinting = !!input.sprint && st.grounded && !st.crouching && !st.sliding && wm > 0.05;
  if (st.sprinting && !was) ev.sprintStart = true; else if (!st.sprinting && was) ev.sprintStop = true;
  st.sprintBlend = lerp(st.sprintBlend, st.sprinting ? 1 : 0, 1 - exp(-(st.sprinting ? 8.5 : 6) * dt));
  if (st.sprintBlend < 0.001) st.sprintBlend = 0;

  // 4. Lean
  st.lean = st.crouching || st.sliding ? (input.leanL && !input.leanR ? -1 : input.leanR && !input.leanL ? 1 : 0) : 0;
  st.leanOffset += (st.lean * K.LeanOffset - st.leanOffset) * (1 - exp(-16 * dt));

  // 5. Wall run
  const wasWall = st.wallRunning, prevN = wasWall ? { ...st.wallN } : null, prevSide = wasWall ? st.wallSide : 0;
  st.wallRunning = false; st.wallSide = 0;
  const wallClamp = K.WallFall / max(0.75, m.wallMomentum);
  if (!st.grounded && st.wallCd <= 0 && !st.crouching) {
    const hit = detectWall(st, arena, boxes, prevN, prevSide);
    if (hit && hSpeed(v) >= K.WallMin && input.fwd >= 0) {
      const dn = v.x * hit.n.x + v.z * hit.n.z, tx = v.x - hit.n.x * dn, tz = v.z - hit.n.z * dn, tl = sqrt(tx * tx + tz * tz);
      if (tl >= K.WallMin * 0.65) {
        st.wallRunning = true; st.wallN = hit.n; st.wallSide = hit.side;
        if (!wasWall) {
          ev.wallRun = true;
          const gain = max(tl * K.WallEntry * m.wallMomentum, 11.5 * m.wallMomentum), b = min(K.HardCap, FEEL.on ? max(tl, min(gain, FEEL.wallGainCap * m.wallMomentum)) : gain);
          v.x = tx / tl * b; v.z = tz / tl * b;
        } else if (dn > 0 && dn < 4.5) { v.x = tx; v.z = tz; }
        if (v.y < wallClamp) v.y = wallClamp;
      }
    }
  }

  // 6. Jump and wall kick
  if (st.buffer > 0) {
    if (st.wallRunning) {
      v.x += st.wallN.x * K.WallOut * m.wallKick; v.z += st.wallN.z * K.WallOut * m.wallKick;
      if (m.wallKick > 1.001) { const b = (m.wallKick - 1) * 8.5; v.x += sy * b; v.z += cy * b; }
      v.y = K.WallUp * lerp(1, m.wallKick, 0.45);
      st.wallRunning = false; st.wallCd = K.WallCooldown * m.wallCooldown; st.buffer = st.coyote = 0;
      st.fovPulse = max(st.fovPulse, 6); ev.wallJump = true;
    } else if (st.coyote > 0) {
      v.y = K.Jump * m.jump; st.grounded = st.sliding = false; st.coyote = st.buffer = 0; ev.jump = true;
    }
  }

  // 7. Acceleration and gravity
  const ramp = slopeUnder(st, arena);
  if (st.grounded) {
    if (st.sliding) {
      const down = ramp ? v.x * ramp.downX + v.z * ramp.downZ : -1;
      if (ramp && down >= -0.5 && ramp.slope > (arena.terrain ? 0.06 : -1)) {
        const was = hSpeed(v), b = (FEEL.on ? FEEL.slideDownAccel : K.SlideDownhill) * m.downhill * max(ramp.slope, arena.terrain ? 0 : 0.18) * dt;
        v.x += ramp.downX * b; v.z += ramp.downZ * b;
        const n = hSpeed(v), cap = FEEL.on ? max(was, FEEL.slideDownCap * Math.pow(m.downhill, 0.25)) : K.SlideMax; if (n > cap) { v.x *= cap / n; v.z *= cap / n; }
      } else {
        let f = (FEEL.on ? FEEL.slideFriction * (1 + FEEL.slideStale * st.slideStale) : K.SlideFriction) * m.slideFric;
        if (abs(m.flatCoast - 1) > 0.001) f *= lerp(1, m.flatCoast, 0.45);
        friction(v, f, dt);
      }
      if (wm > 0) accelerate(v, wx, wz, 4, 4.5 * m.groundAccel * m.turnControl, dt);
    } else {
      const top = K.Walk * K.Sprint * m.sprint, vs = hSpeed(v);
      const dot = vs > 0.25 && wm > 0.05 ? (v.x * wx + v.z * wz) / vs : 0;
      let f = K.GroundFriction * m.groundFric;
      if (wm <= 0.05 || dot < -0.15) f *= m.braking;
      else if (vs > top + 0.5) f *= lerp(1, m.flatCoast, clamp01((vs - top) / 8));
      friction(v, f, dt);
      let maxG = st.crouching ? K.CrouchWalk : lerp(K.Walk, top, st.sprintBlend), upDrag = 0;
      if (ramp && m.uphill > 1.001) {
        const up = -(v.x * ramp.downX + v.z * ramp.downZ), wu = -(wx * ramp.downX + wz * ramp.downZ);
        if (up > 0.25 || wu > 0.25) {
          const lw = 1 - clamp01(vs / 15);
          maxG *= 1 - clamp((m.uphill - 1) * ramp.slope * 0.92 * lw, 0, 0.38);
          upDrag = (m.uphill - 1) * ramp.slope * 26 * (0.35 + 0.65 * lw);
        }
      }
      const lowW = 1 - clamp01(vs / 10.5), startF = lerp(1, Math.pow(m.zeroStart, 1.65), 0.3 + 0.7 * lowW);
      const ps = hSpeed(v);
      let tf = 0, tc = 0, px = 0, pz = 0;
      if (ps > 5 && wm > 0.05) { px = v.x / ps; pz = v.z / ps; tc = abs(px * wz - pz * wx); tf = clamp01(tc) * clamp01((ps - 5) / 4.5); }
      const accel = K.GroundAccel * lerp(1, K.SprintAccel, st.sprintBlend) * m.groundAccel * startF * lerp(1, m.turnControl, tf);
      if (wm > 0) {
        accelerate(v, wx, wz, maxG * wm, accel, dt);
        if (m.turnControl < 0.999 && ps > 5 && tc > 0.05) {
          const po = hSpeed(v);
          if (po > 0.1) {
            const ox = v.x / po, oz = v.z / po;
            const da = Math.atan2(px * oz - pz * ox, clamp(px * ox + pz * oz, -1, 1));
            const mt = lerp(6, 1.9 * m.turnControl, clamp01((ps - 5) / 4.5)) * dt;
            if (abs(da) > mt) {
              const a = Math.sign(da) * mt, ca = cos(a), sa = sin(a), cs = max(po, min(vs, maxG));
              v.x = (px * ca - pz * sa) * cs; v.z = (px * sa + pz * ca) * cs;
            }
          }
        } else if (m.turnControl > 1.001 && tf > 0.1 && vs > 5.5) {
          const c = hSpeed(v);
          if (c > 0.1) {
            const b = clamp01((m.turnControl - 1) * 3.4 * tf * dt), ux = v.x / c, uz = v.z / c;
            const nx = ux + (wx - ux) * b, nz = uz + (wz - uz) * b, nl = sqrt(nx * nx + nz * nz);
            if (nl > 1e-4) { v.x = nx / nl * c; v.z = nz / nl * c; }
          }
        }
      }
      if (upDrag > 0 && ramp) {
        const up = -(v.x * ramp.downX + v.z * ramp.downZ);
        if (up > 0.2) { const b = min(upDrag * dt, up * 0.85); v.x += ramp.downX * b; v.z += ramp.downZ * b; }
      }
    }
  } else {
    if (wm > 0) {
      const w = min(max(K.Walk * wm, 0), K.MaxAirWish * lerp(1, m.airControl, 0.35));
      accelerate(v, wx, wz, w, K.AirAccel * m.airAccel * m.airControl, dt);
      if (FEEL.on) { // catch up to run speed in the air; does nothing once she is faster, so strafing alone builds hop speed
        const top = K.Walk * (input.sprint ? K.Sprint * m.sprint : 1), s = hSpeed(v), add = top * wm - (v.x * wx + v.z * wz);
        if (s < top && add > 0) { const a = min(add, FEEL.airPickup * lerp(1, m.zeroStart, 0.35) * dt); v.x += wx * a; v.z += wz * a; const n = hSpeed(v); if (n > top) { v.x *= top / n; v.z *= top / n; } }
      }
      if (m.airControl > 1.05) {
        const s = hSpeed(v);
        if (s > 3.5) {
          const dx = v.x / s, dz = v.z / s, c = abs(dx * wz - dz * wx);
          if (c > 0.12) {
            const r = clamp01((m.airControl - 1) * 2.2 * c * dt), nx = dx + (wx - dx) * r, nz = dz + (wz - dz) * r, nl = sqrt(nx * nx + nz * nz);
            if (nl > 1e-4) { v.x = nx / nl * s; v.z = nz / nl * s; }
          }
        }
      }
    } else if (m.airCarry < 0.999) {
      const s = hSpeed(v);
      if (s > 11) { const n = max(11, s - (1 - m.airCarry) * 0.45 * (s - 11) * dt); v.x *= n / s; v.z *= n / s; }
    }
    let g = K.Gravity * m.gravity;
    if (!st.wallRunning && m.airCarry > 1.001) g *= 1 - clamp((m.airCarry - 1) * 0.28 * clamp01((hSpeed(v) - 8.5) / 11), 0, 0.075);
    if (st.wallRunning) g *= 0.28 / max(0.75, m.wallMomentum);
    v.y -= g * dt; ev.gravity = g * dt;
    if (st.wallRunning && v.y < wallClamp) v.y = wallClamp;
  }

  // 8. Integrate and collide
  const wasG = st.grounded, prevVy = v.y, rx = cy, rz = -sy;
  const mm = max(hSpeed(v), abs(v.y)) * dt, n = mm > 0.28 ? min(6, Math.ceil(mm / 0.26)) : 1, sd = dt / n;
  for (let i = 0; i < n; i++) {
    st.pos.x += v.x * sd; st.pos.z += v.z * sd;
    horizontal(st, arena, boxes, rx * st.leanOffset, rz * st.leanOffset);
    st.pos.y += v.y * sd;
    vertical(st, arena, boxes);
  }
  if (!wasG && st.grounded && input.crouch) {
    const ls = hSpeed(v), lr = slopeUnder(st, arena);
    const ld = lr && (v.x * lr.downX + v.z * lr.downZ >= -0.25 || wx * lr.downX + wz * lr.downZ > 0.15);
    if (ls >= K.SlideMin || (ld && ls >= 1.5)) {
      st.sliding = st.crouching = true; st.height = K.Crouch; ev.slide = true;
      if (st.slideCd <= 0 && ls >= K.SlideEntry) {
        const t = slideStart(st, ls, m, min(K.SlideMax, max(ls, K.SlideBoost))); v.x *= t / ls; v.z *= t / ls; st.slideCd = 0.35;
      }
    }
  }
  if (!wasG && st.grounded && prevVy < -3.5) {
    ev.landed = true; ev.impact = abs(prevVy);
    if (m.landing < 0.999 && !st.sliding && ev.impact >= 9) { const b = 1 - clamp((1 - m.landing) * 0.35, 0, 0.08); v.x *= b; v.z *= b; }
  }
  applyCaps(v, dt);

  // 9. Eye and roll
  st.eye += ((st.crouching ? K.CrouchEye : K.StandEye) - st.eye) * (1 - exp(-22 * dt));
  const roll = st.lean ? -st.lean * K.LeanAngle : st.wallRunning ? st.wallSide * K.WallTilt : clamp(-(v.x * rx + v.z * rz) * 0.28, -4.5, 4.5);
  st.roll += (roll - st.roll) * (1 - exp(-14 * dt));
  st.peak = max(st.peak, hSpeed(v));
  return ev;
}

function pushOut(st, b, cx, cz, block) {
  const dx = cx - b.cx, dz = cz - b.cz, r = K.Radius;
  if (abs(dx) > b.r + r || abs(dz) > b.r + r) return;
  const lx = toLX(b, dx, dz), lz = toLZ(b, dx, dz), qx = clamp(lx, -b.hx, b.hx), qz = clamp(lz, -b.hz, b.hz);
  const ox = lx - qx, oz = lz - qz, d2 = ox * ox + oz * oz;
  if (d2 >= r * r || (block && !block(qx, qz))) return;
  let nx = 0, nz = 0, pen;
  if (d2 > 1e-8) { const d = sqrt(d2); pen = r - d; nx = ox / d; nz = oz / d; }
  else {
    const a = abs(lx + b.hx) + r, c = abs(b.hx - lx) + r, e = abs(lz + b.hz) + r, f = abs(b.hz - lz) + r;
    pen = min(a, c, e, f);
    if (pen === a) nx = -1; else if (pen === c) nx = 1; else if (pen === e) nz = -1; else nz = 1;
  }
  const wx = nx * b.c + nz * b.s, wz = -nx * b.s + nz * b.c, v = st.vel;
  st.pos.x += wx * pen; st.pos.z += wz * pen;
  const vn = v.x * wx + v.z * wz;
  if (vn < 0) { v.x -= wx * vn; v.z -= wz * vn; }
}

function horizontal(st, arena, boxes, ox, oz) {
  const r = K.Radius, B = arena.bounds, v = st.vel, p = st.pos;
  if (B) {
    if (p.x > B.maxX - r) { p.x = B.maxX - r; v.x = min(v.x, 0); } else if (p.x < B.minX + r) { p.x = B.minX + r; v.x = max(v.x, 0); }
    if (p.z > B.maxZ - r) { p.z = B.maxZ - r; v.z = min(v.z, 0); } else if (p.z < B.minZ + r) { p.z = B.minZ + r; v.z = max(v.z, 0); }
  }
  const foot = p.y, head = p.y + st.height, rising = !st.grounded && v.y > -4, stepH = rising ? 0.65 : 0.35;
  for (const b of boxes) {
    if (head <= b.minY + 0.02 || foot >= b.maxY - stepH) continue;
    pushOut(st, b, p.x + ox, p.z + oz);
  }
  const rs = rising ? 0.85 : 0.75;
  for (const q of arena.ramps) {
    if (head <= q.baseY + 0.02) continue;
    pushOut(st, q, p.x + ox, p.z + oz, (lx, lz) => foot < rampSurface(q, lx, lz).y - rs);
  }
  if (arena.terrain) arena.terrain.block(st, rs);
}

function vertical(st, arena, boxes) {
  const r = K.Radius * 0.92, p = st.pos, v = st.vel, h = hSpeed(v), margin = max(0.85, h * 0.06 + 0.65);
  let floor = arena.floor ? 0 : -Infinity, ceil = Infinity, ramp = null;
  if (arena.terrain) { const t = arena.terrain.surface(p.x, p.z); if (p.y >= t.y - margin * 3) ramp = t; }
  for (const q of arena.ramps) {
    const dx = p.x - q.cx, dz = p.z - q.cz;
    if (abs(dx) > q.r + r || abs(dz) > q.r + r) continue;
    const lx = toLX(q, dx, dz), lz = toLZ(q, dx, dz);
    if (lx + r <= -q.hx || lx - r >= q.hx || lz + r <= -q.hz || lz - r >= q.hz) continue;
    const s = rampSurface(q, clamp(lx, -q.hx, q.hx), clamp(lz, -q.hz, q.hz));
    if (p.y < s.y - margin) continue;
    if (!ramp || s.y > ramp.y) ramp = s;
  }
  if (ramp) { floor = max(floor, ramp.y); if (p.y < ramp.y) { p.y = ramp.y; if (v.y < 0) v.y = 0; } }
  for (const b of boxes) {
    const dx = p.x - b.cx, dz = p.z - b.cz;
    if (abs(dx) > b.r + r || abs(dz) > b.r + r) continue;
    const lx = toLX(b, dx, dz), lz = toLZ(b, dx, dz);
    let over;
    if (b.yaw === 0) over = lx + r > -b.hx && lx - r < b.hx && lz + r > -b.hz && lz - r < b.hz;
    else { const ex = lx - clamp(lx, -b.hx, b.hx), ez = lz - clamp(lz, -b.hz, b.hz); over = ex * ex + ez * ez < r * r; }
    if (!over) continue;
    if (p.y >= b.maxY - (!st.grounded && v.y > -4 ? 0.65 : 0.45) && v.y <= 0.1) floor = max(floor, b.maxY);
    if (p.y + st.height > b.minY && p.y < b.minY && v.y > 0) ceil = min(ceil, b.minY);
  }
  const drop = ramp ? h * 0.055 * ramp.slope + 0.38 : 0.32, snap = st.grounded && v.y <= 0.1 ? max(0.32, drop) : 0.04;
  if (p.y <= floor + snap && v.y <= 0.1) { p.y = floor; v.y = 0; st.grounded = true; } else st.grounded = false;
  if (p.y + st.height > ceil) { p.y = ceil - st.height; if (v.y > 0) v.y = 0; }
}
