/**
 * Quiet adventure story chapters & field journal entries for Snow Valley.
 * Unlocked organically by real actions in the world — never timed, never scored.
 * Persisted cleanly in localStorage.
 */

export type StoryChapterId =
  | 'first-light'
  | 'meltwater'
  | 'pine-chorus'
  | 'quiet-company'
  | 'threshold'
  | 'hearth'
  | 'fireside-chair'
  | 'morning-frost'
  | 'wings-over-snow';

export interface StoryChapter {
  id: StoryChapterId;
  number: string;
  title: string;
  hint: string;
  entry: string;
}

export const STORY_CHAPTERS: readonly StoryChapter[] = [
  {
    id: 'first-light',
    number: '01',
    title: 'First Light Over the Basin',
    hint: 'Step down into the snow valley.',
    entry:
      'From above it looked like a quiet page waiting for ink. Down here the wind holds the scent of spruce resin, and every step settles into soft powder with a whisper.',
  },
  {
    id: 'meltwater',
    number: '02',
    title: 'The Meltwater Bend',
    hint: 'Walk close to the winter river.',
    entry:
      'Where the banks soften, dark water still threads between plates of pale ice. If you stand still a moment, you can hear the small hollow notes bubbling underneath.',
  },
  {
    id: 'pine-chorus',
    number: '03',
    title: 'High Pine Chorus',
    hint: 'Wander into a thick stand of snowy pines.',
    entry:
      'Beneath the snow-weighted boughs the air grows hushed and warmer. Dry needles turn the breeze into a steady sigh, shifting gently from tree to tree.',
  },
  {
    id: 'quiet-company',
    number: '04',
    title: 'Quiet Company',
    hint: 'Draw near a shy creature of the valley.',
    entry:
      'You are not the only one keeping watch. A pair of ears lifts beyond the meadow grass, pauses to weigh your footsteps, and decides the evening is safe enough to stay.',
  },
  {
    id: 'threshold',
    number: '05',
    title: 'Threshold of Timber',
    hint: 'Open the cabin door and step inside.',
    entry:
      'The iron latch lifts with a tired click, and pine walls close around the cold. On the side table a lamp throws warm amber across three small paintings of this very valley.',
  },
  {
    id: 'hearth',
    number: '06',
    title: 'Ashes to Hearth',
    hint: 'Stoke the fireplace inside the cabin.',
    entry:
      'One nudge of the logs sends bright sparks curling up the stone chimney. The kettle warms on the slab while the whole room answers with a low orange crackle.',
  },
  {
    id: 'fireside-chair',
    number: '07',
    title: 'The Fireside Chair',
    hint: 'Rest in the armchair beside the hearth.',
    entry:
      'Nothing asks to be hurried here. Through the frosted glass the ridge turns dusk-blue, while the flames fold back and forth like a slow tide.',
  },
  {
    id: 'morning-frost',
    number: '08',
    title: 'Morning After Frost',
    hint: 'Sleep in the cabin bed until morning.',
    entry:
      'You wake to paler rose along the windowpanes and quiet birdcalls drifting across the porch. A thin skin of fresh light rests over yesterday’s footprints.',
  },
  {
    id: 'wings-over-snow',
    number: '09',
    title: 'Wings Over Snow',
    hint: 'Lift above the treeline or reach the outer hills.',
    entry:
      'Seen from high air, the hills dissolve into three pale folds of mist and shadow. The edge of the valley never quite arrives — only further sky.',
  },
] as const;

const STORY_STORAGE_KEY = 'snowvalley.story.v1';

export class ValleyStory {
  private unlocked = new Set<StoryChapterId>();

  constructor() {
    this.load();
  }

  private load(): void {
    try {
      const raw = localStorage.getItem(STORY_STORAGE_KEY);
      if (!raw) return;
      const parsed = JSON.parse(raw) as unknown;
      if (Array.isArray(parsed)) {
        for (const id of parsed) {
          if (typeof id === 'string' && STORY_CHAPTERS.some((c) => c.id === id)) {
            this.unlocked.add(id as StoryChapterId);
          }
        }
      }
    } catch {
      // ignore storage errors
    }
  }

  private save(): void {
    try {
      localStorage.setItem(STORY_STORAGE_KEY, JSON.stringify(Array.from(this.unlocked)));
    } catch {
      // ignore storage errors
    }
  }

  has(id: StoryChapterId): boolean {
    return this.unlocked.has(id);
  }

  unlock(id: StoryChapterId): StoryChapter | null {
    if (this.unlocked.has(id)) return null;
    this.unlocked.add(id);
    this.save();
    return STORY_CHAPTERS.find((c) => c.id === id) ?? null;
  }

  getUnlockedIds(): StoryChapterId[] {
    return Array.from(this.unlocked);
  }

  getDiscoveredCount(): number {
    return this.unlocked.size;
  }

  reset(): void {
    this.unlocked.clear();
    try {
      localStorage.removeItem(STORY_STORAGE_KEY);
    } catch {
      // ignore
    }
  }
}
