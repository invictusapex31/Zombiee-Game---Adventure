import * as THREE from 'three';
import { ZOMBIE_STATS, ZombieKind } from './combatConfig';

export interface ZombieRig {
  group: THREE.Group;
  bodyPivot: THREE.Group;
  headGroup: THREE.Group;
  jawGroup: THREE.Group;
  scarfTail: THREE.Group;
  leftArm: THREE.Group;
  rightArm: THREE.Group;
  leftLeg: THREE.Group;
  rightLeg: THREE.Group;
  leftKnee: THREE.Group;
  rightKnee: THREE.Group;
  hitMeshes: THREE.Object3D[];
  tintedMats: THREE.MeshStandardMaterial[];
  baseColors: THREE.Color[];
  eyeMat: THREE.MeshStandardMaterial;
  torsoScaleTarget?: (s: number) => void;
  dispose: () => void;
}

interface ZombieTextureBank {
  skin: THREE.Texture;
  skinNormal: THREE.Texture;
  eye: THREE.Texture;
  hair: THREE.Texture;
  hairNormal: THREE.Texture;
  weave: THREE.Texture;
  weaveNormal: THREE.Texture;
  denim: THREE.Texture;
  denimNormal: THREE.Texture;
  jersey: THREE.Texture;
  jerseyNormal: THREE.Texture;
}

let cachedBank: ZombieTextureBank | null = null;

function loadZombieTextures(): ZombieTextureBank {
  if (cachedBank) return cachedBank;
  const loader = new THREE.TextureLoader();

  const loadTex = (url: string, srgb: boolean, rx = 1, ry = 1) => {
    const t = loader.load(url);
    t.wrapS = THREE.RepeatWrapping;
    t.wrapT = THREE.RepeatWrapping;
    t.repeat.set(rx, ry);
    t.colorSpace = srgb ? THREE.SRGBColorSpace : THREE.NoColorSpace;
    t.anisotropy = 4;
    return t;
  };

  cachedBank = {
    skin: loadTex('/assets/aistudio/zombie-walker-skin_63468549.jpg', true, 1.4, 1.4),
    skinNormal: loadTex('/assets/aistudio/zombie-walker-skin_normal_f95783ab.jpg', false, 1.4, 1.4),
    eye: loadTex('/assets/aistudio/zombie-walker-eye_faad6a28.jpg', true, 1, 1),
    hair: loadTex('/assets/aistudio/zombie-walker-hair_d38026d4.jpg', true, 2, 1),
    hairNormal: loadTex('/assets/aistudio/zombie-walker-hair_normal_c424c8ef.jpg', false, 2, 1),
    weave: loadTex('/assets/aistudio/zombie-walker-weave_012ed907.jpg', true, 2.4, 2.4),
    weaveNormal: loadTex('/assets/aistudio/zombie-walker-weave_normal_b5d781de.jpg', false, 2.4, 2.4),
    denim: loadTex('/assets/aistudio/zombie-walker-denim_fe75ce10.jpg', true, 1.8, 2.4),
    denimNormal: loadTex('/assets/aistudio/zombie-walker-denim_normal_2a3a6bef.jpg', false, 1.8, 2.4),
    jersey: loadTex('/assets/aistudio/zombie-woman-jersey_2421fcdb.jpg', true, 2.2, 2.2),
    jerseyNormal: loadTex('/assets/aistudio/zombie-woman-jersey_normal_26245ad5.jpg', false, 2.2, 2.2),
  };
  return cachedBank;
}

const LOOK_BY_KIND: Record<
  ZombieKind,
  {
    skinTint: string;
    coatTint: string;
    sweaterTint: string;
    pantsTint: string;
    scarfTint: string;
    hairTint: string;
    longHair: boolean;
    hasCoat: boolean;
    headTilt: number;
    shoulderDrop: number;
    hunch: number;
    baldPatch: boolean;
  }
> = {
  shambler: {
    skinTint: '#8d988c',
    coatTint: '#3e474e',
    sweaterTint: '#a69a85',
    pantsTint: '#414c59',
    scarfTint: '#6f2c27', // single muted dried-crimson accent from design sheet
    hairTint: '#38332f',
    longHair: false,
    hasCoat: true,
    headTilt: 0.22,
    shoulderDrop: -0.058,
    hunch: 0.16,
    baldPatch: true,
  },
  runner: {
    skinTint: '#99968b',
    coatTint: '#463a39',
    sweaterTint: '#837a6c',
    pantsTint: '#3a4554',
    scarfTint: '#7c322c',
    hairTint: '#26201c',
    longHair: true,
    hasCoat: false,
    headTilt: -0.2,
    shoulderDrop: -0.036,
    hunch: 0.35,
    baldPatch: false,
  },
  tank: {
    skinTint: '#758178',
    coatTint: '#2f353b',
    sweaterTint: '#766f62',
    pantsTint: '#343c46',
    scarfTint: '#5b2622',
    hairTint: '#2c2826',
    longHair: false,
    hasCoat: true,
    headTilt: 0.13,
    shoulderDrop: -0.072,
    hunch: 0.24,
    baldPatch: true,
  },
  boss: {
    skinTint: '#65726a',
    coatTint: '#21262b',
    sweaterTint: '#5d554d',
    pantsTint: '#262c33',
    scarfTint: '#7d2822',
    hairTint: '#1f1d1b',
    longHair: true,
    hasCoat: true,
    headTilt: 0.12,
    shoulderDrop: -0.08,
    hunch: 0.21,
    baldPatch: false,
  },
};

/** Applies subtle vertical ambient occlusion / grime staining via vertex colors. */
function applyVerticalGrime(
  geo: THREE.BufferGeometry,
  yMin: number,
  yMax: number,
  bottomMult = 0.56,
  topMult = 1.02,
): void {
  const pos = geo.attributes.position as THREE.BufferAttribute;
  const colors = new Float32Array(pos.count * 3);
  const span = Math.max(0.001, yMax - yMin);
  for (let i = 0; i < pos.count; i++) {
    const t = THREE.MathUtils.clamp((pos.getY(i) - yMin) / span, 0, 1);
    const v = THREE.MathUtils.lerp(bottomMult, topMult, Math.pow(t, 0.72));
    // Slight cool moss/dirt shift near bottom hem
    colors[i * 3] = v * THREE.MathUtils.lerp(0.95, 1.0, t);
    colors[i * 3 + 1] = v * THREE.MathUtils.lerp(0.96, 1.0, t);
    colors[i * 3 + 2] = v * THREE.MathUtils.lerp(0.91, 1.0, t);
  }
  geo.setAttribute('color', new THREE.BufferAttribute(colors, 3));
}

function createSculptedHeadGeo(): THREE.BufferGeometry {
  const geo = new THREE.SphereGeometry(0.158, 22, 18);
  const pos = geo.attributes.position as THREE.BufferAttribute;
  const colors = new Float32Array(pos.count * 3);

  for (let i = 0; i < pos.count; i++) {
    let x = pos.getX(i);
    let y = pos.getY(i);
    let z = pos.getZ(i);

    let ao = 1.0;

    // Elongated gaunt cranium + slightly flat skull sides
    y *= 1.2;
    x *= 0.84;

    // Subtle parietal/occipital skull contour (realistic side silhouette)
    if (z < -0.02 && y > 0) {
      z -= Math.sin(Math.min(1, y * 5.2) * Math.PI) * 0.02;
    }

    // Sunken hollowed temples
    if (y > 0.04 && y < 0.12 && Math.abs(x) > 0.075 && z > -0.02) {
      x *= 0.9;
      ao *= 0.88;
    }

    // Sunken hollowed cheeks under sharp zygomatic arches
    if (y < 0.025 && y > -0.15 && z > 0.0) {
      const cheek = Math.exp(-Math.pow((y + 0.042) * 15, 2));
      x *= 1 - cheek * 0.25;
      z -= cheek * Math.max(0, 1 - Math.abs(x) * 8.5) * 0.015;
      ao *= 1 - cheek * 0.24;
    }
    // Slight bony cheekbone ridge
    if (y > -0.01 && y < 0.032 && z > 0.03 && Math.abs(x) > 0.045) {
      z += 0.012;
      x *= 1.06;
      ao *= 1.04;
    }

    // Deep recessed orbital sockets (bruised dark hollows)
    if (z > 0.03 && y > -0.015 && y < 0.078) {
      const eyeL = Math.hypot(x + 0.052, y - 0.028);
      const eyeR = Math.hypot(x - 0.052, y - 0.028);
      const socket = Math.exp(-eyeL * eyeL * 680) + Math.exp(-eyeR * eyeR * 680);
      z -= socket * 0.048;
      ao *= 1 - Math.min(0.68, socket * 0.72);
    }

    // Heavy gaunt brow ridge overhanging sockets
    if (z > 0.05 && y > 0.064 && y < 0.105) {
      const brow = Math.cos(Math.min(Math.PI * 0.5, Math.abs(x) * 12));
      z += brow * 0.02;
    }

    // Hollowed nasal cavity indentation under nose
    if (z > 0.09 && y > -0.005 && y < 0.04 && Math.abs(x) < 0.02) {
      z -= 0.01;
      ao *= 0.7;
    }

    // Taper smoothly toward chin
    if (y < -0.06 && z > -0.03) {
      x *= 0.7 + (y + 0.16) * 2.15;
    }

    pos.setXYZ(i, x, y, z);
    const c = THREE.MathUtils.clamp(ao, 0.34, 1.04);
    colors[i * 3] = c;
    colors[i * 3 + 1] = c * 0.99;
    colors[i * 3 + 2] = c * 0.96;
  }

  geo.setAttribute('color', new THREE.BufferAttribute(colors, 3));
  geo.computeVertexNormals();
  return geo;
}

function createTaperedLimbGeo(
  rTop: number,
  rMid: number,
  rBot: number,
  length: number,
  segRad = 12,
  grimeBottom = 0.72,
): THREE.BufferGeometry {
  const pts = [
    new THREE.Vector2(Math.max(0.008, rBot), -length),
    new THREE.Vector2(THREE.MathUtils.lerp(rBot, rMid, 0.55), -length * 0.72),
    new THREE.Vector2(rMid, -length * 0.44),
    new THREE.Vector2(THREE.MathUtils.lerp(rMid, rTop, 0.65), -length * 0.18),
    new THREE.Vector2(rTop, 0),
  ];
  const geo = new THREE.LatheGeometry(pts, segRad);
  applyVerticalGrime(geo, -length, 0, grimeBottom, 1.0);
  geo.computeVertexNormals();
  return geo;
}

function createTatteredTorsoGeo(ws: number, hs: number): THREE.BufferGeometry {
  const h = 0.58 * hs;
  const geo = new THREE.CylinderGeometry(0.215 * ws, 0.15 * ws, h, 16, 8);
  const pos = geo.attributes.position as THREE.BufferAttribute;
  for (let i = 0; i < pos.count; i++) {
    let x = pos.getX(i);
    let y = pos.getY(i);
    let z = pos.getZ(i);

    // Flatten torso naturally front-to-back & shape ribcage + hunched back
    z *= 0.64;
    const ny = y / (h * 0.5); // -1 bottom .. +1 top
    if (ny > 0.15) {
      // Broaden upper chest / shoulders and slope trapezius down from center
      x *= 1 + (ny - 0.15) * 0.24;
      if (z < 0) z *= 1.08 + (ny - 0.15) * 0.18; // hunched shoulder blades
      // Subtle collarbone & sternum definition on front
      if (z > 0.04 && ny > 0.55) {
        const sternum = Math.exp(-Math.pow(x / (0.04 * ws), 2));
        z -= sternum * 0.012;
      }
    } else {
      // Emaciated sunken abdomen
      const waist = Math.sin(((ny + 1) / 1.15) * Math.PI);
      x *= 0.96 - waist * 0.08;
      if (z > 0) z *= 0.92 - waist * 0.12;
    }
    pos.setXYZ(i, x, y, z);
  }
  applyVerticalGrime(geo, -h * 0.5, h * 0.5, 0.64, 1.02);
  geo.computeVertexNormals();
  return geo;
}

function createCoatTailGeo(ws: number, hs: number): THREE.BufferGeometry {
  const h = 0.44 * hs;
  const geo = new THREE.CylinderGeometry(
    0.185 * ws,
    0.258 * ws,
    h,
    18,
    5,
    true,
    0.42,
    Math.PI * 2 - 0.84,
  );
  const pos = geo.attributes.position as THREE.BufferAttribute;
  for (let i = 0; i < pos.count; i++) {
    const x = pos.getX(i);
    let y = pos.getY(i);
    let z = pos.getZ(i);
    const ang = Math.atan2(x, z);
    // Natural cloth drape pleats + jagged torn hem matching design sheet
    const pleat = 1 + Math.sin(ang * 7.0) * 0.055;
    if (y < -0.06 * hs) {
      const tear =
        Math.sin(ang * 5.0) * 0.052 +
        Math.cos(ang * 9.0 + 1.1) * 0.036 +
        Math.sin(ang * 13.0) * 0.018;
      y += tear * hs;
    }
    pos.setXYZ(i, x * pleat, y, z * 0.72 * pleat);
  }
  applyVerticalGrime(geo, -h * 0.55, h * 0.5, 0.46, 0.96);
  geo.computeVertexNormals();
  return geo;
}

function createCurvedHairStrandGeo(width: number, length: number, curl: number): THREE.BufferGeometry {
  const geo = new THREE.PlaneGeometry(width, length, 2, 5);
  const pos = geo.attributes.position as THREE.BufferAttribute;
  for (let i = 0; i < pos.count; i++) {
    const x = pos.getX(i);
    const y = pos.getY(i);
    const t = (length * 0.5 - y) / length; // 0 top .. 1 tip
    pos.setX(i, x * (1 - t * 0.65));
    pos.setZ(i, Math.sin(t * Math.PI * 0.9) * curl * -1 - t * t * curl * 0.4);
  }
  geo.translate(0, -length * 0.5, 0);
  geo.computeVertexNormals();
  return geo;
}

/**
 * High-detail sculpted zombie rig powered by the user's real CC BY 4.0 PBR textures
 * (veined necrotic skin, bloodshot milky eyes, matted hair, knit jersey, wool weave,
 * worn denim + normal maps) and faithful to the approved woodsman turnaround sheet.
 */
export function buildZombieRig(kind: ZombieKind, zombieId: number): ZombieRig {
  const stats = ZOMBIE_STATS[kind];
  const look = LOOK_BY_KIND[kind];
  const tex = loadZombieTextures();

  const ws = stats.widthScale;
  const hs = stats.heightScale;

  const group = new THREE.Group();
  const bodyPivot = new THREE.Group();
  group.add(bodyPivot);

  const disposables: Array<{ dispose: () => void }> = [];
  const tintedMats: THREE.MeshStandardMaterial[] = [];
  const baseColors: THREE.Color[] = [];
  const hitMeshes: THREE.Object3D[] = [];

  const trackGeo = <T extends THREE.BufferGeometry>(g: T): T => {
    disposables.push(g);
    return g;
  };

  const makeMat = (
    colorHex: string,
    opts: {
      map?: THREE.Texture;
      normalMap?: THREE.Texture;
      normalScale?: number;
      roughness?: number;
      metalness?: number;
      side?: THREE.Side;
      vertexColors?: boolean;
      envMapIntensity?: number;
    } = {},
  ) => {
    const m = new THREE.MeshStandardMaterial({
      color: new THREE.Color(colorHex),
      map: opts.map,
      normalMap: opts.normalMap,
      normalScale: new THREE.Vector2(opts.normalScale ?? 0.72, opts.normalScale ?? 0.72),
      roughness: opts.roughness ?? 0.92,
      metalness: opts.metalness ?? 0.02,
      side: opts.side ?? THREE.FrontSide,
      vertexColors: opts.vertexColors ?? false,
      envMapIntensity: opts.envMapIntensity ?? 0.3,
    });
    tintedMats.push(m);
    baseColors.push(m.color.clone());
    disposables.push(m);
    return m;
  };

  // Matte organic material tuning — avoids plastic/glossy AI look
  const skinMat = makeMat(look.skinTint, {
    map: tex.skin,
    normalMap: tex.skinNormal,
    normalScale: 1.05,
    roughness: 0.86,
    vertexColors: true,
    envMapIntensity: 0.25,
  });
  const limbSkinMat = makeMat(look.skinTint, {
    map: tex.skin,
    normalMap: tex.skinNormal,
    normalScale: 0.95,
    roughness: 0.87,
    envMapIntensity: 0.24,
  });
  const sweaterMat = makeMat(look.sweaterTint, {
    map: tex.jersey,
    normalMap: tex.jerseyNormal,
    normalScale: 0.82,
    roughness: 0.95,
    vertexColors: true,
    envMapIntensity: 0.22,
  });
  const sweaterSleeveMat = makeMat(look.sweaterTint, {
    map: tex.jersey,
    normalMap: tex.jerseyNormal,
    normalScale: 0.76,
    roughness: 0.95,
    envMapIntensity: 0.22,
  });
  const coatMat = makeMat(look.coatTint, {
    map: tex.weave,
    normalMap: tex.weaveNormal,
    normalScale: 0.9,
    roughness: 0.96,
    side: THREE.DoubleSide,
    vertexColors: true,
    envMapIntensity: 0.2,
  });
  const coatPlainMat = makeMat(look.coatTint, {
    map: tex.weave,
    normalMap: tex.weaveNormal,
    normalScale: 0.85,
    roughness: 0.96,
    side: THREE.DoubleSide,
    envMapIntensity: 0.2,
  });
  const pantsMat = makeMat(look.pantsTint, {
    map: tex.denim,
    normalMap: tex.denimNormal,
    normalScale: 0.82,
    roughness: 0.94,
    vertexColors: true,
    envMapIntensity: 0.22,
  });
  const scarfMat = makeMat(look.scarfTint, {
    map: tex.weave,
    normalMap: tex.weaveNormal,
    normalScale: 0.72,
    roughness: 0.97,
    side: THREE.DoubleSide,
    envMapIntensity: 0.2,
  });
  const hairMat = makeMat(look.hairTint, {
    map: tex.hair,
    normalMap: tex.hairNormal,
    normalScale: 0.9,
    roughness: 0.91,
    side: THREE.DoubleSide,
    envMapIntensity: 0.2,
  });
  const bootMat = makeMat('#29211c', { roughness: 0.89, metalness: 0.05, envMapIntensity: 0.28 });
  const soleMat = makeMat('#171412', { roughness: 0.97, metalness: 0.01, envMapIntensity: 0.16 });
  const brassBuckleMat = makeMat('#7d633b', { roughness: 0.56, metalness: 0.72, envMapIntensity: 0.45 });
  const toothMat = makeMat('#b8ae93', { roughness: 0.72, envMapIntensity: 0.3 });
  const mouthDarkMat = makeMat('#171010', { roughness: 0.98, envMapIntensity: 0.08 });
  const socketRimMat = makeMat('#393d3a', { roughness: 0.92, envMapIntensity: 0.12 });

  // Bloodshot milky eyes (mapped directly from user's zombie eye texture, no glowing neon)
  const eyeMat = new THREE.MeshStandardMaterial({
    map: tex.eye,
    color: new THREE.Color('#dad5c5'),
    roughness: 0.26,
    metalness: 0.04,
    envMapIntensity: 0.55,
  });
  disposables.push(eyeMat);

  const registerHit = (mesh: THREE.Mesh, isHead: boolean) => {
    mesh.castShadow = true;
    mesh.receiveShadow = true;
    mesh.userData.zombieId = zombieId;
    mesh.userData.isHead = isHead;
    hitMeshes.push(mesh);
    return mesh;
  };

  // ---------------- PELVIS & TORSO ----------------
  const hipY = 0.88 * hs;
  const pelvisGeo = trackGeo(new THREE.SphereGeometry(0.166 * ws, 14, 12));
  applyVerticalGrime(pelvisGeo, -0.16 * ws, 0.16 * ws, 0.68, 0.96);
  const pelvis = registerHit(new THREE.Mesh(pelvisGeo, pantsMat), false);
  pelvis.position.set(0, hipY, 0);
  pelvis.scale.set(1.06, 0.76, 0.72);
  bodyPivot.add(pelvis);

  const torsoBase = new THREE.Group();
  torsoBase.position.set(0, hipY + 0.055 * hs, 0);
  torsoBase.rotation.x = look.hunch;
  torsoBase.rotation.z = look.shoulderDrop * 0.45;
  bodyPivot.add(torsoBase);

  const chestMesh = registerHit(
    new THREE.Mesh(trackGeo(createTatteredTorsoGeo(ws, hs)), sweaterMat),
    false,
  );
  chestMesh.position.set(0, 0.285 * hs, 0);
  torsoBase.add(chestMesh);

  // Subtle ribbed sweater cuff & exposed collar hem
  const sweaterCollar = new THREE.Mesh(
    trackGeo(new THREE.TorusGeometry(0.095 * ws, 0.022, 7, 14)),
    sweaterSleeveMat,
  );
  sweaterCollar.rotation.x = Math.PI * 0.5 + 0.14;
  sweaterCollar.position.set(0, 0.555 * hs, 0.01);
  torsoBase.add(sweaterCollar);

  // Weathered woodsman coat + folded lapels + torn jagged skirts + worn belt
  if (look.hasCoat) {
    const coatShellGeo = trackGeo(
      new THREE.CylinderGeometry(
        0.23 * ws,
        0.194 * ws,
        0.55 * hs,
        16,
        3,
        true,
        0.48,
        Math.PI * 2 - 0.96,
      ),
    );
    applyVerticalGrime(coatShellGeo, -0.28 * hs, 0.28 * hs, 0.68, 1.0);
    const coatBack = registerHit(new THREE.Mesh(coatShellGeo, coatMat), false);
    coatBack.position.set(0, 0.28 * hs, -0.004);
    coatBack.scale.set(1, 1, 0.72);
    torsoBase.add(coatBack);

    const tails = new THREE.Mesh(trackGeo(createCoatTailGeo(ws, hs)), coatMat);
    tails.position.set(0, -0.1 * hs, -0.004);
    tails.castShadow = true;
    torsoBase.add(tails);

    // Coat lapels & folded upturned collar flaps
    const lapelGeo = trackGeo(new THREE.BoxGeometry(0.088 * ws, 0.36 * hs, 0.026 * ws));
    for (const side of [-1, 1] as const) {
      const lapel = new THREE.Mesh(lapelGeo, coatPlainMat);
      lapel.position.set(side * 0.095 * ws, 0.37 * hs, 0.125 * ws);
      lapel.rotation.set(-0.08, side * -0.34, side * 0.21);
      lapel.castShadow = true;
      torsoBase.add(lapel);

      const collarFlap = new THREE.Mesh(
        trackGeo(new THREE.BoxGeometry(0.11 * ws, 0.095 * hs, 0.026 * ws)),
        coatPlainMat,
      );
      collarFlap.position.set(side * 0.095 * ws, 0.56 * hs, 0.055 * ws);
      collarFlap.rotation.set(0.35, side * -0.55, side * -0.18);
      torsoBase.add(collarFlap);
    }

    // Back collar arch
    const backCollar = new THREE.Mesh(
      trackGeo(new THREE.TorusGeometry(0.132 * ws, 0.028 * ws, 7, 14, Math.PI * 1.15)),
      coatPlainMat,
    );
    backCollar.position.set(0, 0.56 * hs, -0.01 * ws);
    backCollar.rotation.set(Math.PI * 0.5 + 0.18, 0, Math.PI * 0.92);
    torsoBase.add(backCollar);

    // Simple worn leather belt + tarnished brass buckle (one clean ordinary detail)
    const belt = new THREE.Mesh(
      trackGeo(new THREE.TorusGeometry(0.158 * ws, 0.018, 8, 18)),
      bootMat,
    );
    belt.rotation.x = Math.PI * 0.5;
    belt.scale.set(1.06, 0.69, 1);
    belt.position.set(0, 0.03 * hs, 0);
    torsoBase.add(belt);
    const buckle = new THREE.Mesh(
      trackGeo(new THREE.BoxGeometry(0.044 * ws, 0.038 * hs, 0.014)),
      brassBuckleMat,
    );
    buckle.position.set(0, 0.03 * hs, 0.112 * ws);
    torsoBase.add(buckle);
  }

  // Frayed dried-crimson flannel scarf + knot + dual split fluttering tails
  const scarfRing = new THREE.Mesh(
    trackGeo(new THREE.TorusGeometry(0.115 * ws, 0.038, 9, 16)),
    scarfMat,
  );
  scarfRing.position.set(0, 0.565 * hs, 0.012);
  scarfRing.rotation.set(Math.PI * 0.5 + 0.14, 0.08, -0.08);
  scarfRing.castShadow = true;
  torsoBase.add(scarfRing);

  const scarfKnot = new THREE.Mesh(
    trackGeo(new THREE.SphereGeometry(0.042 * ws, 8, 7)),
    scarfMat,
  );
  scarfKnot.scale.set(1.15, 0.9, 0.85);
  scarfKnot.position.set(0.04 * ws, 0.53 * hs, 0.115 * ws);
  torsoBase.add(scarfKnot);

  const shortFrontTail = new THREE.Mesh(
    trackGeo(createCurvedHairStrandGeo(0.072 * ws, 0.24 * hs, -0.025)),
    scarfMat,
  );
  shortFrontTail.position.set(0.042 * ws, 0.525 * hs, 0.128 * ws);
  shortFrontTail.rotation.set(-0.08, 0.1, -0.08);
  torsoBase.add(shortFrontTail);

  const scarfTail = new THREE.Group();
  scarfTail.position.set(-0.092 * ws, 0.55 * hs, -0.068 * ws);
  const tailGeo = trackGeo(new THREE.BoxGeometry(0.098 * ws, 0.56 * hs, 0.014));
  const tp = tailGeo.attributes.position as THREE.BufferAttribute;
  for (let i = 0; i < tp.count; i++) {
    const ty = tp.getY(i);
    const f = (0.28 * hs - ty) / (0.56 * hs);
    tp.setX(i, tp.getX(i) * (1 - f * 0.28) + Math.sin(f * 4.2) * 0.04);
    tp.setZ(i, tp.getZ(i) + f * 0.12 + Math.cos(f * 3.1) * 0.025);
  }
  tailGeo.translate(0, -0.26 * hs, 0);
  tailGeo.computeVertexNormals();
  const tailMesh = new THREE.Mesh(tailGeo, scarfMat);
  tailMesh.castShadow = true;
  scarfTail.add(tailMesh);
  scarfTail.rotation.set(0.32, 0.22, 0.24);
  torsoBase.add(scarfTail);

  // ---------------- CROOKED NECK & SCULPTED HEAD ----------------
  const neckGeo = trackGeo(createTaperedLimbGeo(0.064 * ws, 0.056 * ws, 0.078 * ws, 0.15 * hs, 12, 0.65));
  const neck = registerHit(new THREE.Mesh(neckGeo, skinMat), true);
  neck.position.set(0, 0.68 * hs, 0.02);
  neck.rotation.set(0.18, 0, look.headTilt * 0.32);
  torsoBase.add(neck);

  // Visible neck tendon cord on opposite side of tilt
  const tendon = new THREE.Mesh(
    trackGeo(new THREE.CylinderGeometry(0.01 * ws, 0.012 * ws, 0.12 * hs, 6)),
    limbSkinMat,
  );
  tendon.position.set(-0.045 * ws, 0.63 * hs, 0.055 * ws);
  tendon.rotation.set(0.24, 0, -0.24);
  torsoBase.add(tendon);

  const headGroup = new THREE.Group();
  headGroup.position.set(0.014 * ws, 0.725 * hs, 0.052 * ws);
  headGroup.rotation.set(0.11, 0, look.headTilt);
  torsoBase.add(headGroup);

  const skull = registerHit(new THREE.Mesh(trackGeo(createSculptedHeadGeo()), skinMat), true);
  skull.scale.setScalar(ws * 0.98);
  skull.position.set(0, 0.11 * hs, 0);
  headGroup.add(skull);

  // Asymmetrical ears
  const earGeo = trackGeo(new THREE.SphereGeometry(0.028 * ws, 8, 7));
  for (const side of [-1, 1] as const) {
    const ear = new THREE.Mesh(earGeo, limbSkinMat);
    ear.scale.set(0.45, 1.25, 0.75);
    ear.position.set(side * 0.126 * ws, 0.105 * hs + (side === 1 ? -0.006 : 0), -0.012 * ws);
    ear.rotation.z = side * -0.15;
    headGroup.add(ear);
  }

  // Sculpted gaunt nose bridge & dark nostrils
  const nose = new THREE.Mesh(
    trackGeo(new THREE.ConeGeometry(0.024 * ws, 0.075 * hs, 6)),
    limbSkinMat,
  );
  nose.position.set(0.003, 0.092 * hs, 0.138 * ws);
  nose.rotation.set(Math.PI * 0.56, 0, 0.08);
  headGroup.add(nose);
  const nostril = new THREE.Mesh(
    trackGeo(new THREE.BoxGeometry(0.022 * ws, 0.012 * hs, 0.012 * ws)),
    mouthDarkMat,
  );
  nostril.position.set(0.002, 0.076 * hs, 0.128 * ws);
  headGroup.add(nostril);

  // Dark bruised orbital rims & bloodshot milky eyes recessed inside sockets
  const eyeGeo = trackGeo(new THREE.SphereGeometry(0.027 * ws, 10, 8));
  const rimGeo = trackGeo(new THREE.TorusGeometry(0.028 * ws, 0.007 * ws, 6, 12));
  for (const side of [-1, 1] as const) {
    const rim = new THREE.Mesh(rimGeo, socketRimMat);
    rim.position.set(side * 0.05 * ws, 0.132 * hs, 0.114 * ws);
    rim.rotation.y = side * 0.18;
    headGroup.add(rim);

    const eye = new THREE.Mesh(eyeGeo, eyeMat);
    eye.position.set(side * 0.05 * ws, 0.132 * hs, 0.108 * ws);
    eye.rotation.y = Math.PI * 0.5;
    headGroup.add(eye);
  }

  // Slack parted jaw with dark oral cavity & irregular bone-colored teeth
  const jawGroup = new THREE.Group();
  jawGroup.position.set(0, 0.055 * hs, 0.03 * ws);
  headGroup.add(jawGroup);
  const mouthVoid = new THREE.Mesh(
    trackGeo(new THREE.BoxGeometry(0.088 * ws, 0.056 * hs, 0.062 * ws)),
    mouthDarkMat,
  );
  mouthVoid.position.set(0, -0.022 * hs, 0.078 * ws);
  jawGroup.add(mouthVoid);
  // Individual upper teeth (irregular spacing reads much scarier than a solid white bar)
  const toothGeo = trackGeo(new THREE.BoxGeometry(0.011 * ws, 0.016 * hs, 0.012 * ws));
  for (let t = -2; t <= 2; t++) {
    if (t === 1 && zombieId % 2 === 0) continue; // missing tooth gap
    const tooth = new THREE.Mesh(toothGeo, toothMat);
    tooth.position.set(t * 0.014 * ws, -0.004 * hs + (t % 2) * 0.002, 0.106 * ws);
    tooth.rotation.z = (t % 2 === 0 ? 1 : -1) * 0.09;
    jawGroup.add(tooth);
  }
  const chin = new THREE.Mesh(
    trackGeo(new THREE.SphereGeometry(0.07 * ws, 10, 8)),
    limbSkinMat,
  );
  chin.scale.set(0.92, 0.65, 1.04);
  chin.position.set(0, -0.058 * hs, 0.054 * ws);
  jawGroup.add(chin);
  jawGroup.rotation.x = 0.26;

  // Organic matted hair cap + curved hair strands hugging skull/nape
  if (!look.baldPatch || zombieId % 3 !== 0) {
    const hairCap = new THREE.Mesh(
      trackGeo(new THREE.SphereGeometry(0.155 * ws, 16, 12, 0, Math.PI * 2, 0, Math.PI * 0.6)),
      hairMat,
    );
    hairCap.scale.set(0.87, 1.06, 1.02);
    hairCap.position.set(0, 0.136 * hs, -0.018 * ws);
    hairCap.rotation.x = -0.22;
    hairCap.castShadow = true;
    headGroup.add(hairCap);
  }

  if (look.longHair) {
    const strandCount = 7;
    for (let s = 0; s < strandCount; s++) {
      const ang = ((s - (strandCount - 1) * 0.5) / strandCount) * 2.55;
      const len = (0.3 + (s % 3) * 0.08) * hs;
      const strand = new THREE.Mesh(
        trackGeo(createCurvedHairStrandGeo(0.056 * ws, len, 0.04)),
        hairMat,
      );
      strand.position.set(Math.sin(ang) * 0.122 * ws, 0.175 * hs, -Math.cos(ang) * 0.106 * ws);
      strand.rotation.set(0.18, ang, (s % 2 === 0 ? 1 : -1) * 0.08);
      strand.castShadow = true;
      headGroup.add(strand);
    }
  } else {
    // Sparse wispy hair tufts around temples
    for (const side of [-1, 1] as const) {
      const tuft = new THREE.Mesh(
        trackGeo(createCurvedHairStrandGeo(0.042 * ws, 0.095 * hs, 0.018)),
        hairMat,
      );
      tuft.position.set(side * 0.118 * ws, 0.17 * hs, 0.01 * ws);
      tuft.rotation.set(0.08, side * 1.1, side * -0.15);
      headGroup.add(tuft);
    }
  }

  // Towering curved stag antler crown + tattered crimson cloth for Hollow Warden mini-boss
  if (kind === 'boss') {
    const antlerMat = makeMat('#3a2e26', { roughness: 0.92, envMapIntensity: 0.22 });
    const addAntler = (side: -1 | 1) => {
      const curve = new THREE.CatmullRomCurve3([
        new THREE.Vector3(side * 0.08, 0.24 * hs, -0.02),
        new THREE.Vector3(side * 0.22, 0.42 * hs, -0.05),
        new THREE.Vector3(side * 0.34, 0.62 * hs, 0.02),
        new THREE.Vector3(side * 0.28, 0.8 * hs, -0.06),
      ]);
      const mainBeam = new THREE.Mesh(
        trackGeo(new THREE.TubeGeometry(curve, 14, 0.022, 7, false)),
        antlerMat,
      );
      mainBeam.castShadow = true;
      headGroup.add(mainBeam);

      const tine1 = new THREE.Mesh(
        trackGeo(new THREE.CylinderGeometry(0.008, 0.02, 0.32, 6)),
        antlerMat,
      );
      tine1.position.set(side * 0.28, 0.49 * hs, 0.09);
      tine1.rotation.set(0.68, 0, side * -0.22);
      headGroup.add(tine1);

      const tine2 = new THREE.Mesh(
        trackGeo(new THREE.CylinderGeometry(0.007, 0.018, 0.28, 6)),
        antlerMat,
      );
      tine2.position.set(side * 0.39, 0.68 * hs, 0.04);
      tine2.rotation.set(0.18, 0, side * -0.58);
      headGroup.add(tine2);

      // Hanging tattered crimson shred tied to right antler
      if (side === 1) {
        const shred = new THREE.Mesh(
          trackGeo(createCurvedHairStrandGeo(0.06, 0.42, -0.05)),
          scarfMat,
        );
        shred.position.set(0.24, 0.43 * hs, -0.02);
        shred.rotation.set(0.15, 0.4, 0.22);
        headGroup.add(shred);
      }
    };
    addAntler(-1);
    addAntler(1);
  }

  // ---------------- ASYMMETRICAL ARMS, CUFFS & 5-FINGERED GAUNT HANDS ----------------
  const sleeveMat = look.hasCoat ? coatPlainMat : sweaterSleeveMat;
  const buildArm = (side: -1 | 1) => {
    const pivot = new THREE.Group();
    const yDrop = side === 1 ? look.shoulderDrop : 0;
    pivot.position.set(side * 0.238 * ws, 0.515 * hs + yDrop, 0);
    torsoBase.add(pivot);

    const shoulder = new THREE.Mesh(
      trackGeo(new THREE.SphereGeometry(0.072 * ws, 11, 9)),
      sleeveMat,
    );
    shoulder.scale.set(0.95, 1.05, 0.9);
    shoulder.castShadow = true;
    pivot.add(shoulder);

    const upper = registerHit(
      new THREE.Mesh(
        trackGeo(createTaperedLimbGeo(0.066 * ws, 0.056 * ws, 0.049 * ws, 0.305 * hs, 10)),
        sleeveMat,
      ),
      false,
    );
    pivot.add(upper);

    const forePivot = new THREE.Group();
    forePivot.position.set(0, -0.295 * hs, 0);
    forePivot.rotation.x = -0.34;
    pivot.add(forePivot);

    const fore = registerHit(
      new THREE.Mesh(
        trackGeo(createTaperedLimbGeo(0.052 * ws, 0.044 * ws, 0.036 * ws, 0.28 * hs, 10)),
        sleeveMat,
      ),
      false,
    );
    forePivot.add(fore);

    // Inner knit sweater cuff peeking out of coat sleeve
    if (look.hasCoat) {
      const cuff = new THREE.Mesh(
        trackGeo(new THREE.CylinderGeometry(0.037 * ws, 0.034 * ws, 0.045 * hs, 9)),
        sweaterSleeveMat,
      );
      cuff.position.y = -0.275 * hs;
      forePivot.add(cuff);
    }

    // Gaunt wrist + sculpted palm + strictly 5 bony fingers (4 fingers + 1 opposable thumb)
    const handGroup = new THREE.Group();
    handGroup.position.set(0, -0.295 * hs, 0);
    forePivot.add(handGroup);

    const wrist = new THREE.Mesh(
      trackGeo(new THREE.CylinderGeometry(0.028 * ws, 0.024 * ws, 0.04 * hs, 8)),
      limbSkinMat,
    );
    handGroup.add(wrist);

    const palm = new THREE.Mesh(
      trackGeo(new THREE.BoxGeometry(0.064 * ws, 0.088 * hs, 0.026 * ws)),
      limbSkinMat,
    );
    palm.position.set(0, -0.048 * hs, 0);
    palm.castShadow = true;
    handGroup.add(palm);

    const fingerGeo = trackGeo(new THREE.CylinderGeometry(0.005 * ws, 0.009 * ws, 0.076 * hs, 6));
    const fingerLen = [0.88, 1.04, 1.0, 0.8];
    for (let f = 0; f < 4; f++) {
      const fx = ((f - 1.5) / 1.5) * 0.025 * ws;
      const fg = new THREE.Mesh(fingerGeo, limbSkinMat);
      fg.scale.y = fingerLen[f];
      fg.position.set(fx, -0.114 * hs, 0.008);
      fg.rotation.x = 0.28 + (f % 2) * 0.14;
      fg.rotation.z = fx * -2.4;
      handGroup.add(fg);
    }
    const thumb = new THREE.Mesh(fingerGeo, limbSkinMat);
    thumb.scale.set(1.08, 0.72, 1.08);
    thumb.position.set(side * -0.038 * ws, -0.048 * hs, 0.018);
    thumb.rotation.set(0.35, 0, side * 0.68);
    handGroup.add(thumb);

    return pivot;
  };
  const leftArm = buildArm(-1);
  const rightArm = buildArm(1);

  // ---------------- LEGS (DAMAGED TORN RIGHT KNEE) & LACE-UP WORK BOOTS ----------------
  const buildLeg = (side: -1 | 1, damaged: boolean) => {
    const hip = new THREE.Group();
    hip.position.set(side * 0.1 * ws, hipY, 0);
    bodyPivot.add(hip);

    const thigh = registerHit(
      new THREE.Mesh(
        trackGeo(createTaperedLimbGeo(0.088 * ws, 0.072 * ws, 0.062 * ws, 0.42 * hs, 11, 0.62)),
        pantsMat,
      ),
      false,
    );
    hip.add(thigh);

    const knee = new THREE.Group();
    knee.position.set(0, -0.41 * hs, 0);
    knee.rotation.x = damaged ? 0.28 : 0.08;
    knee.rotation.z = damaged ? -0.11 * side : 0;
    hip.add(knee);

    if (damaged) {
      // Torn jagged knee opening exposing grey-green gaunt shin
      const kneeCap = new THREE.Mesh(
        trackGeo(new THREE.SphereGeometry(0.056 * ws, 9, 8)),
        limbSkinMat,
      );
      kneeCap.scale.set(0.85, 0.9, 0.75);
      kneeCap.position.set(0, -0.02 * hs, 0.032 * ws);
      knee.add(kneeCap);

      const upperCalf = registerHit(
        new THREE.Mesh(
          trackGeo(createTaperedLimbGeo(0.064 * ws, 0.056 * ws, 0.052 * ws, 0.22 * hs, 10, 0.54)),
          pantsMat,
        ),
        false,
      );
      knee.add(upperCalf);

      const bareShin = new THREE.Mesh(
        trackGeo(createTaperedLimbGeo(0.042 * ws, 0.036 * ws, 0.033 * ws, 0.18 * hs, 9, 0.76)),
        limbSkinMat,
      );
      bareShin.position.y = -0.2 * hs;
      bareShin.castShadow = true;
      knee.add(bareShin);
    } else {
      const calf = registerHit(
        new THREE.Mesh(
          trackGeo(createTaperedLimbGeo(0.064 * ws, 0.054 * ws, 0.048 * ws, 0.36 * hs, 10, 0.52)),
          pantsMat,
        ),
        false,
      );
      knee.add(calf);
    }

    // Detailed heavy lace-up work boot (shaft + ankle cuff + rounded toe + heel + lug sole)
    const bootShaft = new THREE.Mesh(
      trackGeo(new THREE.CylinderGeometry(0.052 * ws, 0.056 * ws, 0.14 * hs, 10)),
      bootMat,
    );
    bootShaft.position.set(0, -0.375 * hs, 0.006);
    bootShaft.castShadow = true;
    knee.add(bootShaft);

    const bootCuff = new THREE.Mesh(
      trackGeo(new THREE.TorusGeometry(0.052 * ws, 0.011 * ws, 6, 12)),
      bootMat,
    );
    bootCuff.rotation.x = Math.PI * 0.5;
    bootCuff.position.set(0, -0.305 * hs, 0.006);
    knee.add(bootCuff);

    const vamp = new THREE.Mesh(
      trackGeo(new THREE.SphereGeometry(0.058 * ws, 10, 8)),
      bootMat,
    );
    vamp.scale.set(0.95, 0.68, 1.48);
    vamp.position.set(0, -0.432 * hs, 0.072 * ws);
    vamp.rotation.y = damaged ? 0.2 * side : 0;
    vamp.castShadow = true;
    knee.add(vamp);

    const sole = new THREE.Mesh(
      trackGeo(new THREE.BoxGeometry(0.106 * ws, 0.026 * hs, 0.228 * ws)),
      soleMat,
    );
    sole.position.set(0, -0.464 * hs, 0.055 * ws);
    sole.rotation.y = damaged ? 0.2 * side : 0;
    sole.castShadow = true;
    knee.add(sole);

    return { hip, knee };
  };
  const left = buildLeg(-1, false);
  const right = buildLeg(1, true);

  return {
    group,
    bodyPivot,
    headGroup,
    jawGroup,
    scarfTail,
    leftArm,
    rightArm,
    leftLeg: left.hip,
    rightLeg: right.hip,
    leftKnee: left.knee,
    rightKnee: right.knee,
    hitMeshes,
    tintedMats,
    baseColors,
    eyeMat,
    torsoScaleTarget: (s: number) => {
      chestMesh.scale.set(1 + (s - 1) * 0.55, 1, s);
    },
    dispose: () => {
      disposables.forEach((d) => d.dispose());
    },
  };
}
