/**
 * Single tuning config for gun combat, multi-weapon stats, player health,
 * ammo pickups, zombie archetypes, collision radii, and story-driven danger stages.
 * Adjust numbers here to tune combat balance without touching logic files.
 */

export type ZombieKind = 'shambler' | 'runner' | 'tank' | 'boss';

export type WeaponId = 'rifle' | 'shotgun' | 'carbine';

export type DangerStageId = 'early' | 'middle' | 'later' | 'end';

export interface GunConfig {
  id: WeaponId;
  name: string;
  shortName: string;
  auto: boolean;
  pellets: number;
  magazineSize: number;
  startingReserve: number;
  maxReserve: number;
  pickupAmount: number;
  fireRatePerSec: number;
  reloadSeconds: number;
  switchSeconds: number;
  damage: number;
  headshotMultiplier: number;
  range: number;
  hipSpreadRad: number;
  adsSpreadRad: number;
  recoilPitchHip: number;
  recoilPitchAds: number;
  recoilYawRand: number;
  gunshotHearingRadius: number;
  adsFov: number;
  hipFov: number;
  knockbackBase: number;
}

export interface PlayerCombatConfig {
  colliderRadius: number;
  collisionSkin: number;
  maxHealth: number;
  hurtInvulnSeconds: number;
  respawnInvulnSeconds: number;
  regenDelaySeconds: number;
  regenPerSecInCabin: number;
  ammoPickupAmount: number;
  ammoPickupRadius: number;
  ammoRespawnSeconds: number;
  maxWorldAmmoPickups: number;
}

export interface ZombieStats {
  kind: ZombieKind;
  label: string;
  maxHealth: number;
  walkSpeed: number;
  chaseSpeed: number;
  damage: number;
  attackRange: number;
  attackCooldown: number;
  attackWindup: number;
  detectRadius: number;
  loseInterestRadius: number;
  colliderRadius: number;
  mass: number;
  heightScale: number;
  widthScale: number;
  hitFlashSeconds: number;
  deathLingerSeconds: number;
}

export interface DangerStage {
  id: DangerStageId;
  label: string;
  minChapters: number;
  maxAlive: number;
  spawnIntervalMin: number;
  spawnIntervalMax: number;
  weights: Partial<Record<ZombieKind, number>>;
  spawnBossOnce: boolean;
}

export interface SpawnConfig {
  minSpawnDist: number;
  maxSpawnDist: number;
  maxSightDot: number; // dot(camForwardXZ, dirToSpawn) must be <= this so spawn is out of view
  safeCabinMargin: number; // extra buffer beyond cabin interior walls
  minRespawnClearDist: number; // clear nearby zombies after checkpoint death
  maxActiveZombiesHardCap: number;
  stepTimeoutSeconds: number; // stuck-steering recovery window
}

export const PLAYER_COLLIDER_RADIUS = 0.34;
export const COLLISION_SKIN = 0.05;

export const WEAPONS: readonly GunConfig[] = [
  {
    id: 'rifle',
    name: 'Ranger Lever Rifle',
    shortName: 'Rifle',
    auto: false,
    pellets: 1,
    magazineSize: 8,
    startingReserve: 36,
    maxReserve: 84,
    pickupAmount: 10,
    fireRatePerSec: 3.4,
    reloadSeconds: 1.25,
    switchSeconds: 0.22,
    damage: 42,
    headshotMultiplier: 2.0,
    range: 98,
    hipSpreadRad: 0.015,
    adsSpreadRad: 0.003,
    recoilPitchHip: 0.036,
    recoilPitchAds: 0.016,
    recoilYawRand: 0.009,
    gunshotHearingRadius: 58,
    adsFov: 32,
    hipFov: 46,
    knockbackBase: 0.44,
  },
  {
    id: 'shotgun',
    name: 'Timber Pump Shotgun',
    shortName: 'Shotgun',
    auto: false,
    pellets: 7,
    magazineSize: 5,
    startingReserve: 20,
    maxReserve: 45,
    pickupAmount: 6,
    fireRatePerSec: 1.75,
    reloadSeconds: 1.4,
    switchSeconds: 0.26,
    damage: 17,
    headshotMultiplier: 1.65,
    range: 46,
    hipSpreadRad: 0.068,
    adsSpreadRad: 0.042,
    recoilPitchHip: 0.062,
    recoilPitchAds: 0.038,
    recoilYawRand: 0.016,
    gunshotHearingRadius: 68,
    adsFov: 40,
    hipFov: 46,
    knockbackBase: 0.28,
  },
  {
    id: 'carbine',
    name: 'Field Carbine',
    shortName: 'Carbine',
    auto: true,
    pellets: 1,
    magazineSize: 22,
    startingReserve: 66,
    maxReserve: 150,
    pickupAmount: 22,
    fireRatePerSec: 8.4,
    reloadSeconds: 1.15,
    switchSeconds: 0.2,
    damage: 21,
    headshotMultiplier: 1.75,
    range: 76,
    hipSpreadRad: 0.025,
    adsSpreadRad: 0.0085,
    recoilPitchHip: 0.018,
    recoilPitchAds: 0.009,
    recoilYawRand: 0.008,
    gunshotHearingRadius: 48,
    adsFov: 36,
    hipFov: 46,
    knockbackBase: 0.2,
  },
];

export const WEAPON_BY_ID: Record<WeaponId, GunConfig> = {
  rifle: WEAPONS[0],
  shotgun: WEAPONS[1],
  carbine: WEAPONS[2],
};

/** Default weapon alias kept for backwards compatibility with existing imports. */
export const GUN_CONFIG: GunConfig = WEAPONS[0];

export const PLAYER_COMBAT_CONFIG: PlayerCombatConfig = {
  colliderRadius: PLAYER_COLLIDER_RADIUS,
  collisionSkin: COLLISION_SKIN,
  maxHealth: 100,
  hurtInvulnSeconds: 0.48,
  respawnInvulnSeconds: 2.6,
  regenDelaySeconds: 2.2,
  regenPerSecInCabin: 14,
  ammoPickupAmount: 10,
  ammoPickupRadius: 2.35,
  ammoRespawnSeconds: 55,
  maxWorldAmmoPickups: 14,
};

export const ZOMBIE_STATS: Record<ZombieKind, ZombieStats> = {
  shambler: {
    kind: 'shambler',
    label: 'Wanderer',
    maxHealth: 72,
    walkSpeed: 1.05,
    chaseSpeed: 2.05,
    damage: 14,
    attackRange: 1.85,
    attackCooldown: 1.35,
    attackWindup: 0.36,
    detectRadius: 24,
    loseInterestRadius: 54,
    colliderRadius: 0.46,
    mass: 1.0,
    heightScale: 1.0,
    widthScale: 1.0,
    hitFlashSeconds: 0.14,
    deathLingerSeconds: 2.4,
  },
  runner: {
    kind: 'runner',
    label: 'Runner',
    maxHealth: 48,
    walkSpeed: 1.45,
    chaseSpeed: 4.15,
    damage: 11,
    attackRange: 1.78,
    attackCooldown: 0.92,
    attackWindup: 0.24,
    detectRadius: 30,
    loseInterestRadius: 62,
    colliderRadius: 0.4,
    mass: 0.78,
    heightScale: 0.94,
    widthScale: 0.86,
    hitFlashSeconds: 0.12,
    deathLingerSeconds: 1.9,
  },
  tank: {
    kind: 'tank',
    label: 'Hulk',
    maxHealth: 195,
    walkSpeed: 0.85,
    chaseSpeed: 1.75,
    damage: 26,
    attackRange: 2.22,
    attackCooldown: 1.75,
    attackWindup: 0.48,
    detectRadius: 26,
    loseInterestRadius: 58,
    colliderRadius: 0.66,
    mass: 2.35,
    heightScale: 1.24,
    widthScale: 1.36,
    hitFlashSeconds: 0.14,
    deathLingerSeconds: 3.0,
  },
  boss: {
    kind: 'boss',
    label: 'Hollow Warden',
    maxHealth: 480,
    walkSpeed: 1.1,
    chaseSpeed: 2.55,
    damage: 34,
    attackRange: 2.72,
    attackCooldown: 1.55,
    attackWindup: 0.46,
    detectRadius: 36,
    loseInterestRadius: 85,
    colliderRadius: 0.86,
    mass: 4.5,
    heightScale: 1.62,
    widthScale: 1.62,
    hitFlashSeconds: 0.12,
    deathLingerSeconds: 4.4,
  },
};

/**
 * Escalates smoothly with unlocked ValleyStory chapters (0..9):
 * Early (0..2), Middle (3..5), Later (6..7), End (8..9, spawns Mini-Boss once).
 */
export const DANGER_STAGES: readonly DangerStage[] = [
  {
    id: 'early',
    label: 'Quiet Trail',
    minChapters: 0,
    maxAlive: 3,
    spawnIntervalMin: 7.5,
    spawnIntervalMax: 12.5,
    weights: { shambler: 1 },
    spawnBossOnce: false,
  },
  {
    id: 'middle',
    label: 'Restless Woods',
    minChapters: 3,
    maxAlive: 5,
    spawnIntervalMin: 5.5,
    spawnIntervalMax: 9.0,
    weights: { shambler: 0.62, runner: 0.38 },
    spawnBossOnce: false,
  },
  {
    id: 'later',
    label: 'Deep Watch',
    minChapters: 6,
    maxAlive: 7,
    spawnIntervalMin: 4.5,
    spawnIntervalMax: 7.5,
    weights: { shambler: 0.42, runner: 0.34, tank: 0.24 },
    spawnBossOnce: false,
  },
  {
    id: 'end',
    label: 'The Warden',
    minChapters: 8,
    maxAlive: 9,
    spawnIntervalMin: 4.0,
    spawnIntervalMax: 6.5,
    weights: { shambler: 0.34, runner: 0.36, tank: 0.3 },
    spawnBossOnce: true,
  },
];

export const SPAWN_CONFIG: SpawnConfig = {
  minSpawnDist: 28,
  maxSpawnDist: 56,
  maxSightDot: 0.18, // behind or well to the side of the camera view cone
  safeCabinMargin: 3.5,
  minRespawnClearDist: 34,
  maxActiveZombiesHardCap: 12,
  stepTimeoutSeconds: 1.4,
};

export function getDangerStage(unlockedChaptersCount: number): DangerStage {
  let chosen = DANGER_STAGES[0];
  for (const stage of DANGER_STAGES) {
    if (unlockedChaptersCount >= stage.minChapters) chosen = stage;
  }
  return chosen;
}
