// The island: one heightfield with four routes carved into it, plus the solid pieces the physics needs.
// Pure data and maths (no Three.js), so tools/bot.mjs can play every route in Node.
import { prepBox, clamp, clamp01 } from './physics.js';
export const SIZE = 672, CELL = 1.6, N = SIZE / CELL + 1, HALF = SIZE / 2;
const { sin, cos, sqrt, abs, min, max, hypot, floor, PI } = Math;
export const smooth = (a, b, v) => { const t = clamp01((v - a) / (b - a)); return t * t * (3 - 2 * t); };
const mix = (a, b, t) => a + (b - a) * t;

export function hash(x, y) { let h = (x * 374761393 + y * 668265263) | 0; h = Math.imul(h ^ (h >>> 13), 1274126177); return ((h ^ (h >>> 16)) >>> 0) / 4294967296; }
export function noise(x, y) {
  const i = floor(x), j = floor(y), f = x - i, g = y - j, u = f * f * (3 - 2 * f), v = g * g * (3 - 2 * g);
  return mix(mix(hash(i, j), hash(i + 1, j), u), mix(hash(i, j + 1), hash(i + 1, j + 1), u), v);
}
export const fbm = (x, y, o = 4) => { let s = 0, a = 0.5, n = 0; for (let k = 0; k < o; k++) { s += noise(x, y) * a; n += a; a *= 0.5; x = x * 2.03 + 17; y = y * 2.03 + 9; } return s / n; };
export function rng(seed) { let s = seed; return () => (s = (s * 16807) % 2147483647) / 2147483647; }

// ---------- Paths ----------
export class Path {
  constructor(points, width) {
    this.width = width; this.s = [];
    const P = points, at = i => P[clamp(i, 0, P.length - 1)], out = [];
    for (let i = 0; i < P.length - 1; i++) {
      const [a, b, c, d] = [at(i - 1), at(i), at(i + 1), at(i + 2)], n = Math.ceil(hypot(c[0] - b[0], c[1] - b[1]) / 2);
      for (let k = 0; k < n; k++) { const t = k / n, t2 = t * t, t3 = t2 * t; out.push([0, 1, 2].map(q => 0.5 * (2 * b[q] + (c[q] - a[q]) * t + (2 * a[q] - 5 * b[q] + 4 * c[q] - d[q]) * t2 + (3 * b[q] - a[q] - 3 * c[q] + d[q]) * t3))); }
    }
    out.push([...P[P.length - 1]]);
    // Resample to 1 m so features can be placed by distance
    let L = 0; const acc = [0]; for (let i = 1; i < out.length; i++) { L += hypot(out[i][0] - out[i - 1][0], out[i][1] - out[i - 1][1]); acc.push(L); }
    this.length = L; this.n = floor(L) + 1; let j = 0;
    for (let i = 0; i < this.n; i++) { while (j < acc.length - 2 && acc[j + 1] < i) j++; const t = clamp01((i - acc[j]) / (acc[j + 1] - acc[j])); this.s.push([0, 1, 2].map(q => mix(out[j][q], out[j + 1][q], t))); }
    const y = this.s.map(p => p[2]); this.s.forEach((p, i) => { let s = 0, c = 0; for (let k = -7; k <= 7; k++) { s += y[clamp(i + k, 0, y.length - 1)]; c++; } p[2] = s / c; });
  }
  at(s) { const i = clamp(floor(s), 0, this.n - 2), t = clamp(s - i, 0, 1), a = this.s[i], b = this.s[i + 1]; return { x: mix(a[0], b[0], t), z: mix(a[1], b[1], t), y: mix(a[2], b[2], t), yaw: Math.atan2(b[0] - a[0], b[1] - a[1]) }; }
  yaw(s, w = 6) { const a = this.at(s - w), b = this.at(s + w); return Math.atan2(b.x - a.x, b.z - a.z); }
  nearest(x, z, hint = -1, range = 40) {
    let b = 1e9, bi = 0; const lo = hint < 0 ? 0 : max(0, floor(hint - range)), hi = hint < 0 ? this.n : min(this.n, Math.ceil(hint + range)), st = hint < 0 ? 3 : 1;
    for (let i = lo; i < hi; i += st) { const p = this.s[i], d = (p[0] - x) ** 2 + (p[1] - z) ** 2; if (d < b) { b = d; bi = i; } }
    if (st > 1) for (let i = max(0, bi - 3); i < min(this.n, bi + 4); i++) { const p = this.s[i], d = (p[0] - x) ** 2 + (p[1] - z) ** 2; if (d < b) { b = d; bi = i; } }
    return { s: bi, d: sqrt(b), y: this.s[bi][2] };
  }
}

// ---------- Routes. Points are [x, z, height]. Features sit at a distance along the path in metres. ----------
const spiral = () => { const o = []; for (let i = 0; i <= 26; i++) { const t = i / 26, a = -PI / 2 + t * PI * 3.35, r = mix(80, 17, Math.pow(t, 0.9)); o.push([-10 + cos(a) * r, 62 + sin(a) * r, mix(17, 100, t)]); } return o; };
export const ROUTES = {
  solana: {
    name: 'Convent Cliffs', place: 'From the convent to the seawall', width: 11, surface: 'stone', par: 60, two: 88, style: 2100,
    points: [[-212, 214, 98], [-196, 182, 95], [-206, 140, 84], [-250, 96, 72], [-268, 44, 60], [-244, -8, 50], [-196, -36, 42], [-150, -30, 34], [-128, -66, 26], [-152, -112, 18], [-146, -152, 11], [-108, -180, 7], [-52, -186, 6.5]],
    feats: [['drop', 118, 6], ['jump', 172, 6], ['lintel', 214], ['wall', 262, 18], ['drop', 330, 7], ['pole', 378, 12], ['lintel', 430], ['jump', 470, 6], ['drop', 512, 5]],
    stages: ['Bell Court', 'Cloister Steps', 'Gull Gallery', 'Vesper Bends', 'Harbour Run'],
  },
  kora: {
    name: 'Pasture Dash', place: 'High pastures down to Millpond Park', width: 13, surface: 'dirt', par: 58, two: 84, style: 2600,
    points: [[52, 246, 80], [104, 236, 74], [158, 250, 68], [206, 222, 60], [200, 168, 52], [150, 142, 45], [140, 92, 39], [182, 52, 34], [206, 4, 28], [172, -40, 22], [126, -52, 18], [112, -92, 13], [84, -126, 9]],
    feats: [['jump', 88, 8], ['pole', 158, 12], ['jump', 226, 8], ['drop', 282, 5], ['wall', 340, 18], ['jump', 410, 8], ['pole', 462, 12], ['jump', 520, 8]],
    stages: ['Cloud Pasture', 'Orchard Turn', 'Willow Hollow', 'Mill Race', 'Millpond'],
  },
  vexa: {
    name: 'Sunken Monoliths', place: 'Old quarry to the black beach', width: 12, surface: 'slab', par: 60, two: 88, style: 2600,
    points: [[284, 236, 100], [292, 188, 91], [268, 142, 80], [254, 100, 70], [284, 62, 60], [296, 14, 50], [262, -18, 41], [246, -60, 32], [282, -92, 24], [276, -138, 15], [234, -166, 8], [186, -178, 5]],
    feats: [['drop', 66, 7], ['wall', 120, 18], ['pole', 188, 12], ['drop', 236, 6], ['wall', 288, 18], ['pole', 352, 12], ['drop', 404, 6], ['wall', 440, 18]],
    stages: ['Quarry Rim', 'Broken Giants', 'The Long Wall', 'Deep Cut', 'Black Beach'],
  },
  lumi: {
    name: 'Spire Ascent', place: 'Up the vine spire to the summit court', width: 9, surface: 'plank', par: 62, two: 90, style: 2600,
    points: spiral(),
    feats: [['jump', 70, 6], ['pole', 122, 12], ['wall', 176, 18], ['jump', 236, 6], ['pole', 286, 12], ['wall', 334, 18], ['jump', 388, 6], ['pole', 430, 12]],
    stages: ['Vine Gate', 'First Turn', 'Windward Side', 'High Ledges', 'Summit'],
  },
};
const LAG = { drop: 0 };
export const TOWN = { x: 0, z: -142, y: 9, r: 46 };
const ROADS = [
  [[0, -142, 9], [-4, -100, 11], [-10, -60, 14], [-10, -24, 17]],                       // plaza to the spire
  [[-52, -186, 6.5], [-30, -168, 7.5], [0, -142, 9]],                                    // seawall to the plaza
  [[84, -126, 9], [50, -134, 9], [0, -142, 9]],                                          // millpond to the plaza
  [[186, -178, 5], [140, -168, 6], [90, -156, 8], [40, -148, 9]],                        // black beach to town
  [[-10, -60, 14], [-60, -50, 20], [-96, -14, 30], [-110, 40, 46], [-120, 100, 66], [-150, 160, 84], [-196, 200, 97]], // up to the convent
  [[-10, -24, 17], [50, -30, 18], [84, 10, 24], [92, 70, 38], [86, 130, 54], [64, 190, 70], [52, 236, 80]],            // up to the pastures
  [[158, 250, 68], [200, 262, 80], [250, 256, 96], [284, 236, 100]],                      // pastures to the quarry
];
const RIVER = [[20, 322, 92], [10, 270, 76], [-30, 222, 62], [-62, 170, 48], [-108, 120, 36], [-104, 40, 22], [-104, -10, 14], [-84, -70, 6], [-66, -120, 2.5], [-84, -168, 0.5], [-96, -225, -1.5]];

const PADS = [[-240, 238, 98, 25, 26], [-10, 62, 99.5, 9, 7], [86, 262, 80, 7, 14], [92, -140, 9, 9, 10]];

export function buildWorld() {
  const H = new Float32Array(N * N), M = new Uint8Array(N * N * 4), boxes = [], poles = [], decor = [], kills = [];
  const routes = {}; for (const [k, r] of Object.entries(ROUTES)) routes[k] = { id: k, ...r, path: new Path(r.points, r.width) };
  const roads = ROADS.map(p => new Path(p, 5)), river = new Path(RIVER, 9);

  // Drops: the path height steps down over 2 m. Runs before the levelling below, which would otherwise leave a hidden step at the decks
  for (const r of Object.values(routes)) for (const [t, s, d] of r.feats) if (t === 'drop') r.path.s.forEach((p, i) => { p[2] += d * (0.5 - smooth(s - 1, s + 1, i)) * smooth(0, 1, 1 - abs(i - s) / 55); });
  // Every gap gets a straight, level approach and landing, so crossings are fair at any speed
  for (const r of Object.values(routes)) { const P = r.path.s; for (const [t, s, len] of r.feats) { if (t === 'drop' || t === 'lintel') continue;
    const i0 = max(0, s - 16), i1 = min(P.length - 1, s + len + 16), a = [...P[i0]], b = [...P[i1]], mid = (P[s][2] + P[s + len][2]) / 2;
    for (let i = i0; i <= i1; i++) { const u = (i - i0) / (i1 - i0), k = smooth(0, 5, i - i0) * smooth(0, 5, i1 - i); P[i][0] = mix(P[i][0], mix(a[0], b[0], u), k); P[i][1] = mix(P[i][1], mix(a[1], b[1], u), k); }
    for (let i = max(0, s - 26); i < min(P.length, s + len + 26); i++) { const d = i < s ? s - i : max(0, i - s - len); P[i][2] = mix(P[i][2], mid, 1 - smooth(5, 26, d)); } } }
  // Spire summit and starts are level
  for (const r of Object.values(routes)) { const P = r.path.s, a = P[10][2], b = P[P.length - 14][2]; P.forEach((p, i) => { p[2] = mix(a, p[2], smooth(4, 18, i)); p[2] = mix(p[2], b, smooth(P.length - 24, P.length - 12, i)); }); }

  // Per-metre heading, curvature and how far from a gap we are (banking fades out near gaps)
  for (const p of [...roads, ...Object.values(routes).map(r => r.path)]) {
    p.yawAt = p.s.map((_, i) => p.yaw(i, 5)); const c = p.s.map((_, i) => { const d = p.yaw(i + 7, 5) - p.yaw(i - 7, 5); return Math.atan2(sin(d), cos(d)) / 14; });
    p.curve = c.map((_, i) => { let s = 0; for (let k = -6; k <= 6; k++) s += c[clamp(i + k, 0, c.length - 1)]; return s / 13; }); p.open = p.s.map(() => 1);
  }
  for (const r of Object.values(routes)) r.path.open = r.path.s.map((_, i) => { let o = min(smooth(8, 24, i), 1 - smooth(r.path.length - 26, r.path.length - 14, i)); for (const [t, s, len = 0] of r.feats) o = min(o, smooth(6, 16, i < s ? s - i : max(0, i - s - (t === 'drop' ? 2 : len)))); return o; });
  const bumps = [[-214, 196, 88, 84], [-256, 60, 56, 74], [130, 226, 60, 110], [290, 170, 82, 74], [280, 20, 40, 66], [-10, 62, 74, 62], [190, 100, 26, 80], [-90, 236, 60, 70]];
  const natural = (x, z) => {
    const coast = -204 + 14 * sin(x / 46) + 9 * sin(x / 19 + 2), land = smooth(coast - 16, coast + 22, z), r = hypot(x * 0.96, max(z, -120) * 0.9 - 10);
    let h = 7 + 22 * smooth(-150, 230, z) + 9 * (fbm(x / 74 + 5, z / 74) - 0.5) * smooth(-150, -60, z);
    for (const [a, b, c, d] of bumps) h = max(h, h * 0.6 + c * Math.exp(-((x - a) ** 2 + (z - b) ** 2) / (d * d) * 1.3) + 0);
    const rim = smooth(268, 345, r) * (0.35 + 0.65 * smooth(-170, -40, z)); const ridge = 1 - abs(2 * fbm(x / 88 + 31, z / 88 + 7, 5) - 1);
    h += rim * (58 + 86 * ridge * ridge) + smooth(20, 70, h) * 14 * (fbm(x / 26, z / 26) - 0.5);
    return mix(-9, h, land);
  };
  const pathDist = (p, x, z) => p.nearest(x, z);

  // Pass 1: terrain heights blended to roads, river and routes
  const all = [...roads.map(p => ({ p, w: 3.4, route: null })), ...Object.values(routes).map(r => ({ p: r.path, w: r.width / 2 + 0.6, route: r }))];
  const bb = q => { let a = 1e9, b = -1e9, c = 1e9, d = -1e9; for (const s of q.p.s) { a = min(a, s[0]); b = max(b, s[0]); c = min(c, s[1]); d = max(d, s[1]); } q.bb = [a - 75, b + 75, c - 75, d + 75]; };
  all.forEach(bb);
  for (let j = 0; j < N; j++) for (let i = 0; i < N; i++) {
    const x = i * CELL - HALF, z = j * CELL - HALF, k = j * N + i; let h = natural(x, z), pathW = 0, kind = 0;
    { const d = hypot(x - TOWN.x, z - TOWN.z); h = mix(TOWN.y, h, smooth(TOWN.r, TOWN.r + 26, d)); }
    { const q = river.nearest(x, z), w = 5.5 + 5 * smooth(-60, -170, z); if (q.d < w + 26) { const e = max(0, q.d - w); h = min(h, q.y - 1.6 + e * e * 0.075 + e * 0.32); } }
    for (const q of all) {
      if (x < q.bb[0] || x > q.bb[1] || z < q.bb[2] || z > q.bb[3]) continue;
      const n = pathDist(q.p, x, z), e = n.d - q.w; if (e > 60) continue;
      let bank = 0;
      if (q.route) { const c = q.p.s[n.s], y = q.p.yawAt[n.s], lx = (x - c[0]) * cos(y) - (z - c[1]) * sin(y), kv = q.p.curve[n.s], open = q.p.open[n.s]; // kv > 0 turns right, so the outside is the left
        const out = -lx * Math.sign(kv), f = min(1, abs(kv) * 34) * open; bank = f * (clamp(out, -q.w, q.w) * 0.19 + 3.4 * smooth(q.w - 1.5, q.w + 2.5, out)) + open * 0.95 * smooth(q.w - 0.8, q.w + 1.4, abs(lx)) * (1 - f); }
      const wob = (fbm(x / 9, z / 9, 2) - 0.5) * 5, sh = 6 + abs(h - n.y) * (h > n.y ? 0.55 : 0.8), t = smooth(0, 1, (e - 1.5 + (e > 3 ? wob : 0)) / sh);
      h = mix(n.y + bank, h, t); const pw = 1 - smooth(-1.2, 1.2, e + wob * 0.18); if (pw > pathW) { pathW = pw; kind = q.route ? (q.route.surface === 'dirt' ? 1 : 2) : 1; }
    }
    H[k] = h; M[k * 4] = pathW * 255; M[k * 4 + 1] = kind;
  }

  // Level ground for landmarks
  for (const [a, b, y, r, e] of PADS) for (let j = floor((b - r - e + HALF) / CELL); j <= (b + r + e + HALF) / CELL; j++) for (let i = floor((a - r - e + HALF) / CELL); i <= (a + r + e + HALF) / CELL; i++) { if (i < 0 || j < 0 || i >= N || j >= N) continue; const k = j * N + i; if (M[k * 4] > 120) continue; const d = hypot(i * CELL - HALF - a, j * CELL - HALF - b); H[k] = mix(y, H[k], smooth(r, r + e, d)); }

  // Pass 2: ravines under each gap, with masonry lips
  const local = (c, yaw, x, z) => { const dx = x - c.x, dz = z - c.z; return [dx * cos(yaw) - dz * sin(yaw), dx * sin(yaw) + dz * cos(yaw)]; };
  const put = (c, yaw, ox, oz, hx, hz, y0, y1, o = {}) => { const x = c.x + ox * cos(yaw) + oz * sin(yaw), z = c.z - ox * sin(yaw) + oz * cos(yaw); const b = prepBox({ minX: x - hx, maxX: x + hx, minZ: z - hz, maxZ: z + hz, minY: y0, maxY: y1, wall: !!o.wall, yaw: yaw * 180 / PI, style: o.style || 'stone', tag: o.tag }); boxes.push(b); return b; };
  for (const r of Object.values(routes)) {
    const w = r.width / 2; r.gaps = [];
    for (const [t, s, len] of r.feats) {
      if (t === 'drop') { const p = r.path.at(s), yaw = r.path.yaw(s, 4); decor.push({ t: 'ledge', ...p, yaw, w: r.width, d: len, route: r.id }); continue; }
      if (t === 'lintel') { const p = r.path.at(s), yaw = r.path.yaw(s); put(p, yaw, 0, 0, w + 0.4, 0.5, p.y + 1.35, p.y + 2.9, { style: 'beam' }); for (const e of [-1, 1]) put(p, yaw, e * (w + 1), 0, 0.7, 0.8, p.y - 3, p.y + 4.6, { style: 'pillar' }); decor.push({ t: 'lintel', ...p, yaw, w: r.width }); continue; }
      const a = r.path.at(s), b = r.path.at(s + len), yaw = Math.atan2(b.x - a.x, b.z - a.z), c = { x: (a.x + b.x) / 2, z: (a.z + b.z) / 2, y: (a.y + b.y) / 2 }, depth = t === 'jump' ? 9 : 14, reach = 34;
      r.gaps.push({ t, s, len, yaw, c }); kills.push({ x: c.x, z: c.z, yaw, hl: len / 2 + 1, hw: 24, y: min(a.y, b.y) - 2.8 });
      const i0 = floor((c.x + HALF - 50) / CELL), j0 = floor((c.z + HALF - 50) / CELL);
      for (let j = max(0, j0); j < min(N, j0 + 64); j++) for (let i = max(0, i0); i < min(N, i0 + 64); i++) {
        const x = i * CELL - HALF, z = j * CELL - HALF, [lx, lz] = local(c, yaw, x, z), k = j * N + i, bend = sin(lx * 0.12 + s) * smooth(6, 20, abs(lx)) * 3, half = len / 2 + smooth(5, 24, abs(lx)) * 2;
        const e = half - abs(lz + bend); if (e < -1 || abs(lx) > reach) continue;
        const cut = smooth(-0.3, 1.1, e) * (1 - smooth(16, reach, abs(lx))); H[k] = mix(H[k], min(H[k], c.y - depth + fbm(x / 5, z / 5, 2) * 3), cut); if (cut > 0.3) { M[k * 4] = 0; M[k * 4 + 1] = 3; }
      }
      const ya = r.path.yaw(s - 2, 3), yb = r.path.yaw(s + len + 2, 3); // landing decks sit flush with the path
      put(r.path.at(s - 2.6), ya, 0, 0, w + 0.9, 3.1, a.y - depth, r.path.at(s - 0.5).y + 0.08, { style: 'deck' });
      put(r.path.at(s + len + 2.6), yb, 0, 0, w + 0.9, 3.1, b.y - depth, r.path.at(s + len + 0.5).y + 0.08, { style: 'deck' });
      if (t === 'pole') { const q = r.path.at(s - 1.6); poles.push({ id: r.id + s, x: q.x + cos(yaw) * 1.1, y: q.y, z: q.z - sin(yaw) * 1.1, height: 9 }); if (len > 21) { put(c, yaw, 0, 0, 2.6, 2.6, c.y - depth - 2, c.y - 0.6, { style: 'pillar' }); } }
      if (t === 'wall') for (const e of [-1, 1]) put(c, yaw, e * 2.0, /* inner faces 1.4 m out, so a wall always catches her, even dead centre */ 0, 0.6, len / 2 + 3.5, c.y - depth, c.y + 6.5, { wall: true, style: 'mural' });
    }
    // Checkpoints: four, nudged off gaps
    const L = r.path.length; r.checks = [0.2, 0.4, 0.6, 0.8].map(f => { let s = L * f; for (let g = 0; g < 4; g++) for (const [t, q, len = 0] of r.feats) if (t !== 'lintel' && s > q - 14 && s < q + (t === 'drop' ? 12 : len + 9)) s = q + (t === 'drop' ? 13 : len + 10); return s; });
    r.startS = 6; r.endS = L - 9;
  }

  // Colour mask: r path, g kind, b moisture noise, a grass density
  const surf = (x, z) => { const fx = clamp((x + HALF) / CELL, 0, N - 1.001), fz = clamp((z + HALF) / CELL, 0, N - 1.001), i = floor(fx), j = floor(fz), u = fx - i, v = fz - j, k = j * N + i, a = H[k], b = H[k + 1], c = H[k + N], d = H[k + N + 1]; let y, gx, gz; if (u + v <= 1) { gx = b - a; gz = c - a; y = a + gx * u + gz * v; } else { gx = d - c; gz = d - b; y = d - gx * (1 - u) - gz * (1 - v); } gx /= CELL; gz /= CELL; const g = sqrt(gx * gx + gz * gz) || 1e-9; return { y, downX: -gx / g, downZ: -gz / g, slope: g / sqrt(1 + g * g) }; };
  for (let j = 0; j < N; j++) for (let i = 0; i < N; i++) {
    const k = j * N + i, x = i * CELL - HALF, z = j * CELL - HALF, s = surf(x + 0.01, z + 0.01), q = M[k * 4] / 255, td = hypot(x - TOWN.x, z - TOWN.z);
    if (td < TOWN.r - 14) { M[k * 4] = 255; M[k * 4 + 1] = 2; }
    if (M[k * 4 + 1] !== 3) M[k * 4] *= 1 - smooth(0.62, 0.78, s.slope);
    M[k * 4 + 2] = fbm(x / 21 + 40, z / 21, 3) * 255;
    M[k * 4 + 3] = 255 * (1 - M[k * 4] / 255) * (1 - smooth(0.5, 0.68, s.slope)) * smooth(2.2, 4, H[k]) * (1 - smooth(104, 124, H[k])) * (M[k * 4 + 1] === 3 && q === 0 ? 0 : 1);
  }

  const terrain = { surface: surf, height: (x, z) => surf(x, z).y, block(st) {
    const s = surf(st.pos.x, st.pos.z); if (s.slope < 0.8 || st.pos.y - s.y > 0.5) return;
    const up = -(st.vel.x * s.downX + st.vel.z * s.downZ); if (up > 0) { st.vel.x += s.downX * up; st.vel.z += s.downZ * up; } st.vel.x += s.downX * 0.12; st.vel.z += s.downZ * 0.12;
  } };
  const G = 16, grid = new Map(); // spatial hash for box collision
  const arena = { terrain, boxes, ramps: [], poles, bounds: { minX: -HALF + 14, maxX: HALF - 14, minZ: -HALF + 14, maxZ: HALF - 14 },
    index() { grid.clear(); for (const b of boxes) { const r = b.r + 4; for (let i = floor((b.cx - r) / G); i <= floor((b.cx + r) / G); i++) for (let j = floor((b.cz - r) / G); j <= floor((b.cz + r) / G); j++) { const k = i * 1000 + j; (grid.get(k) || grid.set(k, []).get(k)).push(b); } } },
    query: (x, z) => grid.get(floor(x / G) * 1000 + floor(z / G)) || [] };
  const killed = p => { if (p.y < -0.9) return true; for (const k of kills) { if (p.y > k.y || abs(p.x - k.x) > 45 || abs(p.z - k.z) > 45) continue; const [lx, lz] = local(k, k.yaw, p.x, p.z); if (abs(lx) < k.hw && abs(lz) < k.hl) return true; } return false; };
  const W = { H, M, N, boxes, poles, decor, kills, routes, roads, river, terrain, arena, killed, solid: (x, z, y0, y1, hx, hz, yaw = 0, o = {}) => { const b = prepBox({ minX: x - hx, maxX: x + hx, minZ: z - hz, maxZ: z + hz, minY: y0, maxY: y1, wall: !!o.wall, yaw: yaw * 180 / PI, style: o.style || 'none' }); boxes.push(b); return b; } };
  arena.index(); return W;
}
