import { useState } from 'react';
import { ChevronLeft, ChevronRight } from 'lucide-react';

const DAYS = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];
const MONTHS = ['January', 'February', 'March', 'April', 'May', 'June',
  'July', 'August', 'September', 'October', 'November', 'December'];

export default function Calendar({ selected, onChange, disabledDays = [], minDate = new Date() }) {
  const today = new Date(); today.setHours(0, 0, 0, 0);
  const min = new Date(minDate); min.setHours(0, 0, 0, 0);

  const [view, setView] = useState(() => {
    const d = selected ? new Date(selected) : new Date();
    return { year: d.getFullYear(), month: d.getMonth() };
  });

  const atMinMonth = view.year < min.getFullYear() || (view.year === min.getFullYear() && view.month <= min.getMonth());
  const prevMonth = () => setView((v) => (v.month === 0 ? { year: v.year - 1, month: 11 } : { year: v.year, month: v.month - 1 }));
  const nextMonth = () => setView((v) => (v.month === 11 ? { year: v.year + 1, month: 0 } : { year: v.year, month: v.month + 1 }));

  const firstDay = new Date(view.year, view.month, 1).getDay();
  const daysInMonth = new Date(view.year, view.month + 1, 0).getDate();

  const cells = [];
  for (let i = 0; i < firstDay; i++) cells.push(null);
  for (let d = 1; d <= daysInMonth; d++) cells.push(new Date(view.year, view.month, d));

  const sameDay = (a, b) => a && b && a.toDateString() === b.toDateString();
  const isDisabled = (d) => d < min || disabledDays.includes(d.getDay());

  return (
    <div className="calendar">
      <div className="calendar-header">
        <button type="button" className="calendar-nav" onClick={prevMonth} disabled={atMinMonth} aria-label="Previous month">
          <ChevronLeft size={16} />
        </button>
        <span className="calendar-month" aria-live="polite">{MONTHS[view.month]} {view.year}</span>
        <button type="button" className="calendar-nav" onClick={nextMonth} aria-label="Next month">
          <ChevronRight size={16} />
        </button>
      </div>
      <div className="calendar-grid">
        {DAYS.map((d) => <div key={d} className="calendar-day-label">{d}</div>)}
        {cells.map((d, i) => d === null
          ? <span key={`blank-${i}`} />
          : (
            <button
              type="button"
              key={i}
              onClick={() => !isDisabled(d) && onChange(d)}
              disabled={isDisabled(d)}
              aria-pressed={sameDay(d, selected ? new Date(selected) : null)}
              aria-label={d.toLocaleDateString(undefined, { weekday: 'long', month: 'long', day: 'numeric' })}
              className={[
                'calendar-day',
                sameDay(d, today) && !sameDay(d, selected ? new Date(selected) : null) ? 'today' : '',
                sameDay(d, selected ? new Date(selected) : null) ? 'selected' : '',
                isDisabled(d) ? 'disabled' : '',
              ].filter(Boolean).join(' ')}
            >
              {d.getDate()}
            </button>
          ))}
      </div>
    </div>
  );
}
