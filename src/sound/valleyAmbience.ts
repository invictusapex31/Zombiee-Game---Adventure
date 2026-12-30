import { clamp } from '../core/noise';
import { AUDIO_FILES, AudioBank } from './audioBank';

export interface AmbienceFrameInput {
  dt: number;
  time: number;
  exploring: boolean;
  flying: boolean;
  /** 0..1 altitude above ground for wind lift. */
  altitudeNorm: number;
  /** 0..1 proximity & visibility weight for fireplace inside/near a cabin. */
  fireGain: number;
  /** 1.0 normal, up to ~1.9 when freshly stoked. */
  fireStoke: number;
  /** True when the player stands inside a cabin (warms fire, gently muffles wind/river). */
  insideCabin: boolean;
  /** 0..1 local forest density around the player for pine needle rustles. */
  forestDensity: number;
  /** 0..1 proximity to painted meltwater river water. */
  riverProximity: number;
  /** 0..1 night factor (crickets & owls awaken at dusk/night). */
  nightFactor: number;
}

interface RealLoopChannel {
  gain: GainNode;
  filter: BiquadFilterNode;
  source: AudioBufferSourceNode | null;
}

/**
 * Ambient soundscape combining the user's real CC0 field recordings
 * (forest, river, fireplace, crickets, high-altitude wind, birds & gulls)
 * with subtle procedural hearth snaps, ice-river gurgles, and night owls.
 */
export class ValleyAmbience {
  private ctx: AudioContext | null = null;
  private outGain: GainNode | null = null;
  private bank: AudioBank | null = null;
  private initialized = false;

  // Real CC0 decoded loop channels
  private realForest: RealLoopChannel | null = null;
  private realRiver: RealLoopChannel | null = null;
  private realFire: RealLoopChannel | null = null;
  private realCrickets: RealLoopChannel | null = null;
  private realWind: RealLoopChannel | null = null;

  // Procedural fallback / complementary layers
  private windLowGain: GainNode | null = null;
  private windLowFilt: BiquadFilterNode | null = null;
  private pineGain: GainNode | null = null;
  private pineFilt: BiquadFilterNode | null = null;
  private riverBedGain: GainNode | null = null;
  private riverBedFilt: BiquadFilterNode | null = null;
  private fireBedGain: GainNode | null = null;
  private fireBedFilt: BiquadFilterNode | null = null;

  private sources: AudioBufferSourceNode[] = [];
  private whiteBuf: AudioBuffer | null = null;
  private rampTimer = 0;

  // Stochastic event timers
  private crackleTimer = 0.25;
  private emberTickTimer = 0.1;
  private gurgleTimer = 0.6;
  private owlTimer = 6.0;
  private birdTimer = 5.5;
  private gullTimer = 9.0;

  attach(ctx: AudioContext, destination: AudioNode, bank: AudioBank): void {
    if (this.initialized) return;
    this.initialized = true;
    this.ctx = ctx;
    this.bank = bank;

    const out = ctx.createGain();
    out.gain.value = 1.0;
    out.connect(destination);
    this.outGain = out;

    // Prepare real loop channel buses immediately; sources plug in seamlessly as .ogg files decode
    this.realForest = this.createLoopChannel(ctx, out, 1800);
    this.realRiver = this.createLoopChannel(ctx, out, 1600);
    this.realFire = this.createLoopChannel(ctx, out, 2200);
    this.realCrickets = this.createLoopChannel(ctx, out, 2600);
    this.realWind = this.createLoopChannel(ctx, out, 900);

    const pinkBuf = this.createPinkNoiseBuffer(ctx, 4.0);
    const brownBuf = this.createBrownNoiseBuffer(ctx, 4.0);
    this.whiteBuf = this.createWhiteNoiseBuffer(ctx, 0.5);

    // 1. Valley breeze (subtle pink wind bed)
    const windSrc = ctx.createBufferSource();
    windSrc.buffer = pinkBuf;
    windSrc.loop = true;
    const windFilt = ctx.createBiquadFilter();
    windFilt.type = 'lowpass';
    windFilt.frequency.value = 280;
    windFilt.Q.value = 0.8;
    const windGain = ctx.createGain();
    windGain.gain.value = 0.0001;
    windSrc.connect(windFilt);
    windFilt.connect(windGain);
    windGain.connect(out);
    windSrc.start();
    this.sources.push(windSrc);
    this.windLowFilt = windFilt;
    this.windLowGain = windGain;

    // 2. Snowy pine needle rustle shimmer
    const pineSrc = ctx.createBufferSource();
    pineSrc.buffer = pinkBuf;
    pineSrc.loop = true;
    const pineFilt = ctx.createBiquadFilter();
    pineFilt.type = 'bandpass';
    pineFilt.frequency.value = 1480;
    pineFilt.Q.value = 1.35;
    const pineGain = ctx.createGain();
    pineGain.gain.value = 0.0001;
    pineSrc.connect(pineFilt);
    pineFilt.connect(pineGain);
    pineGain.connect(out);
    pineSrc.start(ctx.currentTime + 0.7);
    this.sources.push(pineSrc);
    this.pineFilt = pineFilt;
    this.pineGain = pineGain;

    // 3. River gurgling gently under ice (low complementary current)
    const riverSrc = ctx.createBufferSource();
    riverSrc.buffer = brownBuf;
    riverSrc.loop = true;
    const riverFilt = ctx.createBiquadFilter();
    riverFilt.type = 'bandpass';
    riverFilt.frequency.value = 390;
    riverFilt.Q.value = 1.05;
    const riverGain = ctx.createGain();
    riverGain.gain.value = 0.0001;
    riverSrc.connect(riverFilt);
    riverFilt.connect(riverGain);
    riverGain.connect(out);
    riverSrc.start(ctx.currentTime + 1.1);
    this.sources.push(riverSrc);
    this.riverBedFilt = riverFilt;
    this.riverBedGain = riverGain;

    // 4. Warm hearth low flame rumble bed
    const fireSrc = ctx.createBufferSource();
    fireSrc.buffer = brownBuf;
    fireSrc.loop = true;
    const fireFilt = ctx.createBiquadFilter();
    fireFilt.type = 'lowpass';
    fireFilt.frequency.value = 220;
    fireFilt.Q.value = 0.7;
    const fireGain = ctx.createGain();
    fireGain.gain.value = 0.0001;
    fireSrc.connect(fireFilt);
    fireFilt.connect(fireGain);
    fireGain.connect(out);
    fireSrc.start(ctx.currentTime + 0.3);
    this.sources.push(fireSrc);
    this.fireBedFilt = fireFilt;
    this.fireBedGain = fireGain;
  }

  private createLoopChannel(ctx: AudioContext, out: AudioNode, cutoff: number): RealLoopChannel {
    const filter = ctx.createBiquadFilter();
    filter.type = 'lowpass';
    filter.frequency.value = cutoff;
    filter.Q.value = 0.5;
    const gain = ctx.createGain();
    gain.gain.value = 0.0001;
    filter.connect(gain);
    gain.connect(out);
    return { gain, filter, source: null };
  }

  /** Connects a decoded CC0 .ogg loop buffer into its dedicated bus. */
  attachRealLoop(filename: string, buffer: AudioBuffer): void {
    const ctx = this.ctx;
    if (!ctx || !this.initialized) return;

    let ch: RealLoopChannel | null = null;
    if (filename === AUDIO_FILES.forestLoop) ch = this.realForest;
    else if (filename === AUDIO_FILES.riverLoop) ch = this.realRiver;
    else if (filename === AUDIO_FILES.fireLoop) ch = this.realFire;
    else if (filename === AUDIO_FILES.cricketsLoop) ch = this.realCrickets;
    else if (filename === AUDIO_FILES.windLoop) ch = this.realWind;
    if (!ch || ch.source) return;

    const src = ctx.createBufferSource();
    src.buffer = buffer;
    src.loop = true;
    src.connect(ch.filter);
    // Start at random offset so loops never sound rigidly synchronized
    const startOffset = Math.random() * Math.max(0, buffer.duration - 0.5);
    src.start(ctx.currentTime, startOffset);
    ch.source = src;
    this.sources.push(src);
  }

  private playOneShot(buf: AudioBuffer, volume: number, pitch = 1.0, pan = 0, cutoff = 18000): void {
    const ctx = this.ctx;
    if (!ctx || !this.outGain) return;
    const src = ctx.createBufferSource();
    src.buffer = buf;
    src.playbackRate.value = pitch;

    const filt = ctx.createBiquadFilter();
    filt.type = 'lowpass';
    filt.frequency.value = cutoff;

    const gain = ctx.createGain();
    gain.gain.value = volume;

    src.connect(filt);
    filt.connect(gain);
    if (typeof ctx.createStereoPanner === 'function' && pan !== 0) {
      const panner = ctx.createStereoPanner();
      panner.pan.value = clamp(pan, -1, 1);
      gain.connect(panner);
      panner.connect(this.outGain);
    } else {
      gain.connect(this.outGain);
    }
    src.start();
  }

  private createPinkNoiseBuffer(ctx: AudioContext, seconds: number): AudioBuffer {
    const len = Math.floor(ctx.sampleRate * seconds);
    const buf = ctx.createBuffer(1, len, ctx.sampleRate);
    const data = buf.getChannelData(0);
    let b0 = 0;
    let b1 = 0;
    let b2 = 0;
    let b3 = 0;
    let b4 = 0;
    let b5 = 0;
    let b6 = 0;
    for (let i = 0; i < len; i++) {
      const white = Math.random() * 2 - 1;
      b0 = 0.99886 * b0 + white * 0.0555179;
      b1 = 0.99332 * b1 + white * 0.0750759;
      b2 = 0.96900 * b2 + white * 0.1538520;
      b3 = 0.86650 * b3 + white * 0.3104856;
      b4 = 0.55000 * b4 + white * 0.5329522;
      b5 = -0.7616 * b5 - white * 0.0168980;
      data[i] = (b0 + b1 + b2 + b3 + b4 + b5 + b6 + white * 0.5362) * 0.06;
      b6 = white * 0.115926;
    }
    return buf;
  }

  private createBrownNoiseBuffer(ctx: AudioContext, seconds: number): AudioBuffer {
    const len = Math.floor(ctx.sampleRate * seconds);
    const buf = ctx.createBuffer(1, len, ctx.sampleRate);
    const data = buf.getChannelData(0);
    let last = 0;
    for (let i = 0; i < len; i++) {
      const white = Math.random() * 2 - 1;
      last = (last + 0.024 * white) / 1.024;
      data[i] = last * 1.45;
    }
    return buf;
  }

  private createWhiteNoiseBuffer(ctx: AudioContext, seconds: number): AudioBuffer {
    const len = Math.floor(ctx.sampleRate * seconds);
    const buf = ctx.createBuffer(1, len, ctx.sampleRate);
    const data = buf.getChannelData(0);
    for (let i = 0; i < len; i++) {
      data[i] = Math.random() * 2 - 1;
    }
    return buf;
  }

  private createMicroBurst(ctx: AudioContext, durationSec: number): { src: AudioBufferSourceNode; offset: number } {
    const src = ctx.createBufferSource();
    src.buffer = this.whiteBuf ?? this.createWhiteNoiseBuffer(ctx, Math.max(0.25, durationSec));
    const maxOffset = Math.max(0, src.buffer.duration - durationSec - 0.01);
    return { src, offset: Math.random() * maxOffset };
  }

  private triggerFirePop(ctx: AudioContext, intensity: number, sharp: boolean): void {
    if (!this.outGain) return;
    const t = ctx.currentTime;
    const dur = sharp ? 0.012 + Math.random() * 0.018 : 0.028 + Math.random() * 0.036;
    const { src, offset } = this.createMicroBurst(ctx, dur);

    const filt = ctx.createBiquadFilter();
    filt.type = 'bandpass';
    filt.frequency.setValueAtTime(
      sharp ? 2400 + Math.random() * 2900 : 780 + Math.random() * 920,
      t,
    );
    filt.Q.value = sharp ? 3.2 + Math.random() * 2.5 : 2.1 + Math.random() * 1.4;

    const gain = ctx.createGain();
    const peak = (sharp ? 0.1 : 0.13) * intensity * (0.65 + Math.random() * 0.7);
    gain.gain.setValueAtTime(0.0001, t);
    gain.gain.exponentialRampToValueAtTime(Math.max(0.0005, peak), t + 0.0025);
    gain.gain.exponentialRampToValueAtTime(0.0001, t + dur);

    src.connect(filt);
    filt.connect(gain);
    gain.connect(this.outGain);
    src.start(t, offset, dur + 0.005);
  }

  private triggerRiverGurgle(ctx: AudioContext, intensity: number): void {
    if (!this.outGain) return;
    const t = ctx.currentTime;
    const f0 = 240 + Math.random() * 260;
    const dur = 0.09 + Math.random() * 0.14;
    const osc = ctx.createOscillator();
    osc.type = 'sine';
    osc.frequency.setValueAtTime(f0, t);
    osc.frequency.exponentialRampToValueAtTime(f0 * (1.28 + Math.random() * 0.45), t + dur);

    const filt = ctx.createBiquadFilter();
    filt.type = 'lowpass';
    filt.frequency.setValueAtTime(620 + Math.random() * 280, t);

    const gain = ctx.createGain();
    const peak = 0.02 * intensity * (0.6 + Math.random() * 0.6);
    gain.gain.setValueAtTime(0.0001, t);
    gain.gain.linearRampToValueAtTime(peak, t + dur * 0.25);
    gain.gain.exponentialRampToValueAtTime(0.0001, t + dur);

    osc.connect(filt);
    filt.connect(gain);
    gain.connect(this.outGain);
    osc.start(t);
    osc.stop(t + dur + 0.02);
  }

  private triggerOwlCall(ctx: AudioContext, insideCabin: boolean): void {
    if (!this.outGain) return;
    const t0 = ctx.currentTime + 0.05;
    const atten = insideCabin ? 0.32 : 1.0;

    const notes: Array<{ offset: number; dur: number; fStart: number; fEnd: number; amp: number }> = [
      { offset: 0.0, dur: 0.42, fStart: 372, fEnd: 356, amp: 0.058 },
      { offset: 0.72, dur: 0.22, fStart: 382, fEnd: 368, amp: 0.048 },
      { offset: 1.02, dur: 0.26, fStart: 378, fEnd: 358, amp: 0.054 },
      { offset: 1.48, dur: 0.68, fStart: 362, fEnd: 332, amp: 0.068 },
    ];
    const basePitchJitter = 0.94 + Math.random() * 0.12;

    for (const n of notes) {
      const s = t0 + n.offset;
      const osc = ctx.createOscillator();
      osc.type = 'sine';
      osc.frequency.setValueAtTime(n.fStart * basePitchJitter, s);
      osc.frequency.exponentialRampToValueAtTime(n.fEnd * basePitchJitter, s + n.dur);

      const filt = ctx.createBiquadFilter();
      filt.type = 'lowpass';
      filt.frequency.value = 680;

      const gain = ctx.createGain();
      const peak = n.amp * atten;
      gain.gain.setValueAtTime(0.0001, s);
      gain.gain.linearRampToValueAtTime(peak, s + Math.min(0.08, n.dur * 0.28));
      gain.gain.exponentialRampToValueAtTime(0.0001, s + n.dur);

      osc.connect(filt);
      filt.connect(gain);
      gain.connect(this.outGain);
      osc.start(s);
      osc.stop(s + n.dur + 0.05);
    }
  }

  update(input: AmbienceFrameInput): void {
    const ctx = this.ctx;
    if (!ctx || !this.initialized) return;
    const t = ctx.currentTime;
    const {
      dt,
      time,
      exploring,
      flying,
      altitudeNorm,
      fireGain,
      fireStoke,
      insideCabin,
      forestDensity,
      riverProximity,
      nightFactor,
    } = input;

    const gust =
      0.5 +
      0.28 * Math.sin(time * 0.23) +
      0.16 * Math.sin(time * 0.59 + 1.4) +
      0.06 * Math.sin(time * 1.31 + 2.8);
    const shelter = insideCabin ? 0.24 : 1.0;

    const hasRealForest = Boolean(this.realForest?.source);
    const hasRealRiver = Boolean(this.realRiver?.source);
    const hasRealFire = Boolean(this.realFire?.source);
    const hasRealCrickets = Boolean(this.realCrickets?.source);
    const hasRealWind = Boolean(this.realWind?.source);

    // Throttle continuous AudioParam updates to 10Hz
    this.rampTimer -= dt;
    if (this.rampTimer <= 0) {
      this.rampTimer = 0.1;

      const activeFire = exploring ? clamp(fireGain, 0, 1) : 0;
      const stokeBoost = clamp(fireStoke, 1.0, 2.0);
      const lift = clamp(altitudeNorm, 0, 1) * (flying ? 1.0 : 0.45);
      const forestWeight = exploring ? 0.35 + clamp(forestDensity, 0, 1) * 0.85 : 0.28;

      // Real CC0 recording loop targets
      if (this.realForest) {
        const fVol = hasRealForest
          ? 0.26 * forestWeight * (1 - nightFactor * 0.45) * (insideCabin ? 0.16 : 1.0)
          : 0.0001;
        this.realForest.gain.gain.setTargetAtTime(fVol, t, 0.35);
        this.realForest.filter.frequency.setTargetAtTime(insideCabin ? 680 : 2800, t, 0.35);
      }
      if (this.realRiver) {
        const rVol =
          hasRealRiver && exploring
            ? clamp(riverProximity, 0, 1) * 0.44 * (insideCabin ? 0.15 : 1.0)
            : 0.0001;
        this.realRiver.gain.gain.setTargetAtTime(rVol, t, 0.28);
        this.realRiver.filter.frequency.setTargetAtTime(insideCabin ? 520 : 1900 + riverProximity * 1400, t, 0.3);
      }
      if (this.realFire) {
        const hVol = hasRealFire
          ? activeFire * 0.48 * (0.85 + (stokeBoost - 1.0) * 0.42)
          : 0.0001;
        this.realFire.gain.gain.setTargetAtTime(hVol, t, 0.2);
        this.realFire.filter.frequency.setTargetAtTime(insideCabin ? 3400 : 1100, t, 0.25);
      }
      if (this.realCrickets) {
        const cVol =
          hasRealCrickets && nightFactor > 0.2
            ? clamp((nightFactor - 0.2) / 0.65, 0, 1) * 0.15 * (insideCabin ? 0.14 : 1.0)
            : 0.0001;
        this.realCrickets.gain.gain.setTargetAtTime(cVol, t, 0.5);
        this.realCrickets.filter.frequency.setTargetAtTime(insideCabin ? 1100 : 3200, t, 0.4);
      }
      if (this.realWind) {
        const wVol = hasRealWind
          ? (0.1 + 0.24 * lift + 0.1 * gust) * (insideCabin ? 0.18 : 1.0) * (exploring ? 1.0 : 0.7)
          : 0.0001;
        this.realWind.gain.gain.setTargetAtTime(wVol, t, 0.35);
        this.realWind.filter.frequency.setTargetAtTime(insideCabin ? 420 : 750 + lift * 1650 + gust * 600, t, 0.35);
      }

      // Procedural beds gracefully duck down once their real field recording is loaded
      const windFallbackMul = hasRealWind ? 0.35 : 1.0;
      const breezeTarget = (exploring ? 0.055 : 0.028) * (0.55 + gust * 0.85) * shelter * windFallbackMul;
      this.windLowGain?.gain.setTargetAtTime(breezeTarget, t, 0.22);
      this.windLowFilt?.frequency.setTargetAtTime(insideCabin ? 185 : 220 + gust * 220, t, 0.3);

      const pineFallbackMul = hasRealForest ? 0.42 : 1.0;
      const pineTarget = 0.036 * forestWeight * (0.28 + gust * 1.05) * (insideCabin ? 0.12 : 1.0) * pineFallbackMul;
      this.pineGain?.gain.setTargetAtTime(pineTarget, t, 0.24);
      this.pineFilt?.frequency.setTargetAtTime(1180 + gust * 860, t, 0.35);

      const riverFallbackMul = hasRealRiver ? 0.28 : 1.0;
      const riverTarget = exploring ? clamp(riverProximity, 0, 1) * 0.12 * (insideCabin ? 0.16 : 1.0) * riverFallbackMul : 0.0001;
      this.riverBedGain?.gain.setTargetAtTime(riverTarget, t, 0.25);
      this.riverBedFilt?.frequency.setTargetAtTime(310 + Math.sin(time * 0.7) * 85 + riverProximity * 140, t, 0.28);

      const fireFallbackMul = hasRealFire ? 0.35 : 1.0;
      const hearthTarget = activeFire * 0.16 * (0.85 + (stokeBoost - 1.0) * 0.45) * fireFallbackMul;
      this.fireBedGain?.gain.setTargetAtTime(hearthTarget, t, 0.16);
      this.fireBedFilt?.frequency.setTargetAtTime(insideCabin ? 260 + (stokeBoost - 1) * 140 : 155, t, 0.2);
    }

    // Subtle procedural ice-river bubble blips complement the real river recording
    if (exploring && riverProximity > 0.1 && !insideCabin) {
      this.gurgleTimer -= dt;
      if (this.gurgleTimer <= 0) {
        this.triggerRiverGurgle(ctx, riverProximity);
        this.gurgleTimer = (0.65 + Math.random() * 1.1) / Math.max(0.35, riverProximity);
      }
    }

    // Hearth snaps & ember ticks (gives close-up fireplace sparks tactile presence)
    const activeFire = exploring ? clamp(fireGain, 0, 1) : 0;
    const stokeBoost = clamp(fireStoke, 1.0, 2.0);
    if (activeFire > 0.05) {
      const rateScale = hasRealFire ? 0.65 : 1.0;
      this.crackleTimer -= dt;
      if (this.crackleTimer <= 0) {
        this.triggerFirePop(ctx, activeFire * stokeBoost * rateScale, Math.random() < 0.62);
        this.crackleTimer = (0.2 + Math.random() * 0.68) / (0.75 + (stokeBoost - 1) * 0.9);
      }
      this.emberTickTimer -= dt;
      if (this.emberTickTimer <= 0) {
        this.triggerFirePop(ctx, activeFire * 0.42 * stokeBoost * rateScale, true);
        this.emberTickTimer = 0.09 + Math.random() * 0.26;
      }
    }

    // Real recorded birds during dawn/day/evening near trees or valley
    if (this.bank && nightFactor < 0.55) {
      this.birdTimer -= dt;
      if (this.birdTimer <= 0) {
        const birdBuf = this.bank.pickRandom('bird', AUDIO_FILES.birds);
        if (birdBuf) {
          const pan = Math.random() * 1.4 - 0.7;
          const pitch = 0.94 + Math.random() * 0.12;
          const vol = (insideCabin ? 0.08 : 0.22) * (0.65 + forestDensity * 0.45);
          this.playOneShot(birdBuf, vol, pitch, pan, insideCabin ? 900 : 12000);
        }
        this.birdTimer = 11 + Math.random() * 16;
      }
    }

    // High-altitude gliding bird/gull cries when flying or looking over the valley
    if (this.bank && (flying || altitudeNorm > 0.4) && nightFactor < 0.65 && !insideCabin) {
      this.gullTimer -= dt;
      if (this.gullTimer <= 0) {
        const gullBuf = this.bank.pickRandom('gull', AUDIO_FILES.gulls);
        if (gullBuf) {
          this.playOneShot(gullBuf, 0.14, 0.9 + Math.random() * 0.16, Math.random() * 1.5 - 0.75, 8500);
        }
        this.gullTimer = 14 + Math.random() * 20;
      }
    }

    // Distant horned owl calls at night
    if (nightFactor > 0.35) {
      this.owlTimer -= dt;
      if (this.owlTimer <= 0) {
        this.triggerOwlCall(ctx, insideCabin);
        this.owlTimer = 16 + Math.random() * 14;
      }
    } else {
      this.owlTimer = Math.min(this.owlTimer, 4.5);
    }
  }

  dispose(): void {
    for (const s of this.sources) {
      try {
        s.stop();
        s.disconnect();
      } catch {
        // already stopped
      }
    }
    this.sources.length = 0;
    this.realForest = null;
    this.realRiver = null;
    this.realFire = null;
    this.realCrickets = null;
    this.realWind = null;
    this.outGain?.disconnect();
    this.outGain = null;
    this.whiteBuf = null;
    this.bank = null;
    this.ctx = null;
    this.initialized = false;
  }
}
