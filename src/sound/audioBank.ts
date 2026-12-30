/**
 * Lazy Web Audio loader & cache for the user's real CC0 .ogg recordings
 * bundled under /public/assets/aistudio/.
 * Every load fails gracefully so playback silently falls back to synthesis
 * if a browser blocks audio decoding or a clip is unavailable.
 */

export const AUDIO_BASE = '/assets/aistudio/';

export const AUDIO_FILES = {
  // Loops
  forestLoop: 'forest_loop_78977562.ogg',
  riverLoop: 'river_loop_a0238792.ogg',
  fireLoop: 'fire_loop_956b61d4.ogg',
  cricketsLoop: 'crickets_loop_a8cd1124.ogg',
  windLoop: 'wind_balcony_83e00b2e.ogg',

  // Footsteps by surface
  woodSteps: ['wood01_482d97c5.ogg', 'wood02_588bb121.ogg', 'wood03_9b677c28.ogg'],
  stairsWood: ['stairs_wood_1a449739.ogg'],
  leavesSteps: ['leaves01_93b3bbcd.ogg', 'leaves02_477c35bf.ogg'],
  gravelSteps: ['gravel_34e6057e.ogg'],
  sandSteps: ['sand01_ae438a65.ogg', 'sand02_5f751797.ogg'],
  mudSteps: ['mud02_354682c2.ogg'],
  stoneSteps: ['stone01_99b04d78.ogg'],

  // Cabin, door & painting effects
  doorOpen: 'door_open_4ab93bab.ogg',
  doorClose: 'door_close_fd21c0e7.ogg',
  creaks: ['creak1_8a346186.ogg', 'creak2_8a990afd.ogg', 'creak3_f9638787.ogg'],
  switchBig: 'switch_big_f05dd034.ogg',
  digSoft: 'dig_soft_c27cb591.ogg',
  stonePut: 'stone_put_bc25f45f.ogg',

  // Wildlife / sky one-shots
  birds: [
    'bird_1_b49fc3af.ogg',
    'bird_2_ab62f094.ogg',
    'bird_3_4fbaf139.ogg',
    'bird_4_e98317d7.ogg',
  ],
  gulls: [
    'gull_1_53fd30bb.ogg',
    'gull_2_a8850de7.ogg',
    'gull_3_86dbc9c5.ogg',
  ],
} as const;

export class AudioBank {
  private readonly buffers = new Map<string, AudioBuffer>();
  private readonly inFlight = new Map<string, Promise<AudioBuffer | null>>();
  private readonly lastPicked = new Map<string, number>();
  private preloaded = false;

  get(filename: string): AudioBuffer | null {
    return this.buffers.get(filename) ?? null;
  }

  has(filename: string): boolean {
    return this.buffers.has(filename);
  }

  pickRandom(key: string, files: readonly string[]): AudioBuffer | null {
    const ready: AudioBuffer[] = [];
    for (let i = 0; i < files.length; i++) {
      const b = this.buffers.get(files[i]);
      if (b) ready.push(b);
    }
    if (ready.length === 0) return null;
    if (ready.length === 1) return ready[0];

    let idx = Math.floor(Math.random() * ready.length);
    const prev = this.lastPicked.get(key);
    if (prev !== undefined && idx === prev) {
      idx = (idx + 1) % ready.length;
    }
    this.lastPicked.set(key, idx);
    return ready[idx];
  }

  load(ctx: AudioContext, filename: string): Promise<AudioBuffer | null> {
    const cached = this.buffers.get(filename);
    if (cached) return Promise.resolve(cached);
    const pending = this.inFlight.get(filename);
    if (pending) return pending;

    const promise = (async () => {
      try {
        const res = await fetch(`${AUDIO_BASE}${filename}`);
        if (!res.ok) return null;
        const arr = await res.arrayBuffer();
        const decoded = await ctx.decodeAudioData(arr);
        this.buffers.set(filename, decoded);
        return decoded;
      } catch {
        return null;
      } finally {
        this.inFlight.delete(filename);
      }
    })();

    this.inFlight.set(filename, promise);
    return promise;
  }

  preloadAll(ctx: AudioContext, onLoopReady?: (filename: string, buf: AudioBuffer) => void): void {
    if (this.preloaded) return;
    this.preloaded = true;

    const loops = [
      AUDIO_FILES.forestLoop,
      AUDIO_FILES.riverLoop,
      AUDIO_FILES.fireLoop,
      AUDIO_FILES.cricketsLoop,
      AUDIO_FILES.windLoop,
    ];
    for (const file of loops) {
      void this.load(ctx, file).then((buf) => {
        if (buf && onLoopReady) onLoopReady(file, buf);
      });
    }

    const oneShots: string[] = [
      ...AUDIO_FILES.woodSteps,
      ...AUDIO_FILES.stairsWood,
      ...AUDIO_FILES.leavesSteps,
      ...AUDIO_FILES.gravelSteps,
      ...AUDIO_FILES.sandSteps,
      ...AUDIO_FILES.mudSteps,
      ...AUDIO_FILES.stoneSteps,
      AUDIO_FILES.doorOpen,
      AUDIO_FILES.doorClose,
      ...AUDIO_FILES.creaks,
      AUDIO_FILES.switchBig,
      AUDIO_FILES.digSoft,
      AUDIO_FILES.stonePut,
      ...AUDIO_FILES.birds,
      ...AUDIO_FILES.gulls,
    ];

    // Load short foley clips in gentle batches to avoid network burst on first click
    const queue = oneShots.slice();
    const loadNextBatch = () => {
      const batch = queue.splice(0, 6);
      if (batch.length === 0) return;
      void Promise.all(batch.map((f) => this.load(ctx, f))).then(() => {
        if (queue.length > 0) {
          window.setTimeout(loadNextBatch, 180);
        }
      });
    };
    window.setTimeout(loadNextBatch, 120);
  }

  dispose(): void {
    this.buffers.clear();
    this.inFlight.clear();
    this.lastPicked.clear();
    this.preloaded = false;
  }
}
