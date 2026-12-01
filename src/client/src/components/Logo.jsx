/**
 * AutoShine mark: a water drop with a glint and a small sparkle — rinse and shine.
 * `tone="brand"` uses the theme's brand colour; `tone="light"` is for dark brand panels.
 */
export function LogoMark({ size = 32, tone = 'brand' }) {
  const tile = tone === 'light' ? 'var(--brand-panel-text)' : 'var(--primary)';
  const ink = tone === 'light' ? 'var(--brand-panel)' : 'var(--on-primary)';
  return (
    <svg className="brand-mark" width={size} height={size} viewBox="0 0 32 32" aria-hidden="true">
      <rect width="32" height="32" rx="9" fill={tile} />
      <path d="M15 6.5c-.9 1.2-6.5 8.4-6.5 13a6.5 6.5 0 0 0 13 0c0-4.6-5.6-11.8-6.5-13Z" fill={ink} />
      <path d="M11.9 19.9a3.3 3.3 0 0 0 2.8 3.1" fill="none" stroke={tile} strokeWidth="1.7" strokeLinecap="round" />
      <path d="M24 4.5l.95 2.55 2.55.95-2.55.95L24 11.5l-.95-2.55-2.55-.95 2.55-.95Z" fill={ink} />
    </svg>
  );
}

export default function Logo({ size = 32, showName = true, tone = 'brand' }) {
  return (
    <div className="brand">
      <LogoMark size={size} tone={tone} />
      {showName && <span className="brand-name">AutoShine</span>}
    </div>
  );
}
