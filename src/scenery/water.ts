import * as THREE from 'three';
import { ValleyPalette } from '../core/palette';
import { ProceduralTextureSet } from './textures';
import { riverCenterX, sampleTerrainHeight, WATER_LEVEL } from './terrain';

export interface WaterSystem {
  mesh: THREE.Mesh;
  update: (time: number, overheadFactor: number, cameraPos: THREE.Vector3) => void;
  dispose: () => void;
}

/**
 * Custom GLSL meltwater river surface at WATER_LEVEL (-0.78 m):
 * - Flowing painterly streaks aligned with the river curve
 * - Pale frothy snow-ice foam hugging the noise-wobbled banks
 * - Deeper glacial teal-slate water in the middle
 * - Fresnel sky reflection blending warm rose sun glitter and dusty teal zenith
 */
export function createWaterSystem(
  palette: ValleyPalette,
  textures: ProceduralTextureSet,
): WaterSystem {
  const segX = 48;
  const segZ = 140;
  const positions: number[] = [];
  const uvs: number[] = [];
  const depths: number[] = [];
  const indices: number[] = [];

  const zMin = -92;
  const zMax = 62;
  const halfSpan = 16;

  for (let iz = 0; iz <= segZ; iz++) {
    const vz = iz / segZ;
    const z = zMin + vz * (zMax - zMin);
    const cx = riverCenterX(z);
    for (let ix = 0; ix <= segX; ix++) {
      const vx = ix / segX;
      const x = cx + (vx - 0.5) * halfSpan * 2;
      const terrainH = sampleTerrainHeight(x, z);
      const depth = Math.max(-0.35, WATER_LEVEL - terrainH);

      positions.push(x, WATER_LEVEL, z);
      uvs.push(vx, vz * 12);
      depths.push(depth);
    }
  }

  for (let iz = 0; iz < segZ; iz++) {
    for (let ix = 0; ix < segX; ix++) {
      const a = iz * (segX + 1) + ix;
      const b = a + 1;
      const c = a + (segX + 1);
      const d = c + 1;
      indices.push(a, c, b);
      indices.push(b, c, d);
    }
  }

  const geo = new THREE.BufferGeometry();
  geo.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
  geo.setAttribute('uv', new THREE.Float32BufferAttribute(uvs, 2));
  geo.setAttribute('aDepth', new THREE.Float32BufferAttribute(depths, 1));
  geo.setIndex(indices);
  geo.computeVertexNormals();

  const sunDir = new THREE.Vector3(...palette.sunDirection).normalize();

  const mat = new THREE.ShaderMaterial({
    transparent: true,
    depthWrite: false,
    uniforms: {
      uTime: { value: 0 },
      uOverhead: { value: 0 },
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
      varying vec2 vFlowUv;
      varying float vDepth;

      void main() {
        vec3 p = position;
        float ripple = sin(p.z * 0.85 + uTime * 1.45 + p.x * 0.45) * 0.018
                     + sin(p.z * 1.7 - uTime * 1.1 - p.x * 0.9) * 0.01;
        p.y += ripple * smoothstep(0.0, 0.35, aDepth);

        vec4 wp = modelMatrix * vec4(p, 1.0);
        vWorldPos = wp.xyz;
        vFlowUv = uv;
        vDepth = aDepth;
        gl_Position = projectionMatrix * viewMatrix * wp;
      }
    `,
    fragmentShader: `
      uniform float uTime;
      uniform float uOverhead;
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
      varying vec2 vFlowUv;
      varying float vDepth;

      void main() {
        // Soft clip above dry snow banks
        float edgeAlpha = smoothstep(-0.02, 0.14, vDepth);
        if (edgeAlpha < 0.01) discard;

        vec3 V = normalize(uCameraPos - vWorldPos);
        vec3 L = normalize(uSunDir);
        float dist = length(vWorldPos - uCameraPos);

        // Two counter-scrolling painterly streak layers moving downstream (+Z)
        vec2 uv1 = vec2(vFlowUv.x * 3.2, vFlowUv.y * 0.55 - uTime * 0.095);
        vec2 uv2 = vec2(vFlowUv.x * 5.8 + 0.37, vFlowUv.y * 0.92 - uTime * 0.145);
        vec3 n1 = texture2D(uBrushTex, uv1).rgb;
        vec3 n2 = texture2D(uBrushTex, uv2).rgb;

        float stream = n1.r * 0.58 + n2.g * 0.42;

        // Subtle perturbed normal for sky reflection & sun glitter path
        vec3 N = normalize(vec3((n1.r - 0.5) * 0.16, 1.0, (n2.g - 0.5) * 0.12));

        // Darker glacial center vs translucent shallow banks
        float depthFactor = smoothstep(0.05, 0.95, vDepth);
        vec3 baseWater = mix(uShallow, uDeep, depthFactor);

        // Flowing painterly light/dark current streaks
        baseWater += (stream - 0.48) * vec3(0.09, 0.13, 0.15) * (0.4 + 0.6 * depthFactor);

        // Fresnel sky reflection blending dusty teal overhead and warm rose evening horizon
        float fresnel = pow(1.0 - max(dot(N, V), 0.0), 2.8);
        vec3 R = reflect(-V, N);
        float warmRefl = pow(clamp(dot(R, L) * 0.5 + 0.5, 0.0, 1.0), 2.0);
        vec3 skyRefl = mix(uSkyCool, uSkyWarm, warmRefl * 0.88 + 0.08);
        vec3 col = mix(baseWater, skyRefl, clamp(fresnel * 0.72 + 0.14, 0.0, 0.82));

        // Soft warm evening sun glint ribbons dancing on the water
        vec3 H = normalize(L + V);
        float spec = pow(max(dot(N, H), 0.0), 34.0) * smoothstep(0.32, 0.82, stream);
        col += uGlint * spec * 0.95 * (1.0 - uOverhead * 0.55);

        // Pale frothy snow-ice foam hugging the shallow curved banks
        float foamBand = smoothstep(0.42, 0.04, vDepth + (n1.g - 0.5) * 0.24);
        float foamBreakup = smoothstep(0.28, 0.74, n2.r * 0.7 + n1.b * 0.3 + foamBand * 0.35);
        float midFoamStreak = smoothstep(0.76, 0.92, stream) * depthFactor * 0.22;
        col = mix(col, uFoam, clamp(foamBand * foamBreakup * 0.86 + midFoamStreak, 0.0, 0.92));

        // Match atmospheric valley mist
        vec3 viewDir = normalize(vWorldPos - uCameraPos);
        float sunSide = pow(clamp(dot(viewDir, L) * 0.5 + 0.5, 0.0, 1.0), 2.2);
        vec3 mistCol = mix(uMistColor, uMistWarm, sunSide * 0.76);
        float fogAmt = clamp((1.0 - exp(-pow(max(dist - 16.0, 0.0) * 0.0108, 1.38))) * (1.0 - uOverhead * 0.48), 0.0, 0.92);
        col = mix(col, mistCol, fogAmt);

        float alpha = mix(0.68, 0.96, depthFactor) * edgeAlpha;
        gl_FragColor = vec4(col, alpha);
        #include <tonemapping_fragment>
        #include <colorspace_fragment>
      }
    `,
  });

  const mesh = new THREE.Mesh(geo, mat);
  mesh.renderOrder = 2;

  return {
    mesh,
    update: (time: number, overheadFactor: number, cameraPos: THREE.Vector3) => {
      mat.uniforms.uTime.value = time;
      mat.uniforms.uOverhead.value = overheadFactor;
      mat.uniforms.uCameraPos.value.copy(cameraPos);
    },
    dispose: () => {
      geo.dispose();
      mat.dispose();
    },
  };
}
