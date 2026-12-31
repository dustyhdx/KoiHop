// Baked, tileable surface textures and the shared "end of lighting" shader block.
// Everything is generated once at load: no octaves are computed per pixel at runtime.
import * as THREE from 'three';
import { rng } from './world.js';
const S = 256;
function lattice(n, R) { const L = Float32Array.from({ length: n * n }, R); return (x, y) => { const u = x / S * n, v = y / S * n, i = Math.floor(u), j = Math.floor(v), f = u - i, g = v - j, a = f * f * (3 - 2 * f), b = g * g * (3 - 2 * g), q = (p, r) => L[((p % n) + n) % n + (((r % n) + n) % n) * n]; return (q(i, j) * (1 - a) + q(i + 1, j) * a) * (1 - b) + (q(i, j + 1) * (1 - a) + q(i + 1, j + 1) * a) * b; }; }
function cells(n, R) { const P = []; for (let j = 0; j < n; j++) for (let i = 0; i < n; i++) P.push([(i + R()) / n * S, (j + R()) / n * S]); return (x, y) => { let a = 1e9, b = 1e9; const ci = Math.floor(x / S * n), cj = Math.floor(y / S * n); for (let dj = -1; dj < 2; dj++) for (let di = -1; di < 2; di++) { const i = ci + di, j = cj + dj, p = P[((i % n) + n) % n + (((j % n) + n) % n) * n]; const d = Math.hypot(p[0] + (Math.floor(i / n)) * S - x, p[1] + (Math.floor(j / n)) * S - y); if (d < a) { b = a; a = d; } else if (d < b) b = d; } return [a / S * n, (b - a) / S * n]; }; }
// rg = tangent normal, b = roughness, a = cavity (small-scale AO)
function pack(height, rough, strength) {
  const h = new Float32Array(S * S), d = new Uint8Array(S * S * 4); for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) h[y * S + x] = height(x, y); const at = (x, y) => h[((y + S) % S) * S + ((x + S) % S)];
  for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) { const i = (y * S + x) * 4, dx = (at(x - 1, y) - at(x + 1, y)) * strength, dy = (at(x, y - 1) - at(x, y + 1)) * strength, l = Math.hypot(dx, dy, 1), c = at(x, y), avg = (at(x - 4, y) + at(x + 4, y) + at(x, y - 4) + at(x, y + 4)) / 4; d[i] = 127.5 + dx / l * 127; d[i + 1] = 127.5 + dy / l * 127; d[i + 2] = Math.min(255, Math.max(0, rough(c, x, y) * 255)); d[i + 3] = Math.min(255, Math.max(0, (1 - Math.max(0, avg - c) * 3.2) * 255)); }
  const t = new THREE.DataTexture(d, S, S); t.wrapS = t.wrapT = THREE.RepeatWrapping; t.magFilter = THREE.LinearFilter; t.minFilter = THREE.LinearMipmapLinearFilter; t.generateMipmaps = true; t.anisotropy = 2; t.needsUpdate = true; return t;
}
export function bakeSurfaces() {
  const R = rng(31), a = lattice(6, R), b = lattice(13, R), c = lattice(29, R), f = lattice(64, R), pb = cells(17, R), ck = cells(6, R), bk = lattice(22, R);
  const ground = pack((x, y) => { const p = pb(x, y); return a(x, y) * 0.35 + b(x, y) * 0.25 + f(x, y) * 0.12 + Math.max(0, 0.42 - p[0]) * 0.75; }, h => 0.96 - Math.max(0, h - 0.5) * 0.7, 2.6);
  const rock = pack((x, y) => { const k = ck(x + b(x, y) * 14, y * 1.0 + c(x, y) * 8); const ridge = 1 - Math.abs(2 * b(x, y * 2 % S) - 1); return Math.min(1, k[1] * 3.2) * 0.26 + ridge * 0.34 + c(x, y) * 0.2 + f(x, y) * 0.1; }, h => 0.62 + 0.36 * (1 - h), 3.0);
  const bark = pack((x, y) => { const g = bk(x + a(x, y) * 26, y * 0.18); return Math.pow(1 - Math.abs(2 * g - 1), 1.6) * 0.7 + f(x, y * 0.5) * 0.16; }, h => 0.98 - h * 0.18, 3.2);
  const weave = pack((x, y) => 0.5 + 0.22 * Math.sin(x / S * Math.PI * 64) * Math.sin(y / S * Math.PI * 64) + f(x, y) * 0.1, () => 0.95, 1.2);
  return { ground, rock, bark, weave };
}
export const SKY_UV = 'vec2 skyUv(vec3 q){ return vec2(atan(q.x, q.z) / 6.28318, asin(clamp(q.y, -1., 1.)) / 3.14159 + .5); }';
// Uniforms every hand-written surface shares
export const SURF_PARS = `
 uniform sampler2D envSky; uniform vec3 sunDir, sunCol; uniform float wet; float sRough = .9, sAO = 1., sThick = 0.; ${SKY_UV}`;
// Replaces <aomap_fragment>: occlusion, a soft toon highlight, sky reflection by roughness, and backlit leaves
export const SURF_END = `
 reflectedLight.indirectDiffuse *= sAO; reflectedLight.directDiffuse *= mix(1., sAO, .3);
 { vec3 sV = normalize(vViewPosition), sL = normalize((viewMatrix * vec4(sunDir, 0.)).xyz);
 #ifdef SURF_GLOSS
  float g = 1. - clamp(sRough, .05, 1.); g *= g; float nh = max(dot(normal, normalize(sV + sL)), 0.); float sp = smoothstep(.3, .62, pow(nh, mix(8., 110., g)));
  totalEmissiveRadiance += gSun * sp * g * .32; float fr = pow(1. - max(dot(normal, sV), 0.), 4.); vec3 rw = inverseTransformDirection(reflect(-sV, normal), viewMatrix); rw.y = abs(rw.y); vec3 en = min(textureLod(envSky, skyUv(rw), 2. + sRough * 5.).rgb, 1.4); totalEmissiveRadiance += en * en * g * (.05 + .55 * fr) * sAO;
 #endif
  float bk = pow(max(dot(-sV, sL), 0.), 3.); totalEmissiveRadiance += diffuseColor.rgb * gSun * sThick * (.10 + .95 * bk); }`;
