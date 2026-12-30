import * as THREE from 'three';
import { clamp, fbm2D, lerp, smoothstep } from '../core/noise';
import { ValleyPalette } from '../core/palette';
import { ProceduralTextureSet } from './textures';

export const WATER_LEVEL = -0.78;
export const RIVER_BED = -1.7;
export const CABIN_POS = { x: 8.6, z: -10.8, rotY: -0.22 };

/** Smooth S-curving meltwater river spine sweeping through the valley toward the sunset gap. */
export function riverCenterX(z: number): number {
  return (
    -2.8 +
    Math.sin(z * 0.048 + 0.45) * 6.4 +
    Math.sin(z * 0.019 - 0.8) * 5.2 +
    z * -0.06
  );
}

/** Noise-wobbled half-width so river banks always feel organic and never ruled. */
export function riverHalfWidth(x: number, z: number): number {
  const base = 3.9 + Math.sin(z * 0.09 + 1.2) * 0.95;
  const wobble = fbm2D(x * 0.14 + 2.3, z * 0.14 - 1.1, 3, 557) * 1.15;
  return clamp(base + wobble, 2.5, 6.2);
}

/** Signed distance to the river water edge (negative inside river, positive on land). */
export function riverBankDistance(x: number, z: number): number {
  const cx = riverCenterX(z);
  const wobbleX = fbm2D(x * 0.09 - 4.1, z * 0.09 + 2.7, 2, 613) * 1.4;
  return Math.abs(x - cx + wobbleX) - riverHalfWidth(x, z);
}

/** Deterministic valley heightfield for the Milestone 1 look-test scene. */
export function sampleTerrainHeight(x: number, z: number): number {
  const r = Math.hypot(x, z);

  // Gentle rolling base snow valley
  let h =
    fbm2D(x * 0.018 + 3.1, z * 0.018 - 1.4, 4, 307) * 2.1 +
    fbm2D(x * 0.055 - 2.0, z * 0.055 + 4.2, 3, 719) * 0.38;

  // Gently sculpted meadow clearing on the west & south sides of the cabin
  const clearingMask = smoothstep(26, 6, Math.hypot(x - 1.0, z - 2.0));
  h = lerp(h, h * 0.35 + 0.42, clearingMask * 0.65);

  // Rising enclosing hills toward the outer rim (never revealing a flat edge)
  const rimStart = smoothstep(32, 92, r);
  const farHills = smoothstep(75, 165, r);
  const hillNoise = fbm2D(x * 0.016 - 5.2, z * 0.016 + 3.7, 4, 911) * 0.5 + 0.5;
  h += rimStart * (5.5 + hillNoise * 13.5) + farHills * (14.0 + hillNoise * 22.0);

  // Gentle open saddle directly toward the low evening sun (-0.62, -0.75) so warm light pours into the valley
  const dirLen = Math.max(1, r);
  const sunAlign = Math.max(0, (-x * 0.62 - z * 0.75) / dirLen);
  h -= sunAlign * sunAlign * rimStart * 7.2;

  // Soft snow knoll for the cabin so it commands a cozy view over the river bend
  const dxC = x - CABIN_POS.x;
  const dzC = z - CABIN_POS.z;
  const dCabin = Math.hypot(dxC, dzC);
  const knollPad = smoothstep(11.5, 4.4, dCabin);
  h = lerp(h, 1.48, knollPad);
  // Subtle rise just behind the cabin to shelter it with pines
  const dBehind = Math.hypot(x - 14.5, z + 21.5);
  h += smoothstep(22, 4, dBehind) * 2.8;

  // Carve the curving meltwater river bed below -0.78 m water level
  const bankDist = riverBankDistance(x, z);
  if (bankDist < 7.5) {
    // Bank taper from land down through shallow shelf to -1.7m bed
    const t = smoothstep(-2.4, 5.2, bankDist);
    const bedRipple = fbm2D(x * 0.25, z * 0.25, 2, 1301) * 0.12;
    const bedH = RIVER_BED + bedRipple;
    const bankSlope = lerp(bedH, Math.max(0.18, h), t);
    // Keep the knoll safe from river carving
    h = lerp(bankSlope, h, knollPad * 0.92);
  }

  return h;
}

/** Weight [0..1] for snow-dusted winter meadow clearing (exposed dry gold sedge & sage tufts). */
export function sampleMeadowWeight(x: number, z: number): number {
  const h = sampleTerrainHeight(x, z);
  const bd = riverBankDistance(x, z);
  if (h < WATER_LEVEL + 0.08) return 0;
  const patch = fbm2D(x * 0.095 + 1.4, z * 0.095 - 2.3, 3, 443) * 0.5 + 0.5;
  const clearing = smoothstep(28, 8, Math.hypot(x + 1.0, z - 1.5));
  const nearBank = smoothstep(9.5, 1.4, Math.max(0, bd)) * 0.72;
  const nearCabin = smoothstep(12, 4.2, Math.hypot(x - CABIN_POS.x, z - CABIN_POS.z)) * 0.35;
  const raw = (patch * 0.65 + nearBank * 0.55 + nearCabin) * (0.35 + 0.75 * clearing);
  return clamp(smoothstep(0.32, 0.78, raw), 0, 1);
}

/** Approximate terrain normal via central finite differences. */
export function sampleTerrainNormal(x: number, z: number, out = new THREE.Vector3()): THREE.Vector3 {
  const eps = 0.35;
  const hL = sampleTerrainHeight(x - eps, z);
  const hR = sampleTerrainHeight(x + eps, z);
  const hD = sampleTerrainHeight(x, z - eps);
  const hU = sampleTerrainHeight(x, z + eps);
  return out.set(hL - hR, 2 * eps, hD - hU).normalize();
}

export interface TerrainSystem {
  group: THREE.Group;
  update: (time: number, overheadFactor: number, cameraPos: THREE.Vector3) => void;
  dispose: () => void;
}

export function createTerrainSystem(
  palette: ValleyPalette,
  textures: ProceduralTextureSet,
): TerrainSystem {
  const group = new THREE.Group();
  const size = 280;
  const segs = 220;
  const geo = new THREE.PlaneGeometry(size, size, segs, segs);
  geo.rotateX(-Math.PI / 2);

  const posAttr = geo.attributes.position as THREE.BufferAttribute;
  const count = posAttr.count;
  const meadowArr = new Float32Array(count);
  const bankArr = new Float32Array(count);

  for (let i = 0; i < count; i++) {
    const x = posAttr.getX(i);
    const z = posAttr.getZ(i);
    const y = sampleTerrainHeight(x, z);
    posAttr.setY(i, y);
    meadowArr[i] = sampleMeadowWeight(x, z);
    bankArr[i] = riverBankDistance(x, z);
  }

  geo.setAttribute('aMeadow', new THREE.BufferAttribute(meadowArr, 1));
  geo.setAttribute('aBankDist', new THREE.BufferAttribute(bankArr, 1));
  geo.computeVertexNormals();

  const sunDir = new THREE.Vector3(...palette.sunDirection).normalize();

  const mat = new THREE.ShaderMaterial({
    uniforms: {
      uTime: { value: 0 },
      uOverhead: { value: 0 },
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
      uBankPebble: { value: new THREE.Color(palette.bankPebble) },
      uRiverBed: { value: new THREE.Color(palette.riverBed) },
      uWashSnow: { value: new THREE.Color(palette.washSnow) },
      uWashShade: { value: new THREE.Color(palette.washShade) },
      uWashMeadow: { value: new THREE.Color(palette.washMeadow) },
      uMistColor: { value: new THREE.Color(palette.mistColor) },
      uMistWarm: { value: new THREE.Color(palette.mistWarmColor) },
      uCabinPos: { value: new THREE.Vector3(CABIN_POS.x, 2.2, CABIN_POS.z) },
      uCabinGlow: { value: new THREE.Color(palette.cabinBounce) },
      uWaterLevel: { value: WATER_LEVEL },
      uCameraPos: { value: new THREE.Vector3() },
    },
    vertexShader: `
      attribute float aMeadow;
      attribute float aBankDist;
      varying vec3 vWorldPos;
      varying vec3 vWorldNormal;
      varying float vMeadow;
      varying float vBankDist;

      void main() {
        vec4 wp = modelMatrix * vec4(position, 1.0);
        vWorldPos = wp.xyz;
        vWorldNormal = normalize(mat3(modelMatrix) * normal);
        vMeadow = aMeadow;
        vBankDist = aBankDist;
        gl_Position = projectionMatrix * viewMatrix * wp;
      }
    `,
    fragmentShader: `
      uniform float uTime;
      uniform float uOverhead;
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
      uniform vec3 uBankPebble;
      uniform vec3 uRiverBed;
      uniform vec3 uWashSnow;
      uniform vec3 uWashShade;
      uniform vec3 uWashMeadow;
      uniform vec3 uMistColor;
      uniform vec3 uMistWarm;
      uniform vec3 uCabinPos;
      uniform vec3 uCabinGlow;
      uniform float uWaterLevel;
      uniform vec3 uCameraPos;

      varying vec3 vWorldPos;
      varying vec3 vWorldNormal;
      varying float vMeadow;
      varying float vBankDist;

      void main() {
        vec3 N = normalize(vWorldNormal);
        vec3 L = normalize(uSunDir);
        vec3 V = normalize(uCameraPos - vWorldPos);
        float dist = length(vWorldPos - uCameraPos);

        // Layered world-space painterly brush-stroke grain (never one tiling texture)
        vec3 gMacro = texture2D(uBrushTex, vWorldPos.xz * 0.018 + vec2(0.13, 0.27)).rgb;
        vec3 gMid = texture2D(uBrushTex, vWorldPos.xz * 0.055 + vec2(0.41, -0.19)).rgb;
        vec3 gFine = texture2D(uBrushTex, vWorldPos.xz * 0.145 + vec2(-0.33, 0.57)).rgb;

        float patchNoise = mix(gMacro.r * 0.55 + gMid.g * 0.45, gMacro.r * 0.72 + gMacro.b * 0.28, uOverhead);
        float strokeGrain = mix(gFine.r - 0.5, (gMid.r - 0.5) * 0.45, uOverhead);

        // Painterly wrap diffuse lighting: warm peach-cream crests, cool cerulean troughs
        float ndl = dot(N, L);
        float wrapLit = smoothstep(-0.28, 0.72, ndl + strokeGrain * 0.18 + (patchNoise - 0.5) * 0.14);

        // Soft shadow bias on steep slopes facing away from sun
        float slope = 1.0 - clamp(N.y, 0.0, 1.0);
        vec3 snowCol = mix(uSnowShade, uSnowMid, smoothstep(0.0, 0.55, wrapLit));
        snowCol = mix(snowCol, uSnowLit, smoothstep(0.42, 0.96, wrapLit));

        // Layered meadow ochre/sage brush patches peeking cleanly through drifted snow
        float mMask = smoothstep(0.28, 0.76, vMeadow + (patchNoise - 0.5) * 0.42 + strokeGrain * 0.22);
        vec3 meadowBase = mix(uMeadowGrass, uMeadowOchre, smoothstep(0.25, 0.78, gMid.b));
        meadowBase = mix(meadowBase, uMeadowFrost, smoothstep(0.55, 0.95, gFine.g) * 0.48);
        vec3 meadowLit = meadowBase * mix(vec3(0.58, 0.68, 0.86), vec3(1.24, 1.06, 0.88), wrapLit);

        vec3 albedo = mix(snowCol, meadowLit, mMask * (1.0 - smoothstep(0.32, 0.68, slope) * 0.5));

        // Subtle exposed rocky slate on steeper hillsides
        float rockMask = smoothstep(0.28, 0.56, slope + (gMid.r - 0.5) * 0.16);
        albedo = mix(albedo, uBankPebble * mix(vec3(0.65, 0.74, 0.92), vec3(1.12, 1.02, 0.95), wrapLit), rockMask * 0.48);

        // Damp river bank pebbles & submerged silt bed
        float aboveWater = vWorldPos.y - uWaterLevel;
        float bankWet = smoothstep(0.95, 0.02, aboveWater + (gMid.r - 0.5) * 0.25);
        albedo = mix(albedo, uBankPebble * 0.72, bankWet * 0.72);
        float submerged = smoothstep(0.08, -0.55, aboveWater);
        albedo = mix(albedo, uRiverBed, submerged * 0.92);

        // View-from-above watercolor wash blend so overhead view never shimmers or stripes
        vec3 washBase = mix(uWashShade, uWashSnow, smoothstep(0.1, 0.85, wrapLit));
        washBase = mix(washBase, uWashMeadow, smoothstep(0.35, 0.82, vMeadow + (gMacro.r - 0.5) * 0.25) * 0.65);
        washBase = mix(washBase, uRiverBed, submerged * 0.85);
        albedo = mix(albedo, washBase, uOverhead * 0.62);

        // Foreground sinks gracefully into cool blue evening shade
        float fgShade = smoothstep(26.0, 5.0, dist) * (1.0 - wrapLit * 0.62) * (1.0 - uOverhead * 0.75);
        albedo = mix(albedo, uSnowDeepShade * 0.88, fgShade * 0.34);

        // Delicate backlit snow sparkle rim near grazing sun angle
        float fresnel = pow(1.0 - max(dot(N, V), 0.0), 3.2);
        float backSun = pow(max(dot(-V, L), 0.0), 2.5);
        albedo += uSunColor * fresnel * backSun * 0.24 * (1.0 - submerged) * (1.0 - mMask * 0.6);

        // Warm golden window/porch bounce spilled onto the snow around the cabin
        float dCabin = length(vWorldPos.xz - uCabinPos.xz);
        float cabinPool = exp(-dCabin * dCabin * 0.017) * smoothstep(2.8, 0.2, abs(vWorldPos.y - 1.5));
        float frontBias = smoothstep(-5.5, 4.5, dot(vWorldPos.xz - uCabinPos.xz, vec2(-0.5, 0.86)));
        albedo += uCabinGlow * cabinPool * (0.28 + 0.52 * frontBias) * (1.0 - submerged);

        // Gentle warm/cool atmospheric valley mist matching the sky dome
        vec3 viewDir = normalize(vWorldPos - uCameraPos);
        float sunSide = pow(clamp(dot(viewDir, L) * 0.5 + 0.5, 0.0, 1.0), 2.2);
        vec3 mistCol = mix(uMistColor, uMistWarm, sunSide * 0.76);

        float distFog = 1.0 - exp(-pow(max(dist - 16.0, 0.0) * 0.0108, 1.38));
        float lowMist = exp(-max(vWorldPos.y - (uWaterLevel + 0.4), 0.0) * 0.32) * smoothstep(10.0, 44.0, dist);
        float fogAmt = clamp(max(distFog, lowMist * 0.58) * (1.0 - uOverhead * 0.48), 0.0, 0.92);

        vec3 finalCol = mix(albedo, mistCol, fogAmt);
        gl_FragColor = vec4(finalCol, 1.0);
        #include <tonemapping_fragment>
        #include <colorspace_fragment>
      }
    `,
  });

  const mesh = new THREE.Mesh(geo, mat);
  mesh.receiveShadow = true;
  group.add(mesh);

  // Subtle translucent drifting mist ribbon hovering just over the far river bend
  const mistGeo = new THREE.PlaneGeometry(110, 110);
  mistGeo.rotateX(-Math.PI / 2);
  const mistMat = new THREE.ShaderMaterial({
    transparent: true,
    depthWrite: false,
    uniforms: {
      uTime: { value: 0 },
      uMistCool: { value: new THREE.Color(palette.mistColor) },
      uMistWarm: { value: new THREE.Color(palette.mistWarmColor) },
      uOverhead: { value: 0 },
    },
    vertexShader: `
      varying vec3 vWorldPos;
      void main() {
        vec4 wp = modelMatrix * vec4(position, 1.0);
        vWorldPos = wp.xyz;
        gl_Position = projectionMatrix * viewMatrix * wp;
      }
    `,
    fragmentShader: `
      uniform float uTime;
      uniform vec3 uMistCool;
      uniform vec3 uMistWarm;
      uniform float uOverhead;
      varying vec3 vWorldPos;

      float hash21(vec2 p) {
        p = fract(p * vec2(234.34, 435.345));
        p += dot(p, p + 34.23);
        return fract(p.x * p.y);
      }
      float vnoise(vec2 p) {
        vec2 i = floor(p);
        vec2 f = fract(p);
        f = f * f * (3.0 - 2.0 * f);
        return mix(
          mix(hash21(i), hash21(i + vec2(1.0, 0.0)), f.x),
          mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), f.x),
          f.y
        );
      }

      void main() {
        vec2 p = vWorldPos.xz * 0.045 + vec2(uTime * 0.015, -uTime * 0.008);
        float n = vnoise(p) * 0.65 + vnoise(p * 2.1 + 3.7) * 0.35;
        float distRing = smoothstep(8.0, 28.0, length(vWorldPos.xz - vec2(2.0, 4.0)));
        float backBias = smoothstep(6.0, -34.0, vWorldPos.z);
        float edgeFade = smoothstep(54.0, 28.0, length(vWorldPos.xz));
        float alpha = smoothstep(0.35, 0.85, n) * distRing * (0.28 + 0.72 * backBias) * edgeFade * 0.28 * (1.0 - uOverhead * 0.85);
        vec3 col = mix(uMistCool, uMistWarm, smoothstep(12.0, -35.0, vWorldPos.x) * 0.65);
        gl_FragColor = vec4(col, alpha);
        #include <tonemapping_fragment>
        #include <colorspace_fragment>
      }
    `,
  });
  const mistPlane = new THREE.Mesh(mistGeo, mistMat);
  mistPlane.position.y = WATER_LEVEL + 1.55;
  group.add(mistPlane);

  return {
    group,
    update: (time: number, overheadFactor: number, cameraPos: THREE.Vector3) => {
      mat.uniforms.uTime.value = time;
      mat.uniforms.uOverhead.value = overheadFactor;
      mat.uniforms.uCameraPos.value.copy(cameraPos);
      mistMat.uniforms.uTime.value = time;
      mistMat.uniforms.uOverhead.value = overheadFactor;
    },
    dispose: () => {
      geo.dispose();
      mat.dispose();
      mistGeo.dispose();
      mistMat.dispose();
    },
  };
}
