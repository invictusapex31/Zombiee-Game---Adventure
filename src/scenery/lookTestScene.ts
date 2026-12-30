import * as THREE from 'three';
import { OrbitControls } from 'three/addons/controls/OrbitControls.js';
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js';
import { SNOW_VALLEY_EVENING } from '../core/palette';
import { createProceduralTextures } from './textures';
import { createSkySystem } from './sky';
import { createTerrainSystem } from './terrain';
import { createWaterSystem } from './water';
import { createCabinSystem } from './cabin';
import { createFoliageSystem } from './foliage';
import { createPainterlyPostProcess } from './postprocess';

export type LookTestViewId = 'hero' | 'cabin' | 'river' | 'above';

export interface CameraPreset {
  id: LookTestViewId;
  label: string;
  position: [number, number, number];
  target: [number, number, number];
  fov: number;
}

export const LOOK_TEST_PRESETS: CameraPreset[] = [
  {
    id: 'hero',
    label: 'Valley',
    position: [-11.8, 3.85, 16.5],
    target: [3.2, 2.55, -9.8],
    fov: 44,
  },
  {
    id: 'cabin',
    label: 'Cabin',
    position: [0.4, 3.25, -0.4],
    target: [8.5, 3.2, -10.8],
    fov: 42,
  },
  {
    id: 'river',
    label: 'River',
    position: [-2.8, 1.35, 13.8],
    target: [2.2, 1.55, -10.5],
    fov: 48,
  },
  {
    id: 'above',
    label: 'Above',
    position: [-22.0, 34.0, 34.0],
    target: [2.0, 0.0, -6.0],
    fov: 46,
  },
];

export interface LookTestController {
  setView: (view: LookTestViewId) => void;
  setPainterly: (enabled: boolean) => void;
  dispose: () => void;
}

function detectSoftwareGl(): boolean {
  const probeCanvas = document.createElement('canvas');
  const gl = probeCanvas.getContext('webgl2');
  if (!gl) return true;
  const ext = gl.getExtension('WEBGL_debug_renderer_info');
  const param = ext ? ext.UNMASKED_RENDERER_WEBGL : gl.RENDERER;
  const gpu = String(gl.getParameter(param));
  gl.getExtension('WEBGL_lose_context')?.loseContext();
  return /SwiftShader|llvmpipe|softpipe|Software|Basic Render/i.test(gpu);
}

export function mountLookTestScene(
  container: HTMLDivElement,
  onContextLost?: () => void,
): LookTestController {
  const palette = SNOW_VALLEY_EVENING;
  const isSoftwareGl = detectSoftwareGl();

  const width = Math.max(1, container.clientWidth);
  const height = Math.max(1, container.clientHeight);
  const pixelRatio = isSoftwareGl ? 1 : Math.min(window.devicePixelRatio || 1, 2);

  const renderer = new THREE.WebGLRenderer({
    antialias: !isSoftwareGl,
    powerPreference: 'high-performance',
  });
  renderer.setSize(width, height);
  renderer.setPixelRatio(pixelRatio);
  renderer.outputColorSpace = THREE.SRGBColorSpace;
  // Post-processing applies filmic tone mapping & sRGB encoding on GPU;
  // on software WebGL we render directly so ACES tone mapping stays active.
  renderer.toneMapping = isSoftwareGl ? THREE.ACESFilmicToneMapping : THREE.NoToneMapping;
  renderer.toneMappingExposure = isSoftwareGl ? 1.08 : 1.0;
  renderer.shadowMap.enabled = !isSoftwareGl;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  container.appendChild(renderer.domElement);

  const scene = new THREE.Scene();
  scene.background = new THREE.Color(palette.mistColor);
  scene.fog = new THREE.FogExp2(palette.mistColor, 0.0052);

  // Subtle PMREM studio environment so iron fittings, icicles, and wood grain catch cool sky light
  const pmrem = new THREE.PMREMGenerator(renderer);
  const envTex = pmrem.fromScene(new RoomEnvironment(), 0.04).texture;
  scene.environment = envTex;
  scene.environmentIntensity = 0.42;
  pmrem.dispose();

  const heroPreset = LOOK_TEST_PRESETS[0];
  const camera = new THREE.PerspectiveCamera(heroPreset.fov, width / height, 0.25, 900);
  camera.position.set(...heroPreset.position);

  const controls = new OrbitControls(camera, renderer.domElement);
  controls.target.set(...heroPreset.target);
  controls.enableDamping = !isSoftwareGl;
  controls.dampingFactor = 0.06;
  controls.maxPolarAngle = Math.PI * 0.49;
  controls.minDistance = 4;
  controls.maxDistance = 88;
  controls.update();

  // Warm / Cool Evening Lighting Rig
  const sunDir = new THREE.Vector3(...palette.sunDirection).normalize();
  const sunLight = new THREE.DirectionalLight(palette.sunColor, palette.sunIntensity);
  sunLight.position.copy(sunDir).multiplyScalar(68);
  sunLight.castShadow = !isSoftwareGl;
  if (!isSoftwareGl) {
    sunLight.shadow.mapSize.set(2048, 2048);
    sunLight.shadow.camera.near = 10;
    sunLight.shadow.camera.far = 160;
    const d = 42;
    sunLight.shadow.camera.left = -d;
    sunLight.shadow.camera.right = d;
    sunLight.shadow.camera.top = d;
    sunLight.shadow.camera.bottom = -d;
    sunLight.shadow.bias = -0.0005;
    sunLight.shadow.normalBias = 0.03;
  }
  scene.add(sunLight);

  const hemiLight = new THREE.HemisphereLight(
    palette.hemiSky,
    palette.hemiGround,
    palette.hemiIntensity,
  );
  scene.add(hemiLight);

  const coolFill = new THREE.DirectionalLight(palette.fillColor, palette.fillIntensity);
  coolFill.position.set(28, 22, 34);
  scene.add(coolFill);

  // Build all procedural assets & scene systems
  const textures = createProceduralTextures(renderer);
  const sky = createSkySystem(palette);
  const terrain = createTerrainSystem(palette, textures);
  const water = createWaterSystem(palette, textures);
  const cabin = createCabinSystem(palette, textures);
  const foliage = createFoliageSystem(palette, textures);

  scene.add(sky.group);
  scene.add(terrain.group);
  scene.add(water.mesh);
  scene.add(cabin.group);
  scene.add(foliage.group);

  const postProcess = isSoftwareGl
    ? null
    : createPainterlyPostProcess(renderer, scene, camera);

  // Pre-warm shaders on GPU
  if (!isSoftwareGl) {
    renderer.compile(scene, camera);
  }

  // Smooth damped camera preset transitions (canceled cleanly if user starts dragging)
  let transitionActive = false;
  const targetPos = new THREE.Vector3(...heroPreset.position);
  const targetLook = new THREE.Vector3(...heroPreset.target);
  let targetFov = heroPreset.fov;

  const onControlStart = () => {
    transitionActive = false;
  };
  controls.addEventListener('start', onControlStart);

  const handleContextLost = (e: Event) => {
    e.preventDefault();
    onContextLost?.();
  };
  renderer.domElement.addEventListener('webglcontextlost', handleContextLost);

  const onResize = () => {
    const nw = Math.max(1, container.clientWidth);
    const nh = Math.max(1, container.clientHeight);
    const pr = isSoftwareGl ? 1 : Math.min(window.devicePixelRatio || 1, 2);
    camera.aspect = nw / nh;
    camera.updateProjectionMatrix();
    renderer.setSize(nw, nh);
    renderer.setPixelRatio(pr);
    postProcess?.setSize(nw, nh, pr);
  };
  window.addEventListener('resize', onResize);

  // Animation loop with software-WebGL afterDraw pacing
  let disposed = false;
  let frameId = 0;
  let elapsed = 0;
  let lastTs = performance.now();
  let overheadFactor = 0;

  function afterDraw(cb: () => void) {
    const gl = renderer.getContext() as WebGL2RenderingContext;
    const sync = gl.fenceSync?.(gl.SYNC_GPU_COMMANDS_COMPLETE, 0);
    gl.flush();
    if (!sync) {
      frameId = window.setTimeout(cb, 80);
      return;
    }
    const poll = () => {
      if (disposed) {
        gl.deleteSync(sync);
        return;
      }
      const state = gl.getSyncParameter(sync, gl.SYNC_STATUS);
      if (state === gl.UNSIGNALED) {
        frameId = window.setTimeout(poll, 6);
      } else {
        gl.deleteSync(sync);
        frameId = window.setTimeout(cb, 80);
      }
    };
    frameId = window.setTimeout(poll, 6);
  }

  function tick() {
    if (disposed) return;
    const now = performance.now();
    const dt = Math.min(0.05, Math.max(0.001, (now - lastTs) / 1000));
    lastTs = now;
    elapsed += dt;

    if (transitionActive) {
      const k = 4.2;
      camera.position.x = THREE.MathUtils.damp(camera.position.x, targetPos.x, k, dt);
      camera.position.y = THREE.MathUtils.damp(camera.position.y, targetPos.y, k, dt);
      camera.position.z = THREE.MathUtils.damp(camera.position.z, targetPos.z, k, dt);
      controls.target.x = THREE.MathUtils.damp(controls.target.x, targetLook.x, k, dt);
      controls.target.y = THREE.MathUtils.damp(controls.target.y, targetLook.y, k, dt);
      controls.target.z = THREE.MathUtils.damp(controls.target.z, targetLook.z, k, dt);
      if (Math.abs(camera.fov - targetFov) > 0.05) {
        camera.fov = THREE.MathUtils.damp(camera.fov, targetFov, k, dt);
        camera.updateProjectionMatrix();
      }
      if (
        camera.position.distanceTo(targetPos) < 0.04 &&
        controls.target.distanceTo(targetLook) < 0.04
      ) {
        transitionActive = false;
      }
    }

    controls.update();

    // Smoothly blend to broader watercolor washes when viewed from high above
    const desiredOverhead = THREE.MathUtils.smoothstep(camera.position.y, 12, 32);
    overheadFactor = THREE.MathUtils.damp(overheadFactor, desiredOverhead, 5.0, dt);

    sky.update(elapsed, camera.position);
    terrain.update(elapsed, overheadFactor, camera.position);
    water.update(elapsed, overheadFactor, camera.position);
    cabin.update(elapsed);
    foliage.update(elapsed, overheadFactor, camera.position);

    if (postProcess) {
      postProcess.render();
    } else {
      renderer.render(scene, camera);
    }

    if (isSoftwareGl) {
      afterDraw(tick);
    } else {
      frameId = requestAnimationFrame(tick);
    }
  }

  tick();

  return {
    setView: (view: LookTestViewId) => {
      const preset = LOOK_TEST_PRESETS.find((p) => p.id === view);
      if (!preset) return;
      targetPos.set(...preset.position);
      targetLook.set(...preset.target);
      targetFov = preset.fov;
      transitionActive = true;
    },
    setPainterly: (enabled: boolean) => {
      postProcess?.setEnabled(enabled);
    },
    dispose: () => {
      disposed = true;
      cancelAnimationFrame(frameId);
      clearTimeout(frameId);
      window.removeEventListener('resize', onResize);
      controls.removeEventListener('start', onControlStart);
      renderer.domElement.removeEventListener('webglcontextlost', handleContextLost);
      controls.dispose();
      postProcess?.dispose();
      sky.dispose();
      terrain.dispose();
      water.dispose();
      cabin.dispose();
      foliage.dispose();
      textures.dispose();
      envTex.dispose();
      renderer.dispose();
      if (renderer.domElement.parentElement === container) {
        container.removeChild(renderer.domElement);
      }
    },
  };
}
