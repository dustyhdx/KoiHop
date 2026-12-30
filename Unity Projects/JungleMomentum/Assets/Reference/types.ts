import type { MusicTrackId, MusicTrackSelection } from './breakcoreMusic';

export type ScenarioId = 'strafe-flick' | 'volumetric-tracking' | 'duel-trial' | 'brutalist-run' | 'online-1v1';
export type WeaponId = 'revolver' | 'railgun' | 'smg';
export type GamePhase = 'title' | 'playing' | 'paused' | 'gameover';
export type HitZone = 'head' | 'torso' | 'limb';

export type OnlineDuelRole = 'none' | 'host' | 'client';
export type OnlineDuelPhase = 'menu' | 'lobby' | 'countdown' | 'active' | 'round_end' | 'match_end';
export type RoundsToWinOption = 5 | 7 | 10;

export interface OnlineDuelHudSnapshot {
  active: boolean;
  role: OnlineDuelRole;
  phase: OnlineDuelPhase;
  roomCode: string;
  hostConnected: boolean;
  clientConnected: boolean;
  hostName: string;
  clientName: string;
  roundsToWin: RoundsToWinOption;
  roundNumber: number;
  hostScore: number;
  clientScore: number;
  remoteHp: number;
  pingMs: number;
  countdownSec: number;
  roundBannerText: string;
  roundBannerSub: string;
  matchWinner: 'host' | 'client' | null;
  errorMessage: string | null;
}

export interface CrosshairConfig {
  gap: number; // px (2 - 20)
  thickness: number; // px (1 - 6)
  length: number; // px (4 - 24)
  color: string; // hex
  dot: boolean;
  dynamic: boolean;
  outline: boolean;
}

export interface SettingsConfig {
  horizontalFov: number; // 90 - 115 degrees (KovaaK's horizontal FOV)
  sensitivity: number; // Source/Quake sensitivity (0.3 - 6.0)
  dpi: number; // Mouse DPI reference for cm/360 calculation (400 - 3200)
  rawInput: boolean; // PointerLock unadjustedMovement + pointerrawupdate high-Hz HID input
  volume: number; // 0 - 1
  muted: boolean;
  musicEnabled: boolean;
  musicVolume: number; // 0 - 1
  musicTrack: MusicTrackSelection;
  parkourPracticeMode: boolean; // false = Run Mode (void resets to Start), true = Practice Mode (last CP)
  parkourGhostEnabled: boolean; // show wireframe VHS PB ghost
}

export interface Vec3 {
  x: number;
  y: number;
  z: number;
}

export interface ArenaBox {
  id: string;
  minX: number;
  maxX: number;
  minY: number;
  maxY: number;
  minZ: number;
  maxZ: number;
  wallRunnable?: boolean;
}

export interface ArenaRamp {
  id: string;
  minX: number;
  maxX: number;
  minZ: number;
  maxZ: number;
  baseY: number;
  topY: number;
  /** Axis along which the ramp rises: '+x' | '-x' | '+z' | '-z' */
  riseDir: '+x' | '-x' | '+z' | '-z';
}

export interface SpeedPole {
  id: string;
  x: number;
  y: number;
  z: number;
  height: number;
  radius: number;
}

export interface LaunchPad {
  id: string;
  x: number;
  y: number;
  z: number;
  radius: number;
  impulseY: number;
  impulseX: number;
  impulseZ: number;
}

export interface ScenarioMetadata {
  id: ScenarioId;
  name: string;
  subtitle: string;
  description: string;
  durationSeconds: number;
  recommendedWeapon: WeaponId;
  objectiveLabel: string;
  unarmed?: boolean;
}

export const SCENARIOS: Record<ScenarioId, ScenarioMetadata> = {
  'strafe-flick': {
    id: 'strafe-flick',
    name: 'Strafe Flick',
    subtitle: '1wall 6targets · Precision Click-Timing',
    description:
      'Six high-contrast luminous targets anchored across the concrete monolith. Instant respawn on shatter over a 60-second sprint.',
    durationSeconds: 60,
    recommendedWeapon: 'revolver',
    objectiveLabel: 'Shatter targets cleanly',
  },
  'volumetric-tracking': {
    id: 'volumetric-tracking',
    name: 'Volumetric Tracking',
    subtitle: 'Ascent Drone · Aerial & Wall-Run Tracking',
    description:
      'An agile aerial drone weaves through wall-run corridors and kinetic poles. Chain slides, air-strafes, and rails while pinning your reticle.',
    durationSeconds: 60,
    recommendedWeapon: 'smg',
    objectiveLabel: 'Sustain beam tracking',
  },
  'duel-trial': {
    id: 'duel-trial',
    name: 'STRAFTAT 1v1 Duel',
    subtitle: 'Arena Combat · High-Velocity Bot Hunters',
    description:
      'Hostile movement bots strafe, slide, and launch across the brutalist court. Weave under barriers, slingshot poles, and win the duel.',
    durationSeconds: 60,
    recommendedWeapon: 'railgun',
    objectiveLabel: 'Eliminate 12 duelists or survive 60s',
  },
  'brutalist-run': {
    id: 'brutalist-run',
    name: 'Brutalist Run',
    subtitle: 'Unarmed Parkour · Speedrun Time Trial',
    description:
      'Gun-free megastructure time trial. Chain downhill slides, crouch-lean weaves, void wall-runs, kinetic slingshots, and b-hop pillars.',
    durationSeconds: 0,
    recommendedWeapon: 'revolver',
    objectiveLabel: 'Reach the Finish Gate fastest',
    unarmed: true,
  },
  'online-1v1': {
    id: 'online-1v1',
    name: 'Online 1v1 Duel',
    subtitle: 'Host / Client · Megastructure Complex (124m)',
    description:
      'Exclusive massive multi-layered brutalist 1v1 complex with megapillar atrium, perimeter wall-run highways, high-ground towers, and underpass slide tunnels.',
    durationSeconds: 0,
    recommendedWeapon: 'revolver',
    objectiveLabel: 'Win the First-to-N 1v1 Duel',
  },
};

export interface DamagePopup {
  id: number;
  amount: number;
  isHeadshot: boolean;
  screenX: number;
  screenY: number;
  opacity: number;
  scale: number;
}

export interface HitmarkerFeedback {
  active: boolean;
  isCrit: boolean;
  isKill: boolean;
  intensity: number; // 0 - 1
}

export interface ParkourSplitFlash {
  index: number;
  label: string;
  timeMs: number;
  deltaMs: number | null; // negative = ahead of PB (green), positive = behind PB (red)
  intensity: number; // 0 - 1 fade timer
}

export interface ParkourHudSnapshot {
  active: boolean;
  runState: 'ready' | 'running' | 'finished';
  elapsedMs: number;
  pbMs: number | null;
  isNewRecord: boolean;
  practiceMode: boolean;
  ghostEnabled: boolean;
  hasPbGhost: boolean;
  currentCheckpoint: number;
  totalCheckpoints: number;
  sectionName: string;
  avgSpeed: number;
  splitsMs: number[];
  pbSplitsMs: number[];
  lastSplit: ParkourSplitFlash | null;
}

export interface HudSnapshot {
  phase: GamePhase;
  scenario: ScenarioId;
  weapon: WeaponId;
  unarmed: boolean;
  timeRemaining: number;
  score: number;
  bestScore: number;
  kills: number;
  shotsFired: number;
  shotsHit: number;
  headshots: number;
  accuracy: number; // 0 - 100
  avgTtkMs: number;
  kpm: number;
  combo: number;
  speed: number; // horizontal m/s
  peakSpeed: number;
  movementState: 'GROUND' | 'AIR' | 'SLIDE' | 'WALLRUN' | 'DASH' | 'SLINGSHOT';
  dashCooldownRatio: number; // 0 = recharging, 1 = ready
  nearPole: boolean;
  isGrounded: boolean;
  isSliding: boolean;
  isWallRunning: boolean;
  leanDir: -1 | 0 | 1;
  playerHp: number;
  maxPlayerHp: number;
  duelTargetKills: number;
  pointerLocked: boolean;
  dynamicSpreadPx: number;
  hitmarker: HitmarkerFeedback;
  damagePopups: DamagePopup[];
  damageFlash: number; // 0 - 1 red vignette on player hurt
  outcome: 'none' | 'victory' | 'defeat' | 'complete';
  parkour: ParkourHudSnapshot;
  onlineDuel: OnlineDuelHudSnapshot;
  activeMusicTrack: MusicTrackId;
}

export function createInactiveOnlineDuelSnapshot(): OnlineDuelHudSnapshot {
  return {
    active: false,
    role: 'none',
    phase: 'menu',
    roomCode: '',
    hostConnected: false,
    clientConnected: false,
    hostName: 'HOST P1',
    clientName: 'WAITING...',
    roundsToWin: 5,
    roundNumber: 1,
    hostScore: 0,
    clientScore: 0,
    remoteHp: 100,
    pingMs: 0,
    countdownSec: 0,
    roundBannerText: '',
    roundBannerSub: '',
    matchWinner: null,
    errorMessage: null,
  };
}

export const DEFAULT_CROSSHAIR: CrosshairConfig = {
  gap: 4,
  thickness: 2,
  length: 8,
  color: '#00ffd5',
  dot: true,
  dynamic: true,
  outline: true,
};

export const DEFAULT_SETTINGS: SettingsConfig = {
  horizontalFov: 103,
  sensitivity: 1.8,
  dpi: 800,
  rawInput: true,
  volume: 0.7,
  muted: false,
  musicEnabled: true,
  musicVolume: 0.42,
  musicTrack: 'auto-shuffle',
  parkourPracticeMode: false,
  parkourGhostEnabled: true,
};
