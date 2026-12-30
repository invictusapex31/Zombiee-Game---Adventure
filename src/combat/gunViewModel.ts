import * as THREE from 'three';
import { WeaponId } from './combatConfig';

interface WeaponSkinMaps {
  walnutMap: THREE.CanvasTexture;
  walnutRough: THREE.CanvasTexture;
  oakMap: THREE.CanvasTexture;
  steelMap: THREE.CanvasTexture;
  steelRough: THREE.CanvasTexture;
  brassMap: THREE.CanvasTexture;
  checkeredBump: THREE.CanvasTexture;
  polymerMap: THREE.CanvasTexture;
}

function makeCanvasTex(
  w: number,
  h: number,
  srgb: boolean,
  draw: (ctx: CanvasRenderingContext2D, w: number, h: number) => void,
  maxAnisotropy: number,
  repeatX = 1,
  repeatY = 1,
): THREE.CanvasTexture {
  const c = document.createElement('canvas');
  c.width = w;
  c.height = h;
  const ctx = c.getContext('2d')!;
  draw(ctx, w, h);
  const tex = new THREE.CanvasTexture(c);
  tex.wrapS = THREE.RepeatWrapping;
  tex.wrapT = THREE.RepeatWrapping;
  tex.repeat.set(repeatX, repeatY);
  tex.colorSpace = srgb ? THREE.SRGBColorSpace : THREE.NoColorSpace;
  tex.anisotropy = Math.min(8, maxAnisotropy);
  tex.needsUpdate = true;
  return tex;
}

function buildWeaponSkins(maxAnisotropy: number): WeaponSkinMaps {
  // Hand-rubbed rich walnut grain for the Ranger Lever Rifle
  const walnutMap = makeCanvasTex(
    256,
    256,
    true,
    (ctx, w, h) => {
      const grad = ctx.createLinearGradient(0, 0, 0, h);
      grad.addColorStop(0, '#5a3620');
      grad.addColorStop(0.5, '#6a4026');
      grad.addColorStop(1, '#4b2c19');
      ctx.fillStyle = grad;
      ctx.fillRect(0, 0, w, h);
      for (let y = 0; y < h; y += 2) {
        const wave = Math.sin(y * 0.09) * 14 + Math.cos(y * 0.03) * 8;
        ctx.strokeStyle = y % 6 === 0 ? 'rgba(30,15,6,0.34)' : 'rgba(130,82,48,0.18)';
        ctx.lineWidth = 1.2 + (y % 4 === 0 ? 1 : 0);
        ctx.beginPath();
        for (let x = 0; x <= w; x += 8) {
          const yy = y + Math.sin((x + wave) * 0.025) * 4.5;
          if (x === 0) ctx.moveTo(x, yy);
          else ctx.lineTo(x, yy);
        }
        ctx.stroke();
      }
      // Subtle knot
      const kGrad = ctx.createRadialGradient(148, 118, 2, 148, 118, 28);
      kGrad.addColorStop(0, 'rgba(26,12,5,0.52)');
      kGrad.addColorStop(1, 'rgba(26,12,5,0)');
      ctx.fillStyle = kGrad;
      ctx.fillRect(110, 82, 76, 72);
    },
    maxAnisotropy,
    1.5,
    1.2,
  );

  const walnutRough = makeCanvasTex(
    128,
    128,
    false,
    (ctx, w, h) => {
      ctx.fillStyle = '#a8a8a8';
      ctx.fillRect(0, 0, w, h);
      for (let y = 0; y < h; y += 2) {
        const v = 135 + Math.floor((Math.sin(y * 0.23) * 0.5 + 0.5) * 55);
        ctx.fillStyle = `rgb(${v},${v},${v})`;
        ctx.fillRect(0, y, w, 2);
      }
    },
    maxAnisotropy,
    1.5,
    1.2,
  );

  // Weathered darker smoked oak for the Timber Pump Shotgun
  const oakMap = makeCanvasTex(
    256,
    256,
    true,
    (ctx, w, h) => {
      ctx.fillStyle = '#3d2a1e';
      ctx.fillRect(0, 0, w, h);
      for (let y = 0; y < h; y += 2) {
        ctx.strokeStyle = y % 5 === 0 ? 'rgba(20,12,8,0.45)' : 'rgba(96,68,48,0.22)';
        ctx.lineWidth = 1.4;
        ctx.beginPath();
        for (let x = 0; x <= w; x += 10) {
          const yy = y + Math.cos((x + y * 0.4) * 0.035) * 3.5;
          if (x === 0) ctx.moveTo(x, yy);
          else ctx.lineTo(x, yy);
        }
        ctx.stroke();
      }
    },
    maxAnisotropy,
    1.6,
    1.2,
  );

  // Brushed blued gunmetal steel with subtle edge scratches and oil patina
  const steelMap = makeCanvasTex(
    256,
    256,
    true,
    (ctx, w, h) => {
      ctx.fillStyle = '#2c323b';
      ctx.fillRect(0, 0, w, h);
      for (let i = 0; i < 180; i++) {
        const y = (i * 1.42) % h;
        const lum = 40 + ((i * 17) % 24);
        ctx.strokeStyle = `rgba(${lum},${lum + 6},${lum + 14},0.22)`;
        ctx.lineWidth = 1;
        ctx.beginPath();
        ctx.moveTo(0, y);
        ctx.lineTo(w, y + ((i % 3) - 1) * 1.5);
        ctx.stroke();
      }
      // Fine handling wear scratches
      for (let i = 0; i < 24; i++) {
        const x = (i * 53) % w;
        const y = (i * 97) % h;
        ctx.strokeStyle = 'rgba(130,142,158,0.24)';
        ctx.beginPath();
        ctx.moveTo(x, y);
        ctx.lineTo(x + 12 + (i % 18), y + ((i % 5) - 2) * 3);
        ctx.stroke();
      }
    },
    maxAnisotropy,
    1.5,
    1.0,
  );

  const steelRough = makeCanvasTex(
    128,
    128,
    false,
    (ctx, w, h) => {
      ctx.fillStyle = '#707070';
      ctx.fillRect(0, 0, w, h);
      for (let y = 0; y < h; y++) {
        const v = 80 + ((y * 13 + ((y * y) % 19)) % 45);
        ctx.fillStyle = `rgb(${v},${v},${v})`;
        ctx.fillRect(0, y, w, 1);
      }
    },
    maxAnisotropy,
    1.5,
    1.0,
  );

  // Warm aged satin brass receiver patina
  const brassMap = makeCanvasTex(
    256,
    256,
    true,
    (ctx, w, h) => {
      const grad = ctx.createLinearGradient(0, 0, w, h);
      grad.addColorStop(0, '#a88142');
      grad.addColorStop(0.5, '#cc9f56');
      grad.addColorStop(1, '#8c6932');
      ctx.fillStyle = grad;
      ctx.fillRect(0, 0, w, h);
      for (let i = 0; i < 140; i++) {
        const y = (i * 1.9) % h;
        ctx.strokeStyle = i % 2 === 0 ? 'rgba(240,210,145,0.14)' : 'rgba(72,48,18,0.16)';
        ctx.beginPath();
        ctx.moveTo(0, y);
        ctx.lineTo(w, y);
        ctx.stroke();
      }
    },
    maxAnisotropy,
    1,
    1,
  );

  // Crisp diamond checkering bump map for grips and pump forend
  const checkeredBump = makeCanvasTex(
    128,
    128,
    false,
    (ctx, w, h) => {
      ctx.fillStyle = '#404040';
      ctx.fillRect(0, 0, w, h);
      ctx.strokeStyle = '#d8d8d8';
      ctx.lineWidth = 2.2;
      const step = 12;
      for (let i = -h; i < w + h; i += step) {
        ctx.beginPath();
        ctx.moveTo(i, 0);
        ctx.lineTo(i + h, h);
        ctx.stroke();
        ctx.beginPath();
        ctx.moveTo(i, h);
        ctx.lineTo(i + h, 0);
        ctx.stroke();
      }
    },
    maxAnisotropy,
    3,
    2,
  );

  // Stippled matte slate-olive polymer for Field Carbine
  const polymerMap = makeCanvasTex(
    128,
    128,
    true,
    (ctx, w, h) => {
      ctx.fillStyle = '#333a38';
      ctx.fillRect(0, 0, w, h);
      for (let i = 0; i < 900; i++) {
        const x = (i * 37) % w;
        const y = (i * 73) % h;
        const d = i % 2 === 0 ? 'rgba(74,84,80,0.3)' : 'rgba(22,26,24,0.35)';
        ctx.fillStyle = d;
        ctx.fillRect(x, y, 2, 2);
      }
    },
    maxAnisotropy,
    2,
    2,
  );

  return { walnutMap, walnutRough, oakMap, steelMap, steelRough, brassMap, checkeredBump, polymerMap };
}

interface WeaponRigData {
  id: WeaponId;
  root: THREE.Group;
  hipPos: THREE.Vector3;
  adsPos: THREE.Vector3;
  muzzleLocal: THREE.Vector3;
  ejectLocal: THREE.Vector3;
  rightHandGrip: THREE.Vector3;
  leftHandSupport: THREE.Vector3;
  flashScale: number;
  leverPivot?: THREE.Group;
  boltMesh?: THREE.Object3D;
  pumpGroup?: THREE.Group;
  magGroup?: THREE.Group;
}

/**
 * Multi-weapon first-person 3D arsenal styled authentically to Snow Valley & Misty Meadow.
 * Includes weathered first-person hands & coat sleeves, procedural Canvas PBR textures,
 * ExtrudeGeometry/LatheGeometry/TubeGeometry, ejecting brass shells, look-sway inertia,
 * and animated left-hand melee shove.
 * All geometry sits strictly behind camera near plane (-0.12) so nothing ever clips.
 */
export class GunViewModel {
  readonly group = new THREE.Group();
  private readonly gunPivot = new THREE.Group();
  private readonly rightHandRig = new THREE.Group();
  private readonly leftHandRig = new THREE.Group();
  private readonly shoveArmGroup = new THREE.Group();
  private readonly weapons: Record<WeaponId, WeaponRigData>;
  private activeId: WeaponId = 'rifle';
  private pendingSwitchId: WeaponId | null = null;
  private switchTimer = 0;
  private switchDuration = 0.22;

  private readonly flashSpriteA: THREE.Sprite;
  private readonly flashSpriteB: THREE.Sprite;
  private readonly flashLight: THREE.PointLight;

  private readonly sparkPool: Array<{
    mesh: THREE.Mesh;
    vel: THREE.Vector3;
    life: number;
  }> = [];
  private readonly shellPool: Array<{
    mesh: THREE.Mesh;
    vel: THREE.Vector3;
    angVel: THREE.Vector3;
    life: number;
  }> = [];

  private readonly holsterPos = new THREE.Vector3(0.32, -0.58, -0.36);

  private adsLerp = 0;
  private equippedLerp = 1;
  private recoilKick = 0;
  private recoilRise = 0;
  private recoilTilt = 0;
  private actionCycle = 0; // drives lever flick / pump rack / bolt reciprocation on shot
  private shoveTimer = 0;
  private readonly shoveDuration = 0.34;
  private swayX = 0;
  private swayY = 0;
  private flashTimer = 0;
  private bobPhase = 0;
  private readonly disposables: Array<{ dispose: () => void }> = [];
  private readonly tmpWorld = new THREE.Vector3();
  private readonly tmpQuat = new THREE.Quaternion();

  constructor(glowTexture: THREE.Texture, maxAnisotropy = 4) {
    this.group.add(this.gunPivot);

    const skins = buildWeaponSkins(maxAnisotropy);
    this.disposables.push(
      skins.walnutMap,
      skins.walnutRough,
      skins.oakMap,
      skins.steelMap,
      skins.steelRough,
      skins.brassMap,
      skins.checkeredBump,
      skins.polymerMap,
    );

    const walnutMat = new THREE.MeshStandardMaterial({
      map: skins.walnutMap,
      roughnessMap: skins.walnutRough,
      roughness: 0.72,
      metalness: 0.04,
    });
    const oakMat = new THREE.MeshStandardMaterial({
      map: skins.oakMap,
      roughness: 0.84,
      metalness: 0.03,
    });
    const steelMat = new THREE.MeshStandardMaterial({
      map: skins.steelMap,
      roughnessMap: skins.steelRough,
      roughness: 0.42,
      metalness: 0.84,
    });
    const darkSteelMat = new THREE.MeshStandardMaterial({
      map: skins.steelMap,
      color: new THREE.Color('#232830'),
      roughness: 0.48,
      metalness: 0.8,
    });
    const brassMat = new THREE.MeshStandardMaterial({
      map: skins.brassMap,
      roughness: 0.34,
      metalness: 0.86,
    });
    const gripMat = new THREE.MeshStandardMaterial({
      color: new THREE.Color('#2a2420'),
      bumpMap: skins.checkeredBump,
      bumpScale: 0.008,
      roughness: 0.88,
      metalness: 0.06,
    });
    const polymerMat = new THREE.MeshStandardMaterial({
      map: skins.polymerMap,
      bumpMap: skins.checkeredBump,
      bumpScale: 0.003,
      roughness: 0.78,
      metalness: 0.08,
    });
    const rubberMat = new THREE.MeshStandardMaterial({
      color: new THREE.Color('#1c1e22'),
      roughness: 0.96,
      metalness: 0.02,
    });
    const sightGlowMat = new THREE.MeshBasicMaterial({ color: new THREE.Color('#ffd58c') });
    const portDarkMat = new THREE.MeshBasicMaterial({ color: new THREE.Color('#0c0e12') });

    this.disposables.push(
      walnutMat,
      oakMat,
      steelMat,
      darkSteelMat,
      brassMat,
      gripMat,
      polymerMat,
      rubberMat,
      sightGlowMat,
      portDarkMat,
    );

    const track = <T extends THREE.BufferGeometry>(g: T): T => {
      this.disposables.push(g);
      return g;
    };

    const addBox = (
      parent: THREE.Object3D,
      w: number,
      h: number,
      d: number,
      x: number,
      y: number,
      z: number,
      mat: THREE.Material,
    ) => {
      const mesh = new THREE.Mesh(track(new THREE.BoxGeometry(w, h, d)), mat);
      mesh.position.set(x, y, z);
      parent.add(mesh);
      return mesh;
    };

    const addCylZ = (
      parent: THREE.Object3D,
      rt: number,
      rb: number,
      len: number,
      x: number,
      y: number,
      z: number,
      mat: THREE.Material,
      segs = 14,
    ) => {
      const geo = track(new THREE.CylinderGeometry(rt, rb, len, segs));
      geo.rotateX(Math.PI * 0.5);
      const mesh = new THREE.Mesh(geo, mat);
      mesh.position.set(x, y, z);
      parent.add(mesh);
      return mesh;
    };

    const extrudeSide = (
      shape: THREE.Shape,
      width: number,
      mat: THREE.Material,
      parent: THREE.Object3D,
      bevel = 0.004,
    ) => {
      const geo = track(
        new THREE.ExtrudeGeometry(shape, {
          depth: width,
          bevelEnabled: true,
          bevelThickness: bevel,
          bevelSize: bevel,
          bevelSegments: 2,
          curveSegments: 8,
        }),
      );
      // Shape is in (Z_back, Y) -> rotate so shape X maps to +Z (toward shoulder)
      geo.rotateY(-Math.PI * 0.5);
      geo.translate(width * 0.5, 0, 0);
      const mesh = new THREE.Mesh(geo, mat);
      parent.add(mesh);
      return mesh;
    };

    // ---------------- 1. RANGER LEVER RIFLE ----------------
    const buildRifle = (): WeaponRigData => {
      const root = new THREE.Group();
      // Contoured walnut buttstock
      const stockShape = new THREE.Shape();
      stockShape.moveTo(0.06, -0.02);
      stockShape.lineTo(0.14, -0.04);
      stockShape.lineTo(0.32, -0.088);
      stockShape.lineTo(0.33, 0.002);
      stockShape.lineTo(0.14, 0.012);
      stockShape.lineTo(0.06, 0.02);
      stockShape.closePath();
      extrudeSide(stockShape, 0.042, walnutMat, root, 0.005);

      // Aged brass crescent buttplate
      addBox(root, 0.048, 0.095, 0.014, 0, -0.043, 0.332, brassMat).rotation.x = 0.08;

      // Checkered grip wrap around wrist
      addCylZ(root, 0.022, 0.026, 0.075, 0, -0.02, 0.125, gripMat, 10).rotation.x = 0.25;

      // Beveled brass receiver + dark recessed ejection port + loading gate
      const recShape = new THREE.Shape();
      recShape.moveTo(-0.085, -0.024);
      recShape.lineTo(0.08, -0.024);
      recShape.lineTo(0.08, 0.036);
      recShape.lineTo(-0.085, 0.042);
      recShape.closePath();
      extrudeSide(recShape, 0.046, brassMat, root, 0.004);
      addBox(root, 0.008, 0.022, 0.056, 0.024, 0.028, -0.005, portDarkMat); // ejection slot
      addBox(root, 0.008, 0.014, 0.032, 0.024, 0.002, -0.02, steelMat); // loading gate

      // Sliding steel bolt on top
      const boltMesh = addBox(root, 0.032, 0.022, 0.09, 0, 0.044, 0.01, steelMat);

      // Cocked hammer spur
      const hammer = addBox(root, 0.012, 0.036, 0.018, 0, 0.034, 0.078, darkSteelMat);
      hammer.rotation.x = -0.35;

      // Curved lever loop underneath receiver
      const leverPivot = new THREE.Group();
      leverPivot.position.set(0, -0.024, 0.048);
      root.add(leverPivot);
      const leverCurve = new THREE.CatmullRomCurve3([
        new THREE.Vector3(0, 0, -0.05),
        new THREE.Vector3(0, -0.038, -0.038),
        new THREE.Vector3(0, -0.048, 0.008),
        new THREE.Vector3(0, -0.042, 0.056),
        new THREE.Vector3(0, -0.01, 0.046),
        new THREE.Vector3(0, 0, 0.015),
      ]);
      const leverTube = new THREE.Mesh(
        track(new THREE.TubeGeometry(leverCurve, 18, 0.0055, 8, false)),
        brassMat,
      );
      leverPivot.add(leverTube);
      // Curved trigger inside loop
      addBox(root, 0.006, 0.022, 0.007, 0, -0.03, 0.045, steelMat).rotation.x = 0.25;

      // Sculpted walnut forend + brass barrel bands
      const forend = addCylZ(root, 0.025, 0.027, 0.25, 0, 0.0, -0.21, walnutMat, 10);
      forend.scale.set(0.95, 1.05, 1);
      addBox(root, 0.05, 0.058, 0.018, 0, 0.01, -0.33, brassMat); // front barrel band
      addBox(root, 0.048, 0.052, 0.016, 0, 0.008, -0.14, brassMat); // rear band

      // Crowned octagonal-profile blued steel barrel (8 segments gives classic lever octagon)
      const barrelPts = [
        new THREE.Vector2(0.018, -0.08),
        new THREE.Vector2(0.016, -0.34),
        new THREE.Vector2(0.014, -0.60),
        new THREE.Vector2(0.0165, -0.612),
        new THREE.Vector2(0.009, -0.612),
      ];
      const barrelGeo = track(new THREE.LatheGeometry(barrelPts, 8));
      barrelGeo.rotateX(-Math.PI * 0.5);
      const barrel = new THREE.Mesh(barrelGeo, steelMat);
      barrel.position.set(0, 0.031, 0);
      root.add(barrel);

      // Full-length steel tube magazine below barrel
      addCylZ(root, 0.01, 0.01, 0.49, 0, 0.004, -0.33, darkSteelMat, 12);
      addCylZ(root, 0.012, 0.012, 0.02, 0, 0.004, -0.578, brassMat, 12);

      // Buckhorn rear sight & glowing brass bead front sight
      addBox(root, 0.032, 0.011, 0.018, 0, 0.051, -0.12, darkSteelMat);
      addBox(root, 0.008, 0.019, 0.012, -0.013, 0.058, -0.12, darkSteelMat);
      addBox(root, 0.008, 0.019, 0.012, 0.013, 0.058, -0.12, darkSteelMat);
      addBox(root, 0.006, 0.021, 0.012, 0, 0.052, -0.58, brassMat);
      addBox(root, 0.006, 0.007, 0.007, 0, 0.064, -0.58, sightGlowMat);

      return {
        id: 'rifle',
        root,
        hipPos: new THREE.Vector3(0.24, -0.205, -0.45),
        adsPos: new THREE.Vector3(0.0, -0.145, -0.39),
        muzzleLocal: new THREE.Vector3(0, 0.032, -0.64),
        ejectLocal: new THREE.Vector3(0.03, 0.035, -0.01),
        rightHandGrip: new THREE.Vector3(0.022, -0.036, 0.132),
        leftHandSupport: new THREE.Vector3(-0.022, -0.024, -0.22),
        flashScale: 0.42,
        leverPivot,
        boltMesh,
      };
    };

    // ---------------- 2. TIMBER PUMP SHOTGUN ----------------
    const buildShotgun = (): WeaponRigData => {
      const root = new THREE.Group();
      // Heavy smoked oak buttstock + thick rubber recoil pad
      const stockShape = new THREE.Shape();
      stockShape.moveTo(0.08, -0.028);
      stockShape.lineTo(0.34, -0.095);
      stockShape.lineTo(0.345, -0.002);
      stockShape.lineTo(0.14, 0.015);
      stockShape.lineTo(0.08, 0.024);
      stockShape.closePath();
      extrudeSide(stockShape, 0.048, oakMat, root, 0.005);
      addBox(root, 0.052, 0.098, 0.022, 0, -0.048, 0.35, rubberMat).rotation.x = 0.06;

      // Chunky steel receiver + ejection port + top sight rib
      const recShape = new THREE.Shape();
      recShape.moveTo(-0.095, -0.028);
      recShape.lineTo(0.095, -0.028);
      recShape.lineTo(0.095, 0.044);
      recShape.lineTo(-0.095, 0.046);
      recShape.closePath();
      extrudeSide(recShape, 0.056, darkSteelMat, root, 0.004);
      addBox(root, 0.008, 0.026, 0.072, 0.029, 0.024, -0.01, portDarkMat);
      const boltMesh = addBox(root, 0.012, 0.024, 0.066, 0.027, 0.024, -0.01, steelMat);
      addBox(root, 0.014, 0.009, 0.012, 0, 0.052, -0.08, steelMat); // rear ghost notch

      // Trigger guard loop
      const guard = new THREE.CatmullRomCurve3([
        new THREE.Vector3(0, -0.028, 0.008),
        new THREE.Vector3(0, -0.056, 0.022),
        new THREE.Vector3(0, -0.056, 0.068),
        new THREE.Vector3(0, -0.028, 0.082),
      ]);
      root.add(new THREE.Mesh(track(new THREE.TubeGeometry(guard, 12, 0.0045, 7, false)), steelMat));
      addBox(root, 0.006, 0.022, 0.007, 0, -0.04, 0.048, brassMat).rotation.x = 0.2;

      // Thick 12-gauge barrel + perforated heat shield + ventilated rib
      addCylZ(root, 0.021, 0.023, 0.50, 0, 0.032, -0.34, darkSteelMat, 16);
      addCylZ(root, 0.0245, 0.025, 0.34, 0, 0.034, -0.27, steelMat, 12); // heat shield shroud
      // Cooling rib slots on top
      addBox(root, 0.016, 0.008, 0.48, 0, 0.056, -0.33, darkSteelMat);
      // Heavy magazine tube beneath barrel + barrel clamp + cap
      addCylZ(root, 0.0155, 0.0155, 0.44, 0, 0.001, -0.31, steelMat, 14);
      addCylZ(root, 0.0185, 0.0185, 0.028, 0, 0.001, -0.535, brassMat, 14);
      addBox(root, 0.038, 0.058, 0.022, 0, 0.016, -0.49, darkSteelMat);

      // Animated sliding grooved oak pump forend
      const pumpGroup = new THREE.Group();
      pumpGroup.position.set(0, -0.002, -0.27);
      root.add(pumpGroup);
      addCylZ(pumpGroup, 0.031, 0.031, 0.165, 0, 0, 0, oakMat, 14);
      for (let i = -3; i <= 3; i++) {
        addCylZ(pumpGroup, 0.0328, 0.0328, 0.012, 0, 0, i * 0.022, gripMat, 14);
      }

      // Luminous front brass bead sight
      addCylZ(root, 0.0055, 0.0055, 0.012, 0, 0.064, -0.565, brassMat, 10);
      addBox(root, 0.007, 0.007, 0.007, 0, 0.068, -0.565, sightGlowMat);

      return {
        id: 'shotgun',
        root,
        hipPos: new THREE.Vector3(0.25, -0.22, -0.46),
        adsPos: new THREE.Vector3(0.0, -0.15, -0.40),
        muzzleLocal: new THREE.Vector3(0, 0.034, -0.62),
        ejectLocal: new THREE.Vector3(0.032, 0.026, -0.01),
        rightHandGrip: new THREE.Vector3(0.024, -0.044, 0.128),
        leftHandSupport: new THREE.Vector3(-0.024, -0.022, -0.27),
        flashScale: 0.62,
        pumpGroup,
        boltMesh,
      };
    };

    // ---------------- 3. FIELD CARBINE (AUTO) ----------------
    const buildCarbine = (): WeaponRigData => {
      const root = new THREE.Group();
      // Adjustable matte OD-slate polymer stock
      const stockShape = new THREE.Shape();
      stockShape.moveTo(0.11, -0.018);
      stockShape.lineTo(0.30, -0.056);
      stockShape.lineTo(0.305, 0.022);
      stockShape.lineTo(0.11, 0.028);
      stockShape.closePath();
      extrudeSide(stockShape, 0.036, polymerMat, root, 0.004);
      addBox(root, 0.04, 0.082, 0.016, 0, -0.017, 0.308, rubberMat);
      // Buffer tube connecting stock to receiver
      addCylZ(root, 0.017, 0.017, 0.14, 0, 0.022, 0.14, darkSteelMat, 12);

      // Angled checkered pistol grip
      const grip = addBox(root, 0.032, 0.105, 0.042, 0, -0.06, 0.088, gripMat);
      grip.rotation.x = 0.28;

      // Milled upper & lower receiver + charging handle + dust cover
      const recShape = new THREE.Shape();
      recShape.moveTo(-0.095, -0.024);
      recShape.lineTo(0.10, -0.024);
      recShape.lineTo(0.10, 0.042);
      recShape.lineTo(-0.095, 0.042);
      recShape.closePath();
      extrudeSide(recShape, 0.046, steelMat, root, 0.003);
      addBox(root, 0.008, 0.02, 0.058, 0.024, 0.022, -0.01, portDarkMat);
      const boltMesh = addBox(root, 0.012, 0.016, 0.044, 0.026, 0.022, -0.01, brassMat); // reciprocating bolt handle
      addBox(root, 0.052, 0.008, 0.024, 0, 0.046, 0.095, darkSteelMat); // charging handle

      // Trigger guard & flat trigger
      const guard = new THREE.CatmullRomCurve3([
        new THREE.Vector3(0, -0.024, 0.005),
        new THREE.Vector3(0, -0.05, 0.018),
        new THREE.Vector3(0, -0.05, 0.062),
        new THREE.Vector3(0, -0.024, 0.072),
      ]);
      root.add(new THREE.Mesh(track(new THREE.TubeGeometry(guard, 10, 0.004, 6, false)), darkSteelMat));
      addBox(root, 0.006, 0.02, 0.006, 0, -0.036, 0.042, brassMat).rotation.x = 0.14;

      // Top Picatinny rail teeth
      addBox(root, 0.024, 0.009, 0.34, 0, 0.048, -0.08, darkSteelMat);
      for (let z = -0.22; z <= 0.06; z += 0.026) {
        addBox(root, 0.026, 0.004, 0.012, 0, 0.053, z, steelMat);
      }

      // Compact reflex iron housing + glowing amber aperture dot
      addBox(root, 0.032, 0.008, 0.052, 0, 0.058, 0.015, darkSteelMat);
      addBox(root, 0.004, 0.028, 0.044, -0.015, 0.072, 0.015, darkSteelMat);
      addBox(root, 0.004, 0.028, 0.044, 0.015, 0.072, 0.015, darkSteelMat);
      addBox(root, 0.034, 0.004, 0.044, 0, 0.086, 0.015, darkSteelMat);
      addBox(root, 0.0045, 0.0045, 0.0045, 0, 0.072, 0.015, sightGlowMat);

      // Ventilated polymer/steel handguard shroud
      addCylZ(root, 0.026, 0.028, 0.22, 0, 0.014, -0.205, polymerMat, 8);
      addBox(root, 0.05, 0.012, 0.02, 0, -0.014, -0.24, darkSteelMat); // angled handstop

      // Threaded barrel + muzzle brake
      addCylZ(root, 0.0115, 0.0135, 0.20, 0, 0.018, -0.37, darkSteelMat, 14);
      addCylZ(root, 0.016, 0.0155, 0.05, 0, 0.018, -0.47, steelMat, 10); // compensator

      // Front sight post + protective ears
      addBox(root, 0.022, 0.018, 0.018, 0, 0.042, -0.34, darkSteelMat);
      addBox(root, 0.004, 0.022, 0.008, -0.009, 0.056, -0.34, darkSteelMat);
      addBox(root, 0.004, 0.022, 0.008, 0.009, 0.056, -0.34, darkSteelMat);
      addBox(root, 0.004, 0.014, 0.004, 0, 0.052, -0.34, sightGlowMat);

      // Detachable curved box magazine (animated out during reload!)
      const magGroup = new THREE.Group();
      magGroup.position.set(0, -0.02, -0.048);
      root.add(magGroup);
      const magShape = new THREE.Shape();
      magShape.moveTo(-0.026, 0);
      magShape.lineTo(0.022, 0);
      magShape.lineTo(0.006, -0.14);
      magShape.lineTo(-0.042, -0.132);
      magShape.closePath();
      extrudeSide(magShape, 0.028, darkSteelMat, magGroup, 0.002);
      addBox(magGroup, 0.032, 0.012, 0.048, 0, -0.138, -0.018, rubberMat); // floorplate

      return {
        id: 'carbine',
        root,
        hipPos: new THREE.Vector3(0.22, -0.195, -0.42),
        adsPos: new THREE.Vector3(0.0, -0.15, -0.36),
        muzzleLocal: new THREE.Vector3(0, 0.018, -0.52),
        ejectLocal: new THREE.Vector3(0.032, 0.024, -0.01),
        rightHandGrip: new THREE.Vector3(0.018, -0.068, 0.095),
        leftHandSupport: new THREE.Vector3(-0.02, -0.022, -0.215),
        flashScale: 0.34,
        boltMesh,
        magGroup,
      };
    };

    this.weapons = {
      rifle: buildRifle(),
      shotgun: buildShotgun(),
      carbine: buildCarbine(),
    };

    // Sculpted weathered first-person hands & traveler wool coat sleeves
    const skinHandMat = new THREE.MeshStandardMaterial({
      color: new THREE.Color('#c29c82'),
      roughness: 0.78,
      metalness: 0.02,
      envMapIntensity: 0.35,
    });
    const coatSleeveMat = new THREE.MeshStandardMaterial({
      color: new THREE.Color('#3a433d'),
      roughness: 0.94,
      metalness: 0.02,
      envMapIntensity: 0.22,
    });
    const cuffKnitMat = new THREE.MeshStandardMaterial({
      color: new THREE.Color('#7f6f58'),
      roughness: 0.96,
      metalness: 0.01,
      envMapIntensity: 0.18,
    });
    this.disposables.push(skinHandMat, coatSleeveMat, cuffKnitMat);

    const buildHand = (side: -1 | 1, openPalm = false) => {
      const grp = new THREE.Group();
      // Palm
      const palm = new THREE.Mesh(
        track(new THREE.BoxGeometry(0.044, openPalm ? 0.072 : 0.056, openPalm ? 0.02 : 0.068)),
        skinHandMat,
      );
      grp.add(palm);
      // Four subtly curled fingers + opposable thumb
      const fingerGeo = track(new THREE.CylinderGeometry(0.0062, 0.0078, 0.044, 7));
      for (let i = 0; i < 4; i++) {
        const fg = new THREE.Mesh(fingerGeo, skinHandMat);
        if (openPalm) {
          fg.position.set(((i - 1.5) / 1.5) * 0.017, 0.052, 0.0);
          fg.rotation.z = ((i - 1.5) / 1.5) * -0.14;
        } else {
          fg.position.set(side * -0.024, 0.014 - i * 0.011, -0.024 + i * 0.015);
          fg.rotation.z = side * Math.PI * 0.42;
          fg.rotation.x = 0.12;
        }
        grp.add(fg);
      }
      const thumb = new THREE.Mesh(fingerGeo, skinHandMat);
      thumb.scale.set(1.12, 0.72, 1.12);
      if (openPalm) {
        thumb.position.set(side * -0.03, 0.008, 0.008);
        thumb.rotation.z = side * 0.65;
      } else {
        thumb.position.set(side * -0.018, 0.032, -0.006);
        thumb.rotation.set(0.35, 0, side * 0.85);
      }
      grp.add(thumb);
      // Knit cuff + coat forearm stretching naturally back out of bottom edge
      const cuff = new THREE.Mesh(track(new THREE.CylinderGeometry(0.03, 0.032, 0.042, 10)), cuffKnitMat);
      cuff.rotation.x = Math.PI * 0.5;
      cuff.position.set(side * 0.008, -0.006, 0.058);
      grp.add(cuff);
      const sleeve = new THREE.Mesh(track(new THREE.CylinderGeometry(0.036, 0.048, 0.28, 11)), coatSleeveMat);
      sleeve.rotation.x = Math.PI * 0.5;
      sleeve.rotation.y = side * -0.22;
      sleeve.position.set(side * 0.04, -0.03, 0.205);
      grp.add(sleeve);
      return grp;
    };

    this.rightHandRig.add(buildHand(1, false));
    this.leftHandRig.add(buildHand(-1, false));
    this.gunPivot.add(this.rightHandRig, this.leftHandRig);

    // Separate left-hand open palm used during V melee shove sweep
    this.shoveArmGroup.add(buildHand(-1, true));
    this.shoveArmGroup.position.set(-0.34, -0.45, -0.35);
    this.shoveArmGroup.visible = false;
    this.group.add(this.shoveArmGroup);

    for (const key of Object.keys(this.weapons) as WeaponId[]) {
      const w = this.weapons[key];
      w.root.visible = key === this.activeId;
      this.gunPivot.add(w.root);
    }
    this.gunPivot.position.copy(this.weapons[this.activeId].hipPos);

    // Layered warm amber muzzle flash (core + rotated cross flare)
    const flashMatA = new THREE.SpriteMaterial({
      map: glowTexture,
      color: new THREE.Color('#ffd896'),
      transparent: true,
      opacity: 0,
      blending: THREE.AdditiveBlending,
      depthWrite: false,
      depthTest: false,
    });
    const flashMatB = new THREE.SpriteMaterial({
      map: glowTexture,
      color: new THREE.Color('#ffaa55'),
      transparent: true,
      opacity: 0,
      blending: THREE.AdditiveBlending,
      depthWrite: false,
      depthTest: false,
    });
    this.flashSpriteA = new THREE.Sprite(flashMatA);
    this.flashSpriteB = new THREE.Sprite(flashMatB);
    this.gunPivot.add(this.flashSpriteA, this.flashSpriteB);
    this.disposables.push(flashMatA, flashMatB);

    this.flashLight = new THREE.PointLight('#ffbd6b', 0, 14, 2);
    this.gunPivot.add(this.flashLight);

    // Pooled world-space impact sparks
    const sparkGeo = track(new THREE.BoxGeometry(0.055, 0.055, 0.055));
    const sparkMat = new THREE.MeshBasicMaterial({ color: '#ffd996' });
    this.disposables.push(sparkMat);
    for (let i = 0; i < 18; i++) {
      const m = new THREE.Mesh(sparkGeo, sparkMat);
      m.visible = false;
      this.sparkPool.push({ mesh: m, vel: new THREE.Vector3(), life: 0 });
    }

    // Pooled ejecting spinning brass shell casings
    const shellGeo = track(new THREE.CylinderGeometry(0.008, 0.008, 0.042, 8));
    shellGeo.rotateZ(Math.PI * 0.5);
    const shellMat = new THREE.MeshStandardMaterial({
      color: new THREE.Color('#cfa052'),
      roughness: 0.3,
      metalness: 0.88,
    });
    this.disposables.push(shellMat);
    for (let i = 0; i < 12; i++) {
      const m = new THREE.Mesh(shellGeo, shellMat);
      m.visible = false;
      this.shellPool.push({
        mesh: m,
        vel: new THREE.Vector3(),
        angVel: new THREE.Vector3(),
        life: 0,
      });
    }
  }

  attachSparksTo(scene: THREE.Scene): void {
    for (const s of this.sparkPool) scene.add(s.mesh);
    for (const c of this.shellPool) scene.add(c.mesh);
  }

  setWeapon(id: WeaponId, immediate = false): void {
    if (id === this.activeId && !this.pendingSwitchId) return;
    if (immediate) {
      this.pendingSwitchId = null;
      this.switchTimer = 0;
      this.applyActiveWeapon(id);
      return;
    }
    this.pendingSwitchId = id;
    this.switchTimer = this.switchDuration;
  }

  private applyActiveWeapon(id: WeaponId): void {
    this.activeId = id;
    for (const key of Object.keys(this.weapons) as WeaponId[]) {
      this.weapons[key].root.visible = key === id;
    }
    this.actionCycle = 0;
  }

  triggerShot(weaponId: WeaponId = this.activeId): void {
    if (weaponId !== this.activeId) this.applyActiveWeapon(weaponId);
    const w = this.weapons[this.activeId];

    if (weaponId === 'shotgun') {
      this.recoilKick = 0.135;
      this.recoilRise = 0.13;
      this.recoilTilt = (Math.random() - 0.5) * 0.08;
      this.flashTimer = 0.09;
    } else if (weaponId === 'carbine') {
      this.recoilKick = 0.052;
      this.recoilRise = 0.042;
      this.recoilTilt = (Math.random() - 0.5) * 0.035;
      this.flashTimer = 0.055;
    } else {
      this.recoilKick = 0.09;
      this.recoilRise = 0.082;
      this.recoilTilt = (Math.random() - 0.5) * 0.04;
      this.flashTimer = 0.072;
    }
    this.actionCycle = 1.0;

    this.flashSpriteA.position.copy(w.muzzleLocal);
    this.flashSpriteB.position.copy(w.muzzleLocal);
    this.flashLight.position.copy(w.muzzleLocal).add(new THREE.Vector3(0, 0.02, -0.04));
    this.flashSpriteA.material.rotation = Math.random() * Math.PI * 2;
    this.flashSpriteB.material.rotation = this.flashSpriteA.material.rotation + Math.PI * 0.25;
    const sc = w.flashScale * (0.9 + Math.random() * 0.25);
    this.flashSpriteA.scale.set(sc, sc, 1);
    this.flashSpriteB.scale.set(sc * 1.45, sc * 0.72, 1);

    this.ejectShell(w, weaponId === 'shotgun' ? 1.35 : 1.0);
  }

  triggerShove(): void {
    this.shoveTimer = this.shoveDuration;
    this.recoilTilt = -0.24;
    this.recoilKick = 0.04;
  }

  addLookSway(dx: number, dy: number): void {
    this.swayX = THREE.MathUtils.clamp(this.swayX - dx * 0.00028, -0.028, 0.028);
    this.swayY = THREE.MathUtils.clamp(this.swayY + dy * 0.00024, -0.022, 0.022);
  }

  private ejectShell(w: WeaponRigData, scale: number): void {
    const slot = this.shellPool.find((s) => s.life <= 0);
    if (!slot) return;
    slot.life = 0.85;
    this.gunPivot.localToWorld(this.tmpWorld.copy(w.ejectLocal));
    this.gunPivot.getWorldQuaternion(this.tmpQuat);
    slot.mesh.position.copy(this.tmpWorld);
    slot.mesh.quaternion.copy(this.tmpQuat);
    slot.mesh.scale.setScalar(scale);
    slot.mesh.visible = true;

    slot.vel
      .set(1.6 + Math.random() * 0.7, 1.35 + Math.random() * 0.45, 0.35 + (Math.random() - 0.5) * 0.4)
      .applyQuaternion(this.tmpQuat);
    slot.angVel.set(
      (Math.random() - 0.5) * 20,
      (Math.random() - 0.5) * 18,
      (Math.random() - 0.5) * 20,
    );
  }

  spawnImpactSparks(pos: THREE.Vector3, normal: THREE.Vector3, warm = false): void {
    let spawned = 0;
    for (const s of this.sparkPool) {
      if (s.life > 0) continue;
      s.life = 0.16 + Math.random() * 0.14;
      s.mesh.position.copy(pos);
      s.mesh.scale.setScalar(warm ? 1.25 : 0.9);
      s.mesh.visible = true;
      s.vel
        .copy(normal)
        .multiplyScalar(2.4 + Math.random() * 2.2)
        .add(
          new THREE.Vector3(
            (Math.random() - 0.5) * 3.0,
            Math.random() * 2.4,
            (Math.random() - 0.5) * 3.0,
          ),
        );
      spawned++;
      if (spawned >= 4) break;
    }
  }

  update(
    dt: number,
    time: number,
    opts: {
      visible: boolean;
      equipped: boolean;
      aiming: boolean;
      reloading: boolean;
      reloadProgress: number; // 0..1
      moveSpeedNorm: number;
    },
  ): void {
    this.group.visible = opts.visible;

    // Handle smooth weapon switch dip-and-draw animation
    let switchDrop = 0;
    if (this.switchTimer > 0) {
      this.switchTimer = Math.max(0, this.switchTimer - dt);
      const t = 1 - this.switchTimer / this.switchDuration;
      if (this.pendingSwitchId && t >= 0.48) {
        this.applyActiveWeapon(this.pendingSwitchId);
        this.pendingSwitchId = null;
      }
      switchDrop = Math.sin(t * Math.PI) * 0.22;
    }

    const w = this.weapons[this.activeId];
    const targetEq = opts.equipped ? 1 : 0;
    this.equippedLerp = THREE.MathUtils.damp(this.equippedLerp, targetEq, 11.0, dt);

    const targetAds = opts.equipped && opts.aiming && !opts.reloading && this.switchTimer <= 0 ? 1 : 0;
    this.adsLerp = THREE.MathUtils.damp(this.adsLerp, targetAds, 15.0, dt);

    this.recoilKick = THREE.MathUtils.damp(this.recoilKick, 0, 17.5, dt);
    this.recoilRise = THREE.MathUtils.damp(this.recoilRise, 0, 15.0, dt);
    this.recoilTilt = THREE.MathUtils.damp(this.recoilTilt, 0, 14.0, dt);
    this.swayX = THREE.MathUtils.damp(this.swayX, 0, 10.5, dt);
    this.swayY = THREE.MathUtils.damp(this.swayY, 0, 10.5, dt);
    if (this.actionCycle > 0) {
      const cycleRate = this.activeId === 'carbine' ? 8.5 : this.activeId === 'shotgun' ? 2.4 : 4.2;
      this.actionCycle = Math.max(0, this.actionCycle - dt * cycleRate);
    }

    // Left-hand melee shove sweep animation
    let shoveGunShift = 0;
    if (this.shoveTimer > 0) {
      this.shoveTimer = Math.max(0, this.shoveTimer - dt);
      const st = 1 - this.shoveTimer / this.shoveDuration;
      const thrust = Math.sin(st * Math.PI);
      this.shoveArmGroup.visible = true;
      this.shoveArmGroup.position.set(
        THREE.MathUtils.lerp(-0.34, -0.02, thrust),
        THREE.MathUtils.lerp(-0.38, -0.08, thrust),
        THREE.MathUtils.lerp(-0.28, -0.54, thrust),
      );
      this.shoveArmGroup.rotation.set(-0.2 + thrust * 0.25, 0.28 - thrust * 0.4, -0.15 + thrust * 0.12);
      shoveGunShift = thrust;
    } else {
      this.shoveArmGroup.visible = false;
    }

    if (this.flashTimer > 0) {
      this.flashTimer = Math.max(0, this.flashTimer - dt);
      const a = this.flashTimer / 0.085;
      this.flashSpriteA.material.opacity = Math.min(1, a * 1.1);
      this.flashSpriteB.material.opacity = Math.min(0.85, a * 0.85);
      this.flashLight.intensity = a * 7.5;
    } else {
      this.flashSpriteA.material.opacity = 0;
      this.flashSpriteB.material.opacity = 0;
      this.flashLight.intensity = 0;
    }

    // Subtle breathing sway + stride bob
    const moveFactor = Math.min(1, opts.moveSpeedNorm) * (1 - this.adsLerp * 0.65);
    this.bobPhase += dt * (4.2 + moveFactor * 6.8);
    const bobX = Math.sin(this.bobPhase * 0.5) * (0.0035 + moveFactor * 0.014);
    const bobY = Math.abs(Math.cos(this.bobPhase * 0.5)) * (0.0025 + moveFactor * 0.011);
    const idleY = Math.sin(time * 1.4) * 0.003 * (1 - this.adsLerp * 0.7);

    // Smooth hip <-> ADS <-> holstered positioning
    const px = THREE.MathUtils.lerp(w.hipPos.x, w.adsPos.x, this.adsLerp);
    const py = THREE.MathUtils.lerp(w.hipPos.y, w.adsPos.y, this.adsLerp);
    const pz = THREE.MathUtils.lerp(w.hipPos.z, w.adsPos.z, this.adsLerp);

    let reloadDrop = 0;
    let reloadRoll = 0;
    const cycleWave = Math.sin(this.actionCycle * Math.PI);

    if (opts.reloading) {
      const wave = Math.sin(opts.reloadProgress * Math.PI);
      reloadDrop = wave * 0.145;
      reloadRoll = wave * 0.52;
    }

    // Per-weapon mechanical animation (lever flick, pump rack, reciprocating bolt, mag drop)
    let pumpOffset = 0;
    let magDrop = 0;
    if (w.leverPivot) {
      const reloadLever = opts.reloading
        ? Math.sin(Math.min(1, opts.reloadProgress * 1.4) * Math.PI) * 0.92
        : 0;
      w.leverPivot.rotation.x = Math.max(reloadLever, cycleWave * 0.62);
    }
    if (w.pumpGroup) {
      const reloadRack = opts.reloading ? Math.sin(opts.reloadProgress * Math.PI) * 0.065 : 0;
      pumpOffset = Math.max(reloadRack, cycleWave * 0.075);
      w.pumpGroup.position.z = -0.27 + pumpOffset;
    }
    if (w.boltMesh) {
      w.boltMesh.position.z = -0.005 + cycleWave * 0.042;
    }
    if (w.magGroup) {
      magDrop = opts.reloading ? Math.sin(Math.min(1, opts.reloadProgress * 1.2) * Math.PI) * 0.12 : 0;
      w.magGroup.position.y = -0.02 - magDrop;
    }

    // Sync sculpted hands tightly to active weapon grip, forend, pump rack & reload mag swap
    this.rightHandRig.position.copy(w.rightHandGrip);
    this.rightHandRig.rotation.set(0.08, 0.05, -0.08);
    if (w.leverPivot) {
      this.rightHandRig.rotation.x += w.leverPivot.rotation.x * 0.18;
    }
    this.leftHandRig.visible = this.shoveTimer <= 0;
    this.leftHandRig.position.set(
      w.leftHandSupport.x,
      w.leftHandSupport.y - (w.magGroup ? magDrop * 0.8 : 0),
      w.leftHandSupport.z + pumpOffset + (opts.reloading && !w.magGroup ? Math.sin(opts.reloadProgress * Math.PI) * 0.08 : 0),
    );
    this.leftHandRig.rotation.set(0.06, -0.28, 0.34);

    const swayScale = 1 - this.adsLerp * 0.65;
    this.gunPivot.position.set(
      THREE.MathUtils.lerp(this.holsterPos.x, px + bobX + this.swayX * swayScale + shoveGunShift * 0.09, this.equippedLerp),
      THREE.MathUtils.lerp(
        this.holsterPos.y,
        py + bobY + idleY + this.swayY * swayScale - reloadDrop - switchDrop - shoveGunShift * 0.04,
        this.equippedLerp,
      ),
      THREE.MathUtils.lerp(this.holsterPos.z, pz + this.recoilKick, this.equippedLerp),
    );
    this.gunPivot.rotation.set(
      THREE.MathUtils.lerp(-0.65, this.recoilRise - reloadDrop * 0.85 - switchDrop * 1.4, this.equippedLerp),
      THREE.MathUtils.lerp(-0.25, -reloadRoll * 0.22 - shoveGunShift * 0.32 + this.swayX * 1.6, this.equippedLerp),
      reloadRoll + this.recoilTilt - this.swayX * 1.4,
    );

    // Update world-space hit sparks
    for (const s of this.sparkPool) {
      if (s.life <= 0) continue;
      s.life -= dt;
      if (s.life <= 0) {
        s.mesh.visible = false;
        continue;
      }
      s.vel.y -= 9.8 * dt;
      s.mesh.position.addScaledVector(s.vel, dt);
      s.mesh.scale.multiplyScalar(0.92);
    }

    // Update spinning brass shell casings
    for (const c of this.shellPool) {
      if (c.life <= 0) continue;
      c.life -= dt;
      if (c.life <= 0) {
        c.mesh.visible = false;
        continue;
      }
      c.vel.y -= 9.8 * dt;
      c.mesh.position.addScaledVector(c.vel, dt);
      c.mesh.rotation.x += c.angVel.x * dt;
      c.mesh.rotation.y += c.angVel.y * dt;
      c.mesh.rotation.z += c.angVel.z * dt;
    }
  }

  get currentAdsLerp(): number {
    return this.adsLerp;
  }

  dispose(): void {
    this.sparkPool.forEach((s) => s.mesh.removeFromParent());
    this.shellPool.forEach((c) => c.mesh.removeFromParent());
    this.disposables.forEach((d) => d.dispose());
  }
}
