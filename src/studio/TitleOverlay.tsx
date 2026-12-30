import { ENVIRONMENT_LIST, EnvironmentId } from '../core/palette';

interface TitleOverlayProps {
  environment: EnvironmentId;
  hasSavedValley: boolean;
  onSelectEnvironment: (env: EnvironmentId) => void;
  onEnterPaint: () => void;
  onEnterExplore: () => void;
}

export function TitleOverlay({
  environment,
  hasSavedValley,
  onSelectEnvironment,
  onEnterPaint,
  onEnterExplore,
}: TitleOverlayProps) {
  const active =
    ENVIRONMENT_LIST.find((e) => e.id === environment) ?? ENVIRONMENT_LIST[0];

  return (
    <div
      className="fixed inset-0 z-40 flex flex-col items-center justify-between px-6 py-12 text-center"
      style={{
        background:
          'linear-gradient(180deg, rgba(16, 26, 40, 0.52) 0%, rgba(18, 30, 46, 0.18) 50%, rgba(14, 22, 34, 0.64) 100%)',
      }}
    >
      <div className="pt-4">
        <p className="text-[12px] tracking-[0.26em] uppercase text-[#e7d6c6]/82">
          A Quiet Storybook Valley
        </p>
      </div>

      <div className="max-w-xl">
        <h1
          className="text-[4rem] leading-[0.95] font-medium tracking-[0.015em] text-[#fbf2ea] sm:text-[5.25rem]"
          style={{
            fontFamily: "'Cormorant Garamond', Georgia, serif",
            textShadow: '0 6px 32px rgba(10, 18, 30, 0.45)',
          }}
        >
          {active.name}
        </h1>
        <p
          className="mx-auto mt-5 max-w-md text-[1.18rem] leading-relaxed italic text-[#efe3d7]/92"
          style={{
            fontFamily: "'Cormorant Garamond', Georgia, serif",
            textShadow: '0 2px 16px rgba(10, 18, 30, 0.5)',
          }}
        >
          {environment === 'snow'
            ? 'Shape the hills, trace the meltwater river, then step down inside before the hearth burns low.'
            : 'Paint glowing pine ridges and wildflowers beside a turquoise river, then wander down at sunset.'}
        </p>

        {/* Quiet live environment selector over the animated valley */}
        <div
          className="mt-7 inline-flex items-center gap-5 border-b border-white/18 pb-2"
          role="radiogroup"
          aria-label="Choose environment"
        >
          {ENVIRONMENT_LIST.map((env) => {
            const selected = env.id === environment;
            return (
              <button
                key={env.id}
                type="button"
                role="radio"
                aria-checked={selected}
                onClick={() => onSelectEnvironment(env.id)}
                className={`cursor-pointer text-[13px] tracking-[0.04em] transition-colors focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-[#f2caa0] ${
                  selected
                    ? 'font-semibold text-[#fbdab4]'
                    : 'font-normal text-[#e5d9ce]/68 hover:text-[#f8efe6]'
                }`}
              >
                {env.name}
              </button>
            );
          })}
        </div>

        <div className="mt-8 flex flex-wrap items-center justify-center gap-4">
          <button
            type="button"
            onClick={onEnterPaint}
            className="cursor-pointer rounded-md bg-[#f2caa0] px-7 py-2.5 text-[13px] font-semibold tracking-[0.03em] text-[#1a2636] shadow-[0_8px_28px_rgba(10,16,28,0.42)] transition-colors hover:bg-[#fbdab4] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-white"
          >
            {hasSavedValley ? 'Continue valley' : 'Begin painting'}
          </button>
          <button
            type="button"
            onClick={onEnterExplore}
            className="cursor-pointer rounded-md border border-[#f2e2d2]/45 bg-[#162334]/72 px-6 py-2.5 text-[13px] font-medium tracking-[0.02em] text-[#f7eee5] transition-colors hover:border-[#f2e2d2]/80 hover:bg-[#1e3148]/88 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#f2caa0]"
          >
            Walk right in
          </button>
        </div>
      </div>

      <div className="flex items-center gap-2.5 text-[12px] tracking-[0.03em] text-[#dfd1c5]/78">
        <span>No score</span>
        <span aria-hidden="true">·</span>
        <span>No timer</span>
        <span aria-hidden="true">·</span>
        <span>Switch worlds anytime</span>
      </div>
    </div>
  );
}
