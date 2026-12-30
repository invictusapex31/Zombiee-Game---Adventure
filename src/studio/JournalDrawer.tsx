import { X } from 'lucide-react';
import { STORY_CHAPTERS, StoryChapterId } from '../story/valleyStory';

interface JournalDrawerProps {
  open: boolean;
  unlockedIds: StoryChapterId[];
  onClose: () => void;
}

export function JournalDrawer({ open, unlockedIds, onClose }: JournalDrawerProps) {
  if (!open) return null;
  const unlockedSet = new Set(unlockedIds);

  return (
    <div
      className="fixed inset-0 z-30 flex items-center justify-center bg-[#0f1826]/65 px-4 py-6"
      role="dialog"
      aria-modal="true"
      aria-labelledby="journal-heading"
      onClick={onClose}
    >
      <div
        className="relative flex max-h-[82vh] w-full max-w-xl flex-col rounded-lg border border-[#e7d4bf]/22 bg-[#162232]/96 text-[#f2e8de] shadow-[0_24px_64px_rgba(6,12,20,0.62)]"
        onClick={(e) => e.stopPropagation()}
      >
        <div className="flex items-baseline justify-between border-b border-white/10 px-7 pt-6 pb-4">
          <div>
            <h2
              id="journal-heading"
              className="text-[2rem] leading-none font-medium text-[#fbf1e6]"
              style={{ fontFamily: "'Cormorant Garamond', Georgia, serif" }}
            >
              Field Journal
            </h2>
            <p className="mt-1.5 text-[12px] tracking-[0.02em] text-[#cbbdb0]/82">
              {unlockedIds.length} of {STORY_CHAPTERS.length} moments kept
            </p>
          </div>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close journal"
            className="cursor-pointer rounded-md p-1.5 text-[#ded2c6]/80 transition-colors hover:bg-white/10 hover:text-white focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#f4c58c]"
          >
            <X className="h-4 w-4" aria-hidden="true" />
          </button>
        </div>

        <div className="overflow-y-auto px-7 py-5">
          <ol className="divide-y divide-white/8">
            {STORY_CHAPTERS.map((chapter) => {
              const found = unlockedSet.has(chapter.id);
              return (
                <li key={chapter.id} className="py-4 first:pt-1 last:pb-1">
                  <div className="flex items-baseline gap-3">
                    <span
                      className={`text-[12px] tabular-nums tracking-[0.08em] ${
                        found ? 'text-[#f2c48d]' : 'text-[#9aa7b8]/55'
                      }`}
                    >
                      {chapter.number}
                    </span>
                    <div className="min-w-0 flex-1">
                      <h3
                        className={`text-[1.28rem] leading-snug font-medium ${
                          found ? 'text-[#faf0e6]' : 'text-[#b7c0cb]/65'
                        }`}
                        style={{ fontFamily: "'Cormorant Garamond', Georgia, serif" }}
                      >
                        {found ? chapter.title : 'Unwritten page'}
                      </h3>
                      {found ? (
                        <p className="mt-1 text-[13px] leading-relaxed text-[#ddd1c6]/88">
                          {chapter.entry}
                        </p>
                      ) : (
                        <p className="mt-0.5 text-[12px] italic text-[#9faab8]/70">
                          {chapter.hint}
                        </p>
                      )}
                    </div>
                  </div>
                </li>
              );
            })}
          </ol>
        </div>

        <div className="flex items-center justify-between border-t border-white/10 px-7 py-3.5 text-[11px] text-[#cbbdb0]/72">
          <span>Notes stay in this browser</span>
          <span>Press J to close</span>
        </div>
      </div>
    </div>
  );
}
