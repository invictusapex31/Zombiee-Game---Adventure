import assert from 'node:assert/strict';
import {
  COLLISION_SKIN,
  PLAYER_COLLIDER_RADIUS,
  WEAPONS,
  ZOMBIE_STATS,
} from '../combatConfig';
import {
  CollidableZombie,
  resolvePlayerAgainstZombies,
  resolveZombieCollisions,
} from '../zombieCollision';

function makeZombie(id: number, kind: 'shambler' | 'runner' | 'tank' | 'boss', x: number, z: number): CollidableZombie {
  const s = ZOMBIE_STATS[kind];
  return {
    id,
    x,
    y: 0,
    z,
    radius: s.colliderRadius,
    height: 1.85 * s.heightScale,
    mass: s.mass,
    alive: true,
  };
}

let passed = 0;
function test(name: string, fn: () => void) {
  fn();
  passed++;
  console.log(`PASS: ${name}`);
}

test('Zombie chasing straight into player never penetrates player body from any direction', () => {
  const dirs = [
    [1, 0],
    [-1, 0],
    [0, 1],
    [0, -1],
    [Math.SQRT1_2, Math.SQRT1_2],
    [-Math.SQRT1_2, Math.SQRT1_2],
  ];
  for (const [dx, dz] of dirs) {
    const player = { x: 10, y: 0, z: 10, radius: PLAYER_COLLIDER_RADIUS };
    const z = makeZombie(1, 'shambler', player.x + dx * 0.2, player.z + dz * 0.2);
    resolveZombieCollisions([z], player, undefined, COLLISION_SKIN, 3);
    const dist = Math.hypot(z.x - player.x, z.z - player.z);
    const expected = player.radius + z.radius + COLLISION_SKIN;
    assert.ok(dist >= expected - 1e-4, `expected ${dist} >= ${expected}`);
  }
});

test('Player walking directly into zombie is blocked and separated outside collider', () => {
  const z = makeZombie(2, 'tank', 5, 5);
  const pPos = { x: 5.1, z: 5.0 };
  const hit = resolvePlayerAgainstZombies(pPos, 0, PLAYER_COLLIDER_RADIUS, [z], COLLISION_SKIN);
  assert.equal(hit, true);
  const dist = Math.hypot(pPos.x - z.x, pPos.z - z.z);
  const expected = PLAYER_COLLIDER_RADIUS + z.radius + COLLISION_SKIN;
  assert.ok(dist >= expected - 1e-4, `expected ${dist} >= ${expected}`);
});

test('Multiple zombies targeting the exact same point separate cleanly without stacking', () => {
  const player = { x: 0, y: 0, z: 0, radius: PLAYER_COLLIDER_RADIUS };
  const pack: CollidableZombie[] = [
    makeZombie(1, 'shambler', 0, 0),
    makeZombie(2, 'runner', 0, 0),
    makeZombie(3, 'shambler', 0.01, -0.01),
    makeZombie(4, 'tank', -0.01, 0.01),
    makeZombie(5, 'boss', 0.02, 0.0),
  ];
  for (let step = 0; step < 8; step++) {
    resolveZombieCollisions(pack, player, undefined, COLLISION_SKIN, 4);
  }
  for (const z of pack) {
    const dp = Math.hypot(z.x - player.x, z.z - player.z);
    const minP = player.radius + z.radius + COLLISION_SKIN;
    assert.ok(dp >= minP - 1e-3, `zombie ${z.id} inside player: ${dp} < ${minP}`);
  }
  for (let i = 0; i < pack.length; i++) {
    for (let j = i + 1; j < pack.length; j++) {
      const d = Math.hypot(pack[i].x - pack[j].x, pack[i].z - pack[j].z);
      const minD = pack[i].radius + pack[j].radius + COLLISION_SKIN;
      assert.ok(d >= minD - 0.05, `zombies ${i} and ${j} stacked: ${d} < ${minD}`);
    }
  }
});

test('Dead zombies and players flying overhead skip horizontal collision', () => {
  const dead = makeZombie(1, 'shambler', 0, 0);
  dead.alive = false;
  const pPos = { x: 0.05, z: 0 };
  assert.equal(resolvePlayerAgainstZombies(pPos, 0, PLAYER_COLLIDER_RADIUS, [dead], COLLISION_SKIN), false);

  const live = makeZombie(2, 'boss', 0, 0);
  assert.equal(resolvePlayerAgainstZombies(pPos, 6.0, PLAYER_COLLIDER_RADIUS, [live], COLLISION_SKIN), false);
});

test('Multi-weapon configs are distinct, faster than legacy 1.85/s, and valid', () => {
  assert.equal(WEAPONS.length, 3);
  const ids = new Set(WEAPONS.map((w) => w.id));
  assert.equal(ids.size, 3);
  const rifle = WEAPONS.find((w) => w.id === 'rifle')!;
  const shotgun = WEAPONS.find((w) => w.id === 'shotgun')!;
  const carbine = WEAPONS.find((w) => w.id === 'carbine')!;
  assert.ok(rifle.fireRatePerSec > 3.0, 'rifle should fire faster than 3/sec');
  assert.ok(shotgun.pellets >= 5, 'shotgun should fire multiple pellets');
  assert.equal(carbine.auto, true, 'carbine should support hold-to-fire automatic');
  assert.ok(carbine.fireRatePerSec >= 7.0, 'carbine should be rapid-fire');
});

test('All zombie attack ranges exceed minimum collision separation', () => {
  for (const kind of Object.keys(ZOMBIE_STATS) as Array<keyof typeof ZOMBIE_STATS>) {
    const s = ZOMBIE_STATS[kind];
    const minSep = PLAYER_COLLIDER_RADIUS + s.colliderRadius + COLLISION_SKIN;
    assert.ok(s.attackRange > minSep + 0.4, `${kind} attackRange must exceed collision separation`);
  }
});

console.log(`ALL ${passed} COMBAT TESTS PASSED`);
