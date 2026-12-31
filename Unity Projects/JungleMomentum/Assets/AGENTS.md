# JUNGLE MOMENTUM — Unity 6 URP Agent Instructions

## Role & Goal
Build **JUNGLE MOMENTUM** in **Unity 6 (URP)** using C#, Input System, Cinemachine, ProBuilder, **UniVRM (VRM 1.0)**, and **uGUI** (Canvas + TextMeshPro) for the skewed HUD and Visual Novel overlays.
- **Genre:** Comedic 3D physics-driven parkour + jungle dating sim.
- **Aesthetic:** Stylized anime inspired by *Zenless Zone Zero* (100% original characters, art, and UI—no copyrighted IP names or logos). All four characters are clearly adults (college-age / mid-20s or older) in face, height, and build at every mass setting, and fully clothed. Tone is playful, high-energy comedic PG-13.
- **Core Loop:** Walk the Jungle Hub, pick 1 of 4 characters, **play as that character** on their route, clear it fast and stylishly, then play a visual novel date scene reacting to the run.

---

## 1. Reference Files & Tooling Rules
- `Reference/physics.ts` and `Reference/types.ts` sit in the repo root outside `Assets/`. Read both before writing Phase 1 code.
- **Direct CLI Workflow (Unity):** Use `unity command`, `unity eval`, and `unity status` via `com.unity.pipeline` rather than a Unity MCP. Always check Unity Console logs for zero compile/runtime errors after edits.
- **VRoid Character MCP (`vroid`):** Use the connected `vroid` stdio MCP server (running against isolated lab `C:\VRoid-Character-Lab` with `--profile compact`) to author, preview, save, and export all four playable VRM 1.0 characters starting in Phase 2.
- **UI Framework:** Use **uGUI + TextMeshPro** for all HUD, Pause/Mass Lab, Romance Board, and Visual Novel UI (skewed `RectTransform` panels, thick black borders, halftone shaders/materials).
- **Code Quality:** Keep all scripts under `Assets/_JungleMomentum/Scripts/` in clean namespaces (`JungleMomentum.Physics`, `JungleMomentum.Player`, `JungleMomentum.Data`, `JungleMomentum.UI`). Complete files only—no TODOs or stubs.
- **Audio Policy (Silent / FMOD-Ready):** Keep the project completely silent for now—the user will author and wire up all audio via **FMOD** later. **Never** add Unity `AudioSource` components, audio clips, audio mixers, or placeholder audio managers. Instead, expose clean C# events/callbacks on all gameplay transitions (`Jump`, `Land`, `SprintStart`, `SprintStop`, `Wall-Run`, `Wall-Kick`, `Pole Launch`, `Slam-Bounce`, `Inertia Whip`, `Checkpoint`, `Finish`, `Date choices`, and `Hub transitions`) so FMOD events can be bound cleanly later.

---

## 2. Build Order (Stop After Every Phase)
After each phase: compile cleanly in Unity with zero console errors, run the phase's `[CliCommand]` verification script, report briefly, and **stop and wait for playtest feedback**. Apply feedback as targeted edits, not rewrites.

1. **Phase 1 — Movement Core & Grey-Box:** 120 Hz `KinetaPhysics.cs` port, `DualMassSystem.cs`, `CharacterPhysicsProfile` ScriptableObjects (for Solana, Kora, Vexa, Lumi), `JunglePlayerController.cs` (raw mouse look, 3rd-person default + `V` 1st-person toggle, grey-box proxy rig showing live spring follow-through & squash-and-stretch), `[CliCommand("verify-physics")]` parity test, ProBuilder grey-box test arena, and speedometer HUD.
2. **Phase 2 — Solana (VRM 1.0 Kuudere Nun), Route & Scoring:** Install UniVRM 1.0 packages, author **Solana** via `vroid` MCP and export VRM 1.0 into Unity, bind her `Vrm10Instance` to `JunglePlayerController` + `DualMassSystem`, build *Cascading Temple Chutes* (3 sections, 3 checkpoints, Finish Gate—tuned for her bottom-based Slide & Bounce physics), millisecond timer, personal best, split deltas, Chemistry Rank (`C/B/A/S`), and `[CliCommand("verify-routes")]` reach/gap verifier.
3. **Phase 3 — Date Scene, Hub & Romance Board:** Solana's 1 s slow-mo `DATE CLEAR!` camera blend, Visual Novel overlay using her VRM 1.0 expressions (4 rank openers, 3 choices, 3 endings, 4 expressions written in her stoic kuudere voice), walkable Jungle Hub, Romance Board, and JSON `PlayerPrefs`/file persistence.
4. **Phase 4 — Remaining 3 Characters (VRM 1.0) & Routes:** Author **Kora** (bakadere half-cow, top-based Drift Sprinter, *Emerald Canopy Run*), **Vexa** (tsundere adventurer, balanced Juggernaut, *Sunken Monolith Abyss*), and **Lumi** (bokuko college tomboy, minimal-physics Acrobat, *Spire Vine Ascent*) via `vroid` MCP → VRM 1.0 → UniVRM import/bind, plus their 3 routes and bespoke Visual Novel date scenes, all passing `verify-routes`.
5. **Phase 5 — ZZZ Visual Fidelity Pass (`Poiyomi Toon URP`):** Migrate all 4 VRM 1.0 characters' materials from MToon10 to **Poiyomi Toon URP** (preserving original albedo textures, `Vrm10Instance` expressions, and SpringBones) with 2-step cel shadow ramps, inverse-hull ink outlines, stylized hair matcaps/specular highlights, and dual Fresnel rim lighting driven by `_SpringLoad` and speed; add ZZZ action VFX & game feel (anime speed-line overlays `> 18 m/s`, stylized sprint/whip trails, cel-shaded dust/leaf bursts, Slam-Bounce ground-impact rings with subtle 1–2 frame hit-stop/flash); and polish URP lighting/environment (global URP Volume with punchy anime color grading, selective bloom on emissive gates/poles/UI, subtle radial blur/chromatic aberration pulses on Inertia Whip and Slam-Bounce, crisp directional shadows, and stylized anime jungle-temple surfaces with high-contrast urban-pop signage). Keep completely silent with clean FMOD-ready C# gameplay events.

---

## 3. Physics, Input & Camera Spec
- **Timestep:** Fixed 120 Hz (`Time.fixedDeltaTime = 1f / 120f`). Visual transform interpolates position only; mouse look applies immediately in `Update` with zero smoothing.
- **Defaults:** Sensitivity `1.8` (yaw per mouse count = `sensitivity * 0.022°`), horizontal FOV `103` (range `90–115`). Keep audio silent (no Unity audio settings or `AudioSource` components; FMOD will be wired later).
- **Controls (Unity Input System):**
  - `WASD` / `Space`: Move / Jump
  - `Shift`: Hold-to-Sprint (`~1.4x` base run speed with snappier stride cadence, forward lean, and subtle FOV boost)
  - `C`: Crouch & Slide
  - `Q` / `E`: Crouch-lean (`E` or airborne `Space` triggers Speed Pole)
  - `V` / `R` / `H` / `Esc`: Camera toggle / Restart route / Return to Hub / Pause
- **Camera:** **Default to third-person on launch** (behind-the-shoulder Cinemachine chase cam with `CinemachineDeoccluder` instant pull-in / smooth ease-out, subtle sprint/whip `fovPulse`, wall-run `cameraRollDeg`, and `leanOffset`). `V` toggles to first-person (hides character head, adds subtle inertia sway).

---

## 4. Cast, Character Profiles & Dual-Mass Physics
Port `Reference/physics.ts` faithfully into `KinetaPhysics.cs` with an optional `PhysicsModifiers` struct (all multipliers defaulting to `1f`), replacing burst Dash with **Hold-to-Sprint** (`Shift` accelerates smoothly to `1.4x` base speed = `10.5 m/s` and eases back on release) while preserving Quake air-strafing, downhill slide accel (`34 m/s`), wall-runs/kicks, and pole launch clamping to `22 m/s`.

### Character Profiles (`CharacterPhysicsProfile` ScriptableObject)
| Character | Dere / Concept | Physics Distribution | Torso / Glute Mass | Stiffness / Damping | Feedback | Accent | Playstyle & Route |
| --- | --- | --- | --- | --- | --- | --- | --- |
| **Solana** (Slide & Bounce) | Kuudere Nun | **Bottom-based** | `0.7 / 2.0` | `90 / 0.45` | `0.35` | `#FFD000` (Acid Gold) | Lower-body driven; glued downhill slides & huge Slam-Bounces · *Cascading Temple Chutes* |
| **Kora** (Drift Sprinter) | Bakadere Half-Cow | **Top-based** | `1.9 / 0.7` | `70 / 0.28` | `0.35` | `#00E5FF` (Electric Cyan) | Upper-body driven; huge momentum carry, lunges & Inertia Whips · *Emerald Canopy Run* |
| **Vexa** (Juggernaut) | Classic Tsundere Adventurer | **Balanced** | `1.8 / 1.8` | `60 / 0.35` | `0.35` | `#FF2A85` (Hot Magenta) | Evenly balanced heavy top & bottom; unstoppable momentum · *Sunken Monolith Abyss* |
| **Lumi** (Acrobat) | Bokuko College Tomboy | **Minimal / Barely Any** | `0.6 / 0.6` | `140 / 0.70` | `0.10` | `#D4FF00` (Acid Lime) | Featherweight with minimal secondary sway; razor-sharp air-strafes · *Spire Vine Ascent* |

### Character Design, Voice & VRoid Visual Specs
1. **Solana — Kuudere Nun (Adult, mid-20s+, Bottom-Based Physics):**
   - *Personality & Dialogue:* Calm, stoic, and seemingly detached on the outside, treating absurd 30 m/s parkour runs as solemn spiritual discipline—with quiet loyalty, dry deadpan humor, and genuine understated warmth slipping through as Chemistry rises.
   - *Visual Spec:* Curvy, pear/lower-heavy adult silhouette emphasizing her bottom-based physics; straight silver-white hair with soft bangs and chin-length face-framing strands; half-lidded muted crimson eyes; serene faint smile. Sleek black-and-white nun habit: black veil with white trim and white headband, pale collar with a small gold cross, white gloves with dark cuffs, form-fitting dark habit dress with tied side slits layered cleanly over fitted dark undershorts (PG-13 safe during parkour), dark thigh-high stockings, and dark boots.
   - *SpringBone Focus:* Lower habit tails, flowing veil panels, and lower-body follow-through.
2. **Kora — Airhead Bakadere Half-Cow (Adult, mid-20s+, Top-Based Physics, Comedic Anchor):**
   - *Personality & Dialogue:* The funniest of the four. Spacey, clumsy, and unintentionally absurd—casually zoning out mid-sentence, making bizarre bovine detours, or misunderstanding obvious cues. Crucially, she **rarely panics, blushes, or raises her voice**; she delivers complete nonsense with relaxed, unbothered deadpan serenity.
   - *Visual Spec:* Curvy, top-heavy adult half-human, half-cow build emphasizing her upper-torso physics; shaggy chocolate-brown and white two-tone hair; expressive red eyes; small pale curved horns; floppy cow ears (gold hoop earring on right ear); natural brown-and-white bovine spot markings across skin; spotted tufted cow tail; fur-tufted lower legs ending in dark hooves. Olive-green cropped bomber jacket with yellow ribbed cuffs/hem and sleeve zip pocket, dark leather collar with chunky gold cowbell, layered over a fitted athletic top and high-waisted dark streetwear/athletic shorts so she is fully clothed and PG-13 while keeping her spots, tail, and hooves prominent.
   - *SpringBone Focus:* Upper-torso follow-through, chunky cowbell charm, cow ears, shaggy hair tufts, and spotted tail.
3. **Vexa — Classic Tsundere Adventurer (Adult, mid-20s+, Balanced Physics):**
   - *Personality & Dialogue:* Fiery, competitive, prickly, defensive, and sharp-tongued at the start—treating every run like a rivalry she refuses to lose—gradually cracking into fiercely protective, caring, easily flustered affection once trust builds.
   - *Visual Spec:* Original anime brawler/adventurer design (no third-party IP names). Balanced hourglass athletic adult build reflecting equal top-and-bottom mass; long flowing crimson-red hair with a stray ahoge and face-framing strands; dark headband with a gold-trimmed centerpiece; sharp crimson eyes. Open dark charcoal jacket with cream fur-trimmed collar and white double-striped cuffs, cropped white zip-up athletic top, fingerless dark gloves, belted black shorts with layered brown leather straps (plus optional hip scabbard accent), dark thigh-high stockings, and tall brown buttoned leather boots.
   - *SpringBone Focus:* Long crimson hair, ahoge, open jacket tails, and balanced upper/lower follow-through.
4. **Lumi — Bokuko Tomboy College Student (Adult college student, 20s, Minimal Physics):**
   - *Personality & Dialogue:* Boyish, masculine-leaning casual speech ("bro" energy, unpretentious, action-first mindset, zero fuss) and fierce ride-or-die loyalty—contrasted with sudden, disarming flashes of bashfulness and vulnerability whenever romance or genuine compliments enter the conversation.
   - *Visual Spec:* Tall, lean, compact athletic adult college build (explicitly **college streetwear**, never a high-school uniform) with minimal secondary physics excursion; short tousled/spiky brick-red hair with side flips; bright red eyes; energetic smirk. Open emerald-green collegiate jacket/varsity overshirt with rolled-up sleeves over a relaxed white shirt/tee, dark athletic pleated skort layered over black compression spats/bike shorts, and red-and-white low-top canvas sneakers.
   - *SpringBone Focus:* Tight, crisp hair tips and jacket lapels (keep secondary bounce very restrained to match her minimal-physics profile).

### Multipliers
With `u = upperTorsoMass - 1`, `l = glutealMass - 1`, and `T = 1 + 0.25f * u + 0.15f * l`:
- Gravity: `1 + 0.08f * l`
- Downhill slide accel: `1 + 0.35f * l`
- Slide friction: `1 - 0.30f * l`
- Ground accel, Ground friction, Air accel: `1f / T`
- Character model yaw turn rate: `14f / T` rad/s (**never slow or smooth mouse look**).

### 4-Substep Spring-Damper Force Feedback (`DualMassSystem.cs`)
Two point masses (`m = 0.3f * massValue`) against body mass `1`. Run 4 mini-substeps (`subDt = dt / 4f`) after every physics step so high stiffness + low mass stays stable:

~~~csharp
dv = state.Velocity - prevVelocity;
dv.y += gravityAppliedThisStep;
dv = Vector3.ClampMagnitude(dv, 10f);
Vector3 push = Vector3.zero;

foreach (var body in bodies) // upper, lower
{
    body.Vel -= dv;
    float c = 2f * dampingRatio * Mathf.Sqrt(stiffness * body.M);
    float subDt = dt * 0.25f;
    for (int i = 0; i < 4; i++)
    {
        Vector3 force = -(stiffness * body.Offset + c * body.Vel);
        body.Vel += (force / body.M) * subDt;
        body.Offset = Vector3.ClampMagnitude(body.Offset + body.Vel * subDt, 1f);
        push += (stiffness * body.Offset + c * body.Vel) * subDt;
    }
}

push.x *= profile.feedbackStrength; // 0.35 for Solana/Kora/Vexa, 0.10 for Lumi
push.z *= profile.feedbackStrength;
push.y = state.IsGrounded ? 0f : push.y * 0.15f;
// If wall-running, project out push along wallNormal.

state.Velocity += push;
borrowed += push;
Vector3 returned = borrowed * (dt / 0.3f);
state.Velocity -= returned;
borrowed -= returned;
prevVelocity = state.Velocity;
~~~

- Reset offsets, spring velocities, and `borrowed` on restart, respawn, and character swap; zero `borrowed.y` on touchdown.
- **Stop-Adaptive Damping:** When move input is zero or grounded speed drops below `~1.6 m/s`, smoothly ramp `LowerBody` damping up toward near-critical damping so hips settle cleanly within `~0.25–0.35 s` without lingering left-right wobble, while preserving full springy swing at run/sprint speeds.
- **Inertia Whip:** Arms when upper spring lateral offset `> 0.25` in the air (top-heavy profiles) or lower spring lateral offset `> 0.22` during fast grounded/air carves (bottom-heavy profiles); fires within `280 ms` when reversing strafe into the spring overshoot (`0.8 s` cooldown).
- **Slam-Bounce:** After landing with `impactSpeed >= 11 m/s`, jumping within `160 ms` (buffered counts) triggers launch. With `s = Mathf.Clamp01((glutealMass - 0.5f) / 1.5f)`: `vel.y = 8.6f * (1 + 0.6f * s)`, horizontal speed `*= (1 + 0.2f * s)` + shockwave ring VFX (and FMOD-ready C# event callback).

---

## 5. Character Pipeline (`vroid` MCP → VRM 1.0 → Unity 6 URP)
- **UniVRM 1.0 Packages (Required from Phase 2 onward):**
  Install via UPM (`Packages/manifest.json` or Package Manager → *Add package from git URL*):
  - `com.vrmc.gltf`: `https://github.com/vrm-c/UniVRM.git?path=/Packages/UniGLTF#v0.131.5`
  - `com.vrmc.vrm`: `https://github.com/vrm-c/UniVRM.git?path=/Packages/VRM10#v0.131.5`
  - **VRM 1.0 Only:** Never export or import VRM 0.x (VRM 0.x MToon is unsupported in URP and falls back to flat `UniGLTF/UniUnlit`). Verify imported character materials use `VRM10/Universal Render Pipeline/MToon10` during Phases 2–4; in Phase 5, migrate all 4 characters' materials to **Poiyomi Toon URP** while preserving original albedo textures, `Vrm10Instance` expressions, and SpringBones.
- **VRoid MCP Authoring Workflow (`vroid` server):**
  1. Call `list_face_params` and pass its `model_token` as `expected_model` on edits (refresh the token whenever switching models).
  2. Capture multi-angle baselines and verification views with `capture_review` before and after slider, hair, texture, and outfit changes.
  3. Build each character to match Section 4's visual specs (adult proportions reflecting each character's bottom-based / top-based / balanced / minimal silhouette, fully clothed PG-13 outfits, custom textures where needed—such as Solana's nun habit/veil and Kora's bovine spots, horns, ears, cowbell, and tail). Calibrate height *after* hair styling because hair affects live height measurement.
  4. Save an editable backup via `save_as` (e.g., `solana-v1.vroid`), then export **VRM 1.0** via `export_vrm` with a distinct `.vrm` filename and title metadata.
  5. Because the lab isolates file writes inside `C:\VRoid-Character-Lab\saves\`, copy each exported `.vrm` into `Assets/_JungleMomentum/Art/Characters/<Name>/<Name>.vrm` and let Unity import it via UniVRM 1.0.
- **Unity Rig & Expression Binding (`Vrm10Instance`):**
  - Keep `Vrm10Instance`, the Humanoid avatar, and VRM 1.0 SpringBones intact.
  - Drive `DualMassSystem` procedural upper-torso/hip follow-through, volume-preserving squash-and-stretch, and Mass Lab silhouette scaling on clean visual/additive pivots so they complement (never fight) Animator locomotion—scaling upper-body visual amplitude by `upperTorsoMass` and lower-body visual amplitude by `glutealMass` (keeping Lumi's visual sway minimal by default).
  - When toggling `V` into first-person mode, hide the character's head/hair renderers cleanly (via first-person culling layer or `ShadowCastingMode.ShadowsOnly`) so shadows remain intact without clipping the camera.
  - Map the 4 Visual Novel expressions (`Neutral`, `Happy`, `Surprised`, `Annoyed`) to `Vrm10Instance.Runtime.Expression` (`ExpressionKey.Neutral`, `Happy`, `Surprised`, `Angry`) for live 3D Date Scene close-ups and/or bust portraits. Note character-specific restraint: Solana's reactions stay subtle/composed; Kora stays deadpan and unbothered even when `Surprised` or `Annoyed`; Vexa has sharp scowl-to-flustered swings; Lumi shifts from cocky grin to bashful fluster.

---

## 6. ZZZ Art Direction, Visual Fidelity & FMOD Event Hooks (URP)
- **Character Shading (`Poiyomi Toon URP` — Phase 5):** Migrate all 4 VRM 1.0 characters' materials from `VRM10/Universal Render Pipeline/MToon10` to **Poiyomi Toon URP**, preserving original albedo textures, `Vrm10Instance` expressions, and SpringBones. Configure:
  - Crisp 2-step cel shadow ramps
  - Inverse-hull ink outlines
  - Stylized hair matcaps / specular highlights
  - Dual Fresnel rim lighting driven per-frame by Dual-Mass `_SpringLoad` and horizontal speed
- **ZZZ Action VFX & Game Feel (Phase 5):**
  - Anime speed-line screen overlays above `18 m/s`
  - Stylized sprint & Inertia Whip trails
  - Cel-shaded dust and leaf bursts
  - Slam-Bounce ground-impact shockwave rings with a subtle 1–2 frame hit-stop and impact flash
- **URP Lighting & Environment Polish (Phase 5):**
  - Global URP Volume: punchy anime color grading, selective bloom on emissive gates/poles/UI, and subtle radial blur / chromatic aberration pulses on Inertia Whip and Slam-Bounce
  - Crisp directional sunlight shadows with cool hemisphere / warm sun contrast
  - Stylized anime jungle-temple surfaces with high-contrast urban-pop signage (and optional URP `RenderObjects` ink-outline pass for hero environment props)
- **Silhouettes & Motion:** Drive visible torso/hip follow-through and volume-preserving squash-and-stretch (`y *= (1 + s)`, `x,z *= 1 / sqrt(1 + s)`, with `s = Clamp(verticalOffset * 0.25f, -0.35f, 0.35f)`) directly from spring offsets. Mass Lab sliders (`torso/glute 0.5–2.2`, `stiffness 40–200`, `damping 0.2–1.0`, `feedback 0–0.4`, plus visual-only secondary motion) update silhouettes live.
- **Silent / FMOD-Ready Gameplay Events:** Never add Unity `AudioSource` components, audio clips, or placeholder audio managers. Expose clean C# events/callbacks on gameplay transitions so FMOD can bind directly:
  - Movement & Dual-Mass: `Jump`, `Land`, `SprintStart`, `SprintStop`, `Wall-Run`, `Wall-Kick`, `Pole Launch`, `Slam-Bounce`, `Inertia Whip`
  - Route & Date Flow: `Checkpoint`, `Finish`, `Date choices`, `Hub transitions`

---

## 7. Scoring, Date Scenes & Verification Hooks
- **Style Points:** Wall-run `100`, Wall-kick `100`, Pole `150`, Slam-Bounce `250`, Inertia Whip `250`, `+2 m/s` air-strafe gain in one airtime `100`, each second `> 18 m/s` `50`. Three moves within `4 s` adds `200` (`SPEED CHAIN!`). Same wall/pole scores once per `3 s`.
- **Ranks & Endings:** `S` = 100% style target + under par time (`A` = 70%, `B` = 40%, else `C`). `S` + great choice = **S-Rank Soulmate** (3 hearts); bad choice or `C` = **Wipeout Crash Landing** (1 heart); else **Sunset Canopy Hangout** (2 hearts). Practice mode or modified Mass Lab runs are unranked.
- **Required `[CliCommand]` Verification Scripts (in `Assets/_JungleMomentum/Scripts/Editor/`):**
  1. `[CliCommand("verify-physics")]`: Runs identical input sequences through unmodified `1.0`-mass/zero-feedback `KinetaPhysics` vs. reference expectations, plus verifies default flat jump peaks (`~1.2 m` Vexa to `~1.6 m` Lumi) and zero self-accelerating spring drift.
  2. `[CliCommand("verify-routes")]`: Simulates required gaps and rises for each route's character using the real physics + Dual-Mass step function to guarantee 100% completability.

---

## 8. Environment Art Direction (Zero Character Color-Coding)
All world environments—both **JungleHub** and every playable route—must look like cohesive, grounded, handcrafted anime landscapes (think *Genshin Impact* Mondstadt / Cider Lake: interconnected mountain ranges, lush sunlit grassy valleys, terraced cliffs, winding rivers/bays, dense foliage groves, weathered stone masonry, and warm golden-hour lighting).

### Strictly Banned ("AI-Slop" Visual Clutter)
- **Zero character color-coded neon accents in the world:** NEVER place yellow, cyan, magenta, or lime glowing floor edges, road stripes, portal U-bars, glowing roof blocks, neon banners, floating diamonds/crystals, or giant empty rectangular doorway/start frames on terrain, trails, ruins, or courtyards. Character accent colors belong exclusively in crisp 2D UI (HUD / Smartphone / Wipeout graphic layer), NEVER painted as neon trim onto natural rock, grass, or stone architecture.
- **Zero gamey Hub billboards, shrines, or T-posing NPCs:** Delete and never re-add the Romance Chronicle stone kiosk, 4 glowing Shrine Gates, neon banners, floating relic altars/diamonds, or T-posing shrine NPCs in `JungleHub.unity`. The **TAB Smartphone** is the sole launchpad for routes, character profiles, Date replays, and settings.
- **Zero giant flat untextured grey cubes or stretched rock spikes:** Never build distant skylines out of primitive grey cubes, and never stretch a single rock mesh vertically into skinny needles. Compose layered horizons from sculpted Unity Terrain plus broad, grounded `ImportedURP` mountain massifs and cliff clusters.
- **Zero hot-pink or neon Speed Poles:** All Speed Poles across every scene must use dark weathered bronze/iron shafts anchored in carved stone bases with understated warm brushed-brass rings (`URP_Prop_SpeedPole_Bronze`).
- **Zero floating skyways:** Every playable route segment must rest solidly on sculpted terrain, be carved into a natural cliffside, or be supported by grounded stone arches/bridges anchored into both banks.
- **Zero empty flat ocean horizons:** Wrap playable valleys with 360° rolling hills and layered mountain silhouettes receding into soft atmospheric mist.
