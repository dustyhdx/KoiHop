// Runs the same inputs through the C# original (via mono) and the JS port and reports the worst difference.
import fs from 'fs'; import { execSync } from 'child_process';
import { step, createState, prepBox, prepRamp, DT, FEEL } from '../src/physics.js'; import { DualMass } from '../src/dualmass.js'; import { PROFILES, modifiers, springs } from '../src/profiles.js';
FEEL.on = false; // compare against the untouched C# rules
const dir = '/tmp/parity', here = new URL('.', import.meta.url).pathname, src = here + '../../Unity Projects/JungleMomentum/Assets/_JungleMomentum/Scripts';
fs.mkdirSync(dir, { recursive: true });
const A = ['r -8 8 0 40 0 14 z+ 0 0', 'b -8 8 11 14 40 60 0 0', 'r -8 8 60 110 0 14 z- 0 0', 'b 6 8 0 14 115 170 1 0', 'b -8 -6 0 14 115 170 1 0', 'p a 0 0 180 15', 'p b 3 6 205 15', 'b -10 14 3 6 215 250 0 12', 'r -30 -10 210 250 0 8 x- 20 6', 'b 20 22 0 12 150 220 1 15', 'b -40 -30 0 1 -60 60 0 0'];
let seed = +(process.argv[2] || 7); const rnd = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
if (process.argv[3] === 'dense') { // scattered wall-run walls, poles, ramps and decks
  A.length = 0; const q = (a, b) => +(a + rnd() * (b - a)).toFixed(3), Y = () => rnd() < 0.4 ? 0 : q(-80, 80);
  for (let i = 0; i < 90; i++) { const x = q(-110, 110), z = q(-110, 110), h = q(4, 14), l = q(12, 40); if (Math.hypot(x, z + 40) > 5) A.push(`b ${x - 0.7} ${x + 0.7} 0 ${h} ${z - l / 2} ${z + l / 2} 1 ${Y()}`); }
  for (let i = 0; i < 25; i++) A.push(`p p${i} ${q(-110, 110)} 0 ${q(-110, 110)} 12`);
  for (let i = 0; i < 20; i++) { const x = q(-110, 110), z = q(-110, 110); A.push(`r ${x - 5} ${x + 5} ${z - 12} ${z + 12} 0 ${q(2, 8)} ${['x+', 'x-', 'z+', 'z-'][i % 4]} ${Y()} ${i % 3 ? 0 : q(-8, 8)}`); }
}
fs.writeFileSync(dir + '/arena.txt', A.join('\n'));
fs.writeFileSync(dir + '/profiles.txt', Object.entries(PROFILES).map(([k, p]) => k + ' ' + Object.entries(p).map(e => e.join('=')).join(' ')).join('\n'));
const I = []; let yaw = 0, pitch = 0, f = 1, r = 0, c = 0, s = 1, yr = 0;
for (let i = 0; i < 120 * 40; i++) {
  if (i % 60 === 0) { f = rnd() < 0.85 ? 1 : rnd() < 0.5 ? 0 : -1; r = rnd() < 0.5 ? 0 : rnd() < 0.5 ? -1 : 1; c = rnd() < 0.25 ? 1 : 0; s = rnd() < 0.8 ? 1 : 0; yr = (rnd() - 0.5) * (rnd() < 0.3 ? 3 : 0.5); }
  yaw += yr * DT; if (i % 1200 === 0) yaw = i % 2400 ? Math.PI : 0;
  I.push([yaw.toFixed(5), pitch.toFixed(4), f, r, i % 47 === 0 ? 1 : 0, c, s, i % 211 === 0 ? 1 : 0].join(' '));
}
fs.writeFileSync(dir + '/inputs.txt', I.join('\n'));
// mono's compiler predates switch expressions; drop the one label helper that uses them.
fs.writeFileSync(dir + '/Profile.cs', fs.readFileSync(src + '/Data/CharacterPhysicsProfile.cs', 'utf8').replace(/public string GetDistributionLabel\(\)[\s\S]*?\};\s*\}/, ''));
execSync(`mcs -langversion:latest -out:${dir}/p.exe "${here}ParityShim.cs" "${here}Parity.cs" "${src}/Physics/KinetaPhysics.cs" "${src}/Physics/DualMassSystem.cs" ${dir}/Profile.cs 2>&1 | grep -E 'error' || true`, { stdio: 'inherit' });
const cs = execSync(`cd ${dir} && mono p.exe profiles.txt arena.txt inputs.txt`, { maxBuffer: 1e8 }).toString().trim().split('\n').map(l => l.split(' '));
const arena = { floor: true, bounds: { minX: -500, maxX: 500, minZ: -500, maxZ: 500 }, boxes: [], ramps: [], poles: [] };
for (const l of A) { const t = l.split(' '), n = t.map(Number);
  if (t[0] === 'b') arena.boxes.push(prepBox({ minX: n[1], maxX: n[2], minY: n[3], maxY: n[4], minZ: n[5], maxZ: n[6], wall: t[7] === '1', yaw: n[8] }));
  if (t[0] === 'r') arena.ramps.push(prepRamp({ minX: n[1], maxX: n[2], minZ: n[3], maxZ: n[4], baseY: n[5], topY: n[6], dir: t[7], yaw: n[8], bank: n[9] }));
  if (t[0] === 'p') arena.poles.push({ id: t[1], x: n[2], y: n[3], z: n[4], height: n[5] }); }
let k = 0;
for (const [name, p] of Object.entries(PROFILES)) {
  const st = createState({ x: 0, y: 0, z: -40 }), dm = new DualMass(), m = modifiers(p), s2 = springs(p); dm.reset(st.vel, true, s2);
  let worst = 0, first = -1, n = 0, ev = {};
  for (const q of I) { const c = q.split(' ').map(Number); st.yaw = c[0]; st.pitch = c[1];
    const i = { fwd: c[2], right: c[3], jump: c[4] === 1, crouch: c[5] === 1, sprint: c[6] === 1, interact: c[7] === 1 };
    const e = step(st, i, arena, DT, m), d = dm.step(st, i, e, s2, DT); for (const x of ['jump', 'landed', 'slide', 'wallRun', 'wallJump', 'pole']) if (e[x]) ev[x] = (ev[x] || 0) + 1; if (d.whip) ev.whip = (ev.whip || 0) + 1; if (d.slam) ev.slam = (ev.slam || 0) + 1;
    if (++n % 6 === 0) { const w = cs[k++].slice(1).map(Number), diff = Math.hypot(w[0] - st.pos.x, w[1] - st.pos.y, w[2] - st.pos.z); if (diff > 0.05 && first < 0) { first = n; console.log(name, 'diverges at step', n, 'cs', w.join(' '), 'js', st.pos.x.toFixed(3), st.pos.y.toFixed(3), st.pos.z.toFixed(3), st.vel.x.toFixed(3), st.vel.y.toFixed(3), st.vel.z.toFixed(3)); } worst = Math.max(worst, diff); } }
  console.log(name.padEnd(7), 'worst position difference', worst.toFixed(4), 'm over 40 s', JSON.stringify(ev));
}
