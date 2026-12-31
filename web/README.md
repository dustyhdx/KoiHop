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
