// Helpers for custom services: labor time choices and price formatting.

export const LABOR_OPTIONS = Array.from({ length: 16 }, (_, i) => (i + 1) * 30);   // 30 min – 8 h

export const fmtMinutes = (m) => {
  const h = Math.floor(m / 60);
  const rest = m % 60;
  if (h === 0) return `${rest} min`;
  return rest ? `${h} h ${rest} min` : `${h} h`;
};

export const money = (n) => `$${(n ?? 0).toFixed(2)}`;
export const moneyRange = (min, max) => (Math.abs(min - max) < 0.005 ? money(min) : `${money(min)} – ${money(max)}`);

export const emptyCustom = () => ({ description: '', laborMinutes: 60, parts: [] });
