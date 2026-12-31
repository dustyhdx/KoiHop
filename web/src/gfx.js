// Sky, light, terrain, water, grass and foliage. Render space mirrors physics space: (x, y, -z).
import * as THREE from 'three';
import { N, CELL, HALF, SIZE, fbm, rng } from './world.js';
const C = h => new THREE.Color(h);

// Soft two-step anime shading for every Lambert surface
THREE.ShaderChunk.lights_lambert_pars_fragment = THREE.ShaderChunk.lights_lambert_pars_fragment.replace('float dotNL = saturate( dot( geometryNormal, directLight.direction ) );', 'float dotNL = smoothstep( 0.02, 0.42, dot( geometryNormal, directLight.direction ) );');
// Distance haze picks up the sun's colour when you look towards it
THREE.ShaderChunk.fog_pars_vertex = '#ifdef USE_FOG\n varying float vFogDepth; varying vec3 vFogDir;\n#endif';
THREE.ShaderChunk.fog_vertex = '#ifdef USE_FOG\n vFogDepth = length( mvPosition.xyz ); vFogDir = ( vec4( mvPosition.xyz, 0. ) * viewMatrix ).xyz;\n#endif';
THREE.ShaderChunk.fog_pars_fragment = '#ifdef USE_FOG\n uniform vec3 fogColor; varying float vFogDepth; varying vec3 vFogDir; uniform float fogDensity;\n#endif';
THREE.ShaderChunk.fog_fragment = `#ifdef USE_FOG
 float fogF = 1. - exp( - pow( vFogDepth * fogDensity, 1.35 ) ); fogF *= .93;
 gl_FragColor.rgb = mix( gl_FragColor.rgb, fogColor, fogF );
#endif`;

export const SKIES = {
  day:   { top: '#2f7fd6', mid: '#7cc4ee', low: '#e9f1e6', lit: '#ffffff', shade: '#a9bfe0', sun: '#fff0d2', sunI: 2.5, dir: [-0.5, 0.72, 0.42], amb: '#bcd6ff', gnd: '#8f9a72', ambI: 1.45, fog: '#b9d8e8', dens: 0.0028, glow: 0, star: 0, cover: 0.62 },
  gold:  { top: '#3b6fc0', mid: '#f0b58a', low: '#ffe0a3', lit: '#fff1d6', shade: '#c98fa0', sun: '#ffc98a', sunI: 2.7, dir: [-0.78, 0.36, 0.3], amb: '#c9c4f2', gnd: '#a88f78', ambI: 1.3, fog: '#efc6a4', dens: 0.0030, glow: 0.35, star: 0, cover: 0.62 },
  dusk:  { top: '#2b2f6e', mid: '#a5628f', low: '#ff9e72', lit: '#ffb48c', shade: '#6a4a82', sun: '#ff9a6e', sunI: 1.7, dir: [-0.86, 0.2, -0.3], amb: '#a89ee6', gnd: '#6e5b80', ambI: 1.25, fog: '#a86f93', dens: 0.0036, glow: 0.85, star: 0.35, cover: 0.56 },
  night: { top: '#0b1136', mid: '#1d2c66', low: '#4a5694', lit: '#6f80bd', shade: '#1f2a5c', sun: '#9db8ff', sunI: 1.1, dir: [0.4, 0.62, 0.35], amb: '#8c9fe6', gnd: '#3c4270', ambI: 1.15, fog: '#2f3c78', dens: 0.0040, glow: 1, star: 1, cover: 0.36 },
  rain:  { top: '#56657a', mid: '#8595a5', low: '#b3bec4', lit: '#aab6c0', shade: '#66748a', sun: '#d5e2ee', sunI: 0.8, dir: [-0.4, 0.8, 0.3], amb: '#b7c6da', gnd: '#6f7670', ambI: 1.6, fog: '#94a3b0', dens: 0.0052, glow: 0.8, star: 0, cover: 0.9 },
};

export class Atmosphere {
  constructor(renderer, scene) {
    this.r = renderer; this.scene = scene; this.u = { time: { value: 0 }, glow: { value: 0 }, wind: { value: 1 } };
    this.sun = new THREE.DirectionalLight(0xffffff, 2); this.hemi = new THREE.HemisphereLight(0xffffff, 0x888888, 1); this.sun.castShadow = true;
    const s = this.sun.shadow; s.mapSize.set(1024, 1024); s.camera.near = 1; s.camera.far = 190; s.bias = -0.0006; s.normalBias = 0.06; s.radius = 2; const e = 30; Object.assign(s.camera, { left: -e, right: e, top: e, bottom: -e });
    scene.add(this.sun, this.sun.target, this.hemi); scene.fog = new THREE.FogExp2(0xffffff, 0.003);
    this.rt = new THREE.WebGLRenderTarget(1024, 512, { depthBuffer: false, wrapS: THREE.RepeatWrapping, magFilter: THREE.LinearFilter, minFilter: THREE.LinearFilter });
    const U = this.bu = {}; for (const k of ['top', 'mid', 'low', 'lit', 'shade', 'sun']) U[k] = { value: new THREE.Vector3() }; U.dir = { value: new THREE.Vector3() }; U.star = { value: 0 }; U.cover = { value: 0.5 };
    this.bake = new THREE.Mesh(new THREE.PlaneGeometry(2, 2), new THREE.ShaderMaterial({ uniforms: U, depthTest: false, vertexShader: 'varying vec2 v; void main(){ v = uv; gl_Position = vec4(position.xy, 0., 1.); }', fragmentShader: `
      varying vec2 v; uniform vec3 top, mid, low, lit, shade, sun, dir; uniform float star, cover;
      float h(vec3 p){ p = fract(p * .3183 + .1); p *= 17.; return fract(p.x * p.y * p.z * (p.x + p.y + p.z)); }
      float n(vec3 x){ vec3 i = floor(x), f = fract(x); f = f*f*(3.-2.*f); return mix(mix(mix(h(i),h(i+vec3(1,0,0)),f.x),mix(h(i+vec3(0,1,0)),h(i+vec3(1,1,0)),f.x),f.y),mix(mix(h(i+vec3(0,0,1)),h(i+vec3(1,0,1)),f.x),mix(h(i+vec3(0,1,1)),h(i+vec3(1,1,1)),f.x),f.y),f.z); }
      float fb(vec3 p){ float s = 0., a = .5; for(int i=0;i<6;i++){ s += n(p)*a; p = p*2.03 + 7.; a *= .5; } return s; }
      float cloud(vec3 d){ vec3 q = vec3(d.x, d.y * 2.6, d.z) * 3.1; float b = fb(q); float puff = fb(q * 2.7 + 3.); return smoothstep(1. - cover, 1.22 - cover, b * .78 + puff * .3 + .03 - abs(d.y - .16) * .22); }
      void main(){ float a = v.x * 6.28318, e = (v.y - .5) * 3.14159; vec3 d = vec3(cos(e)*sin(a), sin(e), cos(e)*cos(a)); float y = max(d.y, 0.);
        vec3 c = mix(low, mid, smoothstep(0., .2, y)); c = mix(c, top, smoothstep(.12, .75, y)); float s = max(dot(d, dir), 0.);
        c += sun * (pow(s, 8.) * .22 + pow(s, 64.) * .35); float st = step(.9975, h(floor(d * 210.))) * star * smoothstep(.05, .4, y); c += st;
        float k = cloud(d); float up = cloud(normalize(d + dir * .09)); vec3 cc = mix(lit, shade, clamp(up * .95 - (1. - k) * .5, 0., 1.)); cc += sun * pow(s, 5.) * .25 * (1. - k * .5);
        c = mix(c, cc, k * smoothstep(-.02, .09, d.y) * .96); c = mix(low, c, smoothstep(-.06, .05, d.y)); c = mix(c, sun * 1.05, smoothstep(.9988, .9993, s) * (1. - star) * (1. - k)); gl_FragColor = vec4(min(c, 1.), 1.); }` }));
    this.bakeS = new THREE.Scene(); this.bakeS.add(this.bake); this.bakeC = new THREE.Camera();
    this.dome = new THREE.Mesh(new THREE.SphereGeometry(900, 32, 20), new THREE.ShaderMaterial({ side: THREE.BackSide, depthWrite: false, fog: false, uniforms: { t: { value: this.rt.texture }, time: this.u.time }, vertexShader: 'varying vec3 d; void main(){ d = position; vec4 p = projectionMatrix * vec4(mat3(viewMatrix) * position, 1.); gl_Position = p.xyww; }', fragmentShader: 'varying vec3 d; uniform sampler2D t; void main(){ vec3 q = normalize(d); vec2 u = vec2(atan(q.x, q.z) / 6.28318, asin(clamp(q.y, -1., 1.)) / 3.14159 + .5); gl_FragColor = textureLod(t, u, 0.); }' }));
    this.dome.frustumCulled = false; this.dome.renderOrder = 5; scene.add(this.dome); this.set('gold');
  }
  set(name) {
    const s = SKIES[name], U = this.bu; this.name = name; this.cur = s; const v = (k, h) => { const c = C(h).convertLinearToSRGB(); U[k].value.set(c.r, c.g, c.b); };
    for (const k of ['top', 'mid', 'low', 'lit', 'shade', 'sun']) v(k, s[k]); this.dir = new THREE.Vector3(s.dir[0], s.dir[1], -s.dir[2]).normalize(); U.dir.value.copy(this.dir); U.star.value = s.star; U.cover.value = s.cover;
    this.r.setRenderTarget(this.rt); this.r.render(this.bakeS, this.bakeC); this.r.setRenderTarget(null);
    this.sun.color.set(s.sun); this.sun.intensity = s.sunI; this.hemi.color.set(s.amb); this.hemi.groundColor.set(s.gnd); this.hemi.intensity = s.ambI; this.scene.fog.color.set(s.fog); this.scene.fog.density = s.dens; this.u.glow.value = s.glow;
  }
  follow(p) { const q = 60 / 1024, x = Math.round(p.x / q) * q, z = Math.round(p.z / q) * q; this.sun.target.position.set(x, p.y, z); this.sun.position.copy(this.dir).multiplyScalar(90).add(this.sun.target.position); }
}

const canvasTex = (w, h, draw, o = {}) => { const c = document.createElement('canvas'); c.width = w; c.height = h; draw(c.getContext('2d'), w, h); const t = new THREE.CanvasTexture(c); t.wrapS = t.wrapT = THREE.RepeatWrapping; t.anisotropy = 4; if (o.srgb) t.colorSpace = THREE.SRGBColorSpace; t.needsUpdate = true; return t; };
function detailTexture() { // r: soft noise, g: grass strokes, b: paving gaps, a unused. Tileable.
  return canvasTex(256, 256, (g, w) => {
    const R = rng(11), im = g.createImageData(w, w), r = new Float32Array(w * w).fill(0), s = new Float32Array(w * w).fill(0.5), b = new Float32Array(w * w).fill(1);
    for (const n of [4, 8, 16, 32]) { const L = Array.from({ length: n * n }, R); for (let y = 0; y < w; y++) for (let x = 0; x < w; x++) { const u = x / w * n, v = y / w * n, i = u | 0, j = v | 0, f = u - i, k = v - j, F = f * f * (3 - 2 * f), K = k * k * (3 - 2 * k), q = (a, c) => L[(a % n) + (c % n) * n]; r[y * w + x] += ((q(i, j) * (1 - F) + q(i + 1, j) * F) * (1 - K) + (q(i, j + 1) * (1 - F) + q(i + 1, j + 1) * F) * K) * 2 / n; } }
    for (let k = 0; k < 2600; k++) { let x = R() * w, y = R() * w; const l = 6 + R() * 12, d = (R() - 0.5) * 0.7, v = R() * 0.9; for (let i = 0; i < l; i++) { s[((y | 0) & 255) * w + ((x | 0) & 255)] = v; y += 1; x += d; } }
    const P = []; for (let j = 0; j < 6; j++) for (let i = 0; i < 6; i++) P.push([(i + 0.2 + R() * 0.6) / 6 * w, (j + 0.2 + R() * 0.6) / 6 * w]);
    for (let y = 0; y < w; y++) for (let x = 0; x < w; x++) { let a = 1e9, c = 1e9; for (const p of P) { let dx = Math.abs(p[0] - x), dy = Math.abs(p[1] - y); if (dx > w / 2) dx = w - dx; if (dy > w / 2) dy = w - dy; const d = Math.max(dx, dy) * 0.6 + Math.hypot(dx, dy) * 0.5; if (d < a) { c = a; a = d; } else if (d < c) c = d; } b[y * w + x] = Math.min(1, Math.max(0, (c - a - 1) / 4)); }
    for (let i = 0; i < w * w; i++) { im.data[i * 4] = r[i] * 1.06 * 255; im.data[i * 4 + 1] = s[i] * 255; im.data[i * 4 + 2] = b[i] * 255; im.data[i * 4 + 3] = 255; } g.putImageData(im, 0, 0);
  });
}
// Shared ground colour, used by terrain and by every blade of grass so they melt together
const GROUND = `
 uniform sampler2D maskTex, detail; uniform vec3 gA, gB, gC;
 vec3 grassCol(vec2 w, float m){ float d = texture2D(detail, w * .011).r; vec3 c = mix(gA, gB, smoothstep(.3, .7, m * .6 + d * .4)); return mix(c, gC, smoothstep(.56, .8, texture2D(detail, w * .0045 + .3).r)); }
 vec2 toUv(vec2 w){ return (vec2(w.x, -w.y) + ${HALF.toFixed(1)}) / ${(SIZE + CELL).toFixed(1)} + ${(0.5 / N).toFixed(7)}; }`;

export function buildTerrain(W, atmo, scene) {
  const half = new Uint16Array(N * N), mask = new Uint8Array(N * N * 4), { H, M } = W;
  for (let i = 0; i < N * N; i++) { half[i] = THREE.DataUtils.toHalfFloat(H[i]); const p = M[i * 4], k = M[i * 4 + 1]; mask[i * 4] = k === 1 ? p : 0; mask[i * 4 + 1] = k === 2 ? p : 0; mask[i * 4 + 2] = M[i * 4 + 2]; mask[i * 4 + 3] = M[i * 4 + 3]; }
  const hT = new THREE.DataTexture(half, N, N, THREE.RedFormat, THREE.HalfFloatType), mT = new THREE.DataTexture(mask, N, N); for (const t of [hT, mT]) { t.magFilter = t.minFilter = THREE.LinearFilter; t.needsUpdate = true; }
  const detail = detailTexture(), U = { maskTex: { value: mT }, heightTex: { value: hT }, detail: { value: detail }, gA: { value: C('#5f9f35') }, gB: { value: C('#8fc248') }, gC: { value: C('#bccb5a') }, time: atmo.u.time };
  const mat = new THREE.MeshLambertMaterial(); mat.onBeforeCompile = s => { Object.assign(s.uniforms, U);
    s.vertexShader = s.vertexShader.replace('#include <common>', '#include <common>\nvarying vec3 vW; varying vec3 vN2;').replace('#include <begin_vertex>', '#include <begin_vertex>\nvW = position; vN2 = normal;');
    s.fragmentShader = s.fragmentShader.replace('#include <common>', '#include <common>\nvarying vec3 vW; varying vec3 vN2;' + GROUND).replace('#include <map_fragment>', `
      vec4 mk = texture2D(maskTex, toUv(vW.xz)); vec3 nn = normalize(vN2); vec3 d1 = texture2D(detail, vW.xz * .16).rgb, d2 = texture2D(detail, vW.xz * .043).rgb;
      float side = abs(nn.x) > abs(nn.z) ? vW.z : vW.x; vec3 rk = texture2D(detail, vec2(side * .06, vW.y * .13)).rgb; float lay = texture2D(detail, vec2(side * .008, vW.y * .05)).r;
      vec3 g = grassCol(vW.xz, mk.b) * (.86 + .26 * d1.g);
      vec3 rock = mix(vec3(.30,.27,.29), vec3(.62,.54,.47), smoothstep(.3,.72,lay)) * (.72 + .5 * rk.r); rock = mix(rock, rock * .62, smoothstep(.5, .42, abs(fract(vW.y * .21 + lay * 2.) - .5)) * .5);
      vec3 snow = vec3(.86,.9,1.); vec3 sand = vec3(.88,.76,.55) * (.9 + .18 * d1.r);
      float steep = smoothstep(.80, .68, nn.y + (d2.r - .5) * .14); vec3 c = mix(g, rock, steep); c = mix(c, sand, smoothstep(3.6, 2., vW.y + d2.r * 1.4) * (1. - steep)); c = mix(c, snow, smoothstep(112., 126., vW.y + d2.r * 16.) * smoothstep(.55, .75, nn.y));
      vec3 dirt = mix(vec3(.50,.35,.21), vec3(.70,.54,.35), d2.r) * (.82 + .3 * d1.r); vec3 pv = texture2D(detail, vW.xz * .085).rgb; vec3 slab = mix(vec3(.55,.52,.47), vec3(.80,.74,.63), pv.r) * mix(.62, 1., pv.b); slab = mix(slab, g * .85, (1. - pv.b) * .35);
      float ed = (d1.r - .5) * .5; c = mix(c, dirt, smoothstep(.35, .62, mk.r + ed)); c = mix(c, slab, smoothstep(.35, .62, mk.g + ed));
      diffuseColor.rgb = c;`); };
  const group = new THREE.Group(), K = 60, chunks = [];
  const nrm = (i, j) => { const a = H[j * N + Math.max(0, i - 1)], b = H[j * N + Math.min(N - 1, i + 1)], c = H[Math.max(0, j - 1) * N + i], d = H[Math.min(N - 1, j + 1) * N + i], x = a - b, z = d - c, l = Math.hypot(x, 2 * CELL, z); return [x / l, 2 * CELL / l, z / l]; };
  const make = (ci, cj, st) => { const n = K / st + 1, P = [], NN = [], I = [], add = (i, j, dy) => { P.push(i * CELL - HALF, H[j * N + i] - dy, -(j * CELL - HALF)); NN.push(...nrm(i, j)); };
    for (let j = 0; j < n; j++) for (let i = 0; i < n; i++) add(ci + i * st, cj + j * st, 0);
    for (let j = 0; j < n - 1; j++) for (let i = 0; i < n - 1; i++) { const a = j * n + i, b = a + 1, c = a + n, d = c + 1; I.push(a, b, c, b, d, c); }
    const skirt = (f, flip) => { const o = P.length / 3; for (let k = 0; k < n; k++) { const [i, j] = f(k); add(ci + i * st, cj + j * st, 3 + st); } for (let k = 0; k < n - 1; k++) { const [i, j] = f(k), [q, r] = f(k + 1), a = j * n + i, b = r * n + q, c = o + k, d = c + 1; flip ? I.push(a, c, b, b, c, d) : I.push(a, b, c, b, d, c); } };
    skirt(k => [k, 0], true); skirt(k => [k, n - 1], false); skirt(k => [0, k], false); skirt(k => [n - 1, k], true);
    const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(NN, 3)); g.setIndex(I); g.computeBoundingSphere(); return g; };
  for (let cj = 0; cj + K < N; cj += K) for (let ci = 0; ci + K < N; ci += K) { const l = [1, 2, 5].map(s => { const m = new THREE.Mesh(make(ci, cj, s), mat); m.receiveShadow = s === 1; m.matrixAutoUpdate = false; group.add(m); return m; }); chunks.push({ l, x: (ci + K / 2) * CELL - HALF, z: -((cj + K / 2) * CELL - HALF) }); }
  scene.add(group);
  return { U, update(cam, q) { for (const c of chunks) { const d = Math.max(Math.abs(cam.x - c.x), Math.abs(cam.z - c.z)) - K * CELL / 2, k = d < 34 * q ? 0 : d < 130 * q ? 1 : 2; c.l.forEach((m, i) => { m.visible = i === k; }); } } };
}

export function buildGrass(T, atmo, scene, count) {
  const g = new THREE.InstancedBufferGeometry(), S = 52; g.setAttribute('position', new THREE.Float32BufferAttribute([-0.5, 0, 0, 0.5, 0, 0, -0.34, 0.5, 0, 0.34, 0.5, 0, 0, 1, 0], 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute([0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0], 3)); g.setIndex([0, 1, 2, 2, 1, 3, 2, 3, 4]);
  const R = rng(5), o = new Float32Array(count * 4); for (let i = 0; i < count; i++) o.set([R() * S, R() * S, R() * 6.283, R()], i * 4); g.setAttribute('off', new THREE.InstancedBufferAttribute(o, 4)); g.instanceCount = count;
  const m = new THREE.MeshLambertMaterial({ side: THREE.DoubleSide }), U = { ...T.U, focus: { value: new THREE.Vector3() }, push: { value: new THREE.Vector3() } };
  m.onBeforeCompile = s => { Object.assign(s.uniforms, U);
    s.vertexShader = s.vertexShader.replace('#include <common>', '#include <common>\nattribute vec4 off; uniform sampler2D heightTex; uniform vec3 focus, push; uniform float time; varying vec3 vC;' + GROUND).replace('#include <begin_vertex>', `
      vec2 b = mod(off.xy - focus.xz, ${S}.) - ${S / 2}. + focus.xz; vec2 uvw = toUv(b); vec4 mk = texture2D(maskTex, uvw); float hh = texture2D(heightTex, uvw).r; float dist = length(b - focus.xz);
      float big = step(.93, off.w); float k = smoothstep(.42 + off.w * .3, .8, mk.a) * (1. - smoothstep(${S * 0.34}, ${S * 0.49}, dist)); float ht = (.26 + .34 * fract(off.w * 7.3) + big * .3) * k; float wd = (.055 + .035 * fract(off.w * 13.)) * k * (1. + dist * .05);
      float ca = cos(off.z), sa = sin(off.z); vec3 transformed = vec3(position.x * wd * ca, position.y * ht, position.x * wd * sa);
      float w = sin(time * 1.7 + b.x * .22 + b.y * .17) * .5 + sin(time * 3.1 + b.x * .7) * .18; float gust = smoothstep(.45, .75, texture2D(detail, b * .012 - time * .035).r); float y2 = position.y * position.y * ht; transformed.x += (w * .28 + gust * .55 + sa * .3) * y2; transformed.z += (w * .16 + ca * .3) * y2;
      vec2 aw = b - push.xz; float pd = length(aw); transformed.xz += aw / max(pd, .1) * smoothstep(1.1, .2, pd) * position.y * .45 * step(abs(push.y - hh), 1.2); transformed += vec3(b.x, hh - .03, b.y);
      vC = grassCol(b, mk.b) * mix(.74, 1.32 + gust * .22, position.y); vC = mix(vC, vec3(1., .95, .8), big * step(.9, position.y) * step(.5, fract(off.w * 91.)) * .6);`).replace('#include <project_vertex>', 'vec4 mvPosition = modelViewMatrix * vec4(transformed, 1.); gl_Position = projectionMatrix * mvPosition;');
    s.fragmentShader = s.fragmentShader.replace('#include <common>', '#include <common>\nvarying vec3 vC;').replace('#include <map_fragment>', 'diffuseColor.rgb = vC;').replace('#include <normal_fragment_begin>', 'vec3 normal = normalize(vNormal); vec3 nonPerturbedNormal = normal;'); };
  const mesh = new THREE.Mesh(g, m); mesh.frustumCulled = false; mesh.receiveShadow = true; scene.add(mesh);
  return { mesh, update(f, p) { U.focus.value.copy(f); U.push.value.copy(p); } };
}

const WATER_FS = `
 uniform float time, glow; uniform vec3 deep, shal, foam, skyc, sunc, sdir, fogColor; uniform float fogDensity; uniform sampler2D detail; varying vec3 vW;
 vec3 shade(float depth, vec2 flow, float extra){ vec2 p = vW.xz; vec3 V = cameraPosition - vW; float dist = length(V); V /= dist;
  vec2 a = texture2D(detail, p * .045 + flow * time * .03).rg, b = texture2D(detail, p * .021 - flow.yx * time * .017 + .4).rg; vec2 n = (vec2(a.r, b.r) - .5); vec3 N = normalize(vec3(n.x * 1.1, 1., n.y * 1.1));
  float fr = pow(1. - max(dot(V, N), 0.), 4.); vec3 c = mix(shal, deep, 1. - exp(-depth * .34)); c = mix(c, skyc, clamp(fr * .8 + .06, 0., .85));
  float cau = smoothstep(.56, .62, a.r * .55 + b.r * .5); c += foam * cau * .16 * exp(-dist * .008); float sp = pow(max(dot(reflect(-V, N), sdir), 0.), 90.); c += sunc * step(.35, sp) * .65;
  float edge = smoothstep(.95, 0., depth + (a.r - .5) * .9 + sin(time * 1.1 + depth * 5.) * .18); c = mix(c, foam, clamp(edge * .85 + extra, 0., 1.)); return c; }`;
export function buildWater(W, T, atmo, scene) {
  const U = { time: atmo.u.time, glow: atmo.u.glow, deep: { value: C('#0c6ea3').convertLinearToSRGB() }, shal: { value: C('#4fd0c4').convertLinearToSRGB() }, foam: { value: C('#ffffff') }, skyc: { value: new THREE.Color() }, sunc: { value: new THREE.Color() }, sdir: { value: new THREE.Vector3() }, fogColor: { value: new THREE.Color() }, fogDensity: { value: 0 }, detail: T.U.detail, heightTex: T.U.heightTex, tint: { value: 1 } };
  const sea = new THREE.Mesh(new THREE.PlaneGeometry(2600, 2600).rotateX(-Math.PI / 2), new THREE.ShaderMaterial({ uniforms: U, vertexShader: 'varying vec3 vW; void main(){ vW = (modelMatrix * vec4(position, 1.)).xyz; gl_Position = projectionMatrix * viewMatrix * vec4(vW, 1.); }', fragmentShader: WATER_FS + `
    uniform sampler2D heightTex; uniform float tint; void main(){ vec2 uv = (vec2(vW.x, -vW.z) + ${HALF}.) / ${(SIZE + CELL).toFixed(1)}; float inside = step(0., uv.x) * step(uv.x, 1.) * step(0., uv.y) * step(uv.y, 1.); float h = mix(-9., texture2D(heightTex, uv).r, inside); vec3 c = shade(max(-h, 0.), vec2(.6, .3), 0.) * tint;
    float d = length(cameraPosition - vW); c = mix(c, fogColor, (1. - exp(-pow(d * fogDensity, 1.35))) * .95); gl_FragColor = vec4(c, 1.); }` })); sea.renderOrder = 1; scene.add(sea);
  // River ribbon follows its bed down from the mountains; steep stretches turn to white water
  const P = [], F = [], I = [], S = W.river.s; S.forEach((p, i) => { const y = W.river.yaw(i, 3), w = 9, st = i > 3 && i < S.length - 4 ? (S[i - 3][2] - S[i + 3][2]) / 6 : 0; for (const e of [-1, 0, 1]) { P.push(p[0] + Math.cos(y) * w * e, p[2] - 0.25, -(p[1] - Math.sin(y) * w * e)); F.push(i, e, st); } if (i) { const a = i * 3; for (const k of [0, 1]) I.push(a - 3 + k, a - 2 + k, a + k, a - 2 + k, a + 1 + k, a + k); } });
  const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); g.setAttribute('fl', new THREE.Float32BufferAttribute(F, 3)); g.setIndex(I);
  const river = new THREE.Mesh(g, new THREE.ShaderMaterial({ side: THREE.DoubleSide, uniforms: U, vertexShader: 'attribute vec3 fl; varying vec3 vW, vF; void main(){ vF = fl; vW = (modelMatrix * vec4(position, 1.)).xyz; gl_Position = projectionMatrix * viewMatrix * vec4(vW, 1.); }', fragmentShader: WATER_FS + `
    varying vec3 vF; uniform sampler2D heightTex; uniform float tint; void main(){ vec2 uv = (vec2(vW.x, -vW.z) + ${HALF}.) / ${(SIZE + CELL).toFixed(1)}; float h = texture2D(heightTex, uv).r; float s = texture2D(detail, vec2(vF.y * .5, vF.x * .035 - time * .22)).r; float s2 = texture2D(detail, vec2(vF.y * 1.3 + .3, vF.x * .02 - time * .3)).r;
    float ww = smoothstep(.16, .42, vF.z) * smoothstep(.42, .55, s * .6 + s2 * .45); vec3 c = shade(max(vW.y - h, 0.), vec2(.2, 1.4), max(ww, smoothstep(.62, .68, s) * .4)) * tint; float d = length(cameraPosition - vW); c = mix(c, fogColor, (1. - exp(-pow(d * fogDensity, 1.35))) * .93); gl_FragColor = vec4(c, 1.); }` })); scene.add(river);
  return { sea, U, sync() { const s = atmo.cur, q = (u, h) => u.value.set(h).convertLinearToSRGB(); q(U.skyc, s.mid); q(U.sunc, s.sun); q(U.fogColor, s.fog); U.fogDensity.value = s.dens; U.sdir.value.copy(atmo.dir); U.tint.value = { night: 0.42, dusk: 0.72, rain: 0.8 }[atmo.name] || 1; } };
}

// ---------- Trees and plants ----------
function leafTexture(seed, tones, round) { return canvasTex(256, 256, (g, w) => { const R = rng(seed); g.clearRect(0, 0, w, w); for (let i = 0; i < 230; i++) { const a = R() * 6.283, r = Math.sqrt(R()) * w * 0.43, x = w / 2 + Math.cos(a) * r, y = w / 2 + Math.sin(a) * r, s = 10 + R() * 11; g.save(); g.translate(x, y); g.rotate(R() * 6.28); g.fillStyle = tones[Math.min(tones.length - 1, (R() * tones.length) | 0)]; g.beginPath(); g.ellipse(0, 0, s, s * (round ? 0.72 : 0.42), 0, 0, 6.3); g.fill(); g.restore(); } g.globalCompositeOperation = 'destination-over'; }, { srgb: true }); }
function treeGeo(kind, seed) {
  const R = rng(seed), P = [], NN = [], UV = [], CO = [], I = []; // uv.x > 1.5 marks bark
  const tube = (a, b, r0, r1, n = 6) => { const d = new THREE.Vector3().subVectors(b, a).normalize(), u = new THREE.Vector3(1, 0, 0.3).cross(d).normalize(), v = d.clone().cross(u), o = P.length / 3; for (const [c, r] of [[a, r0], [b, r1]]) for (let i = 0; i < n; i++) { const t = i / n * 6.283, q = u.clone().multiplyScalar(Math.cos(t)).addScaledVector(v, Math.sin(t)); P.push(c.x + q.x * r, c.y + q.y * r, c.z + q.z * r); NN.push(q.x, q.y, q.z); UV.push(2, 0); CO.push(0, 0, 0); } for (let i = 0; i < n; i++) { const j = (i + 1) % n; I.push(o + i, o + n + i, o + j, o + j, o + n + i, o + n + j); } };
  const leaf = (c, s, out, sh) => { const o = P.length / 3, e = new THREE.Euler(R() * 6.3, R() * 6.3, R() * 6.3), a = new THREE.Vector3(s, 0, 0).applyEuler(e), b = new THREE.Vector3(0, s, 0).applyEuler(e); for (const [x, y] of [[-1, -1], [1, -1], [1, 1], [-1, 1]]) { P.push(c.x + a.x * x + b.x * y, c.y + a.y * x + b.y * y, c.z + a.z * x + b.z * y); NN.push(out.x, out.y, out.z); UV.push((x + 1) / 2, (y + 1) / 2); CO.push(sh, sh, sh); } I.push(o, o + 1, o + 2, o, o + 2, o + 3); };
  const v = (x, y, z) => new THREE.Vector3(x, y, z);
  if (kind === 'pine' || kind === 'cypress') { const slim = kind === 'cypress', h = slim ? 9 : 10; tube(v(0, -1, 0), v(0, h * 0.8, 0), 0.26, 0.06, 5); const L = slim ? 11 : 9; for (let k = 0; k < L; k++) { const t = k / (L - 1), y = (slim ? 0.8 : 1.9) + t * (h - 2), r = slim ? 0.85 * Math.sin(0.4 + t * 2.5) + 0.12 : 2.7 * (1 - t) + 0.25, n = slim ? 5 : Math.max(4, Math.round(9 * (1 - t) + 3)); for (let i = 0; i < n; i++) { const a = i / n * 6.283 + k, q = r * (0.5 + 0.35 * R()), c = v(Math.cos(a) * q, y + (R() - 0.5) * 0.6 - (slim ? 0 : q * 0.25), Math.sin(a) * q); leaf(c, slim ? 0.8 : 0.72 + r * 0.24, v(Math.cos(a), 0.55, Math.sin(a)).normalize(), 0.62 + t * 0.4 + R() * 0.12); } } }
  else { const h = 3.6 + R(), tips = []; tube(v(0, -1, 0), v(0.2, h * 0.6, 0.1), 0.42, 0.27); for (let i = 0; i < 4; i++) { const a = i / 4 * 6.283 + R(), e = v(Math.cos(a) * 1.9, h + R() * 1.4, Math.sin(a) * 1.9); tube(v(0.2, h * 0.55, 0.1), e, 0.22, 0.08, 5); tips.push([e, 1.6 + R() * 0.5]); } tips.push([v(0, h + 2.1, 0), 2.0]);
    const C0 = v(0, h + 0.7, 0); for (const [c, r] of tips) for (let i = 0; i < 26; i++) { const d = v(R() - 0.5, R() - 0.42, R() - 0.5).normalize(), q = c.clone().addScaledVector(d, r * (0.72 + 0.3 * R())); leaf(q, 0.62 + R() * 0.3, q.clone().sub(C0).normalize().lerp(d, 0.35).normalize(), 0.58 + 0.42 * Math.min(1, Math.max(0, (q.y - h + 0.6) / 3.4)) + R() * 0.1); } }
  const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(NN, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(UV, 2)); g.setAttribute('color', new THREE.Float32BufferAttribute(CO, 3)); g.setIndex(I); return g;
}
function foliageMat(tex, atmo, bark, sway = 1) { const m = new THREE.MeshLambertMaterial({ map: tex, alphaTest: 0.45, side: THREE.DoubleSide, vertexColors: true }); m.onBeforeCompile = s => { s.uniforms.time = atmo.u.time; s.uniforms.bark = { value: C(bark) };
    s.vertexShader = s.vertexShader.replace('#include <common>', '#include <common>\nuniform float time; varying float vB;').replace('#include <begin_vertex>', `#include <begin_vertex>
      vB = step(1.5, uv.x); vec3 wp = (instanceMatrix * vec4(position, 1.)).xyz; float sw = (1. - vB) * ${sway.toFixed(2)}; transformed += vec3(sin(time * 1.6 + wp.x * .5 + wp.y) * .07, sin(time * 2.3 + wp.z * .8) * .05, cos(time * 1.4 + wp.z * .5 + wp.y) * .06) * sw + vec3(sin(time * .8 + instanceMatrix[3].x) * .012 * position.y * position.y * .3, 0., 0.);`);
    s.fragmentShader = s.fragmentShader.replace('#include <common>', '#include <common>\nvarying float vB; uniform vec3 bark;').replace('#include <map_fragment>', 'if (vB > .5) diffuseColor = vec4(bark, 1.); else diffuseColor *= texture2D(map, vMapUv);').replace('#include <color_fragment>', 'if (vB < .5) diffuseColor.rgb *= vColor;').replace('#include <normal_fragment_begin>', 'vec3 normal = normalize(vNormal); vec3 nonPerturbedNormal = normal;'); }; return m; }

export function buildFoliage(W, atmo, scene, quality) {
  const { terrain, M } = W, R = rng(99), at = (x, z, c) => M[(Math.round((z + HALF) / CELL) * N + Math.round((x + HALF) / CELL)) * 4 + c], T = { oak: [], pine: [], bloom: [], cypress: [], bush: [], flower: [] };
  const near = (x, z, a, b, r) => Math.hypot(x - a, z - b) < r, blocked = (x, z, r) => W.boxes.some(b => Math.hypot(b.cx - x, b.cz - z) < b.r + r);
  const ok = (x, z, clear) => { for (let a = 0; a < 6.28; a += 1.05) if (at(x + Math.cos(a) * clear, z + Math.sin(a) * clear, 3) < 90) return false; return at(x, z, 3) > 150; };
  for (let k = 0; k < 9000 && T.oak.length + T.pine.length + T.bloom.length + T.cypress.length < 640 * quality; k++) { const x = (R() - 0.5) * (SIZE - 50), z = (R() - 0.5) * (SIZE - 50), d = fbm(x / 58 + 3, z / 58, 3); if (d < 0.47 || !ok(x, z, 4.2) || blocked(x, z, 4)) continue; const y = terrain.height(x, z), all = [T.oak, T.pine, T.bloom, T.cypress]; if (all.some(a => a.some(t => Math.hypot(t[0] - x, t[2] - z) < 5))) continue;
    const conv = near(x, z, -210, 190, 90), t = conv ? 'cypress' : near(x, z, -10, 62, 100) || near(x, z, 70, -120, 70) ? (R() < 0.62 ? 'bloom' : 'oak') : y > 58 || R() < 0.12 ? 'pine' : 'oak'; T[t].push([x, y - 0.1, z, 0.8 + R() * 0.75, R() * 6.28, 0.88 + R() * 0.24]); W.solid(x, z, y - 1, y + 3, 0.36, 0.36); }
  for (let k = 0; k < 5000 && T.bush.length < 420 * quality; k++) { const x = (R() - 0.5) * (SIZE - 60), z = (R() - 0.5) * (SIZE - 60); if (fbm(x / 20, z / 20 + 9, 2) < 0.5 || !ok(x, z, 1.8)) continue; T.bush.push([x, terrain.height(x, z) + 0.25, z, 0.55 + R() * 0.7, R() * 6.28, 0.85 + R() * 0.3]); }
  for (let k = 0; k < 9000 && T.flower.length < 1500 * quality; k++) { const x = (R() - 0.5) * (SIZE - 60), z = (R() - 0.5) * (SIZE - 60); if (fbm(x / 17 + 50, z / 17, 2) < 0.6 || at(x, z, 3) < 170) continue; T.flower.push([x, terrain.height(x, z), z, 0.8 + R() * 0.6, R() * 6.28, R()]); }
  const geos = { oak: treeGeo('oak', 7), bloom: treeGeo('oak', 21), pine: treeGeo('pine', 3), cypress: treeGeo('cypress', 5) };
  { const Rb = rng(4), P = [], NN = [], UV = [], CO = [], I = []; for (let i = 0; i < 20; i++) { const d = new THREE.Vector3(Rb() - 0.5, Rb() * 0.7, Rb() - 0.5).normalize(), c = d.clone().multiplyScalar(0.7), e = new THREE.Euler(Rb() * 6, Rb() * 6, Rb() * 6), a = new THREE.Vector3(0.62, 0, 0).applyEuler(e), b = new THREE.Vector3(0, 0.62, 0).applyEuler(e), o = P.length / 3; for (const [x, y] of [[-1, -1], [1, -1], [1, 1], [-1, 1]]) { P.push(c.x + a.x * x + b.x * y, c.y + a.y * x + b.y * y, c.z + a.z * x + b.z * y); NN.push(d.x, d.y, d.z); UV.push((x + 1) / 2, (y + 1) / 2); const s = 0.65 + d.y * 0.4; CO.push(s, s, s); } I.push(o, o + 1, o + 2, o, o + 2, o + 3); } const g = new THREE.BufferGeometry(); [['position', P, 3], ['normal', NN, 3], ['uv', UV, 2], ['color', CO, 3]].forEach(([n, a, k]) => g.setAttribute(n, new THREE.Float32BufferAttribute(a, k))); g.setIndex(I); geos.bush = g; }
  { const g = new THREE.BufferGeometry(), P = [], UV = [], I = [], NN = [], CO = []; for (let i = 0; i < 2; i++) { const a = i * 1.57, c = Math.cos(a) * 0.36, s = Math.sin(a) * 0.36, o = i * 4; P.push(-c, 0, -s, c, 0, s, c, 0.72, s, -c, 0.72, -s); UV.push(0, 0, 1, 0, 1, 1, 0, 1); for (let k = 0; k < 4; k++) { NN.push(0, 1, 0); CO.push(1, 1, 1); } I.push(o, o + 1, o + 2, o, o + 2, o + 3); } [['position', P, 3], ['normal', NN, 3], ['uv', UV, 2], ['color', CO, 3]].forEach(([n, q, k]) => g.setAttribute(n, new THREE.Float32BufferAttribute(q, k))); g.setIndex(I); geos.flower = g; }
  const flowerTex = canvasTex(128, 128, (g, w) => { const r = rng(8); g.clearRect(0, 0, w, w); for (let i = 0; i < 9; i++) { const x = 14 + r() * 100, y = 16 + r() * 50; g.strokeStyle = '#5a8a35'; g.lineWidth = 3; g.beginPath(); g.moveTo(64 + (x - 64) * 0.4, 128); g.quadraticCurveTo(x, 90, x, y); g.stroke(); g.fillStyle = '#ffffff'; for (let k = 0; k < 5; k++) { const a = k * 1.257; g.beginPath(); g.ellipse(x + Math.cos(a) * 7, y + Math.sin(a) * 7, 6.5, 4.5, a, 0, 7); g.fill(); } g.fillStyle = '#ffd23e'; g.beginPath(); g.arc(x, y, 4, 0, 7); g.fill(); } }, { srgb: true });
  const mats = { oak: foliageMat(leafTexture(1, ['#4f8f2c', '#6bab35', '#8cc544', '#a8d650'], true), atmo, '#6b4a34'), bloom: foliageMat(leafTexture(2, ['#f08fb0', '#f7aec6', '#fbc9d8', '#fff0f3'], true), atmo, '#57403a'), pine: foliageMat(leafTexture(3, ['#1f5a40', '#2d7350', '#46895a'], false), atmo, '#5a4334', 0.5), cypress: foliageMat(leafTexture(4, ['#2b5a34', '#3b7040', '#55874a'], false), atmo, '#5a4334', 0.4), bush: foliageMat(leafTexture(6, ['#4c8a30', '#69a838', '#8abd48'], true), atmo, '#553'), flower: foliageMat(flowerTex, atmo, '#5a8a35') };
  const G = 134, tint = ['#ffffff', '#ffc2d6', '#c9b4ff', '#ffb27a', '#ff8f8f'].map(C), m4 = new THREE.Matrix4(), q = new THREE.Quaternion(), up = new THREE.Vector3(0, 1, 0), col = new THREE.Color(), small = [];
  for (const [k, list] of Object.entries(T)) { const cells = new Map(); for (const t of list) { const id = Math.floor((t[0] + HALF) / G) * 100 + Math.floor((t[2] + HALF) / G); (cells.get(id) || cells.set(id, []).get(id)).push(t); }
    for (const c of cells.values()) { const im = new THREE.InstancedMesh(geos[k], mats[k], c.length); c.forEach((t, i) => { q.setFromAxisAngle(up, t[4]); im.setMatrixAt(i, m4.compose(new THREE.Vector3(t[0], t[1], -t[2]), q, new THREE.Vector3(t[3], t[3] * (0.92 + (t[5] - 0.88) * 0.5), t[3]))); if (k === 'flower') im.setColorAt(i, tint[Math.floor(t[5] * 5) % 5]); else im.setColorAt(i, col.setScalar(t[5])); }); im.castShadow = k !== 'flower' && k !== 'bush'; im.receiveShadow = k === 'bush'; im.computeBoundingSphere(); scene.add(im); if (k === 'flower' || k === 'bush') small.push(im); } }
  W.arena.index();
  return { counts: Object.fromEntries(Object.entries(T).map(([k, v]) => [k, v.length])), update(cam) { for (const m of small) m.visible = m.boundingSphere.center.distanceTo(cam) - m.boundingSphere.radius < 70; } };
}
export { canvasTex };
