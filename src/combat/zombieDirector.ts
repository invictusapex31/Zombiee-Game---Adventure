import * as THREE from 'three';
import { clamp } from '../core/noise';
import { WALK_RADIUS, WATER_LEVEL } from '../world/constants';
import {
  COLLISION_SKIN,
  PLAYER_COLLIDER_RADIUS,
  SPAWN_CONFIG,
  ZOMBIE_STATS,
  ZombieKind,
  getDangerStage,
} from './combatConfig';
import { WorldData } from '../world/worldData';
import {
  CollidableZombie,
  resolvePlayerAgainstZombies,
  resolveZombieCollisions,
} from './zombieCollision';
import { ZombieRig, buildZombieRig } from './zombieModel';

type ZombieState = 'wander' | 'chase' | 'windup' | 'dead';

interface ActiveZombie extends CollidableZombie {
  kind: ZombieKind;
  rig: ZombieRig;
  yaw: number;
  hp: number;
  maxHp: number;
  state: ZombieState;
  wanderTargetX: number;
  wanderTargetZ: number;
  wanderTimer: number;
  investigateX: number | null;
  investigateZ: number | null;
  investigateTimer: number;
  attackCooldown: number;
  windupTimer: number;
  lungeTimer: number;
  hitFlash: number;
  hurtTiltX: number;
  hurtTiltZ: number;
  deathTimer: number;
  deathFallDir: number;
  walkPhase: number;
  stuckTimer: number;
  lastProgressX: number;
  lastProgressZ: number;
  steerBias: -1 | 1;
  groanTimer: number;
}

export interface ZombieDirectorFrameInput {
  dt: number;
  time: number;
  playerX: number;
  playerY: number;
  playerZ: number;
  camForwardX: number;
  camForwardZ: number;
  unlockedChapters: number;
  spawningAllowed: boolean; // false during title, paint, journal, glide, seated, flying, inside cabin
  playerInSafeShelter: boolean;
  playerFlying?: boolean;
  resolveObstacleCollision: (pos: { x: number; z: number }, y: number, radius: number) => void;
  getGroundHeight?: (x: number, z: number, currentY: number) => number;
  isPointInsideCabin: (x: number, y: number, z: number, margin: number) => boolean;
  onPlayerDamaged: (amount: number) => void;
  onGroan: (heavy: boolean) => void;
}

export interface ZombieShotHit {
  zombieId: number;
  kind: ZombieKind;
  killed: boolean;
  headshot: boolean;
  point: THREE.Vector3;
  normal: THREE.Vector3;
}

export class ZombieDirector {
  readonly group = new THREE.Group();
  private readonly zombies: ActiveZombie[] = [];
  private readonly raycaster = new THREE.Raycaster();
  private readonly flashColor = new THREE.Color('#ffd3a8');
  private readonly tmpPos = { x: 0, z: 0 };
  private nextId = 1;
  private spawnTimer = 3.2;
  private bossSpawned = false;
  private totalKills = 0;

  constructor(private world: WorldData) {}

  setWorld(world: WorldData): void {
    this.world = world;
    this.resetAll();
  }

  resetAll(): void {
    for (const z of this.zombies) {
      this.group.remove(z.rig.group);
      z.rig.dispose();
    }
    this.zombies.length = 0;
    this.spawnTimer = 3.2;
    this.bossSpawned = false;
    this.totalKills = 0;
  }

  /**
   * Resolves horizontal player-vs-zombie cylinder collision so the player
   * slides cleanly around active zombies instead of passing through them.
   */
  resolvePlayerCollision(
    pos: { x: number; z: number },
    playerY: number,
    radius = PLAYER_COLLIDER_RADIUS,
  ): boolean {
    if (this.zombies.length === 0) return false;
    return resolvePlayerAgainstZombies(pos, playerY, radius, this.zombies, COLLISION_SKIN);
  }

  clearNearby(px: number, pz: number, minDist = SPAWN_CONFIG.minRespawnClearDist): void {
    const minSq = minDist * minDist;
    for (let i = this.zombies.length - 1; i >= 0; i--) {
      const z = this.zombies[i];
      const dx = z.x - px;
      const dz = z.z - pz;
      if (dx * dx + dz * dz < minSq) {
        this.group.remove(z.rig.group);
        z.rig.dispose();
        this.zombies.splice(i, 1);
      }
    }
    this.spawnTimer = 4.5;
  }

  notifyGunshot(gx: number, gz: number, hearingRadius: number): void {
    const rSq = hearingRadius * hearingRadius;
    for (const z of this.zombies) {
      if (z.state === 'dead') continue;
      const dx = z.x - gx;
      const dz = z.z - gz;
      if (dx * dx + dz * dz <= rSq) {
        z.investigateX = gx;
        z.investigateZ = gz;
        z.investigateTimer = 14.0;
        if (z.state === 'wander') z.state = 'chase';
      }
    }
  }

  /**
   * Pushes nearby zombies inside a forward cone back cleanly (respecting walls),
   * canceling windup on lighter zombies so players have emergency melee breathing room.
   */
  shoveZombies(
    px: number,
    pz: number,
    fwdX: number,
    fwdZ: number,
    resolveObstacle: (pos: { x: number; z: number }, y: number, radius: number) => void,
    range = 2.85,
  ): number {
    const fLen = Math.hypot(fwdX, fwdZ) || 1;
    const fx = fwdX / fLen;
    const fz = fwdZ / fLen;
    let hitCount = 0;

    for (const z of this.zombies) {
      if (!z.alive) continue;
      const dx = z.x - px;
      const dz = z.z - pz;
      const dist = Math.hypot(dx, dz);
      if (dist > range + z.radius) continue;
      const nx = dist > 0.001 ? dx / dist : fx;
      const nz = dist > 0.001 ? dz / dist : fz;
      const dot = nx * fx + nz * fz;
      if (dot < 0.25 && dist > z.radius + 1.05) continue;

      hitCount++;
      const pushDist = (2.35 / Math.max(0.75, Math.sqrt(z.mass)));
      z.x += nx * pushDist;
      z.z += nz * pushDist;
      this.tmpPos.x = z.x;
      this.tmpPos.z = z.z;
      resolveObstacle(this.tmpPos, z.y, z.radius);
      z.x = this.tmpPos.x;
      z.z = this.tmpPos.z;
      z.hurtTiltX = -0.32;
      z.hitFlash = Math.max(z.hitFlash, 0.12);
      z.hp = Math.max(1, z.hp - 10);
      if (z.kind !== 'boss') {
        z.state = 'chase';
        z.windupTimer = 0;
        z.attackCooldown = Math.max(z.attackCooldown, 0.65);
      }
    }
    return hitCount;
  }

  get kills(): number {
    return this.totalKills;
  }

  get aliveCount(): number {
    let n = 0;
    for (const z of this.zombies) {
      if (z.state !== 'dead') n++;
    }
    return n;
  }

  getActiveBoss(): { name: string; health: number; maxHealth: number } | null {
    for (const z of this.zombies) {
      if (z.kind === 'boss' && z.state !== 'dead') {
        return {
          name: ZOMBIE_STATS.boss.label,
          health: z.hp,
          maxHealth: z.maxHp,
        };
      }
    }
    return null;
  }

  private pickZombieKind(weights: Partial<Record<ZombieKind, number>>): ZombieKind {
    const entries = Object.entries(weights) as Array<[ZombieKind, number]>;
    let sum = 0;
    for (const [, w] of entries) sum += w;
    if (sum <= 0) return 'shambler';
    let roll = Math.random() * sum;
    for (const [k, w] of entries) {
      roll -= w;
      if (roll <= 0) return k;
    }
    return entries[0][0];
  }

  private trySpawnOne(kind: ZombieKind, input: ZombieDirectorFrameInput): boolean {
    const fLen = Math.hypot(input.camForwardX, input.camForwardZ) || 1;
    const fx = input.camForwardX / fLen;
    const fz = input.camForwardZ / fLen;

    for (let attempt = 0; attempt < 22; attempt++) {
      const angle = Math.random() * Math.PI * 2;
      const dist =
        SPAWN_CONFIG.minSpawnDist +
        Math.random() * (SPAWN_CONFIG.maxSpawnDist - SPAWN_CONFIG.minSpawnDist);
      const sx = input.playerX + Math.cos(angle) * dist;
      const sz = input.playerZ + Math.sin(angle) * dist;

      // Stay well inside walkable valley bounds
      if (Math.hypot(sx, sz) > WALK_RADIUS - 10) continue;

      // Ensure spawn is out of camera's direct forward view cone
      const dx = sx - input.playerX;
      const dz = sz - input.playerZ;
      const dLen = Math.hypot(dx, dz) || 1;
      const sightDot = (dx / dLen) * fx + (dz / dLen) * fz;
      if (sightDot > SPAWN_CONFIG.maxSightDot) continue;

      // Avoid deep water & cabin safe interiors
      const h = this.world.sampleHeight(sx, sz);
      if (h <= WATER_LEVEL + 0.18) continue;
      if (input.isPointInsideCabin(sx, h, sz, SPAWN_CONFIG.safeCabinMargin)) continue;

      // Avoid overlapping other zombies on spawn
      if (this.zombies.some((o) => o.alive && Math.hypot(o.x - sx, o.z - sz) < 3.4)) continue;

      const id = this.nextId++;
      const stats = ZOMBIE_STATS[kind];
      const rig = buildZombieRig(kind, id);
      rig.group.position.set(sx, h, sz);
      const yaw = Math.atan2(input.playerX - sx, input.playerZ - sz);
      rig.group.rotation.y = yaw;
      this.group.add(rig.group);

      this.zombies.push({
        id,
        kind,
        rig,
        x: sx,
        y: h,
        z: sz,
        radius: stats.colliderRadius,
        height: 1.85 * stats.heightScale,
        mass: stats.mass,
        alive: true,
        yaw,
        hp: stats.maxHealth,
        maxHp: stats.maxHealth,
        state: 'wander',
        wanderTargetX: sx + (Math.random() - 0.5) * 18,
        wanderTargetZ: sz + (Math.random() - 0.5) * 18,
        wanderTimer: 2 + Math.random() * 4,
        investigateX: null,
        investigateZ: null,
        investigateTimer: 0,
        attackCooldown: 0.4,
        windupTimer: 0,
        lungeTimer: 0,
        hitFlash: 0,
        hurtTiltX: 0,
        hurtTiltZ: 0,
        deathTimer: 0,
        deathFallDir: Math.random() < 0.5 ? -1 : 1,
        walkPhase: Math.random() * Math.PI * 2,
        stuckTimer: 0,
        lastProgressX: sx,
        lastProgressZ: sz,
        steerBias: Math.random() < 0.5 ? -1 : 1,
        groanTimer: 3 + Math.random() * 6,
      });
      return true;
    }
    return false;
  }

  raycastShot(
    origin: THREE.Vector3,
    direction: THREE.Vector3,
    maxRange: number,
    baseDamage: number,
    headshotMult: number,
    knockbackBase = 0.36,
  ): ZombieShotHit | null {
    const targets: THREE.Object3D[] = [];
    for (const z of this.zombies) {
      if (z.state === 'dead') continue;
      for (const m of z.rig.hitMeshes) targets.push(m);
    }
    if (targets.length === 0) return null;

    this.raycaster.set(origin, direction);
    this.raycaster.near = 0.14;
    this.raycaster.far = maxRange;
    const hits = this.raycaster.intersectObjects(targets, false);
    if (hits.length === 0) return null;

    const hit = hits[0];
    const zId = hit.object.userData.zombieId as number;
    const isHead = Boolean(hit.object.userData.isHead);
    const z = this.zombies.find((entry) => entry.id === zId);
    if (!z || z.state === 'dead') return null;

    const dmg = Math.round(baseDamage * (isHead ? headshotMult : 1.0));
    z.hp = Math.max(0, z.hp - dmg);
    z.hitFlash = ZOMBIE_STATS[z.kind].hitFlashSeconds;
    z.hurtTiltX = isHead ? -0.34 : -0.18;
    z.hurtTiltZ = (Math.random() - 0.5) * 0.28;
    z.state = z.state === 'windup' && z.kind !== 'boss' && isHead ? 'chase' : (z.state === 'windup' ? 'windup' : 'chase');
    z.investigateX = origin.x;
    z.investigateZ = origin.z;
    z.investigateTimer = 18.0;

    let killed = false;
    if (z.hp <= 0) {
      z.state = 'dead';
      z.alive = false;
      z.deathTimer = ZOMBIE_STATS[z.kind].deathLingerSeconds;
      z.deathFallDir = Math.cos(z.yaw) * direction.z + Math.sin(z.yaw) * direction.x > 0 ? 1 : -1;
      z.rig.eyeMat.color.set('#2a2a2e');
      this.totalKills++;
      killed = true;
    } else {
      // Mass-scaled knockback stagger (resolved against player/obstacles on next tick)
      const kbScale = 1 / Math.max(0.7, Math.sqrt(z.mass));
      const kb = knockbackBase * kbScale * (isHead ? 1.25 : 1.0);
      z.x += direction.x * kb;
      z.z += direction.z * kb;
      // Enforce player boundary immediately so knockback can never push inside player
      const dxP = z.x - origin.x;
      const dzP = z.z - origin.z;
      const minD = PLAYER_COLLIDER_RADIUS + z.radius + COLLISION_SKIN;
      const d = Math.hypot(dxP, dzP);
      if (d > 0.001 && d < minD) {
        z.x = origin.x + (dxP / d) * minD;
        z.z = origin.z + (dzP / d) * minD;
      }
    }

    const normal = hit.face
      ? hit.face.normal.clone().transformDirection(hit.object.matrixWorld).normalize()
      : direction.clone().negate();

    return {
      zombieId: z.id,
      kind: z.kind,
      killed,
      headshot: isHead,
      point: hit.point.clone(),
      normal,
    };
  }

  update(input: ZombieDirectorFrameInput): void {
    const dt = input.dt;
    const stage = getDangerStage(input.unlockedChapters);

    // Spawner obeys safe zones, menus, painting mode, and hard caps
    if (input.spawningAllowed) {
      const alive = this.aliveCount;
      const cap = Math.min(stage.maxAlive, SPAWN_CONFIG.maxActiveZombiesHardCap);
      if (alive < cap) {
        this.spawnTimer -= dt;
        if (this.spawnTimer <= 0) {
          let spawned = false;
          if (stage.spawnBossOnce && !this.bossSpawned) {
            spawned = this.trySpawnOne('boss', input);
            if (spawned) {
              this.bossSpawned = true;
              input.onGroan(true);
            }
          } else {
            const kind = this.pickZombieKind(stage.weights);
            spawned = this.trySpawnOne(kind, input);
          }
          const span = stage.spawnIntervalMax - stage.spawnIntervalMin;
          this.spawnTimer = spawned
            ? stage.spawnIntervalMin + Math.random() * span
            : 2.0;
        }
      }
    }

    const canSeePlayer = input.spawningAllowed && !input.playerInSafeShelter;

    // Step 1: AI decisions & intended locomotion
    for (let i = this.zombies.length - 1; i >= 0; i--) {
      const z = this.zombies[i];
      const stats = ZOMBIE_STATS[z.kind];

      // Hit flash fade
      if (z.hitFlash > 0) {
        z.hitFlash = Math.max(0, z.hitFlash - dt);
        const f = z.hitFlash / stats.hitFlashSeconds;
        for (let m = 0; m < z.rig.tintedMats.length; m++) {
          z.rig.tintedMats[m].color.lerpColors(z.rig.baseColors[m], this.flashColor, f * 0.65);
        }
      } else {
        for (let m = 0; m < z.rig.tintedMats.length; m++) {
          z.rig.tintedMats[m].color.copy(z.rig.baseColors[m]);
        }
      }

      z.hurtTiltX = THREE.MathUtils.damp(z.hurtTiltX, 0, 10, dt);
      z.hurtTiltZ = THREE.MathUtils.damp(z.hurtTiltZ, 0, 10, dt);
      if (z.lungeTimer > 0) z.lungeTimer = Math.max(0, z.lungeTimer - dt);

      if (z.state === 'dead') {
        z.deathTimer -= dt;
        const fallT = clamp(1 - z.deathTimer / stats.deathLingerSeconds, 0, 1);
        const targetPitch = z.deathFallDir > 0 ? Math.PI * 0.48 : -Math.PI * 0.48;
        z.rig.bodyPivot.rotation.x = THREE.MathUtils.lerp(
          z.rig.bodyPivot.rotation.x,
          targetPitch,
          clamp(dt * 5.8, 0, 1),
        );
        z.rig.bodyPivot.rotation.z = THREE.MathUtils.lerp(
          z.rig.bodyPivot.rotation.z,
          0.16 * z.deathFallDir,
          clamp(dt * 4.2, 0, 1),
        );
        z.rig.leftKnee.rotation.x = THREE.MathUtils.lerp(z.rig.leftKnee.rotation.x, 0.55, clamp(dt * 5, 0, 1));
        z.rig.rightKnee.rotation.x = THREE.MathUtils.lerp(z.rig.rightKnee.rotation.x, 0.85, clamp(dt * 5, 0, 1));
        z.rig.leftArm.rotation.x = THREE.MathUtils.lerp(z.rig.leftArm.rotation.x, -0.4, clamp(dt * 4, 0, 1));
        z.rig.rightArm.rotation.x = THREE.MathUtils.lerp(z.rig.rightArm.rotation.x, 0.35, clamp(dt * 4, 0, 1));
        z.rig.jawGroup.rotation.x = THREE.MathUtils.lerp(z.rig.jawGroup.rotation.x, 0.54, clamp(dt * 5, 0, 1));
        z.rig.group.position.y =
          Math.max(WATER_LEVEL + 0.05, this.world.sampleHeight(z.x, z.z)) -
          Math.max(0, fallT - 0.58) * 0.9;
        if (z.deathTimer <= 0) {
          this.group.remove(z.rig.group);
          z.rig.dispose();
          this.zombies.splice(i, 1);
        }
        continue;
      }

      z.attackCooldown = Math.max(0, z.attackCooldown - dt);
      const dxP = input.playerX - z.x;
      const dzP = input.playerZ - z.z;
      const distP = Math.hypot(dxP, dzP);

      if (canSeePlayer && distP <= stats.detectRadius) {
        z.state = z.state === 'windup' ? 'windup' : 'chase';
        z.investigateX = input.playerX;
        z.investigateZ = input.playerZ;
        z.investigateTimer = 8.0;
      } else if (z.investigateTimer > 0) {
        z.investigateTimer -= dt;
        if (z.investigateTimer <= 0) {
          z.investigateX = null;
          z.investigateZ = null;
          if (z.state === 'chase') z.state = 'wander';
        }
      }

      if (!canSeePlayer && z.state === 'windup') {
        z.state = 'chase';
        z.windupTimer = 0;
      }

      // Despawn far-away non-boss zombies behind the player so memory stays tight
      if (z.kind !== 'boss' && distP > 115) {
        this.group.remove(z.rig.group);
        z.rig.dispose();
        this.zombies.splice(i, 1);
        continue;
      }

      // Occasional eerie groan within earshot
      z.groanTimer -= dt;
      if (z.groanTimer <= 0 && distP < 26 && input.spawningAllowed) {
        z.groanTimer = 5.5 + Math.random() * 8.0;
        input.onGroan(z.kind === 'tank' || z.kind === 'boss');
      }

      let moveSpeed = 0;
      let targetX = z.x;
      let targetZ = z.z;
      const minStandOff = PLAYER_COLLIDER_RADIUS + z.radius + COLLISION_SKIN + 0.14;

      if (z.state === 'windup') {
        z.windupTimer -= dt;
        const aimYaw = Math.atan2(dxP, dzP);
        z.yaw = lerpAngle(z.yaw, aimYaw, clamp(dt * 9, 0, 1));
        if (z.windupTimer <= 0) {
          if (canSeePlayer && distP <= stats.attackRange + 0.42) {
            input.onPlayerDamaged(stats.damage);
          }
          z.lungeTimer = 0.24;
          z.attackCooldown = stats.attackCooldown;
          z.state = 'chase';
        }
      } else if (z.state === 'chase') {
        if (canSeePlayer && distP <= stats.attackRange && z.attackCooldown <= 0) {
          z.state = 'windup';
          z.windupTimer = stats.attackWindup;
        } else if (distP > stats.loseInterestRadius && !z.investigateX) {
          z.state = 'wander';
        } else if (canSeePlayer && distP <= minStandOff) {
          // Hold realistic melee standoff distance right outside player collider
          const aimYaw = Math.atan2(dxP, dzP);
          z.yaw = lerpAngle(z.yaw, aimYaw, clamp(dt * 8, 0, 1));
          moveSpeed = 0;
        } else {
          targetX = canSeePlayer ? input.playerX : (z.investigateX ?? z.x);
          targetZ = canSeePlayer ? input.playerZ : (z.investigateZ ?? z.z);
          moveSpeed = stats.chaseSpeed;
          // Smoothly slow in the final 0.55m approaching player standoff ring
          if (canSeePlayer && distP < minStandOff + 0.55) {
            const ramp = clamp((distP - minStandOff) / 0.55, 0.15, 1);
            moveSpeed *= ramp;
          }
          if (!canSeePlayer && Math.hypot(targetX - z.x, targetZ - z.z) < 2.5) {
            z.state = 'wander';
          }
        }
      } else {
        // Calm aimless wander around the outer trail
        z.wanderTimer -= dt;
        const wd = Math.hypot(z.wanderTargetX - z.x, z.wanderTargetZ - z.z);
        if (z.wanderTimer <= 0 || wd < 2.2) {
          const ang = Math.random() * Math.PI * 2;
          const r = 8 + Math.random() * 14;
          z.wanderTargetX = clamp(z.x + Math.cos(ang) * r, -WALK_RADIUS + 14, WALK_RADIUS - 14);
          z.wanderTargetZ = clamp(z.z + Math.sin(ang) * r, -WALK_RADIUS + 14, WALK_RADIUS - 14);
          z.wanderTimer = 3.5 + Math.random() * 5.0;
        }
        targetX = z.wanderTargetX;
        targetZ = z.wanderTargetZ;
        moveSpeed = stats.walkSpeed;
      }

      if (moveSpeed > 0) {
        let dirX = targetX - z.x;
        let dirZ = targetZ - z.z;
        const len = Math.hypot(dirX, dirZ) || 1;
        dirX /= len;
        dirZ /= len;

        // Avoid deep water & steer gently around obstacles if stuck
        const lookX = z.x + dirX * 2.3;
        const lookZ = z.z + dirZ * 2.3;
        const waterAhead = this.world.sampleHeight(lookX, lookZ) <= WATER_LEVEL + 0.05;
        if (waterAhead || z.stuckTimer > 0.35) {
          const px = -dirZ * z.steerBias;
          const pz = dirX * z.steerBias;
          dirX = dirX * 0.25 + px * 0.9;
          dirZ = dirZ * 0.25 + pz * 0.9;
          const nl = Math.hypot(dirX, dirZ) || 1;
          dirX /= nl;
          dirZ /= nl;
        }

        // Steering separation + flanking bias so packs spread naturally around the player
        for (let j = 0; j < this.zombies.length; j++) {
          if (i === j) continue;
          const o = this.zombies[j];
          if (!o.alive) continue;
          const sx = z.x - o.x;
          const sz = z.z - o.z;
          const sd = Math.hypot(sx, sz);
          const avoidDist = z.radius + o.radius + 0.9;
          if (sd > 0.001 && sd < avoidDist) {
            const push = ((avoidDist - sd) / avoidDist) * 1.45;
            dirX += (sx / sd) * push;
            dirZ += (sz / sd) * push;
          }
        }
        const fLen = Math.hypot(dirX, dirZ) || 1;
        dirX /= fLen;
        dirZ /= fLen;

        const prevX = z.x;
        const prevZ = z.z;
        z.x += dirX * moveSpeed * dt;
        z.z += dirZ * moveSpeed * dt;

        // Keep zombies outside cabin interiors and resolve wall collisions cleanly
        this.tmpPos.x = z.x;
        this.tmpPos.z = z.z;
        input.resolveObstacleCollision(this.tmpPos, z.y, z.radius);
        z.x = this.tmpPos.x;
        z.z = this.tmpPos.z;

        const moved = Math.hypot(z.x - prevX, z.z - prevZ);
        if (moved < moveSpeed * dt * 0.25) {
          z.stuckTimer += dt;
          if (z.stuckTimer > SPAWN_CONFIG.stepTimeoutSeconds) {
            z.steerBias = z.steerBias === 1 ? -1 : 1;
            z.stuckTimer = 0.4;
          }
        } else if (Math.hypot(z.x - z.lastProgressX, z.z - z.lastProgressZ) > 0.8) {
          z.stuckTimer = 0;
          z.lastProgressX = z.x;
          z.lastProgressZ = z.z;
        }

        const wantYaw = Math.atan2(dirX, dirZ);
        z.yaw = lerpAngle(z.yaw, wantYaw, clamp(dt * 6.8, 0, 1));
        z.walkPhase += dt * moveSpeed * (z.kind === 'runner' ? 3.85 : z.kind === 'tank' ? 2.45 : 2.95);
      }
    }

    // Step 2: Iterative physics-based collision resolution (zombie<->zombie, obstacles, zombie<->player)
    // Always runs for ALL alive zombies including windup/attack/standoff so bodies never overlap!
    const playerBody =
      !input.playerFlying && !input.playerInSafeShelter
        ? {
            x: input.playerX,
            y: input.playerY,
            z: input.playerZ,
            radius: PLAYER_COLLIDER_RADIUS,
            height: 1.78,
          }
        : null;
    resolveZombieCollisions(
      this.zombies,
      playerBody,
      input.resolveObstacleCollision,
      COLLISION_SKIN,
      3,
    );

    // Step 3: Ground heights & expressive procedural animations
    for (let i = 0; i < this.zombies.length; i++) {
      const z = this.zombies[i];
      if (!z.alive) continue;
      const stats = ZOMBIE_STATS[z.kind];

      const terrainY = Math.max(WATER_LEVEL + 0.05, this.world.sampleHeight(z.x, z.z));
      z.y = input.getGroundHeight ? Math.max(terrainY, input.getGroundHeight(z.x, z.z, z.y)) : terrainY;
      z.rig.group.position.set(z.x, z.y, z.z);
      z.rig.group.rotation.y = z.yaw;

      const breathe = Math.sin(input.time * 1.9 + z.id * 1.7);
      const isRunner = z.kind === 'runner';
      const isHeavy = z.kind === 'tank' || z.kind === 'boss';

      if (z.state === 'windup') {
        const coil = clamp(1 - z.windupTimer / stats.attackWindup, 0, 1);
        z.rig.bodyPivot.rotation.x = -0.14 + coil * 0.42 + z.hurtTiltX;
        z.rig.bodyPivot.rotation.z = z.hurtTiltZ + Math.sin(coil * Math.PI) * 0.08;
        z.rig.leftArm.rotation.x = -2.45 + coil * 1.35;
        z.rig.rightArm.rotation.x = -2.15 + coil * 1.15;
        z.rig.jawGroup.rotation.x = 0.45 + Math.sin(coil * Math.PI) * 0.25;
        z.rig.scarfTail.rotation.x = 0.52 + coil * 0.25;
      } else if (z.lungeTimer > 0) {
        const f = z.lungeTimer / 0.24;
        z.rig.bodyPivot.rotation.x = 0.28 * f + z.hurtTiltX;
        z.rig.leftArm.rotation.x = -0.55 - 0.5 * f;
        z.rig.rightArm.rotation.x = -0.45 - 0.45 * f;
        z.rig.jawGroup.rotation.x = 0.48 * f + 0.18;
      } else if (z.state === 'chase' || z.state === 'wander') {
        const swing = Math.sin(z.walkPhase);
        const speedNorm = z.state === 'chase' ? 1 : 0.45;
        // Asymmetrical limping gait (right leg damaged & drags slightly behind)
        const strideAmp = isRunner ? 0.68 : isHeavy ? 0.4 : 0.52;
        z.rig.leftLeg.rotation.x = swing * strideAmp * (0.65 + speedNorm * 0.35);
        z.rig.rightLeg.rotation.x = -swing * (strideAmp * 0.66) + 0.14;
        z.rig.leftKnee.rotation.x = Math.max(0.06, -swing * (isRunner ? 0.72 : 0.52));
        z.rig.rightKnee.rotation.x = 0.3 + Math.max(0, swing * 0.26);

        const swayAmp = isHeavy ? 0.115 : isRunner ? 0.065 : 0.088;
        z.rig.bodyPivot.rotation.z = Math.sin(z.walkPhase) * swayAmp + z.hurtTiltZ;
        const lean = z.state === 'chase' ? (isRunner ? 0.32 : isHeavy ? 0.18 : 0.16) : 0.05;
        z.rig.bodyPivot.rotation.x = lean + breathe * 0.015 + z.hurtTiltX;

        const armBase = z.state === 'chase' ? (isRunner ? -1.38 : -1.16) : -0.32;
        const armSwing = isRunner ? 0.42 : 0.19;
        z.rig.leftArm.rotation.x = armBase + Math.cos(z.walkPhase) * armSwing;
        z.rig.rightArm.rotation.x = armBase - Math.cos(z.walkPhase) * (armSwing * 0.85) + 0.12;
        z.rig.leftArm.rotation.z = -0.06 + Math.sin(input.time * 1.4 + z.id) * 0.04;
        z.rig.rightArm.rotation.z = 0.09 - Math.sin(input.time * 1.6 + z.id) * 0.04;

        z.rig.scarfTail.rotation.x = 0.24 + speedNorm * 0.32 + Math.sin(z.walkPhase * 1.35) * 0.16;
        z.rig.scarfTail.rotation.z = 0.2 + Math.cos(input.time * 2.3 + z.id) * 0.14;
        z.rig.jawGroup.rotation.x = 0.24 + (z.state === 'chase' ? 0.14 : 0) + Math.sin(input.time * 2.5 + z.id) * 0.045;
      }

      // Subtle eerie head twitch & breathing
      const twitch = Math.pow(Math.max(0, Math.sin(input.time * 0.9 + z.id * 4.1)), 12) * 0.18;
      z.rig.headGroup.rotation.z =
        Math.sin(input.time * 1.35 + z.id) * 0.075 + twitch * z.steerBias + z.hurtTiltZ * 1.2;
      z.rig.headGroup.rotation.x = 0.11 + breathe * 0.025 + z.hurtTiltX * 1.1;
      z.rig.torsoScaleTarget?.(1 + breathe * 0.022);
    }
  }

  dispose(): void {
    this.resetAll();
  }
}

function lerpAngle(a: number, b: number, t: number): number {
  let diff = ((b - a + Math.PI) % (Math.PI * 2)) - Math.PI;
  if (diff < -Math.PI) diff += Math.PI * 2;
  return a + diff * t;
}
