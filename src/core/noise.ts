/**
 * Seeded hashing, deterministic PRNG, and coherent value noise utilities.
 * Pure TypeScript with zero rendering dependencies.
 */

export function clamp(x: number, min: number, max: number): number {
  return x < min ? min : x > max ? max : x;
}

export function lerp(a: number, b: number, t: number): number {
  return a + (b - a) * t;
}

export function smoothstep(edge0: number, edge1: number, x: number): number {
  const t = clamp((x - edge0) / (edge1 - edge0), 0, 1);
  return t * t * (3 - 2 * t);
}

export function smootherstep(edge0: number, edge1: number, x: number): number {
  const t = clamp((x - edge0) / (edge1 - edge0), 0, 1);
  return t * t * t * (t * (t * 6 - 15) + 10);
}

/** Deterministic 32-bit integer mix (Murmur3 finalizer style). */
export function hashInt(n: number): number {
  let h = n | 0;
  h = Math.imul(h ^ (h >>> 16), 0x85ebca6b);
  h = Math.imul(h ^ (h >>> 13), 0xc2b2ae35);
  return (h ^ (h >>> 16)) >>> 0;
}

export function hash2(seed: number, x: number, y: number): number {
  let h = hashInt(seed ^ 0x9e3779b9);
  h = hashInt(h ^ Math.imul(x | 0, 0x27d4eb2d));
  h = hashInt(h ^ Math.imul(y | 0, 0x165667b1));
  return h;
}

export function hash4(seed: number, kind: number, x: number, z: number): number {
  let h = hashInt(seed ^ 0x9e3779b9);
  h = hashInt(h ^ Math.imul(kind | 0, 0x7f4a7c15));
  h = hashInt(h ^ Math.imul(x | 0, 0x27d4eb2d));
  h = hashInt(h ^ Math.imul(z | 0, 0x165667b1));
  return h;
}

/** Maps a hash result to [0, 1). */
export function hashFloat(seed: number, x: number, y: number): number {
  return hash2(seed, x, y) / 4294967296;
}

/** Maps a 4-input scatter hash to [0, 1). */
export function scatterFloat(
  seed: number,
  kind: number,
  gridX: number,
  gridZ: number,
  salt = 0,
): number {
  return hashInt(hash4(seed, kind, gridX, gridZ) ^ Math.imul(salt, 0x45d9f3b)) / 4294967296;
}

/** Seeded PRNG for building procedural textures and meshes deterministically. */
export function createRng(seed: number): () => number {
  let s = seed | 0;
  return () => {
    s = (s + 0x6d2b79f5) | 0;
    let t = Math.imul(s ^ (s >>> 15), 1 | s);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

/** 2D smooth value noise in [0, 1]. */
export function valueNoise2D(x: number, y: number, seed = 1337): number {
  const xi = Math.floor(x);
  const yi = Math.floor(y);
  const xf = x - xi;
  const yf = y - yi;

  const u = xf * xf * (3 - 2 * xf);
  const v = yf * yf * (3 - 2 * yf);

  const a = hashFloat(seed, xi, yi);
  const b = hashFloat(seed, xi + 1, yi);
  const c = hashFloat(seed, xi, yi + 1);
  const d = hashFloat(seed, xi + 1, yi + 1);

  return lerp(lerp(a, b, u), lerp(c, d, u), v);
}

/** Signed 2D value noise in [-1, 1]. */
export function snoise2D(x: number, y: number, seed = 1337): number {
  return valueNoise2D(x, y, seed) * 2 - 1;
}

/** Multi-octave fractional Brownian motion in [-1, 1]. */
export function fbm2D(
  x: number,
  y: number,
  octaves = 4,
  seed = 1337,
  lacunarity = 2.03,
  gain = 0.5,
): number {
  let sum = 0;
  let amp = 0.5;
  let freq = 1;
  let norm = 0;

  for (let i = 0; i < octaves; i++) {
    sum += (valueNoise2D(x * freq, y * freq, seed + i * 1013) * 2 - 1) * amp;
    norm += amp;
    freq *= lacunarity;
    amp *= gain;
  }

  return sum / norm;
}

/** Ridged multifractal noise in [0, 1] for distant alpine silhouettes and drifts. */
export function ridged2D(x: number, y: number, octaves = 4, seed = 2027): number {
  let sum = 0;
  let amp = 0.55;
  let freq = 1;
  let norm = 0;

  for (let i = 0; i < octaves; i++) {
    const n = 1 - Math.abs(valueNoise2D(x * freq, y * freq, seed + i * 977) * 2 - 1);
    sum += n * n * amp;
    norm += amp;
    freq *= 2.07;
    amp *= 0.48;
  }

  return sum / norm;
}
