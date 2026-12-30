import * as THREE from 'three';
import { clamp } from '../core/noise';
import { WorldData } from '../world/worldData';
import { QuadrupedGait, solveKnee } from './gait';
import { AnimalState, Herd } from './herd';
import {
  CreatureMaterialBank,
  SharedCreatureGeos,
  buildButterflyGroup,
  buildDeerGroup,
  buildDuckGroup,
  buildFoxGroup,
  buildOwlGroup,
  buildRabbitGroup,
  buildSongbirdGroup,
  buildSquirrelGroup,
  createCreatureMaterialBank,
  createSharedCreatureGeos,
} from './models';

const FLOCK_COUNT = 9;
const MAX_FIREFLIES = 28;

interface ActiveBody {
  root: THREE.Object3D;
  pose: (a: AnimalState, dt: number) => void;
}

const _hip = new THREE.Vector3();
const _ankle = new THREE.Vector3();
const _knee = new THREE.Vector3();
const _dir = new THREE.Vector3();
const _bend = new THREE.Vector3();
const _down = new THREE.Vector3(0, -1, 0);
const _quat = new THREE.Quaternion();

/**
 * Renders and animates the living animals tracked by Herd:
 * - Deer (with stags) & fox with planted-hoof 2-bone IK gaits
 * - Rabbits hopping with squash/stretch
 * - Ground songbirds that flush into flight
 * - River ducks bobbing & dabbling
 * - Trunk-climbing squirrels & head-tracking owl
 * - Fluttering butterflies, single-draw-call fireflies & high bird skein
 */
export class WildlifeView {
  readonly group = new THREE.Group();

  private readonly geos: SharedCreatureGeos;
  private readonly bank: CreatureMaterialBank;
  private readonly bodies = new Map<number, ActiveBody>();
  private readonly groundFn: (x: number, z: number) => number;

  // Distant slow bird skein flying across the sky during daylight hours
  private readonly flockGroup = new THREE.Group();
  private readonly flockBirds: Array<{ root: THREE.Group; leftWing: THREE.Mesh; rightWing: THREE.Mesh }> = [];
  private flockX = 0;
  private flockY = 34;
  private flockZ = 0;
  private flockYaw = 1.22;
  private flockPlaced = false;

  // All fireflies batched into a single zero-GC Points draw call!
  private readonly fireflyPos = new Float32Array(MAX_FIREFLIES * 3);
  private readonly fireflyCol = new Float32Array(MAX_FIREFLIES * 3);
  private readonly fireflyGeo = new THREE.BufferGeometry();
  private readonly fireflyPosAttr: THREE.BufferAttribute;
  private readonly fireflyColAttr: THREE.BufferAttribute;
  private readonly fireflyMat: THREE.PointsMaterial;
  private readonly fireflyPoints: THREE.Points;

  private clock = 0;

  constructor(
    private world: WorldData,
    private herd: Herd,
    glowTexture: THREE.Texture,
  ) {
    this.geos = createSharedCreatureGeos();
    this.bank = createCreatureMaterialBank();
    this.groundFn = (x, z) => this.world.sampleHeight(x, z);

    // Distant skein of 9 birds
    for (let i = 0; i < FLOCK_COUNT; i++) {
      const bird = buildSongbirdGroup(this.geos, this.bank, 2, 2.5);
      this.flockGroup.add(bird.root);
      this.flockBirds.push(bird);
    }
    this.group.add(this.flockGroup);

    // Batched glowing fireflies
    for (let i = 0; i < MAX_FIREFLIES; i++) {
      this.fireflyPos[i * 3 + 1] = -999;
    }
    this.fireflyPosAttr = new THREE.BufferAttribute(this.fireflyPos, 3);
    this.fireflyColAttr = new THREE.BufferAttribute(this.fireflyCol, 3);
    this.fireflyPosAttr.setUsage(THREE.DynamicDrawUsage);
    this.fireflyColAttr.setUsage(THREE.DynamicDrawUsage);
    this.fireflyGeo.setAttribute('position', this.fireflyPosAttr);
    this.fireflyGeo.setAttribute('color', this.fireflyColAttr);
    this.fireflyMat = new THREE.PointsMaterial({
      size: 0.34,
      map: glowTexture,
      vertexColors: true,
      transparent: true,
      opacity: 0.95,
      blending: THREE.AdditiveBlending,
      depthWrite: false,
      sizeAttenuation: true,
      toneMapped: false,
    });
    this.fireflyPoints = new THREE.Points(this.fireflyGeo, this.fireflyMat);
    this.fireflyPoints.frustumCulled = false;
    this.group.add(this.fireflyPoints);
  }

  setWorld(world: WorldData): void {
    this.world = world;
    this.clearBodies();
  }

  private clearBodies(): void {
    for (const body of this.bodies.values()) {
      this.group.remove(body.root);
    }
    this.bodies.clear();
  }

  private createBody(a: AnimalState): ActiveBody {
    switch (a.kind) {
      case 'deer':
        return this.makeQuadruped(a, false);
      case 'fox':
        return this.makeQuadruped(a, true);
      case 'rabbit':
        return this.makeRabbit(a);
      case 'songbird':
        return this.makeSongbird(a);
      case 'duck':
        return this.makeDuck(a);
      case 'squirrel':
        return this.makeSquirrel();
      case 'owl':
        return this.makeOwl();
      default:
        return this.makeButterfly(a);
    }
  }

  private makeQuadruped(a: AnimalState, fox: boolean): ActiveBody {
    const isStag = !fox && a.seed > 0.65;
    const size = fox ? 1.0 : 0.92 + a.seed * 0.18;
    const hipY = fox ? 0.34 : 0.9;
    const upper = (fox ? 0.18 : 0.46) * size;
    const lower = (fox ? 0.19 : 0.48) * size;
    const halfX = fox ? 0.075 : 0.13;
    const foreZ = fox ? 0.17 : 0.3;
    const hindZ = fox ? -0.19 : -0.32;

    const model = fox
      ? buildFoxGroup(this.geos, this.bank)
      : buildDeerGroup(this.geos, this.bank, isStag, a.seed);
    model.root.scale.setScalar(size);

    const hipsLocal = [
      new THREE.Vector3(-halfX, hipY, foreZ),
      new THREE.Vector3(halfX, hipY, foreZ),
      new THREE.Vector3(-halfX, hipY, hindZ),
      new THREE.Vector3(halfX, hipY, hindZ),
    ];
    const homeOffsets = hipsLocal.map(
      (h, i) => new THREE.Vector3(h.x * size, 0, (h.z + (i < 2 ? 0.02 : -0.04)) * size),
    );
    const gait = new QuadrupedGait(homeOffsets, (fox ? 0.42 : 0.95) * size, (fox ? 0.06 : 0.11) * size);
    let graze = 0;

    return {
      root: model.root,
      pose: (animal, dt) => {
        model.root.position.set(animal.x, animal.y, animal.z);
        model.root.rotation.set(0, animal.yaw, 0);

        gait.tick(animal.x, animal.y, animal.z, animal.yaw, animal.vx, animal.vz, dt, this.groundFn);
        const speed = Math.hypot(animal.vx, animal.vz);
        const bob =
          Math.sin(animal.age * (fox ? 11 : 6.5)) * Math.min(speed, 1.5) * (fox ? 0.006 : 0.012);
        model.torso.position.y = hipY + (fox ? 0.03 : 0.04) + bob + Math.sin(animal.age * 1.7) * 0.004;

        const targetGraze = animal.mood === 'feeding' ? 1 : 0;
        const diff = targetGraze - graze;
        graze += Math.abs(diff) <= dt * 0.7 ? diff : Math.sign(diff) * dt * 0.7;
        const ease = graze * graze * (3 - 2 * graze);

        const foxTail = fox && 'tail' in model ? (model.tail as THREE.Object3D) : null;
        if (foxTail) {
          model.neck.rotation.set(ease * 1.0, Math.sin(animal.age * 0.6) * 0.2 * (1 - ease), 0);
          model.head.rotation.set(ease * 0.1, 0, 0);
          foxTail.rotation.set(
            -0.2 + speed * 0.1 + Math.sin(animal.age * 1.3) * 0.07,
            Math.sin(animal.age * 2.1) * 0.16,
            0,
          );
        } else {
          const reach =
            0.52 + ease * 1.88 + (animal.mood === 'going' ? 0.24 * (1 - ease) : 0) + Math.sin(animal.age * 3) * 0.035 * ease;
          model.neck.rotation.set(reach, 0, 0);
          const glance =
            animal.mood === 'looking' ? Math.sin(animal.age * 0.8 + animal.seed * 9) * 0.48 : 0;
          model.head.rotation.set(-reach + 0.14 + ease * 0.92, glance, 0);
        }

        // Convert world IK leg positions into root-local space cleanly
        const cy = Math.cos(animal.yaw);
        const sy = Math.sin(animal.yaw);
        const invScale = 1 / size;

        for (let i = 0; i < 4; i++) {
          const h = hipsLocal[i];
          const foot = gait.getFoot(i);
          _hip.set(
            animal.x + (h.x * cy + h.z * sy) * size,
            animal.y + (h.y + bob) * size,
            animal.z + (-h.x * sy + h.z * cy) * size,
          );
          _ankle.set(foot.x, foot.y + 0.04 * size, foot.z);
          const fSign = i < 2 ? 1 : -1;
          _bend.set(sy * fSign, 0, cy * fSign);
          solveKnee(_hip, _ankle, upper, lower, _bend, _knee);

          const leg = model.legs[i];
          // Place thigh, shin & hoof in model.root local space
          const lxH = ((_hip.x - animal.x) * cy - (_hip.z - animal.z) * sy) * invScale;
          const lyH = (_hip.y - animal.y) * invScale;
          const lzH = ((_hip.x - animal.x) * sy + (_hip.z - animal.z) * cy) * invScale;

          const lxK = ((_knee.x - animal.x) * cy - (_knee.z - animal.z) * sy) * invScale;
          const lyK = (_knee.y - animal.y) * invScale;
          const lzK = ((_knee.x - animal.x) * sy + (_knee.z - animal.z) * cy) * invScale;

          const lxA = ((_ankle.x - animal.x) * cy - (_ankle.z - animal.z) * sy) * invScale;
          const lyA = (_ankle.y - animal.y) * invScale;
          const lzA = ((_ankle.x - animal.x) * sy + (_ankle.z - animal.z) * cy) * invScale;

          leg.thigh.position.set(lxH, lyH, lzH);
          _dir.set(lxK - lxH, lyK - lyH, lzK - lzH);
          const uLen = Math.max(0.01, _dir.length());
          _dir.multiplyScalar(1 / uLen);
          _quat.setFromUnitVectors(_down, _dir);
          leg.thigh.quaternion.copy(_quat);
          leg.thigh.scale.set(fox ? 0.045 : i < 2 ? 0.07 : 0.09, uLen, fox ? 0.045 : i < 2 ? 0.07 : 0.09);

          leg.shin.position.set(lxK, lyK, lzK);
          _dir.set(lxA - lxK, lyA - lyK, lzA - lzK);
          const lLen = Math.max(0.01, _dir.length());
          _dir.multiplyScalar(1 / lLen);
          _quat.setFromUnitVectors(_down, _dir);
          leg.shin.quaternion.copy(_quat);
          leg.shin.scale.set(fox ? 0.025 : 0.036, lLen, fox ? 0.025 : 0.036);

          leg.hoof.position.set(lxA, Math.max(0, lyA - 0.035), lzA);
        }
      },
    };
  }

  private makeRabbit(a: AnimalState): ActiveBody {
    const model = buildRabbitGroup(this.geos, this.bank, a.seed);
    model.root.scale.setScalar(0.95 + a.seed * 0.25);
    return {
      root: model.root,
      pose: (animal, dt) => {
        model.root.position.set(animal.x, animal.y, animal.z);
        model.root.rotation.set(0, animal.yaw, 0);
        const stretch = Math.sin(animal.hop * Math.PI);
        model.body.scale.set(1, 1 - stretch * 0.12, 1 + stretch * 0.28);
        model.body.rotation.x = Math.sin(animal.hop * Math.PI * 2) * -0.32;
        const feeding = animal.mood === 'feeding' && animal.hop === 0;
        const targetRx = feeding ? 0.58 + Math.sin(animal.age * 14) * 0.05 : -0.1;
        const targetRy = feeding ? 0 : Math.sin(animal.age * 0.9) * 0.44;
        const k = 1 - Math.exp(-8 * dt);
        model.head.rotation.x += (targetRx - model.head.rotation.x) * k;
        model.head.rotation.y += (targetRy - model.head.rotation.y) * k;
      },
    };
  }

  private makeSongbird(a: AnimalState): ActiveBody {
    const look = Math.min(1, Math.floor(a.seed * 2));
    const model = buildSongbirdGroup(this.geos, this.bank, look, 1.3);
    return {
      root: model.root,
      pose: (animal, dt) => {
        const flying = animal.mood === 'flying';
        model.root.position.set(animal.x, animal.y, animal.z);
        model.root.rotation.set(0, animal.yaw, 0);
        const peck = !flying && animal.hop === 0 && animal.mood === 'feeding' && ((animal.age + animal.seed * 3) % 1.4) < 0.28;
        const targetRx = peck ? 0.72 : flying ? 0.2 : 0;
        model.body.rotation.x += (targetRx - model.body.rotation.x) * (1 - Math.exp(-16 * dt));
        if (flying) {
          const beat = Math.sin(animal.age * 26) * 1.05;
          model.rightWing.rotation.set(-Math.PI * 0.5, 0, beat);
          model.leftWing.rotation.set(-Math.PI * 0.5, 0, -beat);
        } else {
          model.rightWing.rotation.set(-Math.PI * 0.5, 1.35, -1.0);
          model.leftWing.rotation.set(-Math.PI * 0.5, -1.35, 1.0);
        }
      },
    };
  }

  private makeDuck(a: AnimalState): ActiveBody {
    const model = buildDuckGroup(this.geos, this.bank, a.seed > 0.45);
    return {
      root: model.root,
      pose: (animal, dt) => {
        const speed = Math.hypot(animal.vx, animal.vz);
        const bob = Math.sin(animal.age * 2.2 + animal.seed * 9) * 0.014;
        model.root.position.set(animal.x, animal.y + bob - 0.02, animal.z);
        model.root.rotation.set(0, animal.yaw, 0);
        model.body.rotation.set(Math.sin(animal.age * 1.7) * 0.035, 0, Math.sin(animal.age * 5) * speed * 0.07);
        const dip = animal.mood === 'feeding' && ((animal.age + animal.seed * 8) % 6) < 1.5;
        const targetRx = dip ? 1.55 : 0;
        const targetRy = dip ? 0 : Math.sin(animal.age * 0.7) * 0.5;
        const k = 1 - Math.exp(-5 * dt);
        model.head.rotation.x += (targetRx - model.head.rotation.x) * k;
        model.head.rotation.y += (targetRy - model.head.rotation.y) * k;
      },
    };
  }

  private makeSquirrel(): ActiveBody {
    const root = buildSquirrelGroup(this.geos, this.bank);
    let heading = 1;
    return {
      root,
      pose: (animal, dt) => {
        if (Math.abs(animal.vy) > 0.18) {
          const t = Math.sign(animal.vy);
          heading += Math.sign(t - heading) * Math.min(Math.abs(t - heading), dt * 9);
        }
        root.position.set(animal.x, animal.y, animal.z);
        root.rotation.set(0, animal.yaw, heading >= 0 ? 0 : Math.PI);
      },
    };
  }

  private makeOwl(): ActiveBody {
    const model = buildOwlGroup(this.geos, this.bank);
    return {
      root: model.root,
      pose: (animal) => {
        const ax = animal.x - animal.homeX;
        const az = animal.z - animal.homeZ;
        const outYaw = Math.atan2(ax, az);
        const len = Math.hypot(ax, az) || 1;
        model.root.position.set(animal.x + (ax / len) * 0.08, animal.y, animal.z + (az / len) * 0.08);
        model.root.rotation.set(0, outYaw, 0);
        let d = (animal.yaw - outYaw + Math.PI) % (Math.PI * 2);
        if (d < 0) d += Math.PI * 2;
        d -= Math.PI;
        model.head.rotation.y = clamp(d, -2.35, 2.35);
      },
    };
  }

  private makeButterfly(a: AnimalState): ActiveBody {
    const model = buildButterflyGroup(this.geos, this.bank, Math.floor(a.seed * 3));
    return {
      root: model.root,
      pose: (animal) => {
        model.root.position.set(animal.x, animal.y, animal.z);
        model.root.rotation.set(-0.2, animal.yaw, 0);
        const beat = 0.45 + Math.sin(animal.age * 17 + animal.seed * 20) * 0.85;
        model.rightWing.rotation.set(-Math.PI * 0.5, beat, 0);
        model.leftWing.rotation.set(-Math.PI * 0.5, -beat, 0);
      },
    };
  }

  update(dt: number, walkerX: number, walkerZ: number, visible: boolean): void {
    this.group.visible = visible;
    if (!visible) return;

    this.clock += dt;
    const aliveIds = new Set<number>();
    let ffIdx = 0;

    for (let i = 0; i < this.herd.animals.length; i++) {
      const a = this.herd.animals[i];
      if (a.kind === 'firefly') {
        if (ffIdx < MAX_FIREFLIES) {
          const i3 = ffIdx * 3;
          this.fireflyPos[i3] = a.x;
          this.fireflyPos[i3 + 1] = a.y;
          this.fireflyPos[i3 + 2] = a.z;
          const pulse = clamp(Math.sin(a.age * 1.6 + a.seed * 40) * 1.4 + 0.45, 0.12, 1.0);
          this.fireflyCol[i3] = 1.6 * pulse;
          this.fireflyCol[i3 + 1] = 2.0 * pulse;
          this.fireflyCol[i3 + 2] = 0.72 * pulse;
          ffIdx++;
        }
        continue;
      }

      aliveIds.add(a.id);
      let body = this.bodies.get(a.id);
      if (!body) {
        body = this.createBody(a);
        this.bodies.set(a.id, body);
        this.group.add(body.root);
      }
      body.pose(a, dt);
    }

    // Park unused firefly slots safely offscreen
    for (let i = ffIdx; i < MAX_FIREFLIES; i++) {
      this.fireflyPos[i * 3 + 1] = -999;
      this.fireflyCol[i * 3] = 0;
      this.fireflyCol[i * 3 + 1] = 0;
      this.fireflyCol[i * 3 + 2] = 0;
    }
    this.fireflyPosAttr.needsUpdate = true;
    this.fireflyColAttr.needsUpdate = true;

    // Remove gone animal meshes
    for (const [id, body] of this.bodies.entries()) {
      if (!aliveIds.has(id)) {
        this.group.remove(body.root);
        this.bodies.delete(id);
      }
    }

    // Update distant high bird skein
    const showFlock = this.herd.hour < 0 || (this.herd.hour > 5.2 && this.herd.hour < 20.4);
    this.flockGroup.visible = showFlock;
    if (showFlock) {
      if (!this.flockPlaced || Math.hypot(this.flockX - walkerX, this.flockZ - walkerZ) > 185) {
        this.flockPlaced = true;
        this.flockYaw += 2.35;
        const fx = Math.sin(this.flockYaw);
        const fz = Math.cos(this.flockYaw);
        const rx = Math.cos(this.flockYaw);
        const rz = -Math.sin(this.flockYaw);
        this.flockX = walkerX - fx * 120 + rx * 26;
        this.flockZ = walkerZ - fz * 120 + rz * 26;
        this.flockY = 33;
      }
      this.flockYaw += Math.sin(this.clock * 0.07) * 0.05 * dt;
      this.flockX += Math.sin(this.flockYaw) * 6.2 * dt;
      this.flockZ += Math.cos(this.flockYaw) * 6.2 * dt;

      const cy = Math.cos(this.flockYaw);
      const sy = Math.sin(this.flockYaw);
      for (let i = 0; i < FLOCK_COUNT; i++) {
        const rank = Math.floor((i + 1) / 2);
        const side = i % 2 === 0 ? 1 : -1;
        const ox = side * rank * 1.9 + Math.sin(this.clock * 0.5 + i) * 0.35;
        const oy = Math.sin(this.clock * 0.7 + i * 2) * 0.45;
        const oz = -rank * 1.65 + Math.sin(this.clock * 0.4 + i * 3) * 0.3;
        const bird = this.flockBirds[i];
        bird.root.position.set(this.flockX + ox * cy + oz * sy, this.flockY + oy, this.flockZ - ox * sy + oz * cy);
        bird.root.rotation.set(0, this.flockYaw, 0);
        const effort = clamp(Math.sin(this.clock * 0.9 + i) * 1.6 + 0.7, 0, 1);
        const beat = 0.14 + (Math.sin(this.clock * 8 + i * 1.3) * 0.72 - 0.14) * effort;
        bird.rightWing.rotation.set(-Math.PI * 0.5, 0, beat);
        bird.leftWing.rotation.set(-Math.PI * 0.5, 0, -beat);
      }
    }
  }

  dispose(): void {
    this.clearBodies();
    this.geos.dispose();
    this.bank.dispose();
    this.fireflyGeo.dispose();
    this.fireflyMat.dispose();
  }
}
