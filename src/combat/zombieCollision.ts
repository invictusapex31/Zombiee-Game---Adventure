/**
 * Pure circle/cylinder physics collision solver for player <-> zombie and
 * zombie <-> zombie separation. Free of Three.js/DOM dependencies so it can
 * be unit tested deterministically in Node and used identically every frame.
 */

export interface CollidableZombie {
  id: number;
  x: number;
  y: number;
  z: number;
  radius: number;
  height: number;
  mass: number;
  alive: boolean;
}

export interface PlayerCollisionBody {
  x: number;
  y: number;
  z: number;
  radius: number;
  height?: number;
}

const EPS = 1e-5;

function fallbackAngle(idA: number, idB: number): number {
  // Deterministic non-zero unit direction when two bodies overlap at exact same point
  const h = Math.sin(idA * 12.9898 + idB * 78.233) * 43758.5453;
  return (h - Math.floor(h)) * Math.PI * 2;
}

/**
 * Checks vertical cylinder overlap so a player flying or standing high above
 * a zombie doesn't collide horizontally with it on the ground below.
 */
export function cylindersOverlapY(
  ay: number,
  aHeight: number,
  by: number,
  bHeight: number,
): boolean {
  return ay < by + bHeight && ay + aHeight > by;
}

/**
 * Hard-separates a moving player horizontally against all alive zombies so
 * the player slides smoothly around zombies and can never walk inside one.
 */
export function resolvePlayerAgainstZombies(
  playerPos: { x: number; z: number },
  playerY: number,
  playerRadius: number,
  zombies: readonly CollidableZombie[],
  skin = 0.05,
  playerHeight = 1.78,
): boolean {
  let collided = false;
  for (let pass = 0; pass < 3; pass++) {
    let any = false;
    for (let i = 0; i < zombies.length; i++) {
      const z = zombies[i];
      if (!z.alive) continue;
      if (!cylindersOverlapY(playerY, playerHeight, z.y, z.height)) continue;
      const minDist = playerRadius + z.radius + skin;
      let dx = playerPos.x - z.x;
      let dz = playerPos.z - z.z;
      const distSq = dx * dx + dz * dz;
      if (distSq >= minDist * minDist) continue;

      any = true;
      collided = true;
      let dist = Math.sqrt(distSq);
      if (dist < EPS) {
        const ang = fallbackAngle(0, z.id);
        dx = Math.cos(ang);
        dz = Math.sin(ang);
        dist = 1;
      } else {
        dx /= dist;
        dz /= dist;
      }
      const push = minDist - Math.sqrt(distSq);
      playerPos.x += dx * push;
      playerPos.z += dz * push;
    }
    if (!any) break;
  }
  return collided;
}

/**
 * Iterative multi-pass positional relaxation solving:
 *  1. Zombie <-> zombie separation (inverse-mass weighted so tanks/bosses hold ground)
 *  2. Static obstacle/cabin wall resolution callback
 *  3. Hard zombie <-> player boundary enforcement so zombies NEVER enter the player
 *
 * Works identically during wander, chase, windup, and attack frames from every angle.
 */
export function resolveZombieCollisions(
  zombies: CollidableZombie[],
  player: PlayerCollisionBody | null,
  resolveObstacle?: (pos: { x: number; z: number }, y: number, radius: number) => void,
  skin = 0.05,
  iterations = 3,
): void {
  const n = zombies.length;
  if (n === 0) return;
  const pHeight = player?.height ?? 1.78;
  const tmpPos = { x: 0, z: 0 };

  for (let pass = 0; pass < iterations; pass++) {
    // 1. Pairwise zombie-zombie separation (prevents stacking & merging)
    for (let i = 0; i < n; i++) {
      const a = zombies[i];
      if (!a.alive) continue;
      for (let j = i + 1; j < n; j++) {
        const b = zombies[j];
        if (!b.alive) continue;
        if (!cylindersOverlapY(a.y, a.height, b.y, b.height)) continue;

        const minDist = a.radius + b.radius + skin;
        let dx = b.x - a.x;
        let dz = b.z - a.z;
        const distSq = dx * dx + dz * dz;
        if (distSq >= minDist * minDist) continue;

        const dist = Math.sqrt(distSq);
        let nx: number;
        let nz: number;
        if (dist < EPS) {
          const ang = fallbackAngle(a.id, b.id);
          nx = Math.cos(ang);
          nz = Math.sin(ang);
        } else {
          nx = dx / dist;
          nz = dz / dist;
        }
        const overlap = minDist - dist;
        const invA = 1 / Math.max(0.1, a.mass);
        const invB = 1 / Math.max(0.1, b.mass);
        const invSum = invA + invB;
        const shareA = invA / invSum;
        const shareB = invB / invSum;

        a.x -= nx * overlap * shareA;
        a.z -= nz * overlap * shareA;
        b.x += nx * overlap * shareB;
        b.z += nz * overlap * shareB;
      }
    }

    // 2. Cabin walls / static obstacle collisions
    if (resolveObstacle) {
      for (let i = 0; i < n; i++) {
        const z = zombies[i];
        if (!z.alive) continue;
        tmpPos.x = z.x;
        tmpPos.z = z.z;
        resolveObstacle(tmpPos, z.y, z.radius);
        z.x = tmpPos.x;
        z.z = tmpPos.z;
      }
    }

    // 3. Hard player boundary push-out (zombies never penetrate the player body)
    if (player) {
      for (let i = 0; i < n; i++) {
        const z = zombies[i];
        if (!z.alive) continue;
        if (!cylindersOverlapY(player.y, pHeight, z.y, z.height)) continue;

        const minDist = player.radius + z.radius + skin;
        let dx = z.x - player.x;
        let dz = z.z - player.z;
        const distSq = dx * dx + dz * dz;
        if (distSq >= minDist * minDist) continue;

        const dist = Math.sqrt(distSq);
        let nx: number;
        let nz: number;
        if (dist < EPS) {
          const ang = fallbackAngle(z.id, 999);
          nx = Math.cos(ang);
          nz = Math.sin(ang);
        } else {
          nx = dx / dist;
          nz = dz / dist;
        }
        const push = minDist - dist;
        z.x += nx * push;
        z.z += nz * push;
      }
    }
  }
}
