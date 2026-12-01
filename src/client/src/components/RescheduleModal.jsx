import { useEffect, useState } from 'react';
import toast from 'react-hot-toast';
import { Shuffle, CalendarX2 } from 'lucide-react';
import { bookingsApi } from '../api/services';
import Calendar from './Calendar';
import { Modal, PageLoader } from './UI';
import { money } from '../lib/custom';

const fmtTime = (d) => new Date(d).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
const fmtDay = (d) => new Date(d).toLocaleDateString(undefined, { weekday: 'long', month: 'long', day: 'numeric' });
const toDateParam = (d) =>
  `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;

/** Lets a customer move their booking to another day, time or employee. */
export default function RescheduleModal({ booking, onClose, onDone }) {
  const [date, setDate] = useState(() => new Date(booking.startTime));
  const [slots, setSlots] = useState(null);
  const [slot, setSlot] = useState(null);
  const [employeeId, setEmployeeId] = useState(booking.employeeId ?? null);
  const [notes, setNotes] = useState(booking.notes ?? '');
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    let live = true;
    bookingsApi.getRescheduleSlots(booking.id, toDateParam(date))
      .then((r) => { if (live) setSlots(r.data.data || []); })
      .catch((err) => { if (live) { setSlots([]); toast.error(err.response?.data?.message || 'Times could not be loaded.'); } });
    return () => { live = false; };
  }, [booking.id, date]);

  const chooseDate = (d) => { setSlots(null); setSlot(null); setDate(d); };
  const chooseSlot = (s) => {
    setSlot(s);
    // Keep the same employee when they're free at the new time.
    if (!s.availableEmployees.some((e) => e.id === employeeId)) setEmployeeId(null);
  };

  const partsCost = booking.partsCost ?? 0;
  const priceFor = (emp) => (booking.isCustom ? money(partsCost + (emp.laborCost ?? 0)) : null);

  const save = async () => {
    setSaving(true);
    try {
      const res = await bookingsApi.reschedule(booking.id, { startTime: slot.startTime, preferredEmployeeId: employeeId, notes });
      const b = res.data.data;
      const confirmNote = b.status === 'Confirmed' ? '' : ' The shop will confirm the new time.';
      toast.success(`Moved to ${fmtDay(b.startTime)} at ${fmtTime(b.startTime)} with ${b.employeeName}.${confirmNote}`, { duration: 6000 });
      onDone();
    } catch (err) { toast.error(err.response?.data?.message || 'The booking could not be changed.'); }
    finally { setSaving(false); }
  };

  return (
    <Modal title="Change booking" size="wide" onClose={onClose}
      subtitle={`${booking.packageName}, now ${fmtDay(booking.startTime)} at ${fmtTime(booking.startTime)}`}>
      <div className="reschedule-grid">
        <Calendar selected={date} onChange={chooseDate} minDate={new Date()} />
        <div className="stack" style={{ gap: 14 }}>
          <div className="card-subtitle">{fmtDay(date)}</div>
          {slots === null ? <PageLoader text="Finding available times…" /> : slots.length === 0 ? (
            <div className="alert alert-warning"><CalendarX2 size={16} /><span>No times available on this day. Try another date.</span></div>
          ) : (
            <div className="slot-grid" role="listbox" aria-label="Available times">
              {slots.map((s) => (
                <button key={s.startTime} type="button" role="option" aria-selected={slot === s}
                  className={`slot-card${slot === s ? ' selected' : ''}`} onClick={() => chooseSlot(s)}>
                  <div className="slot-time">{fmtTime(s.startTime)}</div>
                  <div className="slot-meta">{s.availableEmployees.length} available</div>
                </button>
              ))}
            </div>
          )}

          {slot && (
            <div role="radiogroup" aria-label="Employee">
              <button type="button" role="radio" aria-checked={employeeId === null}
                className={`employee-option${employeeId === null ? ' selected' : ''}`} onClick={() => setEmployeeId(null)}>
                <div className="emp-avatar"><Shuffle size={16} /></div>
                <div><div className="cell-strong">No preference</div><div className="cell-sub">Whoever is free</div></div>
              </button>
              {slot.availableEmployees.map((e) => (
                <button key={e.id} type="button" role="radio" aria-checked={employeeId === e.id}
                  className={`employee-option${employeeId === e.id ? ' selected' : ''}`} onClick={() => setEmployeeId(e.id)}>
                  <div className="emp-avatar">{e.name[0]}</div>
                  <div className="cell-strong">{e.name}</div>
                  {booking.isCustom && <><span className="spacer" /><span className="cell-strong">{priceFor(e)}</span></>}
                </button>
              ))}
            </div>
          )}

          <div className="form-group" style={{ marginBottom: 0 }}>
            <label className="form-label" htmlFor="resched-notes">Notes for the shop (optional)</label>
            <textarea id="resched-notes" className="form-control" rows={2} maxLength={500} value={notes}
              onChange={(e) => setNotes(e.target.value)} />
          </div>
        </div>
      </div>
      <div className="modal-footer">
        <button className="btn btn-secondary" onClick={onClose}>Keep current time</button>
        <button className="btn btn-primary" onClick={save} disabled={!slot || saving}>{saving ? 'Saving…' : 'Change booking'}</button>
      </div>
    </Modal>
  );
}
