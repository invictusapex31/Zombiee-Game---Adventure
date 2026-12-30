import * as THREE from 'three';
import { clamp } from '../core/noise';
import { ValleyPalette } from '../core/palette';

const TRAIL_RES = 192;
const TRAIL_WORLD_SIZE = 24.0; // 12.5 cm per texel — crisp boot-sole prints & raised snow rims
const TEXELS_PER_METER = TRAIL_RES / TRAIL_WORLD_SIZE;
const HALF_TRAIL_CELLS = (TRAIL_RES >> 1) - 1;

const MAX_PUFFS = 180;
const SNOW_GRAVITY = -2.1;
const SNOW_DRAG = 3.2;

export interface SnowFootstepOptions {
  x: number;
  y: number;
  z: number;
  dirX: number;
  dirZ: number;
  side: -1 | 1;
  running: boolean;
  landingStrength?: number; // > 0 when landing from a jump/fall
}

/**
 * Procedural snow deformation (toroidal world-space DataTexture with oriented boot cavities
 * and displaced snow rims) plus a GC-free alpha-fading pooled snow puff particle emitter.
 */
export class SnowTrailSystem {
  readonly texture: THREE.DataTexture;
  readonly puffsMesh: THREE.Points;

  private readonly floatBuf = new Float32Array(TRAIL_RES * TRAIL_RES * 2); // R: depth, G: rim
  private readonly texData = new Uint8Array(TRAIL_RES * TRAIL_RES * 4);
  private texDirty = false;
  private hasActiveTrail = false;
  private decayTimer = 0;

  private centerCellX = NaN;
  private centerCellZ = NaN;
  private centerX = 0;
  private centerZ = 0;

  // Pooled snow puff particles (zero per-frame heap allocations)
  private readonly puffPos = new Float32Array(MAX_PUFFS * 3);
  private readonly puffVel = new Float32Array(MAX_PUFFS * 3);
  private readonly puffCol = new Float32Array(MAX_PUFFS * 3);
  private readonly puffAlpha = new Float32Array(MAX_PUFFS);
  private readonly puffSize = new Float32Array(MAX_PUFFS);
  private readonly puffStartSize = new Float32Array(MAX_PUFFS);
  private readonly puffAge = new Float32Array(MAX_PUFFS);
  private readonly puffLife = new Float32Array(MAX_PUFFS);
  private readonly puffPosAttr: THREE.BufferAttribute;
  private readonly puffAlphaAttr: THREE.BufferAttribute;
  private readonly puffSizeAttr: THREE.BufferAttribute;
  private readonly puffColAttr: THREE.BufferAttribute;
  private readonly puffMat: THREE.ShaderMaterial;
  private readonly puffGeo: THREE.BufferGeometry;
  private writeCursor = 0;
  private activePuffCount = 0;

  private readonly warmTint: THREE.Color;
  private readonly coolTint: THREE.Color;

  constructor(palette: ValleyPalette, puffTexture: THREE.Texture) {
    this.texture = new THREE.DataTexture(
      this.texData,
      TRAIL_RES,
      TRAIL_RES,
      THREE.RGBAFormat,
      THREE.UnsignedByteType,
    );
    this.texture.wrapS = THREE.RepeatWrapping;
    this.texture.wrapT = THREE.RepeatWrapping;
    this.texture.magFilter = THREE.LinearFilter;
    this.texture.minFilter = THREE.LinearFilter;
    this.texture.generateMipmaps = false;
    this.texture.colorSpace = THREE.NoColorSpace;
    this.texture.needsUpdate = true;

    this.warmTint = new THREE.Color(palette.snowLit);
    this.coolTint = new THREE.Color(palette.snowMid);

    // Park unused particles safely far below the terrain
    for (let i = 0; i < MAX_PUFFS; i++) {
      this.puffPos[i * 3 + 1] = -999;
      this.puffAge[i] = 1;
      this.puffLife[i] = 1;
      this.puffAlpha[i] = 0;
      this.puffSize[i] = 0.01;
    }

    this.puffGeo = new THREE.BufferGeometry();
    this.puffPosAttr = new THREE.BufferAttribute(this.puffPos, 3);
    this.puffColAttr = new THREE.BufferAttribute(this.puffCol, 3);
    this.puffAlphaAttr = new THREE.BufferAttribute(this.puffAlpha, 1);
    this.puffSizeAttr = new THREE.BufferAttribute(this.puffSize, 1);
    this.puffPosAttr.setUsage(THREE.DynamicDrawUsage);
    this.puffAlphaAttr.setUsage(THREE.DynamicDrawUsage);
    this.puffSizeAttr.setUsage(THREE.DynamicDrawUsage);
    this.puffColAttr.setUsage(THREE.DynamicDrawUsage);
    this.puffGeo.setAttribute('position', this.puffPosAttr);
    this.puffGeo.setAttribute('color', this.puffColAttr);
    this.puffGeo.setAttribute('aAlpha', this.puffAlphaAttr);
    this.puffGeo.setAttribute('aSize', this.puffSizeAttr);

    this.puffMat = new THREE.ShaderMaterial({
      transparent: true,
      depthWrite: false,
      uniforms: {
        uMap: { value: puffTexture },
        uScale: { value: 360.0 },
      },
      vertexShader: `
        attribute vec3 color;
        attribute float aAlpha;
        attribute float aSize;
        uniform float uScale;
        varying vec3 vColor;
        varying float vAlpha;
        void main() {
          vColor = color;
          vAlpha = aAlpha;
          vec4 mvPos = modelViewMatrix * vec4(position, 1.0);
          gl_PointSize = clamp(aSize * (uScale / max(-mvPos.z, 0.4)), 1.0, 96.0);
          gl_Position = projectionMatrix * mvPos;
        }
      `,
      fragmentShader: `
        uniform sampler2D uMap;
        varying vec3 vColor;
        varying float vAlpha;
        void main() {
          if (vAlpha <= 0.005) discard;
          vec4 tex = texture2D(uMap, gl_PointCoord);
          float alpha = tex.a * vAlpha * 0.72;
          if (alpha <= 0.005) discard;
          gl_FragColor = vec4(vColor, alpha);
          #include <tonemapping_fragment>
          #include <colorspace_fragment>
        }
      `,
    });

    this.puffsMesh = new THREE.Points(this.puffGeo, this.puffMat);
    this.puffsMesh.frustumCulled = false;
    this.puffsMesh.renderOrder = 4;
  }

  get size(): number {
    return TRAIL_WORLD_SIZE;
  }

  get isActive(): boolean {
    return this.hasActiveTrail;
  }

  get originX(): number {
    return this.centerX;
  }

  get originZ(): number {
    return this.centerZ;
  }

  private wrapIdx(i: number): number {
    const m = i % TRAIL_RES;
    return m < 0 ? m + TRAIL_RES : m;
  }

  private clearRow(gz: number): void {
    const iz = this.wrapIdx(gz);
    const rowOff = iz * TRAIL_RES;
    for (let ix = 0; ix < TRAIL_RES; ix++) {
      const f = (rowOff + ix) * 2;
      const t = (rowOff + ix) * 4;
      this.floatBuf[f] = 0;
      this.floatBuf[f + 1] = 0;
      this.texData[t] = 0;
      this.texData[t + 1] = 0;
    }
  }

  private clearCol(gx: number): void {
    const ix = this.wrapIdx(gx);
    for (let iz = 0; iz < TRAIL_RES; iz++) {
      const f = (iz * TRAIL_RES + ix) * 2;
      const t = (iz * TRAIL_RES + ix) * 4;
      this.floatBuf[f] = 0;
      this.floatBuf[f + 1] = 0;
      this.texData[t] = 0;
      this.texData[t + 1] = 0;
    }
  }

  /** Keep point-size scaling consistent across window resizes. */
  setViewportHeight(heightPx: number): void {
    this.puffMat.uniforms.uScale.value = Math.max(120, heightPx * 0.56);
  }

  /**
   * Advances toroidal window wrapping, gentle snow-drift fade, and active puff particle physics.
   */
  update(dt: number, focusX: number, focusZ: number): void {
    this.centerX = focusX;
    this.centerZ = focusZ;

    // Clear freshly exposed edge rows/columns when crossing toroidal window cell boundaries
    const newCellX = Math.floor(focusX * TEXELS_PER_METER);
    const newCellZ = Math.floor(focusZ * TEXELS_PER_METER);
    if (Number.isNaN(this.centerCellX)) {
      this.centerCellX = newCellX;
      this.centerCellZ = newCellZ;
    } else if (newCellX !== this.centerCellX || newCellZ !== this.centerCellZ) {
      const dx = newCellX - this.centerCellX;
      const dz = newCellZ - this.centerCellZ;
      if (Math.abs(dx) >= TRAIL_RES || Math.abs(dz) >= TRAIL_RES) {
        this.clearTrail();
      } else {
        if (dx > 0) {
          for (let i = 1; i <= dx; i++) this.clearCol(this.centerCellX + HALF_TRAIL_CELLS + i);
        } else if (dx < 0) {
          for (let i = 1; i <= -dx; i++) this.clearCol(this.centerCellX - HALF_TRAIL_CELLS - i);
        }
        if (dz > 0) {
          for (let i = 1; i <= dz; i++) this.clearRow(this.centerCellZ + HALF_TRAIL_CELLS + i);
        } else if (dz < 0) {
          for (let i = 1; i <= -dz; i++) this.clearRow(this.centerCellZ - HALF_TRAIL_CELLS - i);
        }
        if (this.hasActiveTrail) this.texDirty = true;
      }
      this.centerCellX = newCellX;
      this.centerCellZ = newCellZ;
    }

    // Gentle blowing-snow refill decay (~3.5 Hz, stops completely when trail buffer is empty)
    if (this.hasActiveTrail) {
      this.decayTimer += dt;
      if (this.decayTimer >= 0.28) {
        const decayDt = this.decayTimer;
        this.decayTimer = 0;
        const factor = Math.exp(-decayDt * 0.028); // soft fade over ~45–60s
        let anyRemaining = false;
        const fBuf = this.floatBuf;
        const tBuf = this.texData;
        for (let i = 0, p2 = 0, p4 = 0; i < TRAIL_RES * TRAIL_RES; i++, p2 += 2, p4 += 4) {
          let d = fBuf[p2];
          let r = fBuf[p2 + 1];
          if (d > 0.008 || r > 0.008) {
            d *= factor;
            r *= factor;
            if (d < 0.008) d = 0;
            if (r < 0.008) r = 0;
            fBuf[p2] = d;
            fBuf[p2 + 1] = r;
            tBuf[p4] = Math.round(clamp(d, 0, 1) * 255);
            tBuf[p4 + 1] = Math.round(clamp(r, 0, 1) * 255);
            if (d > 0 || r > 0) anyRemaining = true;
          }
        }
        this.hasActiveTrail = anyRemaining;
        this.texDirty = true;
      }
    }

    if (this.texDirty) {
      this.texture.needsUpdate = true;
      this.texDirty = false;
    }

    // Update pooled snow puffs (zero work when idle)
    if (this.activePuffCount > 0) {
      const drag = Math.exp(-SNOW_DRAG * dt);
      let alive = 0;
      for (let i = 0; i < MAX_PUFFS; i++) {
        const age = this.puffAge[i];
        const life = this.puffLife[i];
        if (age >= life) continue;

        const nextAge = age + dt;
        this.puffAge[i] = nextAge;
        const i3 = i * 3;
        if (nextAge >= life) {
          this.puffPos[i3 + 1] = -999;
          this.puffAlpha[i] = 0;
          continue;
        }

        alive++;
        this.puffVel[i3] *= drag;
        this.puffVel[i3 + 1] = this.puffVel[i3 + 1] * drag + SNOW_GRAVITY * dt;
        this.puffVel[i3 + 2] *= drag;

        this.puffPos[i3] += this.puffVel[i3] * dt;
        this.puffPos[i3 + 1] += this.puffVel[i3 + 1] * dt;
        this.puffPos[i3 + 2] += this.puffVel[i3 + 2] * dt;

        // Soft pop-in, outward bloom expansion, and clean alpha fade-out
        const t = nextAge / life;
        this.puffAlpha[i] = Math.min(1, t * 6.0) * (1 - t) * (1 - t);
        this.puffSize[i] = this.puffStartSize[i] * (0.65 + t * 1.9);
      }
      this.activePuffCount = alive;
      this.puffPosAttr.needsUpdate = true;
      this.puffAlphaAttr.needsUpdate = true;
      this.puffSizeAttr.needsUpdate = true;
    }
  }

  /**
   * Stamps a procedural boot-sole depression with displaced snow rim and emits powder puffs.
   */
  stampFootstep(opts: SnowFootstepOptions): void {
    const { x, y, z, running, landingStrength = 0 } = opts;
    let dx = opts.dirX;
    let dz = opts.dirZ;
    const len = Math.hypot(dx, dz);
    if (len > 1e-4) {
      dx /= len;
      dz /= len;
    } else {
      dx = 0;
      dz = -1;
    }
    // Right perpendicular vector for alternating left/right stride stance
    const rx = -dz;
    const rz = dx;

    if (landingStrength > 0) {
      // Double-boot wider landing impression + radial powder burst
      const s = clamp(landingStrength, 0.5, 1.8);
      this.stampPrint(x - rx * 0.16, z - rz * 0.16, dx, dz, 0.15, 0.25, 0.96, 0.95);
      this.stampPrint(x + rx * 0.16, z + rz * 0.16, dx, dz, 0.15, 0.25, 0.96, 0.95);
      this.emitPuffs(x, y + 0.08, z, -dx, -dz, Math.round(18 + s * 10), 1.45 * s, 1.35 * s, true, 0.36);
      return;
    }

    // Offset slightly outward to the left/right boot and toe-out naturally
    const stanceOff = opts.side * 0.165;
    const fx = x + rx * stanceOff;
    const fz = z + rz * stanceOff;
    const toeYaw = opts.side * -0.14;
    const cY = Math.cos(toeYaw);
    const sY = Math.sin(toeYaw);
    const bdx = dx * cY - dz * sY;
    const bdz = dx * sY + dz * cY;

    const halfW = running ? 0.155 : 0.135;
    const halfL = running ? 0.27 : 0.23;
    const depth = running ? 1.0 : 0.84;
    const rim = running ? 0.95 : 0.72;

    this.stampPrint(fx, fz, bdx, bdz, halfW, halfL, depth, rim);

    const puffCount = running ? 13 : 7;
    const spreadSpeed = running ? 1.55 : 0.78;
    const liftSpeed = running ? 1.25 : 0.68;
    this.emitPuffs(fx, y + 0.05, fz, -dx, -dz, puffCount, spreadSpeed, liftSpeed, false, running ? 0.34 : 0.26);
  }

  private stampPrint(
    wx: number,
    wz: number,
    fwdX: number,
    fwdZ: number,
    halfW: number,
    halfL: number,
    depthAmt: number,
    rimAmt: number,
  ): void {
    const rightX = -fwdZ;
    const rightZ = fwdX;
    const maxR = Math.max(halfW, halfL) + 0.34;
    const minGX = Math.floor((wx - maxR) * TEXELS_PER_METER);
    const maxGX = Math.ceil((wx + maxR) * TEXELS_PER_METER);
    const minGZ = Math.floor((wz - maxR) * TEXELS_PER_METER);
    const maxGZ = Math.ceil((wz + maxR) * TEXELS_PER_METER);

    for (let gz = minGZ; gz <= maxGZ; gz++) {
      const cz = (gz + 0.5) / TEXELS_PER_METER;
      const iz = this.wrapIdx(gz);
      const rowOff = iz * TRAIL_RES;

      for (let gx = minGX; gx <= maxGX; gx++) {
        const cx = (gx + 0.5) / TEXELS_PER_METER;
        const ox = cx - wx;
        const oz = cz - wz;

        // Transform offset into boot-local space (lu: width, lv: length)
        const lu = (ox * rightX + oz * rightZ) / halfW;
        const lv = (ox * fwdX + oz * fwdZ) / halfL;

        // Subtle narrowed arch between heel & forefoot for authentic boot-sole contour
        const archPinch = 1.0 - Math.exp(-lv * lv * 5.2) * 0.22;
        const uNorm = lu / archPinch;
        const dSq = uNorm * uNorm + lv * lv;
        if (dSq > 3.2) continue;

        const d = Math.sqrt(dSq);
        const ix = this.wrapIdx(gx);
        const fIdx = (rowOff + ix) * 2;
        const tIdx = (rowOff + ix) * 4;

        // Smooth recessed cavity inside boot sole
        let stampD = 0;
        if (d < 1.05) {
          const t = clamp((1.05 - d) / 0.55, 0, 1);
          stampD = t * t * (3 - 2 * t) * depthAmt;
        }

        // Displaced raised snow berm wrapping outside the boot cavity
        const rimBand = Math.exp(-Math.pow((d - 1.24) / 0.34, 2));
        const toeBias = 0.85 + clamp(lv, -1, 1) * 0.22;
        const stampR = rimBand * rimAmt * toeBias;

        const nextD = Math.max(this.floatBuf[fIdx], stampD);
        // Fresh deep cavity flattens any old rim directly inside it
        const existingR = stampD > 0.35 ? this.floatBuf[fIdx + 1] * (1 - stampD * 0.7) : this.floatBuf[fIdx + 1];
        const nextR = Math.max(existingR, stampR);

        this.floatBuf[fIdx] = nextD;
        this.floatBuf[fIdx + 1] = nextR;
        this.texData[tIdx] = Math.round(clamp(nextD, 0, 1) * 255);
        this.texData[tIdx + 1] = Math.round(clamp(nextR, 0, 1) * 255);
      }
    }

    this.hasActiveTrail = true;
    this.texDirty = true;
  }

  private emitPuffs(
    x: number,
    y: number,
    z: number,
    kickX: number,
    kickZ: number,
    count: number,
    spreadSpeed: number,
    liftSpeed: number,
    radial: boolean,
    baseSize: number,
  ): void {
    for (let i = 0; i < count; i++) {
      const idx = this.writeCursor;
      this.writeCursor = (this.writeCursor + 1) % MAX_PUFFS;
      const i3 = idx * 3;

      const angle = radial
        ? (i / count) * Math.PI * 2 + (Math.random() - 0.5) * 0.45
        : Math.atan2(kickZ, kickX) + (Math.random() - 0.5) * 1.45;
      const spd = (0.35 + Math.random() * 0.75) * spreadSpeed;
      const up = (0.42 + Math.random() * 0.68) * liftSpeed;

      this.puffPos[i3] = x + (Math.random() - 0.5) * (radial ? 0.42 : 0.24);
      this.puffPos[i3 + 1] = y + Math.random() * 0.1;
      this.puffPos[i3 + 2] = z + (Math.random() - 0.5) * (radial ? 0.42 : 0.24);

      this.puffVel[i3] = Math.cos(angle) * spd;
      this.puffVel[i3 + 1] = up;
      this.puffVel[i3 + 2] = Math.sin(angle) * spd;

      this.puffAge[idx] = 0;
      this.puffLife[idx] = 0.48 + Math.random() * 0.52;
      this.puffStartSize[idx] = baseSize * (0.72 + Math.random() * 0.65);
      this.puffSize[idx] = this.puffStartSize[idx] * 0.65;
      this.puffAlpha[idx] = 0.25;

      // Soft warm-lit / cool-shadowed winter powder palette
      const w = Math.random();
      this.puffCol[i3] = (this.coolTint.r * (1 - w) + this.warmTint.r * w) * 1.05;
      this.puffCol[i3 + 1] = (this.coolTint.g * (1 - w) + this.warmTint.g * w) * 1.05;
      this.puffCol[i3 + 2] = (this.coolTint.b * (1 - w) + this.warmTint.b * w) * 1.08;
    }
    this.activePuffCount = Math.min(MAX_PUFFS, this.activePuffCount + count);
    this.puffPosAttr.needsUpdate = true;
    this.puffAlphaAttr.needsUpdate = true;
    this.puffSizeAttr.needsUpdate = true;
    this.puffColAttr.needsUpdate = true;
  }

  clearTrail(): void {
    this.floatBuf.fill(0);
    this.texData.fill(0);
    this.hasActiveTrail = false;
    this.texDirty = true;
  }

  clear(): void {
    this.clearTrail();
    for (let i = 0; i < MAX_PUFFS; i++) {
      this.puffPos[i * 3 + 1] = -999;
      this.puffAge[i] = 1;
      this.puffLife[i] = 1;
      this.puffAlpha[i] = 0;
    }
    this.activePuffCount = 0;
    this.puffPosAttr.needsUpdate = true;
    this.puffAlphaAttr.needsUpdate = true;
  }

  dispose(): void {
    this.texture.dispose();
    this.puffGeo.dispose();
    this.puffMat.dispose();
  }
}
