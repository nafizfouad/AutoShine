import toast from 'react-hot-toast';
import { AlertTriangle } from 'lucide-react';

export const DAY_NAMES = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];
export const DAY_BITS = [1, 2, 4, 8, 16, 32, 64];
export const WEEKDAYS = 62;   // Mon–Fri
export const EVERY_DAY = 127;

export const decodeDays = (mask) => {
  if (mask === WEEKDAYS) return 'Mon–Fri';
  if (mask === EVERY_DAY) return 'Every day';
  return DAY_NAMES.filter((_, i) => mask & DAY_BITS[i]).join(', ');
};

// Date inputs work with local calendar days (yyyy-MM-dd).
export const toDateParam = (d) =>
  `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
export const todayParam = () => toDateParam(new Date());
export const addDaysParam = (param, days) => {
  const d = new Date(`${param}T00:00`);
  d.setDate(d.getDate() + days);
  return toDateParam(d);
};
export const inOneYearParam = () => { const d = new Date(); d.setFullYear(d.getFullYear() + 1); return toDateParam(d); };
export const daysBetween = (from, to) =>
  Math.round((new Date(`${to}T00:00`) - new Date(`${from}T00:00`)) / 86_400_000) + 1;

// Template and leave dates are calendar days stored as UTC midnight.
export const toDateInput = (iso) => (iso ? new Date(iso).toISOString().split('T')[0] : '');
export const fmtDate = (iso) => new Date(iso).toLocaleDateString(undefined,
  { weekday: 'short', year: 'numeric', month: 'short', day: 'numeric', timeZone: 'UTC' });
const fmtShort = (iso) => new Date(iso).toLocaleDateString(undefined,
  { weekday: 'short', month: 'short', day: 'numeric', timeZone: 'UTC' });
export const fmtPeriod = (start, end) =>
  toDateInput(start) === toDateInput(end) ? fmtDate(start) : `${fmtShort(start)} – ${fmtDate(end)}`;
export const isPast = (iso) => toDateInput(iso) < todayParam();

export const toTimeInput = (span) => (span ? span.substring(0, 5) : '');
export const fmtSpan = (span) => span?.substring(0, 5);

const plural = (n, word) => `${n} ${word}${n === 1 ? '' : 's'}`;

/** Tells the admin what happened to bookings after an availability change. */
export function announceImpact(impact, doneMessage) {
  if (!impact || (impact.reassigned === 0 && impact.needsAttention === 0)) {
    toast.success(doneMessage);
    return;
  }
  const parts = [doneMessage];
  if (impact.reassigned > 0) parts.push(`${plural(impact.reassigned, 'booking')} moved to other staff.`);
  if (impact.needsAttention > 0) {
    parts.push(`${plural(impact.needsAttention, 'booking')} need${impact.needsAttention === 1 ? 's' : ''} a new time or employee: see Bookings › Needs attention.`);
    toast(parts.join(' '), { duration: 9000, icon: <AlertTriangle size={18} color="var(--warning)" /> });
  } else {
    toast.success(parts.join(' '), { duration: 6000 });
  }
}
