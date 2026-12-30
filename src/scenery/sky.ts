import * as THREE from 'three';
import { ValleyPalette } from '../core/palette';
import { fbm2D } from '../core/noise';
import { DayLook } from '../world/dayClock';

export interface SkySystem {
  group: THREE.Group;
  setDayLook: (look: DayLook) => void;
  setPalette: (palette: ValleyPalette) => void;
  update: (time: number, cameraPos: THREE.Vector3) => void;
  dispose: () => void;
}

/**
 * Storybook painted sky dome:
 * - Warm rose and apricot-gold near the low sun azimuth
 * - Dusty teal and slate blue away from the sun
 * - Soft streaked painterly evening clouds
 * - Gentle slanting volumetric light shafts
 * - Three layered rings of far treeline silhouettes + distant frosted mountain peaks
 *   dissolving seamlessly into low valley mist so the world edge is never visible.
 */
export function createSkySystem(palette: ValleyPalette): SkySystem {
  const group = new THREE.Group();
  const disposables: Array<{ dispose: () => void }> = [];
  const ridgeMats: THREE.ShaderMaterial[] = [];

  const sunDir = new THREE.Vector3(...palette.sunDirection).normalize();

  // 1. Custom GLSL Sky Dome
  const skyGeo = new THREE.SphereGeometry(520, 32, 20);
  const skyMat = new THREE.ShaderMaterial({
    side: THREE.BackSide,
    depthWrite: false,
    uniforms: {
      uTime: { value: 0 },
      uSunDir: { value: sunDir.clone() },
      uZenith: { value: new THREE.Color(palette.skyZenith) },
      uMid: { value: new THREE.Color(palette.skyMid) },
      uHorizonCool: { value: new THREE.Color(palette.skyHorizonCool) },
      uHorizonWarm: { value: new THREE.Color(palette.skyHorizonWarm) },
      uSunGlow: { value: new THREE.Color(palette.skySunGlow) },
      uSunCore: { value: new THREE.Color(palette.skySunCore) },
      uCloudShadow: { value: new THREE.Color(palette.cloudShadow) },
      uCloudLit: { value: new THREE.Color(palette.cloudLit) },
      uMistColor: { value: new THREE.Color(palette.mistColor) },
    },
    vertexShader: `
      varying vec3 vWorldDir;
      void main() {
        vWorldDir = normalize(position);
        vec4 mvPos = modelViewMatrix * vec4(position, 1.0);
        gl_Position = projectionMatrix * mvPos;
      }
    `,
    fragmentShader: `
      uniform float uTime;
      uniform vec3 uSunDir;
      uniform vec3 uZenith;
      uniform vec3 uMid;
      uniform vec3 uHorizonCool;
      uniform vec3 uHorizonWarm;
      uniform vec3 uSunGlow;
      uniform vec3 uSunCore;
      uniform vec3 uCloudShadow;
      uniform vec3 uCloudLit;
      uniform vec3 uMistColor;
      varying vec3 vWorldDir;

      float hash21(vec2 p) {
        p = fract(p * vec2(123.34, 456.21));
        p += dot(p, p + 45.32);
        return fract(p.x * p.y);
      }

      float vnoise(vec2 p) {
        vec2 i = floor(p);
        vec2 f = fract(p);
        f = f * f * (3.0 - 2.0 * f);
        float a = hash21(i);
        float b = hash21(i + vec2(1.0, 0.0));
        float c = hash21(i + vec2(0.0, 1.0));
        float d = hash21(i + vec2(1.0, 1.0));
        return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
      }

      float fbm(vec2 p) {
        float sum = 0.0;
        float amp = 0.54;
        mat2 rot = mat2(0.84, 0.54, -0.54, 0.84);
        for (int i = 0; i < 3; i++) {
          sum += vnoise(p) * amp;
          p = rot * p * 2.08 + vec2(1.7, 3.2);
          amp *= 0.48;
        }
        return sum;
      }

      void main() {
        vec3 d = normalize(vWorldDir);
        float elev = clamp(d.y, -0.25, 1.0);
        float sunDot = dot(d, normalize(uSunDir));
        float warmSide = pow(clamp(sunDot * 0.5 + 0.5, 0.0, 1.0), 2.0);
        float horizonBand = exp(-max(elev, 0.0) * 4.4);

        // Cool dusty teal sky blending smoothly into warm rose/gold near the low sun.
        vec3 horizon = mix(uHorizonCool, uHorizonWarm, warmSide * 0.92 + 0.08);
        vec3 col = mix(horizon, uMid, smoothstep(0.02, 0.34, elev));
        col = mix(col, uZenith, smoothstep(0.28, 0.92, elev));

        // Subtle warm alpenglow belt across the whole horizon.
        col = mix(col, uHorizonWarm, horizonBand * warmSide * 0.42);

        // Sun halo & soft painted disc (gentle HDR boost for selective bloom)
        float sunHalo = pow(max(sunDot, 0.0), 7.0) * 0.62;
        float sunTight = pow(max(sunDot, 0.0), 48.0) * 0.85;
        float sunDisc = smoothstep(0.9965, 0.9990, sunDot) * 1.35;
        col += uSunGlow * sunHalo * (0.45 + 0.55 * horizonBand);
        col += uSunCore * (sunTight * 0.55 + sunDisc * 0.9);

        // Soft streaked painterly evening clouds
        if (d.y > 0.015) {
          float planeT = 1.0 / (d.y + 0.14);
          vec2 cuv = d.xz * planeT * 0.48;
          cuv.x *= 0.45; // stretch horizontally into calm wind streaks
          cuv += vec2(uTime * 0.0045, -uTime * 0.0012);

          float cBase = fbm(cuv * 1.35 + vec2(4.2, -1.7));
          float cDetail = vnoise(cuv * 3.1 - vec2(uTime * 0.002, 2.3));
          float cloudDensity = smoothstep(0.46, 0.78, cBase * 0.76 + cDetail * 0.28);
          // Fade clouds gently near horizon mist & directly overhead
          float cloudMask = smoothstep(0.015, 0.16, d.y) * smoothstep(0.96, 0.48, d.y);
          cloudDensity *= cloudMask * 0.78;

          // Lit underside near the sun vs dusty violet-slate shadowed cloud tops
          float litFactor = smoothstep(0.38, 0.72, (cBase - 0.12 * cDetail) + warmSide * 0.35);
          vec3 cCol = mix(uCloudShadow, uCloudLit, litFactor);
          cCol += uSunGlow * pow(max(sunDot, 0.0), 5.0) * 0.35 * (1.0 - cloudDensity * 0.3);
          col = mix(col, cCol, cloudDensity);
        }

        // Below-horizon soft mist fallback so reflections & lower angles are seamless
        float lowerMix = smoothstep(0.04, -0.14, d.y);
        col = mix(col, mix(uMistColor, uHorizonWarm, warmSide * 0.35), lowerMix);

        gl_FragColor = vec4(col, 1.0);
        #include <tonemapping_fragment>
        #include <colorspace_fragment>
      }
    `,
  });
  const skyMesh = new THREE.Mesh(skyGeo, skyMat);
  group.add(skyMesh);
  disposables.push(skyGeo, skyMat);

  // 2. Distant Alpine Mountain Ring (dissolving into warm rose-lavender mist)
  const buildRidgeRing = (
    radius: number,
    baseY: number,
    heightAmp: number,
    segments: number,
    seed: number,
    colorHex: string,
    snowHex: string | null,
    isTreeline: boolean,
    mistMix: number,
  ) => {
    const positions: number[] = [];
    const uvs: number[] = [];
    const indices: number[] = [];

    for (let i = 0; i <= segments; i++) {
      const t = i / segments;
      const angle = t * Math.PI * 2;
      const ca = Math.cos(angle);
      const sa = Math.sin(angle);

      const n1 = fbm2D(ca * 2.8 + seed, sa * 2.8 - seed, 4, seed) * 0.5 + 0.5;
      const n2 = fbm2D(ca * 9.0 - seed, sa * 9.0 + seed * 0.5, 3, seed + 55) * 0.5 + 0.5;
      let ridgeH = baseY + (n1 * 0.72 + n2 * 0.28) * heightAmp;

      // Slightly open sky gap right toward the evening sun so warm rose light spills across the valley!
      const align = ca * sunDir.x + sa * sunDir.z;
      const sunPass = Math.max(0, align);
      ridgeH -= sunPass * sunPass * heightAmp * (isTreeline ? 0.42 : 0.26);

      // Serrated conifer treetop profile in world geometry + extra alpha detail in shader
      if (isTreeline) {
        const spike = Math.abs(Math.sin(angle * segments * 0.45 + n2 * 6.0));
        ridgeH += spike * (heightAmp * 0.14);
      }

      const x = ca * radius;
      const z = sa * radius;

      positions.push(x, baseY - 22, z);
      positions.push(x, ridgeH, z);
      uvs.push(t, 0);
      uvs.push(t, 1);

      if (i < segments) {
        const a = i * 2;
        indices.push(a, a + 1, a + 2);
        indices.push(a + 2, a + 1, a + 3);
      }
    }

    const geo = new THREE.BufferGeometry();
    geo.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
    geo.setAttribute('uv', new THREE.Float32BufferAttribute(uvs, 2));
    geo.setIndex(indices);
    geo.computeVertexNormals();

    const mat = new THREE.ShaderMaterial({
      transparent: true,
      depthWrite: true,
      side: THREE.DoubleSide,
      uniforms: {
        uColor: { value: new THREE.Color(colorHex) },
        uSnow: { value: new THREE.Color(snowHex ?? colorHex) },
        uHasSnow: { value: snowHex ? 1.0 : 0.0 },
        uMist: { value: new THREE.Color(palette.mistColor) },
        uMistWarm: { value: new THREE.Color(palette.mistWarmColor) },
        uMistMix: { value: mistMix },
        uSunDir: { value: sunDir.clone() },
        uIsTreeline: { value: isTreeline ? 1.0 : 0.0 },
      },
      vertexShader: `
        varying vec2 vUv;
        varying vec3 vWorldPos;
        void main() {
          vUv = uv;
          vec4 wp = modelMatrix * vec4(position, 1.0);
          vWorldPos = wp.xyz;
          gl_Position = projectionMatrix * viewMatrix * wp;
        }
      `,
      fragmentShader: `
        uniform vec3 uColor;
        uniform vec3 uSnow;
        uniform float uHasSnow;
        uniform vec3 uMist;
        uniform vec3 uMistWarm;
        uniform float uMistMix;
        uniform vec3 uSunDir;
        uniform float uIsTreeline;
        varying vec2 vUv;
        varying vec3 vWorldPos;

        float hash1(float n) { return fract(sin(n) * 43758.5453); }

        void main() {
          // Painted serrated pine canopy edge for treeline layers
          float alpha = 1.0;
          if (uIsTreeline > 0.5) {
            float tx = vUv.x * 260.0;
            float cell = floor(tx);
            float f = fract(tx);
            float peak = 0.72 + hash1(cell * 17.3) * 0.27;
            float pineShape = peak - abs(f - 0.5) * 0.58;
            float notch = sin(vUv.y * 42.0 + hash1(cell) * 10.0) * 0.06;
            alpha = smoothstep(pineShape + notch + 0.03, pineShape + notch - 0.02, vUv.y);
            if (alpha < 0.08) discard;
          }

          vec3 viewDir = normalize(vWorldPos);
          float warm = pow(clamp(dot(viewDir, normalize(uSunDir)) * 0.5 + 0.5, 0.0, 1.0), 2.4);
          vec3 mistCol = mix(uMist, uMistWarm, warm * 0.82);

          vec3 baseCol = uColor;
          if (uHasSnow > 0.5) {
            float snowCap = smoothstep(0.54, 0.82, vUv.y + sin(vUv.x * 38.0) * 0.07);
            baseCol = mix(baseCol, mix(uSnow, uMistWarm, 0.22 * warm), snowCap * 0.76);
          }

          // Valley-hugging low mist dissolves bases of every treeline layer
          float lowMist = smoothstep(0.62, 0.08, vUv.y);
          vec3 col = mix(baseCol, mistCol, clamp(uMistMix + lowMist * 0.65, 0.0, 0.94));
          // Slight warm rim tint on peaks facing the sun
          col += uMistWarm * warm * smoothstep(0.65, 1.0, vUv.y) * 0.14;

          gl_FragColor = vec4(col, alpha);
          #include <tonemapping_fragment>
          #include <colorspace_fragment>
        }
      `,
    });

    const mesh = new THREE.Mesh(geo, mat);
    group.add(mesh);
    ridgeMats.push(mat);
    disposables.push(geo, mat);
  };

  // Distant alpine peaks behind all three treelines
  buildRidgeRing(320, -2, 68, 96, 17, palette.mountainColor, palette.isSnowy ? palette.mountainSnow : null, false, 0.52);
  // 3 distinct layers of far treeline silhouettes dissolving into low mist
  buildRidgeRing(225, -4, 34, 112, 41, palette.farRidge3, null, true, 0.58);
  buildRidgeRing(168, -4.5, 25, 112, 73, palette.farRidge2, null, true, 0.40);
  buildRidgeRing(118, -5.0, 19, 108, 109, palette.farRidge1, null, true, 0.24);

  // 3. Soft diagonal evening light shafts slanting through valley pines
  const shaftGeo = new THREE.PlaneGeometry(24, 62);
  const shaftMat = new THREE.ShaderMaterial({
    transparent: true,
    depthWrite: false,
    blending: THREE.AdditiveBlending,
    side: THREE.DoubleSide,
    uniforms: {
      uColor: { value: new THREE.Color(palette.shaftColor) },
      uOpacity: { value: palette.shaftOpacity },
      uTime: { value: 0 },
    },
    vertexShader: `
      varying vec2 vUv;
      void main() {
        vUv = uv;
        gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0);
      }
    `,
    fragmentShader: `
      uniform vec3 uColor;
      uniform float uOpacity;
      uniform float uTime;
      varying vec2 vUv;
      void main() {
        float beam = pow(sin(vUv.x * 3.14159265), 2.2);
        float streak = 0.65 + 0.35 * sin(vUv.x * 16.0 + uTime * 0.15);
        float fade = smoothstep(0.0, 0.35, vUv.y) * smoothstep(1.0, 0.28, vUv.y);
        float alpha = beam * fade * streak * uOpacity;
        gl_FragColor = vec4(uColor * alpha, alpha);
      }
    `,
  });
  disposables.push(shaftGeo, shaftMat);

  const shaftSpecs = [
    { pos: [-26, 20, -48], rotY: 0.42, rotZ: -0.48, sx: 1.15, sy: 1.2 },
    { pos: [-14, 18, -36], rotY: 0.36, rotZ: -0.50, sx: 0.9, sy: 1.05 },
    { pos: [-2, 16, -28], rotY: 0.28, rotZ: -0.48, sx: 0.72, sy: 0.92 },
    { pos: [-38, 22, -32], rotY: 0.55, rotZ: -0.46, sx: 1.05, sy: 1.15 },
  ];
  for (const s of shaftSpecs) {
    const m = new THREE.Mesh(shaftGeo, shaftMat);
    m.position.set(s.pos[0], s.pos[1], s.pos[2]);
    m.rotation.set(0, s.rotY, s.rotZ);
    m.scale.set(s.sx, s.sy, 1);
    group.add(m);
  }

  return {
    group,
    setDayLook: (look: DayLook) => {
      skyMat.uniforms.uZenith.value.setRGB(look.skyZenith[0], look.skyZenith[1], look.skyZenith[2]);
      skyMat.uniforms.uMid.value.setRGB(look.skyMid[0], look.skyMid[1], look.skyMid[2]);
      skyMat.uniforms.uHorizonCool.value.setRGB(look.skyHorizonCool[0], look.skyHorizonCool[1], look.skyHorizonCool[2]);
      skyMat.uniforms.uHorizonWarm.value.setRGB(look.skyHorizonWarm[0], look.skyHorizonWarm[1], look.skyHorizonWarm[2]);
      skyMat.uniforms.uSunGlow.value.setRGB(look.sunGlow[0], look.sunGlow[1], look.sunGlow[2]);
      skyMat.uniforms.uSunCore.value.setRGB(look.sunCore[0], look.sunCore[1], look.sunCore[2]);
      skyMat.uniforms.uCloudShadow.value.setRGB(look.cloudShadow[0], look.cloudShadow[1], look.cloudShadow[2]);
      skyMat.uniforms.uCloudLit.value.setRGB(look.cloudLit[0], look.cloudLit[1], look.cloudLit[2]);
      skyMat.uniforms.uMistColor.value.setRGB(look.mistCool[0], look.mistCool[1], look.mistCool[2]);
      shaftMat.uniforms.uOpacity.value = look.shaftOpacity;
      for (let i = 0; i < ridgeMats.length; i++) {
        ridgeMats[i].uniforms.uMist.value.setRGB(look.mistCool[0], look.mistCool[1], look.mistCool[2]);
        ridgeMats[i].uniforms.uMistWarm.value.setRGB(look.mistWarm[0], look.mistWarm[1], look.mistWarm[2]);
      }
    },
    setPalette: (p: ValleyPalette) => {
      skyMat.uniforms.uZenith.value.set(p.skyZenith);
      skyMat.uniforms.uMid.value.set(p.skyMid);
      skyMat.uniforms.uHorizonCool.value.set(p.skyHorizonCool);
      skyMat.uniforms.uHorizonWarm.value.set(p.skyHorizonWarm);
      skyMat.uniforms.uSunGlow.value.set(p.skySunGlow);
      skyMat.uniforms.uSunCore.value.set(p.skySunCore);
      skyMat.uniforms.uCloudShadow.value.set(p.cloudShadow);
      skyMat.uniforms.uCloudLit.value.set(p.cloudLit);
      skyMat.uniforms.uMistColor.value.set(p.mistColor);
      shaftMat.uniforms.uColor.value.set(p.shaftColor);
      shaftMat.uniforms.uOpacity.value = p.shaftOpacity;
      if (ridgeMats.length >= 4) {
        ridgeMats[0].uniforms.uColor.value.set(p.mountainColor);
        ridgeMats[0].uniforms.uSnow.value.set(p.mountainSnow);
        ridgeMats[0].uniforms.uHasSnow.value = p.isSnowy ? 1.0 : 0.0;
        ridgeMats[1].uniforms.uColor.value.set(p.farRidge3);
        ridgeMats[2].uniforms.uColor.value.set(p.farRidge2);
        ridgeMats[3].uniforms.uColor.value.set(p.farRidge1);
      }
    },
    update: (time: number, cameraPos: THREE.Vector3) => {
      skyMat.uniforms.uTime.value = time;
      shaftMat.uniforms.uTime.value = time;
      // Sky dome stays centered on camera horizontally so it never clips
      skyMesh.position.set(cameraPos.x, 0, cameraPos.z);
    },
    dispose: () => {
      disposables.forEach((d) => d.dispose());
    },
  };
}
