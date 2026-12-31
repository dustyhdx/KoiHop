// Everything built by hand on the island: town, convent, windmills, ruins, route masonry, props.
// Modelled in physics space (x, y up, z forward) and mirrored once when the mesh is finished.
import * as THREE from 'three';
import { rng, TOWN, fbm } from './world.js';
import { canvasTex, trackSurface, FOG_FN } from './gfx.js';
import { SURF_PARS, SURF_END } from './surface.js';
import { HALF, SIZE, CELL } from './world.js';
export const KIND = { flat: 0, stone: 1, plaster: 2, roof: 3, wood: 4, moss: 5, glow: 6, cloth: 7, metal: 8 };
const { sin, cos, PI, max, min, hypot, abs } = Math;

export class Build {
  constructor() { this.p = []; this.n = []; this.c = []; this.k = []; this.i = []; this.stack = [new THREE.Matrix4()]; }
  get m() { return this.stack[this.stack.length - 1]; }
  at(x, y, z, yaw = 0, fn, s = 1) { const m = new THREE.Matrix4().makeRotationY(yaw).setPosition(x, y, z); if (s !== 1) m.scale(new THREE.Vector3(s, s, s)); this.stack.push(this.m.clone().multiply(m)); fn(this); this.stack.pop(); return this; }
  tilt(rx, rz, fn) { this.stack.push(this.m.clone().multiply(new THREE.Matrix4().makeRotationFromEuler(new THREE.Euler(rx, 0, rz)))); fn(this); this.stack.pop(); }
  geo(g, x, y, z, color, kind = 0, rot) { const m = this.m.clone(); if (rot) m.multiply(new THREE.Matrix4().makeRotationFromEuler(new THREE.Euler(...rot)).setPosition(x, y, z)); else m.multiply(new THREE.Matrix4().makeTranslation(x, y, z)); const nm = new THREE.Matrix3().getNormalMatrix(m), P = g.attributes.position, Q = g.attributes.normal, o = this.p.length / 3, v = new THREE.Vector3(), col = new THREE.Color(color);
    for (let i = 0; i < P.count; i++) { v.fromBufferAttribute(P, i).applyMatrix4(m); this.p.push(v.x, v.y, v.z); v.fromBufferAttribute(Q, i).applyMatrix3(nm).normalize(); this.n.push(v.x, v.y, v.z); this.c.push(col.r, col.g, col.b); this.k.push(kind); }
    if (g.index) for (let i = 0; i < g.index.count; i++) this.i.push(o + g.index.getX(i)); else for (let i = 0; i < P.count; i++) this.i.push(o + i); return this; }
  box(x, y, z, w, h, d, color, kind = 0, rot) { return this.geo(new THREE.BoxGeometry(w, h, d), x, y + (rot ? 0 : h / 2), z, color, kind, rot); }
  cyl(x, y, z, r0, r1, h, color, kind = 0, n = 10, rot) { return this.geo(new THREE.CylinderGeometry(r1, r0, h, n, 1), x, y + (rot ? 0 : h / 2), z, color, kind, rot); }
  cone(x, y, z, r, h, color, kind = 3, n = 8) { return this.geo(new THREE.ConeGeometry(r, h, n, 1), x, y + h / 2, z, color, kind); }
  ball(x, y, z, r, color, kind = 0, sy = 1) { const g = new THREE.SphereGeometry(r, 10, 7); g.scale(1, sy, 1); return this.geo(g, x, y, z, color, kind); }
  rock(x, y, z, r, seed, color = '#8d857c') { const g = new THREE.IcosahedronGeometry(r, 1), P = g.attributes.position; for (let i = 0; i < P.count; i++) { const a = P.getX(i), b = P.getY(i), c = P.getZ(i), f = 0.72 + 0.5 * fbm(a / r + seed, b / r + c / r, 2); P.setXYZ(i, a * f, b * f * 0.8, c * f); } g.computeVertexNormals(); return this.geo(g, x, y, z, color, 1); }
  gable(x, y, z, w, h, d, color, kind = 3) { // roof: ridge runs along z
    const e = 0.45, a = w / 2 + e, b = d / 2 + e, g = new THREE.BufferGeometry(), t = 0.22, V = [[-a, 0, -b], [0, h, -b], [0, h, b], [-a, 0, b], [a, 0, -b], [a, 0, b]], P = [], q = (...f) => { for (const [i, up] of f) { const v = V[i]; P.push(v[0], v[1] + (up ? t : 0), v[2]); } };
    q([0, 1], [3, 1], [2, 1], [0, 1], [2, 1], [1, 1]); q([4, 1], [1, 1], [2, 1], [4, 1], [2, 1], [5, 1]); q([0, 0], [2, 0], [3, 0], [0, 0], [1, 0], [2, 0]); q([4, 0], [2, 0], [1, 0], [4, 0], [5, 0], [2, 0]);
    for (const [l, m] of [[0, 1], [1, 4]]) q([l, 0], [l, 1], [m, 1], [l, 0], [m, 1], [m, 0]); for (const [l, m] of [[2, 3], [5, 2]]) q([l, 0], [l, 1], [m, 1], [l, 0], [m, 1], [m, 0]); for (const [l, m] of [[3, 0], [4, 5]]) q([l, 0], [l, 1], [m, 1], [l, 0], [m, 1], [m, 0]);
    g.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); g.computeVertexNormals(); this.geo(g, x, y, z, color, kind); return this; }
  tri(a, b, c, color, kind) { const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute([...a, ...b, ...c, ...a, ...c, ...b], 3)); g.computeVertexNormals(); return this.geo(g, 0, 0, 0, color, kind); }
  arch(w, h, t, d, color, kind = 1) { // round-headed opening of width w, height h, wall thickness t, depth d
    const s = new THREE.Shape(), r = w / 2, y = h - r; s.moveTo(-r - t, 0); s.lineTo(-r - t, h + t); s.lineTo(r + t, h + t); s.lineTo(r + t, 0); s.lineTo(r, 0); s.lineTo(r, y); s.absarc(0, y, r, 0, PI, false); s.lineTo(-r, 0); s.closePath(); return this.geo(new THREE.ExtrudeGeometry(s, { depth: d, bevelEnabled: false, curveSegments: 10 }), 0, 0, -d / 2, color, kind); }
  mesh(mat, cast = true) { const P = this.p, NN = this.n; for (let i = 2; i < P.length; i += 3) { P[i] = -P[i]; NN[i] = -NN[i]; } for (let i = 0; i < this.i.length; i += 3) { const t = this.i[i]; this.i[i] = this.i[i + 1]; this.i[i + 1] = t; }
    const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(NN, 3)); g.setAttribute('color', new THREE.Float32BufferAttribute(this.c, 3)); g.setAttribute('kind', new THREE.Float32BufferAttribute(this.k, 1)); g.setIndex(this.i); g.computeBoundingSphere(); const m = new THREE.Mesh(g, mat); m.castShadow = cast; m.receiveShadow = true; return m; }
}

export function archMaterial(atmo, T) {
  const m = trackSurface(new THREE.MeshLambertMaterial({ vertexColors: true })); m.defines = { HUMID: '' }; m.onBeforeCompile = s => { Object.assign(s.uniforms, atmo.su, { nRock: T.U.nRock, nBark: T.U.nBark, heightTex: T.U.heightTex }); s.uniforms.detail = T.U.detail; s.uniforms.glow = atmo.u.glow; s.uniforms.time = atmo.u.time;
    s.vertexShader = s.vertexShader.replace('#include <common>', '#include <common>\nattribute float kind; varying float vK; varying vec3 vP, vNw; uniform float time;').replace('#include <begin_vertex>', '#include <begin_vertex>\nvK = kind; vP = (modelMatrix * vec4(position, 1.)).xyz; vNw = mat3(modelMatrix) * normal; if (kind > 6.5 && kind < 7.5) transformed += normal * sin(time * 2.2 + position.x * 1.3 + position.y * 2.) * .06;');
    s.fragmentShader = s.fragmentShader.replace('#include <common>', '#include <common>\nvarying float vK; varying vec3 vP, vNw; uniform sampler2D detail, nRock, nBark, heightTex; uniform float glow; vec3 wN; float hs(vec2 p){ return fract(sin(dot(p, vec2(41.3, 289.1))) * 4375.85); }' + SURF_PARS + FOG_FN).replace('#include <aomap_fragment>', SURF_END).replace('#include <normal_fragment_maps>', '#ifdef SURF_NORMAL\n normal = normalize((viewMatrix * vec4(wN, 0.)).xyz);\n#endif').replace('#include <color_fragment>', `
      vec3 col = vColor, W = normalize(vNw); float flatY = step(.75, abs(W.y)); vec2 tan2 = normalize(vec2(-W.z, W.x) + 1e-4); vec2 uv = mix(vec2(dot(vP.xz, tan2), vP.y), vP.xz, flatY); vec3 dt = texture2D(detail, uv * .17).rgb; float k = floor(vK + .5);
      if (k == 1.) { float r = floor(uv.y / .46); vec2 b = vec2(uv.x / .95 + mod(r, 2.) * .5, uv.y / .46); vec2 f = abs(fract(b) - .5); float e = max((f.x - .5) * .95 + .035, (f.y - .5) * .46 + .035); float mort = smoothstep(0., .02, e); col *= .82 + .3 * hs(floor(b)) ; col *= mix(1., .62, mort); col *= .84 + .3 * dt.r; float ms = smoothstep(.52, .72, texture2D(detail, vP.xz * .05 + vP.y * .03).r + W.y * .1); col = mix(col, vec3(.13,.24,.06) * (1. + dt.g), ms * .75); }
      else if (k == 2.) { col *= .9 + .18 * dt.r; col *= mix(.8, 1., smoothstep(0., .3, texture2D(detail, uv * .04).r)); }
      else if (k == 3.) { vec2 b = vec2(dot(vP.xz, tan2) / .42, vP.y / .3); float r = floor(b.y); b.x += mod(r, 2.) * .5; float x = fract(b.x) - .5; float y = fract(b.y); col *= .78 + .34 * hs(vec2(floor(b.x), r)); col *= mix(.62, 1.06, smoothstep(.0, .3, y - .35 + x * x * 1.7)); }
      else if (k == 4.) { float r = floor(uv.x / .24); col *= .8 + .28 * hs(vec2(r, 1.)); col *= mix(.6, 1., smoothstep(0., .08, abs(fract(uv.x / .24) - .5) * -1. + .5)); col *= .85 + .25 * texture2D(detail, vec2(uv.x * .6, uv.y * .05)).r; }
      else if (k == 5.) { col *= .75 + .5 * dt.g; }
      else if (k == 8.) { col *= .85 + .3 * dt.r; }
      vec2 hu = (vec2(vP.x, -vP.z) + ${HALF.toFixed(1)}) / ${(SIZE + CELL).toFixed(1)}; float inW = step(abs(vP.x), ${HALF.toFixed(1)}) * step(abs(vP.z), ${HALF.toFixed(1)}); float gh = mix(0., texture2D(heightTex, hu).r, inW); sAO = mix(.58, 1., smoothstep(-.1, 1.5, vP.y - gh)) * mix(1., .72, step(W.y, -.5)); sAO = mix(sAO, 1., step(.75, W.y) * .6);
      sRough = k == 1. ? .74 : k == 3. ? .56 : k == 4. ? .84 : k == 8. ? .3 : k == 0. ? .7 : .97; sRough = mix(sRough, .26, wet * smoothstep(.3, .9, W.y));
      #ifdef SURF_NORMAL
      wN = W; if (k == 1. || k == 2. || k == 4.) { vec4 nt = k == 4. ? texture2D(nBark, uv.xy * .55) : texture2D(nRock, uv * (k == 1. ? .42 : .2)); vec2 nn = (nt.rg * 2. - 1.) * (k == 1. ? .8 : k == 4. ? .5 : .22); vec3 tx = mix(vec3(tan2.x, 0., tan2.y), vec3(1., 0., 0.), flatY), ty = mix(vec3(0., 1., 0.), vec3(0., 0., 1.), flatY); wN = normalize(W + tx * nn.x + ty * nn.y); col *= mix(1., nt.a, k == 1. ? .6 : .3); if (k == 1.) { sRough = mix(sRough, nt.b, .5); } }
      #endif
      diffuseColor.rgb *= col;`).replace('#include <emissivemap_fragment>', 'if (k == 6.) totalEmissiveRadiance += vColor * (.15 + glow * 1.6); if (k == 8.) { vec3 V = normalize(vViewPosition); totalEmissiveRadiance += vColor * pow(1. - max(dot(normalize(vNormal), V), 0.), 2.5) * .5; }'); }; return m;
}
export const PAL = { wall: ['#f3e6cc', '#f0d9b5', '#e9e2d3', '#f2cfae', '#dfe3da'], roof: ['#c9573a', '#d2693f', '#b94a3c', '#4d7f95'], beam: '#6d4a32', stone: '#b9ab96', dark: '#8a7f74', glow: '#ffc764', brass: '#c79a4a', bronze: '#5c4a36' };

function house(b, w, d, h, wall, roof, r) {
  b.box(0, -1.6, 0, w + 0.5, 2.1, d + 0.5, PAL.stone, 1); b.box(0, 0.4, 0, w, h, d, wall, 2); const rh = w * 0.52; b.gable(0, h + 0.4, 0, w, rh, d, roof);
  for (const s of [-1, 1]) { b.tri([-w / 2, h + 0.4, s * d / 2], [w / 2, h + 0.4, s * d / 2], [0, h + 0.4 + rh, s * d / 2], wall, 2); for (const x of [-1, 1]) b.box(x * w / 2, 0.4, s * d / 2, 0.24, h, 0.24, PAL.beam, 4); b.box(0, h + 0.28, s * d / 2, w + 0.3, 0.24, 0.26, PAL.beam, 4); }
  b.box(0, 0.4, d / 2 + 0.03, 1.15, 2.1, 0.14, '#7a4a30', 4); b.box(0, 2.5, d / 2 + 0.3, 1.8, 0.16, 0.9, roof, 3); b.box(0, 0.05, d / 2 + 0.7, 1.7, 0.34, 1.1, PAL.stone, 1);
  const win = (x, y, z, yaw) => b.at(x, y, z, yaw, q => { q.box(0, 0, 0, 0.95, 1.15, 0.1, PAL.glow, 6); q.box(0, -0.12, 0.05, 1.25, 0.14, 0.22, PAL.beam, 4); q.box(0, 1.12, 0.04, 1.2, 0.12, 0.16, PAL.beam, 4); q.box(0, 0, 0.06, 0.08, 1.15, 0.06, PAL.beam, 4); q.box(0, 0.5, 0.06, 0.95, 0.07, 0.06, PAL.beam, 4); for (const s of [-1, 1]) q.box(s * 0.74, 0, 0.03, 0.42, 1.15, 0.08, '#4f7f78', 4); if (r() < 0.6) { q.box(0, -0.38, 0.22, 1.1, 0.26, 0.3, PAL.beam, 4); q.ball(-0.3, -0.05, 0.24, 0.2, '#e8748c', 5); q.ball(0.08, -0.02, 0.24, 0.22, '#f6c14e', 5); q.ball(0.38, -0.06, 0.24, 0.18, '#7fb84a', 5); } });
  for (const x of [-1, 1]) win(x * w * 0.31, 1.5, d / 2 + 0.05, 0); if (h > 4.4) for (const x of [-1, 0, 1]) win(x * w * 0.31, 3.7, d / 2 + 0.05, 0); for (const s of [-1, 1]) { win(s * (w / 2 + 0.05), 1.5, 0, s * PI / 2); if (h > 4.4) win(s * (w / 2 + 0.05), 3.7, 0, s * PI / 2); }
  b.box(w * 0.28, h + rh * 0.35, -d * 0.2, 0.8, rh * 0.9, 0.8, PAL.dark, 1);
}
function lamp(b) { b.cyl(0, 0, 0, 0.2, 0.14, 0.3, PAL.bronze, 8, 8); b.cyl(0, 0.3, 0, 0.07, 0.05, 2.7, PAL.bronze, 8, 6); b.box(0, 3, 0, 0.36, 0.46, 0.36, PAL.glow, 6); b.cone(0, 3.44, 0, 0.34, 0.3, PAL.bronze, 8, 4); }
function bench(b) { b.box(0, 0.42, 0, 1.9, 0.1, 0.5, '#96623c', 4); b.box(0, 0.75, -0.26, 1.9, 0.4, 0.08, '#96623c', 4); for (const s of [-1, 1]) b.box(s * 0.78, 0, 0, 0.12, 0.42, 0.46, PAL.bronze, 8); }
function stall(b, c) { for (const x of [-1, 1]) for (const z of [-1, 1]) b.cyl(x * 1.4, 0, z * 0.9, 0.07, 0.07, 2.5 + (z < 0 ? 0.35 : 0), PAL.beam, 4, 5); b.box(0, 0, 0.6, 2.9, 0.95, 0.7, '#a87346', 4); for (let i = 0; i < 6; i++) b.box(-1.5 + 0.3 + i * 0.6, 2.68, 0, 0.6, 0.08, 2.5, i % 2 ? '#f5ead4' : c, 7, [0.16, 0, 0]); const f = ['#e0633f', '#f2b441', '#7fae42', '#d84e5c']; for (let i = 0; i < 9; i++) b.ball(-1.1 + (i % 5) * 0.52, 1.08, 0.45 + (i > 4 ? 0.3 : 0), 0.14, f[i % 4]); }
function boat(b, c) { const g = new THREE.SphereGeometry(1, 12, 8, 0, PI * 2, PI / 2, PI / 2); g.scale(1, 0.75, 2.6); b.geo(g, 0, 0.55, 0, c, 4); b.box(0, 0.42, 0, 1.6, 0.08, 4, '#c89a66', 4); b.cyl(0, 0.4, 0.4, 0.08, 0.05, 4.4, PAL.beam, 4, 6); b.tri([0.05, 1.2, 0.3], [0.05, 4.6, 0.36], [0.5, 1.2, -2.0], '#f7efdc', 7); }

export function buildScenery(W, atmo, T0, scene) {
  const mat = archMaterial(atmo, T0), R = rng(77), H = W.terrain.height, group = new THREE.Group(), out = { spin: [], bob: [], mat }; scene.add(group);
  const add = (fn, cast = true) => { const b = new Build(); fn(b); if (b.i.length) { const m = b.mesh(mat, cast); group.add(m); return m; } };
  const solid = (x, z, y, h, hx, hz, yaw = 0, o) => W.solid(x, z, y, y + h, hx, hz, yaw, o);

  // ---- Harbour town ----
  add(b => {
    const c = TOWN; let made = 0; const clear = (x, z, r) => { for (const p of [...W.roads, ...Object.values(W.routes).map(q => q.path)]) if (p.nearest(x, z).d < r + p.width / 2) return false; return true; };
    for (const [ring, n, off] of [[31, 13, 0.1], [46, 19, 0.3], [62, 22, 0]]) for (let i = 0; i < n; i++) { const a = i / n * PI * 2 + off, x = c.x + cos(a) * ring, z = c.z + sin(a) * ring, y = H(x, z); if (!clear(x, z, 4.4) || y < 5 || abs(H(x + 3, z) - y) > 2.2 || abs(H(x, z + 3) - y) > 2.2 || abs(H(x - 3, z) - y) > 2.2) continue;
      const w = 6 + R() * 1.6, d = 5.6 + R() * 1.6, h = R() < 0.55 ? 5.4 : 3.3, yaw = Math.atan2(c.x - x, c.z - z); b.at(x, y - 0.25, z, yaw, q => house(q, w, d, h, PAL.wall[(R() * 5) | 0], PAL.roof[R() < 0.86 ? (R() * 3) | 0 : 3], R)); solid(x, z, y - 1, h + 4, w / 2 + 0.2, d / 2 + 0.2, yaw); made++; }
    out.houses = made;
    // Koi fountain in the middle of the plaza
    b.at(c.x, c.y, c.z, 0, q => { q.cyl(0, -0.3, 0, 5.2, 5.2, 0.42, PAL.stone, 1, 28); const g = new THREE.TorusGeometry(4.5, 0.32, 8, 32); g.rotateX(PI / 2); q.geo(g, 0, 0.55, 0, '#cbbda6', 1); q.cyl(0, 0, 0, 4.4, 4.4, 0.3, '#3aa7b8', 0, 28); q.cyl(0, 0.2, 0, 0.7, 0.45, 1.9, PAL.stone, 1, 10); q.cyl(0, 2.1, 0, 0.5, 1.7, 0.4, '#cbbda6', 1, 16); q.cyl(0, 2.45, 0, 1.5, 1.5, 0.08, '#8fe0e0', 0, 16);
      q.at(0, 2.5, 0, 0.6, k => { const koi = new THREE.SphereGeometry(0.42, 10, 8); koi.scale(0.6, 0.75, 1.9); k.geo(koi, 0, 0.9, 0, '#f7efe2', 0, [-0.9, 0, 0]); k.ball(0, 1.2, 0.18, 0.27, '#e8623a'); k.ball(0.02, 0.7, -0.16, 0.24, '#e8623a'); k.tri([0, 0.35, -0.4], [-0.42, -0.1, -0.75], [0.42, -0.1, -0.75], '#f3a184', 7); }); }); solid(c.x, c.z, c.y - 1, 1.75, 4.6, 4.6, 0.4); solid(c.x, c.z, c.y - 1, 4.6, 0.7, 0.7);
    for (let i = 0; i < 10; i++) { const a = i / 10 * PI * 2 + 0.31, x = c.x + cos(a) * 17, z = c.z + sin(a) * 17; b.at(x, H(x, z), z, 0, lamp); solid(x, z, c.y, 3.4, 0.16, 0.16); }
    for (const [a, col] of [[0.75, '#d9573f'], [1.35, '#3f8f8a'], [2.5, '#e0a03a'], [4.1, '#6a6fb5']]) { const x = c.x + cos(a) * 21, z = c.z + sin(a) * 21, yaw = Math.atan2(c.x - x, c.z - z); b.at(x, H(x, z), z, yaw, q => stall(q, col)); solid(x, z, c.y - 0.5, 1.6, 1.6, 1.2, yaw); }
    for (const a of [0.2, 1.9, 3.4, 5.3]) { const x = c.x + cos(a) * 10.5, z = c.z + sin(a) * 10.5; b.at(x, H(x, z), z, Math.atan2(c.x - x, c.z - z) + PI, bench); }
    for (let i = 0; i < 26; i++) { const a = R() * 6.28, r = 24 + R() * 30, x = c.x + cos(a) * r, z = c.z + sin(a) * r; if (!clear(x, z, 1.5)) continue; b.at(x, H(x, z), z, R() * 6, q => R() < 0.5 ? (q.cyl(0, 0, 0, 0.36, 0.42, 0.9, '#9a6a42', 4, 9), q.cyl(0, 0.35, 0, 0.44, 0.44, 0.08, PAL.bronze, 8, 9)) : q.box(0, 0, 0, 0.8, 0.7, 0.8, '#b98955', 4)); }
  });
  // Seawall, pier and boats
  add(b => { for (let x = -118; x < 70; x += 6) { const z = -197 + 1.2 * sin(x / 20), y = max(2.6, min(7, H(x, z + 5))); if (abs(x + 84) < 14) continue; b.box(x, -4, z, 6.1, y + 4.7, 1.6, PAL.stone, 1); b.box(x, y + 0.65, z, 6.1, 0.22, 2, '#cdbfa8', 1); solid(x, z, -4, y + 4.9, 3.05, 0.9); }
    for (let k = 0; k < 9; k++) { b.box(18, 2.3, -200 - k * 4, 4.2, 0.24, 3.9, '#a97b4f', 4); for (const s of [-1, 1]) b.cyl(18 + s * 2, -6, -200 - k * 4, 0.2, 0.2, 9, PAL.beam, 4, 6); } solid(18, -218, 2, 0.54, 2.1, 20); });
  for (const [x, z, y, c] of [[24.5, -212, 0.6, '#c9573a'], [11, -224, 2.6, '#3f7f95'], [-60, -216, 1.2, '#e8d9b8'], [-20, -230, 4, '#5f9a6a']]) { const m = add(b => boat(b, c)); m.position.set(x, 0, -z); m.rotation.y = y; out.bob.push(m); }

  // ---- Convent on the cliff: chapel, bell tower, cloister ----
  add(b => { const x = -236, z = 236, y = H(-222, 222); b.at(x, y, z, 2.5, q => {
      q.box(0, -8, 0, 15, 9, 24, PAL.stone, 1); q.box(0, 1, 0, 11, 8, 20, '#efe5d2', 2); q.gable(0, 9, 0, 11, 6, 20, '#a9473a'); for (const s of [-1, 1]) { q.tri([-5.5, 9, s * 10], [5.5, 9, s * 10], [0, 15, s * 10], '#efe5d2', 2); for (let i = -2; i < 3; i++) { q.box(s * 6.1, 1, i * 4, 1.2, 6.5, 1, PAL.stone, 1); if (i < 2) { q.box(s * 5.55, 3.2, i * 4 + 2, 0.15, 3.2, 1.2, '#ffd98a', 6); } } }
      q.at(0, 1, 10.2, 0, k => { k.arch(2.6, 4.4, 0.6, 0.8, '#cdbfa8'); k.box(0, 0, -0.1, 2.5, 4.2, 0.2, '#6d4a32', 4); }); q.cyl(0, 9.6, 10.15, 1.5, 1.5, 0.2, '#8ad0e8', 6, 16, [PI / 2, 0, 0]);
      q.at(-9, 0, 5, 0, t => { t.box(0, -8, 0, 7, 27, 7, '#d8cab2', 1); for (const [cx, cz] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) t.box(cx * 3, 19, cz * 3, 1.1, 6, 1.1, '#efe5d2', 2); t.box(0, 18.6, 0, 7.8, 0.7, 7.8, '#cdbfa8', 1); t.box(0, 25, 0, 7.8, 0.8, 7.8, '#cdbfa8', 1); t.geo(new THREE.ConeGeometry(5.6, 9, 4, 1).rotateY(PI / 4), 0, 30.3, 0, '#a9473a', 3); t.cyl(0, 20.2, 0, 1.5, 0.7, 2.2, PAL.brass, 8, 12); t.cyl(0, 22.3, 0, 0.12, 0.12, 2.6, PAL.bronze, 8, 5); t.box(0, 34.6, 0, 0.16, 2, 0.16, PAL.brass, 8); t.box(0, 35.6, 0, 1.1, 0.16, 0.16, PAL.brass, 8); }); });
    for (let i = 0; i < 6; i++) { const cx = -214 + i * 4.6 - 14, cz = 230 - i * 1.4 + 8; b.at(cx, H(cx, cz) - 0.4, cz, 0.3, q => q.arch(3.2, 4, 0.7, 0.8, '#d8cab2')); } solid(-236, 236, y - 4, 20, 7, 11, 2.5); });
  // ---- Windmills over the pastures ----
  for (const [x, z, s] of [[86, 262, 1.15], [184, 196, 0.95], [112, -118, 0.8]]) { const y = H(x, z); add(b => b.at(x, y - 0.6, z, 0, q => { q.cyl(0, 0, 0, 3.4, 2.3, 9, '#efe3cb', 2, 12); q.cyl(0, 0, 0, 3.7, 3.55, 1.6, PAL.stone, 1, 12); q.cone(0, 9, 0, 2.9, 3, '#b94a3c', 3, 12); q.box(0, 0.6, 3.2, 1.2, 2.2, 0.5, '#6d4a32', 4); q.box(0, 5, 2.75, 0.8, 1.1, 0.3, PAL.glow, 6); q.cyl(0, 8.6, 2.9, 0.22, 0.22, 1.6, PAL.beam, 4, 6, [PI / 2, 0, 0]); }, s)); solid(x, z, y - 1, 11 * s, 2.7 * s, 2.7 * s, 0.4);
    const f = add(b => { for (let i = 0; i < 4; i++) { const a = i * PI / 2; b.at(0, 0, 0, 0, q => { const m = new THREE.Matrix4().makeRotationZ(a); q.stack.push(q.m.clone().multiply(m)); q.box(0, 0.3, 0, 0.18, 6, 0.14, PAL.beam, 4); q.box(0.62, 1.3, 0.05, 1.1, 4.7, 0.05, '#f7efdc', 7); q.stack.pop(); }); } b.ball(0, 0, 0, 0.35, PAL.bronze, 8); }); f.position.set(x, y - 0.6 + 8.6 * s, -(z + 3.6 * s)); f.scale.setScalar(s); out.spin.push(f); }
  // ---- Millpond park: big fountain, benches ----
  add(b => { const x = 92, z = -140, y = H(x, z); b.at(x, y, z, 0, q => { q.cyl(0, -0.5, 0, 4.4, 4.2, 1.2, PAL.stone, 1, 18); q.cyl(0, 0.6, 0, 3.7, 3.7, 0.12, '#54bcc4', 0, 18); q.cyl(0, 0.6, 0, 0.6, 0.5, 2, PAL.stone, 1, 8); q.cyl(0, 2.5, 0, 0.4, 1.4, 0.4, '#cdbfa8', 1, 12); q.ball(0, 3.3, 0, 0.45, '#cdbfa8', 1); }); solid(x, z, y - 1, 1.75, 4, 4, 0.4);
    b.at(82, H(82, -147), -147, 0.9, bench); b.at(101, H(101, -147), -147, -0.8, bench); b.at(79, H(79, -145), -145, 0.9, q => { q.cyl(0, 0, 0, 0.22, 0.16, 0.85, PAL.dark, 1, 8); q.cyl(0, 0.85, 0, 0.2, 0.34, 0.16, '#cdbfa8', 1, 10); }); for (const [a, c] of [[86, -134], [99, -135], [92, -150]]) b.at(a, H(a, c), c, 0, lamp); });
  // ---- Quarry monoliths ----
  add(b => { const g = (x, z, w, h, d, yaw, tilt) => { const y = H(x, z); b.at(x, y - 3, z, yaw, q => q.tilt(tilt, tilt * 0.6, k => { k.box(0, 0, 0, w, h, d, '#8f8a92', 1); k.box(0, h * 0.62, 0, w + 0.35, h * 0.07, d + 0.35, '#a79f9a', 1); k.box(0, h * 0.16, 0, w + 0.35, h * 0.05, d + 0.35, '#a79f9a', 1); k.box(0, h, 0, w * 0.8, h * 0.08, d * 0.8, '#7c7780', 1); })); solid(x, z, y - 3, h, w / 2, d / 2, yaw); };
    const P = W.routes.vexa.path; for (let s = 20, k = 0; s < P.length - 20; s += 19, k++) { const a = P.at(s), yaw = P.yaw(s), sd = k % 2 ? 1 : -1, o = 13 + R() * 9, x = a.x + cos(yaw) * o * sd, z = a.z - sin(yaw) * o * sd; if (P.nearest(x, z).d < 10.5) continue; g(x, z, 3 + R() * 2.6, 11 + R() * 13, 2.6 + R() * 2, yaw + R() * 0.7, (R() - 0.5) * 0.2); }
    for (const [x, z] of [[176, -186], [198, -190], [168, -170]]) { const y = H(x, z); b.at(x, y, z, 0, q => { for (let i = 0; i < 3; i++) q.cyl(i * 2.6, -1, i, 0.75, 0.65, 3 + R() * 5, '#a59c94', 1, 10); }); } });
  // ---- Spire summit pavilion ----
  add(b => { const p = W.routes.lumi.path.at(W.routes.lumi.path.length - 1), y = H(-10, 62); b.at(-10, y, 62, 0, q => { q.cyl(0, -3, 0, 7.4, 7, 3.2, PAL.stone, 1, 20); for (let i = 0; i < 8; i++) { const a = i / 8 * 6.283 + 0.39; q.cyl(cos(a) * 5.6, 0.2, sin(a) * 5.6, 0.34, 0.28, 4.6, '#efe5d2', 2, 8); } const t = new THREE.TorusGeometry(5.6, 0.35, 6, 24); t.rotateX(PI / 2); q.geo(t, 0, 5, 0, '#cdbfa8', 1); q.cone(0, 5.2, 0, 6.6, 3.6, '#4d7f95', 3, 16); q.ball(0, 9, 0, 0.4, PAL.brass, 8); }); });

  // ---- Route masonry: exactly the solids the physics uses, dressed up ----
  for (const r of Object.values(W.routes)) add(b => {
    const st = { solana: '#cfc0a6', kora: '#b8a78c', vexa: '#97919a', lumi: '#c2b49c' }[r.id];
    for (const q of W.boxes) { if (!['deck', 'pillar', 'beam', 'mural'].includes(q.style) || r.path.nearest(q.cx, q.cz).d > 9) continue; const w = q.hx * 2, d = q.hz * 2, h = q.maxY - q.minY; b.at(q.cx, q.minY, q.cz, q.yaw * PI / 180, k => {
      if (q.style === 'beam') { k.box(0, 0, 0, w, h, d, st, 1); k.box(0, h, 0, w + 0.6, 0.25, d + 0.6, '#d9ccb4', 1); k.gable(0, h + 0.2, 0, d + 0.7, 0.01, 0.01, st); return; }
      k.box(0, 0, 0, w, h - (q.style === 'deck' ? 0.02 : 0), d, st, 1);
      if (q.style === 'deck') { k.box(0, h - 0.62, 0, w + 0.35, 0.3, d + 0.35, '#d9ccb4', 1); for (const s of [-1, 1]) for (const e of [-1, 1]) { k.box(s * (q.hx - 0.35), h, e * (q.hz - 0.4), 0.6, 0.75, 0.6, st, 1); k.box(s * (q.hx - 0.35), h + 0.75, e * (q.hz - 0.4), 0.78, 0.16, 0.78, '#d9ccb4', 1); } }
      if (q.style === 'mural') { k.box(0, h, 0, w + 0.5, 0.35, d + 0.3, '#d9ccb4', 1); k.box(0, h - 5.4, 0, w + 0.14, 0.22, d + 0.06, '#d9ccb4', 1); k.box(0, h - 1.4, 0, w + 0.14, 0.22, d + 0.06, '#d9ccb4', 1); for (let z = -q.hz + 2; z < q.hz - 1; z += 3.4) k.box(0, h - 5.2, z, w + 0.18, 3.8, 0.4, '#bfb099', 1); }
      if (q.style === 'pillar') { k.box(0, h, 0, w + 0.4, 0.3, d + 0.4, '#d9ccb4', 1); } }); }
    // Poles: weathered bronze in a carved base
    for (const p of W.poles) if (p.id.startsWith(r.id)) b.at(p.x, p.y, p.z, 0, k => { k.cyl(0, -0.2, 0, 0.95, 0.75, 0.75, st, 1, 8); k.cyl(0, 0.5, 0, 0.17, 0.12, p.height - 1, PAL.bronze, 8, 8); for (const y of [1.2, 3.4, 5.6, 7.6]) k.cyl(0, y, 0, 0.27, 0.27, 0.16, PAL.brass, 8, 10); k.ball(0, p.height - 0.3, 0, 0.32, PAL.brass, 8); });
    // Ledges and edge dressing so the line ahead always reads
    for (const f of W.decor) if (f.route === r.id && f.t === 'ledge') b.at(f.x, f.y, f.z, f.yaw, k => { k.box(0, -f.d * 0.5 - 1.5, 0.2, f.w + 1.6, f.d + 1.4, 0.8, st, 1); });
    const L = r.path.length; for (let s = 14; s < L - 12; s += r.id === 'kora' ? 4.2 : 7.5) { if (r.gaps.some(g => s > g.s - 7 && s < g.s + g.len + 7) || r.feats.some(f => f[0] !== 'jump' && abs(f[1] - s) < 5)) continue; const a = r.path.at(s), yaw = r.path.yaw(s); for (const e of [-1, 1]) { const o = r.width / 2 + 1.5, x = a.x + cos(yaw) * o * e, z = a.z - sin(yaw) * o * e, y = H(x, z) - 0.15; if (abs(y - a.y) > 4) continue;
        b.at(x, y, z, yaw, k => { if (r.id === 'kora') { k.box(0, 0, 0, 0.16, 1.15, 0.16, '#8b6242', 4); const n = r.path.at(s + 4.2), ny = r.path.yaw(s + 4.2), nx = n.x + cos(ny) * o * e, nz = n.z - sin(ny) * o * e, dy = H(nx, nz) - 0.15 - y, len = hypot(nx - x, nz - z), dir = Math.atan2(nx - x, nz - z) - yaw; for (const h of [0.5, 0.92]) k.at(0, h, 0, dir, u => u.box(0, dy / 2, len / 2, 0.08, 0.13, hypot(len, dy), '#a87a52', 4, [-Math.atan2(dy, len), 0, 0])); }
          else if (r.id === 'vexa') { const h = 0.6 + R() * 2.2; k.cyl(0, 0, 0, 0.5, 0.46, h, '#9b949b', 1, 8); k.cyl(0, 0, 0, 0.68, 0.62, 0.3, '#aaa39f', 1, 8); }
          else if (r.id === 'lumi') { k.cyl(0, 0, 0, 0.11, 0.09, 1.4, '#7a5a3e', 4, 6); k.ball(0, 1.45, 0, 0.16, '#7fb84a', 5); }
          else { k.box(0, 0, 0, 0.55, 0.85, 0.55, st, 1); k.box(0, 0.85, 0, 0.72, 0.14, 0.72, '#d9ccb4', 1); if (R() < 0.3) k.ball(0, 1.22, 0, 0.32, '#77a845', 5); } }); } }
    // Start, checkpoint and finish arches with plain linen pennants
    const gate = (s, big) => { const a = r.path.at(s), yaw = r.path.yaw(s), w = r.width + 2.4; b.at(a.x, a.y - 0.6, a.z, yaw, k => { for (const e of [-1, 1]) { k.box(e * w / 2, 0, 0, 1.1, big ? 7 : 5.4, 1.1, st, 1); k.box(e * w / 2, big ? 7 : 5.4, 0, 1.5, 0.4, 1.5, '#d9ccb4', 1); k.cone(e * w / 2, big ? 7.4 : 5.8, 0, 0.9, 1, '#b2503f', 3, 4); } const y = big ? 6.4 : 5; k.box(0, y, 0, w, 0.14, 0.14, PAL.beam, 4); const n = Math.round(w / 1.1); for (let i = 1; i < n; i++) { const x = -w / 2 + i * w / n, c = ['#f4ead6', '#d9826a', '#f4ead6', '#8fb3a0'][i % 4]; k.tri([x - 0.42, y, 0], [x + 0.42, y, 0], [x, y - 0.95, 0], c, 7); } if (big) { k.box(0, y + 0.1, 0, w * 0.6, 1.1, 0.3, '#8a5f3f', 4); } }); for (const e of [-1, 1]) solid(a.x + cos(yaw) * w / 2 * e, a.z - sin(yaw) * w / 2 * e, a.y - 1, 7, 0.55, 0.55, yaw); };
    gate(r.startS + 6, true); r.checks.forEach(s => gate(s, false)); gate(L - 11, true);
  });
  // Scattered rocks on slopes
  add(b => { for (let k = 0, n = 0; k < 2500 && n < 170; k++) { const x = (R() - 0.5) * 560, z = (R() - 0.5) * 560, s = W.terrain.surface(x, z); if (s.y < 1 || s.slope < 0.25 || Object.values(W.routes).some(r => r.path.nearest(x, z).d < r.width / 2 + 3.5) || W.roads.some(p => p.nearest(x, z).d < 5)) continue; b.rock(x, s.y, z, 0.7 + R() * 2.2, k, ['#8d857c', '#9a8f83', '#7f7a7c'][k % 3]); n++; } });
  W.arena.index();

  // Birds
  const bg = new THREE.BufferGeometry(); bg.setAttribute('position', new THREE.Float32BufferAttribute([0, 0, 0.3, 0, 0, -0.3, -1, 0.05, -0.1, 0, 0, 0.3, 1, 0.05, -0.1, 0, 0, -0.3], 3)); bg.setAttribute('wing', new THREE.Float32BufferAttribute([0, 0, 1, 0, 1, 0], 1));
  const bm = new THREE.ShaderMaterial({ side: THREE.DoubleSide, uniforms: { time: atmo.u.time }, vertexShader: 'attribute float wing; uniform float time; void main(){ float id = float(gl_InstanceID); vec3 p = position; p.y += wing * sin(time * (6. + mod(id, 3.)) + id) * .55 * step(.3, sin(time * .4 + id * 1.7) + .8); gl_Position = projectionMatrix * modelViewMatrix * instanceMatrix * vec4(p, 1.); }', fragmentShader: 'void main(){ gl_FragColor = vec4(.96, .95, .93, 1.); }' }), birds = new THREE.InstancedMesh(bg, bm, 26); birds.frustumCulled = false; scene.add(birds); const o3 = new THREE.Object3D();
  out.update = (t) => { out.spin.forEach((f, i) => { f.rotation.z = t * (0.5 + i * 0.1); }); out.bob.forEach((m, i) => { m.position.y = sin(t * 0.9 + i * 2) * 0.12; m.rotation.z = sin(t * 0.7 + i) * 0.05; });
    for (let i = 0; i < 26; i++) { const g = i % 3, a = t * (0.09 + g * 0.02) + g * 2 + (i >> 1) * 0.09, r = 60 + g * 50 + (i % 5) * 4, cx = [0, -190, 150][g], cz = [170, -120, -60][g]; o3.position.set(cx + cos(a) * r, 46 + g * 44 + sin(t * 0.5 + i) * 3, cz + sin(a) * r); o3.rotation.set(0, -a, 0.2); o3.scale.setScalar(0.75); o3.updateMatrix(); birds.setMatrixAt(i, o3.matrix); } birds.instanceMatrix.needsUpdate = true; };
  return out;
}
