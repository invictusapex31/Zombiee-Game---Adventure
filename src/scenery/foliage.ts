import * as THREE from 'three';
import { createRng, fbm2D, scatterFloat } from '../core/noise';
import { ValleyPalette } from '../core/palette';
import { ProceduralTextureSet } from './textures';
import {
  CABIN_POS,
  riverBankDistance,
  sampleMeadowWeight,
  sampleTerrainHeight,
  WATER_LEVEL,
} from './terrain';

export interface FoliageSystem {
  group: THREE.Group;
  update: (time: number, overheadFactor: number, cameraPos: THREE.Vector3) => void;
  dispose: () => void;
}

/**
 * Builds a single drooping spruce bough tier umbrella mesh composed of layered radial cards.
 * Stacked in 5-7 tiers on a tapered trunk, these read like expressive hand-painted evergreen trees.
 */
function buildPineBoughTierGeometry(): THREE.BufferGeometry {
  const positions: number[] = [];
  const normals: number[] = [];
  const uvs: number[] = [];
  const indices: number[] = [];

  const planes = 3; // 3 intersecting curved umbrella fans (6 drooping arms around trunk)
  let vertOffset = 0;

  for (let p = 0; p < planes; p++) {
    const yaw = (p / planes) * Math.PI;
    const cy = Math.cos(yaw);
    const sy = Math.sin(yaw);

    // 3x2 curved drooping quad strip
    const segU = 2;
    const segV = 2;
    for (let iv = 0; iv <= segV; iv++) {
      const v = iv / segV; // 0 = bottom droop, 1 = crown attachment
      const y = (v - 0.85) * 2.15 + Math.pow(1 - v, 2) * -0.42;
      const spread = 1.0 - v * 0.45;
      for (let iu = 0; iu <= segU; iu++) {
        const u = iu / segU; // 0..1 across width
        const lx = (u - 0.5) * 2.4 * spread;
        const arch = (1 - Math.abs(u - 0.5) * 2) * 0.34;
        const lz = arch + (1 - v) * 0.14;

        const wx = lx * cy - lz * sy;
        const wz = lx * sy + lz * cy;
        positions.push(wx, y, wz);

        // Soft upward-tilted storybook normal so boughs catch warm evening sky & rim light evenly
        const nx = (wx * 0.45);
        const nz = (wz * 0.45);
        const nl = Math.hypot(nx, 0.82, nz);
        normals.push(nx / nl, 0.82 / nl, nz / nl);
        uvs.push(u, v);
      }
    }

    for (let iv = 0; iv < segV; iv++) {
      for (let iu = 0; iu < segU; iu++) {
        const a = vertOffset + iv * (segU + 1) + iu;
        const b = a + 1;
        const c = a + (segU + 1);
        const d = c + 1;
        indices.push(a, b, c);
        indices.push(b, d, c);
      }
    }
    vertOffset += (segU + 1) * (segV + 1);
  }

  const geo = new THREE.BufferGeometry();
  geo.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
  geo.setAttribute('normal', new THREE.Float32BufferAttribute(normals, 3));
  geo.setAttribute('uv', new THREE.Float32BufferAttribute(uvs, 2));
  geo.setIndex(indices);
  return geo;
}

/** Crossed curved alpha-cutout card cluster for meadow grass, frosted bushes, and winter flowers. */
function buildCrossedCardGeometry(width: number, height: number, planes = 2): THREE.BufferGeometry {
  const positions: number[] = [];
  const uvs: number[] = [];
  const indices: number[] = [];
  let offset = 0;

  for (let i = 0; i < planes; i++) {
    const a = (i / planes) * Math.PI + 0.35;
    const dx = Math.cos(a) * width * 0.5;
    const dz = Math.sin(a) * width * 0.5;

    positions.push(-dx, 0, -dz);
    positions.push(dx, 0, dz);
    positions.push(-dx * 1.08, height, -dz * 1.08);
    positions.push(dx * 1.08, height, dz * 1.08);
    uvs.push(0, 0, 1, 0, 0, 1, 1, 1);
    indices.push(offset, offset + 1, offset + 2);
    indices.push(offset + 1, offset + 3, offset + 2);
    offset += 4;
  }

  const geo = new THREE.BufferGeometry();
  geo.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
  geo.setAttribute('uv', new THREE.Float32BufferAttribute(uvs, 2));
  geo.setIndex(indices);
  geo.computeVertexNormals();
  return geo;
}

export function createFoliageSystem(
  palette: ValleyPalette,
  textures: ProceduralTextureSet,
): FoliageSystem {
  const group = new THREE.Group();
  const disposables: Array<{ dispose: () => void }> = [];
  const track = <T extends { dispose: () => void }>(d: T): T => {
    disposables.push(d);
    return d;
  };

  const sunDir = new THREE.Vector3(...palette.sunDirection).normalize();

  // ---- 1. Deterministic Scatter of Snowy Pines ----
  interface PineSpot {
    x: number;
    y: number;
    z: number;
    h: number;
    rScale: number;
    rotY: number;
    tiltX: number;
    tiltZ: number;
    tint: number;
  }

  const pineSpots: PineSpot[] = [];
  const spacing = 4.6;
  const extent = 88;
  const seed = 1337;

  // Hand-curated hero framing pines (guarantees iconic storybook silhouette behind cabin & left flank)
  const heroPines: Array<[number, number, number]> = [
    [15.4, -14.2, 19.5],
    [12.8, -18.8, 17.2],
    [4.4, -19.2, 18.4],
    [18.2, -7.8, 15.6],
    [-12.2, -16.5, 19.0],
    [-16.4, -11.0, 16.5],
    [-18.8, 4.5, 14.5],
    [-18.2, 14.2, 13.8], // gentle foreground left framing edge
    [16.8, 10.5, 14.8], // gentle foreground right framing edge
    [15.2, 4.2, 16.2],
  ];
  const heroRng = createRng(701);
  for (const [x, z, h] of heroPines) {
    pineSpots.push({
      x,
      y: sampleTerrainHeight(x, z),
      z,
      h,
      rScale: 0.92 + heroRng() * 0.22,
      rotY: heroRng() * Math.PI * 2,
      tiltX: (heroRng() - 0.5) * 0.04,
      tiltZ: (heroRng() - 0.5) * 0.04,
      tint: heroRng(),
    });
  }

  // Deterministic jittered grid across the whole surrounding valley basin
  for (let gz = -extent; gz <= extent; gz += spacing) {
    for (let gx = -extent; gx <= extent; gx += spacing) {
      const ix = Math.round(gx / spacing);
      const iz = Math.round(gz / spacing);
      const chance = scatterFloat(seed, 1, ix, iz, 0);
      const distOrigin = Math.hypot(gx, gz);

      // Keep the central hero sightline (river bend, meadow clearing, cabin doorstep) wide open!
      const inSightCorridor =
        gx > -11.5 && gx < 12.5 && gz > -15.5 && gz < 21.0;
      if (inSightCorridor) continue;

      const dCabin = Math.hypot(gx - CABIN_POS.x, gz - CABIN_POS.z);
      if (dCabin < 8.8) continue;

      // Clear foreground cone right in front of the hero camera (-12.5, 17.5)
      if (Math.hypot(gx + 12.5, gz - 17.5) < 9.5) continue;

      // Denser forests on surrounding ridges, sparser near meadow edges
      const density = distOrigin > 32 ? 0.62 : 0.34;
      if (chance > density) continue;

      const jx = (scatterFloat(seed, 1, ix, iz, 1) - 0.5) * spacing * 0.82;
      const jz = (scatterFloat(seed, 1, ix, iz, 2) - 0.5) * spacing * 0.82;
      const x = gx + jx;
      const z = gz + jz;

      const bd = riverBankDistance(x, z);
      if (bd < 2.2) continue;
      const y = sampleTerrainHeight(x, z);
      if (y < WATER_LEVEL + 0.5) continue;

      const h = 9.2 + scatterFloat(seed, 1, ix, iz, 3) * 11.2;
      pineSpots.push({
        x,
        y,
        z,
        h,
        rScale: 0.78 + scatterFloat(seed, 1, ix, iz, 4) * 0.36,
        rotY: scatterFloat(seed, 1, ix, iz, 5) * Math.PI * 2,
        tiltX: (scatterFloat(seed, 1, ix, iz, 6) - 0.5) * 0.055,
        tiltZ: (scatterFloat(seed, 1, ix, iz, 7) - 0.5) * 0.055,
        tint: scatterFloat(seed, 1, ix, iz, 8),
      });
    }
  }

  // Instanced Pine Trunks
  const trunkGeo = track(new THREE.CylinderGeometry(0.11, 0.34, 1, 7));
  trunkGeo.translate(0, 0.5, 0);
  const trunkMat = track(
    new THREE.MeshStandardMaterial({
      map: textures.bark,
      color: new THREE.Color('#6a5446'),
      roughness: 0.94,
      metalness: 0.0,
    }),
  );
  const trunkMesh = new THREE.InstancedMesh(trunkGeo, trunkMat, pineSpots.length);
  trunkMesh.castShadow = true;
  trunkMesh.receiveShadow = true;

  // Instanced Painted Snowy Pine Bough Tiers (6 tiers per pine!)
  const tiersPerPine = 6;
  const totalTiers = pineSpots.length * tiersPerPine;
  const tierGeo = track(buildPineBoughTierGeometry());
  const tierMat = track(
    new THREE.ShaderMaterial({
      side: THREE.DoubleSide,
      uniforms: {
        uTime: { value: 0 },
        uOverhead: { value: 0 },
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

          vec4 instOrigin = modelMatrix * instanceMatrix * vec4(0.0, 0.0, 0.0, 1.0);
          vec3 p = position;
          // Gentle organic evening breeze swaying outer drooping bough tips
          float swayAmt = (1.0 - uv.y) * 0.14;
          float phase = instOrigin.x * 0.23 + instOrigin.z * 0.19 + instOrigin.y * 0.35;
          p.x += sin(uTime * 1.1 + phase) * swayAmt;
          p.z += cos(uTime * 0.85 + phase * 1.3) * swayAmt * 0.7;

          vec4 wp = modelMatrix * instanceMatrix * vec4(p, 1.0);
          vWorldPos = wp.xyz;
          vWorldNormal = normalize(mat3(modelMatrix) * mat3(instanceMatrix) * normal);
          gl_Position = projectionMatrix * viewMatrix * wp;
        }
      `,
      fragmentShader: `
        uniform sampler2D uMap;
        uniform float uOverhead;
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

          float ndl = dot(N, L);
          float wrapLit = smoothstep(-0.35, 0.78, ndl);
          // Warm backlit rim along evening silhouettes
          float rim = pow(max(dot(-V, L), 0.0), 3.0) * (1.0 - vUv.y * 0.45);

          vec3 lightTint = mix(uShadeTint, uWarmTint, wrapLit);
          vec3 col = tex.rgb * vInstColor * mix(lightTint, vec3(1.0), 0.26);
          col += uSunColor * rim * 0.22;

          // Match valley atmospheric mist so distant pines dissolve softly
          vec3 viewDir = normalize(vWorldPos - uCameraPos);
          float sunSide = pow(clamp(dot(viewDir, L) * 0.5 + 0.5, 0.0, 1.0), 2.2);
          vec3 mistCol = mix(uMistColor, uMistWarm, sunSide * 0.76);
          float distFog = 1.0 - exp(-pow(max(dist - 16.0, 0.0) * 0.0108, 1.38));
          float lowMist = exp(-max(vWorldPos.y - (-0.4), 0.0) * 0.28) * smoothstep(14.0, 48.0, dist);
          float fogAmt = clamp(max(distFog, lowMist * 0.52) * (1.0 - uOverhead * 0.48), 0.0, 0.92);

          col = mix(col, mistCol, fogAmt);
          gl_FragColor = vec4(col, 1.0);
          #include <tonemapping_fragment>
          #include <colorspace_fragment>
        }
      `,
    }),
  );

  const tierMesh = new THREE.InstancedMesh(tierGeo, tierMat, totalTiers);
  tierMesh.castShadow = true;
  tierMesh.receiveShadow = true;

  const dummy = new THREE.Object3D();
  const color = new THREE.Color();
  let tIdx = 0;

  for (let i = 0; i < pineSpots.length; i++) {
    const p = pineSpots[i];
    // Trunk sunk slightly below ground (-0.35 m) so slopes never expose gaps
    dummy.position.set(p.x, p.y - 0.35, p.z);
    dummy.rotation.set(p.tiltX, p.rotY, p.tiltZ);
    dummy.scale.set(p.rScale * (p.h * 0.085), p.h * 0.78, p.rScale * (p.h * 0.085));
    dummy.updateMatrix();
    trunkMesh.setMatrixAt(i, dummy.matrix);

    const pineBrightness = 0.88 + p.tint * 0.22;
    for (let k = 0; k < tiersPerPine; k++) {
      const f = k / (tiersPerPine - 1); // 0 bottom wide tier -> 1 top narrow crown
      const ty = p.y + p.h * (0.28 + f * 0.62);
      const rad = (1.92 - f * 1.18) * p.rScale * (p.h / 13.5);
      const hScale = (1.58 - f * 0.42) * (p.h / 13.5);

      dummy.position.set(p.x + p.tiltZ * (ty - p.y), ty, p.z + p.tiltX * (ty - p.y));
      dummy.rotation.set(p.tiltX * 1.1, p.rotY + k * 0.78, p.tiltZ * 1.1);
      dummy.scale.set(rad, hScale, rad);
      dummy.updateMatrix();
      tierMesh.setMatrixAt(tIdx, dummy.matrix);

      // Subtle vertical darkening near lower interior boughs for lush painted depth
      const vertShade = 0.76 + f * 0.3;
      color.setRGB(
        pineBrightness * vertShade * (0.96 + (1 - f) * -0.05),
        pineBrightness * vertShade * (1.0 + f * 0.02),
        pineBrightness * vertShade * (1.04 - f * 0.04),
      );
      tierMesh.setColorAt(tIdx, color);
      tIdx++;
    }
  }
  trunkMesh.instanceMatrix.needsUpdate = true;
  trunkMesh.computeBoundingSphere();
  tierMesh.instanceMatrix.needsUpdate = true;
  if (tierMesh.instanceColor) tierMesh.instanceColor.needsUpdate = true;
  tierMesh.computeBoundingSphere();

  group.add(trunkMesh);
  group.add(tierMesh);

  // ---- 2. Meadow Grass, Golden Winter Sedges, Frosted Bushes & Dried Seedheads ----
  const createCardInstanced = (
    tex: THREE.CanvasTexture,
    cardW: number,
    cardH: number,
    spots: Array<{ x: number; y: number; z: number; s: number; rot: number; tint: number }>,
    swayAmp: number,
    warmShift: string,
  ) => {
    const geo = track(buildCrossedCardGeometry(cardW, cardH, 2));
    const mat = track(
      new THREE.ShaderMaterial({
        side: THREE.DoubleSide,
        uniforms: {
          uTime: { value: 0 },
          uOverhead: { value: 0 },
          uMap: { value: tex },
          uSunDir: { value: sunDir },
          uWarm: { value: new THREE.Color(warmShift) },
          uShade: { value: new THREE.Color('#6a82a4') },
          uMistColor: { value: new THREE.Color(palette.mistColor) },
          uMistWarm: { value: new THREE.Color(palette.mistWarmColor) },
          uCameraPos: { value: new THREE.Vector3() },
          uSwayAmp: { value: swayAmp },
        },
        vertexShader: `
          uniform float uTime;
          uniform float uSwayAmp;
          varying vec2 vUv;
          varying vec3 vWorldPos;
          varying vec3 vInstColor;
          void main() {
            vUv = uv;
            #ifdef USE_INSTANCING_COLOR
              vInstColor = instanceColor;
            #else
              vInstColor = vec3(1.0);
            #endif
            vec4 origin = modelMatrix * instanceMatrix * vec4(0.0, 0.0, 0.0, 1.0);
            vec3 p = position;
            float w = uv.y * uv.y * uSwayAmp;
            p.x += sin(uTime * 1.65 + origin.x * 0.45 + origin.z * 0.31) * w;
            p.z += cos(uTime * 1.25 + origin.z * 0.42) * w * 0.7;
            vec4 wp = modelMatrix * instanceMatrix * vec4(p, 1.0);
            vWorldPos = wp.xyz;
            gl_Position = projectionMatrix * viewMatrix * wp;
          }
        `,
        fragmentShader: `
          uniform sampler2D uMap;
          uniform float uOverhead;
          uniform vec3 uSunDir;
          uniform vec3 uWarm;
          uniform vec3 uShade;
          uniform vec3 uMistColor;
          uniform vec3 uMistWarm;
          uniform vec3 uCameraPos;
          varying vec2 vUv;
          varying vec3 vWorldPos;
          varying vec3 vInstColor;
          void main() {
            vec4 tex = texture2D(uMap, vUv);
            if (tex.a < 0.38) discard;
            vec3 L = normalize(uSunDir);
            vec3 V = normalize(uCameraPos - vWorldPos);
            float dist = length(vWorldPos - uCameraPos);
            float backLit = pow(max(dot(-V, L), 0.0), 2.2);
            vec3 tint = mix(uShade, uWarm, 0.48 + backLit * 0.45 + vUv.y * 0.25);
            vec3 col = tex.rgb * vInstColor * tint;
            // Fade overhead so meadow cards don't clutter watercolor washes
            vec3 viewDir = normalize(vWorldPos - uCameraPos);
            float sunSide = pow(clamp(dot(viewDir, L) * 0.5 + 0.5, 0.0, 1.0), 2.2);
            vec3 mistCol = mix(uMistColor, uMistWarm, sunSide * 0.76);
            float fogAmt = clamp((1.0 - exp(-pow(max(dist - 16.0, 0.0) * 0.0108, 1.38))) * (1.0 - uOverhead * 0.48), 0.0, 0.92);
            col = mix(col, mistCol, fogAmt);
            gl_FragColor = vec4(col, 1.0);
            #include <tonemapping_fragment>
            #include <colorspace_fragment>
          }
        `,
      }),
    );

    const mesh = new THREE.InstancedMesh(geo, mat, spots.length);
    for (let i = 0; i < spots.length; i++) {
      const s = spots[i];
      dummy.position.set(s.x, s.y - 0.04, s.z);
      dummy.rotation.set(0, s.rot, 0);
      dummy.scale.set(s.s, s.s * (0.85 + s.tint * 0.32), s.s);
      dummy.updateMatrix();
      mesh.setMatrixAt(i, dummy.matrix);
      const b = 0.86 + s.tint * 0.28;
      color.setRGB(b, b * 0.99, b * 0.96);
      mesh.setColorAt(i, color);
    }
    mesh.instanceMatrix.needsUpdate = true;
    if (mesh.instanceColor) mesh.instanceColor.needsUpdate = true;
    mesh.computeBoundingSphere();
    group.add(mesh);
    return mat;
  };

  const grassSpots: Array<{ x: number; y: number; z: number; s: number; rot: number; tint: number }> = [];
  const bushSpots: Array<{ x: number; y: number; z: number; s: number; rot: number; tint: number }> = [];
  const flowerSpots: Array<{ x: number; y: number; z: number; s: number; rot: number; tint: number }> = [];

  for (let gz = -28; gz <= 26; gz += 0.95) {
    for (let gx = -28; gx <= 26; gx += 0.95) {
      const ix = Math.round(gx * 2);
      const iz = Math.round(gz * 2);
      const x = gx + (scatterFloat(seed, 2, ix, iz, 1) - 0.5) * 0.82;
      const z = gz + (scatterFloat(seed, 2, ix, iz, 2) - 0.5) * 0.82;
      if (Math.hypot(x - CABIN_POS.x, z - CABIN_POS.z) < 4.5) continue;
      const bd = riverBankDistance(x, z);
      if (bd < 0.25) continue;
      const y = sampleTerrainHeight(x, z);
      if (y < WATER_LEVEL + 0.14) continue;
      const mw = sampleMeadowWeight(x, z);

      const pick = scatterFloat(seed, 2, ix, iz, 3);
      if (mw > 0.28 && pick < mw * 0.65) {
        grassSpots.push({
          x,
          y,
          z,
          s: 0.68 + scatterFloat(seed, 2, ix, iz, 4) * 0.68,
          rot: scatterFloat(seed, 2, ix, iz, 5) * Math.PI,
          tint: scatterFloat(seed, 2, ix, iz, 6),
        });
      }
      if (mw > 0.42 && pick > 0.86 && flowerSpots.length < 180) {
        flowerSpots.push({
          x,
          y,
          z,
          s: 0.55 + scatterFloat(seed, 2, ix, iz, 7) * 0.45,
          rot: scatterFloat(seed, 2, ix, iz, 8) * Math.PI,
          tint: scatterFloat(seed, 2, ix, iz, 9),
        });
      }
    }
  }

  // Frosted bushes tucked near rocks, fence edges, and forest skirts
  for (let gz = -26; gz <= 22; gz += 2.9) {
    for (let gx = -26; gx <= 26; gx += 2.9) {
      const ix = Math.round(gx);
      const iz = Math.round(gz);
      if (scatterFloat(seed, 3, ix, iz, 0) > 0.34) continue;
      const x = gx + (scatterFloat(seed, 3, ix, iz, 1) - 0.5) * 2.2;
      const z = gz + (scatterFloat(seed, 3, ix, iz, 2) - 0.5) * 2.2;
      if (Math.hypot(x - CABIN_POS.x, z - CABIN_POS.z) < 4.9) continue;
      if (riverBankDistance(x, z) < 0.9) continue;
      const y = sampleTerrainHeight(x, z);
      if (y < WATER_LEVEL + 0.2) continue;
      bushSpots.push({
        x,
        y,
        z,
        s: 0.85 + scatterFloat(seed, 3, ix, iz, 3) * 0.72,
        rot: scatterFloat(seed, 3, ix, iz, 4) * Math.PI,
        tint: scatterFloat(seed, 3, ix, iz, 5),
      });
    }
  }

  const grassMat = createCardInstanced(textures.grassTuft, 0.82, 0.72, grassSpots, 0.14, '#f7d8b5');
  const flowerMat = createCardInstanced(textures.winterFlower, 0.62, 0.68, flowerSpots, 0.11, '#ffdfc0');
  const bushMat = createCardInstanced(textures.frostBush, 1.55, 1.22, bushSpots, 0.05, '#f0d8c8');

  // ---- 3. Snow-Capped River Boulders & Mossy Meadow Rocks ----
  const rockGeo = track(new THREE.IcosahedronGeometry(1, 2));
  const rPos = rockGeo.attributes.position as THREE.BufferAttribute;
  for (let i = 0; i < rPos.count; i++) {
    const vx = rPos.getX(i);
    const vy = rPos.getY(i);
    const vz = rPos.getZ(i);
    const n = fbm2D(vx * 1.8 + 1.1, vz * 1.8 - 2.3 + vy * 1.2, 2, 881);
    const squash = vy < 0 ? 0.58 : 0.78;
    const s = 0.88 + n * 0.22;
    rPos.setXYZ(i, vx * s, vy * squash * s, vz * s);
  }
  rockGeo.computeVertexNormals();

  const rockMat = track(
    new THREE.ShaderMaterial({
      uniforms: {
        uSunDir: { value: sunDir },
        uRockDark: { value: new THREE.Color('#3b424c') },
        uRockLit: { value: new THREE.Color('#7a787e') },
        uSnowCap: { value: new THREE.Color(palette.snowLit) },
        uSnowShade: { value: new THREE.Color(palette.snowShade) },
        uMistColor: { value: new THREE.Color(palette.mistColor) },
        uMistWarm: { value: new THREE.Color(palette.mistWarmColor) },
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
        uniform vec3 uCameraPos;
        varying vec3 vWorldPos;
        varying vec3 vWorldNormal;
        void main() {
          vec3 N = normalize(vWorldNormal);
          vec3 L = normalize(uSunDir);
          float dist = length(vWorldPos - uCameraPos);
          float wrapLit = smoothstep(-0.25, 0.78, dot(N, L));
          vec3 rock = mix(uRockDark, uRockLit, wrapLit);
          // Snow settles softly on top normals facing the sky above waterline
          float aboveWater = smoothstep(-0.76, -0.35, vWorldPos.y);
          float snowMask = smoothstep(0.42, 0.72, N.y) * aboveWater;
          vec3 snow = mix(uSnowShade, uSnowCap, wrapLit);
          vec3 col = mix(rock, snow, snowMask * 0.92);
          vec3 viewDir = normalize(vWorldPos - uCameraPos);
          float sunSide = pow(clamp(dot(viewDir, L) * 0.5 + 0.5, 0.0, 1.0), 2.2);
          vec3 mistCol = mix(uMistColor, uMistWarm, sunSide * 0.76);
          float fogAmt = clamp(1.0 - exp(-pow(max(dist - 16.0, 0.0) * 0.0108, 1.38)), 0.0, 0.92);
          gl_FragColor = vec4(mix(col, mistCol, fogAmt), 1.0);
          #include <tonemapping_fragment>
          #include <colorspace_fragment>
        }
      `,
    }),
  );

  // Hand-placed hero riverbank rocks + deterministic scatter along stream
  const rockList: Array<{ x: number; y: number; z: number; sx: number; sy: number; sz: number; ry: number }> = [
    { x: -1.6, y: -0.78, z: 6.2, sx: 1.05, sy: 0.72, sz: 0.92, ry: 0.4 },
    { x: -0.2, y: -0.82, z: 4.8, sx: 0.65, sy: 0.52, sz: 0.58, ry: 1.2 },
    { x: 2.3, y: sampleTerrainHeight(2.3, 1.4) - 0.12, z: 1.4, sx: 1.35, sy: 0.85, sz: 1.1, ry: 2.1 },
    { x: -6.8, y: sampleTerrainHeight(-6.8, -2.6) - 0.1, z: -2.6, sx: 1.42, sy: 0.9, sz: 1.18, ry: 0.8 },
    { x: 0.8, y: -0.76, z: -9.5, sx: 0.92, sy: 0.64, sz: 0.82, ry: 1.7 },
    { x: -5.4, y: sampleTerrainHeight(-5.4, 11.2) - 0.15, z: 11.2, sx: 1.12, sy: 0.68, sz: 0.95, ry: 2.7 },
  ];
  for (let i = 0; i < 42; i++) {
    const rx = (scatterFloat(seed, 4, i, 1, 0) - 0.5) * 68;
    const rz = (scatterFloat(seed, 4, i, 2, 0) - 0.5) * 68;
    if (Math.hypot(rx - CABIN_POS.x, rz - CABIN_POS.z) < 5.5) continue;
    const bd = riverBankDistance(rx, rz);
    if (bd > 4.2 && scatterFloat(seed, 4, i, 3, 0) > 0.35) continue;
    const ry = sampleTerrainHeight(rx, rz);
    const s = 0.42 + scatterFloat(seed, 4, i, 4, 0) * 0.92;
    rockList.push({
      x: rx,
      y: ry - s * 0.16,
      z: rz,
      sx: s * (0.9 + scatterFloat(seed, 4, i, 5, 0) * 0.4),
      sy: s * (0.65 + scatterFloat(seed, 4, i, 6, 0) * 0.35),
      sz: s * (0.9 + scatterFloat(seed, 4, i, 7, 0) * 0.4),
      ry: scatterFloat(seed, 4, i, 8, 0) * Math.PI * 2,
    });
  }

  const rockMesh = new THREE.InstancedMesh(rockGeo, rockMat, rockList.length);
  for (let i = 0; i < rockList.length; i++) {
    const r = rockList[i];
    dummy.position.set(r.x, r.y, r.z);
    dummy.rotation.set(0, r.ry, 0);
    dummy.scale.set(r.sx, r.sy, r.sz);
    dummy.updateMatrix();
    rockMesh.setMatrixAt(i, dummy.matrix);
  }
  rockMesh.instanceMatrix.needsUpdate = true;
  rockMesh.computeBoundingSphere();
  group.add(rockMesh);

  // ---- 4. Sparse Quiet Twilight Snowflakes Drifting in the Evening Air ----
  const flakeCount = 260;
  const flakeGeo = track(new THREE.BufferGeometry());
  const flakePos = new Float32Array(flakeCount * 3);
  const flakeSeed = new Float32Array(flakeCount);
  const fRng = createRng(991);
  for (let i = 0; i < flakeCount; i++) {
    flakePos[i * 3] = (fRng() - 0.5) * 62;
    flakePos[i * 3 + 1] = fRng() * 20;
    flakePos[i * 3 + 2] = (fRng() - 0.5) * 62;
    flakeSeed[i] = fRng() * Math.PI * 2;
  }
  flakeGeo.setAttribute('position', new THREE.BufferAttribute(flakePos, 3));
  flakeGeo.setAttribute('aSeed', new THREE.BufferAttribute(flakeSeed, 1));
  const flakeMat = track(
    new THREE.ShaderMaterial({
      transparent: true,
      depthWrite: false,
      uniforms: {
        uTime: { value: 0 },
        uColor: { value: new THREE.Color('#f7e8dc') },
      },
      vertexShader: `
        attribute float aSeed;
        uniform float uTime;
        varying float vAlpha;
        void main() {
          vec3 p = position;
          p.y = mod(p.y - uTime * (0.45 + 0.15 * sin(aSeed)), 20.0);
          p.x += sin(uTime * 0.55 + aSeed) * 1.4;
          p.z += cos(uTime * 0.42 + aSeed * 1.3) * 1.1;
          vec4 mv = modelViewMatrix * vec4(p, 1.0);
          gl_PointSize = clamp(28.0 / max(2.0, -mv.z), 1.5, 4.5);
          vAlpha = smoothstep(0.0, 2.5, p.y) * smoothstep(20.0, 16.0, p.y) * 0.55;
          gl_Position = projectionMatrix * mv;
        }
      `,
      fragmentShader: `
        uniform vec3 uColor;
        varying float vAlpha;
        void main() {
          float d = length(gl_PointCoord - vec2(0.5));
          float a = smoothstep(0.5, 0.08, d) * vAlpha;
          if (a < 0.02) discard;
          gl_FragColor = vec4(uColor, a);
        }
      `,
    }),
  );
  const snowPoints = new THREE.Points(flakeGeo, flakeMat);
  group.add(snowPoints);

  return {
    group,
    update: (time: number, overheadFactor: number, cameraPos: THREE.Vector3) => {
      tierMat.uniforms.uTime.value = time;
      tierMat.uniforms.uOverhead.value = overheadFactor;
      tierMat.uniforms.uCameraPos.value.copy(cameraPos);

      grassMat.uniforms.uTime.value = time;
      grassMat.uniforms.uOverhead.value = overheadFactor;
      grassMat.uniforms.uCameraPos.value.copy(cameraPos);

      flowerMat.uniforms.uTime.value = time;
      flowerMat.uniforms.uOverhead.value = overheadFactor;
      flowerMat.uniforms.uCameraPos.value.copy(cameraPos);

      bushMat.uniforms.uTime.value = time;
      bushMat.uniforms.uOverhead.value = overheadFactor;
      bushMat.uniforms.uCameraPos.value.copy(cameraPos);

      rockMat.uniforms.uCameraPos.value.copy(cameraPos);
      flakeMat.uniforms.uTime.value = time;
    },
    dispose: () => {
      disposables.forEach((d) => d.dispose());
    },
  };
}
