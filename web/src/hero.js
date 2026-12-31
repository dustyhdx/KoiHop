// Loads a heroine and animates her. All motion is procedural: poses are blended per bone, driven by the physics state.
import * as THREE from 'three';
import { GLTFLoader } from '../vendor/GLTFLoader.js';
import { VRMLoaderPlugin, VRMUtils } from '../vendor/three-vrm.module.min.js';
import { Build, KIND, PAL } from './scenery.js';
import { hSpeed, clamp, clamp01, K } from './physics.js';
import { fetchPack } from './audio.js';
import { PROFILES, modifiers } from './profiles.js';
// Characters write 0 into alpha so SSAO and motion blur leave faces and bodies alone
const mask = m => { if (m.transparent) return; const f = m.onBeforeCompile; m.onBeforeCompile = function (s, r) { f?.call(this, s, r); const i = s.fragmentShader.lastIndexOf('}'); s.fragmentShader = s.fragmentShader.slice(0, i) + ' gl_FragColor.a = 0.;\n' + s.fragmentShader.slice(i); }; };
const { sin, cos, abs, max, min, PI, exp } = Math;
const smooth = (a, b, x) => { const t = clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); };
const soft = x => (x + Math.sqrt(x * x + 0.05)) / 2; // max(0, x) without the corner
// Critically damped step, solved exactly, so motion is the same at 30, 60 or 120 fps
const ease = (o, k, to, w, dt) => { const d = o[k] - to, v = o['_' + k] || 0, e = exp(-w * dt), t = (v + w * d) * dt; o['_' + k] = (v - w * t) * e; o[k] = to + (d + t) * e; };
// How quickly she blends INTO each state (higher is snappier)
const mix = (a, b, t) => a + (b - a) * t;
// Sprinter arms in the air, in radians: how far the back and front upper arm swing, and how far the back elbow stays out (clear of Solana's veil and Vexa's coat)
export const AIR = { solana: { back: -1.2, front: 0.85, out: 0.98 }, kora: { back: -1.55, front: 0.85, out: 0.42 }, vexa: { back: -1.5, front: 0.8, out: 0.44 }, lumi: { back: -1.6, front: 0.95, out: 0.34 } };
// Step rate: rises gently with speed and never passes top. Extra speed goes into longer strides and a short float between steps.
export const GAIT = { slow: 1.3, rise: 2.0, over: 7, top: 3.5, reach: 1.0, wallReach: 1.15 }; // steps per second = slow + rise * (1 - e^(-speed / over)), times her own tempo
// Relaxed standing arms in radians: how far the arms hang from the body, elbow bend, and how far they hang forward. Fitted to hips and clothes.
export const IDLE = { solana: { out: 0.4, bend: 0.8, fwd: -0.12 }, kora: { out: 0.15, bend: 0.24, fwd: 0.02 }, vexa: { out: 0.17, bend: 0.26, fwd: 0.02 }, lumi: { out: 0.13, bend: 0.26, fwd: 0.02 } };
export const BLEND = { idle: 11, run: 20, air: 24, slide: 17, wall: 19, kick: 20, pole: 16 };
const BONES = ['hips', 'spine', 'chest', 'upperChest', 'neck', 'head', 'leftShoulder', 'rightShoulder', 'leftUpperArm', 'rightUpperArm', 'leftLowerArm', 'rightLowerArm', 'leftHand', 'rightHand', 'leftUpperLeg', 'rightUpperLeg', 'leftLowerLeg', 'rightLowerLeg', 'leftFoot', 'rightFoot'];
const FINGERS = []; for (const s of ['left', 'right']) for (const f of ['Index', 'Middle', 'Ring', 'Little']) for (const j of ['Proximal', 'Intermediate', 'Distal']) FINGERS.push([s, f, j]);
export const EXPR = { neutral: {}, smile: { happy: 0.45, relaxed: 0.25 }, smirk: { relaxed: 0.55, happy: 0.12 }, annoyed: { angry: 0.6 }, blush: { happy: 0.3, relaxed: 0.35 }, surprised: { surprised: 0.75 }, soft: { relaxed: 0.75 }, spacey: { relaxed: 0.25, surprised: 0.12 }, sad: { sad: 0.6 } };

// iPhones decode textures reliably through <img>; the bitmap path also needs blob fetches the hosted page blocks
const loader = new GLTFLoader(); loader.register(p => new VRMLoaderPlugin(p));
let veilData; const cache = new Map();
export async function loadHero(id, atmo, onProgress) {
  if (cache.has(id)) return cache.get(id);
  const keep = self.createImageBitmap; self.createImageBitmap = undefined; let g;
  try { g = await loader.parseAsync(await fetchPack(`./assets/${id}.glb.json`, onProgress || (() => { }), { solana: 3.49e6, kora: 2.66e6, vexa: 3.91e6, lumi: 2.79e6 }[id]), './assets/'); } finally { self.createImageBitmap = keep; }
  if (id === 'solana' && !veilData) veilData = await (await fetch('./assets/veil.json')).json();
  const h = new Hero(id, g.userData.vrm, atmo); cache.set(id, h);
  for (const [k, v] of cache) if (cache.size > 2 && k !== id) { v.dispose(); cache.delete(k); break; } // two at most: iPhone Safari reloads tabs that use too much memory
  return h;
}

export class Hero {
  constructor(id, vrm, atmo) {
    this.id = id; this.vrm = vrm; this.p = PROFILES[id]; this.turn = modifiers(this.p).turnRate; this.root = new THREE.Group(); this.squash = new THREE.Group(); this.root.add(this.squash); this.squash.add(vrm.scene);
    const h = vrm.humanoid; this.b = {}; this.pose = {}; for (const n of BONES) { const o = h.getNormalizedBoneNode(n); if (o) { this.b[n] = o; this.pose[n] = [0, 0, 0]; } } this.fingers = FINGERS.map(([s, f, j]) => [h.getNormalizedBoneNode(s + f + j), s]).filter(q => q[0]);
    this.hipY = this.b.hips.position.y; this.eyeY = 0; vrm.scene.updateMatrixWorld(true); this.headRaw = h.getRawBoneNode('head'); this.eyeY = this.headRaw.getWorldPosition(new THREE.Vector3()).y + 0.06;
    vrm.scene.traverse(o => { if (o.isMesh) { o.frustumCulled = false; o.castShadow = true; o.receiveShadow = false; for (const m of [].concat(o.material)) if (m.isMToonMaterial) { if (m.outlineWidthFactor) m.outlineWidthFactor = min(m.outlineWidthFactor, 0.0016); m.giEqualizationFactor = 0.85; m.parametricRimColorFactor?.set('#ffe9d0').multiplyScalar(0.22); m.parametricRimFresnelPowerFactor = 3.2; m.parametricRimLiftFactor = 0.04; const nm = m.name || ''; if (/SKIN|FACE/i.test(nm) && !/Mouth|Brow|Eye/i.test(nm)) { m.shadeColorFactor?.setRGB(0.98, 0.70, 0.62); m.shadingToonyFactor = 0.72; m.shadingShiftFactor = -0.08; } else if (/CLOTH|Kora_|Solana_/i.test(nm) && Hero.weave) { m.normalMap = Hero.weave; m.normalScale?.set(0.22, 0.22); m.normalMap.needsUpdate = true; } mask(m); } } });
    this.accessories(atmo);
    const sb = vrm.springBoneManager; this.springs = []; vrm.scene.traverse(o => { if (o.isMesh) for (const m of [].concat(o.material)) if (!m.isMToonMaterial) mask(m); }); if (sb) for (const j of sb.joints) { j.center = vrm.scene; const g = j.settings.gravityDir.clone().multiplyScalar(j.settings.gravityPower); this.springs.push([j, g, /skirt/i.test(j.bone.name) ? 0.22 : /bust/i.test(j.bone.name) ? 0.1 : id === 'solana' ? 0.12 : 1]); j.settings.dragForce = max(j.settings.dragForce, 0.4); if (id === 'solana' && /hair/i.test(j.bone.name)) { j.settings.stiffness = max(j.settings.stiffness, 3.5); j.settings.dragForce = 0.8; } }
    this.look = new THREE.Object3D(); vrm.lookAt && (vrm.lookAt.target = this.look); this.phase = 0; this.yaw = 0; this.lean = 0; this.t = Math.random() * 9; this.blinkT = 2; this.expr = {}; this.mouth = 0; this.landT = 9; this.poleT = this.kickT = this.dip = this.dipIn = this.legLead = this.airC = this.airX = this.airP = this.airS = this.airT = this.v = this.crouch = this.wallShift = this.wallGap = this.stretch = this.hand = this.pitch = this.roll = 0; this.lead = this.legLead = this.wallAt = this.wallTo = 1; this.state = 'idle'; this.w = { idle: 1, run: 0, air: 0, slide: 0, wall: 0, kick: 0, pole: 0 }; this.mix = new Float32Array(BONES.length * 4); this.sum = { hipDY: 0, hipDZ: 0, curl: 0, pitch: 0, roll: 0 }; this.te = new THREE.Euler(); this.tq = new THREE.Quaternion(); this.airF = 0.1; this.airK = 0; this.gait = 0; this.tempo = 1; this.vj = null; for (const k of ['airC', 'airF']) this['_' + k] = 0; this.jumpMul = modifiers(this.p).jump; this.gravMul = modifiers(this.p).gravity; this.top = clamp01((this.p.upperTorsoMass - 0.6) / 1.4); this.low = clamp01((this.p.glutealMass - 0.6) / 1.4); this.leg = this.b.leftLowerLeg.position.length() + this.b.leftFoot.position.length(); this.tempo = clamp(Math.sqrt(0.83 / this.leg) * (1.05 - 0.05 * this.top - 0.06 * this.low), 0.9, 1.07); /* long legs and heavy bodies step slower */ this.gesture = null; this.vel = new THREE.Vector3(); this.wq = new THREE.Quaternion(); this.mode = 'move'; this.warm = 6;
  }
  // Extras that Unity adds outside the VRM: Solana's veil and cross; Kora's horns, ears, bell and tail
  accessories(atmo) {
    const h = this.vrm.humanoid, attach = (bone, mesh) => { const b = h.getRawBoneNode(bone); mesh.applyMatrix4(b.matrixWorld.clone().invert()); b.add(mesh); mesh.frustumCulled = false; return mesh; };
    const mat = (c, d) => new THREE.MeshLambertMaterial({ color: c, side: d ? THREE.DoubleSide : THREE.FrontSide }), dark = new THREE.MeshLambertMaterial({ vertexColors: true });
    if (this.id === 'solana') { for (const k of ['black', 'white']) for (const g of veilData[k]) { const G = new THREE.BufferGeometry(); G.setAttribute('position', new THREE.Float32BufferAttribute(g.p, 3)); G.setAttribute('normal', new THREE.Float32BufferAttribute(g.n, 3)); G.setIndex(g.i); const m = attach('head', new THREE.Mesh(G, mat(k === 'black' ? '#262833' : '#eef0f6', true))); m.castShadow = true; if (k === 'black') { this.veil = this.veil || []; this.veil.push(m); m.material.onBeforeCompile = s => { s.uniforms.sway = this.sway = this.sway || { value: new THREE.Vector3() }; s.vertexShader = s.vertexShader.replace('#include <common>', '#include <common>\nuniform vec3 sway;').replace('#include <begin_vertex>', '#include <begin_vertex>\nfloat vk = smoothstep(0., -.42, position.y); transformed += sway * vk * vk;'); }; } }
      const g = new THREE.Group(), gold = mat('#e6b84a'); g.add(new THREE.Mesh(new THREE.BoxGeometry(0.012, 0.062, 0.008), gold), new THREE.Mesh(new THREE.BoxGeometry(0.04, 0.012, 0.008), gold)); g.children[1].position.y = 0.012; g.position.set(0, 1.345, 0.118); g.updateMatrixWorld(true); attach('upperChest', g); }
    if (this.id === 'kora') { const b = new Build(), M = (f, c = '#fff') => { const q = new Build(); f(q); const m = q.mesh(dark); const P = m.geometry.attributes.position, N = m.geometry.attributes.normal; for (let i = 0; i < P.count; i++) { P.setZ(i, -P.getZ(i)); N.setZ(i, -N.getZ(i)); } const I = m.geometry.index; for (let i = 0; i < I.count; i += 3) { const t = I.getX(i); I.setX(i, I.getX(i + 1)); I.setX(i + 1, t); } return m; };
      this.ears = []; for (const s of [-1, 1]) { attach('head', M(q => { const curve = new THREE.CatmullRomCurve3([[0.075, 1.60, 0.005], [0.115, 1.635, 0.0], [0.125, 1.68, 0.01], [0.108, 1.715, 0.02]].map(v => new THREE.Vector3(v[0] * s, v[1], v[2]))); const g = new THREE.TubeGeometry(curve, 8, 0.014, 7); const P = g.attributes.position; for (let r = 0; r <= 8; r++) { const c = curve.getPointAt(r / 8), k = 1 - r / 8 * 0.82; for (let i = 0; i <= 7; i++) { const j = r * 8 + i; P.setXYZ(j, c.x + (P.getX(j) - c.x) * k, c.y + (P.getY(j) - c.y) * k, c.z + (P.getZ(j) - c.z) * k); } } g.computeVertexNormals(); q.geo(g, 0, 0, 0, '#efe6d2'); }));
        const e = attach('head', M(q => { const g = new THREE.SphereGeometry(1, 12, 8); g.scale(0.072, 0.036, 0.016); g.translate(0.062, 0, 0); g.rotateZ(-0.32); if (s < 0) g.applyMatrix4(new THREE.Matrix4().makeRotationY(PI)); q.geo(g, s * 0.098, 1.553, -0.012, s > 0 ? '#3a2620' : '#f2ece2'); const i = new THREE.SphereGeometry(1, 10, 6); i.scale(0.052, 0.024, 0.01); i.translate(0.064, 0, 0.011); i.rotateZ(-0.32); if (s < 0) i.applyMatrix4(new THREE.Matrix4().makeScale(-1, 1, 1)), i.index.array.reverse(); q.geo(i, s * 0.098, 1.553, -0.012, '#f2b7ab'); if (s < 0) { const t = new THREE.TorusGeometry(0.013, 0.003, 6, 14); q.geo(t, s * 0.158, 1.512, 0.0, '#e9b93b'); } })); this.ears.push([e, s]); }
      attach('neck', M(q => { q.cyl(0, 1.293, 0.077, 0.027, 0.014, 0.036, '#e2ad34', 0, 12); q.ball(0, 1.289, 0.077, 0.0085, '#8a6420'); q.cyl(0, 1.327, 0.077, 0.005, 0.005, 0.012, '#e2ad34', 0, 6); }));
      this.tail = attach('hips', new THREE.Group()); let par = this.tail; this.tailJ = []; const base = new THREE.Vector3(0, 0.985, -0.098); this.tail.position.copy(new THREE.Vector3()); this.tail.updateMatrixWorld(); for (let i = 0; i < 6; i++) { const j = new THREE.Group(); j.position.set(0, i ? -0.1 : 0, 0); if (!i) { const inv = h.getRawBoneNode('hips').matrixWorld.clone().invert(); this.tail.matrix.identity(); this.tail.position.copy(base).applyMatrix4(inv); this.tail.quaternion.setFromRotationMatrix(inv); } const m = i < 5 ? new THREE.Mesh(new THREE.CylinderGeometry(0.011 - i * 0.001, 0.010 - i * 0.001, 0.105, 7).translate(0, -0.05, 0), mat(i % 2 ? '#f2ece2' : '#e4dccf')) : new THREE.Mesh(new THREE.SphereGeometry(0.03, 9, 8).scale(1, 1.9, 1).translate(0, -0.035, 0), mat('#4a2d22')); m.frustumCulled = false; m.castShadow = true; j.add(m); par.add(j); par = j; this.tailJ.push(j); } }
  }
  P(n, x, y = 0, z = 0) { const q = this.pose[n]; if (q) { q[0] = x; q[1] = y; q[2] = z; } }
  both(n, x, y = 0, z = 0) { this.P('left' + n, x, y, z); this.P('right' + n, x, -y, -z); }
  rest() { // relaxed standing
    const b = sin(this.t * 1.6); this.hipDY = -0.006 + b * 0.003; this.hipDZ = 0; this.P('hips', 0, 0.04, 0); this.P('spine', 0.02 + b * 0.012); this.P('chest', 0.01 + b * 0.016); this.P('upperChest', 0); this.P('neck', 0.02); this.P('head', 0.0, 0, 0.02);
    this.both('Shoulder', 0, 0, -0.04 - b * 0.012); this.both('UpperArm', 0.06, 0, -1.26 + b * 0.012); this.both('LowerArm', 0, -0.22, 0); this.both('Hand', 0, 0, -0.04); this.both('UpperLeg', -0.02, 0, 0.045); this.both('LowerLeg', 0.05); this.both('Foot', -0.02, 0.1, -0.03); this.curl = 0.28;
  }
  // Pose signs: she faces her local +Z, so local +X is her LEFT (Unity's is her right). Positive roll and spine z tip her to her right.
  update(dt, st, dm, camYaw, ctx = {}) {
    this.t += dt; this.dm = st ? dm : null; let a = 1;
    if (st) { this.drive(dt, st, ctx.ev || {}, ctx.land); this.hand = min(1, this.hand + dt / 0.35); a = this.hand >= 1 ? 1 : 1 - (1 - this.hand * this.hand) * exp(-10 * dt); }
    else { this.hand = 0; this.rest(); if (this.mode === 'sit') this.sit(); else this.idle(); this.roll = this.pitch = 0; this.gather(1, true); a = 1 - exp(-6 * dt); }
    const m = this.mix, q = this.tq; BONES.forEach((n, i) => { if (!this.b[n]) return; const j = i * 4; q.set(m[j], m[j + 1], m[j + 2], m[j + 3]).normalize(); if (a >= 1) this.b[n].quaternion.copy(q); else this.b[n].quaternion.slerp(q, a); });
    const H = this.b.hips, S = this.squash; H.position.y += (this.hipY + this.sum.hipDY - H.position.y) * a; H.position.z += (this.sum.hipDZ - H.position.z) * a; for (const [o, s] of this.fingers) o.rotation.z += ((s === 'left' ? -1 : 1) * this.sum.curl * 1.1 - o.rotation.z) * a;
    const k = st && dm ? clamp((dm.upper.o.y + dm.lower.o.y) * 0.5 * 0.25, -0.35, 0.35) * 0.45 : 0; ease(this, 'stretch', k, 26, dt); const sx = 1 / Math.sqrt(1 + this.stretch); S.scale.set(sx, 1 + this.stretch, sx);
    S.rotation.x += (this.sum.pitch - S.rotation.x) * a; S.rotation.z += (this.sum.roll - S.rotation.z) * a; S.position.x += (-this.wallShift * this.wallAt - S.position.x) * a; this.root.rotation.y = PI - this.yaw;
    this.face(dt); this.cloth(dt, st);
    this.vrm.update(min(dt, 1 / 30)); if (this.warm > 0 && --this.warm === 0) this.vrm.springBoneManager?.reset();
  }
  // Turns the physics state into smooth blend weights. Only reads physics, never writes it.
  drive(dt, st, ev, land) {
    const v = hSpeed(st.vel), W = this.w; ease(this, 'v', v, 14, dt);
    // Heading and lean: she turns towards where she is going and leans into it
    const head = v > 0.8 ? Math.atan2(st.vel.x, st.vel.z) : this.yaw, d = Math.atan2(sin(head - this.yaw), cos(head - this.yaw)), most = this.turn * dt; this.yaw += clamp(d * (1 - exp(-14 * dt)), -most, most); ease(this, 'lean', clamp(clamp(d * 14, -this.turn, this.turn) * min(v, 16) * 0.012, -0.42, 0.42), 12, dt);
    // Landing squash: an impulse that rises and fades smoothly. A hop gets a short one that runs straight into the next jump.
    this.landT += dt; const hop = ev.jump && (ev.landed || this.landT < 0.06); if (ev.landed) { const q = 0.35 + 0.65 * clamp01(ev.impact / 16); this.landT = 0; this.dipIn += q * 2.72; } if (hop) this.dipIn *= 0.5;
    const f = exp(-15 * dt); this.dip = (this.dip + this.dipIn * 15 * dt) * f; this.dipIn *= f; this.airDrive(dt, st, ev, land);
    this.poleT = ev.pole ? 0.5 : max(0, this.poleT - dt); this.kickT = ev.wallJump ? 0.3 : st.wallRunning ? 0 : max(0, this.kickT - dt);
    // Which side the wall is on, from HER heading (the camera may look elsewhere). Physics' wallN points from the wall to her.
    if (st.wallRunning) { const s = cos(head) * st.wallN.x - sin(head) * st.wallN.z < 0 ? 1 : -1; if (W.wall < 0.05) { this.wallAt = s; this._wallAt = 0; } this.wallTo = s; this.wallGap = clamp((st.wallN.d ?? 0.6) - 0.2, 0, 1.2); } ease(this, 'wallAt', this.wallTo, 14, dt); ease(this, 'wallShift', st.wallRunning ? this.wallGap : 0, 12, dt);
    const low = st.crouching && st.grounded, was = this.state; ease(this, 'crouch', low && !st.sliding ? 1 : 0, 14, dt);
    const now = this.state = !st.grounded ? (st.wallRunning ? 'wall' : this.poleT > 0 ? 'pole' : this.kickT > 0 ? 'kick' : 'air') : st.sliding || (low && v > (was === 'slide' ? 2.4 : 3.4)) ? 'slide' : v > (was === 'run' ? 0.4 : 0.8) ? 'run' : 'idle';
    if (now !== was) this.gentle = was === 'idle' && now === 'run'; let sum = 0; for (const n in BLEND) { ease(W, n, n === now ? 1 : 0, this.gentle ? 10 : BLEND[now], dt); sum += max(0, W[n]); }
    // Stride: a capped step rate. Within each step the legs move faster while a foot is planted, so it keeps up with the ground, and slower while she floats.
    const g0 = this.gait; ease(this, 'gait', v, 9, dt); const g = (g0 + this.gait) / 2, run = clamp01((this.gait - 2.4) / 4), fast = clamp01((this.gait - 8) / 7), rate = PI * min(GAIT.top, (GAIT.slow + GAIT.rise * (1 - exp(-g / GAIT.over))) * this.tempo) * smooth(0, 0.7, g);
    const A = now === 'wall' ? GAIT.wallReach : clamp(this.gait / (max(rate, 0.1) * this.leg * 1.2), 0.2, GAIT.reach), Ag = now === 'wall' ? A : clamp(g / (max(rate, 0.1) * this.leg * 1.2), 0.2, GAIT.reach);
    if (rate > 0.01) { const mean = 1 / rate, dev = clamp(mean - this.leg * Ag / max(g, 0.1), -0.2 * mean, 0.36 * mean); for (let t = min(dt, 0.1), h; t > 0; t -= h) { h = min(t, 1 / 240); this.phase += h / (mean - dev * cos(2 * this.phase)); } }
    this.gather(0); for (const n in BLEND) if (W[n] > 0.0005) { this.rest(); this.roll = this.pitch = 0; this[n + 'Pose'](run, fast, A); this.follow(n); this.gather(W[n] / sum); }
  }
  // Adds one pose to the blend
  gather(w, only) { const m = this.mix, S = this.sum, e = this.te, q = this.tq; if (!w || only) { m.fill(0); S.hipDY = S.hipDZ = S.curl = S.pitch = S.roll = 0; if (!w) return; } BONES.forEach((n, i) => { const p = this.pose[n]; if (!p) return; q.setFromEuler(e.set(p[0], p[1], p[2])); const j = i * 4; m[j] += q.x * w; m[j + 1] += q.y * w; m[j + 2] += q.z * w; m[j + 3] += q.w * w; }); for (const k in S) S[k] += this[k] * w; }
  // Landing squash, crouch and body-mass follow-through on top of any pose
  follow(n) {
    const B = this.pose, q = (n === 'run' || n === 'idle' ? this.dip : 0) + (n === 'run' || n === 'idle' ? this.crouch * 0.95 : 0); if (q > 0.001) { this.hipDY -= 0.24 * q; for (const s of ['left', 'right']) { B[s + 'UpperLeg'][0] -= 0.7 * q; B[s + 'LowerLeg'][0] += 1.15 * q; B[s + 'Foot'][0] -= 0.4 * q; } B.spine[0] += 0.22 * q; }
    const dm = this.dm; if (!dm) return; const r = this.yaw, u = dm.su.o, l = dm.sl.o, f = o => o.x * sin(r) + o.z * cos(r), c = o => o.x * cos(r) - o.z * sin(r); B.chest[0] += clamp(f(u) * 0.22 - u.y * 0.12, -0.2, 0.2); B.chest[2] += clamp(c(u) * 0.24, -0.2, 0.2); B.hips[2] -= clamp(c(l) * 0.2, -0.16, 0.16); B.hips[0] -= clamp(f(l) * 0.14, -0.12, 0.12);
  }
  // Standing in the world: her own stance and head, arms hanging loose at her sides. Dates keep their posed arms.
  idlePose() {
    this.idle(); const t = this.t, D = IDLE[this.id], b = sin(t * 1.6), w = sin(t * 0.55) * 0.7 + sin(t * 0.23) * 0.3; // breath, slow weight shift
    for (const [n, m, o] of [['left', 1, 0], ['right', -1, 1.1]]) { const s = sin(t * 0.9 + o), u = sin(t * 1.6 - 0.35 - o * 0.4); this.P(n + 'Shoulder', 0, 0, m * (-0.07 + b * 0.012)); this.P(n + 'UpperArm', -D.fwd + s * 0.022, 0, -m * (PI / 2 - D.out - 0.07) + m * u * 0.01 + w * 0.012); this.P(n + 'LowerArm', 0, -m * (D.bend + s * 0.03 + u * 0.015), 0); this.P(n + 'Hand', 0, -m * 0.06, m * 0.05); }
    this.pose.hips[2] += w * 0.022; this.pose.spine[2] -= w * 0.03; this.pose.leftUpperLeg[2] -= w * 0.022; this.pose.rightUpperLeg[2] -= w * 0.022; this.curl = 0.58;
  }
  slidePose() { this.hipDY = -0.56; this.hipDZ = -0.1; this.pitch = -0.32; this.roll = this.lean * 0.5; const j = sin(this.t * 21) * 0.012; this.P('hips', -0.18 + j, 0.38, 0); this.P('spine', 0.22); this.P('chest', 0.2 + j); this.P('neck', 0.12); this.P('head', 0.16, -0.32, 0); this.P('leftUpperLeg', -1.42, 0.1, 0.12); this.P('leftLowerLeg', 0.42); this.P('leftFoot', 0.3); this.P('rightUpperLeg', -1.1, 0.3, -0.34); this.P('rightLowerLeg', 1.92); this.P('rightFoot', 0.4); this.P('leftUpperArm', -0.6, 0, -0.75); this.P('leftLowerArm', 0, -0.7); this.P('rightUpperArm', 0.75, 0, 0.62); this.P('rightLowerArm', 0, 0.35); this.curl = 0.15; }
  // w = 1: wall on her right, -1: on her left. Feet at the wall, body tipped away from it, near hand on it.
  wallPose() {
    const w = this.wallAt, s = sin(this.phase), c = cos(this.phase); this.roll = -w * 0.34; this.pitch = 0.12; this.hipDY = -0.05 + (1 - abs(c)) * 0.05; this.legs(this.phase, 1.15, 1.35, 0.14); this.P('hips', 0, s * 0.1, 0); this.P('spine', 0.08, -s * 0.08, -w * 0.05); this.P('chest', 0.06, -s * 0.1, -w * 0.05); this.P('head', 0, w * 0.1, w * 0.2);
    for (const [n, m, k] of [['left', 1, (1 - w) / 2], ['right', -1, (1 + w) / 2]]) { const near = clamp01(k), far = 1 - near; this.P(n + 'UpperArm', near * (-0.35 + s * m * -0.06) + far * (0.05 - s * m * 0.75), 0, m * (near * -0.42 + far * -0.85)); this.P(n + 'LowerArm', near * -0.1, m * (near * -0.2 + far * -0.85), 0); this.P(n + 'Hand', 0, 0, m * near * 0.45); } this.curl = 0.1;
  }
  // Pushes off with the leg nearest the wall
  kickPose() { const w = this.wallAt; this.roll = -w * 0.2; this.pitch = 0.16; this.P('spine', 0.06, 0, -w * 0.08); this.P('chest', 0.04, 0, -w * 0.08); this.P('head', -0.06, 0, w * 0.12); for (const [n, m, k] of [['left', 1, (1 - w) / 2], ['right', -1, (1 + w) / 2]]) { const near = clamp01(k), far = 1 - near; this.P(n + 'UpperLeg', near * 0.42 + far * -1.15, 0, m * near * 0.42); this.P(n + 'LowerLeg', near * 0.12 + far * 1.4); this.P(n + 'Foot', 0.45); this.P(n + 'UpperArm', near * -0.7 + far * 0.25, 0, m * (near * -0.5 + far * -0.3)); this.P(n + 'LowerArm', 0, m * -0.45); } this.curl = 0.1; }
  polePose() { this.pitch = 0.55; this.hipDY = 0; this.P('spine', -0.2); this.P('chest', -0.24); this.P('head', -0.35); this.both('UpperArm', -2.7, 0, -0.25); this.both('LowerArm', 0, -0.25); this.P('leftUpperLeg', 0.35); this.P('leftLowerLeg', 0.55); this.P('rightUpperLeg', -0.5); this.P('rightLowerLeg', 1.25); this.curl = 0.9; }
  // Airborne: crouch with arms back, then a sprinter's arm swing over long legs, a strut around the top, soft knees before landing.
  // The amounts (airC crouch, airX stretch, airP strut, airS settle, airF both arms, airK how far they split front and back) are steered in airDrive.
  airPose() {
    const c = this.airC, x = this.airX, p = this.airP, q = this.airS, t = this.t, L = (1 + this.legLead) / 2, b = sin(t * 2.1) * p, tw = this.lean, K = this.airK, sd = this.legLead * K;
    this.pitch = 0.06 + min(this.v, 24) * 0.004 + 0.14 * c - 0.04 * x; this.roll = this.lean * 0.95; this.hipDY = -0.3 * c - 0.05 * q; this.hipDZ = -0.12 * c;
    this.P('hips', 0.12 * c, tw * 0.12 + sin(t * 1.3) * 0.03 * p - sd * 0.1, 0); this.P('spine', 0.34 * c + 0.18 * x + 0.27 * p + 0.1 * q, -tw * 0.22 + sd * 0.12, b * 0.02); this.P('chest', 0.2 * c + 0.1 * x + 0.19 * p + 0.05 * q + b * 0.02, -tw * 0.28 + sd * 0.2, 0); this.P('neck', -0.1 * c); this.P('head', -0.34 * c - 0.24 * x - 0.4 * p - 0.05 * q, -tw * 0.25 - sd * 0.2, b * 0.025);
    for (const [n, m, l] of [['left', 1, L], ['right', -1, 1 - L]]) { const k = 1 - l; this.P(n + 'UpperLeg', -1.25 * c + 0.1 * x + p * (l * -0.82 + k * 0.42) - q * (l * 0.42 + k * 0.3) + (b + sin(t * 3.1) * p * 0.6) * 0.07 * m, 0, m * 0.03); this.P(n + 'LowerLeg', 2.0 * c + 0.05 + p * (l * 0.85 + k * 0.5) + q * 0.7); this.P(n + 'Foot', -0.6 * c + 0.72 * x + 0.5 * p - 0.05 * q); this.arm(n, m, l, k, K, b); }
    this.curl = 0.06 + 0.2 * q;
  }
  // Sprinter arms: the arm on the leading leg's side drives back and up, the other one swings to the front with the hand near her face.
  // Angles are measured from hanging down, forward is positive. The elbow hinge stays sideways as in the run, so nothing twists.
  arm(n, m, l, k, K, sway) { const D = AIR[this.id], f = mix(this.airF, l * D.back + k * D.front, K) + sway * 0.12 * m; this.P(n + 'UpperArm', -f, 0, -m * (PI / 2 - mix(0.32, l * D.out + k * 0.3, K))); this.P(n + 'LowerArm', 0, -m * mix(0.3, l * 0.85 + k * 2.0, K), 0); this.P(n + 'Hand', 0, 0, 0); }
  // Steers the air pose by vertical speed and by how soon she lands. Heavier heroines squash deeper and swing slower.
  airDrive(dt, st, ev, land) {
    const vy = st.vel.y, v0 = K.Jump * this.jumpMul; if (st.grounded || st.wallRunning) this.vj = null; this.airT = st.grounded ? 0 : this.airT + dt;
    if (ev.jump && !st.grounded) { // her speed tells how long ago she really took off, so slow and fast frame rates look the same
      const age = clamp((v0 - vy) / (K.Gravity * this.gravMul), 0, dt), B = 28 - 9 * this.low, W = 30 - 10 * this.top; this.vj = null; this.airStep(dt - age, -v0, v0, 0);
      this.vj = max(vy, v0); this.lead = -this.lead; this._airC += (0.3 + 0.25 * this.low) * B * 2.72; this._airF -= 0.55 * W * 2.72; dt = age;
    }
    this.airStep(dt, vy, v0, st.grounded ? 0 : land ?? (vy + v0) / K.Gravity);
  }
  airStep(dt, vy, v0, land) {
    const W = 30 - 10 * this.top, B = 28 - 9 * this.low, sw = this.vj == null ? 1 : clamp01((this.vj - vy) / (3.2 + 1.1 * this.top + 0.4 * this.low)); // how far the arms have swung through
    const rise = smooth(-0.04, 0.32, vy / v0), open = this.vj == null ? smooth(0.04, 0.4, this.airT) : 1, soon = 1 - smooth(0.03, 0.3, land), go = smooth(0.2, 0.9, sw);
    ease(this, 'airC', (0.8 + 0.3 * this.low) * (1 - smooth(0.12, 0.6, sw)), B, dt); ease(this, 'airX', go * rise * open * (1 - soon), B, dt); ease(this, 'airP', go * (1 - rise) * open * (1 - soon), B * 0.8, dt); ease(this, 'airS', soon * go, B * 0.8, dt);
    const through = smooth(0.25, 0.85, sw); ease(this, 'airF', mix(-1.6, mix(0.1, -0.95, soon), through), W, dt); ease(this, 'airK', through * open * (1 - soon), W * 0.9, dt); ease(this, 'legLead', this.lead, 20, dt);
  }
  runPose(run, fast, A) {
    const s = sin(this.phase), c = cos(this.phase), tw = 0.1 + run * 0.13; this.pitch = 0.05 + run * 0.12 + fast * 0.17; this.roll = this.lean; this.legs(this.phase, A, 0.6 + run * 0.95 + fast * 0.3, this.pitch, 1); this.hipDY = this.hipY * (1 / cos(this.pitch) - 1) - 0.012 - 0.025 * run + (1 - c * c) * (0.018 + 0.06 * run + 0.03 * fast);
    this.P('hips', 0, s * tw * 0.8, c * 0.035); this.P('spine', 0.05, -s * tw * 0.6, -c * 0.03); this.P('chest', 0.05, -s * tw, 0); this.P('neck', -0.04, s * tw * 0.5, 0); this.P('head', -this.pitch * 0.55, s * tw * 0.45, -this.lean * 0.4);
    // Arms swing against the legs. Kora's trail behind her at speed, Solana keeps hers low and close.
    const g = this.id === 'kora' ? smooth(0.2, 0.6, fast) : 0, h = this.id === 'solana' ? 1 - smooth(0.4, 0.8, fast) : 0, sw = (0.4 + run * 0.6 + fast * 0.15) * (1 - h) + 0.3 * h, el = 0.4 + run * 1.15; this.curl = (0.35 + run * 0.6) * (1 - g) + 0.05 * g;
    for (const [n, m] of [['left', 1], ['right', -1]]) { const q = -s * m; this.P(n + 'UpperArm', (q * sw + 0.05 + h * 0.07) * (1 - g) + (0.95 + q * 0.12) * g, 0, m * ((-1.2 + run * 0.1) * (1 - g) + (-0.62 + c * m * 0.06) * g)); this.P(n + 'LowerArm', 0, m * (-el + q * 0.2) * (1 - g) - m * 0.16 * g, 0); }
  }
  // off tips both legs forward so the planted foot stays under a hip that leans forward
  legs(ph, A, bend, off = 0.16 * A, roll = 0) { const f = (s, p) => { const q = sin(p), c = cos(p), th = -q * A - off, kn = 0.12 + soft(c * 0.85 - q * 0.45 + 0.05) * bend + roll * smooth(0.5, 1, q) * (0.25 + 0.55 * bend) * (0.5 + 0.5 * smooth(-0.6, 0.5, c)), on = roll * smooth(-0.1, 0.55, -c); this.P(s + 'UpperLeg', th, 0, s === 'left' ? 0.02 : -0.02); this.P(s + 'LowerLeg', kn);
    // Planted foot: heel first, flat under her, then up onto the toes. Swinging foot: loose.
    this.P(s + 'Foot', mix(clamp(-c * 0.4 + 0.1, -0.35, 0.55), clamp(-0.38 * q + 0.08 * q * q + 0.02 - (off + th + kn), -0.6, 0.7), on)); }; f('right', ph); f('left', ph + PI); }
  idle() { const t = this.t, g = this.gesture; switch (this.id) {
    case 'solana': this.both('UpperArm', -0.36, 0, -1.2); this.both('LowerArm', 0, -1.18, 0); this.both('Hand', 0, 0, 0.1); this.P('leftLowerArm', 0.25, -1.12, 0.1); this.P('head', 0.04, sin(t * 0.3) * 0.12, 0.03); break;
    case 'kora': this.P('hips', 0, 0.12, 0.05); this.P('spine', 0.02, 0, -0.07); this.P('head', -0.06 + sin(t * 0.5) * 0.04, sin(t * 0.23) * 0.34, 0.12 + sin(t * 0.4) * 0.05); this.P('leftUpperArm', 0.1, 0, -1.14 + sin(t * 1.1) * 0.03); this.P('rightUpperArm', 0.02, 0, 1.2); break;
    case 'vexa': this.P('hips', 0, -0.16, -0.06); this.P('spine', 0, 0.08, 0.07); this.P('rightUpperArm', 0.42, 0, 0.88); this.P('rightLowerArm', 0.3, 1.75, 0); this.P('leftUpperArm', 0.05, 0, -1.22); this.P('head', 0.02, 0.1 + sin(t * 0.35) * 0.12, -0.05); this.P('leftUpperLeg', -0.1, 0.22, 0.13); this.P('leftLowerLeg', 0.12); this.curl = 0.6; break;
    case 'lumi': { const b = abs(sin(t * 2.3)); this.hipDY -= b * 0.012; this.P('head', 0, sin(t * 0.6) * 0.22, -0.05); this.both('UpperArm', 0.2, 0, -1.08); this.both('LowerArm', 0, -0.62, 0); this.both('UpperLeg', -0.06, 0, 0.1); this.both('LowerLeg', 0.1); this.curl = 0.5; } }
    if (g === 'wave') { this.P('rightUpperArm', -0.3, 0, -0.5); this.P('rightLowerArm', 0, 0.35, -1.2 + sin(t * 9) * 0.35); this.curl = 0.05; }
    if (g === 'think') { this.P('rightUpperArm', -0.95, 0, 1.05); this.P('rightLowerArm', 0, 2.05, 0); this.P('head', 0.06, 0.12, 0.1); }
    if (g === 'offer') { this.both('UpperArm', -0.95, 0, -1.2); this.both('LowerArm', 0, -0.65, 0); this.P('spine', 0.08); }
    if (g === 'shy') { this.P('head', 0.2, 0.3, 0.08); this.P('spine', 0.04, 0.1, 0); }
  }
  sit() { const b = sin(this.t * 1.4), g = this.gesture; this.hipDY = -0.43; this.both('UpperLeg', -1.5, 0, 0.03); this.both('LowerLeg', 1.42 + (this.id === 'lumi' ? -0.35 : 0)); this.both('Foot', 0.05); this.both('UpperArm', -0.42, 0, -1.2); this.both('LowerArm', 0, -0.85, 0); this.P('spine', 0.05 + b * 0.012); this.P('chest', 0.03 + b * 0.014); if (this.id === 'lumi') { this.both('UpperLeg', -1.4, 0.2, 0.18); this.P('spine', 0.3); this.P('head', -0.22); this.both('UpperArm', -0.72, 0, -1.1); }
    if (this.id === 'kora') this.P('head', -0.05, sin(this.t * 0.3) * 0.25, 0.12); if (g === 'think') { this.P('rightUpperArm', -1.0, 0, 1.1); this.P('rightLowerArm', 0, 2.0, 0); } if (g === 'offer') { this.P('rightUpperArm', -1.05, 0, 1.25); this.P('rightLowerArm', 0, 0.6, 0); } if (g === 'shy') this.P('head', 0.2, 0.3, 0.06); }
  mood(name, w = 1) { this.moodName = name; this.moodW = w; }
  face(dt) { const E = this.vrm.expressionManager; if (!E) return; const want = EXPR[this.moodName] || EXPR.neutral, k = 1 - exp(-9 * dt), talk = this.mouth; for (const n of ['happy', 'angry', 'sad', 'relaxed', 'surprised']) { this.expr[n] = (this.expr[n] || 0) + ((want[n] || 0) * (1 - talk * 0.35) - (this.expr[n] || 0)) * k; E.setValue(n, this.expr[n]); }
    const m = talk, o = 0.5 + 0.5 * sin(this.t * 13); E.setValue('aa', m * (0.5 + 0.35 * o)); E.setValue('ih', m * 0.25 * (1 - o)); E.setValue('oh', m * 0.3 * (1 - o)); this.blinkT -= dt; let bl = 0; if (this.blinkT < 0.13) bl = sin(clamp01(this.blinkT / 0.13) * PI); if (this.blinkT < 0) this.blinkT = 1.6 + Math.random() * 3.6; E.setValue('blink', max(bl, this.moodName === 'spacey' ? 0.22 : 0) * (1 - this.expr.happy * 0.8)); }
  cloth(dt, st) { // hair, skirt and coat springs take the wind in world space; the veil and tail below are posed in her own space
    const v = this.vel; if (st) v.set(st.vel.x, st.vel.y * 0.7, -st.vel.z); else v.set(0, 0, 0); this.wind = this.wind || new THREE.Vector3(); this.wind.lerp(v, 1 - exp(-6 * dt)); const q = this.wq.copy(this.vrm.scene.getWorldQuaternion(this.wq)).invert(), L = this.wind.clone().applyQuaternion(q), n = L.length(), fl = 0.75 + 0.25 * sin(this.t * 17) + 0.12 * sin(this.t * 31), w = L.multiplyScalar(-min(n, 22) / max(n, 0.01) * 0.055 * fl).add(new THREE.Vector3(sin(this.t * 1.3) * 0.05, 0, cos(this.t * 0.9) * 0.05)), a = new THREE.Vector3(), air = w.clone().applyQuaternion(q.invert());
    for (const [j, g, k] of this.springs) { a.copy(g).addScaledVector(air, k); const l = a.length(); j.settings.gravityPower = l; if (l > 1e-4) j.settings.gravityDir.copy(a).divideScalar(l); }
    if (this.sway) this.sway.value.lerp(new THREE.Vector3(clamp(w.x * 0.22, -0.16, 0.16), clamp(w.y * 0.12, -0.02, 0.12), clamp(w.z * 0.3, -0.34, 0.03)), 1 - exp(-7 * dt));
    if (this.tailJ) { const b = clamp(-w.z * 0.35, 0, 0.42); this.tailJ.forEach((j, i) => { j.rotation.x = (i ? 0.05 : 0.5) + b * (i ? 0.35 : 1); j.rotation.z = sin(this.t * 2.6 - i * 0.6) * 0.14; }); this.ears.forEach(([e, s], i) => { e.rotation.z = 0; }); } }
  warp() { this.warm = 3; this.vrm.springBoneManager?.reset(); this.wind?.set(0, 0, 0); }
  dispose() { VRMUtils.deepDispose(this.vrm.scene); this.root.removeFromParent(); }
}
