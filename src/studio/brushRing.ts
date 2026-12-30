import * as THREE from 'three';
import { BrushId } from '../world/types';
import { WATER_LEVEL } from '../world/constants';
import { WorldData } from '../world/worldData';

const BRUSH_COLORS: Record<BrushId, string> = {
  hills: '#f7d5b0',
  water: '#89cfe0',
  forest: '#79b897',
  meadow: '#e0c282',
  rocks: '#b6c2d2',
  cabin: '#ffb95c',
  erase: '#e8e8f0',
};

/**
 * Terrain-hugging glowing brush ring decal projected onto the snow surface.
 */
export class BrushRing {
  readonly mesh: THREE.LineLoop;
  private readonly segments = 48;
  private readonly positions: Float32Array;
  private readonly mat: THREE.LineBasicMaterial;
  private readonly geo: THREE.BufferGeometry;

  constructor() {
    this.positions = new Float32Array(this.segments * 3);
    this.geo = new THREE.BufferGeometry();
    this.geo.setAttribute('position', new THREE.BufferAttribute(this.positions, 3));
    this.mat = new THREE.LineBasicMaterial({
      color: new THREE.Color(BRUSH_COLORS.hills),
      transparent: true,
      opacity: 0.9,
      depthTest: true,
      depthWrite: false,
    });
    this.mesh = new THREE.LineLoop(this.geo, this.mat);
    this.mesh.renderOrder = 10;
    this.mesh.visible = false;
  }

  setVisible(v: boolean): void {
    this.mesh.visible = v;
  }

  update(world: WorldData, wx: number, wz: number, radius: number, brush: BrushId): void {
    const r = brush === 'cabin' ? 4.8 : radius;
    this.mat.color.set(BRUSH_COLORS[brush]);
    const attr = this.geo.attributes.position as THREE.BufferAttribute;
    for (let i = 0; i < this.segments; i++) {
      const a = (i / this.segments) * Math.PI * 2;
      const x = wx + Math.cos(a) * r;
      const z = wz + Math.sin(a) * r;
      const y = Math.max(WATER_LEVEL, world.sampleHeight(x, z)) + 0.16;
      attr.setXYZ(i, x, y, z);
    }
    attr.needsUpdate = true;
    this.geo.computeBoundingSphere();
  }

  dispose(): void {
    this.geo.dispose();
    this.mat.dispose();
  }
}
