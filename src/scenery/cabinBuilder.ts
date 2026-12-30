import * as THREE from 'three';
import { clamp, createRng } from '../core/noise';
import { ValleyPalette } from '../core/palette';
import { CabinRecord } from '../world/types';
import { WorldData } from '../world/worldData';
import { ProceduralTextureSet } from './textures';

export type CabinInteractableKind = 'door' | 'lamp' | 'fire' | 'chair' | 'bed';

export interface CabinInteractable {
  id: string;
  cabinId: number;
  kind: CabinInteractableKind;
  prompt: string;
  distance: number;
}

export interface CabinInstance {
  id: number;
  group: THREE.Group;
  update: (dt: number, time: number) => void;
  /** Returns floor/step Y in world space if (wx, wz) is over the porch, steps, or interior floor. */
  getFloorHeight: (wx: number, wz: number, currentY: number) => { y: number; onWood: boolean } | null;
  /** Resolves player or zombie circle collision against cabin walls, swinging door, railings, chimney, firewood, and furniture. */
  resolveCollision: (pos: { x: number; z: number }, playerY: number, radius: number, blockInterior?: boolean) => void;
  /** Returns hit distance along ray (origin -> origin + dir * maxDist) if blocked by solid cabin walls, closed door, or chimney. */
  raycastWall: (ox: number, oy: number, oz: number, dx: number, dy: number, dz: number, maxDist: number) => number | null;
  /** Returns the roof/ceiling height inside the cabin to prevent flying/jumping through the roof from inside. */
  getCeilingHeight: (wx: number, wz: number, currentY: number) => number | null;
  /** Finds closest interactive element (door, table lamp, fireplace, armchair, bed) within reach. */
  findInteractable: (wx: number, wy: number, wz: number) => CabinInteractable | null;
  /** Returns distance to this cabin's fireplace hearth, whether player is inside, and live stoke multiplier. */
  getFireplaceInfo: (wx: number, wy: number, wz: number) => { distance: number; inside: boolean; stoke: number } | null;
  /** Returns seated eye position & yaw facing the fireplace for the cozy armchair. */
  getSeatPose: () => { x: number; y: number; z: number; yaw: number; pitch: number };
  /** Returns pillow eye pose & standing return spot for the bed sleeping animation. */
  getBedPose: () => {
    pillowX: number;
    pillowY: number;
    pillowZ: number;
    standX: number;
    standZ: number;
    yaw: number;
    pitch: number;
  };
  /** Smoothly pulls quilt up & indents pillow while player rests in bed. */
  setSleeping: (sleeping: boolean) => void;
  /** Toggles door, lamp, stokes fireplace, sits in chair, or sleeps until dawn. Returns resulting sound cue name. */
  triggerInteract: (kind: CabinInteractableKind) => 'door-open' | 'door-close' | 'lamp' | 'fire' | 'chair' | 'bed' | null;
  /** Switches exterior snow blankets, icicles, and snow caps on/off for Snow vs Meadow worlds. */
  setSnowy: (snowy: boolean) => void;
  dispose: () => void;
}

interface SmokePuff {
  sprite: THREE.Sprite;
  phase: number;
  speed: number;
  driftX: number;
  driftZ: number;
}

interface LocalBox {
  minX: number;
  maxX: number;
  minZ: number;
  maxZ: number;
  minY: number;
  maxY: number;
}

/**
 * Shared materials cache so multiple placed cabins stay draw-call & memory friendly.
 */
export class CabinMaterialBank {
  readonly logMat: THREE.MeshStandardMaterial;
  readonly logEndMat: THREE.MeshStandardMaterial;
  readonly darkTimberMat: THREE.MeshStandardMaterial;
  readonly floorPlankMat: THREE.MeshStandardMaterial;
  readonly roofWoodMat: THREE.MeshStandardMaterial;
  readonly snowRoofMat: THREE.MeshStandardMaterial;
  readonly stoneMat: THREE.MeshStandardMaterial;
  readonly ironMat: THREE.MeshStandardMaterial;
  readonly brassMat: THREE.MeshStandardMaterial;
  readonly icicleMat: THREE.MeshStandardMaterial;
  readonly fabricRedMat: THREE.MeshStandardMaterial;
  readonly fabricCreamMat: THREE.MeshStandardMaterial;
  readonly fabricSlateMat: THREE.MeshStandardMaterial;
  readonly bookMats: THREE.MeshStandardMaterial[];
  readonly windowGlowMat: THREE.MeshBasicMaterial;
  readonly lanternGlassMat: THREE.MeshBasicMaterial;
  readonly lampShadeMat: THREE.MeshStandardMaterial;
  readonly flameMat: THREE.MeshBasicMaterial;
  readonly smokeTexture: THREE.CanvasTexture;
  readonly glowTexture: THREE.CanvasTexture;
  readonly paintingMats: [THREE.MeshStandardMaterial, THREE.MeshStandardMaterial, THREE.MeshStandardMaterial];
  readonly clayMat: THREE.MeshStandardMaterial;
  readonly herbMat: THREE.MeshStandardMaterial;
  readonly palette: ValleyPalette;

  constructor(palette: ValleyPalette, textures: ProceduralTextureSet) {
    this.palette = palette;
    this.smokeTexture = textures.smokePuff;
    this.glowTexture = textures.softGlow;
    this.paintingMats = [
      new THREE.MeshStandardMaterial({ map: textures.cabinPaintings[0], roughness: 0.78, metalness: 0.02 }),
      new THREE.MeshStandardMaterial({ map: textures.cabinPaintings[1], roughness: 0.78, metalness: 0.02 }),
      new THREE.MeshStandardMaterial({ map: textures.cabinPaintings[2], roughness: 0.78, metalness: 0.02 }),
    ];
    this.clayMat = new THREE.MeshStandardMaterial({
      color: new THREE.Color('#a45f46'),
      roughness: 0.86,
      metalness: 0.04,
    });
    this.herbMat = new THREE.MeshStandardMaterial({
      color: new THREE.Color('#426646'),
      roughness: 0.92,
      metalness: 0.0,
    });

    this.logMat = new THREE.MeshStandardMaterial({
      map: textures.logWall,
      color: new THREE.Color('#c89c78'),
      roughness: 0.86,
      metalness: 0.02,
    });
    this.logEndMat = new THREE.MeshStandardMaterial({
      map: textures.logEnd,
      color: new THREE.Color('#d2aa86'),
      roughness: 0.9,
      metalness: 0.02,
    });
    this.darkTimberMat = new THREE.MeshStandardMaterial({
      map: textures.logWall,
      color: new THREE.Color('#5a3925'),
      roughness: 0.82,
      metalness: 0.04,
    });
    this.floorPlankMat = new THREE.MeshStandardMaterial({
      map: textures.woodShingle,
      color: new THREE.Color('#7f583c'),
      roughness: 0.88,
      metalness: 0.02,
    });
    this.roofWoodMat = new THREE.MeshStandardMaterial({
      map: textures.woodShingle,
      color: new THREE.Color('#705a50'),
      roughness: 0.9,
      metalness: 0.02,
    });
    this.snowRoofMat = new THREE.MeshStandardMaterial({
      color: new THREE.Color(palette.snowLit),
      roughness: 0.88,
      metalness: 0.0,
      emissive: new THREE.Color('#2a3548'),
      emissiveIntensity: 0.35,
    });
    this.stoneMat = new THREE.MeshStandardMaterial({
      map: textures.stoneWall,
      color: new THREE.Color('#9fa3aa'),
      roughness: 0.92,
      metalness: 0.04,
    });
    this.ironMat = new THREE.MeshStandardMaterial({
      color: new THREE.Color('#26282e'),
      roughness: 0.42,
      metalness: 0.85,
    });
    this.brassMat = new THREE.MeshStandardMaterial({
      color: new THREE.Color('#c89a4b'),
      roughness: 0.28,
      metalness: 0.86,
    });
    this.icicleMat = new THREE.MeshStandardMaterial({
      color: new THREE.Color('#d8e6f2'),
      roughness: 0.14,
      metalness: 0.1,
      transparent: true,
      opacity: 0.68,
    });
    this.fabricRedMat = new THREE.MeshStandardMaterial({
      color: new THREE.Color('#7c3a32'),
      roughness: 0.94,
      metalness: 0.0,
    });
    this.fabricCreamMat = new THREE.MeshStandardMaterial({
      color: new THREE.Color('#ded3c0'),
      roughness: 0.95,
      metalness: 0.0,
    });
    this.fabricSlateMat = new THREE.MeshStandardMaterial({
      color: new THREE.Color('#3f5568'),
      roughness: 0.94,
      metalness: 0.0,
    });
    this.bookMats = ['#7a3430', '#385148', '#3c4b68', '#8d6636', '#5e445a', '#6d5c4c'].map(
      (hex) =>
        new THREE.MeshStandardMaterial({
          color: new THREE.Color(hex),
          roughness: 0.88,
          metalness: 0.04,
        }),
    );
    this.windowGlowMat = new THREE.MeshBasicMaterial({
      map: textures.windowInterior,
      color: new THREE.Color(2.15, 1.38, 0.62),
      toneMapped: false,
      side: THREE.DoubleSide,
    });
    this.lanternGlassMat = new THREE.MeshBasicMaterial({
      color: new THREE.Color(2.4, 1.65, 0.72),
      toneMapped: false,
    });
    this.lampShadeMat = new THREE.MeshStandardMaterial({
      color: new THREE.Color('#f4d6a8'),
      emissive: new THREE.Color('#ffb95c'),
      emissiveIntensity: 1.5,
      roughness: 0.82,
      side: THREE.DoubleSide,
    });
    this.flameMat = new THREE.MeshBasicMaterial({
      color: new THREE.Color(2.6, 1.25, 0.34),
      toneMapped: false,
      transparent: true,
      opacity: 0.92,
    });
  }

  applyPalette(palette: ValleyPalette): void {
    this.roofWoodMat.color.set(palette.isSnowy ? '#705a50' : '#586d52');
    this.snowRoofMat.color.set(palette.snowLit);
    this.snowRoofMat.emissive.set(palette.isSnowy ? '#2a3548' : '#1f2b22');
    this.stoneMat.color.set(palette.isSnowy ? '#9fa3aa' : '#96949c');
  }

  dispose(): void {
    this.logMat.dispose();
    this.logEndMat.dispose();
    this.darkTimberMat.dispose();
    this.floorPlankMat.dispose();
    this.roofWoodMat.dispose();
    this.snowRoofMat.dispose();
    this.stoneMat.dispose();
    this.ironMat.dispose();
    this.brassMat.dispose();
    this.icicleMat.dispose();
    this.fabricRedMat.dispose();
    this.fabricCreamMat.dispose();
    this.fabricSlateMat.dispose();
    this.bookMats.forEach((m) => m.dispose());
    this.windowGlowMat.dispose();
    this.lanternGlassMat.dispose();
    this.lampShadeMat.dispose();
    this.flameMat.dispose();
    this.paintingMats.forEach((m) => m.dispose());
    this.clayMat.dispose();
    this.herbMat.dispose();
  }
}

function pushCircleOutOfBox(
  p: { lx: number; lz: number },
  box: LocalBox,
  radius: number,
): void {
  const closestX = clamp(p.lx, box.minX, box.maxX);
  const closestZ = clamp(p.lz, box.minZ, box.maxZ);
  let dx = p.lx - closestX;
  let dz = p.lz - closestZ;
  const distSq = dx * dx + dz * dz;
  if (distSq >= radius * radius) return;

  if (distSq > 1e-8) {
    const dist = Math.sqrt(distSq);
    const push = radius - dist;
    p.lx += (dx / dist) * push;
    p.lz += (dz / dist) * push;
  } else {
    // Center is inside box: eject out the nearest side
    const left = p.lx - box.minX;
    const right = box.maxX - p.lx;
    const back = p.lz - box.minZ;
    const front = box.maxZ - p.lz;
    const m = Math.min(left, right, back, front);
    if (m === left) p.lx = box.minX - radius;
    else if (m === right) p.lx = box.maxX + radius;
    else if (m === back) p.lz = box.minZ - radius;
    else p.lz = box.maxZ + radius;
  }
}

function pushCircleOutOfSegment(
  p: { lx: number; lz: number },
  ax: number,
  az: number,
  bx: number,
  bz: number,
  radius: number,
): void {
  const abx = bx - ax;
  const abz = bz - az;
  const abLenSq = abx * abx + abz * abz;
  const t = abLenSq > 1e-8 ? clamp(((p.lx - ax) * abx + (p.lz - az) * abz) / abLenSq, 0, 1) : 0;
  const cx = ax + abx * t;
  const cz = az + abz * t;
  const dx = p.lx - cx;
  const dz = p.lz - cz;
  const distSq = dx * dx + dz * dz;
  if (distSq >= radius * radius) return;
  if (distSq > 1e-8) {
    const dist = Math.sqrt(distSq);
    const push = radius - dist;
    p.lx += (dx / dist) * push;
    p.lz += (dz / dist) * push;
  } else {
    // Degenerate overlap: push along segment normal
    const len = Math.sqrt(abLenSq) || 1;
    p.lx += (-abz / len) * radius;
    p.lz += (abx / len) * radius;
  }
}

export function buildCabinInstance(
  record: CabinRecord,
  world: WorldData,
  bank: CabinMaterialBank,
  enableLights: boolean,
): CabinInstance {
  const group = new THREE.Group();
  const baseY = world.sampleHeight(record.x, record.z);
  group.position.set(record.x, baseY, record.z);
  group.rotation.y = record.rotY;

  const cosR = Math.cos(record.rotY);
  const sinR = Math.sin(record.rotY);

  const disposables: Array<{ dispose: () => void }> = [];
  const snowObjects: THREE.Object3D[] = [];
  const track = <T extends { dispose: () => void }>(obj: T): T => {
    disposables.push(obj);
    return obj;
  };

  const W = 6.2; // x: -3.1..+3.1
  const D = 5.0; // z: -2.5..+2.5
  const foundH = 0.78;
  const wallH = 3.0;
  const logR = 0.17;
  const logStep = 0.285;
  const overhang = 0.56;
  const doorW = 1.24;
  const doorH = 2.18;
  const porchD = 1.95;
  const porchW = W + 0.4;
  const rng = createRng(404 + record.id * 97);

  // Solid collision boxes in cabin-local space (used for smooth sliding player & zombie collision)
  const colliders: LocalBox[] = [
    // Back wall (deep minY prevents slipping under sloped cabins)
    { minX: -W * 0.5 - 0.18, maxX: W * 0.5 + 0.18, minZ: -D * 0.5 - 0.18, maxZ: -D * 0.5 + 0.16, minY: -1.6, maxY: foundH + wallH + 2.5 },
    // Left wall
    { minX: -W * 0.5 - 0.18, maxX: -W * 0.5 + 0.16, minZ: -D * 0.5 - 0.18, maxZ: D * 0.5 + 0.18, minY: -1.6, maxY: foundH + wallH + 2.5 },
    // Right wall
    { minX: W * 0.5 - 0.16, maxX: W * 0.5 + 0.18, minZ: -D * 0.5 - 0.18, maxZ: D * 0.5 + 0.18, minY: -1.6, maxY: foundH + wallH + 2.5 },
    // Front wall LEFT of doorway
    { minX: -W * 0.5 - 0.18, maxX: -doorW * 0.5, minZ: D * 0.5 - 0.16, maxZ: D * 0.5 + 0.18, minY: -1.6, maxY: foundH + wallH + 2.5 },
    // Front wall RIGHT of doorway
    { minX: doorW * 0.5, maxX: W * 0.5 + 0.18, minZ: D * 0.5 - 0.16, maxZ: D * 0.5 + 0.18, minY: -1.6, maxY: foundH + wallH + 2.5 },
    // Porch deck under-skirt (prevents clipping underneath the porch on slopes)
    { minX: -porchW * 0.5, maxX: porchW * 0.5, minZ: D * 0.5, maxZ: D * 0.5 + porchD, minY: -1.6, maxY: foundH - 0.08 },
    // Porch railings flanking front steps
    { minX: -porchW * 0.48, maxX: -1.1, minZ: D * 0.5 + porchD - 0.3, maxZ: D * 0.5 + porchD - 0.06, minY: foundH, maxY: foundH + 1.1 },
    { minX: 1.1, maxX: porchW * 0.48, minZ: D * 0.5 + porchD - 0.3, maxZ: D * 0.5 + porchD - 0.06, minY: foundH, maxY: foundH + 1.1 },
    // Porch outer posts
    { minX: -porchW * 0.48 - 0.14, maxX: -porchW * 0.48 + 0.14, minZ: D * 0.5 + porchD - 0.32, maxZ: D * 0.5 + porchD - 0.04, minY: -1.6, maxY: foundH + wallH },
    { minX: porchW * 0.48 - 0.14, maxX: porchW * 0.48 + 0.14, minZ: D * 0.5 + porchD - 0.32, maxZ: D * 0.5 + porchD - 0.04, minY: -1.6, maxY: foundH + wallH },
    // Stone chimney exterior
    { minX: W * 0.5 - 0.05, maxX: W * 0.5 + 1.04, minZ: -1.62, maxZ: -0.08, minY: -1.6, maxY: 7.4 },
    // Stacked firewood rack under west eave
    { minX: -W * 0.5 - 0.88, maxX: -W * 0.5 - 0.18, minZ: 0.92, maxZ: 2.18, minY: -1.6, maxY: foundH + 0.9 },
    // Porch bench / wood box on right porch
    { minX: 1.5, maxX: 2.6, minZ: D * 0.5 + 0.35, maxZ: D * 0.5 + 0.95, minY: foundH, maxY: foundH + 0.7 },
    // Interior: stone fireplace & hearth
    { minX: 1.92, maxX: W * 0.5, minZ: -1.62, maxZ: -0.08, minY: foundH, maxY: foundH + 2.4 },
    // Interior: cozy bed (west-back corner)
    { minX: -2.72, maxX: -1.32, minZ: -2.28, maxZ: -0.32, minY: foundH, maxY: foundH + 1.2 },
    // Interior: bookshelf (back wall)
    { minX: -1.12, maxX: 0.22, minZ: -2.4, maxZ: -1.9, minY: foundH, maxY: foundH + 1.95 },
    // Interior: side table with lamp
    { minX: 0.82, maxX: 1.48, minZ: -1.8, maxZ: -1.12, minY: foundH, maxY: foundH + 1.2 },
    // Interior: armchair facing fireplace
    { minX: 0.52, maxX: 1.32, minZ: -0.55, maxZ: 0.25, minY: foundH, maxY: foundH + 1.1 },
  ];
  // Solid full-footprint shell used by zombies so they never clip inside safe cabins or doorways
  const exteriorShell: LocalBox = {
    minX: -W * 0.5 - 0.2,
    maxX: W * 0.5 + 0.2,
    minZ: -D * 0.5 - 0.2,
    maxZ: D * 0.5 + 0.22,
    minY: -1.6,
    maxY: foundH + wallH + 2.5,
  };
  // Solid wall boxes tested for gunshot line-of-sight blocking
  const bulletWallBoxes: LocalBox[] = [
    colliders[0], // back wall
    colliders[1], // left wall
    colliders[2], // right wall
    colliders[3], // front left
    colliders[4], // front right
    colliders[10], // stone chimney
    // Door lintel above doorway
    { minX: -doorW * 0.5, maxX: doorW * 0.5, minZ: D * 0.5 - 0.16, maxZ: D * 0.5 + 0.18, minY: foundH + doorH, maxY: foundH + wallH + 2.5 },
  ];
  const closedDoorBox: LocalBox = {
    minX: -doorW * 0.5,
    maxX: doorW * 0.5,
    minZ: D * 0.5 - 0.14,
    maxZ: D * 0.5 + 0.14,
    minY: foundH,
    maxY: foundH + doorH,
  };

  // Foundation extending well below y=0 so sloped knolls never reveal a gap
  const foundMesh = new THREE.Mesh(
    track(new THREE.BoxGeometry(W + 0.38, foundH + 1.45, D + 0.38)),
    bank.stoneMat,
  );
  foundMesh.position.y = foundH * 0.5 - 0.72;
  foundMesh.castShadow = true;
  foundMesh.receiveShadow = true;
  group.add(foundMesh);

  // Warm planked interior floor slab
  const interiorFloor = new THREE.Mesh(
    track(new THREE.BoxGeometry(W - 0.12, 0.08, D - 0.12)),
    bank.floorPlankMat,
  );
  interiorFloor.position.y = foundH - 0.02;
  interiorFloor.receiveShadow = true;
  group.add(interiorFloor);

  // Stacked horizontal logs — batched into 3 InstancedMeshes (front split, full X, full Z)
  const rows = Math.ceil(wallH / logStep);
  const logXGeo = track(new THREE.CylinderGeometry(logR, logR, W + overhang * 2, 7));
  logXGeo.rotateZ(Math.PI / 2);
  const logZGeo = track(new THREE.CylinderGeometry(logR, logR, D + overhang * 2, 7));
  logZGeo.rotateX(Math.PI / 2);
  const sideFrontLen = W * 0.5 + overhang - doorW * 0.5;
  const logFrontSegGeo = track(new THREE.CylinderGeometry(logR, logR, sideFrontLen, 7));
  logFrontSegGeo.rotateZ(Math.PI / 2);
  const frontSegOffsetX = doorW * 0.5 + sideFrontLen * 0.5;
  const logMats = [bank.logMat, bank.logEndMat, bank.logEndMat];

  const frontSegPos: Array<[number, number, number]> = [];
  const logXPos: Array<[number, number, number]> = [];
  const logZPos: Array<[number, number, number]> = [];
  const _imDummy = new THREE.Object3D();

  for (let r = 0; r < rows; r++) {
    const y = foundH + logR + r * logStep;
    const slightJ = (r % 2 === 0 ? 1 : -1) * 0.01;

    // Front wall: split left & right for rows overlapping doorway height
    if (y - logR < foundH + doorH - 0.04) {
      frontSegPos.push([-frontSegOffsetX + slightJ * 0.5, y, D * 0.5]);
      frontSegPos.push([frontSegOffsetX + slightJ * 0.5, y, D * 0.5]);
    } else {
      logXPos.push([slightJ, y, D * 0.5]);
    }

    // Back wall (full)
    logXPos.push([-slightJ, y, -D * 0.5]);

    // Side walls
    const ySide = y + logStep * 0.45;
    if (ySide < foundH + wallH + 0.05) {
      logZPos.push([-W * 0.5, ySide, slightJ]);
      logZPos.push([W * 0.5, ySide, -slightJ]);
    }
  }

  const addLogBatch = (geo: THREE.BufferGeometry, positions: Array<[number, number, number]>) => {
    if (positions.length === 0) return;
    const im = new THREE.InstancedMesh(geo, logMats, positions.length);
    for (let i = 0; i < positions.length; i++) {
      _imDummy.position.set(positions[i][0], positions[i][1], positions[i][2]);
      _imDummy.rotation.set(0, 0, 0);
      _imDummy.scale.set(1, 1, 1);
      _imDummy.updateMatrix();
      im.setMatrixAt(i, _imDummy.matrix);
    }
    im.instanceMatrix.needsUpdate = true;
    im.castShadow = true;
    im.receiveShadow = true;
    group.add(im);
  };
  addLogBatch(logFrontSegGeo, frontSegPos);
  addLogBatch(logXGeo, logXPos);
  addLogBatch(logZGeo, logZPos);

  // Hollow inner timber wall lining (prevents light leaks between logs while keeping interior open!)
  const liningT = 0.08;
  const backLining = new THREE.Mesh(track(new THREE.BoxGeometry(W - 0.14, wallH + 0.06, liningT)), bank.darkTimberMat);
  backLining.position.set(0, foundH + wallH * 0.5, -D * 0.5 + 0.08);
  backLining.receiveShadow = true;
  group.add(backLining);

  const leftLining = new THREE.Mesh(track(new THREE.BoxGeometry(liningT, wallH + 0.06, D - 0.14)), bank.darkTimberMat);
  leftLining.position.set(-W * 0.5 + 0.08, foundH + wallH * 0.5, 0);
  leftLining.receiveShadow = true;
  group.add(leftLining);

  const rightLining = new THREE.Mesh(track(new THREE.BoxGeometry(liningT, wallH + 0.06, D - 0.14)), bank.darkTimberMat);
  rightLining.position.set(W * 0.5 - 0.08, foundH + wallH * 0.5, 0);
  rightLining.receiveShadow = true;
  group.add(rightLining);

  const frontSegW = W * 0.5 - doorW * 0.5 - 0.04;
  const frontLiningL = new THREE.Mesh(track(new THREE.BoxGeometry(frontSegW, wallH + 0.06, liningT)), bank.darkTimberMat);
  frontLiningL.position.set(-doorW * 0.5 - frontSegW * 0.5, foundH + wallH * 0.5, D * 0.5 - 0.08);
  group.add(frontLiningL);

  const frontLiningR = new THREE.Mesh(track(new THREE.BoxGeometry(frontSegW, wallH + 0.06, liningT)), bank.darkTimberMat);
  frontLiningR.position.set(doorW * 0.5 + frontSegW * 0.5, foundH + wallH * 0.5, D * 0.5 - 0.08);
  group.add(frontLiningR);

  const lintelH = wallH - doorH;
  const frontLintel = new THREE.Mesh(track(new THREE.BoxGeometry(doorW + 0.12, lintelH + 0.04, liningT)), bank.darkTimberMat);
  frontLintel.position.set(0, foundH + doorH + lintelH * 0.5, D * 0.5 - 0.08);
  group.add(frontLintel);

  // Interior exposed ceiling beams & loft deck at back half
  const beamGeo = track(new THREE.BoxGeometry(W - 0.16, 0.18, 0.18));
  for (let bz = -1.8; bz <= 1.81; bz += 1.2) {
    const beam = new THREE.Mesh(beamGeo, bank.darkTimberMat);
    beam.position.set(0, foundH + wallH - 0.14, bz);
    group.add(beam);
  }
  const loftFloor = new THREE.Mesh(track(new THREE.BoxGeometry(W - 0.2, 0.1, 1.9)), bank.floorPlankMat);
  loftFloor.position.set(0, foundH + wallH - 0.02, -1.45);
  group.add(loftFloor);

  // Gables
  const gableH = 2.65;
  const gableShape = new THREE.Shape();
  gableShape.moveTo(-D * 0.5 - 0.05, 0);
  gableShape.lineTo(D * 0.5 + 0.05, 0);
  gableShape.lineTo(0, gableH);
  gableShape.closePath();
  const gableGeo = track(new THREE.ExtrudeGeometry(gableShape, { depth: 0.34, bevelEnabled: false }));
  gableGeo.rotateY(Math.PI / 2);

  const gableL = new THREE.Mesh(gableGeo, bank.logMat);
  gableL.position.set(-W * 0.5 - 0.17, foundH + wallH - 0.02, 0);
  gableL.castShadow = true;
  group.add(gableL);
  const gableR = new THREE.Mesh(gableGeo, bank.logMat);
  gableR.position.set(W * 0.5 - 0.17, foundH + wallH - 0.02, 0);
  gableR.castShadow = true;
  group.add(gableR);

  // Ridge beam & purlins
  const ridgeBeamGeo = track(new THREE.CylinderGeometry(0.16, 0.16, W + 2.05, 8));
  ridgeBeamGeo.rotateZ(Math.PI / 2);
  const ridgeBeam = new THREE.Mesh(ridgeBeamGeo, logMats);
  ridgeBeam.position.set(0, foundH + wallH + gableH - 0.14, 0);
  group.add(ridgeBeam);

  // Steep pitched roof + pillowy snow blanket + icicles
  const roofPitchLen = Math.hypot(D * 0.5 + 0.85, gableH + 0.18);
  const roofSlopeAngle = Math.atan2(gableH + 0.18, D * 0.5 + 0.85);
  const roofW = W + 1.85;
  const roofSlabGeo = track(new THREE.BoxGeometry(roofW, 0.22, roofPitchLen));
  const snowSlopeGeo = track(new THREE.BoxGeometry(roofW + 0.22, 0.34, roofPitchLen + 0.22));
  const snowEaveGeo = track(new THREE.CylinderGeometry(0.24, 0.24, roofW + 0.22, 10));
  snowEaveGeo.rotateZ(Math.PI / 2);
  const snowRidgeGeo = track(new THREE.CylinderGeometry(0.32, 0.32, roofW + 0.26, 10));
  snowRidgeGeo.rotateZ(Math.PI / 2);
  const icicleGeo = track(new THREE.ConeGeometry(0.032, 0.34, 5));
  const bumpGeo = track(new THREE.SphereGeometry(0.55, 8, 6));

  const _bumpParentMat = new THREE.Matrix4();
  const _bumpLocalMat = new THREE.Matrix4();
  const bumpMats: THREE.Matrix4[] = [];
  const icicleMats: THREE.Matrix4[] = [];

  for (const side of [-1, 1]) {
    const sg = new THREE.Group();
    sg.position.set(0, foundH + wallH + gableH * 0.5, side * (D * 0.25 + 0.42));
    sg.rotation.x = side * roofSlopeAngle;
    sg.updateMatrix();
    _bumpParentMat.copy(sg.matrix);

    const slab = new THREE.Mesh(roofSlabGeo, bank.roofWoodMat);
    slab.castShadow = true;
    slab.receiveShadow = true;
    sg.add(slab);

    const snow = new THREE.Mesh(snowSlopeGeo, bank.snowRoofMat);
    snow.position.y = 0.24;
    snow.castShadow = true;
    snow.receiveShadow = true;
    sg.add(snow);
    snowObjects.push(snow);

    const lip = new THREE.Mesh(snowEaveGeo, bank.snowRoofMat);
    lip.position.set(0, 0.16, side * (roofPitchLen * 0.5 + 0.04));
    sg.add(lip);
    snowObjects.push(lip);

    for (let b = 0; b < 5; b++) {
      _imDummy.position.set(
        (b / 4 - 0.5) * (roofW - 1.3) + (rng() - 0.5) * 0.4,
        0.31,
        (rng() - 0.5) * (roofPitchLen - 1.2),
      );
      _imDummy.rotation.set(0, 0, 0);
      _imDummy.scale.set(1.45 + rng() * 0.7, 0.24 + rng() * 0.12, 1.05 + rng() * 0.5);
      _imDummy.updateMatrix();
      _bumpLocalMat.multiplyMatrices(_bumpParentMat, _imDummy.matrix);
      bumpMats.push(_bumpLocalMat.clone());
    }

    for (let i = 0; i < 8; i++) {
      _imDummy.rotation.set(Math.PI - side * roofSlopeAngle, 0, 0);
      _imDummy.position.set((rng() - 0.5) * (roofW - 0.8), -0.18, side * (roofPitchLen * 0.5 - 0.15));
      _imDummy.scale.set(0.8 + rng() * 0.5, 0.6 + rng() * 1.0, 0.8 + rng() * 0.5);
      _imDummy.updateMatrix();
      _bumpLocalMat.multiplyMatrices(_bumpParentMat, _imDummy.matrix);
      icicleMats.push(_bumpLocalMat.clone());
    }

    group.add(sg);
  }

  const bumpIM = new THREE.InstancedMesh(bumpGeo, bank.snowRoofMat, bumpMats.length);
  for (let i = 0; i < bumpMats.length; i++) bumpIM.setMatrixAt(i, bumpMats[i]);
  bumpIM.instanceMatrix.needsUpdate = true;
  group.add(bumpIM);
  snowObjects.push(bumpIM);

  const icicleIM = new THREE.InstancedMesh(icicleGeo, bank.icicleMat, icicleMats.length);
  for (let i = 0; i < icicleMats.length; i++) icicleIM.setMatrixAt(i, icicleMats[i]);
  icicleIM.instanceMatrix.needsUpdate = true;
  group.add(icicleIM);
  snowObjects.push(icicleIM);
  const snowRidge = new THREE.Mesh(snowRidgeGeo, bank.snowRoofMat);
  snowRidge.position.set(0, foundH + wallH + gableH + 0.28, 0);
  group.add(snowRidge);
  snowObjects.push(snowRidge);

  // Porch deck, awning, posts, knee braces, railings & steps
  const deck = new THREE.Mesh(track(new THREE.BoxGeometry(porchW, 0.16, porchD)), bank.darkTimberMat);
  deck.position.set(0, foundH - 0.02, D * 0.5 + porchD * 0.5);
  deck.castShadow = true;
  deck.receiveShadow = true;
  group.add(deck);

  const awningLen = porchD + 0.45;
  const awningGroup = new THREE.Group();
  awningGroup.position.set(0, foundH + wallH - 0.36, D * 0.5 + porchD * 0.52);
  awningGroup.rotation.x = 0.26;
  awningGroup.add(new THREE.Mesh(track(new THREE.BoxGeometry(porchW + 0.55, 0.15, awningLen)), bank.roofWoodMat));
  const awSnow = new THREE.Mesh(track(new THREE.BoxGeometry(porchW + 0.65, 0.26, awningLen + 0.15)), bank.snowRoofMat);
  awSnow.position.y = 0.18;
  awningGroup.add(awSnow);
  snowObjects.push(awSnow);
  const awLip = new THREE.Mesh(
    track(new THREE.CylinderGeometry(0.16, 0.16, porchW + 0.65, 8)).rotateZ(Math.PI / 2),
    bank.snowRoofMat,
  );
  awLip.position.set(0, 0.12, awningLen * 0.5 + 0.04);
  awningGroup.add(awLip);
  snowObjects.push(awLip);
  group.add(awningGroup);

  const postGeo = track(new THREE.CylinderGeometry(0.11, 0.12, wallH - 0.35, 7));
  const braceGeo = track(new THREE.BoxGeometry(0.09, 0.72, 0.09));
  const postXs = [-porchW * 0.46, -1.15, 1.15, porchW * 0.46];
  for (const px of postXs) {
    const post = new THREE.Mesh(postGeo, bank.darkTimberMat);
    post.position.set(px, foundH + (wallH - 0.35) * 0.5 - 0.02, D * 0.5 + porchD - 0.18);
    post.castShadow = true;
    group.add(post);
    const pier = new THREE.Mesh(track(new THREE.BoxGeometry(0.36, foundH + 1.1, 0.36)), bank.stoneMat);
    pier.position.set(px, foundH * 0.5 - 0.56, D * 0.5 + porchD - 0.18);
    group.add(pier);
    const brace = new THREE.Mesh(braceGeo, bank.darkTimberMat);
    brace.position.set(px, foundH + wallH - 0.75, D * 0.5 + porchD - 0.42);
    brace.rotation.x = -0.68;
    group.add(brace);
  }

  // Porch railings flanking center steps + snow caps
  const railGeo = track(new THREE.BoxGeometry(1.78, 0.08, 0.09));
  const snowRailGeo = track(new THREE.CylinderGeometry(0.065, 0.065, 1.72, 7));
  snowRailGeo.rotateZ(Math.PI / 2);
  for (const side of [-1, 1]) {
    const rx = side * 2.02;
    const topR = new THREE.Mesh(railGeo, bank.darkTimberMat);
    topR.position.set(rx, foundH + 0.82, D * 0.5 + porchD - 0.18);
    group.add(topR);
    const botR = new THREE.Mesh(railGeo, bank.darkTimberMat);
    botR.position.set(rx, foundH + 0.28, D * 0.5 + porchD - 0.18);
    group.add(botR);
    const sTop = new THREE.Mesh(snowRailGeo, bank.snowRoofMat);
    sTop.position.set(rx, foundH + 0.88, D * 0.5 + porchD - 0.18);
    group.add(sTop);
  }

  // Front steps descending toward meadow
  for (let s = 0; s < 3; s++) {
    const step = new THREE.Mesh(track(new THREE.BoxGeometry(2.1, 0.22, 0.42)), bank.darkTimberMat);
    step.position.set(0, foundH - 0.16 - s * 0.23, D * 0.5 + porchD + 0.18 + s * 0.36);
    step.receiveShadow = true;
    group.add(step);
  }

  // Porch wooden bench / firewood storage box with snow dusting
  const benchBox = new THREE.Mesh(track(new THREE.BoxGeometry(1.06, 0.48, 0.56)), bank.logMat);
  benchBox.position.set(2.05, foundH + 0.24, D * 0.5 + 0.65);
  benchBox.receiveShadow = true;
  group.add(benchBox);
  const benchLid = new THREE.Mesh(track(new THREE.BoxGeometry(1.14, 0.07, 0.62)), bank.darkTimberMat);
  benchLid.position.set(2.05, foundH + 0.5, D * 0.5 + 0.65);
  group.add(benchLid);

  // Warm glowing mullioned windows with timber shutters, snow sills & halos
  const addWindow = (x: number, y: number, z: number, rotY: number, w: number, h: number, glowScale = 1.0, shutters = true) => {
    const wg = new THREE.Group();
    wg.position.set(x, y, z);
    wg.rotation.y = rotY;
    wg.add(new THREE.Mesh(track(new THREE.BoxGeometry(w + 0.22, h + 0.22, 0.16)), bank.darkTimberMat));
    const sillSnow = new THREE.Mesh(
      track(new THREE.CylinderGeometry(0.08, 0.08, w + 0.24, 7)).rotateZ(Math.PI / 2),
      bank.snowRoofMat,
    );
    sillSnow.position.set(0, -h * 0.5 + 0.02, 0.09);
    sillSnow.scale.set(1, 0.65, 1.05);
    wg.add(sillSnow);
    const pane = new THREE.Mesh(track(new THREE.PlaneGeometry(w, h)), bank.windowGlowMat);
    pane.position.z = 0.09;
    wg.add(pane);
    const vm = new THREE.Mesh(track(new THREE.BoxGeometry(0.055, h, 0.05)), bank.darkTimberMat);
    vm.position.z = 0.11;
    wg.add(vm);
    const hm = new THREE.Mesh(track(new THREE.BoxGeometry(w, 0.055, 0.05)), bank.darkTimberMat);
    hm.position.z = 0.11;
    wg.add(hm);
    if (shutters) {
      const shGeo = track(new THREE.BoxGeometry(w * 0.32, h + 0.05, 0.06));
      for (const s of [-1, 1]) {
        const sh = new THREE.Mesh(shGeo, bank.darkTimberMat);
        sh.position.set(s * (w * 0.5 + 0.11 + w * 0.18), 0, 0.04);
        sh.rotation.y = s * -0.18;
        wg.add(sh);
      }
    }
    const haloMat = track(
      new THREE.SpriteMaterial({
        map: bank.glowTexture,
        color: new THREE.Color(bank.palette.windowGlow),
        transparent: true,
        opacity: 0.4,
        blending: THREE.AdditiveBlending,
        depthWrite: false,
      }),
    );
    const halo = new THREE.Sprite(haloMat);
    halo.position.z = 0.35;
    halo.scale.set(w * 2.9 * glowScale, h * 2.9 * glowScale, 1);
    wg.add(halo);
    group.add(wg);
  };

  addWindow(-1.9, foundH + 1.55, D * 0.5 + 0.14, 0, 1.15, 1.15, 1.1, true);
  addWindow(1.9, foundH + 1.55, D * 0.5 + 0.14, 0, 1.15, 1.15, 1.1, true);
  addWindow(-W * 0.5 - 0.14, foundH + 1.52, -0.35, -Math.PI / 2, 1.55, 1.18, 1.2, true);
  addWindow(-W * 0.5 - 0.18, foundH + wallH + 0.98, 0, -Math.PI / 2, 0.86, 0.92, 1.0, false);
  addWindow(0.8, foundH + 1.55, -D * 0.5 - 0.14, Math.PI, 1.1, 1.05, 0.95, true);

  // Door Frame (Left/Right Jambs, Header, Threshold) framing the REAL openable doorway
  const jambGeo = track(new THREE.BoxGeometry(0.14, doorH + 0.1, 0.36));
  const jambL = new THREE.Mesh(jambGeo, bank.darkTimberMat);
  jambL.position.set(-doorW * 0.5 - 0.04, foundH + doorH * 0.5, D * 0.5 + 0.02);
  group.add(jambL);
  const jambR = new THREE.Mesh(jambGeo, bank.darkTimberMat);
  jambR.position.set(doorW * 0.5 + 0.04, foundH + doorH * 0.5, D * 0.5 + 0.02);
  group.add(jambR);
  const header = new THREE.Mesh(track(new THREE.BoxGeometry(doorW + 0.34, 0.16, 0.38)), bank.darkTimberMat);
  header.position.set(0, foundH + doorH + 0.06, D * 0.5 + 0.02);
  group.add(header);
  const threshold = new THREE.Mesh(track(new THREE.BoxGeometry(doorW + 0.14, 0.06, 0.42)), bank.darkTimberMat);
  threshold.position.set(0, foundH + 0.015, D * 0.5 + 0.02);
  group.add(threshold);

  // Hinged Wooden Door with iron strap hinges, diamond glass, and animated latch handles
  const doorLeafW = 1.18;
  const doorLeafH = 2.13;
  const doorPivotX = -doorW * 0.5 + 0.03;
  const doorPivotZ = D * 0.5 + 0.05;
  const doorPivot = new THREE.Group();
  doorPivot.position.set(doorPivotX, foundH, doorPivotZ);

  const doorPanel = new THREE.Mesh(track(new THREE.BoxGeometry(doorLeafW, doorLeafH, 0.1)), bank.logMat);
  doorPanel.position.set(doorLeafW * 0.5, doorLeafH * 0.5 + 0.02, 0);
  doorPanel.castShadow = true;
  doorPanel.receiveShadow = true;
  doorPivot.add(doorPanel);

  // Raised plank border rails on door
  const stileGeo = track(new THREE.BoxGeometry(0.11, doorLeafH, 0.125));
  for (const sx of [0.06, doorLeafW - 0.06]) {
    const s = new THREE.Mesh(stileGeo, bank.darkTimberMat);
    s.position.set(sx, doorLeafH * 0.5 + 0.02, 0);
    doorPivot.add(s);
  }
  const dRailGeo = track(new THREE.BoxGeometry(doorLeafW - 0.08, 0.13, 0.125));
  for (const ry of [0.18, 1.02, doorLeafH - 0.14]) {
    const dr = new THREE.Mesh(dRailGeo, bank.darkTimberMat);
    dr.position.set(doorLeafW * 0.5, ry, 0);
    doorPivot.add(dr);
  }

  // Warm diamond window pane visible from both exterior & interior
  const doorWin = new THREE.Mesh(track(new THREE.PlaneGeometry(0.32, 0.32)), bank.windowGlowMat);
  doorWin.rotation.z = Math.PI / 4;
  doorWin.position.set(doorLeafW * 0.5, 1.56, 0.058);
  doorPivot.add(doorWin);
  const doorWinIn = new THREE.Mesh(track(new THREE.PlaneGeometry(0.32, 0.32)), bank.windowGlowMat);
  doorWinIn.rotation.z = Math.PI / 4;
  doorWinIn.rotation.y = Math.PI;
  doorWinIn.position.set(doorLeafW * 0.5, 1.56, -0.058);
  doorPivot.add(doorWinIn);

  // Forged iron strap hinges along pivot edge
  const strapGeo = track(new THREE.BoxGeometry(0.46, 0.065, 0.135));
  const pinGeo = track(new THREE.CylinderGeometry(0.024, 0.024, 0.12, 8));
  for (const hy of [0.42, 1.66]) {
    const strap = new THREE.Mesh(strapGeo, bank.ironMat);
    strap.position.set(0.24, hy, 0);
    doorPivot.add(strap);
    const pin = new THREE.Mesh(pinGeo, bank.ironMat);
    pin.position.set(0.0, hy, 0.06);
    doorPivot.add(pin);
  }

  // Brass latch plate & turning handle levers on both sides
  const latchPlate = new THREE.Mesh(track(new THREE.BoxGeometry(0.08, 0.24, 0.12)), bank.ironMat);
  latchPlate.position.set(doorLeafW - 0.14, 0.96, 0);
  doorPivot.add(latchPlate);
  const handlePivot = new THREE.Group();
  handlePivot.position.set(doorLeafW - 0.14, 0.98, 0);
  const handleShaft = new THREE.Mesh(track(new THREE.CylinderGeometry(0.016, 0.016, 0.26, 8)).rotateX(Math.PI / 2), bank.brassMat);
  handlePivot.add(handleShaft);
  const leverGeo = track(new THREE.BoxGeometry(0.14, 0.026, 0.026));
  const leverOut = new THREE.Mesh(leverGeo, bank.brassMat);
  leverOut.position.set(-0.06, 0, 0.13);
  handlePivot.add(leverOut);
  const leverIn = new THREE.Mesh(leverGeo, bank.brassMat);
  leverIn.position.set(-0.06, 0, -0.13);
  handlePivot.add(leverIn);
  doorPivot.add(handlePivot);

  group.add(doorPivot);

  // ---------------- INTERIOR COZY FURNITURE & ASSETS ----------------
  // Woven Hearth Rug
  const rugBase = new THREE.Mesh(track(new THREE.BoxGeometry(2.55, 0.025, 1.95)), bank.fabricRedMat);
  rugBase.position.set(-0.05, foundH + 0.032, -0.2);
  rugBase.receiveShadow = true;
  group.add(rugBase);
  const rugTrim = new THREE.Mesh(track(new THREE.BoxGeometry(2.12, 0.028, 1.52)), bank.fabricCreamMat);
  rugTrim.position.set(-0.05, foundH + 0.033, -0.2);
  group.add(rugTrim);
  const rugCenter = new THREE.Mesh(track(new THREE.BoxGeometry(1.75, 0.03, 1.15)), bank.fabricSlateMat);
  rugCenter.position.set(-0.05, foundH + 0.034, -0.2);
  group.add(rugCenter);

  // Interior Stone Fireplace, Hearth, Mantle, Fire Logs & Flickering Flames
  const hearthSlab = new THREE.Mesh(track(new THREE.BoxGeometry(1.18, 0.16, 1.62)), bank.stoneMat);
  hearthSlab.position.set(2.48, foundH + 0.08, -0.85);
  hearthSlab.receiveShadow = true;
  group.add(hearthSlab);

  const fpBack = new THREE.Mesh(track(new THREE.BoxGeometry(0.28, 1.6, 1.48)), bank.stoneMat);
  fpBack.position.set(2.92, foundH + 0.88, -0.85);
  group.add(fpBack);
  for (const dz of [-0.58, 0.58]) {
    const col = new THREE.Mesh(track(new THREE.BoxGeometry(0.66, 1.42, 0.34)), bank.stoneMat);
    col.position.set(2.65, foundH + 0.78, -0.85 + dz);
    group.add(col);
  }
  const mantle = new THREE.Mesh(track(new THREE.BoxGeometry(0.84, 0.14, 1.72)), bank.darkTimberMat);
  mantle.position.set(2.62, foundH + 1.5, -0.85);
  group.add(mantle);

  // Fire logs inside hearth
  const fLogGeo = track(new THREE.CylinderGeometry(0.065, 0.075, 0.62, 6));
  fLogGeo.rotateX(Math.PI / 2);
  for (const [lx, ly, rz] of [
    [2.54, foundH + 0.22, 0.14],
    [2.62, foundH + 0.22, -0.18],
    [2.56, foundH + 0.31, 0.02],
  ]) {
    const fl = new THREE.Mesh(fLogGeo, bank.darkTimberMat);
    fl.position.set(lx, ly, -0.85);
    fl.rotation.y = rz;
    group.add(fl);
  }

  // Glowing ember bed nestled under the fire logs
  const emberBedMat = track(
    new THREE.MeshBasicMaterial({
      color: new THREE.Color(2.2, 0.72, 0.16),
      toneMapped: false,
      transparent: true,
      opacity: 0.9,
    }),
  );
  const emberChunkGeo = track(new THREE.DodecahedronGeometry(0.065, 0));
  const emberChunkIM = new THREE.InstancedMesh(emberChunkGeo, emberBedMat, 9);
  for (let i = 0; i < 9; i++) {
    _imDummy.position.set(
      2.48 + (rng() - 0.5) * 0.3,
      foundH + 0.175 + rng() * 0.03,
      -0.85 + (rng() - 0.5) * 0.58,
    );
    _imDummy.scale.set(1.2 + rng() * 0.6, 0.45 + rng() * 0.25, 1.0 + rng() * 0.6);
    _imDummy.rotation.set(rng() * Math.PI, rng() * Math.PI, rng() * Math.PI);
    _imDummy.updateMatrix();
    emberChunkIM.setMatrixAt(i, _imDummy.matrix);
  }
  emberChunkIM.instanceMatrix.needsUpdate = true;
  group.add(emberChunkIM);

  // Animated flames & soft additive ember halo glow
  const flameCones: THREE.Mesh[] = [];
  for (let i = 0; i < 3; i++) {
    const cone = new THREE.Mesh(track(new THREE.ConeGeometry(0.11 - i * 0.02, 0.36 + i * 0.08, 6)), bank.flameMat);
    cone.position.set(2.58 + (i - 1) * 0.06, foundH + 0.44, -0.85 + (i - 1) * 0.11);
    group.add(cone);
    flameCones.push(cone);
  }

  const hearthGlowMat = track(
    new THREE.SpriteMaterial({
      map: bank.glowTexture,
      color: new THREE.Color(1.9, 0.85, 0.28),
      transparent: true,
      opacity: 0.48,
      blending: THREE.AdditiveBlending,
      depthWrite: false,
      toneMapped: false,
    }),
  );
  const hearthGlow = new THREE.Sprite(hearthGlowMat);
  hearthGlow.position.set(2.44, foundH + 0.46, -0.85);
  hearthGlow.scale.set(1.35, 1.15, 1);
  group.add(hearthGlow);

  // Rising glowing ember spark particles inside the fireplace hearth & flue
  const emberCount = 36;
  const emberPositions = new Float32Array(emberCount * 3);
  const emberColors = new Float32Array(emberCount * 3);
  const emberPhases = new Float32Array(emberCount);
  const emberSpeeds = new Float32Array(emberCount);
  const emberSeedX = new Float32Array(emberCount);
  const emberSeedZ = new Float32Array(emberCount);
  const emberBaseRGB = new Float32Array(emberCount * 3);

  for (let i = 0; i < emberCount; i++) {
    emberPhases[i] = rng();
    emberSpeeds[i] = 0.28 + rng() * 0.36;
    emberSeedX[i] = (rng() - 0.5) * 0.34;
    emberSeedZ[i] = (rng() - 0.5) * 0.56;
    const hot = rng();
    // Palette from bright golden-yellow sparks to rich warm ember-orange & deep cherry
    const r = 1.65 + hot * 0.75;
    const g = 0.38 + hot * 0.88;
    const b = 0.08 + hot * 0.24;
    emberBaseRGB[i * 3] = r;
    emberBaseRGB[i * 3 + 1] = g;
    emberBaseRGB[i * 3 + 2] = b;
    emberColors[i * 3] = r;
    emberColors[i * 3 + 1] = g;
    emberColors[i * 3 + 2] = b;
    emberPositions[i * 3] = 2.55 + emberSeedX[i];
    emberPositions[i * 3 + 1] = foundH + 0.26;
    emberPositions[i * 3 + 2] = -0.85 + emberSeedZ[i];
  }

  const emberGeo = track(new THREE.BufferGeometry());
  const emberPosAttr = new THREE.BufferAttribute(emberPositions, 3);
  const emberColAttr = new THREE.BufferAttribute(emberColors, 3);
  emberGeo.setAttribute('position', emberPosAttr);
  emberGeo.setAttribute('color', emberColAttr);

  const emberMat = track(
    new THREE.PointsMaterial({
      size: 0.14,
      map: bank.glowTexture,
      vertexColors: true,
      transparent: true,
      opacity: 0.92,
      blending: THREE.AdditiveBlending,
      depthWrite: false,
      sizeAttenuation: true,
      toneMapped: false,
    }),
  );
  const emberPoints = new THREE.Points(emberGeo, emberMat);
  emberPoints.frustumCulled = false;
  group.add(emberPoints);

  // Cozy Armchair angled toward the fireplace
  const chairGroup = new THREE.Group();
  chairGroup.position.set(0.92, foundH + 0.02, -0.15);
  chairGroup.rotation.y = Math.PI * 0.52;
  const chSeat = new THREE.Mesh(track(new THREE.BoxGeometry(0.76, 0.18, 0.72)), bank.fabricRedMat);
  chSeat.position.y = 0.38;
  chairGroup.add(chSeat);
  const chBack = new THREE.Mesh(track(new THREE.BoxGeometry(0.76, 0.68, 0.16)), bank.fabricRedMat);
  chBack.position.set(0, 0.76, -0.28);
  chBack.rotation.x = -0.12;
  chairGroup.add(chBack);
  for (const sx of [-0.34, 0.34]) {
    const arm = new THREE.Mesh(track(new THREE.BoxGeometry(0.12, 0.28, 0.72)), bank.darkTimberMat);
    arm.position.set(sx, 0.52, 0);
    chairGroup.add(arm);
    for (const sz of [-0.28, 0.28]) {
      const leg = new THREE.Mesh(track(new THREE.BoxGeometry(0.08, 0.3, 0.08)), bank.darkTimberMat);
      leg.position.set(sx, 0.15, sz);
      chairGroup.add(leg);
    }
  }
  const throwBlanket = new THREE.Mesh(track(new THREE.BoxGeometry(0.46, 0.08, 0.34)), bank.fabricCreamMat);
  throwBlanket.position.set(-0.08, 0.5, 0.18);
  throwBlanket.rotation.z = 0.08;
  chairGroup.add(throwBlanket);
  group.add(chairGroup);

  // Wooden Side Table & Toggleable Warm Table Lamp
  const tableTop = new THREE.Mesh(track(new THREE.CylinderGeometry(0.36, 0.34, 0.07, 10)), bank.logMat);
  tableTop.position.set(1.15, foundH + 0.66, -1.45);
  group.add(tableTop);
  const tableStem = new THREE.Mesh(track(new THREE.CylinderGeometry(0.06, 0.1, 0.62, 8)), bank.darkTimberMat);
  tableStem.position.set(1.15, foundH + 0.32, -1.45);
  group.add(tableStem);
  const tableBase = new THREE.Mesh(track(new THREE.CylinderGeometry(0.24, 0.26, 0.06, 10)), bank.darkTimberMat);
  tableBase.position.set(1.15, foundH + 0.05, -1.45);
  group.add(tableBase);

  const lampBase = new THREE.Mesh(track(new THREE.CylinderGeometry(0.08, 0.11, 0.22, 8)), bank.brassMat);
  lampBase.position.set(1.15, foundH + 0.8, -1.45);
  group.add(lampBase);
  const localLampShadeMat = track(bank.lampShadeMat.clone());
  const lampShade = new THREE.Mesh(track(new THREE.CylinderGeometry(0.11, 0.2, 0.24, 10, 1, true)), localLampShadeMat);
  lampShade.position.set(1.15, foundH + 1.02, -1.45);
  group.add(lampShade);

  // Bookshelf against back wall with colorful cloth-bound books
  const shelfGroup = new THREE.Group();
  shelfGroup.position.set(-0.45, foundH + 0.02, -2.14);
  for (const sx of [-0.62, 0.62]) {
    const side = new THREE.Mesh(track(new THREE.BoxGeometry(0.08, 1.86, 0.38)), bank.darkTimberMat);
    side.position.set(sx, 0.93, 0);
    shelfGroup.add(side);
  }
  const backBoard = new THREE.Mesh(track(new THREE.BoxGeometry(1.32, 1.86, 0.05)), bank.darkTimberMat);
  backBoard.position.set(0, 0.93, -0.17);
  shelfGroup.add(backBoard);
  const shelfPlankGeo = track(new THREE.BoxGeometry(1.32, 0.06, 0.38));
  const shelfPlankIM = new THREE.InstancedMesh(shelfPlankGeo, bank.darkTimberMat, 5);
  const bookTransforms: Array<{ x: number; y: number; z: number; sx: number; sy: number; rz: number; c: THREE.Color }> = [];
  for (let sy = 0; sy < 5; sy++) {
    const py = 0.08 + sy * 0.43;
    _imDummy.position.set(0, py, 0);
    _imDummy.rotation.set(0, 0, 0);
    _imDummy.scale.set(1, 1, 1);
    _imDummy.updateMatrix();
    shelfPlankIM.setMatrixAt(sy, _imDummy.matrix);
    if (sy < 4) {
      let bx = -0.5;
      while (bx < 0.48) {
        const bw = 0.055 + rng() * 0.035;
        const bh = 0.22 + rng() * 0.11;
        const mat = bank.bookMats[Math.floor(rng() * bank.bookMats.length)];
        bookTransforms.push({
          x: bx + bw * 0.5,
          y: py + 0.03 + bh * 0.5,
          z: 0.02,
          sx: bw,
          sy: bh,
          rz: (rng() - 0.5) * 0.08,
          c: mat.color,
        });
        bx += bw + 0.015;
      }
    }
  }
  shelfPlankIM.instanceMatrix.needsUpdate = true;
  shelfGroup.add(shelfPlankIM);
  if (bookTransforms.length > 0) {
    const bookGeo = track(new THREE.BoxGeometry(1, 1, 0.24));
    const bookBatchMat = track(new THREE.MeshStandardMaterial({ roughness: 0.88, metalness: 0.04 }));
    const bookIM = new THREE.InstancedMesh(bookGeo, bookBatchMat, bookTransforms.length);
    for (let i = 0; i < bookTransforms.length; i++) {
      const b = bookTransforms[i];
      _imDummy.position.set(b.x, b.y, b.z);
      _imDummy.rotation.set(0, 0, b.rz);
      _imDummy.scale.set(b.sx, b.sy, 1);
      _imDummy.updateMatrix();
      bookIM.setMatrixAt(i, _imDummy.matrix);
      bookIM.setColorAt(i, b.c);
    }
    bookIM.instanceMatrix.needsUpdate = true;
    if (bookIM.instanceColor) bookIM.instanceColor.needsUpdate = true;
    shelfGroup.add(bookIM);
  }
  group.add(shelfGroup);

  // Cozy Timber Bed with Pillow & Quilt (west-back corner)
  const bedGroup = new THREE.Group();
  bedGroup.position.set(-2.02, foundH + 0.02, -1.3);
  const bedFrame = new THREE.Mesh(track(new THREE.BoxGeometry(1.34, 0.32, 1.94)), bank.darkTimberMat);
  bedFrame.position.y = 0.2;
  bedGroup.add(bedFrame);
  const headboard = new THREE.Mesh(track(new THREE.BoxGeometry(1.38, 0.88, 0.1)), bank.logMat);
  headboard.position.set(0, 0.48, -0.94);
  bedGroup.add(headboard);
  const mattress = new THREE.Mesh(track(new THREE.BoxGeometry(1.22, 0.18, 1.8)), bank.fabricCreamMat);
  mattress.position.y = 0.42;
  bedGroup.add(mattress);
  const quilt = new THREE.Mesh(track(new THREE.BoxGeometry(1.26, 0.22, 1.3)), bank.fabricSlateMat);
  quilt.position.set(0, 0.44, 0.26);
  bedGroup.add(quilt);
  const pillow = new THREE.Mesh(track(new THREE.BoxGeometry(0.76, 0.14, 0.38)), bank.fabricCreamMat);
  pillow.position.set(0, 0.56, -0.62);
  bedGroup.add(pillow);
  const bedRunner = new THREE.Mesh(track(new THREE.BoxGeometry(1.29, 0.04, 0.44)), bank.fabricRedMat);
  bedRunner.position.set(0, 0.565, 0.62);
  bedGroup.add(bedRunner);
  group.add(bedGroup);

  // ---------------- ROOMPAINT FRAMED LANDSCAPES & LIVED-IN PROPS ----------------
  const addFramedPainting = (
    variantIdx: 0 | 1 | 2,
    px: number,
    py: number,
    pz: number,
    rotY: number,
    pw: number,
    ph: number,
  ) => {
    const pg = new THREE.Group();
    pg.position.set(px, py, pz);
    pg.rotation.y = rotY;
    const frame = new THREE.Mesh(track(new THREE.BoxGeometry(pw + 0.12, ph + 0.12, 0.055)), bank.darkTimberMat);
    pg.add(frame);
    const canvasMesh = new THREE.Mesh(track(new THREE.PlaneGeometry(pw, ph)), bank.paintingMats[variantIdx]);
    canvasMesh.position.z = 0.032;
    pg.add(canvasMesh);
    group.add(pg);
  };

  // Three warm painted valley canvases from RoomPaint.Land(1..3)
  addFramedPainting(0, 2.94, foundH + 2.16, -0.85, -Math.PI / 2, 0.92, 0.66); // above fireplace mantle
  addFramedPainting(1, -2.94, foundH + 1.98, -1.65, Math.PI / 2, 0.78, 0.58); // beside the bed
  addFramedPainting(2, -1.78, foundH + 1.84, 2.34, Math.PI, 0.72, 0.56); // inside beside front door

  // Mantle details: brass candlestick + wax taper + clay jar
  const candleBase = new THREE.Mesh(track(new THREE.CylinderGeometry(0.06, 0.08, 0.04, 8)), bank.brassMat);
  candleBase.position.set(2.58, foundH + 1.59, -0.35);
  group.add(candleBase);
  const candleWax = new THREE.Mesh(track(new THREE.CylinderGeometry(0.025, 0.027, 0.18, 7)), bank.fabricCreamMat);
  candleWax.position.set(2.58, foundH + 1.69, -0.35);
  group.add(candleWax);
  const candleFlame = new THREE.Mesh(track(new THREE.ConeGeometry(0.018, 0.055, 6)), bank.flameMat);
  candleFlame.position.set(2.58, foundH + 1.81, -0.35);
  group.add(candleFlame);

  const mantleJar = new THREE.Mesh(track(new THREE.CylinderGeometry(0.055, 0.068, 0.19, 8)), bank.clayMat);
  mantleJar.position.set(2.56, foundH + 1.665, -1.32);
  group.add(mantleJar);

  // Cast-iron tea kettle resting on the warm stone hearth slab
  const kettleBody = new THREE.Mesh(track(new THREE.SphereGeometry(0.135, 10, 8)), bank.ironMat);
  kettleBody.scale.set(1.0, 0.78, 1.0);
  kettleBody.position.set(2.26, foundH + 0.255, -1.35);
  group.add(kettleBody);
  const kettleLid = new THREE.Mesh(track(new THREE.CylinderGeometry(0.05, 0.065, 0.04, 8)), bank.brassMat);
  kettleLid.position.set(2.26, foundH + 0.365, -1.35);
  group.add(kettleLid);
  const kettleHandle = new THREE.Mesh(track(new THREE.TorusGeometry(0.12, 0.014, 5, 10, Math.PI)), bank.ironMat);
  kettleHandle.position.set(2.26, foundH + 0.31, -1.35);
  group.add(kettleHandle);

  // Side table lived-in journal + ceramic mug next to the warm lamp
  const openBookCover = new THREE.Mesh(track(new THREE.BoxGeometry(0.24, 0.022, 0.17)), bank.clayMat);
  openBookCover.position.set(0.98, foundH + 0.706, -1.32);
  openBookCover.rotation.y = 0.28;
  group.add(openBookCover);
  const openBookPages = new THREE.Mesh(track(new THREE.BoxGeometry(0.21, 0.018, 0.15)), bank.fabricCreamMat);
  openBookPages.position.set(0.98, foundH + 0.72, -1.32);
  openBookPages.rotation.y = 0.28;
  group.add(openBookPages);
  const mug = new THREE.Mesh(track(new THREE.CylinderGeometry(0.042, 0.038, 0.095, 8)), bank.clayMat);
  mug.position.set(1.32, foundH + 0.742, -1.28);
  group.add(mug);

  // Dried pine/herb bundles hanging from an overhead ceiling beam near the hearth
  for (let h = 0; h < 2; h++) {
    const bx = 1.65 + h * 0.42;
    const bz = -0.6;
    const cord = new THREE.Mesh(track(new THREE.CylinderGeometry(0.008, 0.008, 0.38, 5)), bank.fabricCreamMat);
    cord.position.set(bx, foundH + wallH - 0.36, bz);
    group.add(cord);
    const sprig = new THREE.Mesh(track(new THREE.ConeGeometry(0.085, 0.34, 6)), bank.herbMat);
    sprig.rotation.x = Math.PI;
    sprig.position.set(bx, foundH + wallH - 0.62, bz);
    group.add(sprig);
  }

  // Hanging porch brass lantern + cage + halo
  const lanternPos = new THREE.Vector3(-0.98, foundH + 2.22, D * 0.5 + porchD - 0.18);
  const lCap = new THREE.Mesh(track(new THREE.ConeGeometry(0.16, 0.12, 6)), bank.ironMat);
  lCap.position.set(lanternPos.x, lanternPos.y + 0.14, lanternPos.z);
  group.add(lCap);
  const lGlass = new THREE.Mesh(track(new THREE.CylinderGeometry(0.09, 0.075, 0.2, 6)), bank.lanternGlassMat);
  lGlass.position.copy(lanternPos);
  group.add(lGlass);
  const lBase = new THREE.Mesh(track(new THREE.CylinderGeometry(0.1, 0.12, 0.06, 6)), bank.ironMat);
  lBase.position.set(lanternPos.x, lanternPos.y - 0.12, lanternPos.z);
  group.add(lBase);
  const lanternHaloMat = track(
    new THREE.SpriteMaterial({
      map: bank.glowTexture,
      color: new THREE.Color(bank.palette.lanternGlow),
      transparent: true,
      opacity: 0.72,
      blending: THREE.AdditiveBlending,
      depthWrite: false,
    }),
  );
  const lanternHalo = new THREE.Sprite(lanternHaloMat);
  lanternHalo.position.copy(lanternPos);
  lanternHalo.scale.set(2.8, 2.8, 1);
  group.add(lanternHalo);

  // Warm lights (porch + fireplace hearth + toggleable table lamp)
  let porchLight: THREE.PointLight | null = null;
  let fireLight: THREE.PointLight | null = null;
  let lampLight: THREE.PointLight | null = null;
  if (enableLights) {
    porchLight = new THREE.PointLight(new THREE.Color(bank.palette.lanternGlow), 16, 18, 1.5);
    porchLight.position.set(lanternPos.x, lanternPos.y - 0.05, lanternPos.z + 0.45);
    group.add(porchLight);

    fireLight = new THREE.PointLight(new THREE.Color('#ff8f3a'), 14, 10, 1.4);
    fireLight.position.set(2.15, foundH + 0.72, -0.85);
    group.add(fireLight);

    lampLight = new THREE.PointLight(new THREE.Color('#ffd38b'), 8.5, 8.5, 1.6);
    lampLight.position.set(1.15, foundH + 1.12, -1.45);
    group.add(lampLight);
  }

  // Stone chimney & animated woodsmoke
  const chimX = W * 0.5 - 0.05;
  const chimZ = -0.85;
  const chimBase = new THREE.Mesh(track(new THREE.BoxGeometry(1.38, 3.8, 1.55)), bank.stoneMat);
  chimBase.position.set(chimX + 0.35, 1.6, chimZ);
  chimBase.castShadow = true;
  group.add(chimBase);
  const chimShaft = new THREE.Mesh(track(new THREE.BoxGeometry(1.06, 4.4, 1.16)), bank.stoneMat);
  chimShaft.position.set(chimX + 0.25, 4.95, chimZ);
  chimShaft.castShadow = true;
  group.add(chimShaft);
  const chimCap = new THREE.Mesh(track(new THREE.BoxGeometry(1.34, 0.16, 1.44)), bank.stoneMat);
  chimCap.position.set(chimX + 0.25, 7.22, chimZ);
  group.add(chimCap);
  const chimSnow = new THREE.Mesh(track(new THREE.BoxGeometry(1.26, 0.16, 1.36)), bank.snowRoofMat);
  chimSnow.position.set(chimX + 0.25, 7.36, chimZ);
  group.add(chimSnow);
  snowObjects.push(chimSnow);

  const smokePuffs: SmokePuff[] = [];
  const puffCount = 10;
  for (let i = 0; i < puffCount; i++) {
    const sMat = track(
      new THREE.SpriteMaterial({
        map: bank.smokeTexture,
        color: new THREE.Color(bank.palette.smokeColor),
        transparent: true,
        opacity: 0.4,
        depthWrite: false,
      }),
    );
    const sp = new THREE.Sprite(sMat);
    group.add(sp);
    smokePuffs.push({
      sprite: sp,
      phase: i / puffCount,
      speed: 0.085 + (i % 3) * 0.012,
      driftX: 1.5 + (i % 4) * 0.35,
      driftZ: 0.45 + ((i * 7) % 5) * 0.18,
    });
  }

  // Exterior: Stacked Split Firewood Rack under the West Eave
  const rackBase = new THREE.Mesh(track(new THREE.BoxGeometry(0.66, foundH + 0.35, 1.24)), bank.darkTimberMat);
  rackBase.position.set(-W * 0.5 - 0.52, (foundH + 0.02) * 0.5 - 0.16, 1.55);
  rackBase.castShadow = true;
  rackBase.receiveShadow = true;
  group.add(rackBase);
  const fwLogGeo = track(new THREE.CylinderGeometry(0.085, 0.095, 0.56, 6));
  fwLogGeo.rotateZ(Math.PI / 2);
  const fwEvenIM = new THREE.InstancedMesh(fwLogGeo, bank.logMat, 12);
  const fwOddIM = new THREE.InstancedMesh(fwLogGeo, bank.logEndMat, 12);
  let fwEvenIdx = 0;
  let fwOddIdx = 0;
  for (let row = 0; row < 4; row++) {
    for (let col = 0; col < 6; col++) {
      _imDummy.position.set(-W * 0.5 - 0.52, foundH + 0.12 + row * 0.15, 1.1 + col * 0.18 + (rng() - 0.5) * 0.03);
      _imDummy.rotation.set(0, 0, 0);
      _imDummy.scale.set(1, 1, 1);
      _imDummy.updateMatrix();
      if (row % 2 === 0) fwEvenIM.setMatrixAt(fwEvenIdx++, _imDummy.matrix);
      else fwOddIM.setMatrixAt(fwOddIdx++, _imDummy.matrix);
    }
  }
  fwEvenIM.instanceMatrix.needsUpdate = true;
  fwOddIM.instanceMatrix.needsUpdate = true;
  group.add(fwEvenIM);
  group.add(fwOddIM);
  const fwSnow = new THREE.Mesh(track(new THREE.BoxGeometry(0.56, 0.12, 1.15)), bank.snowRoofMat);
  fwSnow.position.set(-W * 0.5 - 0.52, foundH + 0.72, 1.55);
  group.add(fwSnow);
  snowObjects.push(fwSnow);

  // Exterior: Grounded flagstone stepping stones (batched into 1 InstancedMesh)
  const slabGeo = track(new THREE.CylinderGeometry(0.46, 0.52, 0.14, 7));
  const pathOffsets: Array<[number, number, number]> = [
    [-0.15, 5.75, 1.05],
    [-0.65, 6.75, 0.92],
    [-1.45, 7.65, 1.12],
    [-2.45, 8.55, 0.88],
  ];
  const stonePathIM = new THREE.InstancedMesh(slabGeo, bank.stoneMat, pathOffsets.length);
  for (let i = 0; i < pathOffsets.length; i++) {
    const [sx, sz, sc] = pathOffsets[i];
    const wx = record.x + sx * cosR + sz * sinR;
    const wz = record.z - sx * sinR + sz * cosR;
    _imDummy.position.set(sx, world.sampleHeight(wx, wz) - baseY + 0.02, sz);
    _imDummy.scale.set(sc * 1.15, 1, sc * 0.88);
    _imDummy.rotation.set(0, sc * 2.3, 0);
    _imDummy.updateMatrix();
    stonePathIM.setMatrixAt(i, _imDummy.matrix);
  }
  stonePathIM.instanceMatrix.needsUpdate = true;
  stonePathIM.receiveShadow = true;
  group.add(stonePathIM);

  // Exterior: Snow-capped split-rail fence (batched into 3 InstancedMeshes)
  const fencePostGeo = track(new THREE.CylinderGeometry(0.065, 0.075, 1.35, 6));
  const fenceRailGeo = track(new THREE.CylinderGeometry(0.042, 0.042, 1.0, 6));
  fenceRailGeo.rotateZ(Math.PI / 2);
  const fenceSnowGeo = track(new THREE.CylinderGeometry(0.036, 0.036, 0.96, 6));
  fenceSnowGeo.rotateZ(Math.PI / 2);
  const fencePoints: Array<[number, number]> = [
    [-2.8, 5.4],
    [-4.8, 6.2],
    [-6.6, 7.2],
    [-8.2, 8.6],
  ];
  const fenceGroundY = fencePoints.map(([fx, fz]) => {
    const wx = record.x + fx * cosR + fz * sinR;
    const wz = record.z - fx * sinR + fz * cosR;
    return world.sampleHeight(wx, wz) - baseY;
  });
  const fencePostIM = new THREE.InstancedMesh(fencePostGeo, bank.darkTimberMat, fencePoints.length);
  const segCount = fencePoints.length - 1;
  const fenceRailIM = new THREE.InstancedMesh(fenceRailGeo, bank.darkTimberMat, segCount * 2);
  const fenceSnowIM = new THREE.InstancedMesh(fenceSnowGeo, bank.snowRoofMat, segCount);
  let railIdx = 0;
  for (let i = 0; i < fencePoints.length; i++) {
    const [fx, fz] = fencePoints[i];
    const gy = fenceGroundY[i];
    _imDummy.position.set(fx, gy + 0.42, fz);
    _imDummy.rotation.set(0, 0, (rng() - 0.5) * 0.06);
    _imDummy.scale.set(1, 1, 1);
    _imDummy.updateMatrix();
    fencePostIM.setMatrixAt(i, _imDummy.matrix);
    if (i < segCount) {
      const [nx, nz] = fencePoints[i + 1];
      const ngy = fenceGroundY[i + 1];
      const dx = nx - fx;
      const dz = nz - fz;
      const dy = ngy - gy;
      const span = Math.hypot(dx, dz, dy);
      const horizSpan = Math.hypot(dx, dz);
      const mx = (fx + nx) * 0.5;
      const mz = (fz + nz) * 0.5;
      const my = (gy + ngy) * 0.5;
      const yaw = -Math.atan2(dz, dx);
      const pitch = Math.atan2(dy, horizSpan);
      for (const ry of [0.36, 0.78]) {
        _imDummy.position.set(mx, my + ry, mz);
        _imDummy.rotation.set(0, yaw, pitch);
        _imDummy.scale.set(span, 1, 1);
        _imDummy.updateMatrix();
        fenceRailIM.setMatrixAt(railIdx++, _imDummy.matrix);
      }
      _imDummy.position.set(mx, my + 0.84, mz);
      _imDummy.rotation.set(0, yaw, pitch);
      _imDummy.scale.set(span, 1, 1);
      _imDummy.updateMatrix();
      fenceSnowIM.setMatrixAt(i, _imDummy.matrix);
    }
  }
  fencePostIM.instanceMatrix.needsUpdate = true;
  fencePostIM.castShadow = true;
  fenceRailIM.instanceMatrix.needsUpdate = true;
  fenceSnowIM.instanceMatrix.needsUpdate = true;
  group.add(fencePostIM);
  group.add(fenceRailIM);
  group.add(fenceSnowIM);
  snowObjects.push(fenceSnowIM);

  // ---------------- LIVE INTERACTION & REALISTIC DOOR PHYSICS STATE ----------------
  let doorOpen = false;
  let doorAngle = 0; // radians (0 = closed, 1.80 = swung inward into cabin)
  let doorVel = 0;
  let handleTimer = 0;
  let lampOn = true;
  let fireStoke = 1.0; // boosts to 1.85 when stoked, slowly relaxes to 1.0
  let sleeping = false;
  let sleepLerp = 0;

  const toLocal = (wx: number, wz: number) => {
    const dx = wx - record.x;
    const dz = wz - record.z;
    return {
      lx: dx * cosR - dz * sinR,
      lz: dx * sinR + dz * cosR,
    };
  };

  const toWorld = (lx: number, lz: number) => ({
    x: record.x + lx * cosR + lz * sinR,
    z: record.z - lx * sinR + lz * cosR,
  });

  const scratchLocal = { lx: 0, lz: 0 };

  return {
    id: record.id,
    group,
    update: (dt: number, time: number) => {
      // Realistic critically damped door swing with weight & latch settle
      const targetAngle = doorOpen ? 1.80 : 0.0;
      const stiffness = doorOpen ? 24 : 30;
      const damping = doorOpen ? 8.6 : 9.4;
      const subSteps = 2;
      const sdt = Math.min(dt, 0.05) / subSteps;
      for (let s = 0; s < subSteps; s++) {
        const err = targetAngle - doorAngle;
        const accel = err * stiffness - doorVel * damping;
        doorVel += accel * sdt;
        doorAngle += doorVel * sdt;
        if (!doorOpen && doorAngle < 0) {
          doorAngle = 0;
          if (doorVel < -0.1) doorVel *= -0.16; // crisp soft latch bounce
          else doorVel = 0;
        }
        if (doorOpen && doorAngle > 1.86) {
          doorAngle = 1.86;
          doorVel = 0;
        }
      }
      doorPivot.rotation.y = doorAngle;

      // Turning brass handle latch animation
      if (handleTimer > 0) {
        handleTimer = Math.max(0, handleTimer - dt);
        const hNorm = handleTimer / 0.36;
        handlePivot.rotation.z = -Math.sin(hNorm * Math.PI) * 0.42;
      } else {
        handlePivot.rotation.z = 0;
      }

      // Cozy bed quilt pull-up, gentle breathing & pillow indentation during sleep
      sleepLerp = THREE.MathUtils.damp(sleepLerp, sleeping ? 1 : 0, 3.6, dt);
      const breath = sleeping ? Math.sin(time * 1.45) * 0.022 : 0;
      quilt.position.z = THREE.MathUtils.lerp(0.26, -0.02, sleepLerp);
      quilt.scale.z = THREE.MathUtils.lerp(1.0, 1.12, sleepLerp);
      quilt.scale.y = THREE.MathUtils.lerp(1.0, 1.24, sleepLerp) + breath * 1.4;
      bedRunner.position.z = THREE.MathUtils.lerp(0.62, 0.44, sleepLerp);
      bedRunner.position.y = 0.565 + sleepLerp * 0.025 + breath * 0.4;
      pillow.scale.y = THREE.MathUtils.lerp(1.0, 0.72, sleepLerp);
      pillow.position.y = THREE.MathUtils.lerp(0.56, 0.535, sleepLerp);

      // Fireplace flicker, glowing ember bed & rising spark particles
      fireStoke = Math.max(1.0, fireStoke - dt * 0.05);
      const fireFlick = (1 + Math.sin(time * 7.8 + record.id) * 0.1 + Math.sin(time * 13.3) * 0.06) * fireStoke;
      for (let i = 0; i < flameCones.length; i++) {
        const fc = flameCones[i];
        const sy = 0.85 + Math.sin(time * (6.2 + i * 2.1) + i) * 0.22;
        fc.scale.set(1 + (fireStoke - 1) * 0.35, sy * fireStoke, 1 + (fireStoke - 1) * 0.35);
      }
      if (fireLight) fireLight.intensity = 14 * fireFlick;

      const bedPulse = 0.72 + Math.sin(time * 3.8 + record.id) * 0.14 + Math.sin(time * 9.1) * 0.08;
      emberBedMat.color.setRGB(2.2 * bedPulse * fireStoke, 0.68 * bedPulse * fireStoke, 0.14 * bedPulse);
      hearthGlowMat.opacity = clamp(0.42 * fireFlick, 0.25, 0.78);
      hearthGlow.scale.set(1.25 + fireFlick * 0.18, 1.05 + fireFlick * 0.2, 1);

      const speedMul = 0.88 + (fireStoke - 1.0) * 0.7;
      for (let i = 0; i < emberCount; i++) {
        const life = (emberPhases[i] + time * emberSpeeds[i] * speedMul) % 1;
        const riseH = life * (0.98 + (fireStoke - 1.0) * 0.24);
        const curlX = Math.sin(life * 7.2 + time * 2.4 + i * 1.7) * (0.04 + life * 0.11);
        const curlZ = Math.cos(life * 6.1 + time * 2.1 + i * 2.3) * (0.06 + life * 0.14);
        // Drift gently slightly inward then up the back hearth wall
        emberPositions[i * 3] = 2.52 + emberSeedX[i] * (1 - life * 0.45) + curlX;
        emberPositions[i * 3 + 1] = foundH + 0.24 + riseH;
        emberPositions[i * 3 + 2] = -0.85 + emberSeedZ[i] * (1 - life * 0.35) + curlZ;

        const fade = Math.sin(life * Math.PI) * (1 - life * 0.42);
        const twinkle = 0.72 + 0.28 * Math.sin(time * 16.0 + i * 4.3);
        const bright = fade * twinkle * (0.85 + (fireStoke - 1.0) * 0.55);
        emberColors[i * 3] = emberBaseRGB[i * 3] * bright;
        emberColors[i * 3 + 1] = emberBaseRGB[i * 3 + 1] * bright;
        emberColors[i * 3 + 2] = emberBaseRGB[i * 3 + 2] * bright;
      }
      emberPosAttr.needsUpdate = true;
      emberColAttr.needsUpdate = true;

      // Lamp state
      localLampShadeMat.emissiveIntensity = lampOn ? 1.5 : 0.02;
      if (lampLight) lampLight.intensity = lampOn ? 8.5 : 0;

      // Porch lantern gentle flicker
      const flick = 1 + Math.sin(time * 3.1 + record.id) * 0.06;
      if (porchLight) porchLight.intensity = 16 * flick;
      lanternHalo.scale.set(2.8 * flick, 2.8 * flick, 1);

      // Rising woodsmoke curl
      const smokeBoost = 0.4 + (fireStoke - 1) * 0.22;
      for (const p of smokePuffs) {
        const t = (p.phase + time * p.speed) % 1;
        const h = t * 9.5;
        const curlX = Math.sin(t * 5.2 + time * 0.5 + record.id) * 0.48 * t + t * t * p.driftX * 2.2;
        const curlZ = Math.cos(t * 4.1 + time * 0.4) * 0.36 * t + t * p.driftZ * 1.4;
        p.sprite.position.set(chimX + 0.25 + curlX, 7.5 + h, chimZ + curlZ);
        const s = 0.75 + t * 4.0;
        p.sprite.scale.set(s, s * 0.92, 1);
        (p.sprite.material as THREE.SpriteMaterial).opacity = Math.sin(t * Math.PI) * (1 - t * 0.35) * smokeBoost;
      }
    },

    getFloorHeight: (wx: number, wz: number, currentY: number) => {
      const cabinY = group.position.y;
      const local = toLocal(wx, wz);
      const lx = local.lx;
      const lz = local.lz;
      const floorTop = cabinY + foundH + 0.03;

      // Don't snap player down/up if they're flying way above the cabin roof
      if (currentY > floorTop + 3.2) return null;

      // Interior cabin floor
      if (Math.abs(lx) <= W * 0.5 - 0.1 && Math.abs(lz) <= D * 0.5 - 0.1) {
        return { y: floorTop, onWood: true };
      }
      // Front porch deck
      if (Math.abs(lx) <= porchW * 0.5 && lz >= D * 0.5 - 0.1 && lz <= D * 0.5 + porchD + 0.05) {
        return { y: floorTop, onWood: true };
      }
      // 3 front porch steps (smooth ramp descending from porch toward ground)
      if (Math.abs(lx) <= 1.1 && lz > D * 0.5 + porchD + 0.05 && lz <= D * 0.5 + porchD + 1.35) {
        const t = clamp((lz - (D * 0.5 + porchD + 0.05)) / 1.3, 0, 1);
        const stepY = floorTop * (1 - t) + world.sampleHeight(wx, wz) * t;
        return { y: stepY, onWood: true };
      }
      return null;
    },

    getCeilingHeight: (wx: number, wz: number, currentY: number) => {
      const cabinY = group.position.y;
      const local = toLocal(wx, wz);
      if (Math.abs(local.lx) <= W * 0.5 - 0.15 && Math.abs(local.lz) <= D * 0.5 - 0.15) {
        const ceil = cabinY + foundH + wallH - 0.18;
        if (currentY >= cabinY + foundH - 0.2 && currentY < ceil + 0.6) {
          return ceil;
        }
      }
      return null;
    },

    resolveCollision: (pos: { x: number; z: number }, playerY: number, radius: number, blockInterior = false) => {
      const cabinY = group.position.y;
      const relY = playerY - cabinY;
      // Above roof peak: no collision
      if (relY > foundH + wallH + 2.6) return;

      const local = toLocal(pos.x, pos.z);
      scratchLocal.lx = local.lx;
      scratchLocal.lz = local.lz;

      // Two iterative passes prevent snagging/clipping at wall corners and doorway jambs
      for (let pass = 0; pass < 2; pass++) {
        if (blockInterior && relY + 1.65 >= exteriorShell.minY && relY <= exteriorShell.maxY) {
          pushCircleOutOfBox(scratchLocal, exteriorShell, radius);
        }
        for (let i = 0; i < colliders.length; i++) {
          const b = colliders[i];
          if (relY + 1.65 < b.minY || relY > b.maxY) continue;
          pushCircleOutOfBox(scratchLocal, b, radius);
        }

        // Dynamic collision against the LIVE swinging front door leaf!
        if (!blockInterior && relY < foundH + doorH && relY + 1.65 > foundH) {
          const tipX = doorPivotX + Math.cos(doorAngle) * doorLeafW;
          const tipZ = doorPivotZ - Math.sin(doorAngle) * doorLeafW;
          pushCircleOutOfSegment(scratchLocal, doorPivotX, doorPivotZ, tipX, tipZ, radius + 0.06);
        }
      }

      if (scratchLocal.lx !== local.lx || scratchLocal.lz !== local.lz) {
        const resolved = toWorld(scratchLocal.lx, scratchLocal.lz);
        pos.x = resolved.x;
        pos.z = resolved.z;
      }
    },

    raycastWall: (ox: number, oy: number, oz: number, dx: number, dy: number, dz: number, maxDist: number): number | null => {
      const cabinY = group.position.y;
      const lo = toLocal(ox, oz);
      const lox = lo.lx;
      const loy = oy - cabinY;
      const loz = lo.lz;
      const ldx = dx * cosR - dz * sinR;
      const ldy = dy;
      const ldz = dx * sinR + dz * cosR;

      const intersectBox = (b: LocalBox): number | null => {
        let tMin = 0;
        let tMax = maxDist;
        const axes: Array<[number, number, number, number]> = [
          [lox, ldx, b.minX, b.maxX],
          [loy, ldy, b.minY, b.maxY],
          [loz, ldz, b.minZ, b.maxZ],
        ];
        for (let a = 0; a < 3; a++) {
          const [o, d, minV, maxV] = axes[a];
          if (Math.abs(d) < 1e-7) {
            if (o < minV || o > maxV) return null;
          } else {
            let t1 = (minV - o) / d;
            let t2 = (maxV - o) / d;
            if (t1 > t2) {
              const tmp = t1;
              t1 = t2;
              t2 = tmp;
            }
            if (t1 > tMin) tMin = t1;
            if (t2 < tMax) tMax = t2;
            if (tMin > tMax) return null;
          }
        }
        return tMin > 0.05 && tMin <= maxDist ? tMin : null;
      };

      let best: number | null = null;
      for (let i = 0; i < bulletWallBoxes.length; i++) {
        const hit = intersectBox(bulletWallBoxes[i]);
        if (hit !== null && (best === null || hit < best)) best = hit;
      }
      if (doorAngle < 0.25) {
        const doorHit = intersectBox(closedDoorBox);
        if (doorHit !== null && (best === null || doorHit < best)) best = doorHit;
      }
      return best;
    },

    findInteractable: (wx: number, wy: number, wz: number): CabinInteractable | null => {
      const cabinY = group.position.y;
      if (Math.abs(wy - (cabinY + foundH)) > 2.2) return null;
      const { lx, lz } = toLocal(wx, wz);

      // Door handle center (works smoothly whether open or closed)
      const doorCx = 0;
      const doorCz = D * 0.5 + 0.1;
      const dDoor = Math.hypot(lx - doorCx, lz - doorCz);

      // Table lamp
      const dLamp = Math.hypot(lx - 1.15, lz + 1.45);

      // Fireplace
      const dFire = Math.hypot(lx - 2.35, lz + 0.85);

      // Armchair facing the hearth
      const dChair = Math.hypot(lx - 0.92, lz + 0.15);

      // Cozy timber bed (sleep until dawn)
      const dBed = Math.hypot(lx + 2.02, lz + 1.3);

      let best: CabinInteractable | null = null;
      if (dDoor < 2.25) {
        best = {
          id: `door-${record.id}`,
          cabinId: record.id,
          kind: 'door',
          prompt: doorOpen ? 'Close door' : 'Open door',
          distance: dDoor,
        };
      }
      if (dLamp < 1.9 && (!best || dLamp < best.distance)) {
        best = {
          id: `lamp-${record.id}`,
          cabinId: record.id,
          kind: 'lamp',
          prompt: lampOn ? 'Lamp off' : 'Lamp on',
          distance: dLamp,
        };
      }
      if (dFire < 2.15 && (!best || dFire < best.distance)) {
        best = {
          id: `fire-${record.id}`,
          cabinId: record.id,
          kind: 'fire',
          prompt: 'Stoke fire',
          distance: dFire,
        };
      }
      if (dChair < 1.8 && (!best || dChair < best.distance)) {
        best = {
          id: `chair-${record.id}`,
          cabinId: record.id,
          kind: 'chair',
          prompt: 'Sit by fire',
          distance: dChair,
        };
      }
      if (dBed < 2.15 && (!best || dBed < best.distance)) {
        best = {
          id: `bed-${record.id}`,
          cabinId: record.id,
          kind: 'bed',
          prompt: 'Sleep until morning',
          distance: dBed,
        };
      }
      return best;
    },

    getSeatPose: () => {
      const seatWorld = toWorld(0.92, -0.15);
      const fireWorld = toWorld(2.55, -0.85);
      const yaw = Math.atan2(-(fireWorld.x - seatWorld.x), -(fireWorld.z - seatWorld.z));
      return {
        x: seatWorld.x,
        y: group.position.y + foundH + 0.92,
        z: seatWorld.z,
        yaw,
        pitch: -0.06,
      };
    },

    getBedPose: () => {
      const pillowW = toWorld(-2.02, -1.78);
      const standW = toWorld(-0.98, -0.82);
      const lookW = toWorld(1.25, 0.65);
      const yaw = Math.atan2(-(lookW.x - pillowW.x), -(lookW.z - pillowW.z));
      return {
        pillowX: pillowW.x,
        pillowY: group.position.y + foundH + 0.88,
        pillowZ: pillowW.z,
        standX: standW.x,
        standZ: standW.z,
        yaw,
        pitch: 0.34,
      };
    },

    setSleeping: (val: boolean) => {
      sleeping = val;
    },

    getFireplaceInfo: (wx: number, wy: number, wz: number) => {
      const cabinY = group.position.y;
      const { lx, lz } = toLocal(wx, wz);
      const inside =
        Math.abs(lx) <= W * 0.5 - 0.1 &&
        Math.abs(lz) <= D * 0.5 - 0.1 &&
        wy >= cabinY + foundH - 0.5 &&
        wy <= cabinY + foundH + wallH + 0.5;
      const dx = lx - 2.52;
      const dy = wy - (cabinY + foundH + 0.5);
      const dz = lz + 0.85;
      return {
        distance: Math.hypot(dx, dy, dz),
        inside,
        stoke: fireStoke,
      };
    },

    triggerInteract: (kind: CabinInteractableKind) => {
      if (kind === 'door') {
        doorOpen = !doorOpen;
        handleTimer = 0.36;
        doorVel += doorOpen ? 2.4 : -2.1;
        return doorOpen ? 'door-open' : 'door-close';
      }
      if (kind === 'lamp') {
        lampOn = !lampOn;
        return 'lamp';
      }
      if (kind === 'fire') {
        fireStoke = 1.9;
        return 'fire';
      }
      if (kind === 'chair') {
        return 'chair';
      }
      if (kind === 'bed') {
        return 'bed';
      }
      return null;
    },

    setSnowy: (snowy: boolean) => {
      for (let i = 0; i < snowObjects.length; i++) {
        snowObjects[i].visible = snowy;
      }
    },

    dispose: () => {
      disposables.forEach((d) => d.dispose());
    },
  };
}
