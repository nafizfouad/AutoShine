import { fmtSpan } from '../lib/schedule';

const LEAVE_LABEL = { Approved: 'On leave', Pending: 'Leave requested' };

/** Day-by-day view of an employee's coming days: hours, leave and number of jobs. */
export default function ScheduleStrip({ days }) {
  return (
    <ol className="day-strip" aria-label="Coming days">
      {days.map((d, i) => {
        const date = new Date(`${d.date}T00:00`);
        const onLeave = d.leaveStatus === 'Approved';
        const state = onLeave ? 'is-leave' : !d.working ? 'is-off' : d.leaveStatus === 'Pending' ? 'is-pending' : '';
        return (
          <li key={d.date} className={`day-cell ${state}${i === 0 ? ' is-today' : ''}`}>
            <span className="day-cell-weekday">
              {i === 0 ? 'Today' : date.toLocaleDateString(undefined, { weekday: 'short' })}
            </span>
            <span className="day-cell-date">
              {date.getDate()} <small>{date.toLocaleDateString(undefined, { month: 'short' })}</small>
            </span>
            <span className="day-cell-status">
              {onLeave ? 'On leave'
                : d.working ? `${fmtSpan(d.workStartTime)}–${fmtSpan(d.workEndTime)}`
                : 'Day off'}
            </span>
            {d.leaveStatus === 'Pending' && <span className="day-cell-note">{LEAVE_LABEL.Pending}</span>}
            {d.bookings > 0 && <span className="day-cell-jobs">{d.bookings} job{d.bookings === 1 ? '' : 's'}</span>}
          </li>
        );
      })}
    </ol>
  );
}
