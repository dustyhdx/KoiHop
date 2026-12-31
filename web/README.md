# KoiHop for the web

Three.js version of the game that runs in iPhone Safari and desktop browsers. The Unity project is untouched.

## Run it
Serve this folder with any static server, for example `python3 -m http.server` inside `web/`, then open `index.html`. There is no build step.

## Where things are
| File | What it does |
| --- | --- |
| `src/physics.js`, `src/dualmass.js`, `src/profiles.js` | 120 Hz ports of `KinetaPhysics.cs`, `DualMassSystem.cs` and the four profile assets |
| `src/world.js` | The island heightfield, the four routes (`ROUTES`) and their gaps, walls, poles and checkpoints |
| `src/gfx.js`, `src/scenery.js` | Sky, terrain, water, grass, trees, buildings |
| `src/surface.js` | Noise, normal, roughness and cavity textures baked at load, plus the shared surface shading |
| `src/post.js` | Color grade profiles, bloom, SSAO, motion blur |
| `src/hero.js` | VRM loading, animation, cloth wind, expressions |
| `src/dates.js` | Date places, camera and dialogue |
| `src/game.js`, `src/input.js`, `src/ui.js`, `src/store.js` | Game loop, controls, interface, saves and style scoring |

## Tools
- `python3 tools/build_assets.py [vrm] [voice] [veil]` rebuilds `assets/` and `src/script-data.js` from the Unity project (numpy, Pillow, ffmpeg).
- `node tools/parity.mjs 7 dense` runs the original C# and the JS port side by side (needs mono).
- `node tools/bot.mjs` plays all four routes. Run it after every change to `ROUTES` or the physics.
- `python3 tools/play.py basic|port|finish|dates|touch` drives the page in headless Chrome (server on port 8123).

## Graphics tiers
Set in `applyQuality()` in `src/game.js`. Every row also has its own switch in the phone's settings.

| | Low | Medium | High |
| --- | --- | --- | --- |
| Shadows | 1 small cascade plus blob | 1 cascade | 2 cascades |
| Normal and roughness detail | off | on | on |
| Ambient occlusion | baked | baked | baked plus half-res SSAO |
| Water | sky reflection | sky reflection | mirrored camera |
| Color grade, bloom, light shafts | palette only | on | on |
| Motion blur | speed lines | speed lines | optional, off by default |
| Grass blades / particles | 4,000 / 90 | 11,000 / 170 | 20,000 / 260 |

"Test my phone" in settings measures real frame times on the device. `python3 tools/play.py perf` compares CPU cost and draw calls per tier.

## Sound
Only the voice lines play. Every gameplay moment fires an event, so sound can be added with `game.on('slam', e => ...)`. Names: jump, land, sprintStart, sprintStop, slide, wallRun, wallKick, pole, slam, whip, checkpoint, finish, dateChoice, mode.

## Movement feel

Bunny hopping with air strafing is meant to be the fastest way to travel. Slides, wall runs and poles keep or redirect speed.

| What | Where |
| --- | --- |
| Slide boost, friction, freshness, downhill pull and cap, wall gain, air pickup | `FEEL` at the top of `src/physics.js` (`FEEL.on = false` gives the plain C# rules, which `tools/parity.mjs` uses) |
| How fast she blends into each animation state | `BLEND` at the top of `src/hero.js` |
| Air pose: squash, sprinter arm swing, long legs, strut, soft landing | `airPose()`, `arm()`, `airStep()` and `AIR` (arm angles per heroine) in `src/hero.js`, steered by vertical speed and `landIn()` in `src/game.js` |
| Step rate and stride | `GAIT` in `src/hero.js` (never above `top`, 3.5 steps per second) |
| Relaxed standing arms per heroine | `IDLE` in `src/hero.js` |
| Zoom distances, zoom speed, mobile follow camera | `CAM` in `src/game.js` |
| Hold to hop (touch button only), touch strafe strength | `read()` in `src/input.js` |
| PC jump buffer, 50 ms | `PC_BUFFER` in `src/input.js` (touch uses `K.Buffer`, 120 ms) |
| Mobile or PC: first guess and switching | `guess()`, `finger`, `mouse`, `setTouch()` in `src/input.js` |
| Button size and place | `#k-jump`, `#k-slide`, `#k-pole` in `index.html` |
| Gaps, walls, star times and style targets | `ROUTES` in `src/world.js` |

Animation only reads physics. During wall runs her model is drawn up to 1.2 m closer to the wall than her physics position so hand and feet reach it.
In her model space +X is her LEFT, the opposite of Unity, so lean and roll signs copied from the C# must be flipped.

On mobile the camera direction (`yaw`) and the steering direction (`frame`) are separate. Drag turns both, the follow camera only turns `yaw`, so it can never change strafe speed. On PC they are always the same.

Checks: `node tools/feel.mjs` (balance table), `node tools/bot.mjs` (routes and checkpoint restarts, `PLAIN=1` without speed slides), and
`tools/play.py` with `wallside`, `gait`, `hold`, `hold_port`, `stick`, `stick_port`, `pc`, `modes`, `pcroutes`, `poses`, `ingame`, `pcview`, `air`, `airlong`, `airclose`, `aircheck`, `steps`, `stepsfps`, `idle`, `walk`, `strafe`, `camera`, `shots`, `shots_port`, `auto`. Set `URL=` to compare with an older build on another port.
`PC=1 node tools/bot.mjs` holds the camera level at poles like a PC player. `python3 tools/devices.py` checks the first guess on different devices.
