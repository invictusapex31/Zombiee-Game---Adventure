/**
 * Centralized theme palettes for playable valley environments.
 * Changing or selecting a palette transforms the entire valley mood without
 * altering world data, deterministic scatter, or gameplay mechanics.
 */

export type EnvironmentId = 'snow' | 'meadow';

export interface ValleyPalette {
  id: EnvironmentId;
  name: string;
  shortLabel: string;
  timeLabel: string;
  isSnowy: boolean;

  // Sky dome
  skyZenith: string;
  skyMid: string;
  skyHorizonCool: string;
  skyHorizonWarm: string;
  skySunGlow: string;
  skySunCore: string;
  cloudShadow: string;
  cloudLit: string;

  // Mist & atmospheric depth
  mistColor: string;
  mistWarmColor: string;
  farRidge1: string;
  farRidge2: string;
  farRidge3: string;
  mountainColor: string;
  mountainSnow: string;

  // Lighting
  sunColor: string;
  sunIntensity: number;
  hemiSky: string;
  hemiGround: string;
  hemiIntensity: number;
  fillColor: string;
  fillIntensity: number;
  sunDirection: [number, number, number];
  shaftColor: string;
  shaftOpacity: number;

  // Terrain ground
  snowLit: string;
  snowMid: string;
  snowShade: string;
  snowDeepShade: string;
  meadowGrass: string;
  meadowOchre: string;
  meadowFrost: string;
  forestFloor: string;
  bankPebble: string;
  riverBed: string;

  // Overhead softer color wash palette
  washSnow: string;
  washShade: string;
  washMeadow: string;
  washForest: string;

  // Water
  waterShallow: string;
  waterDeep: string;
  waterFoam: string;
  waterGlint: string;

  // Foliage & rocks
  pineDark: string;
  pineMid: string;
  pineSnow: string;
  pineShadeTint: string;
  pineWarmTint: string;
  barkColor: string;
  cardWarmGrass: string;
  cardWarmBush: string;
  cardWarmFlower: string;
  cardShadeTint: string;
  rockDark: string;
  rockLit: string;
  rockCapLit: string;
  rockCapShade: string;

  // Cabin
  logWall: string;
  logDark: string;
  roofWood: string;
  roofCap: string;
  stoneBase: string;
  windowGlow: string;
  windowCore: string;
  lanternGlow: string;
  cabinBounce: string;
  smokeColor: string;
}

/** Evening (17:00) Snow Valley palette: warm rose & gold near the sun, dusty teal away, cool blue foreground shade. */
export const SNOW_VALLEY_EVENING: ValleyPalette = {
  id: 'snow',
  name: 'Snow Valley',
  shortLabel: 'Snow',
  timeLabel: 'Evening · 17:00',
  isSnowy: true,

  // Sky dome
  skyZenith: '#2c4663',
  skyMid: '#51758e',
  skyHorizonCool: '#8aa4ad',
  skyHorizonWarm: '#e7a995',
  skySunGlow: '#f6c58b',
  skySunCore: '#fff0cc',
  cloudShadow: '#5d6b86',
  cloudLit: '#f6c8a8',

  // Mist & atmospheric depth
  mistColor: '#98adc0',
  mistWarmColor: '#dec1b4',
  farRidge1: '#496378',
  farRidge2: '#668098',
  farRidge3: '#889db2',
  mountainColor: '#768ca4',
  mountainSnow: '#ebd3c6',

  // Lighting
  sunColor: '#ffbe86',
  sunIntensity: 2.35,
  hemiSky: '#7da1c4',
  hemiGround: '#3d516e',
  hemiIntensity: 0.92,
  fillColor: '#6d8eb8',
  fillIntensity: 0.52,
  sunDirection: [-0.62, 0.21, -0.75],
  shaftColor: '#ffd1a3',
  shaftOpacity: 0.14,

  // Terrain & snow
  snowLit: '#f4dfd4',
  snowMid: '#c6d4e3',
  snowShade: '#6d87ad',
  snowDeepShade: '#4a6287',
  meadowGrass: '#5c6650',
  meadowOchre: '#9e8462',
  meadowFrost: '#bcc8d4',
  forestFloor: '#2c3c36',
  bankPebble: '#4e555d',
  riverBed: '#253844',

  // Overhead softer color wash palette
  washSnow: '#d9e0e7',
  washShade: '#889fba',
  washMeadow: '#9a9379',
  washForest: '#4a665f',

  // Water
  waterShallow: '#587f8b',
  waterDeep: '#203d4f',
  waterFoam: '#e2ebf0',
  waterGlint: '#ffd5a4',

  // Foliage & rocks
  pineDark: '#1b3130',
  pineMid: '#2d4b44',
  pineSnow: '#e8dcd9',
  pineShadeTint: '#5a7599',
  pineWarmTint: '#f7d5b5',
  barkColor: '#3c2e26',
  cardWarmGrass: '#f7d8b5',
  cardWarmBush: '#f0d8c8',
  cardWarmFlower: '#ffdfc0',
  cardShadeTint: '#6a82a4',
  rockDark: '#3b424c',
  rockLit: '#7a787e',
  rockCapLit: '#f4dfd4',
  rockCapShade: '#6d87ad',

  // Cabin
  logWall: '#6f4830',
  logDark: '#3f281b',
  roofWood: '#3a2d28',
  roofCap: '#f4dfd4',
  stoneBase: '#5d6269',
  windowGlow: '#ffad47',
  windowCore: '#ffebc2',
  lanternGlow: '#ffc266',
  cabinBounce: '#ffab4f',
  smokeColor: '#d9d3d6',
};

/**
 * Misty Meadow Valley palette inspired by the attached storybook references
 * (approved-look.jpg & from-above-idea.jpg):
 * rose-peach sunset glow on the left, luminous turquoise-blue mist on the right,
 * lush wildflower hillside, deep evergreen spruce silhouettes, crimson autumn shrubs,
 * cerulean river with crisp dappled reflections, and warm timber cabin glow.
 */
export const MISTY_MEADOW_EVENING: ValleyPalette = {
  id: 'meadow',
  name: 'Misty Meadow',
  shortLabel: 'Meadow',
  timeLabel: 'Evening · 17:00',
  isSnowy: false,

  // Sky dome (rose-peach warm left -> vibrant cyan-cerulean right)
  skyZenith: '#1d6fb8',
  skyMid: '#37a4d6',
  skyHorizonCool: '#5bc3e2',
  skyHorizonWarm: '#f4bfa3',
  skySunGlow: '#ffd8a2',
  skySunCore: '#fff4d4',
  cloudShadow: '#6d6f9e',
  cloudLit: '#ffe1be',

  // Mist & atmospheric depth
  mistColor: '#66c0de',
  mistWarmColor: '#f2cfc0',
  farRidge1: '#1d5668',
  farRidge2: '#2d7c9c',
  farRidge3: '#5ca9ca',
  mountainColor: '#365884',
  mountainSnow: '#dfd8e4',

  // Lighting
  sunColor: '#ffc990',
  sunIntensity: 2.55,
  hemiSky: '#68b8de',
  hemiGround: '#24485c',
  hemiIntensity: 0.98,
  fillColor: '#4898c8',
  fillIntensity: 0.56,
  sunDirection: [-0.62, 0.21, -0.75],
  shaftColor: '#ffe0b8',
  shaftOpacity: 0.24,

  // Terrain (lush sunlit olive-gold hills -> cool teal-blue shaded foreground)
  snowLit: '#b99d62',
  snowMid: '#58744e',
  snowShade: '#2e5166',
  snowDeepShade: '#1d3654',
  meadowGrass: '#4c6d48',
  meadowOchre: '#b89f5c',
  meadowFrost: '#78967c',
  forestFloor: '#1c3b38',
  bankPebble: '#4e5562',
  riverBed: '#193d60',

  // Overhead softer color wash palette (twilight island look)
  washSnow: '#3d6d58',
  washShade: '#26445f',
  washMeadow: '#6c824f',
  washForest: '#183834',

  // Water (glowing turquoise shallows -> deep cerulean river -> white sky reflections)
  waterShallow: '#5cc0df',
  waterDeep: '#225e9c',
  waterFoam: '#d9eff8',
  waterGlint: '#ffe4be',

  // Foliage & rocks (deep evergreen spruce, sunlit meadow blades, crimson shrubs, blush flowers)
  pineDark: '#142f34',
  pineMid: '#234a46',
  pineSnow: '#356054',
  pineShadeTint: '#366886',
  pineWarmTint: '#ffd8aa',
  barkColor: '#3f2e25',
  cardWarmGrass: '#ffe4ad',
  cardWarmBush: '#f4c0b4',
  cardWarmFlower: '#ffece0',
  cardShadeTint: '#487492',
  rockDark: '#393e50',
  rockLit: '#706a7a',
  rockCapLit: '#6c8462',
  rockCapShade: '#324e62',

  // Cabin (warm cedar with mossy/rose-weathered roof & glowing amber windows)
  logWall: '#764930',
  logDark: '#3c2519',
  roofWood: '#52604c',
  roofCap: '#6d5e58',
  stoneBase: '#626570',
  windowGlow: '#ffad44',
  windowCore: '#fff0c4',
  lanternGlow: '#ffc468',
  cabinBounce: '#ffaf52',
  smokeColor: '#dcd9e2',
};

export const VALLEY_PALETTES: Record<EnvironmentId, ValleyPalette> = {
  snow: SNOW_VALLEY_EVENING,
  meadow: MISTY_MEADOW_EVENING,
};

export const ENVIRONMENT_LIST: readonly ValleyPalette[] = [
  SNOW_VALLEY_EVENING,
  MISTY_MEADOW_EVENING,
];
