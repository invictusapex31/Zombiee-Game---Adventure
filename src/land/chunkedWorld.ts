import * as THREE from 'three';
import { fbm2D } from '../core/noise';
import { ValleyPalette } from '../core/palette';
import {
  CabinInstance,
  CabinInteractable,
  CabinInteractableKind,
  CabinMaterialBank,
  buildCabinInstance,
} from '../scenery/cabinBuilder';
import { ProceduralTextureSet } from '../scenery/textures';
import {
  CHUNK_SIZE,
  CHUNKS_PER_SIDE,
  GRID_SIZE,
  HALF_WORLD,
  WATER_LEVEL,
} from '../world/constants';
import { BRUSH_RECIPES } from '../world/recipes';
import { scatterKindInWorldRect } from '../world/scatter';
import { WorldRect } from '../world/types';
import { WorldData } from '../world/worldData';
import { DayLook } from '../world/dayClock';

const TERRAIN_VERTS_PER_SIDE = 33; // 2m vertex spacing per 64m chunk (smooth & fast!)
const MAX_CABIN_GLOW_LIGHTS = 6;

function buildPineTierGeometry(): THREE.BufferGeometry {
  const positions: number[] = [];
  const normals: number[] = [];
  const uvs: number[] = [];
  const indices: number[] = [];
  const planes = 3;
  let vertOffset = 0;

  for (let p = 0; p < planes; p++) {
    const yaw = (p / planes) * Math.PI;
    const cy = Math.cos(yaw);
    const sy = Math.sin(yaw);
    // 1x1 quad per crossed plane (6 tris/tier vs 24 tris/tier — 4x fewer triangles, same silhouette)
    const segU = 1;
    const segV = 1;
    for (let iv = 0; iv <= segV; iv++) {
      const v = iv / segV;
      const y = (v - 0.85) * 2.15 + (1 - v) * -0.35;
      const spread = 1.0 - v * 0.45;
      for (let iu = 0; iu <= segU; iu++) {
        const u = iu / segU;
        const lx = (u - 0.5) * 2.4 * spread;
        const lz = (1 - v) * 0.14;
        const wx = lx * cy - lz * sy;
        const wz = lx * sy + lz * cy;
        positions.push(wx, y, wz);
        const nl = Math.hypot(wx * 0.45, 0.82, wz * 0.45);
        normals.push((wx * 0.45) / nl, 0.82 / nl, (wz * 0.45) / nl);
        uvs.push(u, v);
      }
    }
    indices.push(vertOffset, vertOffset + 1, vertOffset + 2);
    indices.push(vertOffset + 1, vertOffset + 3, vertOffset + 2);
    vertOffset += 4;
  }
  const geo = new THREE.BufferGeometry();
  geo.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
  geo.setAttribute('normal', new THREE.Float32BufferAttribute(normals, 3));
  geo.setAttribute('uv', new THREE.Float32BufferAttribute(uvs, 2));
  geo.setIndex(indices);
  return geo;
}

function buildCrossedCardGeometry(width: number, height: number): THREE.BufferGeometry {
  const positions: number[] = [];
  const uvs: number[] = [];
  const indices: number[] = [];
  let offset = 0;
  for (let i = 0; i < 2; i++) {
    const a = (i / 2) * Math.PI + 0.35;
    const dx = Math.cos(a) * width * 0.5;
    const dz = Math.sin(a) * width * 0.5;
    positions.push(-dx, 0, -dz, dx, 0, dz, -dx * 1.08, height, -dz * 1.08, dx * 1.08, height, dz * 1.08);
    uvs.push(0, 0, 1, 0, 0, 1, 1, 1);
    indices.push(offset, offset + 1, offset + 2, offset + 1, offset + 3, offset + 2);
    offset += 4;
  }
  const geo = new THREE.BufferGeometry();
  geo.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
  geo.setAttribute('uv', new THREE.Float32BufferAttribute(uvs, 2));
  geo.setIndex(indices);
  geo.computeVertexNormals();
  return geo;
}

const CLOSE_CARD_DIST_SQ = 92 * 92;
const MID_PROP_DIST_SQ = 148 * 148;
const TREE_DIST_SQ = 235 * 235;
const SHADOW_TRUNK_DIST_SQ = 95 * 95;

interface ChunkEntry {
  cx: number;
  cz: number;
  centerX: number;
  centerZ: number;
  group: THREE.Group;
  terrainMesh: THREE.Mesh;
  terrainPos: Float32Array;
  terrainNorm: Float32Array;
  terrainPaint: Float32Array;
  waterMesh: THREE.Mesh | null;
  waterPos: Float32Array | null;
  waterDepth: Float32Array | null;
  closeCards: THREE.InstancedMesh[];
  midProps: THREE.InstancedMesh[];
  trees: THREE.InstancedMesh[];
  solidColliders: Array<{ x: number; y: number; z: number; radius: number; height: number }>;
  propDisposables: Array<{ dispose: () => void }>;
}

/**
 * Turns the 384x384 WorldData grid into 6x6 visible chunks (64x64 m each).
 * Rebuilds ONLY the chunks overlapped by a stroke's dirty WorldRect.
 */
export class ChunkedWorld {
  readonly group = new THREE.Group();
  readonly terrainMeshes: THREE.Mesh[] = [];
  private readonly chunks: ChunkEntry[] = [];
  private readonly cabins = new Map<number, CabinInstance>();
  private readonly cabinBank: CabinMaterialBank;

  // Shared shaders & geometries
  private readonly terrainMat: THREE.ShaderMaterial;
  private readonly waterMat: THREE.ShaderMaterial;
  private readonly pineTierMat: THREE.ShaderMaterial;
  private readonly trunkMat: THREE.MeshStandardMaterial;
  private readonly grassMat: THREE.ShaderMaterial;
  private readonly bushMat: THREE.ShaderMaterial;
  private readonly flowerMat: THREE.ShaderMaterial;
  private readonly rockMat: THREE.ShaderMaterial;

  private readonly trunkGeo: THREE.CylinderGeometry;
  private readonly pineTierGeo: THREE.BufferGeometry;
  private readonly grassGeo: THREE.BufferGeometry;
  private readonly bushGeo: THREE.BufferGeometry;
  private readonly flowerGeo: THREE.BufferGeometry;
  private readonly rockGeo: THREE.IcosahedronGeometry;

  private readonly dummy = new THREE.Object3D();
  private readonly tmpColor = new THREE.Color();
  private readonly cabinPositionsUniform: THREE.Vector4[];
  private readonly sharedIndices: THREE.BufferAttribute;
  private readonly textures: ProceduralTextureSet;
  private isSnowy: boolean;
  private readonly heightBuf = new Float32Array(
    (TERRAIN_VERTS_PER_SIDE + 2) * (TERRAIN_VERTS_PER_SIDE + 2),
  );

  constructor(
    private world: WorldData,
    palette: ValleyPalette,
    textures: ProceduralTextureSet,
  ) {
    this.textures = textures;
    this.isSnowy = palette.isSnowy;
    const sunDir = new THREE.Vector3(...palette.sunDirection).normalize();
    this.cabinPositionsUniform = Array.from(
      { length: MAX_CABIN_GLOW_LIGHTS },
      () => new THREE.Vector4(9999, 0, 9999, 0),
    );
    this.cabinBank = new CabinMaterialBank(palette, textures);

    const quadCount = (TERRAIN_VERTS_PER_SIDE - 1) * (TERRAIN_VERTS_PER_SIDE - 1);
    const idxArr = new Uint16Array(quadCount * 6);
    let ptr = 0;
    for (let iz = 0; iz < TERRAIN_VERTS_PER_SIDE - 1; iz++) {
      for (let ix = 0; ix < TERRAIN_VERTS_PER_SIDE - 1; ix++) {
        const a = iz * TERRAIN_VERTS_PER_SIDE + ix;
        const b = a + 1;
        const c = a + TERRAIN_VERTS_PER_SIDE;
        const d = c + 1;
        idxArr[ptr++] = a;
        idxArr[ptr++] = c;
        idxArr[ptr++] = b;
        idxArr[ptr++] = b;
        idxArr[ptr++] = c;
        idxArr[ptr++] = d;
      }
    }
    this.sharedIndices = new THREE.BufferAttribute(idxArr, 1);

    // Terrain ShaderMaterial supporting layered brush grain, meadow/forest washes, water banks,
    // overhead watercolor wash blending, and warm glow pools from placed cabins!
    this.terrainMat = new THREE.ShaderMaterial({
      uniforms: {
        uTime: { value: 0 },
        uOverhead: { value: 0 },
        uFogScale: { value: 1.0 },
        uBrushTex: { value: textures.brushGrain },
        uSunDir: { value: sunDir },
        uSunColor: { value: new THREE.Color(palette.sunColor) },
        uSnowLit: { value: new THREE.Color(palette.snowLit) },
        uSnowMid: { value: new THREE.Color(palette.snowMid) },
        uSnowShade: { value: new THREE.Color(palette.snowShade) },
        uSnowDeepShade: { value: new THREE.Color(palette.snowDeepShade) },
        uMeadowGrass: { value: new THREE.Color(palette.meadowGrass) },
        uMeadowOchre: { value: new THREE.Color(palette.meadowOchre) },
        uMeadowFrost: { value: new THREE.Color(palette.meadowFrost) },
        uForestFloor: { value: new THREE.Color('#2c3c36') },
        uBankPebble: { value: new THREE.Color(palette.bankPebble) },
        uRiverBed: { value: new THREE.Color(palette.riverBed) },
        uWashSnow: { value: new THREE.Color(palette.washSnow) },
        uWashShade: { value: new THREE.Color(palette.washShade) },
        uWashMeadow: { value: new THREE.Color(palette.washMeadow) },
        uWashForest: { value: new THREE.Color('#4a665f') },
        uMistColor: { value: new THREE.Color(palette.mistColor) },
        uMistWarm: { value: new THREE.Color(palette.mistWarmColor) },
        uCabinGlow: { value: new THREE.Color(palette.cabinBounce) },
        uCabins: { value: this.cabinPositionsUniform },
        uCabinCount: { value: 0 },
        uWaterLevel: { value: WATER_LEVEL },
        uCameraPos: { value: new THREE.Vector3() },
        uSnowTrailTex: { value: null as THREE.Texture | null },
        uSnowTrailCenter: { value: new THREE.Vector2(0, 0) },
        uSnowTrailSize: { value: 24.0 },
        uSnowTrailActive: { value: 0.0 },
      },
      vertexShader: `
        attribute vec3 aPaint; // x: forest, y: meadow, z: rocks
        varying vec3 vWorldPos;
        varying vec3 vWorldNormal;
        varying vec3 vPaint;
        void main() {
          vec4 wp = modelMatrix * vec4(position, 1.0);
          vWorldPos = wp.xyz;
          vWorldNormal = normalize(mat3(modelMatrix) * normal);
          vPaint = aPaint;
          gl_Position = projectionMatrix * viewMatrix * wp;
        }
      `,
      fragmentShader: `
        uniform float uOverhead;
        uniform float uFogScale;
        uniform sampler2D uBrushTex;
        uniform vec3 uSunDir;
        uniform vec3 uSunColor;
        uniform vec3 uSnowLit;
        uniform vec3 uSnowMid;
        uniform vec3 uSnowShade;
        uniform vec3 uSnowDeepShade;
        uniform vec3 uMeadowGrass;
        uniform vec3 uMeadowOchre;
        uniform vec3 uMeadowFrost;
        uniform vec3 uForestFloor;
        uniform vec3 uBankPebble;
        uniform vec3 uRiverBed;
        uniform vec3 uWashSnow;
        uniform vec3 uWashShade;
        uniform vec3 uWashMeadow;
        uniform vec3 uWashForest;
        uniform vec3 uMistColor;
        uniform vec3 uMistWarm;
        uniform vec3 uCabinGlow;
        uniform vec4 uCabins[${MAX_CABIN_GLOW_LIGHTS}];
        uniform int uCabinCount;
        uniform float uWaterLevel;
        uniform vec3 uCameraPos;
        uniform sampler2D uSnowTrailTex;
        uniform vec2 uSnowTrailCenter;
        uniform float uSnowTrailSize;
        uniform float uSnowTrailActive;

        varying vec3 vWorldPos;
        varying vec3 vWorldNormal;
        varying vec3 vPaint;

        void main() {
          vec3 N = normalize(vWorldNormal);
          vec3 L = normalize(uSunDir);
          vec3 V = normalize(uCameraPos - vWorldPos);
          float dist = length(vWorldPos - uCameraPos);

          vec3 gMacro = texture2D(uBrushTex, vWorldPos.xz * 0.016 + vec2(0.13, 0.27)).rgb;
          vec3 gMid = texture2D(uBrushTex, vWorldPos.xz * 0.052 + vec2(0.41, -0.19)).rgb;
          vec3 gFine = texture2D(uBrushTex, vWorldPos.xz * 0.14 + vec2(-0.33, 0.57)).rgb;

          float patchNoise = mix(gMacro.r * 0.55 + gMid.g * 0.45, gMacro.r * 0.72 + gMacro.b * 0.28, uOverhead);
          float strokeGrain = mix(gFine.r - 0.5, (gMid.r - 0.5) * 0.4, uOverhead);

          float ndl = dot(N, L);
          float wrapLit = smoothstep(-0.28, 0.72, ndl + strokeGrain * 0.16 + (patchNoise - 0.5) * 0.14);
          float slope = 1.0 - clamp(N.y, 0.0, 1.0);

          vec3 snowCol = mix(uSnowShade, uSnowMid, smoothstep(0.0, 0.55, wrapLit));
          snowCol = mix(snowCol, uSnowLit, smoothstep(0.42, 0.96, wrapLit));

          // Forest floor needle-litter wash
          float fMask = smoothstep(0.18, 0.72, vPaint.x + (patchNoise - 0.5) * 0.25);
          vec3 fCol = uForestFloor * mix(vec3(0.62, 0.72, 0.88), vec3(1.15, 1.02, 0.88), wrapLit);
          vec3 albedo = mix(snowCol, fCol, fMask * 0.52);

          // Meadow dry ochre/sage tufts peeking through snow
          float mMask = smoothstep(0.22, 0.74, vPaint.y + (patchNoise - 0.5) * 0.36 + strokeGrain * 0.18);
          vec3 mBase = mix(uMeadowGrass, uMeadowOchre, smoothstep(0.25, 0.78, gMid.b));
          mBase = mix(mBase, uMeadowFrost, smoothstep(0.55, 0.95, gFine.g) * 0.45);
          vec3 mLit = mBase * mix(vec3(0.58, 0.68, 0.86), vec3(1.22, 1.06, 0.88), wrapLit);
          albedo = mix(albedo, mLit, mMask * 0.82);

          // Rocks paint & steep slope scree
          float rockMask = max(smoothstep(0.28, 0.58, slope + (gMid.r - 0.5) * 0.16), smoothstep(0.22, 0.72, vPaint.z));
          albedo = mix(albedo, uBankPebble * mix(vec3(0.65, 0.74, 0.92), vec3(1.12, 1.02, 0.95), wrapLit), rockMask * 0.58);

          // Damp river bank pebbles & submerged silt bed
          float aboveWater = vWorldPos.y - uWaterLevel;
          float bankWet = smoothstep(0.9, 0.02, aboveWater + (gMid.r - 0.5) * 0.24);
          albedo = mix(albedo, uBankPebble * 0.72, bankWet * 0.74);
          float submerged = smoothstep(0.08, -0.55, aboveWater);
          albedo = mix(albedo, uRiverBed, submerged * 0.92);

          // Subtle contrast deepening overhead so snow, forest paths, riverbanks, and scree read clearly
          albedo = mix(albedo, albedo * vec3(0.90, 0.91, 0.93), fMask * uOverhead * 0.48);
          albedo = mix(albedo, uBankPebble * vec3(0.66, 0.68, 0.72), bankWet * uOverhead * 0.26);

          // Gentle watercolor wash when viewed from high above (natural painted look without washing out terrain)
          vec3 wash = mix(uWashShade, uWashSnow, smoothstep(0.1, 0.85, wrapLit));
          wash = mix(wash, uWashForest * 0.90, fMask * 0.56);
          wash = mix(wash, uWashMeadow * 0.94, smoothstep(0.25, 0.8, vPaint.y + (gMacro.r - 0.5) * 0.2) * 0.70);
          wash = mix(wash, uRiverBed * 0.90, submerged * 0.86);
          albedo = mix(albedo, wash, uOverhead * 0.30);

          // Foreground cool blue shade
          float fgShade = smoothstep(26.0, 5.0, dist) * (1.0 - wrapLit * 0.62) * (1.0 - uOverhead * 0.78);
          albedo = mix(albedo, uSnowDeepShade * 0.88, fgShade * 0.3);

          // Subtle grazing sun rim on sunlit snow
          float fresnel = pow(1.0 - max(dot(N, V), 0.0), 3.2);
          float backSun = pow(max(dot(-V, L), 0.0), 2.5);
          albedo += uSunColor * fresnel * backSun * 0.2 * (1.0 - submerged) * (1.0 - mMask * 0.6);

          // Procedural footstep snow deformation (zero extra draw calls, early-out outside 24 m box)
          if (uSnowTrailActive > 0.5 && aboveWater > 0.08) {
            vec2 dTrail = vWorldPos.xz - uSnowTrailCenter;
            float maxTrailD = max(abs(dTrail.x), abs(dTrail.y));
            float halfTrail = uSnowTrailSize * 0.48;
            if (maxTrailD < halfTrail) {
              vec2 tUv = fract(vWorldPos.xz / uSnowTrailSize);
              vec2 tr = texture2D(uSnowTrailTex, tUv).rg;
              if (tr.r + tr.g > 0.01) {
                float edgeFade = 1.0 - smoothstep(uSnowTrailSize * 0.34, halfTrail, maxTrailD);
                float snowMask = clamp(1.0 - fMask * 0.42 - mMask * 0.5 - rockMask * 0.85, 0.0, 1.0);
                float weight = edgeFade * snowMask * (1.0 - uOverhead * 0.45);
                float depth = tr.r * weight;
                float rim = tr.g * weight;

                // Finite-difference normal bevel across cavity wall & displaced snow berm
                float eps = 1.0 / 192.0;
                vec2 trX = texture2D(uSnowTrailTex, tUv + vec2(eps, 0.0)).rg;
                vec2 trZ = texture2D(uSnowTrailTex, tUv + vec2(0.0, eps)).rg;
                float hC = tr.g * 0.48 - tr.r;
                float hX = trX.g * 0.48 - trX.r;
                float hZ = trZ.g * 0.48 - trZ.r;
                vec3 pN = normalize(N + vec3((hC - hX) * 5.2, 0.0, (hC - hZ) * 5.2) * weight);
                float bevelLit = clamp((dot(pN, L) - ndl) * 1.4, -0.5, 0.5);

                vec3 cavityCol = mix(uSnowDeepShade * 0.78, uSnowShade * 0.9, 0.32);
                albedo = mix(albedo, cavityCol, clamp(depth * 0.76, 0.0, 0.82));

                vec3 rimCol = mix(uSnowMid, uSnowLit * 1.06, clamp(dot(pN, L) * 0.75 + 0.38, 0.0, 1.0));
                albedo = mix(albedo, rimCol, clamp(rim * 0.54, 0.0, 0.65));

                albedo *= 1.0 + bevelLit * 0.36;
              }
            }
          }

          // Warm golden glow spilled on the snow around each placed cabin
          for (int i = 0; i < ${MAX_CABIN_GLOW_LIGHTS}; i++) {
            if (i >= uCabinCount) break;
            vec4 cp = uCabins[i];
            if (cp.w > 0.5) {
              float dC = length(vWorldPos.xz - cp.xz);
              float pool = exp(-dC * dC * 0.016) * smoothstep(3.2, 0.2, abs(vWorldPos.y - cp.y));
              albedo += uCabinGlow * pool * 0.62 * (1.0 - submerged);
            }
          }

          // Directional warm/cool valley mist
          vec3 viewDir = normalize(vWorldPos - uCameraPos);
          float sunSide = pow(clamp(dot(viewDir, L) * 0.5 + 0.5, 0.0, 1.0), 2.2);
          vec3 mistCol = mix(uMistColor, uMistWarm, sunSide * 0.76);
          float fogStart = mix(22.0, 56.0, uOverhead);
          float distFog = 1.0 - exp(-pow(max(dist - fogStart, 0.0) * 0.0085, 1.35));
          float lowMist = exp(-max(vWorldPos.y - (uWaterLevel + 0.4), 0.0) * 0.32) * smoothstep(14.0, 56.0, dist);
          float fogAmt = clamp(max(distFog, lowMist * mix(0.48, 0.28, uOverhead)) * uFogScale, 0.0, 0.9);

          gl_FragColor = vec4(mix(albedo, mistCol, fogAmt), 1.0);
          #include <tonemapping_fragment>
          #include <colorspace_fragment>
        }
      `,
    });

    this.waterMat = new THREE.ShaderMaterial({
      transparent: true,
      depthWrite: false,
      uniforms: {
        uTime: { value: 0 },
        uOverhead: { value: 0 },
        uFogScale: { value: 1.0 },
        uBrushTex: { value: textures.brushGrain },
        uShallow: { value: new THREE.Color(palette.waterShallow) },
        uDeep: { value: new THREE.Color(palette.waterDeep) },
        uFoam: { value: new THREE.Color(palette.waterFoam) },
        uGlint: { value: new THREE.Color(palette.waterGlint) },
        uSkyCool: { value: new THREE.Color(palette.skyMid) },
        uSkyWarm: { value: new THREE.Color(palette.skyHorizonWarm) },
        uMistColor: { value: new THREE.Color(palette.mistColor) },
        uMistWarm: { value: new THREE.Color(palette.mistWarmColor) },
        uSunDir: { value: sunDir },
        uCameraPos: { value: new THREE.Vector3() },
      },
      vertexShader: `
        attribute float aDepth;
        uniform float uTime;
        varying vec3 vWorldPos;
        varying float vDepth;
        void main() {
          vec3 p = position;
          float ripple = sin(p.z * 0.8 + uTime * 1.4 + p.x * 0.42) * 0.018;
          p.y += ripple * smoothstep(0.0, 0.35, aDepth);
          vec4 wp = modelMatrix * vec4(p, 1.0);
          vWorldPos = wp.xyz;
          vDepth = aDepth;
          gl_Position = projectionMatrix * viewMatrix * wp;
        }
      `,
      fragmentShader: `
        uniform float uTime;
        uniform float uOverhead;
        uniform float uFogScale;
        uniform sampler2D uBrushTex;
        uniform vec3 uShallow;
        uniform vec3 uDeep;
        uniform vec3 uFoam;
        uniform vec3 uGlint;
        uniform vec3 uSkyCool;
        uniform vec3 uSkyWarm;
        uniform vec3 uMistColor;
        uniform vec3 uMistWarm;
        uniform vec3 uSunDir;
        uniform vec3 uCameraPos;
        varying vec3 vWorldPos;
        varying float vDepth;
        void main() {
          float edgeAlpha = smoothstep(-0.02, 0.14, vDepth);
          if (edgeAlpha < 0.01) discard;
          vec3 V = normalize(uCameraPos - vWorldPos);
          vec3 L = normalize(uSunDir);
          float dist = length(vWorldPos - uCameraPos);

          vec2 uv1 = vWorldPos.xz * 0.075 + vec2(0.0, -uTime * 0.07);
          vec2 uv2 = vWorldPos.xz * 0.135 + vec2(0.37, -uTime * 0.11);
          vec3 n1 = texture2D(uBrushTex, uv1).rgb;
          vec3 n2 = texture2D(uBrushTex, uv2).rgb;
          float stream = n1.r * 0.58 + n2.g * 0.42;

          vec3 N = normalize(vec3((n1.r - 0.5) * 0.15, 1.0, (n2.g - 0.5) * 0.12));
          float depthFactor = smoothstep(0.06, 0.92, vDepth);
          vec3 col = mix(uShallow, uDeep, depthFactor);
          col += (stream - 0.48) * vec3(0.09, 0.13, 0.15) * (0.4 + 0.6 * depthFactor);

          float fresnel = pow(1.0 - max(dot(N, V), 0.0), 2.8);
          vec3 R = reflect(-V, N);
          float warmRefl = pow(clamp(dot(R, L) * 0.5 + 0.5, 0.0, 1.0), 2.0);
          col = mix(col, mix(uSkyCool, uSkyWarm, warmRefl * 0.88 + 0.08), clamp(fresnel * 0.7 + 0.14, 0.0, 0.82));

          vec3 H = normalize(L + V);
          float spec = pow(max(dot(N, H), 0.0), 32.0) * smoothstep(0.34, 0.82, stream);
          col += uGlint * spec * 0.88 * (1.0 - uOverhead * 0.55);

          float foamBand = smoothstep(0.42, 0.04, vDepth + (n1.g - 0.5) * 0.24);
          float foamBreakup = smoothstep(0.28, 0.74, n2.r * 0.7 + n1.b * 0.3 + foamBand * 0.35);
          col = mix(col, uFoam, clamp(foamBand * foamBreakup * 0.86, 0.0, 0.9));

          // Slightly richer water hue from above so the river separates cleanly from snowbanks
          col = mix(col, col * vec3(0.76, 0.88, 1.04), uOverhead * 0.55);
          vec3 viewDir = normalize(vWorldPos - uCameraPos);
          float sunSide = pow(clamp(dot(viewDir, L) * 0.5 + 0.5, 0.0, 1.0), 2.2);
          vec3 mistCol = mix(uMistColor, uMistWarm, sunSide * 0.76);
          float fogStart = mix(22.0, 56.0, uOverhead);
          float fogAmt = clamp((1.0 - exp(-pow(max(dist - fogStart, 0.0) * 0.0085, 1.35))) * uFogScale, 0.0, 0.9);
          col = mix(col, mistCol, fogAmt);

          gl_FragColor = vec4(col, mix(0.68, 0.96, depthFactor) * edgeAlpha);
          #include <tonemapping_fragment>
          #include <colorspace_fragment>
        }
      `,
    });

    this.trunkGeo = new THREE.CylinderGeometry(0.11, 0.34, 1, 5, 1, true);
    this.trunkGeo.translate(0, 0.5, 0);
    this.trunkMat = new THREE.MeshStandardMaterial({
      map: textures.bark,
      color: new THREE.Color('#6a5446'),
      roughness: 0.94,
    });

    this.pineTierGeo = buildPineTierGeometry();
    this.pineTierMat = new THREE.ShaderMaterial({
      side: THREE.DoubleSide,
      uniforms: {
        uTime: { value: 0 },
        uOverhead: { value: 0 },
        uFogScale: { value: 1.0 },
        uMap: { value: textures.pineBoughSnowHeavy },
        uSunDir: { value: sunDir },
        uSunColor: { value: new THREE.Color(palette.sunColor) },
        uShadeTint: { value: new THREE.Color('#5a7599') },
        uWarmTint: { value: new THREE.Color('#f7d5b5') },
        uMistColor: { value: new THREE.Color(palette.mistColor) },
        uMistWarm: { value: new THREE.Color(palette.mistWarmColor) },
        uCameraPos: { value: new THREE.Vector3() },
      },
      vertexShader: `
        uniform float uTime;
        varying vec2 vUv;
        varying vec3 vWorldPos;
        varying vec3 vWorldNormal;
        varying vec3 vInstColor;
        void main() {
          vUv = uv;
          #ifdef USE_INSTANCING_COLOR
            vInstColor = instanceColor;
          #else
            vInstColor = vec3(1.0);
          #endif
          vec4 o = modelMatrix * instanceMatrix * vec4(0.0, 0.0, 0.0, 1.0);
          vec3 p = position;
          float sway = (1.0 - uv.y) * 0.13;
          p.x += sin(uTime * 1.1 + o.x * 0.21 + o.z * 0.17) * sway;
          vec4 wp = modelMatrix * instanceMatrix * vec4(p, 1.0);
          vWorldPos = wp.xyz;
          vWorldNormal = normalize(mat3(modelMatrix) * mat3(instanceMatrix) * normal);
          gl_Position = projectionMatrix * viewMatrix * wp;
        }
      `,
      fragmentShader: `
        uniform sampler2D uMap;
        uniform float uOverhead;
        uniform float uFogScale;
        uniform vec3 uSunDir;
        uniform vec3 uSunColor;
        uniform vec3 uShadeTint;
        uniform vec3 uWarmTint;
        uniform vec3 uMistColor;
        uniform vec3 uMistWarm;
        uniform vec3 uCameraPos;
        varying vec2 vUv;
        varying vec3 vWorldPos;
        varying vec3 vWorldNormal;
        varying vec3 vInstColor;
        void main() {
          vec4 tex = texture2D(uMap, vUv);
          if (tex.a < 0.42) discard;
          vec3 N = normalize(vWorldNormal);
          vec3 L = normalize(uSunDir);
          vec3 V = normalize(uCameraPos - vWorldPos);
          float dist = length(vWorldPos - uCameraPos);
          float wrapLit = smoothstep(-0.35, 0.78, dot(N, L));
          float rim = pow(max(dot(-V, L), 0.0), 3.0) * (1.0 - vUv.y * 0.45);
          vec3 col = tex.rgb * vInstColor * mix(mix(uShadeTint, uWarmTint, wrapLit), vec3(1.0), mix(0.28, 0.14, uOverhead));
          // Natural slightly deeper pine boughs from above without looking harsh
          col *= mix(1.0, 0.84, uOverhead);
          col += uSunColor * rim * 0.2 * (1.0 - uOverhead * 0.45);
          vec3 viewDir = normalize(vWorldPos - uCameraPos);
          float sunSide = pow(clamp(dot(viewDir, L) * 0.5 + 0.5, 0.0, 1.0), 2.2);
          vec3 mistCol = mix(uMistColor, uMistWarm, sunSide * 0.76);
          float fogStart = mix(22.0, 56.0, uOverhead);
          float fogAmt = clamp((1.0 - exp(-pow(max(dist - fogStart, 0.0) * 0.0085, 1.35))) * uFogScale, 0.0, 0.9);
          gl_FragColor = vec4(mix(col, mistCol, fogAmt), 1.0);
          #include <tonemapping_fragment>
          #include <colorspace_fragment>
        }
      `,
    });

    const makeCardMat = (tex: THREE.CanvasTexture, warmHex: string, sway: number) =>
      new THREE.ShaderMaterial({
        side: THREE.DoubleSide,
        uniforms: {
          uTime: { value: 0 },
          uOverhead: { value: 0 },
          uFogScale: { value: 1.0 },
          uMap: { value: tex },
          uSunDir: { value: sunDir },
          uWarm: { value: new THREE.Color(warmHex) },
          uShade: { value: new THREE.Color('#6a82a4') },
          uMistColor: { value: new THREE.Color(palette.mistColor) },
          uMistWarm: { value: new THREE.Color(palette.mistWarmColor) },
          uCameraPos: { value: new THREE.Vector3() },
          uSway: { value: sway },
        },
        vertexShader: `
          uniform float uTime;
          uniform float uSway;
          varying vec2 vUv;
          varying vec3 vWorldPos;
          void main() {
            vUv = uv;
            vec4 o = modelMatrix * instanceMatrix * vec4(0.0, 0.0, 0.0, 1.0);
            vec3 p = position;
            p.x += sin(uTime * 1.6 + o.x * 0.4 + o.z * 0.3) * uv.y * uv.y * uSway;
            vec4 wp = modelMatrix * instanceMatrix * vec4(p, 1.0);
            vWorldPos = wp.xyz;
            gl_Position = projectionMatrix * viewMatrix * wp;
          }
        `,
        fragmentShader: `
          uniform sampler2D uMap;
          uniform float uOverhead;
          uniform float uFogScale;
          uniform vec3 uSunDir;
          uniform vec3 uWarm;
          uniform vec3 uShade;
          uniform vec3 uMistColor;
          uniform vec3 uMistWarm;
          uniform vec3 uCameraPos;
          varying vec2 vUv;
          varying vec3 vWorldPos;
          void main() {
            vec4 tex = texture2D(uMap, vUv);
            if (tex.a < 0.4) discard;
            vec3 L = normalize(uSunDir);
            vec3 V = normalize(uCameraPos - vWorldPos);
            float dist = length(vWorldPos - uCameraPos);
            float back = pow(max(dot(-V, L), 0.0), 2.2);
            vec3 col = tex.rgb * mix(uShade, uWarm, 0.5 + back * 0.45 + vUv.y * 0.2);
            vec3 viewDir = normalize(vWorldPos - uCameraPos);
            float sunSide = pow(clamp(dot(viewDir, L) * 0.5 + 0.5, 0.0, 1.0), 2.2);
            vec3 mistCol = mix(uMistColor, uMistWarm, sunSide * 0.76);
            float fogStart = mix(22.0, 56.0, uOverhead);
            float fogAmt = clamp((1.0 - exp(-pow(max(dist - fogStart, 0.0) * 0.0085, 1.35))) * uFogScale, 0.0, 0.9);
            gl_FragColor = vec4(mix(col, mistCol, fogAmt), 1.0);
            #include <tonemapping_fragment>
            #include <colorspace_fragment>
          }
        `,
      });

    this.grassGeo = buildCrossedCardGeometry(0.82, 0.7);
    this.grassMat = makeCardMat(textures.grassTuft, '#f7d8b5', 0.14);
    this.bushGeo = buildCrossedCardGeometry(1.5, 1.18);
    this.bushMat = makeCardMat(textures.frostBush, '#f0d8c8', 0.05);
    this.flowerGeo = buildCrossedCardGeometry(0.62, 0.68);
    this.flowerMat = makeCardMat(textures.winterFlower, '#ffdfc0', 0.11);

    this.rockGeo = new THREE.IcosahedronGeometry(1, 2);
    const rp = this.rockGeo.attributes.position as THREE.BufferAttribute;
    for (let i = 0; i < rp.count; i++) {
      const vx = rp.getX(i);
      const vy = rp.getY(i);
      const vz = rp.getZ(i);
      const n = fbm2D(vx * 1.8 + 1.1, vz * 1.8 - 2.3 + vy * 1.2, 2, 881);
      const s = 0.88 + n * 0.22;
      rp.setXYZ(i, vx * s, vy * (vy < 0 ? 0.58 : 0.78) * s, vz * s);
    }
    this.rockGeo.computeVertexNormals();
    this.rockMat = new THREE.ShaderMaterial({
      uniforms: {
        uSunDir: { value: sunDir },
        uRockDark: { value: new THREE.Color('#3b424c') },
        uRockLit: { value: new THREE.Color('#7a787e') },
        uSnowCap: { value: new THREE.Color(palette.snowLit) },
        uSnowShade: { value: new THREE.Color(palette.snowShade) },
        uMistColor: { value: new THREE.Color(palette.mistColor) },
        uMistWarm: { value: new THREE.Color(palette.mistWarmColor) },
        uFogScale: { value: 1.0 },
        uCameraPos: { value: new THREE.Vector3() },
      },
      vertexShader: `
        varying vec3 vWorldPos;
        varying vec3 vWorldNormal;
        void main() {
          vec4 wp = modelMatrix * instanceMatrix * vec4(position, 1.0);
          vWorldPos = wp.xyz;
          vWorldNormal = normalize(mat3(modelMatrix) * mat3(instanceMatrix) * normal);
          gl_Position = projectionMatrix * viewMatrix * wp;
        }
      `,
      fragmentShader: `
        uniform vec3 uSunDir;
        uniform vec3 uRockDark;
        uniform vec3 uRockLit;
        uniform vec3 uSnowCap;
        uniform vec3 uSnowShade;
        uniform vec3 uMistColor;
        uniform vec3 uMistWarm;
        uniform float uFogScale;
        uniform vec3 uCameraPos;
        varying vec3 vWorldPos;
        varying vec3 vWorldNormal;
        void main() {
          vec3 N = normalize(vWorldNormal);
          vec3 L = normalize(uSunDir);
          float dist = length(vWorldPos - uCameraPos);
          float wrapLit = smoothstep(-0.25, 0.78, dot(N, L));
          vec3 rock = mix(uRockDark, uRockLit, wrapLit);
          float aboveWater = smoothstep(-0.76, -0.35, vWorldPos.y);
          vec3 col = mix(rock, mix(uSnowShade, uSnowCap, wrapLit), smoothstep(0.42, 0.72, N.y) * aboveWater * 0.92);
          vec3 viewDir = normalize(vWorldPos - uCameraPos);
          float sunSide = pow(clamp(dot(viewDir, L) * 0.5 + 0.5, 0.0, 1.0), 2.2);
          vec3 mistCol = mix(uMistColor, uMistWarm, sunSide * 0.76);
          float fogAmt = clamp((1.0 - exp(-pow(max(dist - 40.0, 0.0) * 0.0085, 1.35))) * uFogScale, 0.0, 0.9);
          gl_FragColor = vec4(mix(col, mistCol, fogAmt), 1.0);
          #include <tonemapping_fragment>
          #include <colorspace_fragment>
        }
      `,
    });

    // Build all 6x6 chunks initially
    for (let cz = 0; cz < CHUNKS_PER_SIDE; cz++) {
      for (let cx = 0; cx < CHUNKS_PER_SIDE; cx++) {
        const entry = this.createEmptyChunk(cx, cz);
        this.chunks.push(entry);
        this.group.add(entry.group);
        this.terrainMeshes.push(entry.terrainMesh);
        this.rebuildChunk(entry);
      }
    }

    this.syncCabins();
    this.setPalette(palette);
  }

  private createEmptyChunk(cx: number, cz: number): ChunkEntry {
    const group = new THREE.Group();
    const vCount = TERRAIN_VERTS_PER_SIDE * TERRAIN_VERTS_PER_SIDE;
    const terrainPos = new Float32Array(vCount * 3);
    const terrainNorm = new Float32Array(vCount * 3);
    const terrainPaint = new Float32Array(vCount * 3);

    const terrainGeo = new THREE.BufferGeometry();
    terrainGeo.setAttribute('position', new THREE.BufferAttribute(terrainPos, 3));
    terrainGeo.setAttribute('normal', new THREE.BufferAttribute(terrainNorm, 3));
    terrainGeo.setAttribute('aPaint', new THREE.BufferAttribute(terrainPaint, 3));
    terrainGeo.setIndex(this.sharedIndices);

    const terrainMesh = new THREE.Mesh(terrainGeo, this.terrainMat);
    terrainMesh.receiveShadow = true;
    group.add(terrainMesh);

    const minWX = cx * CHUNK_SIZE - HALF_WORLD;
    const minWZ = cz * CHUNK_SIZE - HALF_WORLD;
    return {
      cx,
      cz,
      centerX: minWX + CHUNK_SIZE * 0.5,
      centerZ: minWZ + CHUNK_SIZE * 0.5,
      group,
      terrainMesh,
      terrainPos,
      terrainNorm,
      terrainPaint,
      waterMesh: null,
      waterPos: null,
      waterDepth: null,
      closeCards: [],
      midProps: [],
      trees: [],
      solidColliders: [],
      propDisposables: [],
    };
  }

  private rebuildChunk(entry: ChunkEntry): void {
    // Dispose previous dynamic prop meshes inside this chunk
    for (const d of entry.propDisposables) d.dispose();
    entry.propDisposables.length = 0;
    for (const pm of entry.closeCards) entry.group.remove(pm);
    for (const pm of entry.midProps) entry.group.remove(pm);
    entry.solidColliders.length = 0;
    for (const pm of entry.trees) entry.group.remove(pm);
    entry.closeCards.length = 0;
    entry.midProps.length = 0;
    entry.trees.length = 0;

    const minWX = entry.cx * CHUNK_SIZE - HALF_WORLD;
    const minWZ = entry.cz * CHUNK_SIZE - HALF_WORLD;
    const maxWX = minWX + CHUNK_SIZE;
    const maxWZ = minWZ + CHUNK_SIZE;

    // 1. Sample padded height buffer once (4.4x fewer sampleHeight calls than per-vertex finite diff)
    const nSide = TERRAIN_VERTS_PER_SIDE;
    const padSide = nSide + 2;
    const hBuf = this.heightBuf;
    const step = CHUNK_SIZE / (nSide - 1);
    const invTwoStep = 1 / (2 * step);

    let hasWater = false;
    for (let pz = 0; pz < padSide; pz++) {
      const wz = minWZ + (pz - 1) * step;
      const row = pz * padSide;
      for (let px = 0; px < padSide; px++) {
        const wx = minWX + (px - 1) * step;
        hBuf[row + px] = this.world.sampleHeight(wx, wz);
      }
    }

    const positions = entry.terrainPos;
    const normals = entry.terrainNorm;
    const paint = entry.terrainPaint;
    const vCount = nSide * nSide;

    for (let iz = 0; iz < nSide; iz++) {
      const wz = minWZ + iz * step;
      const pRow = (iz + 1) * padSide;
      for (let ix = 0; ix < nSide; ix++) {
        const wx = minWX + ix * step;
        const idx = iz * nSide + ix;
        const idx3 = idx * 3;
        const pi = pRow + ix + 1;
        const y = hBuf[pi];
        if (y < WATER_LEVEL + 0.08) hasWater = true;

        positions[idx3] = wx;
        positions[idx3 + 1] = y;
        positions[idx3 + 2] = wz;

        const nx = (hBuf[pi - 1] - hBuf[pi + 1]) * invTwoStep;
        const nz = (hBuf[pi - padSide] - hBuf[pi + padSide]) * invTwoStep;
        const nl = Math.hypot(nx, 1.0, nz);
        normals[idx3] = nx / nl;
        normals[idx3 + 1] = 1.0 / nl;
        normals[idx3 + 2] = nz / nl;

        paint[idx3] = this.world.sampleLayer('forest', wx, wz);
        paint[idx3 + 1] = this.world.sampleLayer('meadow', wx, wz);
        paint[idx3 + 2] = this.world.sampleLayer('rocks', wx, wz);
      }
    }

    const tGeo = entry.terrainMesh.geometry;
    (tGeo.attributes.position as THREE.BufferAttribute).needsUpdate = true;
    (tGeo.attributes.normal as THREE.BufferAttribute).needsUpdate = true;
    (tGeo.attributes.aPaint as THREE.BufferAttribute).needsUpdate = true;
    tGeo.computeBoundingBox();
    tGeo.computeBoundingSphere();

    // 2. Water mesh (lazily allocated and reused in-place across rebuilds)
    if (hasWater) {
      if (!entry.waterMesh) {
        const wPos = new Float32Array(vCount * 3);
        const wDepth = new Float32Array(vCount);
        const wGeo = new THREE.BufferGeometry();
        wGeo.setAttribute('position', new THREE.BufferAttribute(wPos, 3));
        wGeo.setAttribute('aDepth', new THREE.BufferAttribute(wDepth, 1));
        wGeo.setIndex(this.sharedIndices);
        const wm = new THREE.Mesh(wGeo, this.waterMat);
        wm.renderOrder = 2;
        entry.group.add(wm);
        entry.waterMesh = wm;
        entry.waterPos = wPos;
        entry.waterDepth = wDepth;
      }
      const wPos = entry.waterPos!;
      const wDepth = entry.waterDepth!;
      for (let i = 0; i < vCount; i++) {
        const i3 = i * 3;
        wPos[i3] = positions[i3];
        wPos[i3 + 1] = WATER_LEVEL;
        wPos[i3 + 2] = positions[i3 + 2];
        wDepth[i] = WATER_LEVEL - positions[i3 + 1];
      }
      const wGeo = entry.waterMesh.geometry;
      (wGeo.attributes.position as THREE.BufferAttribute).needsUpdate = true;
      (wGeo.attributes.aDepth as THREE.BufferAttribute).needsUpdate = true;
      wGeo.computeBoundingBox();
      wGeo.computeBoundingSphere();
      entry.waterMesh.visible = true;
    } else if (entry.waterMesh) {
      entry.waterMesh.visible = false;
    }

    // 3. Deterministic chunk vegetation & boulders from BRUSH_RECIPES
    const pineSpec = BRUSH_RECIPES.forest.plants[0];
    const pines = scatterKindInWorldRect(this.world, pineSpec, minWX, minWZ, maxWX, maxWZ, 96);
    if (pines.length > 0) {
      const trunks = new THREE.InstancedMesh(this.trunkGeo, this.trunkMat, pines.length);
      trunks.castShadow = false; // toggled dynamically only for chunks inside active shadow frustum
      const tiersPerPine = 4;
      const tiers = new THREE.InstancedMesh(
        this.pineTierGeo,
        this.pineTierMat,
        pines.length * tiersPerPine,
      );
      let ti = 0;
      for (let i = 0; i < pines.length; i++) {
        const p = pines[i];
        const h = p.scale;
        const rScale = 0.85 + p.tint * 0.3;
        this.dummy.position.set(p.x, p.y - 0.35, p.z);
        this.dummy.rotation.set(p.tiltX, p.rotY, p.tiltZ);
        this.dummy.scale.set(rScale * (h * 0.085), h * 0.78, rScale * (h * 0.085));
        this.dummy.updateMatrix();
        trunks.setMatrixAt(i, this.dummy.matrix);
        entry.solidColliders.push({
          x: p.x,
          y: p.y - 0.5,
          z: p.z,
          radius: Math.max(0.24, rScale * (h * 0.085) * 0.31),
          height: h * 0.78,
        });

        const bright = 0.88 + p.tint * 0.22;
        for (let k = 0; k < tiersPerPine; k++) {
          const f = k / (tiersPerPine - 1);
          const ty = p.y + h * (0.28 + f * 0.62);
          const rad = (1.92 - f * 1.15) * rScale * (h / 13.5);
          const hScale = (1.68 - f * 0.4) * (h / 13.5);
          this.dummy.position.set(p.x, ty, p.z);
          this.dummy.rotation.set(p.tiltX, p.rotY + k * 0.85, p.tiltZ);
          this.dummy.scale.set(rad, hScale, rad);
          this.dummy.updateMatrix();
          tiers.setMatrixAt(ti, this.dummy.matrix);
          const vShade = 0.78 + f * 0.28;
          this.tmpColor.setRGB(bright * vShade * 0.96, bright * vShade, bright * vShade * 1.03);
          tiers.setColorAt(ti, this.tmpColor);
          ti++;
        }
      }
      trunks.instanceMatrix.needsUpdate = true;
      trunks.computeBoundingSphere();
      tiers.instanceMatrix.needsUpdate = true;
      if (tiers.instanceColor) tiers.instanceColor.needsUpdate = true;
      tiers.computeBoundingSphere();
      entry.group.add(trunks, tiers);
      entry.trees.push(trunks, tiers);
      entry.propDisposables.push(trunks, tiers);
    }

    const addPropCards = (
      spec: (typeof BRUSH_RECIPES)['forest']['plants'][number],
      geo: THREE.BufferGeometry,
      mat: THREE.ShaderMaterial,
      maxN: number,
      bucket: THREE.InstancedMesh[],
    ) => {
      const items = scatterKindInWorldRect(this.world, spec, minWX, minWZ, maxWX, maxWZ, maxN);
      if (items.length === 0) return;
      const im = new THREE.InstancedMesh(geo, mat, items.length);
      for (let i = 0; i < items.length; i++) {
        const it = items[i];
        this.dummy.position.set(it.x, it.y - 0.04, it.z);
        this.dummy.rotation.set(0, it.rotY, 0);
        this.dummy.scale.set(it.scale, it.scale * (0.85 + it.tint * 0.28), it.scale);
        this.dummy.updateMatrix();
        im.setMatrixAt(i, this.dummy.matrix);
      }
      im.instanceMatrix.needsUpdate = true;
      im.computeBoundingSphere();
      entry.group.add(im);
      bucket.push(im);
      entry.propDisposables.push(im);
    };

    addPropCards(BRUSH_RECIPES.forest.plants[1], this.bushGeo, this.bushMat, 90, entry.midProps);
    addPropCards(BRUSH_RECIPES.meadow.plants[0], this.flowerGeo, this.flowerMat, 120, entry.closeCards);
    // Keep grass per chunk crisp & performant across all 36 chunks
    addPropCards(
      { ...BRUSH_RECIPES.meadow.plants[1], spacing: 1.25 },
      this.grassGeo,
      this.grassMat,
      220,
      entry.closeCards,
    );

    const rocks = scatterKindInWorldRect(
      this.world,
      BRUSH_RECIPES.rocks.plants[0],
      minWX,
      minWZ,
      maxWX,
      maxWZ,
      64,
    );
    if (rocks.length > 0) {
      const im = new THREE.InstancedMesh(this.rockGeo, this.rockMat, rocks.length);
      for (let i = 0; i < rocks.length; i++) {
        const r = rocks[i];
        this.dummy.position.set(r.x, r.y - r.scale * 0.14, r.z);
        this.dummy.rotation.set(0, r.rotY, 0);
        this.dummy.scale.set(r.scale * 1.1, r.scale * 0.72, r.scale * 0.95);
        this.dummy.updateMatrix();
        im.setMatrixAt(i, this.dummy.matrix);
        if (r.scale >= 0.55) {
          entry.solidColliders.push({
            x: r.x,
            y: r.y - 0.5,
            z: r.z,
            radius: r.scale * 0.88,
            height: r.scale * 0.58 + 0.5,
          });
        }
      }
      im.instanceMatrix.needsUpdate = true;
      im.computeBoundingSphere();
      entry.group.add(im);
      entry.midProps.push(im);
      entry.propDisposables.push(im);
    }
  }

  /** Rebuilds ONLY the chunks intersecting the given dirty grid cell rectangle. */
  rebuildDirtyRect(rect: WorldRect): void {
    // Expand slightly by 2 cells so cross-border normals & wobbled water stay seamless
    const minCX = Math.max(0, Math.floor((rect.minX - 2) / CHUNK_SIZE));
    const maxCX = Math.min(CHUNKS_PER_SIDE - 1, Math.floor((rect.maxX + 2) / CHUNK_SIZE));
    const minCZ = Math.max(0, Math.floor((rect.minZ - 2) / CHUNK_SIZE));
    const maxCZ = Math.min(CHUNKS_PER_SIDE - 1, Math.floor((rect.maxZ + 2) / CHUNK_SIZE));

    for (let cz = minCZ; cz <= maxCZ; cz++) {
      for (let cx = minCX; cx <= maxCX; cx++) {
        this.rebuildChunk(this.chunks[cz * CHUNKS_PER_SIDE + cx]);
      }
    }
  }

  /** Rebuilds every chunk (e.g. after clearing/resetting to a new valley). */
  rebuildAll(newWorld?: WorldData): void {
    if (newWorld) this.world = newWorld;
    this.rebuildDirtyRect({ minX: 0, minZ: 0, maxX: GRID_SIZE - 1, maxZ: GRID_SIZE - 1 });
    this.syncCabins();
  }

  /** Syncs 3D cabin meshes and terrain glow-pool uniforms with world.cabins. */
  syncCabins(): void {
    const aliveIds = new Set(this.world.cabins.map((c) => c.id));
    for (const [id, inst] of this.cabins.entries()) {
      if (!aliveIds.has(id)) {
        this.group.remove(inst.group);
        inst.dispose();
        this.cabins.delete(id);
      }
    }
    this.world.cabins.forEach((rec, i) => {
      let inst = this.cabins.get(rec.id);
      if (!inst) {
        // Keep real dynamic PointLights on the primary hero cabin only (saves 9+ per-pixel lights!)
        inst = buildCabinInstance(rec, this.world, this.cabinBank, i < 1);
        inst.setSnowy(this.isSnowy);
        this.cabins.set(rec.id, inst);
        this.group.add(inst.group);
      } else {
        inst.group.position.y = this.world.sampleHeight(rec.x, rec.z);
      }
    });

    let activeCount = 0;
    for (let i = 0; i < MAX_CABIN_GLOW_LIGHTS; i++) {
      const rec = this.world.cabins[i];
      if (rec) {
        this.cabinPositionsUniform[i].set(rec.x, this.world.sampleHeight(rec.x, rec.z) + 0.5, rec.z, 1);
        activeCount++;
      } else {
        this.cabinPositionsUniform[i].set(9999, 0, 9999, 0);
      }
    }
    this.terrainMat.uniforms.uCabinCount.value = activeCount;
  }

  getCabinFloorHeight(wx: number, wz: number, currentY: number): { y: number; onWood: boolean } | null {
    let best: { y: number; onWood: boolean } | null = null;
    for (const inst of this.cabins.values()) {
      const f = inst.getFloorHeight(wx, wz, currentY);
      if (f && (!best || f.y > best.y)) best = f;
    }
    return best;
  }

  getCabinCeilingHeight(wx: number, wz: number, currentY: number): number | null {
    for (const inst of this.cabins.values()) {
      const c = inst.getCeilingHeight(wx, wz, currentY);
      if (c !== null) return c;
    }
    return null;
  }

  resolveCabinCollisions(
    pos: { x: number; z: number },
    playerY: number,
    radius: number,
    blockInterior = false,
  ): void {
    for (const inst of this.cabins.values()) {
      inst.resolveCollision(pos, playerY, radius, blockInterior);
    }
  }

  /** Resolves smooth sliding collision against pine trunks, boulders, AND cabin walls/doors/furniture. */
  resolveWorldCollisions(
    pos: { x: number; z: number },
    actorY: number,
    radius: number,
    blockCabinInterior = false,
  ): void {
    const actorHeight = 1.72;
    const minCX = Math.max(0, Math.floor((pos.x - radius - 3 + HALF_WORLD) / CHUNK_SIZE));
    const maxCX = Math.min(CHUNKS_PER_SIDE - 1, Math.floor((pos.x + radius + 3 + HALF_WORLD) / CHUNK_SIZE));
    const minCZ = Math.max(0, Math.floor((pos.z - radius - 3 + HALF_WORLD) / CHUNK_SIZE));
    const maxCZ = Math.min(CHUNKS_PER_SIDE - 1, Math.floor((pos.z + radius + 3 + HALF_WORLD) / CHUNK_SIZE));

    for (let pass = 0; pass < 2; pass++) {
      for (let cz = minCZ; cz <= maxCZ; cz++) {
        for (let cx = minCX; cx <= maxCX; cx++) {
          const cols = this.chunks[cz * CHUNKS_PER_SIDE + cx].solidColliders;
          for (let i = 0; i < cols.length; i++) {
            const c = cols[i];
            if (actorY >= c.y + c.height || actorY + actorHeight <= c.y) continue;
            const minDist = radius + c.radius;
            const dx = pos.x - c.x;
            const dz = pos.z - c.z;
            const distSq = dx * dx + dz * dz;
            if (distSq >= minDist * minDist) continue;
            if (distSq > 1e-8) {
              const dist = Math.sqrt(distSq);
              const push = minDist - dist;
              pos.x += (dx / dist) * push;
              pos.z += (dz / dist) * push;
            } else {
              pos.x += minDist;
            }
          }
        }
      }
      for (const inst of this.cabins.values()) {
        inst.resolveCollision(pos, actorY, radius, blockCabinInterior);
      }
    }
  }

  /** Returns nearest solid cabin wall/door hit distance along a shot ray, or null if clear. */
  raycastCabinWall(
    ox: number,
    oy: number,
    oz: number,
    dx: number,
    dy: number,
    dz: number,
    maxDist: number,
  ): number | null {
    let best: number | null = null;
    for (const inst of this.cabins.values()) {
      const hit = inst.raycastWall(ox, oy, oz, dx, dy, dz, best ?? maxDist);
      if (hit !== null && (best === null || hit < best)) best = hit;
    }
    return best;
  }

  findNearestInteractable(wx: number, wy: number, wz: number): CabinInteractable | null {
    let best: CabinInteractable | null = null;
    for (const inst of this.cabins.values()) {
      const candidate = inst.findInteractable(wx, wy, wz);
      if (candidate && (!best || candidate.distance < best.distance)) {
        best = candidate;
      }
    }
    return best;
  }

  getNearestFireplace(
    wx: number,
    wy: number,
    wz: number,
  ): { distance: number; inside: boolean; stoke: number } | null {
    let best: { distance: number; inside: boolean; stoke: number } | null = null;
    for (const inst of this.cabins.values()) {
      const info = inst.getFireplaceInfo(wx, wy, wz);
      if (info && (!best || info.distance < best.distance)) {
        best = info;
      }
    }
    return best;
  }

  getCabinSeatPose(cabinId: number): { x: number; y: number; z: number; yaw: number; pitch: number } | null {
    const inst = this.cabins.get(cabinId);
    return inst ? inst.getSeatPose() : null;
  }

  getCabinBedPose(cabinId: number): {
    pillowX: number;
    pillowY: number;
    pillowZ: number;
    standX: number;
    standZ: number;
    yaw: number;
    pitch: number;
  } | null {
    const inst = this.cabins.get(cabinId);
    return inst ? inst.getBedPose() : null;
  }

  setCabinSleeping(cabinId: number, sleeping: boolean): void {
    const inst = this.cabins.get(cabinId);
    inst?.setSleeping(sleeping);
  }

  triggerCabinInteract(
    cabinId: number,
    kind: CabinInteractableKind,
  ): 'door-open' | 'door-close' | 'lamp' | 'fire' | 'chair' | 'bed' | null {
    const inst = this.cabins.get(cabinId);
    if (!inst) return null;
    return inst.triggerInteract(kind);
  }

  setDayLook(look: DayLook): void {
    this.terrainMat.uniforms.uMistColor.value.setRGB(look.mistCool[0], look.mistCool[1], look.mistCool[2]);
    this.terrainMat.uniforms.uMistWarm.value.setRGB(look.mistWarm[0], look.mistWarm[1], look.mistWarm[2]);
    this.terrainMat.uniforms.uSunColor.value.setRGB(look.sunColor[0], look.sunColor[1], look.sunColor[2]);
    this.terrainMat.uniforms.uCabinGlow.value.setRGB(
      1.0 * look.cabinBounceScale,
      0.66 * look.cabinBounceScale,
      0.34 * look.cabinBounceScale,
    );
    this.waterMat.uniforms.uMistColor.value.setRGB(look.mistCool[0], look.mistCool[1], look.mistCool[2]);
    this.waterMat.uniforms.uMistWarm.value.setRGB(look.mistWarm[0], look.mistWarm[1], look.mistWarm[2]);
    this.waterMat.uniforms.uSkyCool.value.setRGB(look.skyMid[0], look.skyMid[1], look.skyMid[2]);
    this.waterMat.uniforms.uSkyWarm.value.setRGB(look.skyHorizonWarm[0], look.skyHorizonWarm[1], look.skyHorizonWarm[2]);
    this.pineTierMat.uniforms.uMistColor.value.setRGB(look.mistCool[0], look.mistCool[1], look.mistCool[2]);
    this.pineTierMat.uniforms.uMistWarm.value.setRGB(look.mistWarm[0], look.mistWarm[1], look.mistWarm[2]);
    this.grassMat.uniforms.uMistColor.value.setRGB(look.mistCool[0], look.mistCool[1], look.mistCool[2]);
    this.grassMat.uniforms.uMistWarm.value.setRGB(look.mistWarm[0], look.mistWarm[1], look.mistWarm[2]);
    this.bushMat.uniforms.uMistColor.value.setRGB(look.mistCool[0], look.mistCool[1], look.mistCool[2]);
    this.bushMat.uniforms.uMistWarm.value.setRGB(look.mistWarm[0], look.mistWarm[1], look.mistWarm[2]);
    this.flowerMat.uniforms.uMistColor.value.setRGB(look.mistCool[0], look.mistCool[1], look.mistCool[2]);
    this.flowerMat.uniforms.uMistWarm.value.setRGB(look.mistWarm[0], look.mistWarm[1], look.mistWarm[2]);
    this.rockMat.uniforms.uMistColor.value.setRGB(look.mistCool[0], look.mistCool[1], look.mistCool[2]);
    this.rockMat.uniforms.uMistWarm.value.setRGB(look.mistWarm[0], look.mistWarm[1], look.mistWarm[2]);
  }

  /** Live-switches all world materials, foliage textures, water, rocks, and cabin roofs to a new palette. */
  setPalette(palette: ValleyPalette): void {
    this.isSnowy = palette.isSnowy;
    const t = this.terrainMat.uniforms;
    t.uSunColor.value.set(palette.sunColor);
    t.uSnowLit.value.set(palette.snowLit);
    t.uSnowMid.value.set(palette.snowMid);
    t.uSnowShade.value.set(palette.snowShade);
    t.uSnowDeepShade.value.set(palette.snowDeepShade);
    t.uMeadowGrass.value.set(palette.meadowGrass);
    t.uMeadowOchre.value.set(palette.meadowOchre);
    t.uMeadowFrost.value.set(palette.meadowFrost);
    t.uForestFloor.value.set(palette.forestFloor);
    t.uBankPebble.value.set(palette.bankPebble);
    t.uRiverBed.value.set(palette.riverBed);
    t.uWashSnow.value.set(palette.washSnow);
    t.uWashShade.value.set(palette.washShade);
    t.uWashMeadow.value.set(palette.washMeadow);
    t.uWashForest.value.set(palette.washForest);
    t.uMistColor.value.set(palette.mistColor);
    t.uMistWarm.value.set(palette.mistWarmColor);
    t.uCabinGlow.value.set(palette.cabinBounce);

    const w = this.waterMat.uniforms;
    w.uShallow.value.set(palette.waterShallow);
    w.uDeep.value.set(palette.waterDeep);
    w.uFoam.value.set(palette.waterFoam);
    w.uGlint.value.set(palette.waterGlint);
    w.uSkyCool.value.set(palette.skyMid);
    w.uSkyWarm.value.set(palette.skyHorizonWarm);
    w.uMistColor.value.set(palette.mistColor);
    w.uMistWarm.value.set(palette.mistWarmColor);

    this.pineTierMat.uniforms.uMap.value = palette.isSnowy
      ? this.textures.pineBoughSnowHeavy
      : this.textures.meadowPineBough;
    this.pineTierMat.uniforms.uSunColor.value.set(palette.sunColor);
    this.pineTierMat.uniforms.uShadeTint.value.set(palette.pineShadeTint);
    this.pineTierMat.uniforms.uWarmTint.value.set(palette.pineWarmTint);
    this.pineTierMat.uniforms.uMistColor.value.set(palette.mistColor);
    this.pineTierMat.uniforms.uMistWarm.value.set(palette.mistWarmColor);

    this.grassMat.uniforms.uMap.value = palette.isSnowy
      ? this.textures.grassTuft
      : this.textures.meadowGrassTuft;
    this.grassMat.uniforms.uWarm.value.set(palette.cardWarmGrass);
    this.grassMat.uniforms.uShade.value.set(palette.cardShadeTint);

    this.bushMat.uniforms.uMap.value = palette.isSnowy
      ? this.textures.frostBush
      : this.textures.meadowBush;
    this.bushMat.uniforms.uWarm.value.set(palette.cardWarmBush);
    this.bushMat.uniforms.uShade.value.set(palette.cardShadeTint);

    this.flowerMat.uniforms.uMap.value = palette.isSnowy
      ? this.textures.winterFlower
      : this.textures.meadowFlower;
    this.flowerMat.uniforms.uWarm.value.set(palette.cardWarmFlower);
    this.flowerMat.uniforms.uShade.value.set(palette.cardShadeTint);

    this.rockMat.uniforms.uRockDark.value.set(palette.rockDark);
    this.rockMat.uniforms.uRockLit.value.set(palette.rockLit);
    this.rockMat.uniforms.uSnowCap.value.set(palette.rockCapLit);
    this.rockMat.uniforms.uSnowShade.value.set(palette.rockCapShade);
    this.rockMat.uniforms.uMistColor.value.set(palette.mistColor);
    this.rockMat.uniforms.uMistWarm.value.set(palette.mistWarmColor);

    this.cabinBank.applyPalette(palette);
    for (const inst of this.cabins.values()) {
      inst.setSnowy(palette.isSnowy);
    }
  }

  setSnowTrail(
    texture: THREE.Texture,
    centerX: number,
    centerZ: number,
    size: number,
    active: boolean,
  ): void {
    this.terrainMat.uniforms.uSnowTrailTex.value = texture;
    this.terrainMat.uniforms.uSnowTrailCenter.value.set(centerX, centerZ);
    this.terrainMat.uniforms.uSnowTrailSize.value = size;
    this.terrainMat.uniforms.uSnowTrailActive.value = active ? 1.0 : 0.0;
  }

  setFogScale(fogScale: number): void {
    this.terrainMat.uniforms.uFogScale.value = fogScale;
    this.waterMat.uniforms.uFogScale.value = fogScale;
    this.pineTierMat.uniforms.uFogScale.value = fogScale;
    this.grassMat.uniforms.uFogScale.value = fogScale;
    this.bushMat.uniforms.uFogScale.value = fogScale;
    this.flowerMat.uniforms.uFogScale.value = fogScale;
    this.rockMat.uniforms.uFogScale.value = fogScale;
  }

  update(dt: number, time: number, overheadFactor: number, cameraPos: THREE.Vector3): void {
    this.terrainMat.uniforms.uTime.value = time;
    this.terrainMat.uniforms.uOverhead.value = overheadFactor;
    this.terrainMat.uniforms.uCameraPos.value.copy(cameraPos);

    this.waterMat.uniforms.uTime.value = time;
    this.waterMat.uniforms.uOverhead.value = overheadFactor;
    this.waterMat.uniforms.uCameraPos.value.copy(cameraPos);

    this.pineTierMat.uniforms.uTime.value = time;
    this.pineTierMat.uniforms.uOverhead.value = overheadFactor;
    this.pineTierMat.uniforms.uCameraPos.value.copy(cameraPos);

    this.grassMat.uniforms.uTime.value = time;
    this.grassMat.uniforms.uOverhead.value = overheadFactor;
    this.grassMat.uniforms.uCameraPos.value.copy(cameraPos);

    this.bushMat.uniforms.uTime.value = time;
    this.bushMat.uniforms.uOverhead.value = overheadFactor;
    this.bushMat.uniforms.uCameraPos.value.copy(cameraPos);

    this.flowerMat.uniforms.uTime.value = time;
    this.flowerMat.uniforms.uOverhead.value = overheadFactor;
    this.flowerMat.uniforms.uCameraPos.value.copy(cameraPos);

    this.rockMat.uniforms.uCameraPos.value.copy(cameraPos);

    // Distance-cull instanced props per chunk relative to camera XZ
    const cx = cameraPos.x;
    const cz = cameraPos.z;
    for (let i = 0; i < this.chunks.length; i++) {
      const ch = this.chunks[i];
      const dx = ch.centerX - cx;
      const dz = ch.centerZ - cz;
      const distSq = dx * dx + dz * dz;
      const showClose = distSq < CLOSE_CARD_DIST_SQ;
      const showMid = distSq < MID_PROP_DIST_SQ;
      const showTrees = distSq < TREE_DIST_SQ;
      const castTrunkShadow = distSq < SHADOW_TRUNK_DIST_SQ;
      for (let j = 0; j < ch.closeCards.length; j++) ch.closeCards[j].visible = showClose;
      for (let j = 0; j < ch.midProps.length; j++) ch.midProps[j].visible = showMid;
      for (let j = 0; j < ch.trees.length; j++) {
        ch.trees[j].visible = showTrees;
        if (j === 0) ch.trees[j].castShadow = castTrunkShadow;
      }
    }

    for (const inst of this.cabins.values()) {
      inst.update(dt, time);
    }
  }

  dispose(): void {
    for (const c of this.chunks) {
      c.terrainMesh.geometry.setIndex(null);
      c.terrainMesh.geometry.dispose();
      if (c.waterMesh) {
        c.waterMesh.geometry.setIndex(null);
        c.waterMesh.geometry.dispose();
      }
      c.propDisposables.forEach((d) => d.dispose());
    }
    this.sharedIndices.dispose();
    for (const inst of this.cabins.values()) inst.dispose();
    this.cabins.clear();
    this.cabinBank.dispose();
    this.terrainMat.dispose();
    this.waterMat.dispose();
    this.pineTierMat.dispose();
    this.trunkMat.dispose();
    this.grassMat.dispose();
    this.bushMat.dispose();
    this.flowerMat.dispose();
    this.rockMat.dispose();
    this.trunkGeo.dispose();
    this.pineTierGeo.dispose();
    this.grassGeo.dispose();
    this.bushGeo.dispose();
    this.flowerGeo.dispose();
    this.rockGeo.dispose();
  }
}
