import { PaintLayerKey } from './constants';

export type BrushId =
  | 'hills'
  | 'water'
  | 'forest'
  | 'meadow'
  | 'rocks'
  | 'cabin'
  | 'erase';

export interface CabinRecord {
  id: number;
  x: number;
  z: number;
  rotY: number;
  baseY: number;
}

export interface WorldRect {
  minX: number;
  minZ: number;
  maxX: number;
  maxZ: number;
}

export interface PlantKindSpec {
  id: string;
  kindIndex: number; // deterministic scatter hash ID
  layer: PaintLayerKey;
  spacing: number; // jittered grid cell size in metres
  density: number; // 0..1 spawn probability at full paint weight
  minScale: number;
  maxScale: number;
  maxSlope: number; // max terrain slope (|dh/dx| magnitude)
  minHeight: number; // relative to world Y
  maxHeight: number;
  waterClearance: number; // minimum dry height above water level
}

export interface BrushRecipe {
  layer: PaintLayerKey;
  label: string;
  plants: PlantKindSpec[];
  wildlife: string[];
}

export interface TileDelta {
  /** Linear cell indices (z * GRID_SIZE + x) touched during the stroke. */
  indices: Uint32Array;
  heightBefore: Uint8Array;
  heightAfter: Uint8Array;
  waterBefore: Uint8Array;
  waterAfter: Uint8Array;
  forestBefore: Uint8Array;
  forestAfter: Uint8Array;
  meadowBefore: Uint8Array;
  meadowAfter: Uint8Array;
  rocksBefore: Uint8Array;
  rocksAfter: Uint8Array;
  cabinsBefore: CabinRecord[] | null;
  cabinsAfter: CabinRecord[] | null;
  rect: WorldRect;
}

export interface SerializedWorld {
  version: number;
  gridSize?: number;
  seed: number;
  heightRle: string;
  waterRle: string;
  forestRle: string;
  meadowRle: string;
  rocksRle: string;
  cabins: CabinRecord[];
  nextCabinId: number;
  camera?: {
    targetX: number;
    targetZ: number;
    yaw: number;
    pitch: number;
    distance: number;
  };
  playerSpot?: {
    x: number;
    y: number;
    z: number;
    yaw: number;
    pitch: number;
  };
}
