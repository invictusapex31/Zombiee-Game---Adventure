import * as THREE from 'three';

export type WeatherId = 'clear' | 'fog' | 'storm';

const WEATHER_ORDER: readonly WeatherId[] = ['clear', 'fog', 'storm'];

export class WeatherSystem {
  readonly group = new THREE.Group();
  private readonly count = 720;
  private readonly boxSize = 44;
  private readonly heightSpan = 22;
  private readonly positions: Float32Array;
  private readonly speeds: Float32Array;
  private readonly phases: Float32Array;
  private readonly points: THREE.Points;
  private readonly mat: THREE.PointsMaterial;

  private weatherIndex = 0;
  private cycleTimer = 68;
  private stormBlend = 0;
  private fogBlend = 0;
  private isSnowy = true;

  constructor(isSnowy: boolean, glowTexture: THREE.Texture) {
    this.isSnowy = isSnowy;
    this.positions = new Float32Array(this.count * 3);
    this.speeds = new Float32Array(this.count);
    this.phases = new Float32Array(this.count);

    for (let i = 0; i < this.count; i++) {
      this.positions[i * 3] = (Math.random() - 0.5) * this.boxSize;
      this.positions[i * 3 + 1] = Math.random() * this.heightSpan;
      this.positions[i * 3 + 2] = (Math.random() - 0.5) * this.boxSize;
      this.speeds[i] = 0.7 + Math.random() * 0.9;
      this.phases[i] = Math.random() * Math.PI * 2;
    }

    const geo = new THREE.BufferGeometry();
    geo.setAttribute('position', new THREE.BufferAttribute(this.positions, 3));
    this.mat = new THREE.PointsMaterial({
      map: glowTexture,
      color: new THREE.Color(isSnowy ? '#eef5ff' : '#bdd4e8'),
      size: isSnowy ? 0.24 : 0.16,
      transparent: true,
      opacity: 0,
      depthWrite: false,
      blending: THREE.NormalBlending,
    });
    this.points = new THREE.Points(geo, this.mat);
    this.points.frustumCulled = false;
    this.group.add(this.points);
  }

  setEnvironment(isSnowy: boolean): void {
    this.isSnowy = isSnowy;
    this.mat.color.set(isSnowy ? '#eef5ff' : '#bdd4e8');
    this.mat.size = isSnowy ? 0.24 : 0.16;
  }

  get currentWeather(): WeatherId {
    return WEATHER_ORDER[this.weatherIndex];
  }

  get label(): string {
    const w = this.currentWeather;
    if (w === 'fog') return 'Rolling Fog';
    if (w === 'storm') return this.isSnowy ? 'Snowstorm' : 'Misty Rain';
    return 'Clear';
  }

  get fogMultiplier(): number {
    return 1 + this.fogBlend * 0.95 + this.stormBlend * 0.72;
  }

  cycleWeather(): WeatherId {
    this.weatherIndex = (this.weatherIndex + 1) % WEATHER_ORDER.length;
    this.cycleTimer = 75 + Math.random() * 45;
    return this.currentWeather;
  }

  update(dt: number, elapsed: number, camPos: THREE.Vector3, active: boolean): void {
    this.cycleTimer -= dt;
    if (this.cycleTimer <= 0) {
      this.weatherIndex = (this.weatherIndex + 1) % WEATHER_ORDER.length;
      this.cycleTimer = this.currentWeather === 'clear' ? 88 : 58;
    }

    const w = this.currentWeather;
    const targetStorm = w === 'storm' ? 1 : 0;
    const targetFog = w === 'fog' ? 1 : 0;
    this.stormBlend = THREE.MathUtils.damp(this.stormBlend, targetStorm, 0.45, dt);
    this.fogBlend = THREE.MathUtils.damp(this.fogBlend, targetFog, 0.4, dt);

    // Subtle ambient flurries in Snow Valley even on clear days
    const ambientFlurry = this.isSnowy ? 0.18 : 0.04;
    const opacity = active ? Math.max(ambientFlurry, this.stormBlend * (this.isSnowy ? 0.85 : 0.62)) : 0;
    this.mat.opacity = opacity;
    this.points.visible = opacity > 0.02;
    if (!this.points.visible) return;

    const half = this.boxSize * 0.5;
    const fallSpeed = this.isSnowy ? 2.6 + this.stormBlend * 3.8 : 11.5 + this.stormBlend * 6.0;
    const windX = this.isSnowy ? 1.1 + this.stormBlend * 3.6 : 1.8 + this.stormBlend * 1.4;
    const windZ = this.isSnowy ? 0.5 + this.stormBlend * 1.6 : 0.8;

    const pos = this.positions;
    for (let i = 0; i < this.count; i++) {
      const idx = i * 3;
      const spd = this.speeds[i];
      const swirl = this.isSnowy ? Math.sin(elapsed * 1.4 + this.phases[i]) * 0.85 : 0;

      let x = pos[idx] + (windX + swirl) * spd * dt;
      let y = pos[idx + 1] - fallSpeed * spd * dt;
      let z = pos[idx + 2] + windZ * spd * dt;

      // Wrap smoothly inside camera-centered volume
      if (y < camPos.y - 6) y += this.heightSpan;
      if (y > camPos.y + this.heightSpan - 6) y -= this.heightSpan;
      if (x - camPos.x < -half) x += this.boxSize;
      if (x - camPos.x > half) x -= this.boxSize;
      if (z - camPos.z < -half) z += this.boxSize;
      if (z - camPos.z > half) z -= this.boxSize;

      pos[idx] = x;
      pos[idx + 1] = y;
      pos[idx + 2] = z;
    }
    (this.points.geometry.attributes.position as THREE.BufferAttribute).needsUpdate = true;
  }

  dispose(): void {
    this.points.geometry.dispose();
    this.mat.dispose();
  }
}
