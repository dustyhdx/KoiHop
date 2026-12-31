// Plays a route through the real physics. Proves routes can be finished; also drives the attract mode.
import { hSpeed, clamp } from './physics.js';
export function botInput(st, route, mem) {
  const P = route.path, n = P.nearest(st.pos.x, st.pos.z, mem.s ?? 0, 30); mem.s = n.s;
  const v = hSpeed(st.vel), gap = route.gaps.find(g => n.s < g.s + g.len + 2 && n.s > g.s - 40), i = { fwd: 1, right: 0, sprint: true, jump: false, crouch: false, interact: false };
  // Steering target, moved to one side when a wall-run is coming
  const L = 4 + v * 0.38, t = P.at(n.s + L), ty = P.yaw(n.s + L); let off = 0;
  if (gap && gap.t === 'wall' && n.s > gap.s - 24) off = 0.7 * (mem.side ??= Math.round(gap.s) % 2 ? 1 : -1); else mem.side = undefined;
  let yaw = Math.atan2(t.x + Math.cos(ty) * off - st.pos.x, t.z - Math.sin(ty) * off - st.pos.z);
  const inWall = gap && gap.t === 'wall' && !st.grounded && n.s > gap.s - 3;
  if (inWall) yaw = gap.yaw + (st.wallRunning ? 0 : 0.10 * mem.side);
  else if (gap && n.s > gap.s - 6) { const q = P.at(gap.s + gap.len + 5); yaw = Math.atan2(q.x - st.pos.x, q.z - st.pos.z); }
  const d = Math.atan2(Math.sin(yaw - st.yaw), Math.cos(yaw - st.yaw)); st.yaw += clamp(d, -0.07, 0.07);
  st.pitch = mem.pitch ?? 0.34; // touch never aims lower than this at poles; a PC camera held level gives 0.08
  // Safe speed from the sharpest bend ahead
  let vmax = 34; for (let k = 4; k < 12 + v * 1.1; k += 4) { const b = Math.abs(Math.sin(P.yaw(n.s + k + 6, 4) - P.yaw(n.s + k - 6, 4))) / 12; vmax = Math.min(vmax, Math.sqrt(9 / Math.max(b, 0.004)) + k * 0.35); }
  if (gap && gap.t !== 'pole') vmax = Math.min(vmax, 21);
  const down = P.at(n.s).y - P.at(n.s + 8).y > 1.0, lint = route.feats.find(f => f[0] === 'lintel' && n.s > f[1] - 9 && n.s < f[1] + 3);
  if (lint) i.crouch = true; else if (mem.plain) { /* only runs and jumps */ } else if (down && v < vmax * 0.85 && (!gap || n.s < gap.s - 14)) i.crouch = v > 6 && n.d < route.width * 0.3;
  if (route.feats.some(f => f[0] === 'drop' && n.s > f[1] - 4 && n.s < f[1] + 2)) i.crouch = false;
  if (st.grounded && !i.crouch && v > vmax + 1) { i.fwd = v > vmax + 4 ? 0 : 1; i.sprint = false; }
  if (gap) {
    if (gap.t === 'pole') { if (n.s > gap.s - 3 && n.s < gap.s + 1 && st.lastPole !== route.id + gap.s) i.interact = true; }
    else if (st.grounded && n.s > gap.s - Math.max(1.2, v * 0.07) && n.s < gap.s) i.jump = true;
  }
  if (v < 1.2) { if ((mem.stuck = (mem.stuck || 0) + 1) > 90) { i.jump = true; mem.stuck = 0; } } else mem.stuck = 0;
  return i;
}
