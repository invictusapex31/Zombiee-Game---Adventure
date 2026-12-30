/**
 * D-major pentatonic felt piano, 10s swelling chord pads, chime, and far bell.
 * Directly adapted from the attached Wildbrush Synth.cs & Music.cs so every
 * tone that overlaps stays warmly in key.
 */

const PENTATONIC_STEPS = [0, 2, 4, 7, 9];
const BASE_D3_HZ = 146.832;
const PIANO_LOW = 5;
const PIANO_HIGH = 14;

/** Degree 0 is D3 (146.83 Hz); five degrees make an octave. */
export function pentatonicNoteHz(degree: number): number {
  const octave = Math.floor(degree / 5);
  const step = degree - octave * 5;
  return BASE_D3_HZ * Math.pow(2, octave + PENTATONIC_STEPS[step] / 12);
}

function normalizeIntoBuffer(ctx: AudioContext, data: Float32Array, peak: number): AudioBuffer {
  let top = 0;
  for (let i = 0; i < data.length; i++) {
    const a = Math.abs(data[i]);
    if (a > top) top = a;
  }
  if (top > 0) {
    const scale = peak / top;
    for (let i = 0; i < data.length; i++) data[i] *= scale;
  }
  const buf = ctx.createBuffer(1, data.length, ctx.sampleRate);
  buf.getChannelData(0).set(data);
  return buf;
}

function synthToneBuffer(
  ctx: AudioContext,
  frequency: number,
  seconds: number,
  attack: number,
  decay: number,
  partials: readonly number[],
  levels: readonly number[],
  upperDecay: number,
): AudioBuffer {
  const rate = ctx.sampleRate;
  const len = Math.floor(rate * seconds);
  const data = new Float32Array(len);

  for (let p = 0; p < partials.length; p++) {
    const step = (2 * Math.PI * frequency * partials[p]) / rate;
    const fall = decay + upperDecay * p;
    const lvl = levels[p];
    for (let i = 0; i < len; i++) {
      data[i] += Math.sin(step * i) * lvl * Math.exp((-i / rate) * fall);
    }
  }

  const rise = Math.max(1, Math.floor(attack * rate));
  const release = Math.max(1, Math.floor(rate / 3));
  for (let i = 0; i < len; i++) {
    const envIn = Math.min(1, i / rise);
    const envOut = Math.min(1, (len - 1 - i) / release);
    data[i] *= envIn * envOut;
  }
  return normalizeIntoBuffer(ctx, data, 0.5);
}

function synthPadBuffer(ctx: AudioContext, degrees: readonly number[]): AudioBuffer {
  const rate = ctx.sampleRate;
  const len = Math.floor(rate * 10);
  const data = new Float32Array(len);

  for (let d = 0; d < degrees.length; d++) {
    const hz = pentatonicNoteHz(degrees[d]);
    for (let voice = -1; voice <= 1; voice += 2) {
      const step = (2 * Math.PI * hz * (1 + voice * 0.0022)) / rate;
      for (let i = 0; i < len; i++) {
        data[i] += Math.sin(step * i) + 0.12 * Math.sin(2 * step * i);
      }
    }
  }

  for (let i = 0; i < len; i++) {
    const swell = Math.sin((Math.PI * i) / len);
    data[i] *= swell * swell;
  }
  return normalizeIntoBuffer(ctx, data, 0.42);
}

/**
 * Calm sparse music bed: ~40 seconds of felt piano & swelling pads,
 * followed by 40-90 seconds of open winter silence.
 */
export class FeltMusic {
  private ctx: AudioContext | null = null;
  private outGain: GainNode | null = null;
  private pianoBuffers = new Map<number, AudioBuffer>();
  private padBuffers: AudioBuffer[] = [];
  private chimeBuffer: AudioBuffer | null = null;
  private bellBuffer: AudioBuffer | null = null;
  private initialized = false;

  private playing = false;
  private nextAt = 0;
  private endsAt = 0;
  private nextPadAt = 0;
  private degree = 9;
  private elapsed = 0;

  attach(ctx: AudioContext, destination: AudioNode): void {
    if (this.initialized) return;
    this.initialized = true;
    this.ctx = ctx;

    const out = ctx.createGain();
    out.gain.value = 1.0;
    out.connect(destination);
    this.outGain = out;

    // Synthesize core palette eagerly only once on user audio unlock
    // (small buffers, total ~2ms CPU time on desktop)
    for (let d = PIANO_LOW; d <= PIANO_HIGH; d++) {
      this.pianoBuffers.set(
        d,
        synthToneBuffer(ctx, pentatonicNoteHz(d), 4.6, 0.012, 1.1, [1, 2, 3, 4], [1, 0.32, 0.1, 0.04], 0.8),
      );
    }

    this.chimeBuffer = synthToneBuffer(
      ctx,
      pentatonicNoteHz(12),
      2.2,
      0.006,
      2.2,
      [1, 2.76, 5.4],
      [1, 0.18, 0.05],
      1.6,
    );
    this.bellBuffer = synthToneBuffer(
      ctx,
      pentatonicNoteHz(5),
      6.4,
      0.03,
      0.65,
      [0.5, 1, 1.19, 2, 3],
      [0.45, 1, 0.25, 0.2, 0.05],
      0.5,
    );

    // Defer 10s chord pads slightly so initial click feels instant
    window.setTimeout(() => {
      if (!this.ctx || !this.initialized) return;
      const chords = [
        [0, 3, 7],
        [-1, 4, 6],
        [1, 4, 8],
        [-2, 3, 5],
      ];
      this.padBuffers = chords.map((c) => synthPadBuffer(this.ctx!, c));
    }, 320);

    this.nextAt = 2.6;
  }

  private playBuffer(buf: AudioBuffer, gainValue: number, pitch = 1.0, pan = 0): void {
    const ctx = this.ctx;
    if (!ctx || !this.outGain) return;
    const src = ctx.createBufferSource();
    src.buffer = buf;
    src.playbackRate.value = pitch;

    const gain = ctx.createGain();
    gain.gain.value = gainValue;

    if (typeof ctx.createStereoPanner === 'function' && pan !== 0) {
      const panner = ctx.createStereoPanner();
      panner.pan.value = pan;
      src.connect(gain);
      gain.connect(panner);
      panner.connect(this.outGain);
    } else {
      src.connect(gain);
      gain.connect(this.outGain);
    }
    src.start();
  }

  private between(a: number, b: number): number {
    return a + Math.random() * (b - a);
  }

  tick(dt: number, active: boolean): void {
    if (!this.initialized || !this.ctx || !active) return;
    this.elapsed += dt;
    const now = this.elapsed;

    if (!this.playing) {
      if (now < this.nextAt) return;
      this.playing = true;
      this.endsAt = now + this.between(34, 46);
      this.nextPadAt = now;
      this.nextAt = now + this.between(1.4, 2.8);
    }

    if (now >= this.endsAt) {
      this.playing = false;
      this.nextAt = now + this.between(40, 90);
      return;
    }

    if (this.padBuffers.length > 0 && now >= this.nextPadAt && now < this.endsAt - 6) {
      const pad = this.padBuffers[Math.floor(Math.random() * this.padBuffers.length)];
      this.playBuffer(pad, 0.16);
      this.nextPadAt = now + this.between(7, 9);
    }

    if (now < this.nextAt) return;
    const step = Math.floor(Math.random() * 7) - 3;
    this.degree = Math.max(PIANO_LOW, Math.min(PIANO_HIGH, this.degree + step));
    const buf = this.pianoBuffers.get(this.degree);
    if (buf) {
      const pan = (this.degree - 9.5) * 0.08;
      this.playBuffer(buf, this.between(0.18, 0.34), 1.0, pan);
    }
    if (Math.random() < 0.25) {
      const lower = this.pianoBuffers.get(Math.max(PIANO_LOW, this.degree - 3));
      if (lower) this.playBuffer(lower, 0.14, 1.0, -0.2);
    }
    this.nextAt = now + (Math.random() < 0.2 ? this.between(3.5, 5.0) : this.between(0.9, 2.4));
  }

  /** Plays a soft wind chime note (great for subtle UI/lamp/brush moments). */
  playChime(degreeOffset = 0, volume = 0.22): void {
    if (!this.chimeBuffer) return;
    const pitch = Math.pow(2, (degreeOffset * 2) / 12);
    this.playBuffer(this.chimeBuffer, volume, pitch);
  }

  /** Plays a warm far bell when discovering a new journal chapter. */
  playDiscoveryBell(): void {
    if (this.bellBuffer) this.playBuffer(this.bellBuffer, 0.28);
    if (this.chimeBuffer) {
      window.setTimeout(() => {
        if (this.chimeBuffer) this.playBuffer(this.chimeBuffer, 0.14, 1.0, 0.22);
      }, 160);
    }
  }

  dispose(): void {
    this.pianoBuffers.clear();
    this.padBuffers = [];
    this.chimeBuffer = null;
    this.bellBuffer = null;
    this.outGain?.disconnect();
    this.outGain = null;
    this.ctx = null;
    this.initialized = false;
  }
}
