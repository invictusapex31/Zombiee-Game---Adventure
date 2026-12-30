import { WEAPONS, WeaponId } from './combatConfig';

export interface CombatHudState {
  equipped: boolean;
  weaponId: WeaponId;
  weaponName: string;
  unlockedWeaponIds: WeaponId[];
  aiming: boolean;
  reloading: boolean;
  ammoInMag: number;
  magSize: number;
  reserveAmmo: number;
  health: number;
  maxHealth: number;
  stamina: number;
  maxStamina: number;
  medkits: number;
  maxMedkits: number;
  lanternOn: boolean;
  weatherLabel: string;
  hitFlash: number; // 0..1 player hurt vignette
  hitMarker: number; // 0..1 reticle confirmation on zombie hit
  aliveZombies: number;
  kills: number;
  stageLabel: string;
  bossName: string | null;
  bossHealth: number;
  bossMaxHealth: number;
  respawning: boolean;
  inSafeShelter: boolean;
}

interface CombatHUDProps {
  active: boolean; // explore mode & entered & not seated
  combat: CombatHudState;
}

export function CombatHUD({ active, combat }: CombatHUDProps) {
  if (!active) return null;

  const hpPct = Math.max(0, Math.min(100, (combat.health / Math.max(1, combat.maxHealth)) * 100));
  const stamPct = Math.max(0, Math.min(100, (combat.stamina / Math.max(1, combat.maxStamina)) * 100));
  const bossPct =
    combat.bossName && combat.bossMaxHealth > 0
      ? Math.max(0, Math.min(100, (combat.bossHealth / combat.bossMaxHealth) * 100))
      : 0;
  const lowHp = hpPct <= 30;
  const baseSpread = combat.weaponId === 'shotgun' ? 14 : combat.weaponId === 'carbine' ? 11 : 9;
  const spreadPx = combat.aiming ? Math.max(4, baseSpread - 5) : baseSpread;

  return (
    <div className="pointer-events-none fixed inset-0 z-10 overflow-hidden">
      {/* Subtle crimson damage pulse vignette */}
      {(combat.hitFlash > 0.01 || lowHp) && (
        <div
          className="absolute inset-0 transition-opacity duration-100"
          style={{
            opacity: Math.max(combat.hitFlash * 0.65, lowHp ? 0.2 : 0),
            background:
              'radial-gradient(circle at center, rgba(120,24,20,0) 46%, rgba(140,26,22,0.72) 100%)',
          }}
        />
      )}

      {/* Minimal crosshair reticle when weapon is equipped */}
      {combat.equipped && !combat.respawning && (
        <div className="absolute top-1/2 left-1/2 -translate-x-1/2 -translate-y-1/2">
          <div className="relative h-8 w-8">
            <span
              className="absolute top-1/2 left-1/2 h-1 w-1 -translate-x-1/2 -translate-y-1/2 rounded-full bg-[#ffe8c2]/90"
              style={{ boxShadow: '0 0 6px rgba(10,16,24,0.85)' }}
            />
            <span
              className="absolute top-1/2 left-1/2 h-px w-2 -translate-y-1/2 bg-[#f5e3c8]/80 transition-all duration-100"
              style={{ transform: `translate(${spreadPx}px, -50%)` }}
            />
            <span
              className="absolute top-1/2 right-1/2 h-px w-2 -translate-y-1/2 bg-[#f5e3c8]/80 transition-all duration-100"
              style={{ transform: `translate(${-spreadPx}px, -50%)` }}
            />
            <span
              className="absolute bottom-1/2 left-1/2 h-2 w-px -translate-x-1/2 bg-[#f5e3c8]/80 transition-all duration-100"
              style={{ transform: `translate(-50%, ${-spreadPx}px)` }}
            />
            <span
              className="absolute top-1/2 left-1/2 h-2 w-px -translate-x-1/2 bg-[#f5e3c8]/80 transition-all duration-100"
              style={{ transform: `translate(-50%, ${spreadPx}px)` }}
            />
            {combat.hitMarker > 0.05 && (
              <div
                className="absolute inset-0 flex items-center justify-center"
                style={{ opacity: combat.hitMarker }}
              >
                <span className="absolute h-4 w-px rotate-45 bg-[#ff9b6a]" />
                <span className="absolute h-4 w-px -rotate-45 bg-[#ff9b6a]" />
              </div>
            )}
          </div>
        </div>
      )}

      {/* Mini-boss health line at top center when active */}
      {combat.bossName && !combat.respawning && (
        <div className="absolute top-6 left-1/2 w-[min(86vw,22rem)] -translate-x-1/2 text-center">
          <p
            className="text-[11px] font-medium tracking-[0.2em] uppercase text-[#f5cba0]"
            style={{ textShadow: '0 2px 10px rgba(8,14,24,0.8)' }}
          >
            {combat.bossName}
          </p>
          <div className="mt-1.5 h-1.5 w-full overflow-hidden rounded-full bg-[#131e2c]/78">
            <div
              className="h-full rounded-full bg-gradient-to-r from-[#b84c3e] via-[#d97c4a] to-[#f2c48d] transition-all duration-150"
              style={{ width: `${bossPct}%` }}
            />
          </div>
        </div>
      )}

      {/* Compact top-right combat & survival status (unboxed calm typography) */}
      <div className="absolute top-6 right-7 flex flex-col items-end gap-1.5 text-right">
        <div className="flex items-center gap-2 text-[11px] tracking-[0.06em] uppercase text-[#f0e3d6]/85">
          <span>{combat.inSafeShelter ? 'Safe Shelter' : combat.stageLabel}</span>
          <span aria-hidden="true">·</span>
          <span>{combat.weatherLabel}</span>
          {combat.kills > 0 && (
            <>
              <span aria-hidden="true">·</span>
              <span className="tabular-nums">{combat.kills} Down</span>
            </>
          )}
        </div>

        {/* Player health bar */}
        <div className="flex items-center gap-2.5">
          <span
            className="text-[11px] tracking-[0.08em] uppercase text-[#e6d9cc]/80"
            style={{ textShadow: '0 1px 6px rgba(8,14,24,0.75)' }}
          >
            Health
          </span>
          <div className="h-1.5 w-28 overflow-hidden rounded-full bg-[#121c29]/80">
            <div
              className={`h-full rounded-full transition-all duration-150 ${
                lowHp ? 'bg-[#d9534f]' : 'bg-[#d6a36e]'
              }`}
              style={{ width: `${hpPct}%` }}
            />
          </div>
          <span
            className="w-7 text-right text-[12px] font-medium tabular-nums text-[#f9efe7]"
            style={{ textShadow: '0 1px 6px rgba(8,14,24,0.75)' }}
          >
            {Math.ceil(combat.health)}
          </span>
        </div>

        {/* Subtle stamina bar */}
        {stamPct < 99.5 && (
          <div className="flex items-center gap-2.5">
            <span
              className="text-[10px] tracking-[0.08em] uppercase text-[#dce6ef]/72"
              style={{ textShadow: '0 1px 6px rgba(8,14,24,0.75)' }}
            >
              Stamina
            </span>
            <div className="h-1 w-28 overflow-hidden rounded-full bg-[#121c29]/70">
              <div
                className="h-full rounded-full bg-[#9cc0d8] transition-all duration-100"
                style={{ width: `${stamPct}%` }}
              />
            </div>
            <span className="w-7" />
          </div>
        )}

        {/* Medkits & Lantern quiet counters */}
        <div
          className="flex items-center gap-2.5 text-[10px] tracking-[0.08em] uppercase text-[#e8d9c8]/82"
          style={{ textShadow: '0 1px 6px rgba(8,14,24,0.75)' }}
        >
          <span className={combat.medkits > 0 ? 'text-[#f2d0a8]' : 'text-[#e8d9c8]/42'}>
            Medkits {combat.medkits}/{combat.maxMedkits} (B)
          </span>
          <span aria-hidden="true">·</span>
          <span className={combat.lanternOn ? 'text-[#ffd790]' : 'text-[#e8d9c8]/52'}>
            Lantern {combat.lanternOn ? 'On' : 'Off'} (L)
          </span>
        </div>

        {/* Active weapon ammo readout + compact Q-switch weapon strip */}
        <div
          className="flex items-baseline gap-2 text-[#f9efe7]"
          style={{ textShadow: '0 2px 10px rgba(8,14,24,0.8)' }}
        >
          {combat.equipped ? (
            <>
              <span className="text-[11px] tracking-[0.06em] uppercase text-[#e4d5c6]/82">
                {combat.reloading ? 'Reloading…' : combat.weaponName}
              </span>
              <span className="text-[1.15rem] font-medium tabular-nums leading-none">
                {combat.ammoInMag}
                <span className="text-[13px] text-[#e4d5c6]/70"> / {combat.reserveAmmo}</span>
              </span>
            </>
          ) : (
            <span className="text-[11px] tracking-[0.06em] uppercase text-[#e4d5c6]/72">
              Holstered · G to draw
            </span>
          )}
        </div>

        {combat.equipped && (
          <>
            <div className="flex items-center gap-2 text-[10px] tracking-[0.08em] uppercase">
              {WEAPONS.map((w) => {
                const selected = w.id === combat.weaponId;
                return (
                  <span
                    key={w.id}
                    className={
                      selected
                        ? 'text-[#ffddb0] underline decoration-[#d6a36e]/80 underline-offset-4'
                        : 'text-[#e4d5c6]/62'
                    }
                    style={{ textShadow: '0 1px 6px rgba(8,14,24,0.75)' }}
                  >
                    {w.shortName}
                  </span>
                );
              })}
            </div>
            <p className="text-[10px] tracking-[0.04em] text-[#e4d5c6]/62">
              LMB shoot · RMB aim · R reload · Q switch · V shove · B heal · L lantern
            </p>
          </>
        )}
      </div>

      {/* Checkpoint respawn notice */}
      {combat.respawning && (
        <div className="absolute inset-0 flex flex-col items-center justify-center bg-[#121a26]/72 text-center">
          <p className="text-[11px] tracking-[0.22em] uppercase text-[#f0ba8d]/90">
            Fallen on the trail
          </p>
          <h2
            className="mt-1 text-[2.2rem] font-medium text-[#faf1e8]"
            style={{ fontFamily: "'Cormorant Garamond', Georgia, serif" }}
          >
            Returning to checkpoint…
          </h2>
        </div>
      )}
    </div>
  );
}
