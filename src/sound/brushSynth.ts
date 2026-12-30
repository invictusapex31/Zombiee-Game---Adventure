import { BrushId } from '../world/types';
import { AUDIO_FILES, AudioBank } from './audioBank';
import { FeltMusic, pentatonicNoteHz } from './feltMusic';
import { AmbienceFrameInput, ValleyAmbience } from './valleyAmbience';

export type SoundSurface = 'wood' | 'stairs' | 'leaves' | 'gravel' | 'sand' | 'mud' | 'stone' | 'snow';

const VOLUME_STORAGE_KEY = 'snowvalley.sound.volume';
const MUTED_STORAGE_KEY = 'snowvalley.sound.muted';

/**
 * Calm three-layer Web Audio soundscape (Music, Nature, Effects):
 * - User's real CC0 .ogg recordings for loops, footsteps, doors, creaks, birds & gulls
 * - D-major pentatonic felt piano & swelling 10s chord pads from Music.cs / Synth.cs
 * - Shared pentatonic brush notes & subtle procedural backups while audio decodes
 * - Volume & mute remembered in localStorage
 */
export class BrushSynth {
  private ctx: AudioContext | null = null;
  private masterGain: GainNode | null = null;
  private musicGain: GainNode | null = null;
  private natureGain: GainNode | null = null;
  private effectsGain: GainNode | null = null;

  private muted = false;
  private volume = 0.65;
  private lastNoteAt = 0;
  private noteIdx = 0;

  private readonly bank = new AudioBank();
  private readonly music = new FeltMusic();
  private readonly ambience = new ValleyAmbience();

  constructor() {
    try {
      const savedVol = localStorage.getItem(VOLUME_STORAGE_KEY);
      if (savedVol !== null) {
        const parsed = Number(savedVol);
        if (Number.isFinite(parsed)) this.volume = Math.max(0.05, Math.min(1, parsed));
      }
      const savedMuted = localStorage.getItem(MUTED_STORAGE_KEY);
      if (savedMuted === '1') this.muted = true;
    } catch {
      // ignore storage errors
    }
  }

  private persist(): void {
    try {
      localStorage.setItem(VOLUME_STORAGE_KEY, String(this.volume));
      localStorage.setItem(MUTED_STORAGE_KEY, this.muted ? '1' : '0');
    } catch {
      // ignore storage errors
    }
  }

  private ensureContext(): AudioContext | null {
    if (this.muted) return null;
    if (!this.ctx) {
      const AC =
        window.AudioContext ||
        (window as unknown as { webkitAudioContext: typeof AudioContext }).webkitAudioContext;
      if (!AC) return null;
      const ctx = new AC();
      this.ctx = ctx;

      const master = ctx.createGain();
      master.gain.value = this.muted ? 0 : this.volume;
      master.connect(ctx.destination);
      this.masterGain = master;

      const musicBus = ctx.createGain();
      musicBus.gain.value = 0.88;
      musicBus.connect(master);
      this.musicGain = musicBus;

      const natureBus = ctx.createGain();
      natureBus.gain.value = 0.92;
      natureBus.connect(master);
      this.natureGain = natureBus;

      const fxBus = ctx.createGain();
      fxBus.gain.value = 0.9;
      fxBus.connect(master);
      this.effectsGain = fxBus;

      this.ambience.attach(ctx, natureBus, this.bank);
      this.music.attach(ctx, musicBus);
      this.bank.preloadAll(ctx, (filename, buf) => {
        this.ambience.attachRealLoop(filename, buf);
      });
    }
    if (this.ctx.state === 'suspended') {
      void this.ctx.resume();
    }
    return this.ctx;
  }

  /** Unlocks Web Audio on first user interaction so recordings & piano fade in smoothly. */
  unlock(): void {
    this.ensureContext();
  }

  updateAmbience(input: AmbienceFrameInput): void {
    if (!this.ctx || this.muted || this.ctx.state !== 'running') return;
    this.ambience.update(input);
    this.music.tick(input.dt, true);
  }

  get isMuted(): boolean {
    return this.muted;
  }

  get currentVolume(): number {
    return this.volume;
  }

  getEffectsTarget(): { ctx: AudioContext; bus: AudioNode } | null {
    const ctx = this.ensureContext();
    if (!ctx || !this.effectsGain || this.muted) return null;
    return { ctx, bus: this.effectsGain };
  }

  toggleMute(): boolean {
    this.muted = !this.muted;
    this.persist();
    if (this.masterGain && this.ctx) {
      this.masterGain.gain.setTargetAtTime(this.muted ? 0 : this.volume, this.ctx.currentTime, 0.06);
    }
    return this.muted;
  }

  adjustVolume(delta: number): number {
    this.volume = Math.max(0.05, Math.min(1.0, this.volume + delta));
    if (this.muted && delta > 0) this.muted = false;
    this.persist();
    if (this.masterGain && this.ctx) {
      this.masterGain.gain.setTargetAtTime(this.muted ? 0 : this.volume, this.ctx.currentTime, 0.05);
    }
    return this.volume;
  }

  private playFxBuffer(buf: AudioBuffer, gainValue: number, pitch = 1.0, delaySec = 0): void {
    const ctx = this.ctx;
    if (!ctx || !this.effectsGain) return;
    const src = ctx.createBufferSource();
    src.buffer = buf;
    src.playbackRate.value = pitch;
    const gain = ctx.createGain();
    gain.gain.value = gainValue;
    src.connect(gain);
    gain.connect(this.effectsGain);
    src.start(ctx.currentTime + delaySec);
  }

  playDiscoveryBell(): void {
    if (!this.ensureContext()) return;
    this.music.playDiscoveryBell();
  }

  playChime(offset = 0): void {
    if (!this.ensureContext()) return;
    this.music.playChime(offset);
  }

  playBrushNote(brush: BrushId): void {
    const nowMs = performance.now();
    if (nowMs - this.lastNoteAt < 140) return;
    this.lastNoteAt = nowMs;

    const ctx = this.ensureContext();
    if (!ctx || !this.effectsGain) return;

    // Tactile CC0 foley under the musical note for grounded storybook feel
    if (brush === 'rocks') {
      const stoneBuf = this.bank.get(AUDIO_FILES.stonePut);
      if (stoneBuf) this.playFxBuffer(stoneBuf, 0.16, 0.92 + Math.random() * 0.16);
    } else if (brush === 'hills' || brush === 'erase') {
      const digBuf = this.bank.get(AUDIO_FILES.digSoft);
      if (digBuf) this.playFxBuffer(digBuf, 0.11, 0.9 + Math.random() * 0.18);
    } else if (brush === 'cabin') {
      const swBuf = this.bank.get(AUDIO_FILES.stonePut);
      if (swBuf) this.playFxBuffer(swBuf, 0.24, 0.78);
    }

    // Soft D-major pentatonic harmonic note in tune with the felt piano soundtrack
    const t = ctx.currentTime;
    const osc = ctx.createOscillator();
    const gain = ctx.createGain();
    const filter = ctx.createBiquadFilter();

    let baseDegree = 5;
    let wave: OscillatorType = 'sine';
    let peak = 0.068;
    if (brush === 'hills') {
      baseDegree = 5;
      wave = 'triangle';
      peak = 0.056;
    } else if (brush === 'water') {
      baseDegree = 8;
      wave = 'sine';
      peak = 0.065;
    } else if (brush === 'forest') {
      baseDegree = 6;
      wave = 'sine';
      peak = 0.058;
    } else if (brush === 'meadow') {
      baseDegree = 9;
      wave = 'sine';
      peak = 0.055;
    } else if (brush === 'rocks') {
      baseDegree = 3;
      wave = 'triangle';
      peak = 0.052;
    } else if (brush === 'cabin') {
      baseDegree = 10;
      wave = 'triangle';
      peak = 0.11;
    } else {
      baseDegree = 7;
      wave = 'sine';
      peak = 0.036;
    }

    const degree = baseDegree + (this.noteIdx++ % 4);
    const freq = pentatonicNoteHz(degree);
    osc.type = wave;
    osc.frequency.setValueAtTime(freq, t);

    filter.type = 'lowpass';
    filter.frequency.setValueAtTime(brush === 'water' ? 1400 : 960, t);

    gain.gain.setValueAtTime(0.0001, t);
    gain.gain.exponentialRampToValueAtTime(peak, t + 0.018);
    gain.gain.exponentialRampToValueAtTime(0.0001, t + (brush === 'cabin' ? 1.1 : 0.48));

    osc.connect(filter);
    filter.connect(gain);
    gain.connect(this.effectsGain);
    osc.start(t);
    osc.stop(t + 1.2);
  }

  private createNoiseBurst(ctx: AudioContext, durationSec: number): AudioBufferSourceNode {
    const len = Math.max(1, Math.floor(ctx.sampleRate * durationSec));
    const buf = ctx.createBuffer(1, len, ctx.sampleRate);
    const data = buf.getChannelData(0);
    for (let i = 0; i < len; i++) {
      data[i] = Math.random() * 2 - 1;
    }
    const src = ctx.createBufferSource();
    src.buffer = buf;
    return src;
  }

  playDoorOpen(): void {
    const ctx = this.ensureContext();
    if (!ctx || !this.effectsGain) return;

    const realOpen = this.bank.get(AUDIO_FILES.doorOpen);
    const realCreak = this.bank.pickRandom('creak', AUDIO_FILES.creaks);
    if (realOpen) {
      this.playFxBuffer(realOpen, 0.36, 0.96 + Math.random() * 0.08);
      if (realCreak && Math.random() < 0.72) {
        this.playFxBuffer(realCreak, 0.16, 0.92 + Math.random() * 0.14, 0.08);
      }
      return;
    }

    // Fallback synthesized door latch & creak
    const t = ctx.currentTime;
    const click = this.createNoiseBurst(ctx, 0.045);
    const cFilt = ctx.createBiquadFilter();
    cFilt.type = 'bandpass';
    cFilt.frequency.setValueAtTime(1450, t);
    cFilt.Q.value = 3.2;
    const cGain = ctx.createGain();
    cGain.gain.setValueAtTime(0.001, t);
    cGain.gain.exponentialRampToValueAtTime(0.11, t + 0.006);
    cGain.gain.exponentialRampToValueAtTime(0.0001, t + 0.045);
    click.connect(cFilt);
    cFilt.connect(cGain);
    cGain.connect(this.effectsGain);
    click.start(t);
    click.stop(t + 0.05);
  }

  playDoorClose(): void {
    const ctx = this.ensureContext();
    if (!ctx || !this.effectsGain) return;

    const realClose = this.bank.get(AUDIO_FILES.doorClose);
    const realCreak = this.bank.pickRandom('creak', AUDIO_FILES.creaks);
    if (realClose) {
      if (realCreak && Math.random() < 0.5) {
        this.playFxBuffer(realCreak, 0.12, 0.88 + Math.random() * 0.12);
      }
      this.playFxBuffer(realClose, 0.38, 0.96 + Math.random() * 0.08, 0.06);
      return;
    }

    const t = ctx.currentTime;
    const thud = ctx.createOscillator();
    thud.type = 'triangle';
    thud.frequency.setValueAtTime(115, t + 0.18);
    thud.frequency.exponentialRampToValueAtTime(52, t + 0.3);
    const tGain = ctx.createGain();
    tGain.gain.setValueAtTime(0.0001, t + 0.18);
    tGain.gain.exponentialRampToValueAtTime(0.2, t + 0.19);
    tGain.gain.exponentialRampToValueAtTime(0.0001, t + 0.32);
    thud.connect(tGain);
    tGain.connect(this.effectsGain);
    thud.start(t + 0.18);
    thud.stop(t + 0.34);
  }

  playSwitchClick(): void {
    const ctx = this.ensureContext();
    if (!ctx || !this.effectsGain) return;

    const realSwitch = this.bank.get(AUDIO_FILES.switchBig);
    if (realSwitch) {
      this.playFxBuffer(realSwitch, 0.28, 0.95 + Math.random() * 0.1);
      return;
    }

    const t = ctx.currentTime;
    const click = this.createNoiseBurst(ctx, 0.03);
    const filt = ctx.createBiquadFilter();
    filt.type = 'bandpass';
    filt.frequency.setValueAtTime(2400, t);
    filt.Q.value = 4.5;
    const gain = ctx.createGain();
    gain.gain.setValueAtTime(0.0001, t);
    gain.gain.exponentialRampToValueAtTime(0.11, t + 0.004);
    gain.gain.exponentialRampToValueAtTime(0.0001, t + 0.03);
    click.connect(filt);
    filt.connect(gain);
    gain.connect(this.effectsGain);
    click.start(t);
    click.stop(t + 0.035);
  }

  playFireStoke(): void {
    const ctx = this.ensureContext();
    if (!ctx || !this.effectsGain) return;
    const t = ctx.currentTime;

    const digBuf = this.bank.get(AUDIO_FILES.digSoft);
    if (digBuf) this.playFxBuffer(digBuf, 0.18, 0.72);

    const whoosh = this.createNoiseBurst(ctx, 0.52);
    const filt = ctx.createBiquadFilter();
    filt.type = 'lowpass';
    filt.frequency.setValueAtTime(260, t);
    filt.frequency.exponentialRampToValueAtTime(780, t + 0.16);
    filt.frequency.exponentialRampToValueAtTime(220, t + 0.5);
    const gain = ctx.createGain();
    gain.gain.setValueAtTime(0.0001, t);
    gain.gain.linearRampToValueAtTime(0.13, t + 0.08);
    gain.gain.exponentialRampToValueAtTime(0.0001, t + 0.52);
    whoosh.connect(filt);
    filt.connect(gain);
    gain.connect(this.effectsGain);
    whoosh.start(t);
    whoosh.stop(t + 0.55);
  }

  playFootstep(surface: SoundSurface | boolean): void {
    const ctx = this.ensureContext();
    if (!ctx || !this.effectsGain) return;

    const surf: SoundSurface =
      typeof surface === 'boolean' ? (surface ? 'wood' : 'snow') : surface;

    let buf: AudioBuffer | null = null;
    let vol = 0.14;
    if (surf === 'wood') {
      buf = this.bank.pickRandom('wood', AUDIO_FILES.woodSteps);
      vol = 0.22;
    } else if (surf === 'stairs') {
      buf = this.bank.pickRandom('stairs', AUDIO_FILES.stairsWood);
      vol = 0.22;
    } else if (surf === 'leaves') {
      buf = this.bank.pickRandom('leaves', AUDIO_FILES.leavesSteps);
      vol = 0.18;
    } else if (surf === 'gravel') {
      buf = this.bank.pickRandom('gravel', AUDIO_FILES.gravelSteps);
      vol = 0.16;
    } else if (surf === 'sand') {
      buf = this.bank.pickRandom('sand', AUDIO_FILES.sandSteps);
      vol = 0.14;
    } else if (surf === 'mud') {
      buf = this.bank.pickRandom('mud', AUDIO_FILES.mudSteps);
      vol = 0.15;
    } else if (surf === 'stone') {
      buf = this.bank.pickRandom('stone', AUDIO_FILES.stoneSteps);
      vol = 0.17;
    } else {
      // Soft muffled snow crunch using real sand/leaves at lower pitch + crisp puff
      buf =
        this.bank.pickRandom('snow-sand', AUDIO_FILES.sandSteps) ??
        this.bank.pickRandom('snow-leaves', AUDIO_FILES.leavesSteps);
      vol = 0.11;
    }

    if (buf) {
      const pitch =
        surf === 'snow'
          ? 0.72 + Math.random() * 0.12
          : 0.92 + Math.random() * 0.16;
      this.playFxBuffer(buf, vol, pitch);
      return;
    }

    // Fallback synthesized footstep
    const onWood = surf === 'wood' || surf === 'stairs';
    const t = ctx.currentTime;
    const src = this.createNoiseBurst(ctx, onWood ? 0.065 : 0.11);
    const filt = ctx.createBiquadFilter();
    filt.type = onWood ? 'bandpass' : 'lowpass';
    filt.frequency.setValueAtTime(onWood ? 210 + Math.random() * 55 : 460 + Math.random() * 140, t);
    if (onWood) filt.Q.value = 1.6;
    const gain = ctx.createGain();
    gain.gain.setValueAtTime(0.0001, t);
    gain.gain.exponentialRampToValueAtTime(onWood ? 0.11 : 0.045, t + 0.01);
    gain.gain.exponentialRampToValueAtTime(0.0001, t + (onWood ? 0.065 : 0.11));
    src.connect(filt);
    filt.connect(gain);
    gain.connect(this.effectsGain);
    src.start(t);
    src.stop(t + (onWood ? 0.07 : 0.12));
  }

  dispose(): void {
    this.ambience.dispose();
    this.music.dispose();
    this.bank.dispose();
    if (this.ctx) {
      void this.ctx.close();
      this.ctx = null;
    }
  }
}
