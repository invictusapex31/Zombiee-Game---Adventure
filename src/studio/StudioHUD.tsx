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
  onChangeFog: (fogPct: number) => void;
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
  onChangeFog,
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
          className="mb-2.5 flex items-center gap-2 rounded-sm border border-[#e0be8e]/38 bg-[#12181f]/86 px-3.5 py-1.5 text-[12px] tracking-[0.02em] text-[#f5ebdf] shadow-[0_6px_24px_rgba(6,10,16,0.52)]"
        >
          <span className="border-b border-[#e8c694]/70 px-1 text-[10px] font-medium tracking-[0.12em] text-[#f4d4a2]">
            E
          </span>
          <span className="whitespace-nowrap">{state.interactPrompt}</span>
        </div>
      )}

      {/* Quiet hairline fold tab matching the game's serif & brass typography */}
      <button
        type="button"
        onClick={onToggleDock}
        aria-expanded={dockOpen}
        className="mb-0 flex cursor-pointer items-center gap-1.5 rounded-t-sm border border-b-0 border-[#d6b88e]/22 bg-[#12181f]/82 px-3.5 py-0.5 text-[10px] font-medium tracking-[0.16em] uppercase text-[#e4d4c2]/80 transition-colors hover:bg-[#1a222b]/92 hover:text-[#f8e4c4] focus-visible:outline-1 focus-visible:outline-offset-2 focus-visible:outline-[#e6c38f]"
      >
        {dockOpen ? (
          <>
            <ChevronDown className="h-3 w-3 opacity-80" aria-hidden="true" />
            <span className="whitespace-nowrap">Hide</span>
          </>
        ) : (
          <>
            <ChevronUp className="h-3 w-3 opacity-80" aria-hidden="true" />
            <span className="whitespace-nowrap">Tools</span>
          </>
        )}
      </button>

      {/* Handcrafted cedar-slate & hairline brass dock matching the game HUD */}
      <div
        className={`rounded-sm border border-[#d6b88e]/24 bg-[#12181f]/84 shadow-[0_14px_40px_rgba(6,10,16,0.55),inset_0_1px_0_rgba(242,216,178,0.08)] transition-all duration-200 ${
          dockOpen
            ? 'pointer-events-auto translate-y-0 opacity-100'
            : 'pointer-events-none translate-y-6 opacity-0'
        }`}
      >
        {state.mode === 'paint' ? (
          <div className="flex flex-col">
            {/* Upper strip: terrain brushes as quiet serif/clean tabs with brass underline active state */}
            <div
              className="flex items-center justify-center gap-1 overflow-x-auto border-b border-[#d6b88e]/14 px-3 pt-1.5 pb-0"
              role="toolbar"
              aria-label="Painting brushes"
            >
              {BRUSH_TOOLS.map((tool) => {
                const active = state.brush === tool.id;
                return (
                  <button
                    key={tool.id}
                    type="button"
                    onClick={() => onSelectBrush(tool.id)}
                    aria-pressed={active}
                    title={`${tool.label} (${tool.keyHint})`}
                    className={`relative flex shrink-0 cursor-pointer items-center gap-1.5 whitespace-nowrap px-3.5 py-2 text-[12px] tracking-[0.04em] transition-colors focus-visible:outline-1 focus-visible:outline-offset-[-2px] focus-visible:outline-[#e6c38f] ${
                      active
                        ? 'font-medium text-[#f8e0b6]'
                        : 'text-[#d9cbbd]/76 hover:text-[#f6ece0]'
                    }`}
                  >
                    <span className={active ? 'text-[#eac489]' : 'opacity-72'}>{tool.icon}</span>
                    <span>{tool.label}</span>
                    {active && (
                      <span
                        aria-hidden="true"
                        className="absolute right-2.5 bottom-0 left-2.5 h-[1.5px] bg-[#e8c38a]"
                      />
                    )}
                  </button>
                );
              })}
            </div>

            {/* Lower strip: balanced single-row precision sliders, utility links & brass Step in action */}
            <div className="flex flex-wrap items-center justify-between gap-x-4 gap-y-2 px-4 py-2">
              <div className="flex items-center gap-4">
                <label className="flex items-center gap-2 whitespace-nowrap text-[10px] tracking-[0.14em] uppercase text-[#cfc0b0]/78">
                  <span>Size</span>
                  <input
                    type="range"
                    min={MIN_BRUSH_RADIUS}
                    max={MAX_BRUSH_RADIUS}
                    step={1}
                    value={state.radius}
                    onChange={(e) => onChangeRadius(Number(e.target.value))}
                    className="sv-slider w-20"
                  />
                  <span className="w-7 text-right text-[11px] font-medium tracking-normal normal-case tabular-nums text-[#f2e4d3]">
                    {state.radius}m
                  </span>
                </label>

                <span className="h-3.5 w-px bg-[#d6b88e]/18" aria-hidden="true" />

                <label
                  className="flex items-center gap-2 whitespace-nowrap text-[10px] tracking-[0.14em] uppercase text-[#cfc0b0]/78"
                  title="Painting mode fog density (0–100%)"
                >
                  <span>Fog</span>
                  <input
                    type="range"
                    min={0}
                    max={100}
                    step={1}
                    value={state.paintFog}
                    onChange={(e) => onChangeFog(Number(e.target.value))}
                    className="sv-slider w-20"
                  />
                  <span className="w-8 text-right text-[11px] font-medium tracking-normal normal-case tabular-nums text-[#f2e4d3]">
                    {state.paintFog}%
                  </span>
                </label>
              </div>

              <div className="flex items-center gap-2">
                <button
                  type="button"
                  onClick={onUndo}
                  disabled={!state.canUndo}
                  title="Undo (Ctrl+Z)"
                  aria-label="Undo"
                  className="cursor-pointer p-1.5 text-[#d9cbbd]/80 transition-colors hover:text-[#f8e4c4] disabled:cursor-default disabled:opacity-28 focus-visible:outline-1 focus-visible:outline-[#e6c38f]"
                >
                  <Undo2 className="h-3.5 w-3.5" aria-hidden="true" />
                </button>
                <button
                  type="button"
                  onClick={onRedo}
                  disabled={!state.canRedo}
                  title="Redo (Ctrl+Y)"
                  aria-label="Redo"
                  className="cursor-pointer p-1.5 text-[#d9cbbd]/80 transition-colors hover:text-[#f8e4c4] disabled:cursor-default disabled:opacity-28 focus-visible:outline-1 focus-visible:outline-[#e6c38f]"
                >
                  <Redo2 className="h-3.5 w-3.5" aria-hidden="true" />
                </button>

                <span className="mx-1 h-3.5 w-px bg-[#d6b88e]/18" aria-hidden="true" />

                <button
                  type="button"
                  onClick={onResetEmpty}
                  title="Clear to empty valley"
                  className="cursor-pointer whitespace-nowrap px-1.5 py-1 text-[10px] tracking-[0.12em] uppercase text-[#cfc0b0]/76 transition-colors hover:text-[#f8e4c4] focus-visible:outline-1 focus-visible:outline-[#e6c38f]"
                >
                  Clear
                </button>
                <button
                  type="button"
                  onClick={onResetStarter}
                  title="Restore starter valley"
                  aria-label="Restore starter valley"
                  className="cursor-pointer p-1.5 text-[#cfc0b0]/76 transition-colors hover:text-[#f8e4c4] focus-visible:outline-1 focus-visible:outline-[#e6c38f]"
                >
                  <RotateCcw className="h-3.5 w-3.5" aria-hidden="true" />
                </button>

                <span className="mx-1 h-3.5 w-px bg-[#d6b88e]/18" aria-hidden="true" />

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
                  className="flex shrink-0 cursor-pointer items-center gap-1.5 whitespace-nowrap px-1.5 py-1 text-[10px] tracking-[0.12em] uppercase text-[#dfd2c3]/82 transition-colors hover:text-[#f8e4c4] focus-visible:outline-1 focus-visible:outline-[#e6c38f]"
                >
                  {state.environment === 'snow' ? (
                    <>
                      <Snowflake className="h-3 w-3 text-[#b8d4ec]" aria-hidden="true" />
                      <span>Snow</span>
                    </>
                  ) : (
                    <>
                      <Sun className="h-3 w-3 text-[#f0ca92]" aria-hidden="true" />
                      <span>Meadow</span>
                    </>
                  )}
                </button>

                <button
                  type="button"
                  onClick={onToggleJournal}
                  title="Field Journal (J)"
                  className="flex shrink-0 cursor-pointer items-center gap-1.5 whitespace-nowrap px-1.5 py-1 text-[10px] tracking-[0.12em] uppercase text-[#dfd2c3]/82 transition-colors hover:text-[#f8e4c4] focus-visible:outline-1 focus-visible:outline-[#e6c38f]"
                >
                  <BookOpen className="h-3 w-3 opacity-82" aria-hidden="true" />
                  <span>
                    Journal{' '}
                    <span className="tabular-nums text-[#ecc995]">
                      {state.unlockedChapterIds.length}/{STORY_CHAPTERS.length}
                    </span>
                  </span>
                </button>

                <button
                  type="button"
                  onClick={onTogglePainterly}
                  aria-pressed={state.painterly}
                  title="Toggle painterly filter"
                  className={`cursor-pointer whitespace-nowrap px-1.5 py-1 text-[10px] tracking-[0.12em] uppercase transition-colors focus-visible:outline-1 focus-visible:outline-[#e6c38f] ${
                    state.painterly
                      ? 'text-[#f6dab0] underline decoration-[#e5c08a]/75 underline-offset-4'
                      : 'text-[#cfc0b0]/58 hover:text-[#f2e4d3]'
                  }`}
                >
                  Painterly
                </button>

                <button
                  type="button"
                  onClick={onToggleMute}
                  aria-label={state.muted ? 'Unmute sound' : 'Mute sound'}
                  title={state.muted ? 'Unmute (M)' : 'Mute (M)'}
                  className="cursor-pointer p-1.5 text-[#d9cbbd]/78 transition-colors hover:text-[#f8e4c4] focus-visible:outline-1 focus-visible:outline-[#e6c38f]"
                >
                  {state.muted ? (
                    <VolumeX className="h-3.5 w-3.5" aria-hidden="true" />
                  ) : (
                    <Volume2 className="h-3.5 w-3.5" aria-hidden="true" />
                  )}
                </button>

                <span className="mx-1 h-3.5 w-px bg-[#d6b88e]/18" aria-hidden="true" />

                <button
                  type="button"
                  onClick={onToggleMode}
                  className="flex shrink-0 cursor-pointer items-center gap-1.5 whitespace-nowrap rounded-sm border border-[#e6c18b]/55 bg-[#2a2219]/90 px-4 py-1 text-[15px] leading-tight font-medium tracking-[0.03em] text-[#f9e1b8] transition-colors hover:border-[#f0cf9c]/85 hover:bg-[#3a2e20] focus-visible:outline-1 focus-visible:outline-offset-2 focus-visible:outline-[#f2d09c]"
                  style={{ fontFamily: "'Cormorant Garamond', Georgia, serif" }}
                >
                  <Footprints className="h-3.5 w-3.5 text-[#e9c48a]" aria-hidden="true" />
                  <span>Step in</span>
                </button>
              </div>
            </div>
          </div>
        ) : (
          /* Explore mode single quiet bar matching the unboxed HUD typography */
          <div className="flex flex-wrap items-center justify-center gap-3 px-4 py-2">
            <div className="flex items-center gap-2.5 whitespace-nowrap text-[11px] tracking-[0.04em] text-[#e3d7c8]/84">
              <span>WASD walk</span>
              <span aria-hidden="true">·</span>
              <span>Shift run</span>
              <span aria-hidden="true">·</span>
              <span>Space jump</span>
              <span aria-hidden="true">·</span>
              <span>F {state.flying ? 'land' : 'fly'}</span>
              <span aria-hidden="true">·</span>
              <span>C sink</span>
              <span aria-hidden="true">·</span>
              <span>E use</span>
              <span aria-hidden="true">·</span>
              <span>Drag / click look</span>
            </div>

            <span className="h-3.5 w-px bg-[#d6b88e]/18" aria-hidden="true" />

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
              className="flex shrink-0 cursor-pointer items-center gap-1.5 whitespace-nowrap px-1.5 py-1 text-[10px] tracking-[0.12em] uppercase text-[#dfd2c3]/82 transition-colors hover:text-[#f8e4c4] focus-visible:outline-1 focus-visible:outline-[#e6c38f]"
            >
              {state.environment === 'snow' ? (
                <>
                  <Snowflake className="h-3 w-3 text-[#b8d4ec]" aria-hidden="true" />
                  <span>Snow</span>
                </>
              ) : (
                <>
                  <Sun className="h-3 w-3 text-[#f0ca92]" aria-hidden="true" />
                  <span>Meadow</span>
                </>
              )}
            </button>

            <button
              type="button"
              onClick={onToggleJournal}
              title="Field Journal (J)"
              className="flex shrink-0 cursor-pointer items-center gap-1.5 whitespace-nowrap px-1.5 py-1 text-[10px] tracking-[0.12em] uppercase text-[#dfd2c3]/82 transition-colors hover:text-[#f8e4c4] focus-visible:outline-1 focus-visible:outline-[#e6c38f]"
            >
              <BookOpen className="h-3 w-3 opacity-82" aria-hidden="true" />
              <span>
                Journal{' '}
                <span className="tabular-nums text-[#ecc995]">
                  {state.unlockedChapterIds.length}/{STORY_CHAPTERS.length}
                </span>
              </span>
            </button>

            <button
              type="button"
              onClick={onTogglePainterly}
              aria-pressed={state.painterly}
              title="Toggle painterly filter"
              className={`cursor-pointer whitespace-nowrap px-1.5 py-1 text-[10px] tracking-[0.12em] uppercase transition-colors focus-visible:outline-1 focus-visible:outline-[#e6c38f] ${
                state.painterly
                  ? 'text-[#f6dab0] underline decoration-[#e5c08a]/75 underline-offset-4'
                  : 'text-[#cfc0b0]/58 hover:text-[#f2e4d3]'
              }`}
            >
              Painterly
            </button>

            <button
              type="button"
              onClick={onToggleMute}
              aria-label={state.muted ? 'Unmute sound' : 'Mute sound'}
              title={state.muted ? 'Unmute (M)' : 'Mute (M)'}
              className="cursor-pointer p-1.5 text-[#d9cbbd]/78 transition-colors hover:text-[#f8e4c4] focus-visible:outline-1 focus-visible:outline-[#e6c38f]"
            >
              {state.muted ? (
                <VolumeX className="h-3.5 w-3.5" aria-hidden="true" />
              ) : (
                <Volume2 className="h-3.5 w-3.5" aria-hidden="true" />
              )}
            </button>

            <span className="h-3.5 w-px bg-[#d6b88e]/18" aria-hidden="true" />

            <button
              type="button"
              onClick={onToggleMode}
              className="flex shrink-0 cursor-pointer items-center gap-1.5 whitespace-nowrap rounded-sm border border-[#e6c18b]/55 bg-[#2a2219]/90 px-4 py-1 text-[15px] leading-tight font-medium tracking-[0.03em] text-[#f9e1b8] transition-colors hover:border-[#f0cf9c]/85 hover:bg-[#3a2e20] focus-visible:outline-1 focus-visible:outline-offset-2 focus-visible:outline-[#f2d09c]"
              style={{ fontFamily: "'Cormorant Garamond', Georgia, serif" }}
            >
              <Paintbrush className="h-3.5 w-3.5 text-[#e9c48a]" aria-hidden="true" />
              <span>Paint</span>
            </button>
          </div>
        )}
      </div>
    </div>
  );
}
