import * as THREE from 'three';

const PLANTED = 0.64; // share of cycle each foot stays planted on snow
const WALK_PHASE = [0.25, 0.75, 0.0, 0.5]; // FL, FR, HL, HR

const _tmp = new THREE.Vector3();
const _along = new THREE.Vector3();
const _side = new THREE.Vector3();

/**
 * Four-foot planted gait solver so quadruped hooves stay anchored on sloped terrain
 * while the body moves forward, then lift smoothly to the next stride position.
 */
export class QuadrupedGait {
  private readonly feet = [
    new THREE.Vector3(),
    new THREE.Vector3(),
    new THREE.Vector3(),
    new THREE.Vector3(),
  ];
  private readonly from = [
    new THREE.Vector3(),
    new THREE.Vector3(),
    new THREE.Vector3(),
    new THREE.Vector3(),
  ];
  private readonly down = [true, true, true, true];
  private cycle = 0;
  private placed = false;

  constructor(
    private readonly home: THREE.Vector3[],
    private readonly stride: number,
    private readonly lift: number,
  ) {}

  getFoot(i: number): THREE.Vector3 {
    return this.feet[i];
  }

  tick(
    bodyX: number,
    bodyY: number,
    bodyZ: number,
    yaw: number,
    vx: number,
    vz: number,
    dt: number,
    groundY: (x: number, z: number) => number,
  ): void {
    const cy = Math.cos(yaw);
    const sy = Math.sin(yaw);
    const speed = Math.hypot(vx, vz);

    if (!this.placed) {
      this.placed = true;
      for (let i = 0; i < 4; i++) {
        const rx = bodyX + this.home[i].x * cy + this.home[i].z * sy;
        const rz = bodyZ - this.home[i].x * sy + this.home[i].z * cy;
        this.feet[i].set(rx, groundY(rx, rz), rz);
        this.from[i].copy(this.feet[i]);
        this.down[i] = true;
      }
      return;
    }

    const moving = speed > 0.05;
    let unsettled = false;
    if (!moving) {
      for (let i = 0; i < 4; i++) {
        const rx = bodyX + this.home[i].x * cy + this.home[i].z * sy;
        const rz = bodyZ - this.home[i].x * sy + this.home[i].z * cy;
        if (!this.down[i] || Math.hypot(this.feet[i].x - rx, this.feet[i].z - rz) > this.stride * 0.35) {
          unsettled = true;
          break;
        }
      }
    }

    if (moving || unsettled) {
      this.cycle = (this.cycle + Math.max(speed / this.stride, 0.9) * dt) % 1.0;
    }

    const period = this.stride / Math.max(speed, this.stride * 0.9);
    for (let i = 0; i < 4; i++) {
      const t = (this.cycle + WALK_PHASE[i]) % 1.0;
      const rx = bodyX + this.home[i].x * cy + this.home[i].z * sy;
      const rz = bodyZ - this.home[i].x * sy + this.home[i].z * cy;

      if (t < PLANTED || (!moving && !unsettled)) {
        if (!this.down[i]) {
          this.down[i] = true;
          this.feet[i].y = groundY(this.feet[i].x, this.feet[i].z);
        }
        this.from[i].copy(this.feet[i]);
        continue;
      }

      this.down[i] = false;
      const s = (t - PLANTED) / (1.0 - PLANTED);
      const lead = period * ((1.0 - s) * (1.0 - PLANTED) + PLANTED * 0.5);
      const tx = rx + vx * lead;
      const tz = rz + vz * lead;
      const ty = groundY(tx, tz);
      const smooth = s * s * (3 - 2 * s);
      this.feet[i].set(
        this.from[i].x + (tx - this.from[i].x) * smooth,
        this.from[i].y + (ty - this.from[i].y) * smooth + Math.sin(s * Math.PI) * this.lift,
        this.from[i].z + (tz - this.from[i].z) * smooth,
      );
    }
    void bodyY;
  }
}

/**
 * Two-bone leg IK solver computing the knee/hock world position between hip and ankle.
 */
export function solveKnee(
  hip: THREE.Vector3,
  ankle: THREE.Vector3,
  upperLen: number,
  lowerLen: number,
  bendDir: THREE.Vector3,
  out: THREE.Vector3,
): THREE.Vector3 {
  _along.subVectors(ankle, hip);
  const rawDist = _along.length();
  const clampedDist = Math.min(
    upperLen + lowerLen - 0.002,
    Math.max(Math.abs(upperLen - lowerLen) + 0.002, rawDist),
  );
  if (rawDist > 1e-5) _along.multiplyScalar(1 / rawDist);
  else _along.set(0, -1, 0);

  const a = (upperLen * upperLen - lowerLen * lowerLen + clampedDist * clampedDist) / (2 * clampedDist);
  const outMag = Math.sqrt(Math.max(0, upperLen * upperLen - a * a));
  const dot = bendDir.dot(_along);
  _side.copy(bendDir).addScaledVector(_along, -dot);
  if (_side.lengthSq() > 1e-6) _side.normalize();
  else _side.set(0, 0, 1);

  _tmp.copy(hip).addScaledVector(_along, a).addScaledVector(_side, outMag);
  return out.copy(_tmp);
}
