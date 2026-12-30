import { WeaponId } from './combatConfig';

/**
 * Procedural Web Audio combat effects supporting multiple weapons:
 * - Ranger Lever Rifle: crisp supersonic crack + warm low thump + ridge echo
 * - Timber Pump Shotgun: deep booming wide-band blast + long valley tail + pump rack
 * - Field Carbine: tight rapid mechanical snap + punchy mid-bass burst
 * Routes into BrushSynth's existing effects bus so mute/volume apply seamlessly.
 */
export class CombatAudio {
  constructor(private readonly getTarget: () => { ctx: AudioContext; bus: AudioNode } | null) {}

  private createNoiseBuffer(ctx: AudioContext, durationSec: number): AudioBuffer {
    const length = Math.max(1, Math.floor(ctx.sampleRate * durationSec));
    const buf = ctx.createBuffer(1, length, ctx.sampleRate);
    const data = buf.getChannelData(0);
    for (let i = 0; i < length; i++) {
      data[i] = Math.random() * 2 - 1;
    }
    return buf;
  }

  playShot(weaponId: WeaponId = 'rifle'): void {
    const target = this.getTarget();
    if (!target) return;
    const { ctx, bus } = target;
    const t = ctx.currentTime;

    if (weaponId === 'shotgun') {
      // Heavy booming low-end chest thump
      const osc = ctx.createOscillator();
      osc.type = 'triangle';
      osc.frequency.setValueAtTime(125, t);
      osc.frequency.exponentialRampToValueAtTime(28, t + 0.24);
      const og = ctx.createGain();
      og.gain.setValueAtTime(0.62, t);
      og.gain.exponentialRampToValueAtTime(0.0001, t + 0.28);
      osc.connect(og);
      og.connect(bus);
      osc.start(t);
      osc.stop(t + 0.3);

      // Wide heavy scatter blast
      const noise = ctx.createBufferSource();
      noise.buffer = this.createNoiseBuffer(ctx, 0.72);
      const lp = ctx.createBiquadFilter();
      lp.type = 'lowpass';
      lp.frequency.setValueAtTime(2200, t);
      lp.frequency.exponentialRampToValueAtTime(280, t + 0.65);
      const ng = ctx.createGain();
      ng.gain.setValueAtTime(0.58, t);
      ng.gain.exponentialRampToValueAtTime(0.14, t + 0.09);
      ng.gain.exponentialRampToValueAtTime(0.0001, t + 0.7);
      noise.connect(lp);
      lp.connect(ng);
      ng.connect(bus);
      noise.start(t);
      noise.stop(t + 0.72);

      // Valley echo + crisp pump rack clack
      this.playEcho(t + 0.28, 420, 0.12, 0.56);
      this.playMetallicClick(0.24, 340, 0.075);
      this.playMetallicClick(0.36, 510, 0.09);
      return;
    }

    if (weaponId === 'carbine') {
      // Tight snappy rapid-fire punch
      const osc = ctx.createOscillator();
      osc.type = 'triangle';
      osc.frequency.setValueAtTime(230 + (Math.random() - 0.5) * 18, t);
      osc.frequency.exponentialRampToValueAtTime(58, t + 0.075);
      const og = ctx.createGain();
      og.gain.setValueAtTime(0.3, t);
      og.gain.exponentialRampToValueAtTime(0.0001, t + 0.09);
      osc.connect(og);
      og.connect(bus);
      osc.start(t);
      osc.stop(t + 0.1);

      const noise = ctx.createBufferSource();
      noise.buffer = this.createNoiseBuffer(ctx, 0.18);
      const bp = ctx.createBiquadFilter();
      bp.type = 'bandpass';
      bp.frequency.setValueAtTime(1950, t);
      bp.frequency.exponentialRampToValueAtTime(640, t + 0.16);
      bp.Q.value = 0.9;
      const ng = ctx.createGain();
      ng.gain.setValueAtTime(0.34, t);
      ng.gain.exponentialRampToValueAtTime(0.0001, t + 0.17);
      noise.connect(bp);
      bp.connect(ng);
      ng.connect(bus);
      noise.start(t);
      noise.stop(t + 0.18);

      // Subtle mechanical bolt rattle
      this.playMetallicClick(0.035, 980, 0.045);
      return;
    }

    // Ranger Lever Rifle: punchy low-end breech thump + crisp crack + valley echo
    const osc = ctx.createOscillator();
    osc.type = 'triangle';
    osc.frequency.setValueAtTime(165, t);
    osc.frequency.exponentialRampToValueAtTime(38, t + 0.14);
    const og = ctx.createGain();
    og.gain.setValueAtTime(0.42, t);
    og.gain.exponentialRampToValueAtTime(0.0001, t + 0.17);
    osc.connect(og);
    og.connect(bus);
    osc.start(t);
    osc.stop(t + 0.19);

    const noise = ctx.createBufferSource();
    noise.buffer = this.createNoiseBuffer(ctx, 0.48);
    const bp = ctx.createBiquadFilter();
    bp.type = 'bandpass';
    bp.frequency.setValueAtTime(1500, t);
    bp.frequency.exponentialRampToValueAtTime(420, t + 0.42);
    bp.Q.value = 0.72;
    const ng = ctx.createGain();
    ng.gain.setValueAtTime(0.46, t);
    ng.gain.exponentialRampToValueAtTime(0.08, t + 0.08);
    ng.gain.exponentialRampToValueAtTime(0.0001, t + 0.46);
    noise.connect(bp);
    bp.connect(ng);
    ng.connect(bus);
    noise.start(t);
    noise.stop(t + 0.48);

    this.playEcho(t + 0.22, 540, 0.09, 0.4);
    this.playMetallicClick(0.14, 720, 0.045);
  }

  private playEcho(startTime: number, cutoffHz: number, volume: number, duration: number): void {
    const target = this.getTarget();
    if (!target) return;
    const { ctx, bus } = target;
    const echo = ctx.createBufferSource();
    echo.buffer = this.createNoiseBuffer(ctx, duration);
    const lp = ctx.createBiquadFilter();
    lp.type = 'lowpass';
    lp.frequency.setValueAtTime(cutoffHz, startTime);
    const eg = ctx.createGain();
    eg.gain.setValueAtTime(0.0001, ctx.currentTime);
    eg.gain.setValueAtTime(volume, startTime);
    eg.gain.exponentialRampToValueAtTime(0.0001, startTime + duration - 0.02);
    echo.connect(lp);
    lp.connect(eg);
    eg.connect(bus);
    echo.start(startTime);
    echo.stop(startTime + duration);
  }

  playWeaponSwitch(): void {
    this.playMetallicClick(0.0, 480, 0.065);
    this.playMetallicClick(0.08, 760, 0.08);
  }

  playEmptyClick(): void {
    const target = this.getTarget();
    if (!target) return;
    const { ctx, bus } = target;
    const t = ctx.currentTime;
    const osc = ctx.createOscillator();
    osc.type = 'square';
    osc.frequency.setValueAtTime(920, t);
    osc.frequency.exponentialRampToValueAtTime(340, t + 0.03);
    const g = ctx.createGain();
    g.gain.setValueAtTime(0.07, t);
    g.gain.exponentialRampToValueAtTime(0.0001, t + 0.035);
    osc.connect(g);
    g.connect(bus);
    osc.start(t);
    osc.stop(t + 0.04);
  }

  playReloadStart(weaponId: WeaponId = 'rifle'): void {
    if (weaponId === 'shotgun') {
      this.playMetallicClick(0.0, 390, 0.095);
      this.playMetallicClick(0.24, 520, 0.08);
    } else if (weaponId === 'carbine') {
      this.playMetallicClick(0.0, 660, 0.085);
      this.playMetallicClick(0.16, 460, 0.075);
    } else {
      this.playMetallicClick(0.0, 560, 0.09);
      this.playMetallicClick(0.2, 420, 0.07);
    }
  }

  playReloadFinish(weaponId: WeaponId = 'rifle'): void {
    if (weaponId === 'shotgun') {
      this.playMetallicClick(0.0, 360, 0.12);
      this.playMetallicClick(0.12, 620, 0.13);
    } else if (weaponId === 'carbine') {
      this.playMetallicClick(0.0, 740, 0.11);
      this.playMetallicClick(0.09, 1020, 0.12);
    } else {
      this.playMetallicClick(0.0, 680, 0.11);
      this.playMetallicClick(0.11, 860, 0.12);
    }
  }

  private playMetallicClick(delaySec: number, freq: number, vol: number): void {
    const target = this.getTarget();
    if (!target) return;
    const { ctx, bus } = target;
    const t = ctx.currentTime + delaySec;
    const osc = ctx.createOscillator();
    osc.type = 'sawtooth';
    osc.frequency.setValueAtTime(freq, t);
    osc.frequency.exponentialRampToValueAtTime(freq * 0.42, t + 0.045);
    const bp = ctx.createBiquadFilter();
    bp.type = 'bandpass';
    bp.frequency.value = freq * 1.4;
    bp.Q.value = 3.2;
    const g = ctx.createGain();
    g.gain.setValueAtTime(vol, t);
    g.gain.exponentialRampToValueAtTime(0.0001, t + 0.05);
    osc.connect(bp);
    bp.connect(g);
    g.connect(bus);
    osc.start(t);
    osc.stop(t + 0.055);
  }

  playPickup(): void {
    const target = this.getTarget();
    if (!target) return;
    const { ctx, bus } = target;
    const t = ctx.currentTime;
    const notes = [587.33, 880]; // D5 -> A5 warm brass pickup chime
    notes.forEach((hz, idx) => {
      const osc = ctx.createOscillator();
      osc.type = 'sine';
      osc.frequency.value = hz;
      const g = ctx.createGain();
      const s = t + idx * 0.07;
      g.gain.setValueAtTime(0.0001, s);
      g.gain.linearRampToValueAtTime(0.09, s + 0.015);
      g.gain.exponentialRampToValueAtTime(0.0001, s + 0.24);
      osc.connect(g);
      g.connect(bus);
      osc.start(s);
      osc.stop(s + 0.26);
    });
  }

  playZombieHit(headshot = false): void {
    const target = this.getTarget();
    if (!target) return;
    const { ctx, bus } = target;
    const t = ctx.currentTime;
    const osc = ctx.createOscillator();
    osc.type = headshot ? 'sine' : 'triangle';
    osc.frequency.setValueAtTime(headshot ? 660 : 185, t);
    osc.frequency.exponentialRampToValueAtTime(headshot ? 210 : 72, t + 0.08);
    const g = ctx.createGain();
    g.gain.setValueAtTime(headshot ? 0.17 : 0.19, t);
    g.gain.exponentialRampToValueAtTime(0.0001, t + 0.095);
    osc.connect(g);
    g.connect(bus);
    osc.start(t);
    osc.stop(t + 0.11);
  }

  playZombieGroan(heavy = false): void {
    const target = this.getTarget();
    if (!target) return;
    const { ctx, bus } = target;
    const t = ctx.currentTime;
    const osc = ctx.createOscillator();
    osc.type = 'sawtooth';
    const base = heavy ? 74 : 112 + Math.random() * 28;
    osc.frequency.setValueAtTime(base, t);
    osc.frequency.linearRampToValueAtTime(base * 0.72, t + 0.38);
    const lp = ctx.createBiquadFilter();
    lp.type = 'lowpass';
    lp.frequency.setValueAtTime(heavy ? 320 : 480, t);
    const g = ctx.createGain();
    g.gain.setValueAtTime(0.0001, t);
    g.gain.linearRampToValueAtTime(heavy ? 0.12 : 0.075, t + 0.08);
    g.gain.exponentialRampToValueAtTime(0.0001, t + 0.44);
    osc.connect(lp);
    lp.connect(g);
    g.connect(bus);
    osc.start(t);
    osc.stop(t + 0.46);
  }

  playPlayerHurt(): void {
    const target = this.getTarget();
    if (!target) return;
    const { ctx, bus } = target;
    const t = ctx.currentTime;
    const osc = ctx.createOscillator();
    osc.type = 'sine';
    osc.frequency.setValueAtTime(118, t);
    osc.frequency.exponentialRampToValueAtTime(42, t + 0.24);
    const g = ctx.createGain();
    g.gain.setValueAtTime(0.32, t);
    g.gain.exponentialRampToValueAtTime(0.0001, t + 0.26);
    osc.connect(g);
    g.connect(bus);
    osc.start(t);
    osc.stop(t + 0.28);
  }

  playRespawn(): void {
    const target = this.getTarget();
    if (!target) return;
    const { ctx, bus } = target;
    const t = ctx.currentTime;
    const osc = ctx.createOscillator();
    osc.type = 'triangle';
    osc.frequency.setValueAtTime(293.66, t);
    osc.frequency.exponentialRampToValueAtTime(440, t + 0.35);
    const g = ctx.createGain();
    g.gain.setValueAtTime(0.0001, t);
    g.gain.linearRampToValueAtTime(0.11, t + 0.06);
    g.gain.exponentialRampToValueAtTime(0.0001, t + 0.72);
    osc.connect(g);
    g.connect(bus);
    osc.start(t);
    osc.stop(t + 0.74);
  }

  playShove(connected = false): void {
    const target = this.getTarget();
    if (!target) return;
    const { ctx, bus } = target;
    const t = ctx.currentTime;
    // Coat sleeve whoosh
    const noise = ctx.createBufferSource();
    noise.buffer = this.createNoiseBuffer(ctx, 0.2);
    const bp = ctx.createBiquadFilter();
    bp.type = 'bandpass';
    bp.frequency.setValueAtTime(480, t);
    bp.frequency.exponentialRampToValueAtTime(190, t + 0.18);
    bp.Q.value = 1.2;
    const ng = ctx.createGain();
    ng.gain.setValueAtTime(0.14, t);
    ng.gain.exponentialRampToValueAtTime(0.0001, t + 0.19);
    noise.connect(bp);
    bp.connect(ng);
    ng.connect(bus);
    noise.start(t);
    noise.stop(t + 0.21);

    if (connected) {
      // Heavy muffled body shove thump
      const osc = ctx.createOscillator();
      osc.type = 'triangle';
      osc.frequency.setValueAtTime(140, t);
      osc.frequency.exponentialRampToValueAtTime(46, t + 0.14);
      const og = ctx.createGain();
      og.gain.setValueAtTime(0.32, t);
      og.gain.exponentialRampToValueAtTime(0.0001, t + 0.16);
      osc.connect(og);
      og.connect(bus);
      osc.start(t);
      osc.stop(t + 0.17);
    }
  }

  playLanternToggle(on: boolean): void {
    this.playMetallicClick(0.0, on ? 720 : 520, 0.085);
    this.playMetallicClick(0.05, on ? 960 : 380, 0.06);
  }

  playHeal(): void {
    const target = this.getTarget();
    if (!target) return;
    const { ctx, bus } = target;
    const t = ctx.currentTime;
    const notes = [440, 587.33, 659.25];
    notes.forEach((hz, idx) => {
      const osc = ctx.createOscillator();
      osc.type = 'sine';
      osc.frequency.value = hz;
      const g = ctx.createGain();
      const s = t + idx * 0.08;
      g.gain.setValueAtTime(0.0001, s);
      g.gain.linearRampToValueAtTime(0.085, s + 0.02);
      g.gain.exponentialRampToValueAtTime(0.0001, s + 0.45);
      osc.connect(g);
      g.connect(bus);
      osc.start(s);
      osc.stop(s + 0.48);
    });
  }

  playWeaponUnlock(): void {
    const target = this.getTarget();
    if (!target) return;
    const { ctx, bus } = target;
    const t = ctx.currentTime;
    [392, 587.33, 783.99].forEach((hz, idx) => {
      const osc = ctx.createOscillator();
      osc.type = 'triangle';
      osc.frequency.value = hz;
      const g = ctx.createGain();
      const s = t + idx * 0.075;
      g.gain.setValueAtTime(0.0001, s);
      g.gain.linearRampToValueAtTime(0.11, s + 0.02);
      g.gain.exponentialRampToValueAtTime(0.0001, s + 0.52);
      osc.connect(g);
      g.connect(bus);
      osc.start(s);
      osc.stop(s + 0.55);
    });
    this.playMetallicClick(0.18, 620, 0.09);
  }
}
