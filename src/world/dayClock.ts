/**
 * Pure day clock helpers (1 game hour = 5 real minutes; starts at 17:00).
 * Supports both Snow Valley and Misty Meadow atmospheric color keys.
 */

import type { EnvironmentId } from '../core/palette';

export const GAME_HOURS_PER_REAL_SECOND = 1 / 300; // 1 hour per 300s (5 minutes)
export const DAY_PRESET_HOURS = [6, 12, 17, 23] as const;

export function wrapHour(hour: number): number {
  const m = hour % 24;
  return m < 0 ? m + 24 : m;
}

export function formatHour(hour: number): string {
  const h = wrapHour(hour);
  const hh = Math.floor(h);
  const mm = Math.floor((h - hh) * 60);
  return `${String(hh).padStart(2, '0')}:${String(mm).padStart(2, '0')}`;
}

export function partOfDayLabel(hour: number): string {
  const h = wrapHour(hour);
  if (h >= 21.5 || h < 4.2) return 'Night';
  if (h < 8.6) return 'Dawn';
  if (h < 15.0) return 'Day';
  return 'Evening';
}

export function nextPresetHour(currentHour: number): number {
  const h = wrapHour(currentHour);
  for (const preset of DAY_PRESET_HOURS) {
    if (preset > h + 0.15) return preset;
  }
  return DAY_PRESET_HOURS[0];
}

export interface DayLook {
  skyZenith: [number, number, number];
  skyMid: [number, number, number];
  skyHorizonCool: [number, number, number];
  skyHorizonWarm: [number, number, number];
  sunGlow: [number, number, number];
  sunCore: [number, number, number];
  cloudShadow: [number, number, number];
  cloudLit: [number, number, number];
  mistCool: [number, number, number];
  mistWarm: [number, number, number];
  sunColor: [number, number, number];
  sunIntensity: number;
  hemiIntensity: number;
  shaftOpacity: number;
  nightFactor: number;
  cabinBounceScale: number;
}

const DAWN_LOOK: DayLook = {
  skyZenith: [0.52, 0.60, 0.78],
  skyMid: [0.96, 0.86, 0.77],
  skyHorizonCool: [0.90, 0.74, 0.73],
  skyHorizonWarm: [0.99, 0.78, 0.66],
  sunGlow: [1.0, 0.86, 0.62],
  sunCore: [1.0, 0.95, 0.72],
  cloudShadow: [0.72, 0.66, 0.80],
  cloudLit: [1.0, 0.88, 0.70],
  mistCool: [0.95, 0.85, 0.83],
  mistWarm: [1.0, 0.88, 0.80],
  sunColor: [1.0, 0.85, 0.68],
  sunIntensity: 1.55,
  hemiIntensity: 1.05,
  shaftOpacity: 0.14,
  nightFactor: 0.0,
  cabinBounceScale: 0.75,
};

const DAY_LOOK: DayLook = {
  skyZenith: [0.38, 0.56, 0.82],
  skyMid: [0.66, 0.80, 0.88],
  skyHorizonCool: [0.74, 0.84, 0.88],
  skyHorizonWarm: [0.86, 0.88, 0.86],
  sunGlow: [0.98, 0.95, 0.86],
  sunCore: [1.0, 0.98, 0.90],
  cloudShadow: [0.46, 0.63, 0.84],
  cloudLit: [0.78, 0.87, 0.90],
  mistCool: [0.82, 0.90, 0.92],
  mistWarm: [0.92, 0.92, 0.90],
  sunColor: [1.0, 0.96, 0.90],
  sunIntensity: 2.05,
  hemiIntensity: 1.32,
  shaftOpacity: 0.05,
  nightFactor: 0.0,
  cabinBounceScale: 0.25,
};

const EVENING_LOOK: DayLook = {
  skyZenith: [0.39, 0.49, 0.68],
  skyMid: [0.68, 0.75, 0.79],
  skyHorizonCool: [0.62, 0.70, 0.75],
  skyHorizonWarm: [0.98, 0.71, 0.61],
  sunGlow: [1.0, 0.82, 0.66],
  sunCore: [1.0, 0.94, 0.78],
  cloudShadow: [0.74, 0.58, 0.72],
  cloudLit: [0.99, 0.82, 0.68],
  mistCool: [0.68, 0.86, 0.89],
  mistWarm: [0.98, 0.84, 0.76],
  sunColor: [1.0, 0.84, 0.68],
  sunIntensity: 1.65,
  hemiIntensity: 1.0,
  shaftOpacity: 0.13,
  nightFactor: 0.0,
  cabinBounceScale: 1.0,
};

const NIGHT_LOOK: DayLook = {
  skyZenith: [0.05, 0.08, 0.22],
  skyMid: [0.14, 0.22, 0.43],
  skyHorizonCool: [0.19, 0.27, 0.48],
  skyHorizonWarm: [0.22, 0.30, 0.50],
  sunGlow: [0.34, 0.42, 0.66],
  sunCore: [0.55, 0.66, 0.90],
  cloudShadow: [0.06, 0.09, 0.25],
  cloudLit: [0.16, 0.24, 0.45],
  mistCool: [0.28, 0.38, 0.60],
  mistWarm: [0.32, 0.41, 0.62],
  sunColor: [0.52, 0.64, 0.90],
  sunIntensity: 0.42,
  hemiIntensity: 0.42,
  shaftOpacity: 0.015,
  nightFactor: 1.0,
  cabinBounceScale: 1.65,
};

// Misty Meadow reference color keys: luminous rose-peach sun side + turquoise-cerulean cool side
const MEADOW_DAWN: DayLook = {
  skyZenith: [0.34, 0.54, 0.78],
  skyMid: [0.76, 0.78, 0.88],
  skyHorizonCool: [0.68, 0.82, 0.90],
  skyHorizonWarm: [0.99, 0.78, 0.68],
  sunGlow: [1.0, 0.88, 0.68],
  sunCore: [1.0, 0.96, 0.80],
  cloudShadow: [0.64, 0.62, 0.78],
  cloudLit: [1.0, 0.90, 0.74],
  mistCool: [0.72, 0.88, 0.92],
  mistWarm: [0.98, 0.86, 0.78],
  sunColor: [1.0, 0.88, 0.72],
  sunIntensity: 1.95,
  hemiIntensity: 1.12,
  shaftOpacity: 0.19,
  nightFactor: 0.0,
  cabinBounceScale: 0.7,
};

const MEADOW_DAY: DayLook = {
  skyZenith: [0.18, 0.48, 0.78],
  skyMid: [0.40, 0.74, 0.89],
  skyHorizonCool: [0.56, 0.84, 0.92],
  skyHorizonWarm: [0.90, 0.90, 0.84],
  sunGlow: [1.0, 0.95, 0.82],
  sunCore: [1.0, 0.98, 0.90],
  cloudShadow: [0.44, 0.66, 0.84],
  cloudLit: [0.88, 0.94, 0.94],
  mistCool: [0.62, 0.84, 0.90],
  mistWarm: [0.92, 0.92, 0.88],
  sunColor: [1.0, 0.95, 0.86],
  sunIntensity: 2.35,
  hemiIntensity: 1.28,
  shaftOpacity: 0.08,
  nightFactor: 0.0,
  cabinBounceScale: 0.28,
};

const MEADOW_EVENING: DayLook = {
  skyZenith: [0.12, 0.46, 0.74],
  skyMid: [0.22, 0.65, 0.85],
  skyHorizonCool: [0.34, 0.76, 0.89],
  skyHorizonWarm: [0.97, 0.74, 0.64],
  sunGlow: [1.0, 0.86, 0.66],
  sunCore: [1.0, 0.96, 0.82],
  cloudShadow: [0.48, 0.48, 0.68],
  cloudLit: [1.0, 0.88, 0.74],
  mistCool: [0.38, 0.76, 0.88],
  mistWarm: [0.96, 0.82, 0.75],
  sunColor: [1.0, 0.82, 0.62],
  sunIntensity: 2.25,
  hemiIntensity: 0.98,
  shaftOpacity: 0.24,
  nightFactor: 0.0,
  cabinBounceScale: 1.2,
};

const MEADOW_NIGHT: DayLook = {
  skyZenith: [0.04, 0.09, 0.22],
  skyMid: [0.08, 0.22, 0.42],
  skyHorizonCool: [0.12, 0.30, 0.48],
  skyHorizonWarm: [0.20, 0.28, 0.46],
  sunGlow: [0.30, 0.44, 0.66],
  sunCore: [0.54, 0.68, 0.88],
  cloudShadow: [0.05, 0.10, 0.22],
  cloudLit: [0.14, 0.26, 0.44],
  mistCool: [0.18, 0.36, 0.54],
  mistWarm: [0.26, 0.36, 0.54],
  sunColor: [0.48, 0.66, 0.90],
  sunIntensity: 0.48,
  hemiIntensity: 0.46,
  shaftOpacity: 0.02,
  nightFactor: 1.0,
  cabinBounceScale: 1.85,
};

const SNOW_DAY_KEYS: Array<[number, DayLook]> = [
  [0.0, NIGHT_LOOK],
  [4.2, NIGHT_LOOK],
  [6.0, DAWN_LOOK],
  [8.6, DAY_LOOK],
  [15.0, DAY_LOOK],
  [17.0, EVENING_LOOK],
  [18.8, EVENING_LOOK],
  [21.3, NIGHT_LOOK],
  [24.0, NIGHT_LOOK],
];

const MEADOW_DAY_KEYS: Array<[number, DayLook]> = [
  [0.0, MEADOW_NIGHT],
  [4.2, MEADOW_NIGHT],
  [6.0, MEADOW_DAWN],
  [8.6, MEADOW_DAY],
  [15.0, MEADOW_DAY],
  [17.0, MEADOW_EVENING],
  [18.8, MEADOW_EVENING],
  [21.3, MEADOW_NIGHT],
  [24.0, MEADOW_NIGHT],
];

function lerpTriple(
  a: [number, number, number],
  b: [number, number, number],
  t: number,
  out: [number, number, number],
): void {
  out[0] = a[0] + (b[0] - a[0]) * t;
  out[1] = a[1] + (b[1] - a[1]) * t;
  out[2] = a[2] + (b[2] - a[2]) * t;
}

export function createDayLook(): DayLook {
  return {
    skyZenith: [...EVENING_LOOK.skyZenith],
    skyMid: [...EVENING_LOOK.skyMid],
    skyHorizonCool: [...EVENING_LOOK.skyHorizonCool],
    skyHorizonWarm: [...EVENING_LOOK.skyHorizonWarm],
    sunGlow: [...EVENING_LOOK.sunGlow],
    sunCore: [...EVENING_LOOK.sunCore],
    cloudShadow: [...EVENING_LOOK.cloudShadow],
    cloudLit: [...EVENING_LOOK.cloudLit],
    mistCool: [...EVENING_LOOK.mistCool],
    mistWarm: [...EVENING_LOOK.mistWarm],
    sunColor: [...EVENING_LOOK.sunColor],
    sunIntensity: EVENING_LOOK.sunIntensity,
    hemiIntensity: EVENING_LOOK.hemiIntensity,
    shaftOpacity: EVENING_LOOK.shaftOpacity,
    nightFactor: EVENING_LOOK.nightFactor,
    cabinBounceScale: EVENING_LOOK.cabinBounceScale,
  };
}

export function sampleDayLook(
  hour: number,
  out: DayLook = createDayLook(),
  environment: EnvironmentId = 'snow',
): DayLook {
  const keys = environment === 'meadow' ? MEADOW_DAY_KEYS : SNOW_DAY_KEYS;
  const h = wrapHour(hour);
  let next = 1;
  while (next < keys.length - 1 && h > keys[next][0]) next++;
  const [ha, a] = keys[next - 1];
  const [hb, b] = keys[next];
  const raw = Math.max(0, Math.min(1, (h - ha) / (hb - ha)));
  const t = raw * raw * (3 - 2 * raw);
  lerpTriple(a.skyZenith, b.skyZenith, t, out.skyZenith);
  lerpTriple(a.skyMid, b.skyMid, t, out.skyMid);
  lerpTriple(a.skyHorizonCool, b.skyHorizonCool, t, out.skyHorizonCool);
  lerpTriple(a.skyHorizonWarm, b.skyHorizonWarm, t, out.skyHorizonWarm);
  lerpTriple(a.sunGlow, b.sunGlow, t, out.sunGlow);
  lerpTriple(a.sunCore, b.sunCore, t, out.sunCore);
  lerpTriple(a.cloudShadow, b.cloudShadow, t, out.cloudShadow);
  lerpTriple(a.cloudLit, b.cloudLit, t, out.cloudLit);
  lerpTriple(a.mistCool, b.mistCool, t, out.mistCool);
  lerpTriple(a.mistWarm, b.mistWarm, t, out.mistWarm);
  lerpTriple(a.sunColor, b.sunColor, t, out.sunColor);
  out.sunIntensity = a.sunIntensity + (b.sunIntensity - a.sunIntensity) * t;
  out.hemiIntensity = a.hemiIntensity + (b.hemiIntensity - a.hemiIntensity) * t;
  out.shaftOpacity = a.shaftOpacity + (b.shaftOpacity - a.shaftOpacity) * t;
  out.nightFactor = a.nightFactor + (b.nightFactor - a.nightFactor) * t;
  out.cabinBounceScale = a.cabinBounceScale + (b.cabinBounceScale - a.cabinBounceScale) * t;
  return out;
}
