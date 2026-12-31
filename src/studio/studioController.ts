import * as THREE from 'three';
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js';
import { CombatAudio } from '../combat/combatAudio';
import {
  GUN_CONFIG,
  PLAYER_COLLIDER_RADIUS,
  PLAYER_COMBAT_CONFIG,
  WEAPONS,
  WeaponId,
  getDangerStage,
} from '../combat/combatConfig';
import { CombatHudState } from '../combat/CombatHUD';
import { GunViewModel } from '../combat/gunViewModel';
import { ZombieDirector } from '../combat/zombieDirector';
import { clamp, smoothstep } from '../core/noise';
import { EnvironmentId, VALLEY_PALETTES, ValleyPalette } from '../core/palette';
import { ChunkedWorld } from '../land/chunkedWorld';
import { createPainterlyPostProcess } from '../scenery/postprocess';
import { createSkySystem } from '../scenery/sky';
import { createProceduralTextures } from '../scenery/textures';
import { BrushSynth, SoundSurface } from '../sound/brushSynth';
import { SnowTrailSystem } from '../explore/snowTrail';
import { WeatherSystem } from '../explore/weatherSystem';
import { StoryChapter, StoryChapterId, ValleyStory } from '../story/valleyStory';
import { StrokeSession } from '../world/brushes';
import {
  DEFAULT_BRUSH_RADIUS,
  DEFAULT_SEED,
  HALF_WORLD,
  MAX_BRUSH_RADIUS,
  MIN_BRUSH_RADIUS,
  WALK_RADIUS,
  WATER_LEVEL,
} from '../world/constants';
import { Herd } from '../wildlife/herd';
import { WildlifeView } from '../wildlife/wildlifeView';
import {
  DayLook,
  GAME_HOURS_PER_REAL_SECOND,
  createDayLook,
  formatHour,
  nextPresetHour,
  partOfDayLabel,
  sampleDayLook,
  wrapHour,
} from '../world/dayClock';
import {
  clearWorldStorage,
  loadWorldFromStorage,
  saveWorldToStorage,
} from '../world/save';
import { BrushId, WorldRect } from '../world/types';
import { UndoHistory } from '../world/undo';
import { WorldData, createStarterValley } from '../world/worldData';
import { BrushRing } from './brushRing';

export type StudioMode = 'paint' | 'explore';

export interface StudioSnapshot {
  mode: StudioMode;
  brush: BrushId;
  radius: number;
  paintFog: number; // 0..100% painting mode fog slider (default 20)
  canUndo: boolean;
  canRedo: boolean;
  muted: boolean;
  volume: number;
  painterly: boolean;
  flying: boolean;
  seated: boolean;
  savedLabel: string;
  interactPrompt: string | null;
  timeLabel: string;
  environment: EnvironmentId;
  hasSavedValley: boolean;
  unlockedChapterIds: StoryChapterId[];
  recentChapter: StoryChapter | null;
  sleepOverlay: { active: boolean; eyelid: number; label: string };
  combat: CombatHudState;
}

export interface StudioController {
  setBrush: (brush: BrushId) => void;
  setRadius: (radius: number) => void;
  setPaintFog: (fogPct: number) => void;
  undo: () => void;
  redo: () => void;
  toggleMode: (atBrush?: boolean) => void;
  enterFromTitle: (targetMode: StudioMode) => void;
  setEnvironment: (env: EnvironmentId) => void;
  setInputPaused: (paused: boolean) => void;
  toggleMute: () => void;
  adjustVolume: (delta: number) => void;
  setPainterly: (enabled: boolean) => void;
  resetValley: (starter: boolean) => void;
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

const ENV_STORAGE_KEY = 'snowvalley.env.v1';

function loadSavedEnvironment(): EnvironmentId {
  try {
    const raw = localStorage.getItem(ENV_STORAGE_KEY);
    if (raw === 'meadow' || raw === 'snow') return raw;
  } catch {
    // ignore storage errors
  }
  return 'snow';
}

export function mountStudio(
  container: HTMLDivElement,
  onStateChange: (state: StudioSnapshot) => void,
  onContextLost?: () => void,
): StudioController {
  let environment: EnvironmentId = loadSavedEnvironment();
  let palette: ValleyPalette = VALLEY_PALETTES[environment];
  const isSoftwareGl = detectSoftwareGl();

  const loaded = loadWorldFromStorage();
  const hasSavedValley = Boolean(loaded);
  let world: WorldData = loaded?.world ?? createStarterValley(DEFAULT_SEED);
  const undoHistory = new UndoHistory();
  const synth = new BrushSynth();
  const story = new ValleyStory();
  let recentChapter: StoryChapter | null = null;
  let chapterToastTimer = 0;
  let inputPaused = false;

  // Painting camera state (orbit around targetXZ)
  const paintCam = {
    targetX: loaded?.camera?.targetX ?? 1.5,
    targetZ: loaded?.camera?.targetZ ?? -3.5,
    yaw: loaded?.camera?.yaw ?? -0.58,
    pitch: loaded?.camera?.pitch ?? 0.62,
    distance: loaded?.camera?.distance ?? 56,
  };
  const paintCamGoal = { ...paintCam };

  // Exploring player state (remembers last spot across paint/explore switches!)
  const initX = loaded?.playerSpot?.x ?? -9.5;
  const initZ = loaded?.playerSpot?.z ?? 12.5;
  const player = {
    x: initX,
    y: loaded?.playerSpot?.y ?? Math.max(WATER_LEVEL + 0.2, world.sampleHeight(initX, initZ)),
    z: initZ,
    vy: 0,
    yaw: loaded?.playerSpot?.yaw ?? -0.45,
    pitch: loaded?.playerSpot?.pitch ?? 0.04,
    grounded: true,
    flying: false,
  };

  let mode: StudioMode = 'paint';
  let brush: BrushId = 'hills';
  let radius = DEFAULT_BRUSH_RADIUS;
  let paintFog = 0.35; // gentle natural 35% fog in painting mode
  let paintBlend = 1.0; // smooth 1 (paint clarity) <-> 0 (explore dawn atmosphere)
  let lastShadowD = 44;
  let painterly = true;
  let savedLabel = loaded ? 'Restored' : 'Saved';
  let interactPrompt: string | null = null;
  let currentInteract: {
    cabinId: number;
    kind: 'door' | 'lamp' | 'fire' | 'chair' | 'bed';
    prompt: string;
  } | null = null;
  let seated = false;
  const standReturn = { x: initX, y: player.y, z: initZ, yaw: player.yaw, pitch: player.pitch };
  const sleepSeq = {
    active: false,
    cabinId: -1,
    t: 0,
    duration: 4.8,
    eyelid: 0,
    label: '',
    fromPos: new THREE.Vector3(),
    fromQuat: new THREE.Quaternion(),
    pillowPos: new THREE.Vector3(),
    pillowQuat: new THREE.Quaternion(),
    standPos: new THREE.Vector3(),
    standQuat: new THREE.Quaternion(),
    headRoll: 0,
    dawnTriggered: false,
  };
  let stepAccum = 0;
  let footSide: -1 | 1 = 1;
  let wasGrounded = true;
  let preImpactVy = 0;
  let lastMoveDirX = 0;
  let lastMoveDirZ = -1;
  let gameHour = 17.0;
  let clockPaused = false;
  let tHolding = false;
  let tHoldTimer = 0;
  let tHoldTriggered = false;
  const dayGlide = { active: false, from: 17.0, span: 0, t: 0, duration: 4.0 };
  const dayLook: DayLook = createDayLook();
  const formatTimeLabel = () =>
    `${partOfDayLabel(gameHour)} · ${formatHour(gameHour)}${clockPaused ? ' · Paused' : ''}`;
  let timeLabel = formatTimeLabel();
  let ambSampleTimer = 0;
  let cachedForestDensity = 0;
  let cachedRiverProximity = 0;

  // Combat state (active only in Explore mode; completely separate from painting)
  let gunEquipped = true;
  let aiming = false;
  let weaponIndex = 0;
  let activeWeapon = WEAPONS[weaponIndex];
  const allWeaponIds: WeaponId[] = WEAPONS.map((w) => w.id);
  const weaponAmmo: Record<WeaponId, { mag: number; reserve: number }> = {
    rifle: { mag: WEAPONS[0].magazineSize, reserve: WEAPONS[0].startingReserve },
    shotgun: { mag: WEAPONS[1].magazineSize, reserve: WEAPONS[1].startingReserve },
    carbine: { mag: WEAPONS[2].magazineSize, reserve: WEAPONS[2].startingReserve },
  };
  let fireHeld = false;
  let fireBufferTimer = 0;
  let fireCooldown = 0;
  let reloading = false;
  let reloadTimer = 0;
  let reloadDuration = activeWeapon.reloadSeconds;
  let switchBlockTimer = 0;
  let shoveCooldown = 0;
  const maxStamina = 100;
  let stamina = maxStamina;
  let staminaDelay = 0;
  let exhausted = false;
  const maxMedkits = 3;
  let medkits = 1;
  let lanternOn = false;
  let shelterAmmoTimer = 0;
  let health = PLAYER_COMBAT_CONFIG.maxHealth;
  let hurtInvuln = 0;
  let hitFlash = 0;
  let hitMarker = 0;
  let timeSinceHurt = 99;
  let respawning = false;
  let respawnTimer = 0;
  let inSafeShelter = false;
  let wasInsideCabin = false;
  let lastCombatEmit = 0;
  const checkpoint = {
    x: initX,
    y: player.y,
    z: initZ,
    yaw: player.yaw,
    pitch: player.pitch,
  };
  const saveCheckpoint = (x = player.x, y = player.y, z = player.z) => {
    checkpoint.x = x;
    checkpoint.y = y;
    checkpoint.z = z;
    checkpoint.yaw = player.yaw;
    checkpoint.pitch = player.pitch;
  };

  // Smooth glide transition between Painting (~1.4s) & Exploring (~2.0s)
  const glide = {
    active: false,
    t: 0,
    duration: 2.0,
    targetMode: 'paint' as StudioMode,
    fromPos: new THREE.Vector3(),
    fromQuat: new THREE.Quaternion(),
    toPos: new THREE.Vector3(),
    toQuat: new THREE.Quaternion(),
  };

  // Renderer & Scene
  const width = Math.max(1, container.clientWidth);
  const height = Math.max(1, container.clientHeight);
  let maxPixelRatio = isSoftwareGl ? 1 : Math.min(window.devicePixelRatio || 1, 1.25);
  const pixelRatio = maxPixelRatio;

  const renderer = new THREE.WebGLRenderer({
    antialias: !isSoftwareGl,
    powerPreference: 'high-performance',
  });
  renderer.setSize(width, height);
  renderer.setPixelRatio(pixelRatio);
  renderer.outputColorSpace = THREE.SRGBColorSpace;
  renderer.toneMapping = isSoftwareGl ? THREE.ACESFilmicToneMapping : THREE.NoToneMapping;
  renderer.toneMappingExposure = isSoftwareGl ? 1.08 : 1.0;
  renderer.shadowMap.enabled = !isSoftwareGl;
  renderer.shadowMap.type = THREE.PCFShadowMap;
  renderer.shadowMap.autoUpdate = false;
  renderer.shadowMap.needsUpdate = !isSoftwareGl;
  container.appendChild(renderer.domElement);

  const scene = new THREE.Scene();
  scene.background = new THREE.Color(palette.mistColor);
  scene.fog = new THREE.FogExp2(palette.mistColor, 0.0046);

  const pmrem = new THREE.PMREMGenerator(renderer);
  const envTex = pmrem.fromScene(new RoomEnvironment(), 0.04).texture;
  scene.environment = envTex;
  scene.environmentIntensity = 0.42;
  pmrem.dispose();

  const camera = new THREE.PerspectiveCamera(GUN_CONFIG.hipFov, width / height, 0.12, 1100);
  scene.add(camera);

  // Evening lighting rig
  const sunDir = new THREE.Vector3(...palette.sunDirection).normalize();
  const sunLight = new THREE.DirectionalLight(palette.sunColor, palette.sunIntensity);
  sunLight.position.copy(sunDir).multiplyScalar(92);
  sunLight.castShadow = !isSoftwareGl;
  if (!isSoftwareGl) {
    sunLight.shadow.mapSize.set(1024, 1024);
    sunLight.shadow.camera.near = 12;
    sunLight.shadow.camera.far = 210;
    const d = 44;
    sunLight.shadow.camera.left = -d;
    sunLight.shadow.camera.right = d;
    sunLight.shadow.camera.top = d;
    sunLight.shadow.camera.bottom = -d;
    sunLight.shadow.bias = -0.0007;
    sunLight.shadow.normalBias = 0.035;
  }
  scene.add(sunLight);
  scene.add(sunLight.target);

  const hemiLight = new THREE.HemisphereLight(
    palette.hemiSky,
    palette.hemiGround,
    palette.hemiIntensity,
  );
  scene.add(hemiLight);
  const coolFill = new THREE.DirectionalLight(palette.fillColor, palette.fillIntensity);
  coolFill.position.set(42, 32, 48);
  scene.add(coolFill);

  const textures = createProceduralTextures(renderer);
  const sky = createSkySystem(palette);
  const chunkedWorld = new ChunkedWorld(world, palette, textures);
  const brushRing = new BrushRing();
  const snowTrail = new SnowTrailSystem(palette, textures.smokePuff);
  const herd = new Herd(world, DEFAULT_SEED + 77);
  herd.hour = gameHour;
  const wildlife = new WildlifeView(world, herd, textures.softGlow);
  snowTrail.setViewportHeight(height);
  chunkedWorld.setSnowTrail(snowTrail.texture, player.x, player.z, snowTrail.size, false);

  const applyDayLook = (hour: number) => {
    sampleDayLook(hour, dayLook, environment);
    sky.setDayLook(dayLook);
    chunkedWorld.setDayLook(dayLook);
    sunLight.color.setRGB(dayLook.sunColor[0], dayLook.sunColor[1], dayLook.sunColor[2]);
    // Balance ambient/fill gently so cabins & trees read crisply without crushed black shadows
    sunLight.intensity = dayLook.sunIntensity * THREE.MathUtils.lerp(1.0, 1.08, paintBlend);
    hemiLight.intensity = dayLook.hemiIntensity * THREE.MathUtils.lerp(1.0, 0.80, paintBlend);
    coolFill.intensity = palette.fillIntensity * THREE.MathUtils.lerp(1.0, 0.78, paintBlend);
    scene.environmentIntensity = THREE.MathUtils.lerp(0.42, 0.34, paintBlend);
    (scene.fog as THREE.FogExp2).color.setRGB(
      dayLook.mistCool[0],
      dayLook.mistCool[1],
      dayLook.mistCool[2],
    );
    (scene.background as THREE.Color).setRGB(
      dayLook.mistCool[0],
      dayLook.mistCool[1],
      dayLook.mistCool[2],
    );
    herd.hour = hour;
  };
  applyDayLook(gameHour);

  const combatAudio = new CombatAudio(() => synth.getEffectsTarget());
  const gunView = new GunViewModel(textures.softGlow, renderer.capabilities.getMaxAnisotropy());
  camera.add(gunView.group);
  gunView.attachSparksTo(scene);
  const weather = new WeatherSystem(palette.isSnowy, textures.softGlow);
  const zombieDirector = new ZombieDirector(world);
  const shotRaycaster = new THREE.Raycaster();
  const shotOrigin = new THREE.Vector3();
  const shotDir = new THREE.Vector3();
  const camFwd = new THREE.Vector3();
  const shotNdc = new THREE.Vector2(0, 0);

  // Camera-mounted warm brass lantern spotlight for night, fog & snowstorm exploring
  const lanternSpot = new THREE.SpotLight('#ffd28c', 0, 42, Math.PI * 0.25, 0.55, 1.4);
  lanternSpot.position.set(0.18, -0.06, -0.1);
  lanternSpot.target.position.set(0, -0.1, -6);
  const lanternFill = new THREE.PointLight('#ffbd70', 0, 9, 2);
  lanternFill.position.set(0.22, -0.08, -0.35);
  camera.add(lanternSpot, lanternSpot.target, lanternFill);

  scene.add(sky.group);
  scene.add(chunkedWorld.group);
  scene.add(wildlife.group);
  scene.add(weather.group);
  scene.add(zombieDirector.group);
  scene.add(brushRing.mesh);
  scene.add(snowTrail.puffsMesh);

  const postProcess = isSoftwareGl
    ? null
    : createPainterlyPostProcess(renderer, scene, camera);

  if (!isSoftwareGl) renderer.compile(scene, camera);

  // Emit state updates to React HUD
  const emitState = () => {
    onStateChange({
      mode,
      brush,
      radius,
      paintFog: Math.round(paintFog * 100),
      canUndo: undoHistory.canUndo,
      canRedo: undoHistory.canRedo,
      muted: synth.isMuted,
      volume: synth.currentVolume,
      painterly,
      flying: player.flying,
      seated,
      savedLabel,
      interactPrompt,
      timeLabel,
      environment,
      hasSavedValley,
      unlockedChapterIds: story.getUnlockedIds(),
      recentChapter,
      sleepOverlay: {
        active: sleepSeq.active,
        eyelid: sleepSeq.eyelid,
        label: sleepSeq.label,
      },
      combat: (() => {
        const boss = zombieDirector.getActiveBoss();
        const ammo = weaponAmmo[activeWeapon.id];
        return {
          equipped: gunEquipped,
          weaponId: activeWeapon.id,
          weaponName: activeWeapon.name,
          unlockedWeaponIds: allWeaponIds,
          aiming,
          reloading,
          ammoInMag: ammo.mag,
          magSize: activeWeapon.magazineSize,
          reserveAmmo: ammo.reserve,
          health,
          maxHealth: PLAYER_COMBAT_CONFIG.maxHealth,
          stamina,
          maxStamina,
          medkits,
          maxMedkits,
          lanternOn,
          weatherLabel: weather.label,
          hitFlash,
          hitMarker,
          aliveZombies: zombieDirector.aliveCount,
          kills: zombieDirector.kills,
          stageLabel: getDangerStage(story.getDiscoveredCount()).label,
          bossName: boss?.name ?? null,
          bossHealth: boss?.health ?? 0,
          bossMaxHealth: boss?.maxHealth ?? 0,
          respawning,
          inSafeShelter,
        };
      })(),
    });
  };
  const setEnvironment = (nextEnv: EnvironmentId) => {
    if (nextEnv === environment) return;
    environment = nextEnv;
    palette = VALLEY_PALETTES[environment];
    try {
      localStorage.setItem(ENV_STORAGE_KEY, environment);
    } catch {
      // ignore storage errors
    }
    sky.setPalette(palette);
    chunkedWorld.setPalette(palette);
    weather.setEnvironment(palette.isSnowy);
    hemiLight.color.set(palette.hemiSky);
    hemiLight.groundColor.set(palette.hemiGround);
    coolFill.color.set(palette.fillColor);
    coolFill.intensity = palette.fillIntensity;
    if (!palette.isSnowy) {
      snowTrail.clear();
    }
    applyDayLook(gameHour);
    if (!isSoftwareGl) renderer.shadowMap.needsUpdate = true;
    emitState();
  };
  const unlockChapter = (id: StoryChapterId) => {
    const unlocked = story.unlock(id);
    if (!unlocked) return;
    recentChapter = unlocked;
    window.clearTimeout(chapterToastTimer);
    chapterToastTimer = window.setTimeout(() => {
      recentChapter = null;
      emitState();
    }, 5800);
    synth.playDiscoveryBell();
    if (mode === 'explore' && !player.flying) saveCheckpoint();
    emitState();
  };
  const startReload = () => {
    const ammo = weaponAmmo[activeWeapon.id];
    if (!gunEquipped || reloading || switchBlockTimer > 0 || ammo.mag >= activeWeapon.magazineSize || ammo.reserve <= 0) {
      return;
    }
    reloading = true;
    reloadDuration = activeWeapon.reloadSeconds;
    reloadTimer = reloadDuration;
    combatAudio.playReloadStart(activeWeapon.id);
    emitState();
  };
  const switchWeapon = (step = 1) => {
    if (mode !== 'explore' || seated || respawning || glide.active || inputPaused) return;
    if (!gunEquipped) {
      gunEquipped = true;
    } else {
      weaponIndex = (weaponIndex + step + WEAPONS.length) % WEAPONS.length;
      activeWeapon = WEAPONS[weaponIndex];
    }
    reloading = false;
    reloadTimer = 0;
    fireBufferTimer = 0;
    fireCooldown = Math.max(fireCooldown, 0.08);
    switchBlockTimer = activeWeapon.switchSeconds;
    gunView.setWeapon(activeWeapon.id);
    combatAudio.playWeaponSwitch();
    emitState();
  };
  const triggerShove = () => {
    if (mode !== 'explore' || seated || respawning || glide.active || inputPaused) return;
    if (shoveCooldown > 0 || stamina < 16) return;
    stamina = Math.max(0, stamina - 18);
    staminaDelay = 0.75;
    shoveCooldown = 0.56;
    gunView.triggerShove();
    camera.getWorldDirection(camFwd);
    const hits = zombieDirector.shoveZombies(
      player.x,
      player.z,
      camFwd.x,
      camFwd.z,
      (pos, y, r) => chunkedWorld.resolveWorldCollisions(pos, y, r, true),
    );
    combatAudio.playShove(hits > 0);
    if (hits > 0) {
      hitMarker = 0.72;
      player.pitch = clamp(player.pitch + 0.018, -1.35, 1.35);
    }
    emitState();
  };
  const useMedkit = () => {
    if (mode !== 'explore' || respawning || medkits <= 0 || health >= PLAYER_COMBAT_CONFIG.maxHealth) return;
    medkits--;
    health = Math.min(PLAYER_COMBAT_CONFIG.maxHealth, health + 45);
    hitFlash = 0;
    combatAudio.playHeal();
    emitState();
  };
  const toggleLantern = () => {
    lanternOn = !lanternOn;
    lanternSpot.intensity = lanternOn ? 18.5 : 0;
    lanternFill.intensity = lanternOn ? 2.4 : 0;
    combatAudio.playLanternToggle(lanternOn);
    emitState();
  };
  const tryFireShot = () => {
    if (mode !== 'explore' || !gunEquipped || seated || respawning || glide.active || inputPaused) {
      return;
    }
    if (reloading || fireCooldown > 0 || switchBlockTimer > 0) return;
    const ammo = weaponAmmo[activeWeapon.id];
    if (ammo.mag <= 0) {
      combatAudio.playEmptyClick();
      fireCooldown = 0.22;
      fireBufferTimer = 0;
      startReload();
      return;
    }
    ammo.mag--;
    fireBufferTimer = 0;
    fireCooldown = 1 / activeWeapon.fireRatePerSec;
    gunView.triggerShot(activeWeapon.id);
    combatAudio.playShot(activeWeapon.id);

    // Recoil scaled smoothly down while aiming down sights
    const spread = aiming ? activeWeapon.adsSpreadRad : activeWeapon.hipSpreadRad;
    player.pitch = clamp(
      player.pitch + (aiming ? activeWeapon.recoilPitchAds : activeWeapon.recoilPitchHip),
      -1.35,
      1.35,
    );
    player.yaw += (Math.random() - 0.5) * activeWeapon.recoilYawRand * (aiming ? 0.42 : 1.0);

    // Notify nearby zombies of the gunshot echo
    zombieDirector.notifyGunshot(player.x, player.z, activeWeapon.gunshotHearingRadius);

    // Multi-pellet raycast (1 ray for rifle/carbine, spread pattern for shotgun)
    let anyZombieHit = false;
    let anyHeadshot = false;
    const pellets = Math.max(1, activeWeapon.pellets);
    for (let p = 0; p < pellets; p++) {
      shotNdc.set(
        (Math.random() - 0.5) * spread * 2,
        (Math.random() - 0.5) * spread * 2,
      );
      shotRaycaster.setFromCamera(shotNdc, camera);
      shotOrigin.copy(shotRaycaster.ray.origin);
      shotDir.copy(shotRaycaster.ray.direction);

      // Block shots on solid cabin walls, chimney, or closed door
      const wallDist = chunkedWorld.raycastCabinWall(
        shotOrigin.x,
        shotOrigin.y,
        shotOrigin.z,
        shotDir.x,
        shotDir.y,
        shotDir.z,
        activeWeapon.range,
      );
      const effectiveRange = wallDist !== null ? wallDist : activeWeapon.range;

      const zHit = zombieDirector.raycastShot(
        shotOrigin,
        shotDir,
        effectiveRange,
        activeWeapon.damage,
        activeWeapon.headshotMultiplier,
        activeWeapon.knockbackBase,
      );
      if (zHit) {
        anyZombieHit = true;
        if (zHit.headshot) anyHeadshot = true;
        gunView.spawnImpactSparks(zHit.point, zHit.normal, true);
        if (zHit.killed) {
          // Clean ammo & occasional medkit scavenge directly on kill (zero floating ground boxes)
          const mult = zHit.kind === 'boss' ? 3 : zHit.kind === 'tank' ? 2 : 1;
          for (const w of WEAPONS) {
            const gain = Math.max(2, Math.round(w.pickupAmount * 0.45 * mult));
            weaponAmmo[w.id].reserve = Math.min(w.maxReserve, weaponAmmo[w.id].reserve + gain);
          }
          if (medkits < maxMedkits && (zHit.kind === 'boss' || zHit.kind === 'tank' || Math.random() < 0.25)) {
            medkits = Math.min(maxMedkits, medkits + 1);
          }
          combatAudio.playPickup();
        }
      } else if (wallDist !== null) {
        if (p < 3) {
          const hitPt = shotOrigin.clone().addScaledVector(shotDir, wallDist);
          gunView.spawnImpactSparks(hitPt, shotDir.clone().negate(), false);
        }
      } else if (p < 3) {
        shotRaycaster.far = effectiveRange;
        const tHits = shotRaycaster.intersectObjects(chunkedWorld.terrainMeshes, false);
        if (tHits.length > 0) {
          const hit = tHits[0];
          const norm = hit.face
            ? hit.face.normal.clone().normalize()
            : shotDir.clone().negate();
          gunView.spawnImpactSparks(hit.point, norm, false);
        }
      }
    }
    if (anyZombieHit) {
      hitMarker = anyHeadshot ? 1.0 : 0.78;
      combatAudio.playZombieHit(anyHeadshot);
    }
    if (ammo.mag === 0 && ammo.reserve > 0) startReload();
    emitState();
  };
  emitState();

  // Debounced localStorage autosave
  let saveTimer = 0;
  const scheduleSave = () => {
    savedLabel = 'Saving…';
    emitState();
    window.clearTimeout(saveTimer);
    saveTimer = window.setTimeout(() => {
      const ok = saveWorldToStorage(world, {
        camera: { ...paintCamGoal },
        playerSpot: { x: player.x, y: player.y, z: player.z, yaw: player.yaw, pitch: player.pitch },
      });
      savedLabel = ok ? 'Saved' : 'Local only';
      emitState();
    }, 650);
  };

  // Compute painting camera transform from spherical orbit coordinates (zero per-frame allocs)
  const _tmpLook = new THREE.Vector3();
  const _tmpMat = new THREE.Matrix4();
  const _exploreEuler = new THREE.Euler(0, 0, 0, 'YXZ');
  const computePaintPose = (state: typeof paintCam, outPos: THREE.Vector3, outQuat: THREE.Quaternion) => {
    const ty = Math.max(WATER_LEVEL, world.sampleHeight(state.targetX, state.targetZ));
    const cp = Math.cos(state.pitch);
    const sp = Math.sin(state.pitch);
    const sy = Math.sin(state.yaw);
    const cy = Math.cos(state.yaw);
    outPos.set(
      state.targetX + sy * cp * state.distance,
      ty + sp * state.distance,
      state.targetZ + cy * cp * state.distance,
    );
    _tmpLook.set(state.targetX, ty, state.targetZ);
    _tmpMat.lookAt(outPos, _tmpLook, THREE.Object3D.DEFAULT_UP);
    outQuat.setFromRotationMatrix(_tmpMat);
  };

  const computeExplorePose = (outPos: THREE.Vector3, outQuat: THREE.Quaternion) => {
    outPos.set(player.x, player.y + 1.65, player.z);
    _exploreEuler.set(player.pitch, player.yaw, 0, 'YXZ');
    outQuat.setFromEuler(_exploreEuler);
  };

  // Start smoothly at painting camera overview
  computePaintPose(paintCam, camera.position, camera.quaternion);

  // Pointer & keyboard interaction state
  const ndc = new THREE.Vector2();
  const _rayOrigin = new THREE.Vector3();
  const _rayDir = new THREE.Vector3();
  const _hitOut = { x: 0, z: 0 };
  const keys = new Set<string>();
  let pointerHoverWorld: { x: number; z: number } | null = null;
  let activeStroke: StrokeSession | null = null;
  let activeButton = -1;
  let lastPtrX = 0;
  let lastPtrY = 0;
  let isDraggingExplore = false;

  // Coalesce dirty chunk rebuilds to at most once per animation frame
  let pendingDirtyRect: WorldRect | null = null;
  let pendingCabinsSync = false;
  const markDirty = (rect: WorldRect, cabinsChanged: boolean) => {
    if (!pendingDirtyRect) {
      pendingDirtyRect = { ...rect };
    } else {
      pendingDirtyRect.minX = Math.min(pendingDirtyRect.minX, rect.minX);
      pendingDirtyRect.minZ = Math.min(pendingDirtyRect.minZ, rect.minZ);
      pendingDirtyRect.maxX = Math.max(pendingDirtyRect.maxX, rect.maxX);
      pendingDirtyRect.maxZ = Math.max(pendingDirtyRect.maxZ, rect.maxZ);
    }
    if (cabinsChanged) pendingCabinsSync = true;
  };
  const flushDirty = () => {
    if (!pendingDirtyRect && !pendingCabinsSync) return;
    if (pendingDirtyRect) {
      chunkedWorld.rebuildDirtyRect(pendingDirtyRect);
      pendingDirtyRect = null;
    }
    if (pendingCabinsSync) {
      chunkedWorld.syncCabins();
      pendingCabinsSync = false;
    }
    if (!isSoftwareGl) renderer.shadowMap.needsUpdate = true;
  };

  // Throttle brush ring GPU uploads when pointer barely moves
  let lastRingX = NaN;
  let lastRingZ = NaN;
  let lastRingRadius = -1;
  let lastRingBrush: BrushId | '' = '';
  const updateBrushRingThrottled = (x: number, z: number, force = false) => {
    if (
      !force &&
      Math.hypot(x - lastRingX, z - lastRingZ) < 0.12 &&
      radius === lastRingRadius &&
      brush === lastRingBrush
    ) {
      return;
    }
    lastRingX = x;
    lastRingZ = z;
    lastRingRadius = radius;
    lastRingBrush = brush;
    brushRing.update(world, x, z, radius, brush);
  };

  const updatePointerNdc = (e: PointerEvent | WheelEvent) => {
    const rect = renderer.domElement.getBoundingClientRect();
    ndc.x = ((e.clientX - rect.left) / rect.width) * 2 - 1;
    ndc.y = -((e.clientY - rect.top) / rect.height) * 2 + 1;
  };

  /**
   * Fast heightfield raymarch against WorldData (zero triangle scanning, zero allocations).
   * Refines crossing bracket with 5 binary-search steps.
   */
  const raycastTerrain = (): { x: number; z: number } | null => {
    _rayOrigin.copy(camera.position);
    _rayDir.set(ndc.x, ndc.y, 0.5).unproject(camera).sub(_rayOrigin).normalize();

    const maxTerrainY = 105;
    let t = 0.5;
    if (_rayOrigin.y > maxTerrainY) {
      if (_rayDir.y >= -1e-4) return null;
      t = (maxTerrainY - _rayOrigin.y) / _rayDir.y;
    }

    const maxT = 460;
    let prevT = t;
    let prevDiff = 1;

    while (t < maxT) {
      const rx = _rayOrigin.x + _rayDir.x * t;
      const ry = _rayOrigin.y + _rayDir.y * t;
      const rz = _rayOrigin.z + _rayDir.z * t;

      if (Math.abs(rx) <= HALF_WORLD && Math.abs(rz) <= HALF_WORLD) {
        const h = world.sampleHeight(rx, rz);
        const diff = ry - h;
        if (diff <= 0) {
          let lo = prevT;
          let hi = t;
          if (prevDiff <= 0) {
            _hitOut.x = rx;
            _hitOut.z = rz;
            return _hitOut;
          }
          for (let i = 0; i < 5; i++) {
            const mid = (lo + hi) * 0.5;
            const mx = _rayOrigin.x + _rayDir.x * mid;
            const my = _rayOrigin.y + _rayDir.y * mid;
            const mz = _rayOrigin.z + _rayDir.z * mid;
            if (my - world.sampleHeight(mx, mz) <= 0) hi = mid;
            else lo = mid;
          }
          const finalT = (lo + hi) * 0.5;
          _hitOut.x = _rayOrigin.x + _rayDir.x * finalT;
          _hitOut.z = _rayOrigin.z + _rayDir.z * finalT;
          return _hitOut;
        }
        prevT = t;
        prevDiff = diff;
        t += clamp(diff * 0.4, 1.2, 4.5);
      } else {
        // Outside world bounds: step quickly if heading toward world, else stop if moving away
        if (
          (rx < -HALF_WORLD && _rayDir.x <= 0) ||
          (rx > HALF_WORLD && _rayDir.x >= 0) ||
          (rz < -HALF_WORLD && _rayDir.z <= 0) ||
          (rz > HALF_WORLD && _rayDir.z >= 0)
        ) {
          return null;
        }
        prevT = t;
        t += 4.5;
      }
    }
    return null;
  };

  const finishStroke = () => {
    if (!activeStroke) return;
    const delta = activeStroke.commit();
    activeStroke = null;
    if (delta) {
      undoHistory.push(delta);
      scheduleSave();
      emitState();
    }
  };

  const applyStrokeAt = (x: number, z: number) => {
    if (!activeStroke) return;
    const dirty = activeStroke.applyDrag(x, z);
    if (dirty) {
      markDirty(dirty, brush === 'cabin' || brush === 'erase');
      synth.playBrushNote(brush);
    }
  };

  const startGlide = (targetMode: StudioMode, atBrush = false) => {
    if (mode === targetMode && !glide.active) return;
    if (targetMode === 'explore' && atBrush && pointerHoverWorld) {
      player.x = clamp(pointerHoverWorld.x, -WALK_RADIUS, WALK_RADIUS);
      player.z = clamp(pointerHoverWorld.z, -WALK_RADIUS, WALK_RADIUS);
      player.y = Math.max(WATER_LEVEL + 0.15, world.sampleHeight(player.x, player.z));
      player.vy = 0;
      player.grounded = true;
      player.flying = false;
    } else if (targetMode === 'explore') {
      player.y = Math.max(player.y, Math.max(WATER_LEVEL + 0.15, world.sampleHeight(player.x, player.z)));
    }
    finishStroke();
    brushRing.setVisible(false);

    glide.active = true;
    glide.t = 0;
    glide.duration = targetMode === 'explore' ? 2.0 : 1.4;
    glide.targetMode = targetMode;
    glide.fromPos.copy(camera.position);
    glide.fromQuat.copy(camera.quaternion);
    if (targetMode === 'explore') {
      computeExplorePose(glide.toPos, glide.toQuat);
    } else {
      computePaintPose(paintCamGoal, glide.toPos, glide.toQuat);
      if (document.pointerLockElement === renderer.domElement) {
        document.exitPointerLock?.();
      }
    }
    if (targetMode === 'paint' && seated) {
      seated = false;
      player.x = standReturn.x;
      player.y = standReturn.y;
      player.z = standReturn.z;
      player.yaw = standReturn.yaw;
      player.pitch = standReturn.pitch;
    }
    mode = targetMode;
    if (targetMode === 'explore') {
      unlockChapter('first-light');
    }
    emitState();
  };

  const standUp = () => {
    if (!seated) return;
    seated = false;
    player.x = standReturn.x;
    player.y = standReturn.y;
    player.z = standReturn.z;
    player.yaw = standReturn.yaw;
    player.pitch = standReturn.pitch;
    player.vy = 0;
    player.grounded = true;
    interactPrompt = null;
    emitState();
  };

  const startDayGlide = (targetHour: number, duration = 4.0) => {
    dayGlide.active = true;
    dayGlide.from = gameHour;
    dayGlide.span = wrapHour(targetHour - gameHour);
    dayGlide.t = 0;
    dayGlide.duration = duration;
  };

  const onPointerDown = (e: PointerEvent) => {
    synth.unlock();
    if (inputPaused || glide.active) return;
    updatePointerNdc(e);
    lastPtrX = e.clientX;
    lastPtrY = e.clientY;
    activeButton = e.button;

    if (mode === 'explore') {
      if (e.button === 2) {
        aiming = true;
        emitState();
        return;
      }
      isDraggingExplore = true;
      const wasLocked = document.pointerLockElement === renderer.domElement;
      if (e.button === 0 && renderer.domElement.requestPointerLock && !wasLocked) {
        try {
          renderer.domElement.requestPointerLock();
        } catch {
          // ignore if blocked inside iframe; click-drag look remains active!
        }
      }
      if (e.button === 0 && gunEquipped) {
        fireHeld = true;
        fireBufferTimer = 0.16;
        tryFireShot();
      }
      return;
    }

    if (e.button === 0) {
      const hit = raycastTerrain();
      if (hit) {
        if (pointerHoverWorld) {
          pointerHoverWorld.x = hit.x;
          pointerHoverWorld.z = hit.z;
        } else {
          pointerHoverWorld = { x: hit.x, z: hit.z };
        }
        activeStroke = new StrokeSession(world, brush, radius);
        applyStrokeAt(hit.x, hit.z);
      }
    }
  };

  const onPointerMove = (e: PointerEvent) => {
    if (mode === 'explore' && !glide.active) {
      if (document.pointerLockElement === renderer.domElement) {
        player.yaw -= e.movementX * 0.0024;
        player.pitch = clamp(player.pitch - e.movementY * 0.0022, -1.35, 1.35);
        gunView.addLookSway(e.movementX, e.movementY);
      } else if (isDraggingExplore) {
        const dx = e.clientX - lastPtrX;
        const dy = e.clientY - lastPtrY;
        player.yaw -= dx * 0.0042;
        player.pitch = clamp(player.pitch - dy * 0.0038, -1.35, 1.35);
        gunView.addLookSway(dx * 0.9, dy * 0.9);
      }
      lastPtrX = e.clientX;
      lastPtrY = e.clientY;
      return;
    }

    updatePointerNdc(e);
    const dx = e.clientX - lastPtrX;
    const dy = e.clientY - lastPtrY;
    lastPtrX = e.clientX;
    lastPtrY = e.clientY;

    if (activeButton === 2) {
      // Right-drag turns camera smoothly
      paintCamGoal.yaw -= dx * 0.006;
      paintCamGoal.pitch = clamp(paintCamGoal.pitch + dy * 0.0055, 0.24, 1.38);
      return;
    }
    if (activeButton === 1) {
      // Middle-drag slides screen-relative across valley
      const speed = paintCamGoal.distance * 0.0018;
      const rightX = Math.cos(paintCamGoal.yaw);
      const rightZ = -Math.sin(paintCamGoal.yaw);
      const fwdX = -Math.sin(paintCamGoal.yaw);
      const fwdZ = -Math.cos(paintCamGoal.yaw);
      paintCamGoal.targetX = clamp(
        paintCamGoal.targetX - rightX * dx * speed + fwdX * dy * speed,
        -HALF_WORLD + 12,
        HALF_WORLD - 12,
      );
      paintCamGoal.targetZ = clamp(
        paintCamGoal.targetZ - rightZ * dx * speed + fwdZ * dy * speed,
        -HALF_WORLD + 12,
        HALF_WORLD - 12,
      );
      return;
    }

    const hit = raycastTerrain();
    if (hit) {
      pointerHoverWorld = { x: hit.x, z: hit.z };
      brushRing.setVisible(mode === 'paint' && !glide.active);
      updateBrushRingThrottled(hit.x, hit.z);
      if (activeButton === 0 && activeStroke) {
        applyStrokeAt(hit.x, hit.z);
      }
    } else {
      brushRing.setVisible(false);
    }
  };

  const onPointerUp = (e: PointerEvent) => {
    if (e.button === 0) {
      fireHeld = false;
    }
    if (e.button === 2 && aiming) {
      aiming = false;
      emitState();
    }
    activeButton = -1;
    isDraggingExplore = false;
    finishStroke();
  };

  const onPointerLeave = () => {
    brushRing.setVisible(false);
    fireHeld = false;
    activeButton = -1;
    isDraggingExplore = false;
    finishStroke();
  };

  const onWheel = (e: WheelEvent) => {
    if (mode !== 'paint') return;
    e.preventDefault();
    const factor = Math.exp(e.deltaY * 0.0011);
    paintCamGoal.distance = clamp(paintCamGoal.distance * factor, 12, 155);
  };

  const onContextMenu = (e: MouseEvent) => e.preventDefault();

  const undo = () => {
    const res = undoHistory.undo(world);
    if (!res) return;
    markDirty(res.rect, res.cabinsChanged);
    scheduleSave();
    emitState();
  };

  const redo = () => {
    const res = undoHistory.redo(world);
    if (!res) return;
    markDirty(res.rect, res.cabinsChanged);
    scheduleSave();
    emitState();
  };

  const onKeyDown = (e: KeyboardEvent) => {
    const code = e.code;
    if (inputPaused && e.key !== 'm' && e.key !== 'M' && e.key !== '-' && e.key !== '=' && e.key !== '+') {
      return;
    }
    keys.add(code);

    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'z') {
      e.preventDefault();
      if (e.shiftKey) redo();
      else undo();
      return;
    }
    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'y') {
      e.preventDefault();
      redo();
      return;
    }

    if (e.key === 'm' || e.key === 'M') {
      synth.toggleMute();
      emitState();
      return;
    }
    if (e.key === '-') {
      synth.adjustVolume(-0.1);
      emitState();
      return;
    }
    if (e.key === '=' || e.key === '+') {
      synth.adjustVolume(0.1);
      emitState();
      return;
    }
    if ((e.key === 't' || e.key === 'T') && !e.repeat) {
      tHolding = true;
      tHoldTimer = 0;
      tHoldTriggered = false;
      return;
    }
    synth.unlock();

    if (mode === 'paint') {
      if (e.key === '1') { brush = 'hills'; emitState(); }
      else if (e.key === '2') { brush = 'water'; emitState(); }
      else if (e.key === '3') { brush = 'forest'; emitState(); }
      else if (e.key === '4') { brush = 'meadow'; emitState(); }
      else if (e.key === '5') { brush = 'rocks'; emitState(); }
      else if (e.key === '6') { brush = 'cabin'; emitState(); }
      else if (e.key === 'e' || e.key === 'E') { brush = 'erase'; emitState(); }
      else if (e.key === '[') { radius = clamp(radius - 2, MIN_BRUSH_RADIUS, MAX_BRUSH_RADIUS); emitState(); }
      else if (e.key === ']') { radius = clamp(radius + 2, MIN_BRUSH_RADIUS, MAX_BRUSH_RADIUS); emitState(); }
      else if (code === 'Space') {
        e.preventDefault();
        startGlide('explore', e.shiftKey);
      }
      if (pointerHoverWorld) {
        updateBrushRingThrottled(pointerHoverWorld.x, pointerHoverWorld.z);
      }
    } else {
      if (code === 'Tab') {
        e.preventDefault();
        interactPrompt = null;
        currentInteract = null;
        aiming = false;
        startGlide('paint');
      } else if (code === 'KeyE' && !e.repeat) {
        if (seated) {
          standUp();
        } else if (currentInteract) {
          const cue = chunkedWorld.triggerCabinInteract(currentInteract.cabinId, currentInteract.kind);
          if (cue === 'door-open') {
            synth.playDoorOpen();
            unlockChapter('threshold');
          } else if (cue === 'door-close') {
            synth.playDoorClose();
          } else if (cue === 'lamp') {
            synth.playSwitchClick();
          } else if (cue === 'fire') {
            synth.playFireStoke();
            unlockChapter('hearth');
          } else if (cue === 'chair') {
            const seat = chunkedWorld.getCabinSeatPose(currentInteract.cabinId);
            if (seat) {
              standReturn.x = player.x;
              standReturn.y = player.y;
              standReturn.z = player.z;
              standReturn.yaw = player.yaw;
              standReturn.pitch = player.pitch;
              seated = true;
              player.flying = false;
              player.vy = 0;
              player.grounded = true;
              player.x = seat.x;
              player.y = seat.y - 1.65;
              player.z = seat.z;
              player.yaw = seat.yaw;
              player.pitch = seat.pitch;
              interactPrompt = 'Stand up';
              synth.playSwitchClick();
              unlockChapter('fireside-chair');
              emitState();
            }
          } else if (cue === 'bed') {
            const bedCabinId = currentInteract.cabinId;
            const bedPose = chunkedWorld.getCabinBedPose(bedCabinId);
            synth.playSwitchClick();
            aiming = false;
            interactPrompt = null;
            currentInteract = null;
            if (bedPose) {
              sleepSeq.active = true;
              sleepSeq.cabinId = bedCabinId;
              sleepSeq.t = 0;
              sleepSeq.eyelid = 0;
              sleepSeq.label = 'Resting until morning…';
              sleepSeq.dawnTriggered = false;
              sleepSeq.fromPos.copy(camera.position);
              sleepSeq.fromQuat.copy(camera.quaternion);
              sleepSeq.pillowPos.set(bedPose.pillowX, bedPose.pillowY, bedPose.pillowZ);
              const eul = new THREE.Euler(bedPose.pitch, bedPose.yaw, 0.14, 'YXZ');
              sleepSeq.pillowQuat.setFromEuler(eul);
              const groundStand = Math.max(
                WATER_LEVEL + 0.05,
                world.sampleHeight(bedPose.standX, bedPose.standZ),
              );
              const cf = chunkedWorld.getCabinFloorHeight(bedPose.standX, bedPose.standZ, player.y);
              const sy = (cf ? Math.max(groundStand, cf.y) : groundStand) + 1.65;
              sleepSeq.standPos.set(bedPose.standX, sy, bedPose.standZ);
              sleepSeq.standQuat.setFromEuler(new THREE.Euler(-0.04, bedPose.yaw, 0, 'YXZ'));
              player.x = bedPose.standX;
              player.y = sy - 1.65;
              player.z = bedPose.standZ;
              player.yaw = bedPose.yaw;
              player.pitch = -0.04;
              player.flying = false;
              player.vy = 0;
              chunkedWorld.setCabinSleeping(sleepSeq.cabinId, true);
              saveCheckpoint(bedPose.standX, sy - 1.65, bedPose.standZ);
              health = PLAYER_COMBAT_CONFIG.maxHealth;
              emitState();
            } else {
              startDayGlide(7.0, 2.6);
              saveCheckpoint();
              health = PLAYER_COMBAT_CONFIG.maxHealth;
              unlockChapter('morning-frost');
            }
          }
        }
      } else if (code === 'KeyG' && !e.repeat) {
        gunEquipped = !gunEquipped;
        if (!gunEquipped) {
          aiming = false;
          fireHeld = false;
          fireBufferTimer = 0;
        }
        synth.playSwitchClick();
        emitState();
      } else if (code === 'KeyQ' && !e.repeat) {
        switchWeapon(1);
      } else if (code === 'KeyV' && !e.repeat) {
        triggerShove();
      } else if (code === 'KeyB' && !e.repeat) {
        useMedkit();
      } else if (code === 'KeyL' && !e.repeat) {
        toggleLantern();
      } else if (code === 'KeyR' && !e.repeat) {
        startReload();
      } else if (code === 'KeyF') {
        if (seated) standUp();
        player.flying = !player.flying;
        player.vy = 0;
        emitState();
      } else if (code === 'Space' && !e.repeat) {
        e.preventDefault();
        if (seated) {
          standUp();
          return;
        }
        if (player.flying) {
          // rising handled continuously in tick
        } else if (player.grounded) {
          player.vy = e.shiftKey ? 13.0 : 4.6;
          player.grounded = false;
        } else {
          // Space again in air toggles flying!
          player.flying = true;
          player.vy = 0;
          emitState();
        }
      }
    }
  };

  const onKeyUp = (e: KeyboardEvent) => {
    keys.delete(e.code);
    if (e.key === 't' || e.key === 'T') {
      if (tHolding && !tHoldTriggered) {
        startDayGlide(nextPresetHour(gameHour), 4.0);
      }
      tHolding = false;
    }
  };

  const onResize = () => {
    const nw = Math.max(1, container.clientWidth);
    const nh = Math.max(1, container.clientHeight);
    const pr = isSoftwareGl ? 1 : Math.min(window.devicePixelRatio || 1, maxPixelRatio);
    camera.aspect = nw / nh;
    camera.updateProjectionMatrix();
    renderer.setSize(nw, nh);
    renderer.setPixelRatio(pr);
    postProcess?.setSize(nw, nh, pr);
    snowTrail.setViewportHeight(nh);
  };

  const onLoss = (e: Event) => {
    e.preventDefault();
    onContextLost?.();
  };

  const dom = renderer.domElement;
  dom.addEventListener('pointerdown', onPointerDown);
  window.addEventListener('pointermove', onPointerMove);
  window.addEventListener('pointerup', onPointerUp);
  dom.addEventListener('pointerleave', onPointerLeave);
  dom.addEventListener('wheel', onWheel, { passive: false });
  dom.addEventListener('contextmenu', onContextMenu);
  dom.addEventListener('webglcontextlost', onLoss);
  const onBlur = () => {
    keys.clear();
    fireHeld = false;
    fireBufferTimer = 0;
    aiming = false;
    activeButton = -1;
    isDraggingExplore = false;
  };

  window.addEventListener('keydown', onKeyDown);
  window.addEventListener('keyup', onKeyUp);
  window.addEventListener('resize', onResize);
  window.addEventListener('blur', onBlur);

  // Animation loop with software-WebGL afterDraw pacing
  let disposed = false;
  let frameId = 0;
  let elapsed = 0;
  let lastTs = performance.now();
  let overheadFactor = 1;
  let lastShadowX = NaN;
  let lastShadowZ = NaN;
  let avgFrameMs = 16;
  let slowFrameStreak = 0;
  let didStepDownPr = false;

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
      if (state === gl.UNSIGNALED) frameId = window.setTimeout(poll, 6);
      else {
        gl.deleteSync(sync);
        frameId = window.setTimeout(cb, 80);
      }
    };
    frameId = window.setTimeout(poll, 6);
  }

  function tick() {
    if (disposed) return;
    const now = performance.now();
    const rawDtSec = Math.max(0.001, (now - lastTs) / 1000);
    const dt = Math.min(0.05, rawDtSec);
    lastTs = now;
    elapsed += dt;

    // One-time adaptive pixel-ratio safeguard if sustained slow frames occur on integrated GPUs
    if (!isSoftwareGl && !didStepDownPr && maxPixelRatio > 1 && rawDtSec < 0.2) {
      avgFrameMs = avgFrameMs * 0.88 + rawDtSec * 1000 * 0.12;
      if (avgFrameMs > 42) {
        slowFrameStreak++;
        if (slowFrameStreak > 15) {
          didStepDownPr = true;
          maxPixelRatio = 1;
          const nw = Math.max(1, container.clientWidth);
          const nh = Math.max(1, container.clientHeight);
          renderer.setPixelRatio(1);
          postProcess?.setSize(nw, nh, 1);
        }
      } else {
        slowFrameStreak = 0;
      }
    }

    if (glide.active) {
      glide.t += dt / glide.duration;
      const e = smoothstep(0, 1, Math.min(1, glide.t));
      camera.position.lerpVectors(glide.fromPos, glide.toPos, e);
      camera.quaternion.slerpQuaternions(glide.fromQuat, glide.toQuat, e);
      if (glide.t >= 1) glide.active = false;
    } else if (sleepSeq.active) {
      sleepSeq.t += dt / sleepSeq.duration;
      const u = Math.min(1, sleepSeq.t);
      const breathe = Math.sin(elapsed * 1.45) * 0.032;

      if (u < 0.24) {
        // Phase 1: Ease gently down onto the pillow looking up at the warm cabin rafters
        const p = smoothstep(0, 0.24, u);
        camera.position.lerpVectors(sleepSeq.fromPos, sleepSeq.pillowPos, p);
        camera.quaternion.slerpQuaternions(sleepSeq.fromQuat, sleepSeq.pillowQuat, p);
        sleepSeq.eyelid = smoothstep(0.08, 0.24, u) * 0.96;
        sleepSeq.label = 'Resting until morning…';
      } else if (u < 0.58) {
        // Phase 2: Eyes softly closed while night glides seamlessly to dawn (07:00)
        if (!sleepSeq.dawnTriggered) {
          sleepSeq.dawnTriggered = true;
          startDayGlide(7.0, 1.55);
        }
        camera.position.copy(sleepSeq.pillowPos);
        camera.position.y += breathe;
        camera.quaternion.copy(sleepSeq.pillowQuat);
        sleepSeq.eyelid = 1.0;
        sleepSeq.label = u > 0.44 ? 'Dawn · 07:00' : 'Resting until morning…';
      } else if (u < 0.8) {
        // Phase 3: Gentle morning blink opening to rose-gold sunlight across the timber ceiling
        const wp = (u - 0.58) / 0.22;
        const flutter = Math.sin(wp * Math.PI * 1.5) * 0.16 * (1 - wp);
        sleepSeq.eyelid = clamp((1 - smoothstep(0, 1, wp)) + flutter, 0, 1);
        camera.position.copy(sleepSeq.pillowPos);
        camera.position.y += breathe * (1 - wp);
        camera.quaternion.copy(sleepSeq.pillowQuat);
        sleepSeq.label = 'Morning';
      } else {
        // Phase 4: Sit and rise cleanly beside the bed
        const rp = smoothstep(0.8, 1.0, u);
        camera.position.lerpVectors(sleepSeq.pillowPos, sleepSeq.standPos, rp);
        camera.quaternion.slerpQuaternions(sleepSeq.pillowQuat, sleepSeq.standQuat, rp);
        sleepSeq.eyelid = 0;
        sleepSeq.label = '';
      }

      if (sleepSeq.t >= 1) {
        sleepSeq.active = false;
        sleepSeq.eyelid = 0;
        sleepSeq.label = '';
        chunkedWorld.setCabinSleeping(sleepSeq.cabinId, false);
        unlockChapter('morning-frost');
        emitState();
      } else {
        emitState();
      }
    } else if (mode === 'paint') {
      // WASD slides painting camera smoothly across the valley
      let moveRight = 0;
      let moveFwd = 0;
      if (keys.has('KeyA') || keys.has('ArrowLeft')) moveRight -= 1;
      if (keys.has('KeyD') || keys.has('ArrowRight')) moveRight += 1;
      if (keys.has('KeyW') || keys.has('ArrowUp')) moveFwd += 1;
      if (keys.has('KeyS') || keys.has('ArrowDown')) moveFwd -= 1;
      if (moveRight !== 0 || moveFwd !== 0) {
        const speed = (paintCamGoal.distance * 0.72 + 8) * dt;
        const rx = Math.cos(paintCamGoal.yaw);
        const rz = -Math.sin(paintCamGoal.yaw);
        const fx = -Math.sin(paintCamGoal.yaw);
        const fz = -Math.cos(paintCamGoal.yaw);
        const len = Math.hypot(moveRight, moveFwd);
        paintCamGoal.targetX = clamp(
          paintCamGoal.targetX + ((rx * moveRight + fx * moveFwd) / len) * speed,
          -HALF_WORLD + 12,
          HALF_WORLD - 12,
        );
        paintCamGoal.targetZ = clamp(
          paintCamGoal.targetZ + ((rz * moveRight + fz * moveFwd) / len) * speed,
          -HALF_WORLD + 12,
          HALF_WORLD - 12,
        );
      }

      // Holding mouse still while painting hills gently fills up to MAX_HILLS_STROKE_DELTA
      if (activeButton === 0 && activeStroke && pointerHoverWorld && brush === 'hills') {
        applyStrokeAt(pointerHoverWorld.x, pointerHoverWorld.z);
      }

      const k = 7.5;
      paintCam.targetX = THREE.MathUtils.damp(paintCam.targetX, paintCamGoal.targetX, k, dt);
      paintCam.targetZ = THREE.MathUtils.damp(paintCam.targetZ, paintCamGoal.targetZ, k, dt);
      paintCam.yaw = THREE.MathUtils.damp(paintCam.yaw, paintCamGoal.yaw, k, dt);
      paintCam.pitch = THREE.MathUtils.damp(paintCam.pitch, paintCamGoal.pitch, k, dt);
      paintCam.distance = THREE.MathUtils.damp(paintCam.distance, paintCamGoal.distance, k, dt);
      computePaintPose(paintCam, camera.position, camera.quaternion);
    } else if (seated) {
      // Any movement input stands up cleanly; mouse drag still looks around the hearth
      if (
        keys.has('KeyA') || keys.has('ArrowLeft') ||
        keys.has('KeyD') || keys.has('ArrowRight') ||
        keys.has('KeyW') || keys.has('ArrowUp') ||
        keys.has('KeyS') || keys.has('ArrowDown')
      ) {
        standUp();
      }
      computeExplorePose(camera.position, camera.quaternion);
    } else {
      // Exploring physics: walk 2.8, run 5.5, fly 5 / 11, gravity 13 m/s^2, soft rim slowdown
      let mr = 0;
      let mf = 0;
      if (keys.has('KeyA') || keys.has('ArrowLeft')) mr -= 1;
      if (keys.has('KeyD') || keys.has('ArrowRight')) mr += 1;
      if (keys.has('KeyW') || keys.has('ArrowUp')) mf += 1;
      if (keys.has('KeyS') || keys.has('ArrowDown')) mf -= 1;

      const wantsSprint = keys.has('ShiftLeft') || keys.has('ShiftRight');
      const movingInput = mr !== 0 || mf !== 0;
      const canSprint = !player.flying && movingInput && wantsSprint && !exhausted && stamina > 0.5;
      if (canSprint) {
        stamina = Math.max(0, stamina - 25 * dt);
        staminaDelay = 0.75;
        if (stamina <= 0.5) exhausted = true;
      } else {
        if (staminaDelay > 0) staminaDelay = Math.max(0, staminaDelay - dt);
        else {
          stamina = Math.min(maxStamina, stamina + 20 * dt);
          if (exhausted && stamina >= 20) exhausted = false;
        }
      }
      const shift = canSprint;
      let speed = player.flying ? (wantsSprint ? 11.0 : 5.0) : shift ? 5.5 : 2.8;

      // Soft slowdown approaching 165 m walking radius (no hard wall!)
      const rDist = Math.hypot(player.x, player.z);
      if (rDist > WALK_RADIUS - 18) {
        speed *= clamp(1 - (rDist - (WALK_RADIUS - 18)) / 26, 0.08, 1);
      }

      let movedDist = 0;
      if (mr !== 0 || mf !== 0) {
        const len = Math.hypot(mr, mf);
        const rx = Math.cos(player.yaw);
        const rz = -Math.sin(player.yaw);
        const fx = -Math.sin(player.yaw);
        const fz = -Math.cos(player.yaw);
        const dirX = (rx * mr + fx * mf) / len;
        const dirZ = (rz * mr + fz * mf) / len;
        lastMoveDirX = dirX;
        lastMoveDirZ = dirZ;
        const prevX = player.x;
        const prevZ = player.z;
        player.x += dirX * speed * dt;
        player.z += dirZ * speed * dt;
        // Resolve smooth sliding collisions against pine trunks, boulders, cabin walls, swinging door, railings, furniture & zombies
        chunkedWorld.resolveWorldCollisions(player, player.y, PLAYER_COLLIDER_RADIUS, false);
        if (!player.flying) {
          zombieDirector.resolvePlayerCollision(player, player.y, PLAYER_COLLIDER_RADIUS);
          chunkedWorld.resolveWorldCollisions(player, player.y, PLAYER_COLLIDER_RADIUS, false);
        }
        movedDist = Math.hypot(player.x - prevX, player.z - prevZ);
      } else {
        // Still resolve collision if a swinging door closes or a zombie crowds against a stationary player
        chunkedWorld.resolveWorldCollisions(player, player.y, PLAYER_COLLIDER_RADIUS, false);
        if (!player.flying) {
          zombieDirector.resolvePlayerCollision(player, player.y, PLAYER_COLLIDER_RADIUS);
          chunkedWorld.resolveWorldCollisions(player, player.y, PLAYER_COLLIDER_RADIUS, false);
        }
      }

      const terrainGroundY = Math.max(WATER_LEVEL + 0.05, world.sampleHeight(player.x, player.z));
      const cabinFloor = chunkedWorld.getCabinFloorHeight(player.x, player.z, player.y);
      const groundY = cabinFloor ? Math.max(terrainGroundY, cabinFloor.y) : terrainGroundY;
      const ceilingY = chunkedWorld.getCabinCeilingHeight(player.x, player.z, player.y);
      const onSnow = !cabinFloor?.onWood && terrainGroundY > WATER_LEVEL + 0.08;

      if (player.flying) {
        let up = 0;
        if (keys.has('Space')) up += 1;
        if (keys.has('KeyC')) up -= 1;
        const maxFlyY = ceilingY !== null ? ceilingY - 1.55 : 120;
        player.y = clamp(player.y + up * speed * dt, groundY, Math.max(groundY, maxFlyY));
        wasGrounded = player.y <= groundY + 0.05;
        preImpactVy = 0;
      } else {
        player.vy -= 13.0 * dt;
        preImpactVy = player.vy;
        player.y += player.vy * dt;
        if (ceilingY !== null && player.y + 1.65 > ceilingY && player.vy > 0) {
          player.y = ceilingY - 1.65;
          player.vy = 0;
        }
        if (player.y <= groundY) {
          player.y = groundY;
          player.vy = 0;
          player.grounded = true;
        }
      }

      // Detect jump landing on snow for double-boot crater & radial powder burst
      if (!player.flying && !wasGrounded && player.grounded && onSnow && preImpactVy < -2.2) {
        const impact = clamp((-preImpactVy - 2.2) / 7.5 + 0.55, 0.55, 1.75);
        if (onSnow && palette.isSnowy) {
          snowTrail.stampFootstep({
            x: player.x,
            y: groundY,
            z: player.z,
            dirX: lastMoveDirX,
            dirZ: lastMoveDirZ,
            side: footSide,
            running: true,
            landingStrength: impact,
          });
        }
        synth.playFootstep(palette.isSnowy ? 'snow' : 'leaves');
      }
      wasGrounded = player.grounded;

      // Surface-aware CC0 footsteps + procedural snow prints & powder puffs
      if (!player.flying && player.grounded && movedDist > 0.002) {
        stepAccum += movedDist;
        const stride = shift ? 1.5 : 1.08;
        if (stepAccum >= stride) {
          stepAccum -= stride;
          footSide = footSide === 1 ? -1 : 1;
          let surface: SoundSurface = palette.isSnowy ? 'snow' : 'leaves';
          if (cabinFloor?.onWood) {
            surface = 'wood';
          } else if (world.sampleLayer('rocks', player.x, player.z) > 0.45) {
            surface = 'stone';
          } else if (world.sampleLayer('forest', player.x, player.z) > 0.5) {
            surface = 'leaves';
          } else if (terrainGroundY <= WATER_LEVEL + 0.14) {
            surface = 'gravel';
          }
          synth.playFootstep(surface);
          if (onSnow && palette.isSnowy) {
            snowTrail.stampFootstep({
              x: player.x,
              y: groundY,
              z: player.z,
              dirX: lastMoveDirX,
              dirZ: lastMoveDirZ,
              side: footSide,
              running: shift,
            });
          }
        }
      } else {
        stepAccum = Math.min(stepAccum, 0.4);
      }

      // Update nearby cabin interaction prompt (door, lamp, fireplace, chair, bed)
      const near = chunkedWorld.findNearestInteractable(player.x, player.y, player.z);
      const nextPrompt = near ? near.prompt : null;
      currentInteract = near ? { cabinId: near.cabinId, kind: near.kind, prompt: near.prompt } : null;
      if (nextPrompt !== interactPrompt) {
        interactPrompt = nextPrompt;
        emitState();
      }

      computeExplorePose(camera.position, camera.quaternion);
    }

    // Flush any queued stroke/undo chunk rebuilds once per frame
    flushDirty();

    // Only re-render shadow map when the focus point moves > 1.5 m (or after terrain/cabin edits)
    if (!isSoftwareGl) {
      const fx = mode === 'paint' ? paintCam.targetX : player.x;
      const fz = mode === 'paint' ? paintCam.targetZ : player.z;
      if (
        Number.isNaN(lastShadowX) ||
        Math.abs(fx - lastShadowX) > 1.5 ||
        Math.abs(fz - lastShadowZ) > 1.5
      ) {
        lastShadowX = fx;
        lastShadowZ = fz;
        const fy = Math.max(WATER_LEVEL, world.sampleHeight(fx, fz));
        sunLight.target.position.set(fx, fy, fz);
        sunLight.target.updateMatrixWorld();
        sunLight.position.set(
          fx + sunDir.x * 86,
          fy + sunDir.y * 86,
          fz + sunDir.z * 86,
        );
        renderer.shadowMap.needsUpdate = true;
      }
    }

    const desiredOverhead = mode === 'paint' ? THREE.MathUtils.smoothstep(camera.position.y, 14, 42) : 0;
    overheadFactor = THREE.MathUtils.damp(overheadFactor, desiredOverhead, 4.5, dt);
    const targetPaintBlend = mode === 'paint' ? 1.0 : 0.0;
    paintBlend = THREE.MathUtils.damp(paintBlend, targetPaintBlend, 4.5, dt);
    postProcess?.setPaintClarity(paintBlend);

    // Widen soft shadow frustum in painting mode so trees & cabins stay clearly grounded across the valley
    if (!isSoftwareGl) {
      const wantD = mode === 'paint' ? 76 : 44;
      if (Math.abs(wantD - lastShadowD) > 0.5) {
        lastShadowD = wantD;
        sunLight.shadow.camera.left = -wantD;
        sunLight.shadow.camera.right = wantD;
        sunLight.shadow.camera.top = wantD;
        sunLight.shadow.camera.bottom = -wantD;
        sunLight.shadow.camera.updateProjectionMatrix();
        renderer.shadowMap.needsUpdate = true;
      }
    }

    // Hold T (>= 0.45s) pauses or resumes the calm day clock
    if (tHolding && !tHoldTriggered) {
      tHoldTimer += dt;
      if (tHoldTimer >= 0.45) {
        tHoldTriggered = true;
        clockPaused = !clockPaused;
        timeLabel = formatTimeLabel();
        emitState();
      }
    }

    // Advance calm day clock or smooth 4s preset glide
    if (dayGlide.active) {
      dayGlide.t += dt / dayGlide.duration;
      const u = Math.min(1, dayGlide.t);
      const ease = smoothstep(0, 1, u);
      gameHour = wrapHour(dayGlide.from + dayGlide.span * ease);
      if (u >= 1) dayGlide.active = false;
    } else if (!clockPaused) {
      gameHour = wrapHour(gameHour + dt * GAME_HOURS_PER_REAL_SECOND);
    }

    applyDayLook(gameHour);

    const nextTimeLabel = formatTimeLabel();
    if (nextTimeLabel !== timeLabel) {
      timeLabel = nextTimeLabel;
      emitState();
    }

    // Sample local pine density & river proximity every ~0.14s for smooth spatial ambience
    ambSampleTimer -= dt;
    if (ambSampleTimer <= 0) {
      ambSampleTimer = 0.14;
      const sx = mode === 'explore' ? player.x : paintCam.targetX;
      const sz = mode === 'explore' ? player.z : paintCam.targetZ;
      let fSum = world.sampleLayer('forest', sx, sz);
      let wMax = world.sampleWater(sx, sz);
      const rOff = 7.5;
      fSum += world.sampleLayer('forest', sx + rOff, sz);
      fSum += world.sampleLayer('forest', sx - rOff, sz);
      fSum += world.sampleLayer('forest', sx, sz + rOff);
      fSum += world.sampleLayer('forest', sx, sz - rOff);
      cachedForestDensity = clamp(fSum / 5, 0, 1);

      wMax = Math.max(
        wMax,
        world.sampleWater(sx + rOff, sz) * 0.72,
        world.sampleWater(sx - rOff, sz) * 0.72,
        world.sampleWater(sx, sz + rOff) * 0.72,
        world.sampleWater(sx, sz - rOff) * 0.72,
        world.sampleWater(sx + 14, sz) * 0.38,
        world.sampleWater(sx - 14, sz) * 0.38,
        world.sampleWater(sx, sz + 14) * 0.38,
        world.sampleWater(sx, sz - 14) * 0.38,
      );
      cachedRiverProximity = clamp(wMax * 1.18, 0, 1);
    }

    // Compute fireplace spatial crackling weight (warmest inside cabin beside the hearth)
    let fireGain = 0;
    let fireStoke = 1.0;
    let insideCabin = false;
    if (mode === 'explore') {
      const fp = chunkedWorld.getNearestFireplace(player.x, player.y, player.z);
      if (fp) {
        insideCabin = fp.inside;
        fireStoke = fp.stoke;
        if (fp.inside) {
          fireGain = clamp(1.0 - (fp.distance - 1.0) / 7.0, 0.45, 1.0);
        } else {
          // Softly audible right outside the cabin walls / porch, silent far away
          fireGain = clamp((1.0 - (fp.distance - 3.0) / 7.5) * 0.24, 0, 0.24);
        }
      }
    }

    // Night factor for distant owl calls & crickets (active dusk through night)
    const nightFactor = dayLook.nightFactor;

    const altitudeNorm =
      mode === 'explore'
        ? clamp((player.y - Math.max(WATER_LEVEL, world.sampleHeight(player.x, player.z))) / 26, 0, 1)
        : clamp((camera.position.y - 14) / 70, 0, 1);

    // Organic adventure story milestones while exploring
    if (mode === 'explore' && !glide.active) {
      if (insideCabin) unlockChapter('threshold');
      if (cachedRiverProximity > 0.55) unlockChapter('meltwater');
      if (cachedForestDensity > 0.52) unlockChapter('pine-chorus');
      if (altitudeNorm > 0.65 || Math.hypot(player.x, player.z) > 105) {
        unlockChapter('wings-over-snow');
      }
      if (!story.has('quiet-company')) {
        for (let i = 0; i < herd.animals.length; i++) {
          const a = herd.animals[i];
          if (a.gone || a.kind === 'firefly' || a.kind === 'butterfly') continue;
          const dx = a.x - player.x;
          const dz = a.z - player.z;
          if (dx * dx + dz * dz < 16 * 16) {
            unlockChapter('quiet-company');
            break;
          }
        }
      }
    }

    synth.updateAmbience({
      dt,
      time: elapsed,
      exploring: mode === 'explore',
      flying: mode === 'explore' && player.flying,
      altitudeNorm,
      fireGain,
      fireStoke,
      insideCabin,
      forestDensity: cachedForestDensity,
      riverProximity: cachedRiverProximity,
      nightFactor,
    });

    const lifeX = mode === 'explore' ? player.x : paintCam.targetX;
    const lifeZ = mode === 'explore' ? player.z : paintCam.targetZ;
    herd.tick(lifeX, lifeZ, dt);
    wildlife.update(dt, lifeX, lifeZ, mode === 'explore' || paintCam.distance < 120);

    sky.update(elapsed, camera.position);
    // Keep dynamic weather fog/snow off during painting mode; keep full dawn atmosphere in Step in mode
    weather.update(dt, elapsed, camera.position, mode === 'explore');
    const fogObj = scene.fog as THREE.FogExp2;
    const activeFogScale = THREE.MathUtils.lerp(1.0, paintFog, paintBlend);
    const weatherMult = THREE.MathUtils.lerp(weather.fogMultiplier, 1.0, paintBlend);
    fogObj.density = 0.0046 * activeFogScale * weatherMult;
    chunkedWorld.setFogScale(activeFogScale);
    snowTrail.update(dt, player.x, player.z);
    chunkedWorld.setSnowTrail(
      snowTrail.texture,
      snowTrail.originX,
      snowTrail.originZ,
      snowTrail.size,
      palette.isSnowy && snowTrail.isActive,
    );
    chunkedWorld.update(dt, elapsed, overheadFactor, camera.position);

    // Update combat timers, safe shelter healing, ammo pickups, weapons & zombies
    if (fireCooldown > 0) fireCooldown = Math.max(0, fireCooldown - dt);
    if (fireBufferTimer > 0) fireBufferTimer = Math.max(0, fireBufferTimer - dt);
    if (switchBlockTimer > 0) switchBlockTimer = Math.max(0, switchBlockTimer - dt);
    if (shoveCooldown > 0) shoveCooldown = Math.max(0, shoveCooldown - dt);
    if (hurtInvuln > 0) hurtInvuln = Math.max(0, hurtInvuln - dt);
    if (hitFlash > 0) hitFlash = Math.max(0, hitFlash - dt * 2.4);
    if (hitMarker > 0) hitMarker = Math.max(0, hitMarker - dt * 4.5);
    timeSinceHurt += dt;

    if (reloading) {
      reloadTimer -= dt;
      if (reloadTimer <= 0) {
        reloading = false;
        const ammo = weaponAmmo[activeWeapon.id];
        const need = activeWeapon.magazineSize - ammo.mag;
        const load = Math.min(need, ammo.reserve);
        ammo.mag += load;
        ammo.reserve -= load;
        combatAudio.playReloadFinish(activeWeapon.id);
        emitState();
      }
    }

    // Responsive hold-to-fire (automatic carbine) & crisp input buffering (rifle/shotgun)
    if (
      mode === 'explore' &&
      gunEquipped &&
      !reloading &&
      switchBlockTimer <= 0 &&
      fireCooldown <= 0 &&
      ((fireHeld && activeWeapon.auto) || fireBufferTimer > 0)
    ) {
      tryFireShot();
    }

    inSafeShelter = mode === 'explore' && insideCabin;
    if (inSafeShelter && !wasInsideCabin && !player.flying) {
      saveCheckpoint();
    }
    wasInsideCabin = inSafeShelter;

    // Gentle hearth recovery + quiet reserve ammo restock inside safe cabins
    if (inSafeShelter && !respawning) {
      if (health < PLAYER_COMBAT_CONFIG.maxHealth && timeSinceHurt >= PLAYER_COMBAT_CONFIG.regenDelaySeconds) {
        health = Math.min(
          PLAYER_COMBAT_CONFIG.maxHealth,
          health + PLAYER_COMBAT_CONFIG.regenPerSecInCabin * dt,
        );
      }
      shelterAmmoTimer += dt;
      if (shelterAmmoTimer >= 3.2) {
        shelterAmmoTimer = 0;
        let restocked = false;
        for (const w of WEAPONS) {
          if (weaponAmmo[w.id].reserve < w.startingReserve) {
            weaponAmmo[w.id].reserve = Math.min(w.startingReserve, weaponAmmo[w.id].reserve + w.pickupAmount);
            restocked = true;
          }
        }
        if (medkits < 1) {
          medkits = 1;
          restocked = true;
        }
        if (restocked) emitState();
      }
    } else {
      shelterAmmoTimer = 0;
    }

    if (respawning) {
      respawnTimer -= dt;
      if (respawnTimer <= 0) {
        respawning = false;
        player.x = checkpoint.x;
        player.y = checkpoint.y;
        player.z = checkpoint.z;
        player.yaw = checkpoint.yaw;
        player.pitch = checkpoint.pitch;
        player.vy = 0;
        player.flying = false;
        health = PLAYER_COMBAT_CONFIG.maxHealth;
        hurtInvuln = PLAYER_COMBAT_CONFIG.respawnInvulnSeconds;
        hitFlash = 0;
        reloading = false;
        fireHeld = false;
        fireBufferTimer = 0;
        for (const w of WEAPONS) {
          weaponAmmo[w.id].mag = w.magazineSize;
          if (weaponAmmo[w.id].reserve < w.magazineSize * 2) {
            weaponAmmo[w.id].reserve = w.magazineSize * 2;
          }
        }
        zombieDirector.clearNearby(player.x, player.z);
        combatAudio.playRespawn();
        emitState();
      }
    }

    camera.getWorldDirection(camFwd);
    const combatActive =
      mode === 'explore' &&
      !inputPaused &&
      !glide.active &&
      !seated &&
      !sleepSeq.active &&
      !player.flying &&
      !respawning;

    zombieDirector.update({
      dt,
      time: elapsed,
      playerX: player.x,
      playerY: player.y,
      playerZ: player.z,
      camForwardX: camFwd.x,
      camForwardZ: camFwd.z,
      unlockedChapters: story.getDiscoveredCount(),
      spawningAllowed: combatActive && !inSafeShelter,
      playerInSafeShelter: inSafeShelter,
      playerFlying: player.flying,
      resolveObstacleCollision: (pos, y, r) => chunkedWorld.resolveWorldCollisions(pos, y, r, true),
      getGroundHeight: (x, z, y) => chunkedWorld.getCabinFloorHeight(x, z, y)?.y ?? WATER_LEVEL,
      isPointInsideCabin: (x, y, z, margin) => {
        const fp = chunkedWorld.getNearestFireplace(x, y, z);
        if (!fp) return false;
        return fp.inside || fp.distance < 4.8 + margin;
      },
      onPlayerDamaged: (amount) => {
        if (hurtInvuln > 0 || respawning || inSafeShelter) return;
        health = Math.max(0, health - amount);
        hurtInvuln = PLAYER_COMBAT_CONFIG.hurtInvulnSeconds;
        hitFlash = 1.0;
        timeSinceHurt = 0;
        combatAudio.playPlayerHurt();
        if (health <= 0) {
          respawning = true;
          respawnTimer = 1.65;
          aiming = false;
          fireHeld = false;
          fireBufferTimer = 0;
        }
        emitState();
      },
      onGroan: (heavy) => combatAudio.playZombieGroan(heavy),
    });

    const isMoving =
      mode === 'explore' &&
      !seated &&
      (keys.has('KeyW') || keys.has('KeyS') || keys.has('KeyA') || keys.has('KeyD') ||
        keys.has('ArrowUp') || keys.has('ArrowDown') || keys.has('ArrowLeft') || keys.has('ArrowRight'));
    const shiftDown = keys.has('ShiftLeft') || keys.has('ShiftRight');

    gunView.update(dt, elapsed, {
      visible: mode === 'explore' && !glide.active && !seated && !sleepSeq.active && !respawning,
      equipped: gunEquipped,
      aiming,
      reloading,
      reloadProgress: reloading ? clamp(1 - reloadTimer / Math.max(0.1, reloadDuration), 0, 1) : 0,
      moveSpeedNorm: isMoving ? (shiftDown ? 1.0 : 0.55) : 0,
    });

    const targetFov =
      mode === 'explore' && gunEquipped && aiming && !reloading
        ? activeWeapon.adsFov
        : activeWeapon.hipFov;
    if (Math.abs(camera.fov - targetFov) > 0.05) {
      camera.fov = THREE.MathUtils.damp(camera.fov, targetFov, 12.5, dt);
      camera.updateProjectionMatrix();
    }

    if (mode === 'explore' && elapsed - lastCombatEmit > 0.1) {
      lastCombatEmit = elapsed;
      emitState();
    }

    if (postProcess) postProcess.render();
    else renderer.render(scene, camera);

    if (isSoftwareGl) afterDraw(tick);
    else frameId = requestAnimationFrame(tick);
  }

  tick();

  return {
    setBrush: (b: BrushId) => {
      brush = b;
      if (pointerHoverWorld) {
        updateBrushRingThrottled(pointerHoverWorld.x, pointerHoverWorld.z);
      }
      emitState();
    },
    setRadius: (r: number) => {
      radius = clamp(Math.round(r), MIN_BRUSH_RADIUS, MAX_BRUSH_RADIUS);
      if (pointerHoverWorld) {
        updateBrushRingThrottled(pointerHoverWorld.x, pointerHoverWorld.z);
      }
      emitState();
    },
    setPaintFog: (fogPct: number) => {
      paintFog = clamp(fogPct / 100, 0, 1);
      emitState();
    },
    undo,
    redo,
    toggleMode: (atBrush = false) => {
      synth.unlock();
      startGlide(mode === 'paint' ? 'explore' : 'paint', atBrush);
    },
    enterFromTitle: (targetMode: StudioMode) => {
      synth.unlock();
      inputPaused = false;
      if (targetMode === 'explore') {
        startGlide('explore', false);
      } else {
        mode = 'paint';
        emitState();
      }
    },
    setEnvironment,
    setInputPaused: (paused: boolean) => {
      inputPaused = paused;
      if (paused) {
        keys.clear();
        activeButton = -1;
        fireHeld = false;
        fireBufferTimer = 0;
        isDraggingExplore = false;
        finishStroke();
        if (document.pointerLockElement === renderer.domElement) {
          document.exitPointerLock?.();
        }
      }
    },
    toggleMute: () => {
      synth.toggleMute();
      emitState();
    },
    adjustVolume: (delta: number) => {
      synth.adjustVolume(delta);
      emitState();
    },
    setPainterly: (enabled: boolean) => {
      painterly = enabled;
      postProcess?.setEnabled(enabled);
      emitState();
    },
    resetValley: (starter: boolean) => {
      pendingDirtyRect = null;
      pendingCabinsSync = false;
      undoHistory.clear();
      clearWorldStorage();
      story.reset();
      recentChapter = null;
      world = starter ? createStarterValley(DEFAULT_SEED) : new WorldData(DEFAULT_SEED);
      seated = false;
      aiming = false;
      reloading = false;
      fireHeld = false;
      fireBufferTimer = 0;
      weaponIndex = 0;
      activeWeapon = WEAPONS[0];
      gunView.setWeapon(activeWeapon.id, true);
      for (const w of WEAPONS) {
        weaponAmmo[w.id].mag = w.magazineSize;
        weaponAmmo[w.id].reserve = w.startingReserve;
      }
      health = PLAYER_COMBAT_CONFIG.maxHealth;
      stamina = maxStamina;
      exhausted = false;
      medkits = 1;
      respawning = false;
      hitFlash = 0;
      hitMarker = 0;
      saveCheckpoint(initX, Math.max(WATER_LEVEL + 0.2, world.sampleHeight(initX, initZ)), initZ);
      zombieDirector.setWorld(world);
      snowTrail.clear();
      herd.setWorld(world);
      wildlife.setWorld(world);
      chunkedWorld.rebuildAll(world);
      if (!isSoftwareGl) renderer.shadowMap.needsUpdate = true;
      if (pointerHoverWorld) {
        updateBrushRingThrottled(pointerHoverWorld.x, pointerHoverWorld.z, true);
      }
      scheduleSave();
      emitState();
    },
    dispose: () => {
      disposed = true;
      cancelAnimationFrame(frameId);
      clearTimeout(frameId);
      window.clearTimeout(saveTimer);
      window.clearTimeout(chapterToastTimer);
      dom.removeEventListener('pointerdown', onPointerDown);
      window.removeEventListener('pointermove', onPointerMove);
      window.removeEventListener('pointerup', onPointerUp);
      dom.removeEventListener('pointerleave', onPointerLeave);
      dom.removeEventListener('wheel', onWheel);
      dom.removeEventListener('contextmenu', onContextMenu);
      dom.removeEventListener('webglcontextlost', onLoss);
      window.removeEventListener('keydown', onKeyDown);
      window.removeEventListener('keyup', onKeyUp);
      window.removeEventListener('blur', onBlur);
      window.removeEventListener('resize', onResize);
      postProcess?.dispose();
      sky.dispose();
      snowTrail.dispose();
      gunView.dispose();
      weather.dispose();
      zombieDirector.dispose();
      wildlife.dispose();
      chunkedWorld.dispose();
      brushRing.dispose();
      textures.dispose();
      synth.dispose();
      envTex.dispose();
      renderer.dispose();
      if (dom.parentElement === container) container.removeChild(dom);
    },
  };
}
