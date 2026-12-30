/**
 * World geometry, brush, and simulation constants.
 * Pure constants with zero rendering imports.
 */

export const LEGACY_GRID_SIZE = 384;
export const GRID_SIZE = 512;
export const CELL_SIZE = 1; // 1 m per cell
export const HALF_WORLD = GRID_SIZE * 0.5; // 256 m from origin to edge
export const WALK_RADIUS = 225; // beyond this radius terrain rises into wooded hills

export const CHUNK_SIZE = 64; // 8x8 chunks cover 512x512 cleanly
export const CHUNKS_PER_SIDE = GRID_SIZE / CHUNK_SIZE; // 8

export const WATER_LEVEL = -0.78;
export const RIVER_BED = -1.7;
export const HEIGHT_STEP = 0.25; // quarter-metre byte steps
export const MAX_HEIGHT_BYTE = 255;

export const MIN_BRUSH_RADIUS = 3;
export const MAX_BRUSH_RADIUS = 30;
export const DEFAULT_BRUSH_RADIUS = 12;
export const DAB_SPACING_FACTOR = 0.35; // stamp dabs every 0.35 x radius

export const UNDO_LIMIT = 64;

/** Maximum byte raise one single stroke may apply to a cell (holding still never spikes). */
export const MAX_HILLS_STROKE_DELTA = 14; // 14 * 0.25m = 3.5m max per stroke

/** Maximum water level paint byte (0 = dry, 255 = deep channel). */
export const MAX_WATER_BYTE = 255;

/** Layer keys for growing brushes. */
export const PAINT_LAYERS = ['forest', 'meadow', 'rocks'] as const;
export type PaintLayerKey = (typeof PAINT_LAYERS)[number];

/** Starting world coordinates for the default cabin in the starter valley. */
export const DEFAULT_SEED = 1337;
export const DEFAULT_START_HOUR = 17.0;
