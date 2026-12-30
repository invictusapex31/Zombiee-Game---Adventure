import { clamp, fbm2D, lerp, smoothstep } from '../core/noise';
import {
  DEFAULT_SEED,
  GRID_SIZE,
  HALF_WORLD,
  HEIGHT_STEP,
  PaintLayerKey,
  RIVER_BED,
  WALK_RADIUS,
  WATER_LEVEL,
} from './constants';
import { CabinRecord } from './types';

/**
 * Pure 512x512 world data grid centered on the origin (x, z in [-256, +256]).
 * Zero rendering dependencies so every rule and map can be unit-tested in Node.
 */
export class WorldData {
  readonly size = GRID_SIZE;
  readonly seed: number;

  /** Quarter-metre height raise steps (0..255 => 0..63.75 m above base terrain). */
  readonly heightMap: Uint8Array;
  /** Painted water intensity (0 = dry, 255 = carved river channel). */
  readonly waterMap: Uint8Array;
  /** One paint layer per growing brush. */
  readonly forestMap: Uint8Array;
  readonly meadowMap: Uint8Array;
  readonly rocksMap: Uint8Array;

  /** Lazily populated bilinear base terrain height cache (2 m spacing) for fast lookups. */
  private baseCache: Float32Array | null = null;
  private readonly cacheSide = GRID_SIZE / 2 + 1;

  cabins: CabinRecord[] = [];
  nextCabinId = 1;

  constructor(seed: number = DEFAULT_SEED) {
    this.seed = seed | 0;
    const total = GRID_SIZE * GRID_SIZE;
    this.heightMap = new Uint8Array(total);
    this.waterMap = new Uint8Array(total);
    this.forestMap = new Uint8Array(total);
    this.meadowMap = new Uint8Array(total);
    this.rocksMap = new Uint8Array(total);
  }

  private computeRawBaseHeight(x: number, z: number): number {
    const s = this.seed;
    const r = Math.hypot(x, z);

    let h =
      fbm2D(x * 0.012 + 3.1, z * 0.012 - 1.4, 4, s + 307) * 2.25 +
      fbm2D(x * 0.038 - 2.0, z * 0.038 + 4.2, 3, s + 719) * 0.42 +
      0.48;

    const centerCalm = smoothstep(38, 10, r);
    h = lerp(h, h * 0.42 + 0.45, centerCalm * 0.55);

    const rim = smoothstep(WALK_RADIUS - 32, WALK_RADIUS + 26, r);
    const hillNoise = fbm2D(x * 0.015 - 5.2, z * 0.015 + 3.7, 4, s + 911) * 0.5 + 0.5;
    h += rim * (9.5 + hillNoise * 19.5);

    const len = Math.max(1, r);
    const sunAlign = Math.max(0, (-x * 0.62 - z * 0.75) / len);
    h -= sunAlign * sunAlign * rim * 6.5;

    return h;
  }

  private ensureBaseCache(): Float32Array {
    if (this.baseCache) return this.baseCache;
    const side = this.cacheSide;
    const cache = new Float32Array(side * side);
    for (let iz = 0; iz < side; iz++) {
      const z = iz * 2 - HALF_WORLD;
      for (let ix = 0; ix < side; ix++) {
        const x = ix * 2 - HALF_WORLD;
        cache[iz * side + ix] = this.computeRawBaseHeight(x, z);
      }
    }
    this.baseCache = cache;
    return cache;
  }

  getLayer(key: PaintLayerKey): Uint8Array {
    if (key === 'forest') return this.forestMap;
    if (key === 'meadow') return this.meadowMap;
    return this.rocksMap;
  }

  /** World X/Z coordinate -> integer grid index [0, GRID_SIZE - 1]. */
  worldToCellX(x: number): number {
    return clamp(Math.floor(x + HALF_WORLD), 0, GRID_SIZE - 1);
  }

  worldToCellZ(z: number): number {
    return clamp(Math.floor(z + HALF_WORLD), 0, GRID_SIZE - 1);
  }

  cellToWorldX(ix: number): number {
    return ix - HALF_WORLD + 0.5;
  }

  cellToWorldZ(iz: number): number {
    return iz - HALF_WORLD + 0.5;
  }

  indexOf(ix: number, iz: number): number {
    return iz * GRID_SIZE + ix;
  }

  inBounds(ix: number, iz: number): boolean {
    return ix >= 0 && ix < GRID_SIZE && iz >= 0 && iz < GRID_SIZE;
  }

  /** Cached bilinear base terrain height (15x faster than re-running 11 octaves of fBm). */
  sampleBaseHeight(x: number, z: number): number {
    const cache = this.ensureBaseCache();
    const maxIdx = this.cacheSide - 1.001;
    const fx = clamp((x + HALF_WORLD) * 0.5, 0, maxIdx);
    const fz = clamp((z + HALF_WORLD) * 0.5, 0, maxIdx);
    const x0 = fx | 0;
    const z0 = fz | 0;
    const tx = fx - x0;
    const tz = fz - z0;
    const i00 = z0 * this.cacheSide + x0;
    const a = cache[i00] + (cache[i00 + 1] - cache[i00]) * tx;
    const i01 = i00 + this.cacheSide;
    const b = cache[i01] + (cache[i01 + 1] - cache[i01]) * tx;
    return a + (b - a) * tz;
  }

  /** Bilinear sample of any byte layer in [0..1]. */
  sampleByteLayer01(map: Uint8Array, x: number, z: number): number {
    const fx = clamp(x + HALF_WORLD - 0.5, 0, GRID_SIZE - 1.001);
    const fz = clamp(z + HALF_WORLD - 0.5, 0, GRID_SIZE - 1.001);
    const x0 = fx | 0;
    const z0 = fz | 0;
    const tx = fx - x0;
    const tz = fz - z0;
    const i00 = z0 * GRID_SIZE + x0;
    const v00 = map[i00];
    const v10 = map[i00 + 1];
    const v01 = map[i00 + GRID_SIZE];
    const v11 = map[i00 + GRID_SIZE + 1];
    const a = v00 + (v10 - v00) * tx;
    const b = v01 + (v11 - v01) * tx;
    return (a + (b - a) * tz) * (1 / 255);
  }

  /** Fast check if any cell within ±2 metres has painted water before running noise wobble. */
  private hasNearbyWater(x: number, z: number): boolean {
    const cx = clamp(Math.floor(x + HALF_WORLD), 0, GRID_SIZE - 1);
    const cz = clamp(Math.floor(z + HALF_WORLD), 0, GRID_SIZE - 1);
    const minX = cx > 2 ? cx - 2 : 0;
    const maxX = cx < GRID_SIZE - 3 ? cx + 2 : GRID_SIZE - 1;
    const minZ = cz > 2 ? cz - 2 : 0;
    const maxZ = cz < GRID_SIZE - 3 ? cz + 2 : GRID_SIZE - 1;
    const wm = this.waterMap;
    for (let iz = minZ; iz <= maxZ; iz++) {
      const row = iz * GRID_SIZE;
      for (let ix = minX; ix <= maxX; ix++) {
        if (wm[row + ix] > 0) return true;
      }
    }
    return false;
  }

  /**
   * Wobble the water sample with coherent noise so riverbanks never look ruled or grid-aligned.
   * Skips noise evaluation entirely on dry areas far from painted water.
   */
  sampleWater(x: number, z: number): number {
    if (!this.hasNearbyWater(x, z)) return 0;
    const wx = fbm2D(x * 0.09 + 2.3, z * 0.09 - 1.7, 2, this.seed + 557) * 1.45;
    const wz = fbm2D(x * 0.09 - 4.1, z * 0.09 + 3.1, 2, this.seed + 613) * 1.45;
    return this.sampleByteLayer01(this.waterMap, x + wx, z + wz);
  }

  /** Quarter-metre height raise value (in metres) interpolated smoothly. */
  sampleHeightRaise(x: number, z: number): number {
    return this.sampleByteLayer01(this.heightMap, x, z) * (255 * HEIGHT_STEP);
  }

  /** Uncarved land elevation before river bed subtraction. */
  sampleRawHeight(x: number, z: number): number {
    return this.sampleBaseHeight(x, z) + this.sampleHeightRaise(x, z);
  }

  /** Final ground height at world (x, z), carving smoothly down to RIVER_BED where water is painted. */
  sampleHeight(x: number, z: number): number {
    const raw = this.sampleRawHeight(x, z);
    const w = this.sampleWater(x, z);
    if (w <= 0.005) return raw;
    const carve = smoothstep(0.06, 0.72, w);
    const bedRipple = fbm2D(x * 0.22, z * 0.22, 1, this.seed + 1301) * 0.09;
    return lerp(raw, RIVER_BED + bedRipple, carve);
  }

  /** Water depth in metres (positive under water, negative on dry land). */
  sampleWaterDepth(x: number, z: number): number {
    return WATER_LEVEL - this.sampleHeight(x, z);
  }

  /** Approximate surface slope magnitude via central finite differences. */
  sampleSlope(x: number, z: number): number {
    const eps = 0.5;
    const dhx = (this.sampleHeight(x + eps, z) - this.sampleHeight(x - eps, z)) / (2 * eps);
    const dhz = (this.sampleHeight(x, z + eps) - this.sampleHeight(x, z - eps)) / (2 * eps);
    return Math.hypot(dhx, dhz);
  }

  sampleLayer(layer: PaintLayerKey, x: number, z: number): number {
    return this.sampleByteLayer01(this.getLayer(layer), x, z);
  }

  /** Clone cabin array cleanly. */
  cloneCabins(): CabinRecord[] {
    return this.cabins.map((c) => ({ ...c }));
  }

  /** Resets all painted byte layers and cabins to an empty misty valley. */
  clear(): void {
    this.heightMap.fill(0);
    this.waterMap.fill(0);
    this.forestMap.fill(0);
    this.meadowMap.fill(0);
    this.rocksMap.fill(0);
    this.cabins = [];
    this.nextCabinId = 1;
  }

  /** Deep clone for testing & snapshots. */
  clone(): WorldData {
    const copy = new WorldData(this.seed);
    copy.heightMap.set(this.heightMap);
    copy.waterMap.set(this.waterMap);
    copy.forestMap.set(this.forestMap);
    copy.meadowMap.set(this.meadowMap);
    copy.rocksMap.set(this.rocksMap);
    copy.cabins = this.cloneCabins();
    copy.nextCabinId = this.nextCabinId;
    return copy;
  }

  /** Exact byte equality check for determinism and undo unit tests. */
  equals(other: WorldData): boolean {
    if (this.seed !== other.seed) return false;
    if (this.cabins.length !== other.cabins.length) return false;
    for (let i = 0; i < this.cabins.length; i++) {
      const a = this.cabins[i];
      const b = other.cabins[i];
      if (
        a.id !== b.id ||
        Math.abs(a.x - b.x) > 1e-4 ||
        Math.abs(a.z - b.z) > 1e-4 ||
        Math.abs(a.rotY - b.rotY) > 1e-4 ||
        Math.abs(a.baseY - b.baseY) > 1e-4
      ) {
        return false;
      }
    }
    const maps: Array<[Uint8Array, Uint8Array]> = [
      [this.heightMap, other.heightMap],
      [this.waterMap, other.waterMap],
      [this.forestMap, other.forestMap],
      [this.meadowMap, other.meadowMap],
      [this.rocksMap, other.rocksMap],
    ];
    for (const [a, b] of maps) {
      for (let i = 0; i < a.length; i++) {
        if (a[i] !== b[i]) return false;
      }
    }
    return true;
  }
}

/**
 * Generates the initial playable Snow Valley matching Milestone 1's composition:
 * - Curving meltwater river sweeping from foreground toward the warm evening sunset gap
 * - Gentle snow knoll with a warm-windowed log cabin overlooking the bend
 * - Open winter meadow clearing with frosted dry sedges & riverbank rocks
 * - Sheltering snowy pine groves framing the valley & hills beyond
 */
export function createStarterValley(seed: number = DEFAULT_SEED): WorldData {
  const world = new WorldData(seed);

  const riverCenterX = (z: number) =>
    -2.8 +
    Math.sin(z * 0.048 + 0.45) * 6.4 +
    Math.sin(z * 0.019 - 0.8) * 5.2 +
    z * -0.06;

  const cabinX = 8.6;
  const cabinZ = -10.8;

  for (let iz = 0; iz < GRID_SIZE; iz++) {
    const z = world.cellToWorldZ(iz);
    const rcx = riverCenterX(z);
    const riverW = 4.4 + Math.sin(z * 0.09 + 1.2) * 1.1;

    for (let ix = 0; ix < GRID_SIZE; ix++) {
      const x = world.cellToWorldX(ix);
      const idx = iz * GRID_SIZE + ix;
      const r = Math.hypot(x, z);

      // Gentle hills framing left/right flanks & back ridge
      const dCabin = Math.hypot(x - cabinX, z - cabinZ);
      const dBehindCabin = Math.hypot(x - 16.5, z + 24.5);
      const dLeftRidge = Math.hypot(x + 28.0, z + 8.0);
      let raise = 0;
      raise += smoothstep(13.0, 2.5, dCabin) * 4.5; // cozy knoll
      raise += smoothstep(26.0, 4.0, dBehindCabin) * 14.0;
      raise += smoothstep(32.0, 6.0, dLeftRidge) * 18.0;

      // Keep outer valley hills softly varied across the expanded 512x512 basin
      const outer = smoothstep(45, 170, r);
      if (outer > 0.001) {
        const ridgeN = fbm2D(x * 0.022 + 1.7, z * 0.022 - 3.3, 3, seed + 223) * 0.5 + 0.5;
        raise += outer * ridgeN * 20.0;
      }

      // Carve curving meltwater river winding across the wider valley (avoiding cabin knoll)
      const distRiver = Math.abs(x - rcx);
      const riverMask =
        z > -185 && z < 175
          ? smoothstep(riverW + 2.4, riverW * 0.42, distRiver) * smoothstep(5.5, 10.5, dCabin)
          : 0;

      if (riverMask > 0.01) {
        world.waterMap[idx] = Math.round(clamp(riverMask * 255, 0, 255));
        raise *= 1 - riverMask;
      }

      world.heightMap[idx] = Math.round(clamp(raise, 0, 255));

      // Meadow clearing near the river bend & foreground
      const dClearing = Math.hypot(x + 0.5, z - 2.0);
      const clearing = smoothstep(30, 8, dClearing);
      const bankNear = smoothstep(10.5, 2.2, Math.max(0, distRiver - riverW));
      const meadowBase = clearing * 0.72 + bankNear * 0.55;
      if (meadowBase > 0.08 && riverMask < 0.99) {
        const mPatch = fbm2D(x * 0.08 + 1.4, z * 0.08 - 2.3, 3, seed + 443) * 0.5 + 0.5;
        const meadow = clamp(meadowBase * mPatch * 1.15, 0, 1) * (1 - riverMask);
        if (meadow > 0.08) {
          world.meadowMap[idx] = Math.round(clamp(meadow * 255, 0, 255));
        }
      }

      // Forest groves framing cabin, flanks, and rising outer hills (keeping hero sightline open!)
      const inSightline =
        x > -10.5 && x < 12.0 && z > -15.5 && z < 20.0;
      if (!inSightline && dCabin >= 8.4 && distRiver >= riverW + 2.2 && r < WALK_RADIUS + 18) {
        const shelterBehind = smoothstep(18, 7, Math.hypot(x - 14.5, z + 21.0)) * 0.85;
        const shelterLeft = smoothstep(18, 7, Math.hypot(x + 15.5, z + 13.0)) * 0.82;
        const ringBase = smoothstep(18, 42, r);
        const fPatch =
          ringBase > 0.001
            ? fbm2D(x * 0.036 - 4.2, z * 0.036 + 2.9, 3, seed + 773) * 0.5 + 0.5
            : 0;
        const forestRing = ringBase * (0.35 + 0.65 * fPatch);
        const forest = Math.max(forestRing, shelterBehind, shelterLeft);
        if (forest > 0.12) {
          world.forestMap[idx] = Math.round(clamp(forest * 255, 0, 255));
        }
      }

      // Riverbank boulders & rocky hillside accents
      if (Math.abs(distRiver - riverW) < 4.2 && dCabin > 6.5) {
        const rPatch = fbm2D(x * 0.12 + 6.1, z * 0.12 - 5.2, 2, seed + 937) * 0.5 + 0.5;
        const bankRock = smoothstep(4.2, 0.3, Math.abs(distRiver - riverW)) * smoothstep(0.62, 0.86, rPatch);
        if (bankRock > 0.2) {
          world.rocksMap[idx] = Math.round(clamp(bankRock * 230, 0, 255));
        }
      }
    }
  }

  // Place starter log cabin right on the knoll facing 3/4 toward river & evening sun
  world.cabins.push({
    id: world.nextCabinId++,
    x: cabinX,
    z: cabinZ,
    rotY: -0.22,
    baseY: world.sampleHeight(cabinX, cabinZ),
  });

  return world;
}
