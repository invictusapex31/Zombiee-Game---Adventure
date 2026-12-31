import * as THREE from 'three';
import { EffectComposer } from 'three/addons/postprocessing/EffectComposer.js';
import { RenderPass } from 'three/addons/postprocessing/RenderPass.js';
import { UnrealBloomPass } from 'three/addons/postprocessing/UnrealBloomPass.js';
import { ShaderPass } from 'three/addons/postprocessing/ShaderPass.js';

export interface PainterlyPostProcess {
  composer: EffectComposer;
  setEnabled: (enabled: boolean) => void;
  setPaintClarity: (clarity: number) => void;
  setSize: (w: number, h: number, pixelRatio: number) => void;
  render: () => void;
  dispose: () => void;
}

/**
 * Storybook painterly post-processing pass:
 * 1) Subtle 4-quadrant Kuwahara-style smoothing (gouache brush dabs while preserving silhouettes)
 * 2) Soft warm-glaze diffusion
 * 3) Gentle warm-highlight / cool-shadow split tone (rose-gold lights, cerulean shadows)
 * 4) ACES-inspired soft rolloff, linear -> sRGB encoding, delicate vignette & paper grain
 */
const PainterlyShader = {
  uniforms: {
    tDiffuse: { value: null },
    uResolution: { value: new THREE.Vector2(1280, 720) },
    uStrength: { value: 1.0 },
    uGlaze: { value: 0.16 },
    uExposure: { value: 1.06 },
    uContrast: { value: 1.0 },
  },
  vertexShader: `
    varying vec2 vUv;
    void main() {
      vUv = uv;
      gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0);
    }
  `,
  fragmentShader: `
    uniform sampler2D tDiffuse;
    uniform vec2 uResolution;
    uniform float uStrength;
    uniform float uGlaze;
    uniform float uExposure;
    uniform float uContrast;
    varying vec2 vUv;

    float luma(vec3 c) {
      return dot(c, vec3(0.2126, 0.7152, 0.0722));
    }

    vec3 acesFilm(vec3 x) {
      const float a = 2.51;
      const float b = 0.03;
      const float c = 2.43;
      const float d = 0.59;
      const float e = 0.14;
      return clamp((x * (a * x + b)) / (x * (c * x + d) + e), 0.0, 1.0);
    }

    float hash21(vec2 p) {
      p = fract(p * vec2(123.34, 456.21));
      p += dot(p, p + 45.32);
      return fract(p.x * p.y);
    }

    void main() {
      vec2 texel = 1.0 / uResolution;
      vec3 centerCol = texture2D(tDiffuse, vUv).rgb;

      if (uStrength > 0.01) {
        // Unrolled 9-tap 4-quadrant Kuwahara sharing center & axis samples (44% fewer fetches!)
        vec2 o = texel * 1.9;
        vec3 c  = centerCol;
        vec3 l  = texture2D(tDiffuse, vUv + vec2(-o.x,  0.0)).rgb;
        vec3 r  = texture2D(tDiffuse, vUv + vec2( o.x,  0.0)).rgb;
        vec3 t  = texture2D(tDiffuse, vUv + vec2( 0.0, -o.y)).rgb;
        vec3 b  = texture2D(tDiffuse, vUv + vec2( 0.0,  o.y)).rgb;
        vec3 tl = texture2D(tDiffuse, vUv + vec2(-o.x, -o.y)).rgb;
        vec3 tr = texture2D(tDiffuse, vUv + vec2( o.x, -o.y)).rgb;
        vec3 bl = texture2D(tDiffuse, vUv + vec2(-o.x,  o.y)).rgb;
        vec3 br = texture2D(tDiffuse, vUv + vec2( o.x,  o.y)).rgb;

        vec3 m0 = (tl + t + l + c) * 0.25;
        vec3 m1 = (t + tr + c + r) * 0.25;
        vec3 m2 = (l + c + bl + b) * 0.25;
        vec3 m3 = (c + r + b + br) * 0.25;

        vec3 s0 = (tl*tl + t*t + l*l + c*c) * 0.25 - m0*m0;
        vec3 s1 = (t*t + tr*tr + c*c + r*r) * 0.25 - m1*m1;
        vec3 s2 = (l*l + c*c + bl*bl + b*b) * 0.25 - m2*m2;
        vec3 s3 = (c*c + r*r + b*b + br*br) * 0.25 - m3*m3;

        float v0 = dot(abs(s0), vec3(1.0));
        float v1 = dot(abs(s1), vec3(1.0));
        float v2 = dot(abs(s2), vec3(1.0));
        float v3 = dot(abs(s3), vec3(1.0));

        vec3 painterly = m0;
        float minV = v0;
        if (v1 < minV) { minV = v1; painterly = m1; }
        if (v2 < minV) { minV = v2; painterly = m2; }
        if (v3 < minV) { painterly = m3; }

        // Reuse quadrant average for zero-extra-tap soft watercolor glaze
        vec3 glaze = (m0 + m1 + m2 + m3) * 0.25;
        centerCol = mix(centerCol, painterly, 0.48 * uStrength);
        centerCol = mix(centerCol, glaze, uGlaze * uStrength);
      }

      // Soft ACES filmic rolloff + subtle clarity contrast in overhead painting mode
      vec3 col = acesFilm(centerCol * uExposure);
      col = clamp((col - 0.5) * uContrast + 0.5, 0.0, 1.0);

      // Gentle storybook warm-highlight / cool-shadow split tone
      float lum = luma(col);
      vec3 shadowTint = vec3(0.92, 0.96, 1.07);
      vec3 highTint = vec3(1.05, 1.01, 0.95);
      col *= mix(shadowTint, highTint, smoothstep(0.18, 0.85, lum));

      // Subtle vignette framing the storybook scene
      vec2 vc = vUv - 0.5;
      float vig = smoothstep(0.86, 0.24, length(vc * vec2(1.08, 1.0)));
      col *= mix(0.76, 1.0, vig);

      // Delicate watercolor paper grain
      float grain = (hash21(vUv * uResolution) - 0.5) * 0.016 * uStrength;
      col = clamp(col + grain, 0.0, 1.0);

      // Linear -> sRGB encoding
      col = pow(col, vec3(1.0 / 2.2));
      gl_FragColor = vec4(col, 1.0);
    }
  `,
};

export function createPainterlyPostProcess(
  renderer: THREE.WebGLRenderer,
  scene: THREE.Scene,
  camera: THREE.PerspectiveCamera,
): PainterlyPostProcess {
  const size = new THREE.Vector2();
  renderer.getSize(size);
  const pixelRatio = renderer.getPixelRatio();

  // Half-float render target preserves HDR values from glowing cabin windows & sun disc
  const rt = new THREE.WebGLRenderTarget(
    Math.max(1, Math.floor(size.x * pixelRatio)),
    Math.max(1, Math.floor(size.y * pixelRatio)),
    {
      type: THREE.HalfFloatType,
      samples: 0,
    },
  );

  const composer = new EffectComposer(renderer, rt);
  const renderPass = new RenderPass(scene, camera);
  composer.addPass(renderPass);

  // Quarter-scale bloom cuts GPU fillrate cost massively while staying silky-soft
  const bloomPass = new UnrealBloomPass(
    new THREE.Vector2(Math.max(1, Math.floor(size.x * 0.25)), Math.max(1, Math.floor(size.y * 0.25))),
    0.42, // strength
    0.58, // radius
    0.92, // high threshold so snow stays crisp and matte
  );
  composer.addPass(bloomPass);

  const painterlyPass = new ShaderPass(PainterlyShader);
  painterlyPass.uniforms.uResolution.value.set(
    Math.max(1, size.x * pixelRatio),
    Math.max(1, size.y * pixelRatio),
  );
  painterlyPass.renderToScreen = true;
  composer.addPass(painterlyPass);

  let painterlyEnabled = true;
  let paintClarity = 0;
  const applyPostState = () => {
    bloomPass.enabled = painterlyEnabled;
    bloomPass.strength = THREE.MathUtils.lerp(0.42, 0.18, paintClarity);
    bloomPass.threshold = THREE.MathUtils.lerp(0.92, 1.04, paintClarity);
    painterlyPass.uniforms.uStrength.value = painterlyEnabled
      ? THREE.MathUtils.lerp(1.0, 0.78, paintClarity)
      : 0.0;
    painterlyPass.uniforms.uGlaze.value = THREE.MathUtils.lerp(0.16, 0.08, paintClarity);
    painterlyPass.uniforms.uExposure.value = THREE.MathUtils.lerp(1.06, 0.98, paintClarity);
    painterlyPass.uniforms.uContrast.value = THREE.MathUtils.lerp(1.0, 1.04, paintClarity);
  };

  return {
    composer,
    setEnabled: (enabled: boolean) => {
      painterlyEnabled = enabled;
      applyPostState();
    },
    setPaintClarity: (clarity: number) => {
      paintClarity = Math.max(0, Math.min(1, clarity));
      applyPostState();
    },
    setSize: (w: number, h: number, pr: number) => {
      composer.setSize(w, h);
      bloomPass.resolution.set(Math.max(1, Math.floor(w * 0.25)), Math.max(1, Math.floor(h * 0.25)));
      painterlyPass.uniforms.uResolution.value.set(
        Math.max(1, w * pr),
        Math.max(1, h * pr),
      );
    },
    render: () => {
      composer.render();
    },
    dispose: () => {
      rt.dispose();
      bloomPass.dispose();
      composer.dispose();
    },
  };
}
