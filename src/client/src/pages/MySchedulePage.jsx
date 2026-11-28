import { useState, useEffect } from 'react';
import { scheduleApi } from '../api/services';
import AppLayout from '../components/AppLayout';
import { PageLoader, EmptyState, Modal, ConfirmModal, LeaveBadge } from '../components/UI';
import ScheduleStrip from '../components/ScheduleStrip';
import toast from 'react-hot-toast';
import { CalendarClock, CalendarOff, CalendarPlus, AlertTriangle } from 'lucide-react';
import {
  decodeDays, todayParam, addDaysParam, daysBetween, fmtDate, fmtPeriod, fmtSpan, isPast,
} from '../lib/schedule';

const fmtJob = (iso) => new Date(iso).toLocaleString(undefined,
  { weekday: 'short', day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' });

const newRequest = () => {
  const start = addDaysParam(todayParam(), 1);
  return { startDate: start, endDate: start, reason: '' };
};

export default function MySchedulePage() {
  const [data, setData] = useState(null);
  const [modal, setModal] = useState(false);
  const [form, setForm] = useState(newRequest);
  const [saving, setSaving] = useState(false);
  const [withdraw, setWithdraw] = useState(null);
  // Bookings inside the requested dates; when there are any, the employee confirms before sending.
  const [conflicts, setConflicts] = useState(null);

  const load = () => scheduleApi.getMy()
    .then((r) => setData(r.data.data))
    .catch(() => { setData({ days: [], templates: [], leaves: [] }); toast.error('Your schedule could not be loaded.'); });

  useEffect(() => { load(); }, []);

  const openRequest = () => { setForm(newRequest()); setConflicts(null); setModal(true); };
  const setDates = (patch) => { setForm((f) => ({ ...f, ...patch })); setConflicts(null); };

  const handleRequest = async (e) => {
    e.preventDefault();
    setSaving(true);
    try {
      if (conflicts === null) {
        const found = (await scheduleApi.getLeaveConflicts(form.startDate, form.endDate)).data.data || [];
        if (found.length > 0) { setConflicts(found); return; }
      }
      await scheduleApi.requestLeave({ ...form, reason: form.reason.trim() || null });
      toast.success('Leave requested. You\'ll be notified when it\'s decided.');
      setModal(false);
      load();
    } catch (err) { toast.error(err.response?.data?.message || 'The request could not be sent.'); }
    finally { setSaving(false); }
  };

  const handleWithdraw = async () => {
    try {
      await scheduleApi.withdrawLeave(withdraw.id);
      toast.success('Request withdrawn.');
      setWithdraw(null);
      load();
    } catch (err) { toast.error(err.response?.data?.message || 'The request could not be withdrawn.'); }
  };

  const days = form.startDate && form.endDate && form.endDate >= form.startDate ? daysBetween(form.startDate, form.endDate) : 0;
  const currentTemplates = (data?.templates ?? []).filter((t) => !isPast(t.endDate));

  return (
    <AppLayout title="My schedule"
      actions={<button className="btn btn-primary" onClick={openRequest}><CalendarPlus size={16} /> Request leave</button>}>
      {data === null ? <PageLoader /> : (
        <>
          <div className="card">
            <div className="card-header">
              <div>
                <h2 className="card-title">Next two weeks</h2>
                <p className="card-subtitle">Your hours and booked jobs. Days with a dashed outline have a leave request waiting.</p>
              </div>
            </div>
            {data.days.length > 0 ? <ScheduleStrip days={data.days} /> : (
              <EmptyState icon={CalendarClock} title="No working hours yet" message="Your manager hasn't set your working hours yet." />
            )}
          </div>

          <div className="dashboard-grid">
            <div className="card card-flush">
              <div className="card-header">
                <div>
                  <h2 className="card-title">Leave</h2>
                  <p className="card-subtitle">Requests and approved time off.</p>
                </div>
              </div>
              {data.leaves.length === 0 ? (
                <EmptyState icon={CalendarOff} title="No leave yet"
                  message="Request time off and your manager will approve or decline it."
                  action={<button className="btn btn-secondary" onClick={openRequest}><CalendarPlus size={16} /> Request leave</button>} />
              ) : (
                <div className="request-list">
                  {data.leaves.map((l) => (
                    <div key={l.id} className="request-row" style={isPast(l.endDate) ? { opacity: 0.6 } : undefined}>
                      <div className="request-main">
                        <div className="request-title">{fmtPeriod(l.startDate, l.endDate)} <LeaveBadge status={l.status} /></div>
                        <div className="request-meta">
                          {l.days} day{l.days === 1 ? '' : 's'}{l.reason ? `. ${l.reason}` : ''}
                        </div>
                        {l.reviewNote && <div className="request-meta">Manager's note: {l.reviewNote}</div>}
                      </div>
                      {l.status === 'Pending' && (
                        <div className="request-actions">
                          <button className="btn btn-sm btn-ghost" onClick={() => setWithdraw(l)}>Withdraw</button>
                        </div>
                      )}
                    </div>
                  ))}
                </div>
              )}
            </div>

            <div className="card card-flush">
              <div className="card-header">
                <div>
                  <h2 className="card-title">Working hours</h2>
                  <p className="card-subtitle">Set by your manager.</p>
                </div>
              </div>
              {currentTemplates.length === 0 ? (
                <EmptyState icon={CalendarClock} title="No working hours" message="You won't receive bookings until your working hours are set." />
              ) : (
                <div className="request-list">
                  {currentTemplates.map((t) => (
                    <div key={t.id} className="request-row">
                      <div className="request-main">
                        <div className="request-title">{decodeDays(t.workingDays)}, {fmtSpan(t.workStartTime)}–{fmtSpan(t.workEndTime)}</div>
                        <div className="request-meta">
                          {t.breakStartTime ? `Break ${fmtSpan(t.breakStartTime)}–${fmtSpan(t.breakEndTime)}` : 'No break'}
                        </div>
                        <div className="request-meta">{fmtDate(t.startDate)} to {fmtDate(t.endDate)}</div>
                      </div>
                    </div>
                  ))}
                </div>
              )}
            </div>
          </div>
        </>
      )}

      {modal && (
        <Modal title="Request leave" subtitle="Your manager will approve or decline it. Until then you can still be booked."
          onClose={() => setModal(false)}>
          <form onSubmit={handleRequest}>
            <div className="form-row">
              <div className="form-group">
                <label className="form-label" htmlFor="req-start">First day</label>
                <input id="req-start" type="date" className="form-control" value={form.startDate} min={todayParam()} required
                  onChange={(e) => setDates({ startDate: e.target.value, endDate: form.endDate < e.target.value ? e.target.value : form.endDate })} />
              </div>
              <div className="form-group">
                <label className="form-label" htmlFor="req-end">Last day</label>
                <input id="req-end" type="date" className="form-control" value={form.endDate} min={form.startDate} required
                  onChange={(e) => setDates({ endDate: e.target.value })} />
              </div>
            </div>
            {days > 0 && <p className="form-hint" style={{ marginTop: -6, marginBottom: 14 }}>{days} day{days === 1 ? '' : 's'} off</p>}
            <div className="form-group">
              <label className="form-label" htmlFor="req-reason">Reason (optional)</label>
              <textarea id="req-reason" className="form-control" rows={2} maxLength={500} value={form.reason}
                placeholder="e.g. Family event" onChange={(e) => setForm((f) => ({ ...f, reason: e.target.value }))} />
            </div>
            {conflicts?.length > 0 && (
              <div className="alert alert-warning" role="alert" style={{ marginBottom: 4 }}>
                <AlertTriangle size={16} />
                <div>
                  <strong>You have {conflicts.length} booking{conflicts.length === 1 ? '' : 's'} on {days === 1 ? 'this day' : 'these days'}:</strong>
                  <ul className="conflict-list">
                    {conflicts.map((c) => (
                      <li key={c.bookingId}>{fmtJob(c.startTime)}, {c.service}</li>
                    ))}
                  </ul>
                  If your leave is approved, {conflicts.length === 1 ? 'it' : 'they'} will be given to another employee and
                  the customer will be told if they had chosen you. Do you still want to request leave?
                </div>
              </div>
            )}
            <div className="modal-footer">
              <button type="button" className="btn btn-secondary" onClick={() => setModal(false)}>Cancel</button>
              <button type="submit" className="btn btn-primary" disabled={saving}>
                {saving ? 'Sending…' : conflicts?.length > 0 ? 'Request leave anyway' : 'Send request'}
              </button>
            </div>
          </form>
        </Modal>
      )}

      {withdraw && (
        <ConfirmModal title="Withdraw this request?"
          message={`Your request for ${fmtPeriod(withdraw.startDate, withdraw.endDate)} will be removed.`}
          confirmLabel="Withdraw" busyLabel="Withdrawing…"
          onConfirm={handleWithdraw} onCancel={() => setWithdraw(null)} />
      )}
    </AppLayout>
  );
}
