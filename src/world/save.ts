import { GRID_SIZE, LEGACY_GRID_SIZE } from './constants';
import { SerializedWorld } from './types';
import { WorldData } from './worldData';

export const SAVE_STORAGE_KEY = 'snow-valley.world.v1';
const SAVE_VERSION = 1;

/** Compact run-length encoding for Uint8Array -> base64 string. */
export function encodeRleBytes(bytes: Uint8Array): string {
  const out: number[] = [];
  let i = 0;
  while (i < bytes.length) {
    const val = bytes[i];
    let run = 1;
    while (i + run < bytes.length && bytes[i + run] === val && run < 255) {
      run++;
    }
    out.push(run, val);
    i += run;
  }
  const arr = new Uint8Array(out);
  if (typeof Buffer !== 'undefined') {
    return Buffer.from(arr).toString('base64');
  }
  let bin = '';
  const chunk = 0x8000;
  for (let p = 0; p < arr.length; p += chunk) {
    bin += String.fromCharCode(...arr.subarray(p, p + chunk));
  }
  return btoa(bin);
}

export function decodeRleBytes(b64: string, expectedLength: number): Uint8Array {
  let raw: Uint8Array;
  if (typeof Buffer !== 'undefined') {
    raw = new Uint8Array(Buffer.from(b64, 'base64'));
  } else {
    const bin = atob(b64);
    raw = new Uint8Array(bin.length);
    for (let i = 0; i < bin.length; i++) raw[i] = bin.charCodeAt(i);
  }
  const out = new Uint8Array(expectedLength);
  let pos = 0;
  for (let i = 0; i + 1 < raw.length && pos < expectedLength; i += 2) {
    const run = raw[i];
    const val = raw[i + 1];
    out.fill(val, pos, Math.min(expectedLength, pos + run));
    pos += run;
  }
  return out;
}

export function serializeWorld(
  world: WorldData,
  extra?: Pick<SerializedWorld, 'camera' | 'playerSpot'>,
): SerializedWorld {
  return {
    version: SAVE_VERSION,
    gridSize: GRID_SIZE,
    seed: world.seed,
    heightRle: encodeRleBytes(world.heightMap),
    waterRle: encodeRleBytes(world.waterMap),
    forestRle: encodeRleBytes(world.forestMap),
    meadowRle: encodeRleBytes(world.meadowMap),
    rocksRle: encodeRleBytes(world.rocksMap),
    cabins: world.cloneCabins(),
    nextCabinId: world.nextCabinId,
    camera: extra?.camera,
    playerSpot: extra?.playerSpot,
  };
}

function copyCenteredGrid(src: Uint8Array, srcSize: number, dst: Uint8Array, dstSize: number): void {
  if (srcSize === dstSize) {
    dst.set(src);
    return;
  }
  const offset = Math.floor((dstSize - srcSize) / 2);
  for (let z = 0; z < srcSize; z++) {
    const dz = z + offset;
    if (dz < 0 || dz >= dstSize) continue;
    const sRow = z * srcSize;
    const dRow = dz * dstSize;
    for (let x = 0; x < srcSize; x++) {
      const dx = x + offset;
      if (dx < 0 || dx >= dstSize) continue;
      dst[dRow + dx] = src[sRow + x];
    }
  }
}

export function deserializeWorld(data: SerializedWorld): {
  world: WorldData;
  camera?: SerializedWorld['camera'];
  playerSpot?: SerializedWorld['playerSpot'];
} {
  const srcSize =
    typeof data.gridSize === 'number' && data.gridSize > 0
      ? data.gridSize
      : LEGACY_GRID_SIZE;
  const expected = srcSize * srcSize;
  const world = new WorldData(data.seed);
  copyCenteredGrid(decodeRleBytes(data.heightRle, expected), srcSize, world.heightMap, GRID_SIZE);
  copyCenteredGrid(decodeRleBytes(data.waterRle, expected), srcSize, world.waterMap, GRID_SIZE);
  copyCenteredGrid(decodeRleBytes(data.forestRle, expected), srcSize, world.forestMap, GRID_SIZE);
  copyCenteredGrid(decodeRleBytes(data.meadowRle, expected), srcSize, world.meadowMap, GRID_SIZE);
  copyCenteredGrid(decodeRleBytes(data.rocksRle, expected), srcSize, world.rocksMap, GRID_SIZE);
  world.cabins = Array.isArray(data.cabins) ? data.cabins.map((c) => ({ ...c })) : [];
  world.nextCabinId = Math.max(
    data.nextCabinId || 1,
    world.cabins.reduce((m, c) => Math.max(m, c.id + 1), 1),
  );
  return { world, camera: data.camera, playerSpot: data.playerSpot };
}

export function saveWorldToStorage(
  world: WorldData,
  extra?: Pick<SerializedWorld, 'camera' | 'playerSpot'>,
): boolean {
  try {
    if (typeof localStorage === 'undefined') return false;
    const payload = JSON.stringify(serializeWorld(world, extra));
    localStorage.setItem(SAVE_STORAGE_KEY, payload);
    return true;
  } catch {
    return false;
  }
}

export function loadWorldFromStorage(): ReturnType<typeof deserializeWorld> | null {
  try {
    if (typeof localStorage === 'undefined') return null;
    const raw = localStorage.getItem(SAVE_STORAGE_KEY);
    if (!raw) return null;
    const parsed = JSON.parse(raw) as SerializedWorld;
    if (!parsed || parsed.version !== SAVE_VERSION || !parsed.heightRle) return null;
    return deserializeWorld(parsed);
  } catch {
    return null;
  }
}

export function clearWorldStorage(): void {
  try {
    if (typeof localStorage !== 'undefined') {
      localStorage.removeItem(SAVE_STORAGE_KEY);
    }
  } catch {
    // ignore storage errors
  }
}
