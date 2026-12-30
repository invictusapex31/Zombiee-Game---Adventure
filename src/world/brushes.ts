import { clamp, smoothstep } from '../core/noise';
import {
  DAB_SPACING_FACTOR,
  GRID_SIZE,
  MAX_HEIGHT_BYTE,
  MAX_HILLS_STROKE_DELTA,
  MAX_WATER_BYTE,
  WALK_RADIUS,
  WATER_LEVEL,
} from './constants';
import { BrushId, CabinRecord, TileDelta, WorldRect } from './types';
import { WorldData } from './worldData';

interface CellSnapshot {
  h: number;
  w: number;
  f: number;
  m: number;
  r: number;
}

/**
 * Pure stroke engine for painting hills, water, forest, meadow, rocks, cabins, and erase/smooth.
 * - Stamps dabs every 0.35 x radius along the drag path
 * - Caps per-cell height delta per stroke so holding still NEVER builds a spike
 * - Records only the exact tiles touched for compact 64-step undo/redo
 * - Returns the exact dirty rectangle so land/ rebuilds only the changed chunks
 */
export class StrokeSession {
  readonly brush: BrushId;
  readonly radius: number;
  private readonly world: WorldData;
  private readonly beforeMap = new Map<number, CellSnapshot>();
  private readonly hillsApplied = new Map<number, number>();
  private readonly cabinsBefore: CabinRecord[];
  private cabinsChanged = false;
  private lastDabX = Number.NaN;
  private lastDabZ = Number.NaN;
  private rect: WorldRect = {
    minX: GRID_SIZE,
    minZ: GRID_SIZE,
    maxX: -1,
    maxZ: -1,
  };
  private dabCount = 0;

  constructor(world: WorldData, brush: BrushId, radius: number) {
    this.world = world;
    this.brush = brush;
    this.radius = radius;
    this.cabinsBefore = world.cloneCabins();
  }

  private captureBefore(idx: number): void {
    if (this.beforeMap.has(idx)) return;
    this.beforeMap.set(idx, {
      h: this.world.heightMap[idx],
      w: this.world.waterMap[idx],
      f: this.world.forestMap[idx],
      m: this.world.meadowMap[idx],
      r: this.world.rocksMap[idx],
    });
  }

  private expandRect(ix: number, iz: number): void {
    if (ix < this.rect.minX) this.rect.minX = ix;
    if (iz < this.rect.minZ) this.rect.minZ = iz;
    if (ix > this.rect.maxX) this.rect.maxX = ix;
    if (iz > this.rect.maxZ) this.rect.maxZ = iz;
  }

  /**
   * Moves the brush along the drag path, stamping dabs every 0.35 * radius.
   * Returns a dirty cell rect if any cells changed, or null if nothing changed.
   */
  applyDrag(x: number, z: number): WorldRect | null {
    if (this.brush === 'cabin') {
      // Cabin places once per click-start
      if (this.dabCount > 0) return null;
      this.dabCount++;
      return this.placeCabin(x, z);
    }

    const spacing = Math.max(1.0, this.radius * DAB_SPACING_FACTOR);
    if (Number.isNaN(this.lastDabX)) {
      this.lastDabX = x;
      this.lastDabZ = z;
      this.dabCount++;
      return this.stampDab(x, z);
    }

    const dx = x - this.lastDabX;
    const dz = z - this.lastDabZ;
    const dist = Math.hypot(dx, dz);
    if (dist < spacing * 0.5) {
      // Holding still applies a gentle capped dab without exceeding MAX_HILLS_STROKE_DELTA
      this.dabCount++;
      return this.stampDab(x, z);
    }

    const steps = Math.max(1, Math.floor(dist / spacing));
    let dirty: WorldRect | null = null;
    for (let s = 1; s <= steps; s++) {
      const t = s / steps;
      const sx = this.lastDabX + dx * t;
      const sz = this.lastDabZ + dz * t;
      const r = this.stampDab(sx, sz);
      if (r) {
        dirty = dirty
          ? {
              minX: Math.min(dirty.minX, r.minX),
              minZ: Math.min(dirty.minZ, r.minZ),
              maxX: Math.max(dirty.maxX, r.maxX),
              maxZ: Math.max(dirty.maxZ, r.maxZ),
            }
          : r;
      }
      this.dabCount++;
    }
    this.lastDabX = x;
    this.lastDabZ = z;
    return dirty;
  }

  private stampDab(wx: number, wz: number): WorldRect | null {
    const r = this.radius;
    const minIX = Math.max(0, this.world.worldToCellX(wx - r - 1));
    const maxIX = Math.min(GRID_SIZE - 1, this.world.worldToCellX(wx + r + 1));
    const minIZ = Math.max(0, this.world.worldToCellZ(wz - r - 1));
    const maxIZ = Math.min(GRID_SIZE - 1, this.world.worldToCellZ(wz + r + 1));

    let changed = false;
    const localRect: WorldRect = {
      minX: GRID_SIZE,
      minZ: GRID_SIZE,
      maxX: -1,
      maxZ: -1,
    };

    // For smooth/erase, pre-compute neighbor height average gently without mutating in-place mid-pass
    let avgHeightByte = 0;
    if (this.brush === 'erase') {
      let sum = 0;
      let cnt = 0;
      for (let iz = minIZ; iz <= maxIZ; iz++) {
        for (let ix = minIX; ix <= maxIX; ix++) {
          const d = Math.hypot(this.world.cellToWorldX(ix) - wx, this.world.cellToWorldZ(iz) - wz);
          if (d <= r) {
            sum += this.world.heightMap[iz * GRID_SIZE + ix];
            cnt++;
          }
        }
      }
      avgHeightByte = cnt > 0 ? sum / cnt : 0;

      // Also remove cabins touched directly by the erase brush
      const beforeLen = this.world.cabins.length;
      this.world.cabins = this.world.cabins.filter((c) => Math.hypot(c.x - wx, c.z - wz) > Math.max(3.8, r * 0.65));
      if (this.world.cabins.length !== beforeLen) {
        this.cabinsChanged = true;
        changed = true;
      }
    }

    for (let iz = minIZ; iz <= maxIZ; iz++) {
      const cz = this.world.cellToWorldZ(iz);
      for (let ix = minIX; ix <= maxIX; ix++) {
        const cx = this.world.cellToWorldX(ix);
        const dist = Math.hypot(cx - wx, cz - wz);
        if (dist > r) continue;

        const falloff = smoothstep(r, r * 0.18, dist);
        if (falloff <= 0.001) continue;

        const idx = iz * GRID_SIZE + ix;
        let touched = false;

        if (this.brush === 'hills') {
          // Per-stroke cap ensures holding still forms a soft plateau mound, NEVER a spike
          const prevApplied = this.hillsApplied.get(idx) ?? 0;
          const capForCell = Math.max(1, Math.round(MAX_HILLS_STROKE_DELTA * falloff));
          if (prevApplied < capForCell) {
            const step = Math.min(capForCell - prevApplied, Math.max(1, Math.round(3 * falloff)));
            const before = this.world.heightMap[idx];
            const after = clamp(before + step, 0, MAX_HEIGHT_BYTE);
            if (after !== before) {
              this.captureBefore(idx);
              this.world.heightMap[idx] = after;
              // Gently push water away from raised dry hill crests
              if (this.world.waterMap[idx] > 0 && falloff > 0.45) {
                this.world.waterMap[idx] = Math.max(0, this.world.waterMap[idx] - 32);
              }
              this.hillsApplied.set(idx, prevApplied + (after - before));
              touched = true;
            }
          }
        } else if (this.brush === 'water') {
          const before = this.world.waterMap[idx];
          const target = Math.round(MAX_WATER_BYTE * smoothstep(r, r * 0.25, dist));
          const after = Math.max(before, clamp(Math.round(before + (target - before) * 0.55 + 48 * falloff), 0, MAX_WATER_BYTE));
          if (after !== before) {
            this.captureBefore(idx);
            this.world.waterMap[idx] = after;
            // Clear foliage right under deep painted water
            if (after > 110) {
              this.world.forestMap[idx] = Math.round(this.world.forestMap[idx] * 0.25);
              this.world.meadowMap[idx] = Math.round(this.world.meadowMap[idx] * 0.2);
            }
            touched = true;
          }
        } else if (this.brush === 'forest' || this.brush === 'meadow' || this.brush === 'rocks') {
          const map = this.world.getLayer(this.brush);
          const before = map[idx];
          const gain = Math.round(90 * falloff);
          const after = clamp(before + gain, 0, 255);
          if (after !== before) {
            this.captureBefore(idx);
            map[idx] = after;
            touched = true;
          }
        } else if (this.brush === 'erase') {
          const prevH = this.world.heightMap[idx];
          const prevW = this.world.waterMap[idx];
          const prevF = this.world.forestMap[idx];
          const prevM = this.world.meadowMap[idx];
          const prevR = this.world.rocksMap[idx];

          // Smooth hills toward local average (and slowly soften back down)
          const nextH = Math.round(prevH + (avgHeightByte * 0.9 - prevH) * 0.22 * falloff);
          const fade = 1 - 0.65 * falloff;
          const nextW = Math.round(prevW * fade);
          const nextF = Math.round(prevF * fade);
          const nextM = Math.round(prevM * fade);
          const nextR = Math.round(prevR * fade);

          if (
            nextH !== prevH ||
            nextW !== prevW ||
            nextF !== prevF ||
            nextM !== prevM ||
            nextR !== prevR
          ) {
            this.captureBefore(idx);
            this.world.heightMap[idx] = clamp(nextH, 0, MAX_HEIGHT_BYTE);
            this.world.waterMap[idx] = nextW < 8 ? 0 : nextW;
            this.world.forestMap[idx] = nextF < 8 ? 0 : nextF;
            this.world.meadowMap[idx] = nextM < 8 ? 0 : nextM;
            this.world.rocksMap[idx] = nextR < 8 ? 0 : nextR;
            touched = true;
          }
        }

        if (touched) {
          changed = true;
          this.expandRect(ix, iz);
          if (ix < localRect.minX) localRect.minX = ix;
          if (iz < localRect.minZ) localRect.minZ = iz;
          if (ix > localRect.maxX) localRect.maxX = ix;
          if (iz > localRect.maxZ) localRect.maxZ = iz;
        }
      }
    }

    return changed ? localRect : null;
  }

  private placeCabin(wx: number, wz: number): WorldRect | null {
    // Keep cabins inside walking radius & on dry land away from other cabins
    if (Math.hypot(wx, wz) > WALK_RADIUS - 14) return null;
    if (this.world.sampleHeight(wx, wz) < WATER_LEVEL + 0.35) return null;
    for (const c of this.world.cabins) {
      if (Math.hypot(c.x - wx, c.z - wz) < 11.5) return null;
    }

    // Gently flatten a cozy pad under the cabin & clear trees inside its footprint
    const padR = 7.5;
    const targetRaise = Math.round(clamp(this.world.sampleHeightRaise(wx, wz) / 0.25, 0, MAX_HEIGHT_BYTE));
    const minIX = Math.max(0, this.world.worldToCellX(wx - padR));
    const maxIX = Math.min(GRID_SIZE - 1, this.world.worldToCellX(wx + padR));
    const minIZ = Math.max(0, this.world.worldToCellZ(wz - padR));
    const maxIZ = Math.min(GRID_SIZE - 1, this.world.worldToCellZ(wz + padR));

    for (let iz = minIZ; iz <= maxIZ; iz++) {
      const cz = this.world.cellToWorldZ(iz);
      for (let ix = minIX; ix <= maxIX; ix++) {
        const cx = this.world.cellToWorldX(ix);
        const d = Math.hypot(cx - wx, cz - wz);
        if (d > padR) continue;
        const idx = iz * GRID_SIZE + ix;
        const t = smoothstep(padR, 3.8, d);
        this.captureBefore(idx);
        this.world.heightMap[idx] = Math.round(this.world.heightMap[idx] + (targetRaise - this.world.heightMap[idx]) * t);
        if (d < 6.5) {
          this.world.forestMap[idx] = 0;
          this.world.rocksMap[idx] = 0;
        }
        this.expandRect(ix, iz);
      }
    }

    // Face cabin gently toward the valley center / camera
    const rotY = Math.atan2(-wx, -wz) * 0.45 - 0.15;
    this.world.cabins.push({
      id: this.world.nextCabinId++,
      x: wx,
      z: wz,
      rotY,
      baseY: this.world.sampleHeight(wx, wz),
    });
    this.cabinsChanged = true;

    return {
      minX: minIX,
      minZ: minIZ,
      maxX: maxIX,
      maxZ: maxIZ,
    };
  }

  /** Finalizes the stroke into a compact TileDelta storing ONLY touched cells. */
  commit(): TileDelta | null {
    const count = this.beforeMap.size;
    if (count === 0 && !this.cabinsChanged) return null;

    const indices = new Uint32Array(count);
    const heightBefore = new Uint8Array(count);
    const heightAfter = new Uint8Array(count);
    const waterBefore = new Uint8Array(count);
    const waterAfter = new Uint8Array(count);
    const forestBefore = new Uint8Array(count);
    const forestAfter = new Uint8Array(count);
    const meadowBefore = new Uint8Array(count);
    const meadowAfter = new Uint8Array(count);
    const rocksBefore = new Uint8Array(count);
    const rocksAfter = new Uint8Array(count);

    let k = 0;
    for (const [idx, snap] of this.beforeMap.entries()) {
      indices[k] = idx;
      heightBefore[k] = snap.h;
      heightAfter[k] = this.world.heightMap[idx];
      waterBefore[k] = snap.w;
      waterAfter[k] = this.world.waterMap[idx];
      forestBefore[k] = snap.f;
      forestAfter[k] = this.world.forestMap[idx];
      meadowBefore[k] = snap.m;
      meadowAfter[k] = this.world.meadowMap[idx];
      rocksBefore[k] = snap.r;
      rocksAfter[k] = this.world.rocksMap[idx];
      k++;
    }

    return {
      indices,
      heightBefore,
      heightAfter,
      waterBefore,
      waterAfter,
      forestBefore,
      forestAfter,
      meadowBefore,
      meadowAfter,
      rocksBefore,
      rocksAfter,
      cabinsBefore: this.cabinsChanged ? this.cabinsBefore : null,
      cabinsAfter: this.cabinsChanged ? this.world.cloneCabins() : null,
      rect: { ...this.rect },
    };
  }
}
