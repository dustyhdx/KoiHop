import type { ArenaBox, ArenaRamp, LaunchPad, SpeedPole, Vec3 } from './types';

/**
 * Quake / Source + STRAFTAT + VHOLUME Movement Physics Constants
 * Units: meters, seconds, degrees.
 */
export const PHYSICS = {
  GRAVITY: 22.0,
  BASE_WALK_SPEED: 7.5,
  GROUND_ACCEL: 14.0,
  GROUND_FRICTION: 6.0,
  STOP_SPEED: 1.8,

  // Quake-style air strafing (zero air friction!)
  MAX_AIR_WISH_SPEED: 3.2,
  AIR_ACCEL: 28.0,

  // Jump & responsiveness
  JUMP_FORCE: 8.6,
  COYOTE_TIME: 0.11,
  JUMP_BUFFER_TIME: 0.12,

  // Dash / Boost
  DASH_SPEED: 18.0,
  DASH_COOLDOWN: 0.5,
  DASH_BUFFER_TIME: 0.16,
  DASH_AIR_FLOAT_TIME: 0.14,
  DASH_WALL_STICK_TIME: 0.22,
  DASH_FOV_PULSE: 15.0,

  // Sliding & Crouch-Leaning (STRAFTAT)
  STAND_HEIGHT: 1.8,
  CROUCH_HEIGHT: 0.9,
  STAND_EYE_OFFSET: 1.62,
  CROUCH_EYE_OFFSET: 0.78,
  PLAYER_RADIUS: 0.42,
  SLIDE_ENTRY_MIN_SPEED: 5.8,
  SLIDE_BOOST_SPEED: 14.2,
  SLIDE_FRICTION: 0.95,
  SLIDE_MIN_SPEED: 3.6,
  SLIDE_DOWNHILL_ACCEL: 42.0,
  SLIDE_MAX_SPEED: 34.0,
  CROUCH_WALK_SPEED: 4.2,
  LEAN_ANGLE_DEG: 15.0,
  LEAN_HORIZONTAL_OFFSET: 0.42,

  // Wall-Running & Wall-Jumping
  WALL_DETECT_DIST: 1.0,
  WALL_MIN_SPEED: 5.0,
  WALL_FALL_CLAMP: -1.5,
  WALL_ENTRY_SPEED_MULT: 1.15,
  WALL_JUMP_OUTWARD: 11.5,
  WALL_JUMP_UP: 8.8,
  WALL_TILT_DEG: 12.0,
  WALL_COOLDOWN: 0.24,

  // Kinetic Speed Poles (VHOLUME — 3D directional aim + upward climb)
  POLE_INTERACT_RADIUS: 5.5,
  POLE_SLINGSHOT_MULT: 1.18,
  POLE_SLINGSHOT_MIN_SPEED: 16.5,
  POLE_SLINGSHOT_MAX_SPEED: 22.0,
  POLE_SLINGSHOT_UP: 9.2,
  POLE_SLINGSHOT_UP_ASSIST: 6.2,
  POLE_SLINGSHOT_MAX_UP: 21.0,
  POLE_COOLDOWN: 0.45,
  POLE_CHAIN_DEBOUNCE: 0.08,
} as const;

export interface MovementInput {
  forward: number; // -1 to 1
  right: number; // -1 to 1
  jumpHeld: boolean;
  jumpJustPressed: boolean;
  crouchHeld: boolean;
  crouchJustPressed: boolean;
  dashJustPressed: boolean;
  leanLeft: boolean;
  leanRight: boolean;
  interactJustPressed: boolean; // E key for kinetic poles (Space also triggers near pole)
}

export interface MovementEvents {
  jumped: boolean;
  landed: boolean;
  dashed: boolean;
  slideStarted: boolean;
  wallRunStarted: boolean;
  wallJumped: boolean;
  poleSlingshot: boolean;
  launchPadTriggered: boolean;
  impactSpeed: number;
}

export interface PlayerPhysicsState {
  position: Vec3; // feet center (y = ground level)
  velocity: Vec3;
  yaw: number; // radians, 0 looks toward -Z
  pitch: number; // radians
  grounded: boolean;
  coyoteTimer: number;
  jumpBufferTimer: number;
  capsuleHeight: number;
  eyeHeight: number;
  isSliding: boolean;
  isCrouching: boolean;
  leanDir: -1 | 0 | 1;
  leanOffset: number; // current lateral offset in meters
  cameraRollDeg: number; // current roll in degrees
  dashCooldown: number;
  dashBufferTimer: number;
  dashAirFloatTimer: number;
  wallDashStickTimer: number;
  slideBoostCooldown: number;
  dashFovPulse: number; // 0 to +15 deg, decays smoothly
  isWallRunning: boolean;
  wallNormal: Vec3;
  wallSide: -1 | 0 | 1; // -1 wall on left, +1 wall on right
  wallCooldown: number;
  poleCooldown: number;
  lastPoleId: string | null;
  nearPoleId: string | null;
  slingshotTimer: number;
  peakSpeed: number;
}

export interface ArenaGeometry {
  boundsHalfSize: number;
  boxes: ArenaBox[];
  ramps: ArenaRamp[];
  poles: SpeedPole[];
  launchPads: LaunchPad[];
  /** Defaults true (flat y=0 floor plane). Set false for parkour courses over a void. */
  hasFloorPlane?: boolean;
  /** Defaults true (perimeter walls are wall-runnable). Set false for open-void parkour courses. */
  wallRunnableBounds?: boolean;
  /** Optional rectangular world bounds overriding symmetric +/- boundsHalfSize. */
  boundsRect?: { minX: number; maxX: number; minZ: number; maxZ: number };
}

export function createInitialPlayerState(spawnPos: Vec3 = { x: 0, y: 0, z: 18 }, yaw = 0): PlayerPhysicsState {
  return {
    position: { ...spawnPos },
    velocity: { x: 0, y: 0, z: 0 },
    yaw,
    pitch: 0,
    grounded: true,
    coyoteTimer: PHYSICS.COYOTE_TIME,
    jumpBufferTimer: 0,
    capsuleHeight: PHYSICS.STAND_HEIGHT,
    eyeHeight: PHYSICS.STAND_EYE_OFFSET,
    isSliding: false,
    isCrouching: false,
    leanDir: 0,
    leanOffset: 0,
    cameraRollDeg: 0,
    dashCooldown: 0,
    dashBufferTimer: 0,
    dashAirFloatTimer: 0,
    wallDashStickTimer: 0,
    slideBoostCooldown: 0,
    dashFovPulse: 0,
    isWallRunning: false,
    wallNormal: { x: 0, y: 0, z: 0 },
    wallSide: 0,
    wallCooldown: 0,
    poleCooldown: 0,
    lastPoleId: null,
    nearPoleId: null,
    slingshotTimer: 0,
    peakSpeed: 0,
  };
}

export function horizontalSpeed(v: Vec3): number {
  return Math.hypot(v.x, v.z);
}

/**
 * Compute normalized wish direction on XZ plane from yaw & WASD input.
 * In Three.js right-handed coordinates: yaw = 0 faces (0, 0, -1).
 */
export function computeWishDir(yaw: number, forward: number, right: number): { x: number; z: number; mag: number } {
  const fwdX = -Math.sin(yaw);
  const fwdZ = -Math.cos(yaw);
  const rightX = Math.cos(yaw);
  const rightZ = -Math.sin(yaw);

  const wx = fwdX * forward + rightX * right;
  const wz = fwdZ * forward + rightZ * right;
  const mag = Math.hypot(wx, wz);
  if (mag < 1e-6) {
    return { x: 0, z: 0, mag: 0 };
  }
  return { x: wx / mag, z: wz / mag, mag: Math.min(mag, 1) };
}

/**
 * Quake/Source Ground Friction
 */
export function applyGroundFriction(vel: Vec3, friction: number, dt: number): void {
  const speed = horizontalSpeed(vel);
  if (speed < 0.001) {
    vel.x = 0;
    vel.z = 0;
    return;
  }
  const control = speed < PHYSICS.STOP_SPEED ? PHYSICS.STOP_SPEED : speed;
  const drop = control * friction * dt;
  const newSpeed = Math.max(speed - drop, 0);
  const scale = newSpeed / speed;
  vel.x *= scale;
  vel.z *= scale;
}

/**
 * Quake/Source Ground Acceleration
 */
export function accelerateGround(
  vel: Vec3,
  wishDirX: number,
  wishDirZ: number,
  wishSpeed: number,
  accel: number,
  dt: number
): void {
  const currentSpeed = vel.x * wishDirX + vel.z * wishDirZ;
  const addSpeed = wishSpeed - currentSpeed;
  if (addSpeed <= 0) return;
  let accelSpeed = accel * wishSpeed * dt;
  if (accelSpeed > addSpeed) accelSpeed = addSpeed;
  vel.x += wishDirX * accelSpeed;
  vel.z += wishDirZ * accelSpeed;
}

/**
 * Quake/Source Air Acceleration (exact formula requested):
 *   wish_speed = clamp(wish_speed, 0, max_air_wish_speed)
 *   current_speed = velocity.dot(wish_dir)
 *   add_speed = wish_speed - current_speed
 *   if add_speed > 0:
 *       velocity += wish_dir * min(add_speed, air_acceleration * wish_speed * delta)
 * Zero air friction!
 */
export function accelerateAir(
  vel: Vec3,
  wishDirX: number,
  wishDirZ: number,
  wishSpeed: number,
  dt: number
): void {
  const clampedWish = Math.min(Math.max(wishSpeed, 0), PHYSICS.MAX_AIR_WISH_SPEED);
  const currentSpeed = vel.x * wishDirX + vel.z * wishDirZ;
  const addSpeed = clampedWish - currentSpeed;
  if (addSpeed <= 0) return;
  const accelSpeed = Math.min(addSpeed, PHYSICS.AIR_ACCEL * clampedWish * dt);
  vel.x += wishDirX * accelSpeed;
  vel.z += wishDirZ * accelSpeed;
}

/**
 * Evaluate exact ramp surface height & slope vector at (x, z) clamped to the ramp's XZ bounds.
 */
function evaluateRampSurface(
  r: ArenaRamp,
  x: number,
  z: number
): { y: number; downX: number; downZ: number; slopeSin: number } {
  let t = 0;
  let run = 1;
  let downX = 0;
  let downZ = 0;
  if (r.riseDir === '+x') {
    run = r.maxX - r.minX;
    t = (x - r.minX) / run;
    downX = -1;
  } else if (r.riseDir === '-x') {
    run = r.maxX - r.minX;
    t = (r.maxX - x) / run;
    downX = 1;
  } else if (r.riseDir === '+z') {
    run = r.maxZ - r.minZ;
    t = (z - r.minZ) / run;
    downZ = -1;
  } else {
    run = r.maxZ - r.minZ;
    t = (r.maxZ - z) / run;
    downZ = 1;
  }
  t = Math.min(Math.max(t, 0), 1);
  const rise = r.topY - r.baseY;
  const y = r.baseY + t * rise;
  const slopeSin = rise / Math.hypot(run, rise);
  return { y, downX, downZ, slopeSin };
}

/**
 * Evaluate ramp height and downhill slope vector at (x, z) if inside a ramp.
 */
export function sampleRampAt(
  x: number,
  z: number,
  ramps: ArenaRamp[]
): { y: number; downX: number; downZ: number; slopeSin: number } | null {
  let best: { y: number; downX: number; downZ: number; slopeSin: number } | null = null;
  for (let i = 0; i < ramps.length; i++) {
    const r = ramps[i];
    if (x < r.minX || x > r.maxX || z < r.minZ || z > r.maxZ) continue;
    const surf = evaluateRampSurface(r, x, z);
    if (!best || surf.y > best.y) {
      best = surf;
    }
  }
  return best;
}

/**
 * Sample the highest climbable ramp surface overlapped by the player's foot cylinder.
 */
function sampleRampForVertical(
  x: number,
  z: number,
  radius: number,
  footY: number,
  climbMargin: number,
  ramps: ArenaRamp[]
): { y: number; downX: number; downZ: number; slopeSin: number } | null {
  let best: { y: number; downX: number; downZ: number; slopeSin: number } | null = null;
  for (let i = 0; i < ramps.length; i++) {
    const r = ramps[i];
    if (x + radius <= r.minX || x - radius >= r.maxX || z + radius <= r.minZ || z - radius >= r.maxZ) {
      continue;
    }
    const clampedX = Math.max(r.minX, Math.min(x, r.maxX));
    const clampedZ = Math.max(r.minZ, Math.min(z, r.maxZ));
    const surf = evaluateRampSurface(r, clampedX, clampedZ);
    if (footY < surf.y - climbMargin) continue;
    if (!best || surf.y > best.y) {
      best = surf;
    }
  }
  return best;
}

/**
 * Check if standing up (height 1.8m) is obstructed by a ceiling / low concrete barrier.
 */
function hasCeilingClearance(pos: Vec3, boxes: ArenaBox[]): boolean {
  const r = PHYSICS.PLAYER_RADIUS * 0.9;
  const headY = pos.y + PHYSICS.STAND_HEIGHT;
  for (let i = 0; i < boxes.length; i++) {
    const b = boxes[i];
    if (pos.x + r > b.minX && pos.x - r < b.maxX && pos.z + r > b.minZ && pos.z - r < b.maxZ) {
      if (b.minY >= pos.y + 0.5 && b.minY < headY) {
        return false;
      }
    }
  }
  return true;
}

/**
 * Probe a single horizontal direction (dirX, dirZ) from player center for a wall-runnable surface.
 */
function probeWallDirection(
  pos: Vec3,
  dirX: number,
  dirZ: number,
  probeY: number,
  dist: number,
  boxes: ArenaBox[],
  boundsHalfSize: number,
  wallRunnableBounds: boolean
): Vec3 | null {
  const px = pos.x + dirX * dist;
  const pz = pos.z + dirZ * dist;

  if (wallRunnableBounds) {
    if (px >= boundsHalfSize) return { x: -1, y: 0, z: 0 };
    if (px <= -boundsHalfSize) return { x: 1, y: 0, z: 0 };
    if (pz >= boundsHalfSize) return { x: 0, y: 0, z: -1 };
    if (pz <= -boundsHalfSize) return { x: 0, y: 0, z: 1 };
  }

  for (let i = 0; i < boxes.length; i++) {
    const b = boxes[i];
    if (!b.wallRunnable) continue;
    if (probeY < b.minY + 0.2 || probeY > b.maxY - 0.1) continue;
    if (px >= b.minX && px <= b.maxX && pz >= b.minZ && pz <= b.maxZ) {
      const dxMin = Math.abs(pos.x - b.minX);
      const dxMax = Math.abs(pos.x - b.maxX);
      const dzMin = Math.abs(pos.z - b.minZ);
      const dzMax = Math.abs(pos.z - b.maxZ);
      const minD = Math.min(dxMin, dxMax, dzMin, dzMax);
      if (minD === dxMin) return { x: -1, y: 0, z: 0 };
      if (minD === dxMax) return { x: 1, y: 0, z: 0 };
      if (minD === dzMin) return { x: 0, y: 0, z: -1 };
      return { x: 0, y: 0, z: 1 };
    }
  }
  return null;
}

/**
 * Detect nearby wall-runnable wall to the player's left or right,
 * plus fallback along the active wall's inward normal so head-turns never detach a wall-run.
 */
function detectWallRunSurface(
  pos: Vec3,
  yaw: number,
  capsuleHeight: number,
  boxes: ArenaBox[],
  boundsHalfSize: number,
  wallRunnableBounds = true,
  prevWallNormal: Vec3 | null = null,
  prevWallSide: -1 | 0 | 1 = 0
): { side: -1 | 1; normal: Vec3 } | null {
  const rightX = Math.cos(yaw);
  const rightZ = -Math.sin(yaw);
  const probeY = pos.y + capsuleHeight * 0.55;
  const dist = PHYSICS.PLAYER_RADIUS + PHYSICS.WALL_DETECT_DIST;

  // Check right (+1) then left (-1) perpendicular to camera yaw
  const sides: (-1 | 1)[] = [1, -1];
  for (const side of sides) {
    const normal = probeWallDirection(
      pos,
      rightX * side,
      rightZ * side,
      probeY,
      dist,
      boxes,
      boundsHalfSize,
      wallRunnableBounds
    );
    if (normal) return { side, normal };
  }

  // Fallback while already wall-running: probe directly into the active wall normal
  // so looking slightly toward the next platform or dashing along the wall never drops contact!
  if (prevWallNormal && (prevWallNormal.x !== 0 || prevWallNormal.z !== 0)) {
    const normal = probeWallDirection(
      pos,
      -prevWallNormal.x,
      -prevWallNormal.z,
      probeY,
      dist + 0.12,
      boxes,
      boundsHalfSize,
      wallRunnableBounds
    );
    if (normal) {
      const rightDotWall = rightX * -normal.x + rightZ * -normal.z;
      const side: -1 | 1 =
        Math.abs(rightDotWall) > 0.12 ? (rightDotWall >= 0 ? 1 : -1) : prevWallSide === -1 ? -1 : 1;
      return { side, normal };
    }
  }

  return null;
}

/**
 * Find closest interactable Kinetic Speed Pole within slingshot range.
 */
function findNearestPole(pos: Vec3, poles: SpeedPole[]): SpeedPole | null {
  let closest: SpeedPole | null = null;
  let bestDistSq = PHYSICS.POLE_INTERACT_RADIUS * PHYSICS.POLE_INTERACT_RADIUS;
  for (let i = 0; i < poles.length; i++) {
    const p = poles[i];
    if (pos.y < p.y - 3.5 || pos.y > p.y + p.height + 3.5) continue;
    const dx = pos.x - p.x;
    const dz = pos.z - p.z;
    const dSq = dx * dx + dz * dz;
    if (dSq < bestDistSq) {
      bestDistSq = dSq;
      closest = p;
    }
  }
  return closest;
}

/**
 * Step the custom Quake/Source + STRAFTAT + VHOLUME player controller by dt seconds.
 */
export function stepPlayerPhysics(
  state: PlayerPhysicsState,
  input: MovementInput,
  arena: ArenaGeometry,
  rawDt: number
): MovementEvents {
  const dt = Math.min(Math.max(rawDt, 0.0001), 0.05);
  const events: MovementEvents = {
    jumped: false,
    landed: false,
    dashed: false,
    slideStarted: false,
    wallRunStarted: false,
    wallJumped: false,
    poleSlingshot: false,
    launchPadTriggered: false,
    impactSpeed: 0,
  };

  // Cooldowns & timers
  state.dashCooldown = Math.max(0, state.dashCooldown - dt);
  state.dashAirFloatTimer = Math.max(0, state.dashAirFloatTimer - dt);
  state.wallDashStickTimer = Math.max(0, state.wallDashStickTimer - dt);
  state.slideBoostCooldown = Math.max(0, state.slideBoostCooldown - dt);
  state.wallCooldown = Math.max(0, state.wallCooldown - dt);
  state.poleCooldown = Math.max(0, state.poleCooldown - dt);
  state.slingshotTimer = Math.max(0, state.slingshotTimer - dt);
  state.dashFovPulse = state.dashFovPulse * Math.exp(-7.5 * dt);
  if (state.dashFovPulse < 0.05) state.dashFovPulse = 0;

  if (input.dashJustPressed) {
    state.dashBufferTimer = PHYSICS.DASH_BUFFER_TIME;
  } else {
    state.dashBufferTimer = Math.max(0, state.dashBufferTimer - dt);
  }

  if (input.jumpJustPressed) {
    state.jumpBufferTimer = PHYSICS.JUMP_BUFFER_TIME;
  } else {
    state.jumpBufferTimer = Math.max(0, state.jumpBufferTimer - dt);
  }

  if (state.grounded) {
    state.coyoteTimer = PHYSICS.COYOTE_TIME;
  } else {
    state.coyoteTimer = Math.max(0, state.coyoteTimer - dt);
  }

  const wish = computeWishDir(state.yaw, input.forward, input.right);
  const prevSpeed = horizontalSpeed(state.velocity);

  // 1. Speed Poles / Kinetic Rails (VHOLUME — 3D directional launch along yaw + pitch!)
  const nearPole = findNearestPole(state.position, arena.poles);
  state.nearPoleId = nearPole ? nearPole.id : null;
  const samePoleReady = state.poleCooldown <= 0;
  const differentPoleReady =
    nearPole !== null &&
    nearPole.id !== state.lastPoleId &&
    state.poleCooldown <= PHYSICS.POLE_COOLDOWN - PHYSICS.POLE_CHAIN_DEBOUNCE;
  const poleReady = samePoleReady || differentPoleReady;
  // Never steal Space from an active wall-run (E always activates a pole explicitly)
  const wantsPole =
    input.interactJustPressed ||
    ((input.jumpJustPressed || state.jumpBufferTimer > 0) && !state.grounded && !state.isWallRunning);

  if (nearPole && poleReady && wantsPole) {
    // 3D look vector: aiming upward directs momentum steeply upward to climb elevated catwalks!
    const cosPitch = Math.cos(state.pitch);
    const aimX = -Math.sin(state.yaw) * cosPitch;
    const aimY = Math.sin(state.pitch);
    const aimZ = -Math.cos(state.yaw) * cosPitch;

    const launchSpeed = Math.min(
      PHYSICS.POLE_SLINGSHOT_MAX_SPEED,
      Math.max(prevSpeed * PHYSICS.POLE_SLINGSHOT_MULT, PHYSICS.POLE_SLINGSHOT_MIN_SPEED)
    );
    state.velocity.x = aimX * launchSpeed;
    state.velocity.z = aimZ * launchSpeed;

    // 3D vertical launch scales directly with look pitch (upward climbs steeply, downward drops onto pads)
    const minUp = state.pitch >= -0.05 ? PHYSICS.POLE_SLINGSHOT_UP : 3.5;
    const directedUp = aimY * launchSpeed + PHYSICS.POLE_SLINGSHOT_UP_ASSIST;
    state.velocity.y = Math.min(PHYSICS.POLE_SLINGSHOT_MAX_UP, Math.max(directedUp, minUp));

    state.grounded = false;
    state.isSliding = false;
    state.isWallRunning = false;
    state.coyoteTimer = 0;
    state.jumpBufferTimer = 0;
    state.poleCooldown = PHYSICS.POLE_COOLDOWN;
    state.lastPoleId = nearPole.id;
    state.slingshotTimer = 0.45;
    state.dashFovPulse = Math.max(state.dashFovPulse, PHYSICS.DASH_FOV_PULSE * 1.15);
    events.poleSlingshot = true;
  }

  // 2. Dash / Boost (buffered 160ms, 18 m/s burst, wall-tangent-aware so wall-runs never drop!)
  if (state.dashBufferTimer > 0 && state.dashCooldown <= 0) {
    let dirX = wish.mag > 0 ? wish.x : -Math.sin(state.yaw);
    let dirZ = wish.mag > 0 ? wish.z : -Math.cos(state.yaw);
    const burstSpeed = Math.max(PHYSICS.DASH_SPEED, prevSpeed * 1.15);

    // Check if actively wall-running or brushing a wall-runnable wall in mid-air
    const activeWall = state.isWallRunning
      ? { normal: state.wallNormal, side: state.wallSide }
      : !state.grounded && state.wallCooldown <= 0
        ? detectWallRunSurface(
            state.position,
            state.yaw,
            state.capsuleHeight,
            arena.boxes,
            arena.boundsHalfSize,
            arena.wallRunnableBounds !== false
          )
        : null;

    let wallDashed = false;
    if (activeWall && (activeWall.normal.x !== 0 || activeWall.normal.z !== 0)) {
      const wn = activeWall.normal;
      const dirDotN = dirX * wn.x + dirZ * wn.z;
      const wishDotN = wish.mag > 0 ? wish.x * wn.x + wish.z * wn.z : 0;
      // Only detach from the wall if the player is deliberately strafing/aiming sharply away from it
      const intentionallyDetaching = dirDotN > 0.78 && wishDotN > 0.55;

      if (!intentionallyDetaching) {
        // Project dash direction cleanly onto the wall tangent so wall-dashing rockets ALONG the wall!
        let tanX = dirX - wn.x * dirDotN;
        let tanZ = dirZ - wn.z * dirDotN;
        let tanLen = Math.hypot(tanX, tanZ);
        if (tanLen < 0.2) {
          // Looking almost straight into the wall: inherit current travel tangent along wall
          const velDotN = state.velocity.x * wn.x + state.velocity.z * wn.z;
          tanX = state.velocity.x - wn.x * velDotN;
          tanZ = state.velocity.z - wn.z * velDotN;
          tanLen = Math.hypot(tanX, tanZ);
        }
        if (tanLen < 0.05) {
          // Final fallback: camera forward projected onto wall
          const fwdX = -Math.sin(state.yaw);
          const fwdZ = -Math.cos(state.yaw);
          const fDot = fwdX * wn.x + fwdZ * wn.z;
          tanX = fwdX - wn.x * fDot;
          tanZ = fwdZ - wn.z * fDot;
          tanLen = Math.hypot(tanX, tanZ);
        }
        if (tanLen >= 0.05) {
          dirX = tanX / tanLen;
          dirZ = tanZ / tanLen;
          wallDashed = true;
        }
      }
    }

    state.velocity.x = dirX * burstSpeed;
    state.velocity.z = dirZ * burstSpeed;
    if (wallDashed) {
      // Keep player firmly on the wall with a small anti-drop upward lift
      state.velocity.y = Math.max(state.velocity.y, 2.4);
      state.wallDashStickTimer = PHYSICS.DASH_WALL_STICK_TIME;
    } else if (!state.grounded) {
      // Crisp air-dash lift + brief low-gravity glide so gaps & wall entries connect reliably
      state.velocity.y = Math.max(state.velocity.y, 2.2);
      state.dashAirFloatTimer = PHYSICS.DASH_AIR_FLOAT_TIME;
    }

    state.dashBufferTimer = 0;
    state.dashCooldown = PHYSICS.DASH_COOLDOWN;
    state.dashFovPulse = PHYSICS.DASH_FOV_PULSE;
    events.dashed = true;
  }

  // 3. Crouch / Slide state & capsule height (1.8m <-> 0.9m)
  const wantsCrouch = input.crouchHeld;
  const canStand = hasCeilingClearance(state.position, arena.boxes);
  const rampUnderFeet = sampleRampAt(state.position.x, state.position.z, arena.ramps);
  const movingDownhillOnRamp =
    rampUnderFeet !== null &&
    (state.velocity.x * rampUnderFeet.downX + state.velocity.z * rampUnderFeet.downZ >= -0.25 ||
      wish.x * rampUnderFeet.downX + wish.z * rampUnderFeet.downZ > 0.15);
  const postDashSpeed = horizontalSpeed(state.velocity);

  if (wantsCrouch || !canStand) {
    if (
      state.grounded &&
      !state.isSliding &&
      ((!state.isCrouching && postDashSpeed >= PHYSICS.SLIDE_ENTRY_MIN_SPEED) ||
        (wantsCrouch && events.dashed && postDashSpeed >= PHYSICS.SLIDE_MIN_SPEED) ||
        (wantsCrouch && movingDownhillOnRamp && postDashSpeed >= 2.0))
    ) {
      state.isSliding = true;
      events.slideStarted = true;
      // Convert velocity into low-friction forward slide vector (preserve momentum if already faster)
      const dirX = postDashSpeed > 0.1 ? state.velocity.x / postDashSpeed : -Math.sin(state.yaw);
      const dirZ = postDashSpeed > 0.1 ? state.velocity.z / postDashSpeed : -Math.cos(state.yaw);
      const slideSpeed =
        state.slideBoostCooldown <= 0
          ? Math.min(PHYSICS.SLIDE_MAX_SPEED, Math.max(postDashSpeed * 1.12, PHYSICS.SLIDE_BOOST_SPEED))
          : postDashSpeed;
      state.velocity.x = dirX * slideSpeed;
      state.velocity.z = dirZ * slideSpeed;
      state.slideBoostCooldown = 0.35;
    }
    state.isCrouching = true;
    state.capsuleHeight = PHYSICS.CROUCH_HEIGHT;
  } else {
    state.isCrouching = false;
    state.isSliding = false;
    state.capsuleHeight = PHYSICS.STAND_HEIGHT;
  }

  // Stop sliding if speed drops too low or airborne (keep active if accelerating downhill on a ramp)
  if (
    state.isSliding &&
    (!state.grounded || (!movingDownhillOnRamp && horizontalSpeed(state.velocity) < PHYSICS.SLIDE_MIN_SPEED))
  ) {
    state.isSliding = false;
  }

  // 4. Crouch-Leaning / Wiggling (Q / E while crouching or sliding)
  let targetLean: -1 | 0 | 1 = 0;
  if (state.isCrouching || state.isSliding) {
    if (input.leanLeft && !input.leanRight) targetLean = -1;
    else if (input.leanRight && !input.leanLeft) targetLean = 1;
  }
  state.leanDir = targetLean;
  const targetLeanOffset = targetLean * PHYSICS.LEAN_HORIZONTAL_OFFSET;
  state.leanOffset += (targetLeanOffset - state.leanOffset) * (1 - Math.exp(-16 * dt));

  // 5. Wall-Running detection (in air)
  const wasWallRunning = state.isWallRunning;
  const prevWallNormal = wasWallRunning ? state.wallNormal : null;
  const prevWallSide = wasWallRunning ? state.wallSide : 0;
  state.isWallRunning = false;
  state.wallSide = 0;

  if (!state.grounded && state.wallCooldown <= 0 && !state.isCrouching) {
    const wallHit = detectWallRunSurface(
      state.position,
      state.yaw,
      state.capsuleHeight,
      arena.boxes,
      arena.boundsHalfSize,
      arena.wallRunnableBounds !== false,
      prevWallNormal,
      prevWallSide
    );
    const hSpeed = horizontalSpeed(state.velocity);
    if (wallHit && hSpeed >= PHYSICS.WALL_MIN_SPEED && (input.forward >= 0 || state.wallDashStickTimer > 0)) {
      // Project velocity along wall tangent
      const dotN = state.velocity.x * wallHit.normal.x + state.velocity.z * wallHit.normal.z;
      const tanX = state.velocity.x - wallHit.normal.x * dotN;
      const tanZ = state.velocity.z - wallHit.normal.z * dotN;
      const tanLen = Math.hypot(tanX, tanZ);
      if (tanLen >= PHYSICS.WALL_MIN_SPEED * 0.65) {
        state.isWallRunning = true;
        state.wallNormal = wallHit.normal;
        state.wallSide = wallHit.side;

        if (!wasWallRunning) {
          events.wallRunStarted = true;
          // +15% forward speed boost along wall on entry
          const boosted = Math.max(tanLen * PHYSICS.WALL_ENTRY_SPEED_MULT, 11.5);
          state.velocity.x = (tanX / tanLen) * boosted;
          state.velocity.z = (tanZ / tanLen) * boosted;
        } else if (dotN > 0 && (state.wallDashStickTimer > 0 || dotN < 4.5)) {
          // Prevent accidental outward drift while running or dashing along a wall
          state.velocity.x = tanX;
          state.velocity.z = tanZ;
        }

        // Lock vertical fall rate to -1.5 m/s
        if (state.velocity.y < PHYSICS.WALL_FALL_CLAMP) {
          state.velocity.y = PHYSICS.WALL_FALL_CLAMP;
        }
      }
    }
  }

  // 6. Jump / Wall-Jump execution
  if (state.jumpBufferTimer > 0) {
    if (state.isWallRunning) {
      // Wall-kick: velocity += wall_normal * wall_jump_force + UP * jump_force
      state.velocity.x += state.wallNormal.x * PHYSICS.WALL_JUMP_OUTWARD;
      state.velocity.z += state.wallNormal.z * PHYSICS.WALL_JUMP_OUTWARD;
      state.velocity.y = PHYSICS.WALL_JUMP_UP;
      state.isWallRunning = false;
      state.wallDashStickTimer = 0;
      state.wallCooldown = PHYSICS.WALL_COOLDOWN;
      state.jumpBufferTimer = 0;
      state.coyoteTimer = 0;
      state.dashFovPulse = Math.max(state.dashFovPulse, 6.0);
      events.wallJumped = true;
    } else if (state.coyoteTimer > 0) {
      state.velocity.y = PHYSICS.JUMP_FORCE;
      state.grounded = false;
      state.isSliding = false;
      state.coyoteTimer = 0;
      state.jumpBufferTimer = 0;
      events.jumped = true;
    }
  }

  // 7. Ground / Slide / Air Horizontal Acceleration
  const rampSample = sampleRampAt(state.position.x, state.position.z, arena.ramps);

  if (state.grounded) {
    if (state.isSliding) {
      // Check if actively sliding downhill on a ramp -> frictionless gravity acceleration!
      const downDot = rampSample
        ? state.velocity.x * rampSample.downX + state.velocity.z * rampSample.downZ
        : -1;
      const isDownhillSlide = rampSample !== null && downDot >= -0.5;

      if (isDownhillSlide && rampSample) {
        const boost = PHYSICS.SLIDE_DOWNHILL_ACCEL * Math.max(rampSample.slopeSin, 0.18) * dt;
        state.velocity.x += rampSample.downX * boost;
        state.velocity.z += rampSample.downZ * boost;
        // Clamp runaway speed cleanly so high-speed downhill slides remain controllable
        const newSpd = horizontalSpeed(state.velocity);
        if (newSpd > PHYSICS.SLIDE_MAX_SPEED) {
          const clampScale = PHYSICS.SLIDE_MAX_SPEED / newSpd;
          state.velocity.x *= clampScale;
          state.velocity.z *= clampScale;
        }
      } else if (!events.dashed) {
        // Flat or uphill ground slide: gentle low friction (skip on dash frame)
        applyGroundFriction(state.velocity, PHYSICS.SLIDE_FRICTION, dt);
      }

      if (wish.mag > 0) {
        accelerateGround(state.velocity, wish.x, wish.z, 4.0, 4.5, dt);
      }
    } else {
      if (!events.dashed) {
        applyGroundFriction(state.velocity, PHYSICS.GROUND_FRICTION, dt);
      }
      const maxGroundSpeed = state.isCrouching ? PHYSICS.CROUCH_WALK_SPEED : PHYSICS.BASE_WALK_SPEED;
      if (wish.mag > 0) {
        accelerateGround(state.velocity, wish.x, wish.z, maxGroundSpeed * wish.mag, PHYSICS.GROUND_ACCEL, dt);
      }
    }
  } else {
    // Quake-style air strafing (ZERO air friction)
    if (wish.mag > 0) {
      accelerateAir(state.velocity, wish.x, wish.z, PHYSICS.BASE_WALK_SPEED * wish.mag, dt);
    }
    // Gravity (reduced while wall-running or during brief post-air-dash float)
    const grav = state.isWallRunning
      ? PHYSICS.GRAVITY * 0.28
      : state.dashAirFloatTimer > 0
        ? PHYSICS.GRAVITY * 0.35
        : PHYSICS.GRAVITY;
    state.velocity.y -= grav * dt;
    if (state.isWallRunning && state.velocity.y < PHYSICS.WALL_FALL_CLAMP) {
      state.velocity.y = PHYSICS.WALL_FALL_CLAMP;
    }
  }

  // 8. Integrate Position & Resolve Collisions (Boxes + Ramps + Arena Bounds)
  const wasGrounded = state.grounded;
  const prevVy = state.velocity.y;

  // Apply lateral lean offset into collision check coordinate
  const rightX = Math.cos(state.yaw);
  const rightZ = -Math.sin(state.yaw);

  // Move X, Y, Z with micro sub-steps whenever moving fast (> 0.28m/frame) so high-speed
  // dashes, slides, and jumps NEVER tunnel through steep ramps, thin walls, or ceilings.
  const hMove = horizontalSpeed(state.velocity) * dt;
  const vMove = Math.abs(state.velocity.y) * dt;
  const maxMove = Math.max(hMove, vMove);
  const steps = maxMove > 0.28 ? Math.min(6, Math.ceil(maxMove / 0.26)) : 1;
  const subDt = dt / steps;

  for (let s = 0; s < steps; s++) {
    state.position.x += state.velocity.x * subDt;
    state.position.z += state.velocity.z * subDt;
    resolveHorizontalCollisions(state, arena, rightX * state.leanOffset, rightZ * state.leanOffset);
    state.position.y += state.velocity.y * subDt;
    resolveVerticalCollisions(state, arena);
  }

  // Touchdown into Slide: holding crouch mid-air OR jumping out of a slide into another slide
  // immediately enters a low-friction slide on contact, preserving 100% of air momentum!
  if (!wasGrounded && state.grounded && wantsCrouch) {
    const landSpeed = horizontalSpeed(state.velocity);
    const landRamp = sampleRampAt(state.position.x, state.position.z, arena.ramps);
    const landDownhill =
      landRamp !== null &&
      (state.velocity.x * landRamp.downX + state.velocity.z * landRamp.downZ >= -0.25 ||
        wish.x * landRamp.downX + wish.z * landRamp.downZ > 0.15);

    if (landSpeed >= PHYSICS.SLIDE_MIN_SPEED || (landDownhill && landSpeed >= 1.5)) {
      state.isSliding = true;
      state.isCrouching = true;
      state.capsuleHeight = PHYSICS.CROUCH_HEIGHT;
      events.slideStarted = true;

      // Keep FULL incoming momentum (and smoothly top up to SLIDE_BOOST_SPEED when chaining fast slides)
      if (state.slideBoostCooldown <= 0 && landSpeed >= PHYSICS.SLIDE_ENTRY_MIN_SPEED) {
        const dirX = landSpeed > 0.1 ? state.velocity.x / landSpeed : -Math.sin(state.yaw);
        const dirZ = landSpeed > 0.1 ? state.velocity.z / landSpeed : -Math.cos(state.yaw);
        const targetSpeed = Math.min(PHYSICS.SLIDE_MAX_SPEED, Math.max(landSpeed, PHYSICS.SLIDE_BOOST_SPEED));
        state.velocity.x = dirX * targetSpeed;
        state.velocity.z = dirZ * targetSpeed;
        state.slideBoostCooldown = 0.35;
      }
    }
  }

  // Launch Pads check
  for (let i = 0; i < arena.launchPads.length; i++) {
    const pad = arena.launchPads[i];
    const dx = state.position.x - pad.x;
    const dz = state.position.z - pad.z;
    if (
      dx * dx + dz * dz <= pad.radius * pad.radius &&
      Math.abs(state.position.y - pad.y) <= 0.75 &&
      state.velocity.y <= 3.0
    ) {
      state.velocity.y = pad.impulseY;
      state.velocity.x += pad.impulseX;
      state.velocity.z += pad.impulseZ;
      state.grounded = false;
      state.isSliding = false;
      state.dashFovPulse = Math.max(state.dashFovPulse, 10.0);
      events.launchPadTriggered = true;
    }
  }

  if (!wasGrounded && state.grounded && prevVy < -3.5) {
    events.landed = true;
    events.impactSpeed = Math.abs(prevVy);
  }

  // 9. Smooth eye height & procedural camera roll (strafe tilt + wallrun tilt + Q/E lean)
  const targetEye = state.isCrouching ? PHYSICS.CROUCH_EYE_OFFSET : PHYSICS.STAND_EYE_OFFSET;
  state.eyeHeight += (targetEye - state.eyeHeight) * (1 - Math.exp(-22 * dt));

  const lateralVel = state.velocity.x * rightX + state.velocity.z * rightZ;
  const strafeTilt = Math.max(-4.5, Math.min(4.5, -lateralVel * 0.28));
  const wallTilt = state.isWallRunning ? state.wallSide * PHYSICS.WALL_TILT_DEG : 0;
  const leanTilt = -state.leanDir * PHYSICS.LEAN_ANGLE_DEG;
  const targetRoll = state.leanDir !== 0 ? leanTilt : state.isWallRunning ? wallTilt : strafeTilt;
  state.cameraRollDeg += (targetRoll - state.cameraRollDeg) * (1 - Math.exp(-14 * dt));

  const curSpeed = horizontalSpeed(state.velocity);
  if (curSpeed > state.peakSpeed) {
    state.peakSpeed = curSpeed;
  }

  return events;
}

function resolveHorizontalCollisions(
  state: PlayerPhysicsState,
  arena: ArenaGeometry,
  leanOffX: number,
  leanOffZ: number
): void {
  const r = PHYSICS.PLAYER_RADIUS;
  const minX = (arena.boundsRect ? arena.boundsRect.minX : -arena.boundsHalfSize) + r;
  const maxX = (arena.boundsRect ? arena.boundsRect.maxX : arena.boundsHalfSize) - r;
  const minZ = (arena.boundsRect ? arena.boundsRect.minZ : -arena.boundsHalfSize) + r;
  const maxZ = (arena.boundsRect ? arena.boundsRect.maxZ : arena.boundsHalfSize) - r;

  if (state.position.x > maxX) {
    state.position.x = maxX;
    if (state.velocity.x > 0) state.velocity.x = 0;
  } else if (state.position.x < minX) {
    state.position.x = minX;
    if (state.velocity.x < 0) state.velocity.x = 0;
  }

  if (state.position.z > maxZ) {
    state.position.z = maxZ;
    if (state.velocity.z > 0) state.velocity.z = 0;
  } else if (state.position.z < minZ) {
    state.position.z = minZ;
    if (state.velocity.z < 0) state.velocity.z = 0;
  }

  const footY = state.position.y;
  const headY = state.position.y + state.capsuleHeight;
  // Generous ledge-mantle tolerance when ascending/gliding near a platform lip so shins never snag
  const stepHeight = !state.grounded && state.velocity.y > -4.0 ? 0.65 : 0.35;

  for (let i = 0; i < arena.boxes.length; i++) {
    const b = arena.boxes[i];
    // Skip if clearly above or below the player's vertical span (allows sliding under raised concrete barriers!)
    if (headY <= b.minY + 0.02 || footY >= b.maxY - stepHeight) continue;

    const cx = state.position.x + leanOffX;
    const cz = state.position.z + leanOffZ;

    // Closest point on AABB XZ to player cylinder center
    const closestX = Math.max(b.minX, Math.min(cx, b.maxX));
    const closestZ = Math.max(b.minZ, Math.min(cz, b.maxZ));
    const dx = cx - closestX;
    const dz = cz - closestZ;
    const distSq = dx * dx + dz * dz;

    if (distSq < r * r) {
      if (distSq > 1e-8) {
        const dist = Math.sqrt(distSq);
        const pen = r - dist;
        const nx = dx / dist;
        const nz = dz / dist;
        state.position.x += nx * pen;
        state.position.z += nz * pen;
        const vn = state.velocity.x * nx + state.velocity.z * nz;
        if (vn < 0) {
          state.velocity.x -= nx * vn;
          state.velocity.z -= nz * vn;
        }
      } else {
        // Inside AABB: push out along shallowest axis
        const penLeft = Math.abs(cx - b.minX) + r;
        const penRight = Math.abs(b.maxX - cx) + r;
        const penFront = Math.abs(cz - b.minZ) + r;
        const penBack = Math.abs(b.maxZ - cz) + r;
        const minPen = Math.min(penLeft, penRight, penFront, penBack);
        if (minPen === penLeft) {
          state.position.x = b.minX - r - leanOffX;
          if (state.velocity.x > 0) state.velocity.x = 0;
        } else if (minPen === penRight) {
          state.position.x = b.maxX + r - leanOffX;
          if (state.velocity.x < 0) state.velocity.x = 0;
        } else if (minPen === penFront) {
          state.position.z = b.minZ - r - leanOffZ;
          if (state.velocity.z > 0) state.velocity.z = 0;
        } else {
          state.position.z = b.maxZ + r - leanOffZ;
          if (state.velocity.z < 0) state.velocity.z = 0;
        }
      }
    }
  }

  // Solid horizontal collision against ramp wedge sides & tall back walls
  // (low slope approach stays open so players ride smoothly up the ramp surface)
  const rampStepHeight = Math.max(0.75, !state.grounded && state.velocity.y > -4.0 ? 0.85 : 0.75);
  for (let i = 0; i < arena.ramps.length; i++) {
    const rmp = arena.ramps[i];
    if (headY <= rmp.baseY + 0.02) continue;

    const cx = state.position.x + leanOffX;
    const cz = state.position.z + leanOffZ;
    const closestX = Math.max(rmp.minX, Math.min(cx, rmp.maxX));
    const closestZ = Math.max(rmp.minZ, Math.min(cz, rmp.maxZ));
    const dx = cx - closestX;
    const dz = cz - closestZ;
    const distSq = dx * dx + dz * dz;

    if (distSq >= r * r) continue;

    // Evaluate ramp surface height at the contact point on the wedge.
    // Approaching from the low front face gives contactSurf.y === rmp.baseY -> always climbable.
    // Approaching from the tall back or tall sides gives contactSurf.y >> footY -> solid wall!
    const contactSurf = evaluateRampSurface(rmp, closestX, closestZ);
    if (footY >= contactSurf.y - rampStepHeight) continue;

    if (distSq > 1e-8) {
      const dist = Math.sqrt(distSq);
      const pen = r - dist;
      const nx = dx / dist;
      const nz = dz / dist;
      state.position.x += nx * pen;
      state.position.z += nz * pen;
      const vn = state.velocity.x * nx + state.velocity.z * nz;
      if (vn < 0) {
        state.velocity.x -= nx * vn;
        state.velocity.z -= nz * vn;
      }
    } else {
      const penLeft = Math.abs(cx - rmp.minX) + r;
      const penRight = Math.abs(rmp.maxX - cx) + r;
      const penFront = Math.abs(cz - rmp.minZ) + r;
      const penBack = Math.abs(rmp.maxZ - cz) + r;
      const minPen = Math.min(penLeft, penRight, penFront, penBack);
      if (minPen === penLeft) {
        state.position.x = rmp.minX - r - leanOffX;
        if (state.velocity.x > 0) state.velocity.x = 0;
      } else if (minPen === penRight) {
        state.position.x = rmp.maxX + r - leanOffX;
        if (state.velocity.x < 0) state.velocity.x = 0;
      } else if (minPen === penFront) {
        state.position.z = rmp.minZ - r - leanOffZ;
        if (state.velocity.z > 0) state.velocity.z = 0;
      } else {
        state.position.z = rmp.maxZ + r - leanOffZ;
        if (state.velocity.z < 0) state.velocity.z = 0;
      }
    }
  }
}

function resolveVerticalCollisions(state: PlayerPhysicsState, arena: ArenaGeometry): void {
  const r = PHYSICS.PLAYER_RADIUS * 0.92;
  let floorY = arena.hasFloorPlane === false ? -Infinity : 0;
  let ceilingY = Infinity;

  // Check ramps with cylinder coverage + generous high-speed climb tolerance
  const horizSpd = horizontalSpeed(state.velocity);
  const rampClimbMargin = Math.max(0.85, horizSpd * 0.06 + 0.65);
  const ramp = sampleRampForVertical(
    state.position.x,
    state.position.z,
    r,
    state.position.y,
    rampClimbMargin,
    arena.ramps
  );
  if (ramp) {
    floorY = Math.max(floorY, ramp.y);
    // Even during an upward jump arc (velocity.y > 0.1), never let feet sink beneath a solid ramp slope
    if (state.position.y < ramp.y) {
      state.position.y = ramp.y;
      if (state.velocity.y < 0) {
        state.velocity.y = 0;
      }
    }
  }

  // Check solid boxes for floor & ceiling
  for (let i = 0; i < arena.boxes.length; i++) {
    const b = arena.boxes[i];
    if (
      state.position.x + r > b.minX &&
      state.position.x - r < b.maxX &&
      state.position.z + r > b.minZ &&
      state.position.z - r < b.maxZ
    ) {
      // Landing on top surface (with forgiving ledge-mantle when cresting a platform edge)
      const mantleMargin = !state.grounded && state.velocity.y > -4.0 ? 0.65 : 0.45;
      if (state.position.y >= b.maxY - mantleMargin && state.velocity.y <= 0.1) {
        floorY = Math.max(floorY, b.maxY);
      }
      // Hitting underside / ceiling
      if (state.position.y + state.capsuleHeight > b.minY && state.position.y < b.minY && state.velocity.y > 0) {
        ceilingY = Math.min(ceilingY, b.minY);
      }
    }
  }

  // Snap to floor when descending or sliding fast down ramps (prevents airborne detachment mid-slope)
  const rampDropMargin = ramp ? horizSpd * 0.055 * ramp.slopeSin + 0.38 : 0.32;
  const snapTolerance = state.grounded && state.velocity.y <= 0.1 ? Math.max(0.32, rampDropMargin) : 0.04;
  if (state.position.y <= floorY + snapTolerance && state.velocity.y <= 0.1) {
    state.position.y = floorY;
    state.velocity.y = 0;
    state.grounded = true;
  } else {
    state.grounded = false;
  }

  // Ceiling clamp
  if (state.position.y + state.capsuleHeight > ceilingY) {
    state.position.y = ceilingY - state.capsuleHeight;
    if (state.velocity.y > 0) state.velocity.y = 0;
  }
}
