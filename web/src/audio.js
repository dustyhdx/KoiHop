// Voice lines only. Gameplay fires plain events (see `on` in game.js) so FMOD or web sound can be hooked up later.
import { save } from './store.js';
// Binary assets travel as base64 inside JSON because some hosts refuse .glb and .bin files
export async function fetchPack(url, onProgress, size = 0) {
  const r = await fetch(url); if (!r.ok) throw new Error('Could not load ' + url + ' (' + r.status + ')'); let text;
  if (onProgress && r.body?.getReader) { const rd = r.body.getReader(), dec = new TextDecoder(), parts = []; let n = 0; for (; ;) { const { done, value } = await rd.read(); if (done) break; n += value.length; parts.push(dec.decode(value, { stream: true })); onProgress(Math.min(n, size), size); } text = parts.join(''); } else text = await r.text();
  const s = atob(text.slice(text.indexOf(':"') + 2, text.lastIndexOf('"'))), b = new Uint8Array(s.length); for (let i = 0; i < s.length; i++) b[i] = s.charCodeAt(i); return b.buffer;
}
let ctx, gain; const packs = new Map();
export function unlock() { try { ctx = ctx || new (window.AudioContext || window.webkitAudioContext)(); if (!gain) { gain = ctx.createGain(); gain.connect(ctx.destination); } if (ctx.state !== 'running') ctx.resume(); if (navigator.audioSession) navigator.audioSession.type = 'playback'; } catch { } }
export async function loadPack(name) { if (packs.has(name)) return packs.get(name); const p = (async () => { const b = await fetchPack(`./assets/voice_${name}.json`), n = new DataView(b).getUint32(0, true), idx = JSON.parse(new TextDecoder().decode(new Uint8Array(b, 4, n))); return { b, o: 4 + n, idx }; })().catch(() => null); packs.set(name, p); return p; }
let cur = null; export function stopVoice() { if (cur) { cur.dead = true; try { cur.src?.stop(); } catch { } cur = null; } }
// Returns a handle whose level() gives the mouth opening at the current moment
export function playVoice(pack, id) { stopVoice(); const h = cur = { start: performance.now(), dur: 0, level: () => 0, done: false, dead: false }; pack.then(async P => { if (!P || !P.idx[id] || h.dead) { h.done = true; return; } const [o, n, lips] = P.idx[id]; h.dur = lips.length / 30; let t0 = performance.now(); h.level = () => { const t = ctx && h.t0c != null ? ctx.currentTime - h.t0c : (performance.now() - t0) / 1000, i = Math.floor(t * 30); if (i >= lips.length) { h.done = true; return 0; } return i < 0 ? 0 : (lips.charCodeAt(i) - 48) / 9; };
    if (!ctx) return; try { const buf = await ctx.decodeAudioData(P.b.slice(P.o + o, P.o + o + n)); if (h.dead) return; const s = ctx.createBufferSource(); s.buffer = buf; gain.gain.value = save.set.voice; s.connect(gain); h.src = s; h.t0c = ctx.currentTime + 0.02; h.dur = buf.duration; s.onended = () => { h.done = true; }; s.start(h.t0c); } catch { } }); return h; }
