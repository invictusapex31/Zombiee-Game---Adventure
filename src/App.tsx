import { useEffect, useRef, useState } from 'react';
import { CombatHUD } from './combat/CombatHUD';
import { GUN_CONFIG, PLAYER_COMBAT_CONFIG, getDangerStage } from './combat/combatConfig';
import { SNOW_VALLEY_EVENING, VALLEY_PALETTES } from './core/palette';
import { JournalDrawer } from './studio/JournalDrawer';
import { StudioHUD } from './studio/StudioHUD';
import { TitleOverlay } from './studio/TitleOverlay';
import { StudioController, StudioSnapshot, mountStudio } from './studio/studioController';
import { DEFAULT_BRUSH_RADIUS } from './world/constants';

const INITIAL_STATE: StudioSnapshot = {
  mode: 'paint',
  brush: 'hills',
  radius: DEFAULT_BRUSH_RADIUS,
  paintFog: 35,
  canUndo: false,
  canRedo: false,
  muted: false,
  volume: 0.65,
  painterly: true,
  flying: false,
  seated: false,
  savedLabel: 'Saved',
  interactPrompt: null,
  timeLabel: SNOW_VALLEY_EVENING.timeLabel,
  environment: 'snow',
  hasSavedValley: false,
  unlockedChapterIds: [],
  recentChapter: null,
  sleepOverlay: { active: false, eyelid: 0, label: '' },
  combat: {
    equipped: true,
    weaponId: GUN_CONFIG.id,
    weaponName: GUN_CONFIG.name,
    unlockedWeaponIds: ['rifle', 'shotgun', 'carbine'],
    aiming: false,
    reloading: false,
    ammoInMag: GUN_CONFIG.magazineSize,
    magSize: GUN_CONFIG.magazineSize,
    reserveAmmo: GUN_CONFIG.startingReserve,
    health: PLAYER_COMBAT_CONFIG.maxHealth,
    maxHealth: PLAYER_COMBAT_CONFIG.maxHealth,
    stamina: 100,
    maxStamina: 100,
    medkits: 1,
    maxMedkits: 3,
    lanternOn: false,
    weatherLabel: 'Clear',
    hitFlash: 0,
    hitMarker: 0,
    aliveZombies: 0,
    kills: 0,
    stageLabel: getDangerStage(0).label,
    bossName: null,
    bossHealth: 0,
    bossMaxHealth: 0,
    respawning: false,
    inSafeShelter: false,
  },
};

export default function App() {
  const mountRef = useRef<HTMLDivElement | null>(null);
  const controllerRef = useRef<StudioController | null>(null);
  const [snapshot, setSnapshot] = useState<StudioSnapshot>(INITIAL_STATE);
  const [hasEntered, setHasEntered] = useState(false);
  const [journalOpen, setJournalOpen] = useState(false);
  const [dockOpen, setDockOpen] = useState(true);
  const [contextLost, setContextLost] = useState(false);

  useEffect(() => {
    const el = mountRef.current;
    if (!el) return;
    const ctrl = mountStudio(el, setSnapshot, () => setContextLost(true));
    ctrl.setInputPaused(true);
    controllerRef.current = ctrl;
    return () => {
      ctrl.dispose();
      controllerRef.current = null;
    };
  }, []);

  useEffect(() => {
    controllerRef.current?.setInputPaused(!hasEntered || journalOpen);
  }, [hasEntered, journalOpen]);

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (!hasEntered) return;
      if (e.key === 'h' || e.key === 'H') setDockOpen((v) => !v);
      else if (e.key === 'j' || e.key === 'J') setJournalOpen((v) => !v);
      else if (e.key === 'Escape' && journalOpen) setJournalOpen(false);
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [hasEntered, journalOpen]);

  const activePalette = VALLEY_PALETTES[snapshot.environment];

  return (
    <div className="relative h-screen w-screen overflow-hidden select-none bg-[#2c4663]">
      {/* Isolated WebGL canvas host */}
      <div ref={mountRef} className="h-full w-full" />

      {/* Opening calm storybook title screen over the live 3D valley */}
      {!hasEntered && (
        <TitleOverlay
          environment={snapshot.environment}
          hasSavedValley={snapshot.hasSavedValley}
          onSelectEnvironment={(env) => controllerRef.current?.setEnvironment(env)}
          onEnterPaint={() => {
            setHasEntered(true);
            controllerRef.current?.enterFromTitle('paint');
          }}
          onEnterExplore={() => {
            setHasEntered(true);
            controllerRef.current?.enterFromTitle('explore');
          }}
        />
      )}

      {/* Quiet top-left serif title + unboxed state metadata */}
      {hasEntered && (
        <div
          className="pointer-events-none fixed inset-x-0 top-0 z-10 flex items-start justify-between px-7 pt-6 pb-14"
          style={{
            background:
              snapshot.mode === 'explore'
                ? 'linear-gradient(180deg, rgba(22, 34, 52, 0.42) 0%, rgba(22, 34, 52, 0) 100%)'
                : 'none',
          }}
        >
          <div>
            <h1
              className="text-[2.05rem] leading-none font-medium tracking-[0.01em] text-[#f9efe7]"
              style={{
                fontFamily: "'Cormorant Garamond', Georgia, serif",
                textShadow:
                  snapshot.mode === 'paint'
                    ? '0 2px 10px rgba(10, 18, 28, 0.58)'
                    : 'none',
              }}
            >
              {activePalette.name}
            </h1>
            <div
              className="mt-1.5 flex items-center gap-2 text-[12px] tracking-[0.02em] text-[#e4d9d1]/88"
              style={{
                textShadow:
                  snapshot.mode === 'paint'
                    ? '0 1px 6px rgba(10, 18, 28, 0.65)'
                    : 'none',
              }}
            >
              <span>{snapshot.timeLabel}</span>
              <span aria-hidden="true">·</span>
              <span>
                {snapshot.mode === 'paint'
                  ? 'Painting'
                  : snapshot.seated
                    ? 'Seated'
                    : snapshot.flying
                      ? 'Flying'
                      : 'Walking'}
              </span>
              <span aria-hidden="true">·</span>
              <span>{snapshot.savedLabel}</span>
            </div>
          </div>
        </div>
      )}

      {/* Subtle paint control hints (top-right, unboxed quiet typography) */}
      {hasEntered && snapshot.mode === 'paint' && dockOpen && (
        <div
          className="pointer-events-none fixed top-6 right-7 z-10 hidden items-center gap-2 text-[11px] text-[#ebe0d6]/88 md:flex"
          style={{ textShadow: '0 1px 6px rgba(10, 18, 28, 0.65)' }}
        >
          <span>Left-drag paint</span>
          <span aria-hidden="true">·</span>
          <span>Right-drag turn</span>
          <span aria-hidden="true">·</span>
          <span>Wheel zoom</span>
          <span aria-hidden="true">·</span>
          <span>WASD slide</span>
          <span aria-hidden="true">·</span>
          <span>Space step in</span>
        </div>
      )}

      {/* Subtle storybook journal discovery note */}
      {hasEntered && snapshot.recentChapter && !journalOpen && (
        <div
          role="status"
          aria-live="polite"
          className="pointer-events-none fixed top-20 left-1/2 z-20 w-[min(92vw,28rem)] -translate-x-1/2 text-center"
        >
          <p className="text-[11px] tracking-[0.18em] uppercase text-[#f2c998]/90">
            Journal · {snapshot.recentChapter.number}
          </p>
          <h2
            className="mt-0.5 text-[1.65rem] leading-tight font-medium text-[#fbf3ea]"
            style={{
              fontFamily: "'Cormorant Garamond', Georgia, serif",
              textShadow: '0 3px 18px rgba(8, 14, 24, 0.72)',
            }}
          >
            {snapshot.recentChapter.title}
          </h2>
          <p
            className="mt-1 text-[13px] leading-snug italic text-[#ede1d5]/88"
            style={{ textShadow: '0 2px 12px rgba(8, 14, 24, 0.75)' }}
          >
            {snapshot.recentChapter.entry}
          </p>
        </div>
      )}

      {/* Collapsible bottom Studio toolbar */}
      {hasEntered && (
        <StudioHUD
          state={snapshot}
          dockOpen={dockOpen}
          onToggleDock={() => setDockOpen((v) => !v)}
          onSelectBrush={(b) => controllerRef.current?.setBrush(b)}
          onChangeRadius={(r) => controllerRef.current?.setRadius(r)}
          onChangeFog={(fogPct) => controllerRef.current?.setPaintFog(fogPct)}
          onUndo={() => controllerRef.current?.undo()}
          onRedo={() => controllerRef.current?.redo()}
          onToggleMode={() => controllerRef.current?.toggleMode(false)}
          onToggleMute={() => controllerRef.current?.toggleMute()}
          onTogglePainterly={() => controllerRef.current?.setPainterly(!snapshot.painterly)}
          onToggleJournal={() => setJournalOpen((v) => !v)}
          onSelectEnvironment={(env) => controllerRef.current?.setEnvironment(env)}
          onResetEmpty={() => controllerRef.current?.resetValley(false)}
          onResetStarter={() => controllerRef.current?.resetValley(true)}
        />
      )}

      <CombatHUD
        active={
          hasEntered &&
          snapshot.mode === 'explore' &&
          !journalOpen &&
          !snapshot.seated &&
          !snapshot.sleepOverlay.active
        }
        combat={snapshot.combat}
      />

      {snapshot.sleepOverlay.active && (
        <div className="pointer-events-none fixed inset-0 z-30 overflow-hidden">
          <div
            className="absolute inset-x-0 top-0 bg-[#0d141e] transition-opacity duration-100"
            style={{
              height: `${Math.min(54, snapshot.sleepOverlay.eyelid * 56)}%`,
              borderBottomLeftRadius: '48% 36px',
              borderBottomRightRadius: '48% 36px',
              boxShadow: '0 24px 64px rgba(13, 20, 30, 0.92)',
              opacity: Math.min(1, snapshot.sleepOverlay.eyelid * 1.4),
            }}
          />
          <div
            className="absolute inset-x-0 bottom-0 bg-[#0d141e] transition-opacity duration-100"
            style={{
              height: `${Math.min(54, snapshot.sleepOverlay.eyelid * 56)}%`,
              borderTopLeftRadius: '48% 36px',
              borderTopRightRadius: '48% 36px',
              boxShadow: '0 -24px 64px rgba(13, 20, 30, 0.92)',
              opacity: Math.min(1, snapshot.sleepOverlay.eyelid * 1.4),
            }}
          />
          {snapshot.sleepOverlay.eyelid > 0.45 && snapshot.sleepOverlay.label && (
            <div className="absolute inset-0 flex items-center justify-center">
              <p
                className="text-[1.85rem] font-medium tracking-[0.04em] text-[#f4e4d0]/88"
                style={{ fontFamily: "'Cormorant Garamond', Georgia, serif" }}
              >
                {snapshot.sleepOverlay.label}
              </p>
            </div>
          )}
        </div>
      )}

      <JournalDrawer
        open={journalOpen}
        unlockedIds={snapshot.unlockedChapterIds}
        onClose={() => setJournalOpen(false)}
      />

      {contextLost && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-[#182638]/95 px-6 text-center">
          <div className="max-w-sm">
            <h2
              className="text-2xl text-[#f7ece2]"
              style={{ fontFamily: "'Cormorant Garamond', Georgia, serif" }}
            >
              Graphics context paused
            </h2>
            <p className="mt-2 text-sm text-[#cbd5e1]">
              Reload the page to restore {activePalette.name}.
            </p>
          </div>
        </div>
      )}
    </div>
  );
}
