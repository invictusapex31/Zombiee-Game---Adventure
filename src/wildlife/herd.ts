import { clamp } from '../core/noise';
import { WALK_RADIUS, WATER_LEVEL } from '../world/constants';
import { BRUSH_RECIPES } from '../world/recipes';
import { scatterKindInWorldRect } from '../world/scatter';
import { WorldData } from '../world/worldData';

const PINE_SPEC = BRUSH_RECIPES.forest.plants[0];

export type WildlifeKind =
  | 'deer'
  | 'rabbit'
  | 'fox'
  | 'songbird'
  | 'duck'
  | 'squirrel'
  | 'owl'
  | 'butterfly'
  | 'firefly';

export type WildlifeMood = 'feeding' | 'looking' | 'going' | 'leaving' | 'flying';

export interface AnimalState {
  id: number;
  kind: WildlifeKind;
  mood: WildlifeMood;
  x: number;
  y: number;
  z: number;
  vx: number;
  vy: number;
  vz: number;
  homeX: number;
  homeY: number;
  homeZ: number;
  goalX: number;
  goalY: number;
  goalZ: number;
  yaw: number; // radians, 0 = +Z
  timer: number;
  age: number;
  seed: number;
  hop: number; // 0..1 during hop
  gone: boolean;
}

interface WantRule {
  kind: WildlifeKind;
  maxCount: number;
  near: number;
  far: number;
}

const FAR_DESPAWN_SQ = 82 * 82;
const WANTED: WantRule[] = [
  { kind: 'deer', maxCount: 3, near: 18, far: 46 },
  { kind: 'rabbit', maxCount: 3, near: 10, far: 28 },
  { kind: 'fox', maxCount: 1, near: 22, far: 48 },
  { kind: 'songbird', maxCount: 6, near: 8, far: 26 },
  { kind: 'duck', maxCount: 4, near: 8, far: 42 },
  { kind: 'squirrel', maxCount: 2, near: 8, far: 24 },
  { kind: 'owl', maxCount: 1, near: 10, far: 30 },
  { kind: 'butterfly', maxCount: 8, near: 4, far: 20 },
  { kind: 'firefly', maxCount: 24, near: 5, far: 26 },
];

function wrapAngleRad(a: number): number {
  let r = (a + Math.PI) % (Math.PI * 2);
  if (r < 0) r += Math.PI * 2;
  return r - Math.PI;
}

function moveAngleToward(cur: number, target: number, maxStep: number): number {
  const diff = wrapAngleRad(target - cur);
  if (Math.abs(diff) <= maxStep) return target;
  return cur + Math.sign(diff) * maxStep;
}

function createSimpleRng(seed: number): () => number {
  let s = (seed | 0) || 1;
  return () => {
    s = (s + 0x6d2b79f5) | 0;
    let t = Math.imul(s ^ (s >>> 15), 1 | s);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

/** Who is awake and active at this hour of the day (hour < 0 means everyone). */
export function isWildlifeAwake(kind: WildlifeKind, hour: number): boolean {
  if (hour < 0) return true;
  switch (kind) {
    case 'deer':
      return (hour >= 4.8 && hour < 9.2) || (hour >= 15.8 && hour < 20.6);
    case 'songbird':
      return hour >= 4.8 && hour < 19.6;
    case 'butterfly':
      return hour >= 7.5 && hour < 18.8;
    case 'squirrel':
      return hour >= 5.5 && hour < 19.5;
    case 'owl':
      return hour >= 19.0 || hour < 5.2;
    case 'firefly':
      return hour >= 16.5 || hour < 4.8;
    default:
      return true;
  }
}

/**
 * Quiet, shy wildlife simulation around the player (zero rendering/Three.js imports).
 * Spawn suitability follows painted forest, meadow, river water, and cabins.
 */
export class Herd {
  readonly animals: AnimalState[] = [];
  hour = 17.0;
  onSongbirdFlushed?: (x: number, y: number, z: number) => void;

  private readonly rng: () => number;
  private lookTimer = 0.05;
  private nextId = 1;

  constructor(private world: WorldData, seed: number = 9091) {
    this.rng = createSimpleRng(seed);
  }

  setWorld(world: WorldData): void {
    this.world = world;
    this.animals.length = 0;
    this.lookTimer = 0.05;
  }

  private range(a: number, b: number): number {
    return a + (b - a) * this.rng();
  }

  private nearCabin(x: number, z: number, margin: number): boolean {
    const r = margin + 4.2;
    const rSq = r * r;
    for (let i = 0; i < this.world.cabins.length; i++) {
      const c = this.world.cabins[i];
      const dx = c.x - x;
      const dz = c.z - z;
      if (dx * dx + dz * dz < rSq) return true;
    }
    return false;
  }

  private woodsNear(x: number, z: number, far: number): number {
    let best = 0;
    for (let i = 0; i < 8; i++) {
      const a = i * 0.785398;
      const f = this.world.sampleLayer('forest', x + Math.sin(a) * far, z + Math.cos(a) * far);
      if (f > best) best = f;
    }
    return best;
  }

  suits(kind: WildlifeKind, x: number, z: number): boolean {
    if (x * x + z * z > WALK_RADIUS * WALK_RADIUS) return false;
    const h = this.world.sampleHeight(x, z);
    if (kind === 'duck') {
      return h < WATER_LEVEL - 0.18;
    }
    if (h < WATER_LEVEL + 0.12) return false;
    if (kind !== 'butterfly' && kind !== 'firefly' && this.nearCabin(x, z, 2.8)) return false;

    const forest = this.world.sampleLayer('forest', x, z);
    const meadow = this.world.sampleLayer('meadow', x, z);
    const water = this.world.sampleWater(x, z);

    switch (kind) {
      case 'deer':
        return forest < 0.25 && (meadow > 0.28 || this.woodsNear(x, z, 12) > 0.42);
      case 'rabbit':
        return forest < 0.36 && (meadow > 0.22 || this.woodsNear(x, z, 7) > 0.4);
      case 'fox':
        return forest < 0.52 && (meadow > 0.35 || this.woodsNear(x, z, 10) > 0.4);
      case 'songbird':
        return forest < 0.35 && (meadow > 0.18 || this.woodsNear(x, z, 8) > 0.35);
      case 'butterfly':
        return meadow > 0.28 && forest < 0.4;
      case 'firefly':
        return meadow > 0.28 || water > 0.04 || this.woodsNear(x, z, 6) > 0.42;
      case 'squirrel':
      case 'owl':
        return forest > 0.32;
      default:
        return false;
    }
  }

  private findNearbyTree(x: number, z: number): { x: number; y: number; z: number; height: number } | null {
    const pines = scatterKindInWorldRect(
      this.world,
      PINE_SPEC,
      x - 4.5,
      z - 4.5,
      x + 4.5,
      z + 4.5,
      16,
    );
    if (pines.length === 0) return null;
    const p = pines[Math.floor(this.rng() * pines.length)];
    return { x: p.x, y: p.y, z: p.z, height: p.scale };
  }

  tick(walkerX: number, walkerZ: number, dt: number): void {
    const step = Math.min(0.05, Math.max(0.001, dt));
    this.lookTimer -= step;
    if (this.lookTimer <= 0) {
      this.lookTimer = 0.25;
      this.fill(walkerX, walkerZ);
    }

    for (let i = this.animals.length - 1; i >= 0; i--) {
      const a = this.animals[i];
      a.age += step;
      this.act(a, walkerX, walkerZ, step);

      const dx = a.x - walkerX;
      const dz = a.z - walkerZ;
      const distSq = dx * dx + dz * dz;
      const asleep =
        !isWildlifeAwake(a.kind, this.hour) &&
        (distSq > 225 || a.kind === 'butterfly' || a.kind === 'firefly');

      if (a.gone || asleep || distSq > FAR_DESPAWN_SQ || !this.stillHome(a)) {
        this.animals.splice(i, 1);
      }
    }
  }

  private stillHome(a: AnimalState): boolean {
    if (a.kind === 'duck') return this.world.sampleHeight(a.x, a.z) < WATER_LEVEL;
    if (a.kind === 'butterfly' || a.kind === 'firefly' || a.mood === 'flying') return true;
    if (a.kind === 'squirrel' || a.kind === 'owl') {
      return this.world.sampleLayer('forest', a.homeX, a.homeZ) > 0.08;
    }
    return this.world.sampleHeight(a.x, a.z) > WATER_LEVEL - 0.1;
  }

  private fill(walkerX: number, walkerZ: number): void {
    for (const rule of WANTED) {
      if (!isWildlifeAwake(rule.kind, this.hour)) continue;
      let count = 0;
      for (let i = 0; i < this.animals.length; i++) {
        if (this.animals[i].kind === rule.kind) count++;
      }
      for (let attempt = 0; attempt < 7 && count < rule.maxCount; attempt++) {
        const ang = this.range(0, Math.PI * 2);
        const dist = this.range(rule.near, rule.far);
        const x = walkerX + Math.sin(ang) * dist;
        const z = walkerZ + Math.cos(ang) * dist;
        if (!this.suits(rule.kind, x, z)) continue;
        const added = this.add(rule.kind, x, z);
        if (!added) continue;
        count++;
        if (rule.kind === 'owl' || rule.kind === 'squirrel') {
          const side = Math.hypot(added.x - added.homeX, added.z - added.homeZ);
          const toward = Math.atan2(walkerX - added.homeX, walkerZ - added.homeZ);
          added.yaw = toward + (added.seed - 0.5) * 1.4;
          added.x = added.homeX + Math.sin(added.yaw) * side;
          added.z = added.homeZ + Math.cos(added.yaw) * side;
          added.goalX = added.x;
          added.goalZ = added.z;
          added.seed = wrapAngleRad(added.yaw) / (Math.PI * 2) + 0.5;
        }
      }
    }
  }

  add(kind: WildlifeKind, x: number, z: number): AnimalState | null {
    const gy = Math.max(WATER_LEVEL, this.world.sampleHeight(x, z));
    const seed = this.range(0, 1);
    const yaw = this.range(0, Math.PI * 2);
    const a: AnimalState = {
      id: this.nextId++,
      kind,
      mood: 'feeding',
      x,
      y: gy,
      z,
      vx: 0,
      vy: 0,
      vz: 0,
      homeX: x,
      homeY: gy,
      homeZ: z,
      goalX: yaw,
      goalY: gy,
      goalZ: 0,
      yaw,
      timer: this.range(1, 5),
      age: this.range(0, 10),
      seed,
      hop: 0,
      gone: false,
    };

    if (kind === 'squirrel' || kind === 'owl') {
      const tree = this.findNearbyTree(x, z);
      if (!tree) return null;
      a.homeX = tree.x;
      a.homeY = tree.y;
      a.homeZ = tree.z;
      const side = 0.22 + tree.height * 0.01;
      a.x = tree.x + Math.sin(yaw) * side;
      a.z = tree.z + Math.cos(yaw) * side;
      const baseG = this.world.sampleHeight(tree.x, tree.z);
      a.y = kind === 'owl' ? baseG + this.range(3.2, 4.4) : baseG + this.range(0.5, 3.0);
      a.goalX = a.x;
      a.goalY = a.y;
      a.goalZ = a.z;
    } else if (kind === 'butterfly') {
      a.y += 0.72;
    } else if (kind === 'firefly') {
      a.y += this.range(0.45, 1.9);
    } else if (kind === 'duck') {
      a.y = WATER_LEVEL;
    }

    this.animals.push(a);
    return a;
  }

  private open(a: AnimalState, yaw: number, dist: number): boolean {
    const x = a.x + Math.sin(yaw) * dist;
    const z = a.z + Math.cos(yaw) * dist;
    if (x * x + z * z > WALK_RADIUS * WALK_RADIUS) return false;
    const h = this.world.sampleHeight(x, z);
    if (a.kind === 'duck') return h < WATER_LEVEL - 0.16;
    return h > WATER_LEVEL + 0.08 && !this.nearCabin(x, z, 0.5);
  }

  private steer(a: AnimalState, wishYaw: number, dist: number): number | null {
    for (let i = 0; i <= 6; i++) {
      for (const side of [-1, 1]) {
        const yaw = wishYaw + side * i * 0.5236; // 30 deg steps
        if (this.open(a, yaw, dist) && this.open(a, yaw, dist * 0.4)) {
          return yaw;
        }
      }
    }
    return null;
  }

  private moveGround(a: AnimalState, speed: number, dt: number): void {
    const wx = Math.sin(a.yaw) * speed;
    const wz = Math.cos(a.yaw) * speed;
    const accel = 3.2 * dt;
    const dvx = wx - a.vx;
    const dvz = wz - a.vz;
    const dLen = Math.hypot(dvx, dvz);
    if (dLen <= accel) {
      a.vx = wx;
      a.vz = wz;
    } else {
      a.vx += (dvx / dLen) * accel;
      a.vz += (dvz / dLen) * accel;
    }

    let nx = a.x + a.vx * dt;
    let nz = a.z + a.vz * dt;
    const h = this.world.sampleHeight(nx, nz);
    const inWater = h < WATER_LEVEL + 0.02;
    if (a.kind === 'duck' ? !(h < WATER_LEVEL - 0.12) : inWater) {
      a.vx = 0;
      a.vz = 0;
      return;
    }

    a.x = nx;
    a.z = nz;
    a.y = a.kind === 'duck' ? WATER_LEVEL : h;
  }

  private act(a: AnimalState, walkerX: number, walkerZ: number, dt: number): void {
    const ax = a.x - walkerX;
    const az = a.z - walkerZ;
    const near = Math.hypot(ax, az);
    const awayX = near > 0.01 ? ax / near : 0;
    const awayZ = near > 0.01 ? az / near : 1;
    const awayYaw = Math.atan2(awayX, awayZ);
    a.timer -= dt;

    switch (a.kind) {
      case 'deer':
        this.actWalker(a, awayYaw, near, dt, 16, 10.5, 0.78, 2.35);
        break;
      case 'fox':
        this.actWalker(a, awayYaw, near, dt, 18, 13.0, 0.92, 2.6);
        break;
      case 'duck':
        this.actDuck(a, awayYaw, near, dt);
        break;
      case 'rabbit':
        this.actHopper(a, awayYaw, near, dt, 7.2, 0.76, 0.32, 0.42);
        break;
      case 'songbird':
        this.actSongbird(a, awayX, awayZ, awayYaw, near, dt);
        break;
      case 'squirrel':
        this.actSquirrel(a, near, dt);
        break;
      case 'owl': {
        const target =
          near < 14
            ? Math.atan2(-awayX, -awayZ)
            : (a.seed - 0.5) * Math.PI * 2 + Math.sin(a.age * 0.21) * 1.15;
        a.yaw = moveAngleToward(a.yaw, target, 1.05 * dt);
        break;
      }
      default:
        this.actFlutter(a, dt);
        break;
    }
  }

  private actWalker(
    a: AnimalState,
    awayYaw: number,
    near: number,
    dt: number,
    notice: number,
    shy: number,
    stroll: number,
    hurry: number,
  ): void {
    let speed = 0;
    if (near < shy && a.mood !== 'leaving') {
      a.mood = 'leaving';
      a.timer = this.range(3, 5);
    } else if (near < notice && a.mood === 'feeding') {
      a.mood = 'looking';
      a.timer = this.range(2.5, 5.5);
    }

    if (a.mood === 'leaving') {
      const sy = this.steer(a, awayYaw, 3.0);
      if (sy !== null) a.yaw = moveAngleToward(a.yaw, sy, 1.9 * dt);
      speed = near < shy * 0.6 ? hurry : stroll * 1.5;
      if (near > notice && a.timer < 0) {
        a.mood = 'looking';
        a.timer = this.range(2, 4.5);
      }
    } else if (a.mood === 'going') {
      const sy = this.steer(a, a.goalX, 2.5);
      if (sy !== null) a.yaw = moveAngleToward(a.yaw, sy, 0.9 * dt);
      speed = stroll;
      if (a.timer < 0) {
        a.mood = 'feeding';
        a.timer = this.range(5, 11);
      }
    } else if (a.timer < 0) {
      if (a.mood === 'looking' && near < notice) {
        a.timer = this.range(2, 4);
      } else if (a.mood === 'feeding' && this.rng() < 0.4) {
        a.mood = 'looking';
        a.timer = this.range(1.5, 3.5);
      } else {
        a.mood = 'going';
        a.goalX = this.range(0, Math.PI * 2);
        a.timer = this.range(3, 7);
      }
    }

    this.moveGround(a, speed, dt);
  }

  private actDuck(a: AnimalState, awayYaw: number, near: number, dt: number): void {
    if (near < 8) {
      a.mood = 'leaving';
      a.timer = 3;
    } else if (a.timer < 0) {
      a.mood = a.mood === 'going' ? 'feeding' : 'going';
      a.goalX = this.range(0, Math.PI * 2);
      a.timer = this.range(3, 8);
    }
    let speed = 0;
    if (a.mood !== 'feeding') {
      const sy = this.steer(a, a.mood === 'leaving' ? awayYaw : a.goalX, 1.8);
      if (sy !== null) {
        a.yaw = moveAngleToward(a.yaw, sy, 1.2 * dt);
        speed = a.mood === 'leaving' ? 0.92 : 0.36;
      }
    }
    this.moveGround(a, speed, dt);
    a.y = WATER_LEVEL;
  }

  private actHopper(
    a: AnimalState,
    awayYaw: number,
    near: number,
    dt: number,
    shy: number,
    length: number,
    high: number,
    duration: number,
  ): void {
    const fleeing = near < shy;
    if (a.hop > 0) {
      a.hop += dt / duration;
      const t = clamp(a.hop, 0, 1);
      a.x = a.homeX + (a.goalX - a.homeX) * t;
      a.z = a.homeZ + (a.goalZ - a.homeZ) * t;
      a.y = a.homeY + (a.goalY - a.homeY) * t + Math.sin(t * Math.PI) * high;
      if (a.hop >= 1) {
        a.hop = 0;
        a.x = a.goalX;
        a.y = a.goalY;
        a.z = a.goalZ;
        a.timer = fleeing ? 0.05 : this.rng() < 0.55 ? this.range(0.12, 0.42) : this.range(1.2, 4.8);
      }
      return;
    }

    a.mood = fleeing ? 'leaving' : a.timer > 1 ? 'feeding' : 'looking';
    if (fleeing) a.timer = Math.min(a.timer, 0.08);
    if (a.timer > 0) return;

    const wish = fleeing ? awayYaw + this.range(-0.6, 0.6) : a.yaw + this.range(-1.2, 1.2);
    const dist = length * (fleeing ? 1.5 : this.range(0.5, 1.0));
    const sy = this.steer(a, wish, dist);
    if (sy === null) {
      a.timer = 0.5;
      return;
    }
    a.yaw = sy;
    a.homeX = a.x;
    a.homeY = a.y;
    a.homeZ = a.z;
    a.goalX = a.x + Math.sin(sy) * dist;
    a.goalZ = a.z + Math.cos(sy) * dist;
    a.goalY = this.world.sampleHeight(a.goalX, a.goalZ);
    a.hop = 0.001;
  }

  private actSongbird(
    a: AnimalState,
    awayX: number,
    awayZ: number,
    awayYaw: number,
    near: number,
    dt: number,
  ): void {
    if (a.mood !== 'flying') {
      if (near < 6.5) {
        a.mood = 'flying';
        a.timer = this.range(3.5, 5.2);
        const jitter = this.range(-0.85, 0.85);
        const ca = Math.cos(jitter);
        const sa = Math.sin(jitter);
        const spd = this.range(3.2, 4.6);
        a.vx = (awayX * ca - awayZ * sa) * spd;
        a.vz = (awayX * sa + awayZ * ca) * spd;
        a.vy = this.range(2.2, 3.3);
        a.hop = 0;
        this.onSongbirdFlushed?.(a.x, a.y, a.z);
        return;
      }
      this.actHopper(a, awayYaw, near, dt, 0, 0.28, 0.09, 0.2);
      return;
    }
    a.vy += (0.85 - a.vy) * Math.min(1, 1.2 * dt);
    a.x += a.vx * dt;
    a.y += a.vy * dt;
    a.z += a.vz * dt;
    a.yaw = Math.atan2(a.vx, a.vz);
    if (a.timer < 0) a.gone = true;
  }

  private actSquirrel(a: AnimalState, near: number, dt: number): void {
    const baseG = this.world.sampleHeight(a.homeX, a.homeZ);
    if (near < 6 && a.goalY < baseG + 5) {
      a.goalY = baseG + this.range(5.8, 7.6);
    } else if (a.timer < 0) {
      a.goalY = baseG + this.range(0.4, 3.5);
      a.timer = this.range(2, 6);
    }
    const dash = ((a.age + a.seed * 7) % 1.9) < 1.1;
    const prevY = a.y;
    if (dash) {
      const spd = near < 6 ? 2.6 : 1.1;
      const diff = a.goalY - a.y;
      const step = spd * dt;
      a.y += Math.abs(diff) <= step ? diff : Math.sign(diff) * step;
    }
    a.vy = (a.y - prevY) / Math.max(dt, 1e-4);
    a.mood = Math.abs(a.y - prevY) > 1e-4 ? 'going' : 'looking';
  }

  private actFlutter(a: AnimalState, dt: number): void {
    const fly = a.kind === 'butterfly';
    const t = a.age * (fly ? 1.0 : 0.35) + a.seed * 40;
    const wx = Math.sin(t * 0.9) + 0.5 * Math.sin(t * 2.3);
    const wy = fly ? 0.5 * Math.sin(t * 3.1) : 0.45 * Math.sin(t * 1.7);
    const wz = Math.cos(t * 0.7) + 0.5 * Math.cos(t * 1.9);
    const spread = fly ? 1.4 : 1.0;
    const tx = a.homeX + wx * spread;
    const ty = Math.max(
      this.world.sampleHeight(tx, a.homeZ + wz * spread) + 0.25,
      a.homeY + (fly ? 0.7 : 0.9 + a.seed) + wy * spread,
    );
    const tz = a.homeZ + wz * spread;
    const dx = tx - a.x;
    const dy = ty - a.y;
    const dz = tz - a.z;
    const dist = Math.hypot(dx, dy, dz);
    const maxStep = (fly ? 1.15 : 0.42) * dt;
    if (dist > 1e-4) {
      const k = Math.min(1, maxStep / dist);
      a.x += dx * k;
      a.y += dy * k;
      a.z += dz * k;
      if (Math.hypot(dx, dz) > 1e-3) {
        a.yaw = Math.atan2(dx, dz);
      }
    }
  }
}
