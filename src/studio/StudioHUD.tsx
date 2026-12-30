import {
  BookOpen,
  ChevronDown,
  ChevronUp,
  Eraser,
  Flower2,
  Footprints,
  Home,
  Mountain,
  Paintbrush,
  Redo2,
  RotateCcw,
  Snowflake,
  Sparkles,
  Sun,
  Trees,
  Undo2,
  Volume2,
  VolumeX,
  Waves,
} from 'lucide-react';
import type { ReactNode } from 'react';
import { EnvironmentId } from '../core/palette';
import { STORY_CHAPTERS } from '../story/valleyStory';
import { MAX_BRUSH_RADIUS, MIN_BRUSH_RADIUS } from '../world/constants';
import { BrushId } from '../world/types';
import { StudioSnapshot } from './studioController';

interface StudioHUDProps {
  state: StudioSnapshot;
  dockOpen: boolean;
  onToggleDock: () => void;
  onSelectBrush: (b: BrushId) => void;
  onChangeRadius: (r: number) => void;
  onUndo: () => void;
  onRedo: () => void;
  onToggleMode: () => void;
  onToggleMute: () => void;
  onTogglePainterly: () => void;
  onToggleJournal: () => void;
  onSelectEnvironment: (env: EnvironmentId) => void;
  onResetEmpty: () => void;
  onResetStarter: () => void;
}

const BRUSH_TOOLS: Array<{ id: BrushId; keyHint: string; label: string; icon: ReactNode }> = [
  { id: 'hills', keyHint: '1', label: 'Hills', icon: <Mountain className="h-3.5 w-3.5" aria-hidden="true" /> },
  { id: 'water', keyHint: '2', label: 'Water', icon: <Waves className="h-3.5 w-3.5" aria-hidden="true" /> },
  { id: 'forest', keyHint: '3', label: 'Forest', icon: <Trees className="h-3.5 w-3.5" aria-hidden="true" /> },
  { id: 'meadow', keyHint: '4', label: 'Meadow', icon: <Flower2 className="h-3.5 w-3.5" aria-hidden="true" /> },
  { id: 'rocks', keyHint: '5', label: 'Rocks', icon: <Sparkles className="h-3.5 w-3.5" aria-hidden="true" /> },
  { id: 'cabin', keyHint: '6', label: 'Cabin', icon: <Home className="h-3.5 w-3.5" aria-hidden="true" /> },
  { id: 'erase', keyHint: 'E', label: 'Erase', icon: <Eraser className="h-3.5 w-3.5" aria-hidden="true" /> },
];

export function StudioHUD({
  state,
  dockOpen,
  onToggleDock,
  onSelectBrush,
  onChangeRadius,
  onUndo,
  onRedo,
  onToggleMode,
  onToggleMute,
  onTogglePainterly,
  onToggleJournal,
  onSelectEnvironment,
  onResetEmpty,
  onResetStarter,
}: StudioHUDProps) {
  return (
    <div className="fixed bottom-4 left-1/2 z-20 flex -translate-x-1/2 flex-col items-center max-w-[96vw]">
      {state.mode === 'explore' && state.interactPrompt && (
        <div
          role="status"
          aria-live="polite"
          className="mb-2 flex items-center gap-2 rounded-md border border-[#f5c086]/45 bg-[#131f2f]/88 px-3 py-1.5 text-[12px] font-medium text-[#f7ece2] shadow-[0_6px_20px_rgba(8,14,24,0.45)]"
        >
          <kbd className="rounded bg-[#f4c58c] px-1.5 py-0.5 text-[10px] font-bold text-[#1a2636]">E</kbd>
          <span className="whitespace-nowrap">{state.interactPrompt}</span>
        </div>
      )}
      <button
        type="button"
        onClick={onToggleDock}
        aria-expanded={dockOpen}
        className="mb-1 flex items-center gap-1.5 rounded-t-md border border-b-0 border-white/15 bg-[#142030]/82 px-3 py-0.5 text-[11px] font-medium tracking-[0.02em] text-[#eadfd7]/90 transition-colors hover:bg-[#1e3047]/92 hover:text-white focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#f5c086]"
      >
        {dockOpen ? (
          <>
            <ChevronDown className="h-3 w-3" aria-hidden="true" />
            <span className="whitespace-nowrap">Hide</span>
          </>
        ) : (
          <>
            <ChevronUp className="h-3 w-3" aria-hidden="true" />
            <span className="whitespace-nowrap">Controls</span>
          </>
        )}
      </button>

      <div
        className={`flex flex-wrap items-center justify-center gap-1.5 rounded-lg border border-white/15 bg-[#131f2f]/86 px-2.5 py-2 shadow-[0_10px_32px_rgba(8,14,24,0.42)] transition-all duration-200 ${
          dockOpen
            ? 'pointer-events-auto translate-y-0 opacity-100'
            : 'pointer-events-none translate-y-6 opacity-0'
        }`}
      >
        {state.mode === 'paint' ? (
          <>
            {/* Brush palette */}
            <div className="flex items-center gap-1" role="toolbar" aria-label="Painting brushes">
              {BRUSH_TOOLS.map((tool) => {
                const active = state.brush === tool.id;
                return (
                  <button
                    key={tool.id}
                    type="button"
                    onClick={() => onSelectBrush(tool.id)}
                    aria-pressed={active}
                    title={`${tool.label} (${tool.keyHint})`}
                    className={`flex shrink-0 items-center gap-1.5 whitespace-nowrap rounded-md px-2.5 py-1.5 text-[12px] font-medium transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#f5c086] ${
                      active
                        ? 'bg-[#f4d7b7] text-[#1c2838]'
                        : 'text-[#e8ddd5]/88 hover:bg-white/10 hover:text-white'
                    }`}
                  >
                    {tool.icon}
                    <span>{tool.label}</span>
                  </button>
                );
              })}
            </div>

            <div className="mx-1 h-5 w-px bg-white/15" aria-hidden="true" />

            {/* Brush radius slider */}
            <label className="flex items-center gap-2 px-1 text-[11px] text-[#ded3ca]/85 whitespace-nowrap">
              <span>Size</span>
              <input
                type="range"
                min={MIN_BRUSH_RADIUS}
                max={MAX_BRUSH_RADIUS}
                step={1}
                value={state.radius}
                onChange={(e) => onChangeRadius(Number(e.target.value))}
                className="h-1.5 w-20 cursor-pointer accent-[#f4c58c]"
              />
              <span className="w-6 text-right tabular-nums text-[#f7ece2]">{state.radius}m</span>
            </label>

            <div className="mx-1 h-5 w-px bg-white/15" aria-hidden="true" />

            {/* Undo / Redo */}
            <div className="flex items-center gap-0.5">
              <button
                type="button"
                onClick={onUndo}
                disabled={!state.canUndo}
                title="Undo (Ctrl+Z)"
                aria-label="Undo"
                className="rounded-md p-1.5 text-[#e8ddd5]/85 transition-colors hover:bg-white/10 hover:text-white disabled:opacity-30 disabled:hover:bg-transparent focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#f5c086]"
              >
                <Undo2 className="h-3.5 w-3.5" aria-hidden="true" />
              </button>
              <button
                type="button"
                onClick={onRedo}
                disabled={!state.canRedo}
                title="Redo (Ctrl+Y)"
                aria-label="Redo"
                className="rounded-md p-1.5 text-[#e8ddd5]/85 transition-colors hover:bg-white/10 hover:text-white disabled:opacity-30 disabled:hover:bg-transparent focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#f5c086]"
              >
                <Redo2 className="h-3.5 w-3.5" aria-hidden="true" />
              </button>
            </div>

            <div className="mx-1 h-5 w-px bg-white/15" aria-hidden="true" />

            {/* Valley Reset */}
            <button
              type="button"
              onClick={onResetEmpty}
              title="Clear to empty valley"
              className="whitespace-nowrap rounded-md px-2 py-1.5 text-[11px] font-medium text-[#d8cec6]/80 transition-colors hover:bg-white/10 hover:text-white focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#f5c086]"
            >
              Empty
            </button>
            <button
              type="button"
              onClick={onResetStarter}
              title="Restore starter valley"
              aria-label="Restore starter valley"
              className="rounded-md p-1.5 text-[#d8cec6]/80 transition-colors hover:bg-white/10 hover:text-white focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#f5c086]"
            >
              <RotateCcw className="h-3.5 w-3.5" aria-hidden="true" />
            </button>
          </>
        ) : (
          <div className="flex items-center gap-3 px-2 py-1 text-[12px] text-[#e7ddd5]/90 whitespace-nowrap">
            <span>WASD walk</span>
            <span aria-hidden="true">·</span>
            <span>Shift run</span>
            <span aria-hidden="true">·</span>
            <span>Space jump / fly</span>
            <span aria-hidden="true">·</span>
            <span>F {state.flying ? 'land' : 'fly'}</span>
            <span aria-hidden="true">·</span>
            <span>C sink</span>
            <span aria-hidden="true">·</span>
            <span>E use</span>
            <span aria-hidden="true">·</span>
            <span>Drag or click to look</span>
          </div>
        )}

        <div className="mx-1 h-5 w-px bg-white/15" aria-hidden="true" />

        {/* Step in / Paint mode toggle */}
        <button
          type="button"
          onClick={onToggleMode}
          className="flex shrink-0 items-center gap-1.5 whitespace-nowrap rounded-md bg-[#f4c58c] px-3 py-1.5 text-[12px] font-semibold text-[#1a2636] transition-colors hover:bg-[#ffd6a3] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-white"
        >
          {state.mode === 'paint' ? (
            <>
              <Footprints className="h-3.5 w-3.5" aria-hidden="true" />
              <span>Step in</span>
            </>
          ) : (
            <>
              <Paintbrush className="h-3.5 w-3.5" aria-hidden="true" />
              <span>Paint</span>
            </>
          )}
        </button>

        {/* Environment switcher: Snow Valley / Misty Meadow */}
        <button
          type="button"
          onClick={() =>
            onSelectEnvironment(state.environment === 'snow' ? 'meadow' : 'snow')
          }
          title={
            state.environment === 'snow'
              ? 'Switch to Misty Meadow'
              : 'Switch to Snow Valley'
          }
          className="flex shrink-0 items-center gap-1.5 whitespace-nowrap rounded-md px-2.5 py-1.5 text-[11px] font-medium text-[#e8ddd5]/88 transition-colors hover:bg-white/10 hover:text-white focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#f5c086]"
        >
          {state.environment === 'snow' ? (
            <>
              <Snowflake className="h-3.5 w-3.5 text-[#b9d9f0]" aria-hidden="true" />
              <span>Snow</span>
            </>
          ) : (
            <>
              <Sun className="h-3.5 w-3.5 text-[#f7ce93]" aria-hidden="true" />
              <span>Meadow</span>
            </>
          )}
        </button>

        {/* Field Journal, Painterly & Sound controls */}
        <button
          type="button"
          onClick={onToggleJournal}
          title="Field Journal (J)"
          className="flex shrink-0 items-center gap-1.5 whitespace-nowrap rounded-md px-2.5 py-1.5 text-[11px] font-medium text-[#e8ddd5]/88 transition-colors hover:bg-white/10 hover:text-white focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#f5c086]"
        >
          <BookOpen className="h-3.5 w-3.5" aria-hidden="true" />
          <span>
            Journal{' '}
            <span className="tabular-nums text-[#f2caa0]/90">
              {state.unlockedChapterIds.length}/{STORY_CHAPTERS.length}
            </span>
          </span>
        </button>

        <button
          type="button"
          onClick={onTogglePainterly}
          aria-pressed={state.painterly}
          title="Toggle painterly filter"
          className={`whitespace-nowrap rounded-md px-2.5 py-1.5 text-[11px] font-medium transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#f5c086] ${
            state.painterly
              ? 'bg-[#314c69] text-[#fff1e2]'
              : 'text-[#d8cec6]/75 hover:bg-white/10 hover:text-white'
          }`}
        >
          Painterly
        </button>

        <button
          type="button"
          onClick={onToggleMute}
          aria-label={state.muted ? 'Unmute sound' : 'Mute sound'}
          title={state.muted ? 'Unmute (M)' : 'Mute (M)'}
          className="rounded-md p-1.5 text-[#e8ddd5]/85 transition-colors hover:bg-white/10 hover:text-white focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#f5c086]"
        >
          {state.muted ? (
            <VolumeX className="h-3.5 w-3.5" aria-hidden="true" />
          ) : (
            <Volume2 className="h-3.5 w-3.5" aria-hidden="true" />
          )}
        </button>
      </div>
    </div>
  );
}
