import * as THREE from 'three';

/**
 * Soft storybook procedural creature part builders inspired by Creatures_c8ec02b3.cs.
 * Uses a single shared matte MeshStandardMaterial (vertexColors or per-material palette)
 * with zero external models.
 */
export interface CreatureMaterialBank {
  coatMat: (hex: string, rough?: number) => THREE.MeshStandardMaterial;
  emissiveGlowMat: THREE.MeshBasicMaterial;
  dispose: () => void;
}

export function createCreatureMaterialBank(): CreatureMaterialBank {
  const mats = new Map<string, THREE.MeshStandardMaterial>();
  const emissiveGlowMat = new THREE.MeshBasicMaterial({
    color: new THREE.Color(1.85, 2.2, 0.95),
    toneMapped: false,
    transparent: true,
    opacity: 0.92,
    blending: THREE.AdditiveBlending,
    depthWrite: false,
  });

  const coatMat = (hex: string, rough = 0.88): THREE.MeshStandardMaterial => {
    const key = `${hex}_${rough}`;
    let m = mats.get(key);
    if (!m) {
      m = new THREE.MeshStandardMaterial({
        color: new THREE.Color(hex),
        roughness: rough,
        metalness: 0.0,
      });
      mats.set(key, m);
    }
    return m;
  };

  return {
    coatMat,
    emissiveGlowMat,
    dispose: () => {
      mats.forEach((m) => m.dispose());
      mats.clear();
      emissiveGlowMat.dispose();
    },
  };
}

// Reusable shared primitives (tiny segment counts for smooth silhouettes at low tri cost!)
export interface SharedCreatureGeos {
  sphere: THREE.SphereGeometry;
  cone: THREE.ConeGeometry;
  wing: THREE.PlaneGeometry;
  bone: THREE.CylinderGeometry;
  dispose: () => void;
}

export function createSharedCreatureGeos(): SharedCreatureGeos {
  const sphere = new THREE.SphereGeometry(0.5, 9, 7);
  const cone = new THREE.ConeGeometry(0.5, 1.0, 7);
  const wing = new THREE.PlaneGeometry(1, 1, 1, 1);
  wing.translate(0.5, 0, 0);
  const bone = new THREE.CylinderGeometry(0.7, 0.48, 1.0, 6);
  bone.translate(0, -0.5, 0);
  return {
    sphere,
    cone,
    wing,
    bone,
    dispose: () => {
      sphere.dispose();
      cone.dispose();
      wing.dispose();
      bone.dispose();
    },
  };
}

function partBall(
  parent: THREE.Object3D,
  geo: THREE.BufferGeometry,
  mat: THREE.Material,
  x: number,
  y: number,
  z: number,
  sx: number,
  sy: number,
  sz: number,
  rx = 0,
  ry = 0,
  rz = 0,
): THREE.Mesh {
  const m = new THREE.Mesh(geo, mat);
  m.position.set(x, y, z);
  m.scale.set(sx, sy, sz);
  if (rx || ry || rz) m.rotation.set(rx, ry, rz);
  parent.add(m);
  return m;
}

export function buildDeerGroup(
  geos: SharedCreatureGeos,
  bank: CreatureMaterialBank,
  isStag: boolean,
  variant: number,
): { root: THREE.Group; torso: THREE.Group; neck: THREE.Group; head: THREE.Group; legs: Array<{ thigh: THREE.Mesh; shin: THREE.Mesh; hoof: THREE.Mesh }> } {
  const root = new THREE.Group();
  const coatHex = variant > 0.5 ? '#875a42' : '#9c6644';
  const coat = bank.coatMat(coatHex, 0.9);
  const belly = bank.coatMat('#d4b48c', 0.92);
  const dark = bank.coatMat('#2e2021', 0.85);
  const horn = bank.coatMat('#a0845e', 0.78);
  const shank = bank.coatMat('#6c4836', 0.9);

  const torso = new THREE.Group();
  torso.position.set(0, 0.94, 0);
  partBall(torso, geos.sphere, coat, 0, 0.02, 0.24, 0.42, 0.52, 0.56, -0.1);
  partBall(torso, geos.sphere, coat, 0, 0.03, -0.02, 0.4, 0.44, 0.72);
  partBall(torso, geos.sphere, coat, 0, 0.05, -0.3, 0.42, 0.49, 0.52, 0.14);
  partBall(torso, geos.sphere, belly, 0, -0.11, 0.02, 0.3, 0.24, 0.6);
  partBall(torso, geos.sphere, belly, 0, 0.09, -0.52, 0.26, 0.3, 0.14);
  partBall(torso, geos.sphere, shank, 0, 0.2, -0.55, 0.09, 0.18, 0.1, -0.52);
  root.add(torso);

  const neck = new THREE.Group();
  neck.position.set(0, 0.12, 0.42);
  partBall(neck, geos.sphere, coat, 0, 0.18, 0, 0.22, 0.56, 0.22);
  partBall(neck, geos.sphere, belly, 0, 0.18, 0.06, 0.11, 0.36, 0.09);
  torso.add(neck);

  const head = new THREE.Group();
  head.position.set(0, 0.46, 0);
  partBall(head, geos.sphere, coat, 0, 0.03, 0.07, 0.16, 0.17, 0.22);
  partBall(head, geos.sphere, coat, 0, -0.005, 0.19, 0.1, 0.1, 0.2, 0.14);
  partBall(head, geos.sphere, belly, 0, -0.02, 0.265, 0.085, 0.075, 0.09);
  partBall(head, geos.sphere, dark, 0, 0, 0.305, 0.05, 0.045, 0.035);
  for (const s of [-1, 1]) {
    partBall(head, geos.sphere, dark, s * 0.062, 0.065, 0.125, 0.03, 0.034, 0.03);
    partBall(head, geos.sphere, coat, s * 0.12, 0.14, 0, 0.075, 0.17, 0.035, -0.21, 0, -s * 0.72);
    if (isStag) {
      partBall(head, geos.cone, horn, s * 0.14, 0.3, 0.0, 0.045, 0.36, 0.045, -0.1, 0, -s * 0.45);
      partBall(head, geos.cone, horn, s * 0.22, 0.44, 0.05, 0.035, 0.24, 0.035, 0.35, 0, -s * 0.2);
      partBall(head, geos.cone, horn, s * 0.12, 0.3, 0.11, 0.028, 0.16, 0.028, 0.7, 0, -s * 0.2);
    }
  }
  neck.add(head);

  const legs: Array<{ thigh: THREE.Mesh; shin: THREE.Mesh; hoof: THREE.Mesh }> = [];
  for (let i = 0; i < 4; i++) {
    const thigh = new THREE.Mesh(geos.bone, coat);
    const shin = new THREE.Mesh(geos.bone, shank);
    const hoof = new THREE.Mesh(geos.sphere, dark);
    hoof.scale.set(0.065, 0.06, 0.085);
    root.add(thigh, shin, hoof);
    legs.push({ thigh, shin, hoof });
  }
  return { root, torso, neck, head, legs };
}

export function buildFoxGroup(
  geos: SharedCreatureGeos,
  bank: CreatureMaterialBank,
): { root: THREE.Group; torso: THREE.Group; neck: THREE.Group; head: THREE.Group; tail: THREE.Group; legs: Array<{ thigh: THREE.Mesh; shin: THREE.Mesh; hoof: THREE.Mesh }> } {
  const root = new THREE.Group();
  const coat = bank.coatMat('#dc6c2c', 0.9);
  const belly = bank.coatMat('#f2e0cc', 0.94);
  const dark = bank.coatMat('#331f1d', 0.85);

  const torso = new THREE.Group();
  torso.position.set(0, 0.37, 0);
  partBall(torso, geos.sphere, coat, 0, 0.01, 0.15, 0.23, 0.25, 0.34);
  partBall(torso, geos.sphere, coat, 0, 0.01, -0.06, 0.2, 0.22, 0.44);
  partBall(torso, geos.sphere, coat, 0, 0.02, -0.19, 0.22, 0.24, 0.28);
  partBall(torso, geos.sphere, belly, 0, -0.06, 0.17, 0.16, 0.16, 0.26);
  root.add(torso);

  const neck = new THREE.Group();
  neck.position.set(0, 0.07, 0.26);
  torso.add(neck);

  const head = new THREE.Group();
  head.position.set(0, 0.07, 0.05);
  partBall(head, geos.sphere, coat, 0, 0.03, 0.04, 0.17, 0.15, 0.16);
  partBall(head, geos.sphere, belly, 0, -0.012, 0.1, 0.13, 0.085, 0.1);
  partBall(head, geos.cone, coat, 0, 0.005, 0.16, 0.09, 0.15, 0.09, Math.PI * 0.5);
  partBall(head, geos.sphere, dark, 0, 0.008, 0.235, 0.032, 0.03, 0.03);
  for (const s of [-1, 1]) {
    partBall(head, geos.sphere, dark, s * 0.045, 0.055, 0.105, 0.022, 0.022, 0.02);
    partBall(head, geos.cone, coat, s * 0.055, 0.13, 0.02, 0.065, 0.12, 0.045, -0.1, 0, -s * 0.28);
  }
  neck.add(head);

  const tail = new THREE.Group();
  tail.position.set(0, 0.02, -0.27);
  partBall(tail, geos.sphere, coat, 0, 0, -0.14, 0.15, 0.15, 0.34);
  partBall(tail, geos.sphere, coat, 0, 0.01, -0.31, 0.14, 0.14, 0.26);
  partBall(tail, geos.sphere, belly, 0, 0.02, -0.43, 0.09, 0.09, 0.15);
  torso.add(tail);

  const legs: Array<{ thigh: THREE.Mesh; shin: THREE.Mesh; hoof: THREE.Mesh }> = [];
  for (let i = 0; i < 4; i++) {
    const thigh = new THREE.Mesh(geos.bone, coat);
    const shin = new THREE.Mesh(geos.bone, dark);
    const hoof = new THREE.Mesh(geos.sphere, dark);
    hoof.scale.set(0.042, 0.04, 0.055);
    root.add(thigh, shin, hoof);
    legs.push({ thigh, shin, hoof });
  }
  return { root, torso, neck, head, tail, legs };
}

export function buildRabbitGroup(
  geos: SharedCreatureGeos,
  bank: CreatureMaterialBank,
  variant: number,
): { root: THREE.Group; body: THREE.Group; head: THREE.Group } {
  const root = new THREE.Group();
  const coat = bank.coatMat(variant > 0.5 ? '#c4b8b0' : '#9c7d66', 0.94);
  const belly = bank.coatMat('#e6d8c8', 0.96);
  const dark = bank.coatMat('#22181a', 0.8);

  const body = new THREE.Group();
  partBall(body, geos.sphere, coat, 0, 0.13, -0.04, 0.2, 0.22, 0.27, -0.24);
  partBall(body, geos.sphere, coat, 0, 0.14, 0.09, 0.16, 0.18, 0.17);
  partBall(body, geos.sphere, belly, 0, 0.09, 0.06, 0.12, 0.11, 0.18);
  partBall(body, geos.sphere, belly, 0, 0.15, -0.17, 0.09, 0.09, 0.08);
  for (const s of [-1, 1]) {
    partBall(body, geos.sphere, coat, s * 0.078, 0.045, -0.04, 0.07, 0.085, 0.19);
    partBall(body, geos.sphere, coat, s * 0.045, 0.025, 0.13, 0.048, 0.06, 0.09);
  }
  root.add(body);

  const head = new THREE.Group();
  head.position.set(0, 0.2, 0.12);
  partBall(head, geos.sphere, coat, 0, 0.03, 0.03, 0.12, 0.12, 0.14);
  partBall(head, geos.sphere, belly, 0, 0.008, 0.085, 0.075, 0.065, 0.07);
  for (const s of [-1, 1]) {
    partBall(head, geos.sphere, dark, s * 0.048, 0.048, 0.066, 0.022, 0.024, 0.022);
    partBall(head, geos.sphere, coat, s * 0.034, 0.155, -0.012, 0.045, 0.17, 0.026, -0.21, 0, -s * 0.16);
  }
  body.add(head);
  return { root, body, head };
}

export function buildSongbirdGroup(
  geos: SharedCreatureGeos,
  bank: CreatureMaterialBank,
  look: number,
  scale = 1.25,
): { root: THREE.Group; body: THREE.Group; leftWing: THREE.Mesh; rightWing: THREE.Mesh } {
  const root = new THREE.Group();
  root.scale.setScalar(scale);
  const backHex = look === 0 ? '#5575b3' : look === 1 ? '#805c48' : '#332f42';
  const breastHex = look === 0 ? '#f0cc66' : look === 1 ? '#e6703d' : '#332f42';
  const back = bank.coatMat(backHex, 0.88);
  const breast = bank.coatMat(breastHex, 0.9);
  const wingMat = bank.coatMat(backHex, 0.9);
  wingMat.side = THREE.DoubleSide;
  const beak = bank.coatMat('#dc9a34', 0.7);

  const body = new THREE.Group();
  partBall(body, geos.sphere, back, 0, 0.07, 0, 0.085, 0.085, 0.13, -0.3);
  partBall(body, geos.sphere, breast, 0, 0.062, 0.022, 0.072, 0.068, 0.085, -0.3);
  partBall(body, geos.sphere, back, 0, 0.125, 0.05, 0.065, 0.062, 0.065);
  partBall(body, geos.cone, beak, 0, 0.122, 0.095, 0.022, 0.04, 0.022, Math.PI * 0.52);
  partBall(body, geos.sphere, back, 0, 0.082, -0.085, 0.045, 0.014, 0.11, 0.35);
  root.add(body);

  const leftWing = new THREE.Mesh(geos.wing, wingMat);
  leftWing.position.set(-0.032, 0.085, 0);
  leftWing.scale.set(-0.18, 0.085, 1);
  leftWing.rotation.x = -Math.PI * 0.5;
  const rightWing = new THREE.Mesh(geos.wing, wingMat);
  rightWing.position.set(0.032, 0.085, 0);
  rightWing.scale.set(0.18, 0.085, 1);
  rightWing.rotation.x = -Math.PI * 0.5;
  body.add(leftWing, rightWing);
  return { root, body, leftWing, rightWing };
}

export function buildDuckGroup(
  geos: SharedCreatureGeos,
  bank: CreatureMaterialBank,
  drake: boolean,
): { root: THREE.Group; body: THREE.Group; head: THREE.Group } {
  const root = new THREE.Group();
  const back = bank.coatMat(drake ? '#8c8a8e' : '#856142', 0.85);
  const breast = bank.coatMat(drake ? '#753d33' : '#a3805c', 0.88);
  const crown = bank.coatMat(drake ? '#1f6b4d' : '#8f6b48', 0.72);
  const bill = bank.coatMat('#eba829', 0.65);

  const body = new THREE.Group();
  partBall(body, geos.sphere, back, 0, 0.07, -0.02, 0.2, 0.17, 0.34);
  partBall(body, geos.sphere, breast, 0, 0.055, 0.1, 0.17, 0.15, 0.17);
  partBall(body, geos.cone, back, 0, 0.1, -0.18, 0.09, 0.14, 0.09, -0.95);
  root.add(body);

  const head = new THREE.Group();
  head.position.set(0, 0.11, 0.13);
  partBall(head, geos.sphere, crown, 0, 0.05, 0.01, 0.075, 0.12, 0.075);
  partBall(head, geos.sphere, crown, 0, 0.12, 0.035, 0.095, 0.09, 0.11);
  partBall(head, geos.sphere, bill, 0, 0.1, 0.11, 0.052, 0.026, 0.08);
  body.add(head);
  return { root, body, head };
}

export function buildSquirrelGroup(
  geos: SharedCreatureGeos,
  bank: CreatureMaterialBank,
): THREE.Group {
  const root = new THREE.Group();
  const coat = bank.coatMat('#b85729', 0.9);
  const belly = bank.coatMat('#ebcca3', 0.92);
  const dark = bank.coatMat('#1e1516', 0.8);
  partBall(root, geos.sphere, coat, 0, 0, 0.03, 0.1, 0.17, 0.09);
  partBall(root, geos.sphere, belly, 0, -0.01, 0.06, 0.07, 0.12, 0.05);
  partBall(root, geos.sphere, coat, 0, 0.11, 0.045, 0.085, 0.09, 0.08);
  for (const s of [-1, 1]) {
    partBall(root, geos.sphere, coat, s * 0.03, 0.17, 0.04, 0.025, 0.055, 0.02);
    partBall(root, geos.sphere, dark, s * 0.034, 0.125, 0.078, 0.014, 0.014, 0.012);
  }
  partBall(root, geos.sphere, coat, 0, -0.11, 0.07, 0.1, 0.14, 0.08);
  partBall(root, geos.sphere, coat, 0, -0.06, 0.13, 0.12, 0.17, 0.09);
  return root;
}

export function buildOwlGroup(
  geos: SharedCreatureGeos,
  bank: CreatureMaterialBank,
): { root: THREE.Group; head: THREE.Group } {
  const root = new THREE.Group();
  const coat = bank.coatMat('#755748', 0.9);
  const breast = bank.coatMat('#c7a880', 0.92);
  const face = bank.coatMat('#d6bd94', 0.9);
  const eye = bank.coatMat('#eba81e', 0.4);
  const pupil = bank.coatMat('#140d0d', 0.2);

  partBall(root, geos.sphere, coat, 0, 0.15, 0, 0.23, 0.32, 0.2);
  partBall(root, geos.sphere, breast, 0, 0.13, 0.05, 0.17, 0.25, 0.14);
  partBall(root, geos.sphere, coat, 0, 0.01, -0.08, 0.1, 0.12, 0.05);

  const head = new THREE.Group();
  head.position.set(0, 0.26, 0);
  partBall(head, geos.sphere, coat, 0, 0.07, 0, 0.21, 0.17, 0.17);
  for (const s of [-1, 1]) {
    partBall(head, geos.sphere, face, s * 0.047, 0.075, 0.06, 0.095, 0.1, 0.06);
    partBall(head, geos.sphere, eye, s * 0.045, 0.08, 0.092, 0.04, 0.042, 0.014);
    partBall(head, geos.sphere, pupil, s * 0.045, 0.08, 0.1, 0.02, 0.022, 0.008);
    partBall(head, geos.cone, coat, s * 0.07, 0.15, 0, 0.04, 0.08, 0.04, 0, 0, -s * 0.48);
  }
  root.add(head);
  return { root, head };
}

export function buildButterflyGroup(
  geos: SharedCreatureGeos,
  bank: CreatureMaterialBank,
  look: number,
): { root: THREE.Group; leftWing: THREE.Mesh; rightWing: THREE.Mesh } {
  const root = new THREE.Group();
  const hex = look === 0 ? '#f2992e' : look === 1 ? '#809ef2' : '#f5ebb3';
  const mat = bank.coatMat(hex, 0.72);
  mat.side = THREE.DoubleSide;
  const leftWing = new THREE.Mesh(geos.wing, mat);
  leftWing.rotation.x = -Math.PI * 0.5;
  leftWing.scale.set(-0.085, 0.11, 1);
  const rightWing = new THREE.Mesh(geos.wing, mat);
  rightWing.rotation.x = -Math.PI * 0.5;
  rightWing.scale.set(0.085, 0.11, 1);
  root.add(leftWing, rightWing);
  return { root, leftWing, rightWing };
}
