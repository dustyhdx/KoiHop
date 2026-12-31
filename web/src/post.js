// The web counterpart of a URP Volume: bloom, half-res SSAO (never on characters), optional motion blur and a blended color grade.
// The scene is rendered display-encoded, so hand-written sky and water shaders look identical with the pass on or off.
import * as THREE from 'three';
const V3 = (a, b, c) => new THREE.Vector3(a, b, c), { min, max, exp } = Math;
// shadow: teal push in the darks, high: warmth in the brights
export const PROFILES = {
  parkour: { shadow: V3(-0.022, 0.012, 0.020), high: V3(0.026, 0.010, -0.010), sat: 1.10, con: 1.07, bloom: 0.42, thr: 0.80, vig: 0.10 },
  date:    { shadow: V3(0.006, -0.002, 0.018), high: V3(0.036, 0.014, -0.014), sat: 1.05, con: 1.02, bloom: 0.55, thr: 0.78, vig: 0.20 },
  night:   { shadow: V3(-0.020, 0.004, 0.036), high: V3(0.034, 0.018, -0.010), sat: 1.12, con: 1.05, bloom: 0.80, thr: 0.66, vig: 0.22 },
};
const VS = 'varying vec2 v; void main(){ v = uv; gl_Position = vec4(position.xy, 0., 1.); }';
export class Post {
  constructor(r) {
    this.r = r; this.on = { grade: true, bloom: true, ssao: false, blur: false }; this.cur = { ...PROFILES.parkour, shadow: PROFILES.parkour.shadow.clone(), high: PROFILES.parkour.high.clone() }; this.want = PROFILES.parkour; this.cam = new THREE.Camera(); this.scene = new THREE.Scene(); this.quad = new THREE.Mesh(new THREE.PlaneGeometry(2, 2)); this.quad.frustumCulled = false; this.scene.add(this.quad); this.prev = new THREE.Matrix4(); this.w = 0;
    const M = (fs, u, d) => new THREE.ShaderMaterial({ vertexShader: VS, fragmentShader: 'varying vec2 v;\n' + fs, uniforms: u, depthTest: false, depthWrite: false, defines: d || {} }), T = () => ({ value: null }), px = () => ({ value: new THREE.Vector2() });
    this.mBright = M('uniform sampler2D t; uniform vec2 px; uniform float thr; void main(){ vec3 c = vec3(0.); for (int i = 0; i < 4; i++) { vec2 o = vec2(i == 0 || i == 2 ? -1. : 1., i < 2 ? -1. : 1.); vec3 s = texture2D(t, v + o * px).rgb; float l = max(s.r, max(s.g, s.b)); c += s * smoothstep(thr, 1.02, l); } gl_FragColor = vec4(c * .25, 1.); }', { t: T(), px: px(), thr: { value: 0.8 } });
    this.mBlur = M('uniform sampler2D t; uniform vec2 px; void main(){ vec3 c = texture2D(t, v).rgb * .227; c += (texture2D(t, v + px * 1.385).rgb + texture2D(t, v - px * 1.385).rgb) * .316; c += (texture2D(t, v + px * 3.231).rgb + texture2D(t, v - px * 3.231).rgb) * .0703; gl_FragColor = vec4(c, 1.); }', { t: T(), px: px() });
    this.mAO = M(`uniform highp sampler2D d; uniform vec2 px, pj; uniform float near, far, asp; float Z(vec2 u){ float z = texture2D(d, u).r * 2. - 1.; return 2. * near * far / (far + near - z * (far - near)); } vec3 P(vec2 u){ float z = Z(u); return vec3((u * 2. - 1.) * pj * z, -z); }
      void main(){ vec3 p = P(v); if (-p.z > 90.) { gl_FragColor = vec4(1.); return; } vec3 a = P(v + vec2(px.x, 0.)) - p, a2 = p - P(v - vec2(px.x, 0.)), b = P(v + vec2(0., px.y)) - p, b2 = p - P(v - vec2(0., px.y)); if (abs(a2.z) < abs(a.z)) a = a2; if (abs(b2.z) < abs(b.z)) b = b2; vec3 n = normalize(cross(a, b)); float r = min(.9 / -p.z, .09), g = fract(52.98 * fract(dot(gl_FragCoord.xy, vec2(.0671, .00584)))) * 6.283, o = 0.;
        for (int i = 0; i < 8; i++) { float f = (float(i) + .5) / 8., t = g + float(i) * 2.4; vec3 q = P(v + vec2(cos(t), sin(t) * asp) * r * f) - p; float l = length(q); o += max(dot(q, n) / max(l, .001) - .12, 0.) * smoothstep(1.5, .2, l); } gl_FragColor = vec4(vec3(1. - min(o / 8. * 1.9, .7)), 1.); }`, { d: T(), px: px(), pj: px(), near: { value: 0.1 }, far: { value: 1500 }, asp: { value: 1 } });
    this.mOut = M(`uniform sampler2D t, bl, ao; uniform highp sampler2D d; uniform vec2 px; uniform vec3 shadow, high; uniform float sat, con, bloom, vig, amt; uniform mat4 inv, prev;
      void main(){ vec4 s = texture2D(t, v); vec3 c = s.rgb;
      #ifdef BLUR
       float hero = step(s.a, .5); vec4 w = inv * vec4(v * 2. - 1., texture2D(d, v).r * 2. - 1., 1.); w /= w.w; vec4 q = prev * w; vec2 vel = (v - (q.xy / q.w * .5 + .5)) * amt * (1. - hero); vel *= min(1., .022 / max(length(vel), 1e-5)); if (length(vel) > px.x) { float n = 1.; for (int i = 1; i < 6; i++) { vec4 k = texture2D(t, v - vel * (float(i) / 5. - .5)); float m = step(.5, k.a); c += k.rgb * m; n += m; } c /= n; }
      #endif
      #ifdef AO
       float a = 0.; for (int i = 0; i < 4; i++) a += texture2D(ao, v + (vec2(i == 0 || i == 2 ? -.5 : .5, i < 2 ? -.5 : .5)) * px * 4.).r; a = mix(1., a * .25, step(.5, s.a)); float lm = dot(c, vec3(.3, .59, .11)); a = mix(a, 1., smoothstep(.55, .95, lm) * .7); c *= mix(vec3(.30, .34, .44) + .0, vec3(1.), a);
      #endif
      #ifdef BLOOM
       vec3 b = texture2D(bl, v).rgb * bloom; c = c + b * (1. - c * .6);
      #endif
       float l = dot(c, vec3(.3, .59, .11)); c += shadow * (1. - smoothstep(0., .55, l)) * smoothstep(0., .08, l + .04) + high * smoothstep(.45, 1., l); l = dot(c, vec3(.3, .59, .11)); c = mix(vec3(l), c, sat); c = (c - .46) * con + .46;
       c = mix(c, .84 + .16 * (1. - exp(-(c - .84) / .16)), step(.84, c)); // neutral shoulder: brights roll off instead of clipping
       vec2 e = v - .5; c *= 1. - dot(e, e) * vig * 1.6; gl_FragColor = vec4(max(c, 0.), 1.); }`, { t: T(), bl: T(), ao: T(), d: T(), px: px(), shadow: { value: V3() }, high: { value: V3() }, sat: { value: 1 }, con: { value: 1 }, bloom: { value: 0 }, vig: { value: 0 }, amt: { value: 0 }, inv: { value: new THREE.Matrix4() }, prev: { value: new THREE.Matrix4() } });
  }
  get active() { return this.on.grade || this.on.bloom || this.on.ssao || this.on.blur; }
  config(o) { Object.assign(this.on, o); const D = this.mOut.defines; for (const [k, n] of [['bloom', 'BLOOM'], ['ssao', 'AO'], ['blur', 'BLUR']]) this.on[k] ? D[n] = '' : delete D[n]; this.mOut.needsUpdate = true; this.w = 0; }
  alloc(w, h) { if (this.w === w && this.h === h) return; for (const t of ['rt', 'b1', 'b2', 'aoT']) { this[t]?.depthTexture?.dispose(); this[t]?.dispose(); this[t] = null; } this.w = w; this.h = h; const q = (a, b) => new THREE.WebGLRenderTarget(max(1, a | 0), max(1, b | 0), { depthBuffer: false });
    const depth = this.on.ssao || this.on.blur, rt = this.rt = new THREE.WebGLRenderTarget(w, h, { samples: 4 }); rt.texture.colorSpace = THREE.SRGBColorSpace; rt.texture.internalFormat = 'RGBA8'; rt.isXRRenderTarget = true; // tells three.js to write display-encoded color into a plain 8-bit target
    if (depth) { rt.depthTexture = new THREE.DepthTexture(w, h, THREE.UnsignedIntType); } if (this.on.bloom) { this.b1 = q(w / 5, h / 5); this.b2 = q(w / 5, h / 5); } if (this.on.ssao) this.aoT = q(w / 2, h / 2); }
  pass(m, to) { this.quad.material = m; this.r.setRenderTarget(to); this.r.render(this.scene, this.cam); }
  profile(n) { this.want = PROFILES[n]; }
  update(dt, snap) { const k = snap ? 1 : 1 - exp(-2.6 * dt), c = this.cur, w = this.want; c.shadow.lerp(w.shadow, k); c.high.lerp(w.high, k); for (const n of ['sat', 'con', 'bloom', 'thr', 'vig']) c[n] += (w[n] - c[n]) * k; }
  render(scene, cam, blur = 0) {
    const r = this.r; if (!this.active) { r.setRenderTarget(null); r.render(scene, cam); return; } const s = r.getDrawingBufferSize(new THREE.Vector2()); this.alloc(s.x, s.y); r.setRenderTarget(this.rt); r.render(scene, cam); this.sceneInfo = { calls: r.info.render.calls, triangles: r.info.render.triangles }; const au = r.shadowMap.autoUpdate; r.shadowMap.autoUpdate = false; const U = this.mOut.uniforms, c = this.cur;
    if (this.on.ssao) { const u = this.mAO.uniforms; u.d.value = this.rt.depthTexture; u.px.value.set(2 / s.x, 2 / s.y); u.near.value = cam.near; u.far.value = cam.far; const t = Math.tan(cam.fov * Math.PI / 360); u.pj.value.set(t * cam.aspect, t); u.asp.value = cam.aspect; this.pass(this.mAO, this.aoT); U.ao.value = this.aoT.texture; }
    if (this.on.bloom) { const b = this.mBright.uniforms, g = this.mBlur.uniforms; b.t.value = this.rt.texture; b.px.value.set(1.6 / s.x, 1.6 / s.y); b.thr.value = c.thr; this.pass(this.mBright, this.b1); for (const k of [1, 2.2]) { g.t.value = this.b1.texture; g.px.value.set(k / this.b1.width, 0); this.pass(this.mBlur, this.b2); g.t.value = this.b2.texture; g.px.value.set(0, k / this.b1.height); this.pass(this.mBlur, this.b1); } U.bl.value = this.b1.texture; }
    U.t.value = this.rt.texture; U.d.value = this.rt.depthTexture || null; U.px.value.set(1 / s.x, 1 / s.y); U.shadow.value.copy(c.shadow); U.high.value.copy(c.high); U.sat.value = c.sat; U.con.value = c.con; U.bloom.value = c.bloom; U.vig.value = c.vig; U.amt.value = blur; if (this.on.blur) { const vp = new THREE.Matrix4().multiplyMatrices(cam.projectionMatrix, cam.matrixWorldInverse); U.inv.value.copy(vp).invert(); U.prev.value.copy(this.had ? this.prev : vp); this.prev.copy(vp); this.had = true; }
    this.pass(this.mOut, null); r.shadowMap.autoUpdate = au;
  }
}
