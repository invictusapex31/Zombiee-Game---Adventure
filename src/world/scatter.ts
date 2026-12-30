import { scatterFloat } from '../core/noise';
import { WATER_LEVEL } from './constants';
import { PlantKindSpec } from './types';
import { WorldData } from './worldData';

export interface ScatteredInstance {
  gridX: number;
  gridZ: number;
  x: number;
  y: number;
  z: number;
  scale: number;
  rotY: number;
  tiltX: number;
  tiltZ: number;
  tint: number;
}

/**
 * Deterministic jittered-grid scatter for a single plant kind inside world bounds [minX..maxX, minZ..maxZ].
 * Every plant's position, rotation, and size depend ONLY on hash(seed, kind, gridX, gridZ).
 * Painting elsewhere can NEVER shift or change any plant inside an untouched cell.
 */
export function scatterKindInWorldRect(
  world: WorldData,
  spec: PlantKindSpec,
  minWX: number,
  minWZ: number,
  maxWX: number,
  maxWZ: number,
  maxCount = Infinity,
): ScatteredInstance[] {
  const results: ScatteredInstance[] = [];
  const spacing = spec.spacing;
  const gMinX = Math.floor(minWX / spacing);
  const gMaxX = Math.ceil(maxWX / spacing);
  const gMinZ = Math.floor(minWZ / spacing);
  const gMaxZ = Math.ceil(maxWZ / spacing);

  for (let gz = gMinZ; gz <= gMaxZ; gz++) {
    for (let gx = gMinX; gx <= gMaxX; gx++) {
      if (results.length >= maxCount) return results;

      const s = world.seed;
      const k = spec.kindIndex;

      // Fixed jittered position decided purely by hash(seed, kind, gx, gz)
      const jx = (scatterFloat(s, k, gx, gz, 1) - 0.5) * spacing * 0.84;
      const jz = (scatterFloat(s, k, gx, gz, 2) - 0.5) * spacing * 0.84;
      const x = (gx + 0.5) * spacing + jx;
      const z = (gz + 0.5) * spacing + jz;

      if (x < minWX || x >= maxWX || z < minWZ || z >= maxWZ) continue;

      const weight = world.sampleLayer(spec.layer, x, z);
      if (weight <= 0.14) continue;

      const chance = scatterFloat(s, k, gx, gz, 0);
      if (chance > weight * spec.density) continue;

      // Reject inside cabins footprint
      let blocked = false;
      for (const c of world.cabins) {
        if (Math.hypot(x - c.x, z - c.z) < 6.4) {
          blocked = true;
          break;
        }
      }
      if (blocked) continue;

      const y = world.sampleHeight(x, z);
      if (y < spec.minHeight || y > spec.maxHeight) continue;
      if (spec.waterClearance > -1.0 && y < WATER_LEVEL + spec.waterClearance) continue;

      const slope = world.sampleSlope(x, z);
      if (slope > spec.maxSlope) continue;

      const scaleT = scatterFloat(s, k, gx, gz, 3);
      results.push({
        gridX: gx,
        gridZ: gz,
        x,
        y,
        z,
        scale: spec.minScale + scaleT * (spec.maxScale - spec.minScale),
        rotY: scatterFloat(s, k, gx, gz, 4) * Math.PI * 2,
        tiltX: (scatterFloat(s, k, gx, gz, 5) - 0.5) * 0.055,
        tiltZ: (scatterFloat(s, k, gx, gz, 6) - 0.5) * 0.055,
        tint: scatterFloat(s, k, gx, gz, 7),
      });
    }
  }

  return results;
}
