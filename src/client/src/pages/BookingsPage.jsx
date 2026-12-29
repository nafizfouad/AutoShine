import { useEffect, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import AppLayout from '../components/AppLayout';
import { PageLoader, StatusBadge, EmptyState, Pagination, ConfirmModal, Modal } from '../components/UI';
import ReviewModal from '../components/ReviewModal';
import RescheduleModal from '../components/RescheduleModal';
import { bookingsApi } from '../api/services';
import { useAuth } from '../context/AuthContext';
import toast from 'react-hot-toast';
import { Star, CalendarDays, CalendarPlus, UserRoundCog, AlertTriangle, CalendarClock } from 'lucide-react';

// The next step for each status, with the action's label and the resulting toast.
const NEXT_STEP = {
  Pending: { status: 'Confirmed', action: 'Confirm', done: 'Booking confirmed.' },
  Confirmed: { status: 'InProgress', action: 'Start job', done: 'Job started.' },
  InProgress: { status: 'Completed', action: 'Mark completed', done: 'Job marked as completed.' },
};

/**
 * Admins and the assigned employee confirm bookings; only the assigned employee starts and completes
 * the job, and not before its booked time. Returns { step } or { waitUntil } or null.
 */
function staffAction(b, { isAdmin, isEmployee }) {
  const now = new Date();
  if (b.status === 'Pending') return (isAdmin || isEmployee) && new Date(b.endTime) > now ? { step: NEXT_STEP.Pending } : null;
  if (!isEmployee) return null;
  if (b.status === 'Confirmed') return new Date(b.startTime) <= now ? { step: NEXT_STEP.Confirmed } : { waitUntil: b.startTime };
  if (b.status === 'InProgress') return { step: NEXT_STEP.InProgress };
  return null;
}

// Admin only: upcoming bookings whose employee is no longer available.
const ATTENTION = 'attention';

const FILTERS = [
  { value: '', label: 'All' },
  { value: 'Pending', label: 'Pending' },
  { value: 'Confirmed', label: 'Confirmed' },
  { value: 'InProgress', label: 'In progress' },
  { value: 'Completed', label: 'Completed' },
  { value: 'Cancelled', label: 'Cancelled' },
];

const fmtDate = (d) => new Date(d).toLocaleDateString(undefined, { weekday: 'short', month: 'short', day: 'numeric', year: 'numeric' });
const fmtTime = (d) => new Date(d).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
const isToday = (d) => new Date(d).toDateString() === new Date().toDateString();
const money = (n) => `$${(n ?? 0).toFixed(2)}`;
const partsLine = (items) => items.map((i) => `${i.itemName} ×${i.quantity}`).join(', ');

function ReassignModal({ booking, onClose, onDone }) {
  const [options, setOptions] = useState(null);
  const [choice, setChoice] = useState(null);
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    bookingsApi.getReassignOptions(booking.id)
      .then((r) => setOptions(r.data.data || []))
      .catch((err) => { setOptions([]); toast.error(err.response?.data?.message || 'Free employees could not be loaded.'); });
  }, [booking.id]);

  const save = async () => {
    setSaving(true);
    try {
      const res = await bookingsApi.reassign(booking.id, choice);
      toast.success(`Booking moved to ${res.data.data.employeeName}.`);
      onDone();
    } catch (err) { toast.error(err.response?.data?.message || 'The booking could not be reassigned.'); }
    finally { setSaving(false); }
  };

  return (
    <Modal title="Reassign booking" onClose={onClose}
      subtitle={`${booking.packageName} for ${booking.customerName}, ${fmtDate(booking.startTime)} at ${fmtTime(booking.startTime)}`}>
      {options === null ? <PageLoader text="Finding free employees…" /> : options.length === 0 ? (
        <div className="alert alert-warning">
          <AlertTriangle size={16} />
          <span>Nobody else is free at this time. Cancel the booking so the customer can choose another time, or add working hours for someone.</span>
        </div>
      ) : (
        <div className="stack" role="radiogroup" aria-label="Employee">
          {options.map((e) => (
            <button key={e.id} type="button" role="radio" aria-checked={choice === e.id}
              className={`employee-option${choice === e.id ? ' selected' : ''}`} onClick={() => setChoice(e.id)}>
              <span className="cell-strong">{e.name}</span>
              <span className="slot-meta">{e.reviewCount > 0 ? `${e.averageRating.toFixed(1)} ★ from ${e.reviewCount}` : 'No reviews yet'}</span>
            </button>
          ))}
        </div>
      )}
      <div className="modal-footer">
        <button className="btn btn-secondary" onClick={onClose}>Close</button>
        {options?.length > 0 && (
          <button className="btn btn-primary" onClick={save} disabled={!choice || saving}>{saving ? 'Saving…' : 'Reassign'}</button>
        )}
      </div>
    </Modal>
  );
}

export default function BookingsPage() {
  const { isAdmin, isEmployee, isCustomer } = useAuth();
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const [bookings, setBookings] = useState([]);
  const [loading, setLoading] = useState(true);
  const [page, setPage] = useState(1);
  const [totalPages, setTotalPages] = useState(1);
  const [statusFilter, setStatusFilter] = useState(() =>
    isAdmin && searchParams.get('filter') === ATTENTION ? ATTENTION : '');
  const [attention, setAttention] = useState([]);
  const [reassignTarget, setReassignTarget] = useState(null);
  const [rescheduleTarget, setRescheduleTarget] = useState(null);
  const [cancelTarget, setCancelTarget] = useState(null);
  const [cancelling, setCancelling] = useState(false);
  const [updating, setUpdating] = useState(null);
  const [reviewBooking, setReviewBooking] = useState(null);

  const load = async (p = page) => {
    setLoading(true);
    try {
      if (isAdmin) {
        const flagged = (await bookingsApi.getNeedingAttention()).data.data || [];
        setAttention(flagged);
        if (statusFilter === ATTENTION) {
          setBookings(flagged);
          setTotalPages(1);
        } else {
          const res = await bookingsApi.getAll({ page: p, pageSize: 15, ...(statusFilter ? { status: statusFilter } : {}) });
          setBookings(res.data.data.items || []);
          setTotalPages(res.data.data.totalPages || 1);
        }
      } else {
        const res = await bookingsApi.getMy();
        let data = res.data.data || [];
        if (statusFilter) data = data.filter((b) => b.status === statusFilter);
        setBookings(data);
        setTotalPages(1);
      }
    } catch { toast.error('Bookings could not be loaded.'); }
    finally { setLoading(false); }
  };

  useEffect(() => { load(page); }, [page, statusFilter]);

  const handleCancel = async () => {
    setCancelling(true);
    try {
      await bookingsApi.cancel(cancelTarget.id);
      toast.success('Booking cancelled.');
      setCancelTarget(null);
      load(page);
    } catch (err) {
      toast.error(err.response?.data?.message || 'The booking could not be cancelled.');
    } finally { setCancelling(false); }
  };

  const handleAdvance = async (booking) => {
    const next = staffAction(booking, { isAdmin, isEmployee })?.step;
    if (!next) return;
    setUpdating(booking.id);
    try {
      await bookingsApi.updateStatus(booking.id, next.status);
      toast.success(next.done);
      load(page);
    } catch (err) {
      toast.error(err.response?.data?.message || 'The status could not be changed.');
    } finally { setUpdating(null); }
  };

  const filters = isAdmin ? [FILTERS[0], { value: ATTENTION, label: 'Needs attention' }, ...FILTERS.slice(1)] : FILTERS;
  const filterLabel = filters.find((f) => f.value === statusFilter)?.label.toLowerCase();
  const flaggedIds = new Set(attention.map((b) => b.id));

  return (
    <AppLayout title={isAdmin ? 'Bookings' : 'My bookings'}
      actions={isCustomer && <button className="btn btn-primary" onClick={() => navigate('/book')}><CalendarPlus size={16} /> Book a service</button>}>
      <div className="card card-flush">
        <div className="card-header">
          <div className="segmented" role="group" aria-label="Filter by status" style={{ overflowX: 'auto', maxWidth: '100%' }}>
            {filters.map((f) => (
              <button key={f.value} className={statusFilter === f.value ? 'is-active' : ''}
                onClick={() => { setStatusFilter(f.value); setPage(1); }}>
                {f.label}
                {f.value === ATTENTION && attention.length > 0 && <span className="tab-count" style={{ marginLeft: 6 }}>{attention.length}</span>}
              </button>
            ))}
          </div>
          <span className="card-subtitle">
            {statusFilter === ATTENTION ? 'Upcoming bookings whose employee is on leave or no longer works then'
              : isAdmin ? 'All customer appointments' : isEmployee ? 'Jobs assigned to you' : 'Your appointments'}
          </span>
        </div>

        <div style={{ paddingBottom: 16 }}>
          {loading ? <PageLoader /> : bookings.length === 0
            ? <EmptyState icon={CalendarDays}
                title={statusFilter === ATTENTION ? 'Every upcoming booking has an available employee' : statusFilter ? `No ${filterLabel} bookings` : 'No bookings yet'}
                message={isCustomer && !statusFilter ? 'Book a service and it will show up here.' : undefined}
                action={isCustomer && !statusFilter && <button className="btn btn-primary" onClick={() => navigate('/book')}>Book a service</button>} />
            : (
              <div className="table-wrapper" style={{ margin: 0 }}>
                <table>
                  <thead>
                    <tr>
                      <th>When</th>
                      {!isCustomer && <th>Customer</th>}
                      <th>Service</th>
                      {!isEmployee && <th>With</th>}
                      {!isEmployee && <th className="num">Price</th>}
                      <th>Status</th>
                      <th><span className="sr-only">Actions</span></th>
                    </tr>
                  </thead>
                  <tbody>
                    {bookings.map((b) => {
                      const action = !isCustomer && staffAction(b, { isAdmin, isEmployee });
                      const next = action?.step;
                      const open = b.status !== 'Completed' && b.status !== 'Cancelled';
                      // Customers change or cancel until the deadline the server gives them; admins can always cancel.
                      // Employees don't cancel: they request leave or ask an admin to reassign the job.
                      const customerCanChange = isCustomer && b.changeableUntil && new Date(b.changeableUntil) > new Date();
                      const canCancel = open && (isAdmin || customerCanChange);
                      const canReassign = isAdmin && (b.status === 'Pending' || b.status === 'Confirmed') && new Date(b.startTime) > new Date();
                      const flagged = flaggedIds.has(b.id);
                      return (
                        <tr key={b.id}>
                          <td>
                            <div className="cell-strong">{fmtDate(b.startTime)}</div>
                            <div className="cell-sub">{fmtTime(b.startTime)} – {fmtTime(b.endTime)}</div>
                            {customerCanChange && (
                              <div className="cell-sub">Changes until {fmtDate(b.changeableUntil)}, {fmtTime(b.changeableUntil)}</div>
                            )}
                          </td>
                          {!isCustomer && <td className="cell-strong">{b.customerName}</td>}
                          <td>
                            <div className="row" style={{ gap: 6 }}>
                              {b.packageName}
                              {b.isCustom && <span className="badge badge-violet">Custom</span>}
                            </div>
                            {b.isCustom && b.customDescription && (
                              <div className="cell-sub cell-clip" title={b.customDescription}>{b.customDescription}</div>
                            )}
                            {b.isCustom && b.items?.length > 0 && (
                              <div className="cell-sub cell-clip" title={partsLine(b.items)}>Parts: {partsLine(b.items)}</div>
                            )}
                            {b.notes && <div className="cell-sub cell-clip" title={b.notes}>{b.notes}</div>}
                          </td>
                          {!isEmployee && (
                            <td>
                              {b.employeeName || <span className="dim">To be assigned</span>}
                              {flagged && <div><span className="badge badge-warning" style={{ marginTop: 4 }}>Not available</span></div>}
                            </td>
                          )}
                          {!isEmployee && (
                            <td className="num">
                              {money(b.packagePrice)}
                              {b.isCustom && <div className="cell-sub" style={{ whiteSpace: 'nowrap' }}>Labor {money(b.laborCost)} + parts {money(b.partsCost)}</div>}
                            </td>
                          )}
                          <td><StatusBadge status={b.status} /></td>
                          <td>
                            <div className="row-actions">
                              {next && (
                                <button className="btn btn-sm btn-primary" disabled={updating === b.id} onClick={() => handleAdvance(b)}>
                                  {updating === b.id ? 'Saving…' : next.action}
                                </button>
                              )}
                              {action?.waitUntil && (
                                <span className="cell-sub" title="Jobs can be started from their booked time">
                                  Start from {isToday(action.waitUntil) ? fmtTime(action.waitUntil) : `${fmtDate(action.waitUntil)}, ${fmtTime(action.waitUntil)}`}
                                </span>
                              )}
                              {customerCanChange && (
                                <button className="btn btn-sm btn-secondary" onClick={() => setRescheduleTarget(b)}>
                                  <CalendarClock size={14} /> Change
                                </button>
                              )}
                              {isCustomer && open && !customerCanChange && (
                                <span className="cell-sub">Contact us to make changes</span>
                              )}
                              {isCustomer && b.status === 'Completed' && b.employeeId && (
                                b.hasReview
                                  ? <span className="badge badge-success"><Star size={12} fill="currentColor" /> Reviewed</span>
                                  : <button className="btn btn-sm btn-secondary" onClick={() => setReviewBooking(b)}><Star size={14} /> Rate service</button>
                              )}
                              {canReassign && (
                                <button className={`btn btn-sm ${flagged ? 'btn-secondary' : 'btn-ghost'}`} onClick={() => setReassignTarget(b)}>
                                  <UserRoundCog size={14} /> Reassign
                                </button>
                              )}
                              {canCancel && (
                                <button className="btn btn-sm btn-ghost" onClick={() => setCancelTarget(b)}>Cancel</button>
                              )}
                            </div>
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
            )}
          <Pagination page={page} totalPages={totalPages} onChange={setPage} />
        </div>
      </div>

      {cancelTarget && (
        <ConfirmModal
          title="Cancel this booking?"
          message={`${cancelTarget.packageName} on ${fmtDate(cancelTarget.startTime)} at ${fmtTime(cancelTarget.startTime)} will be cancelled. This can't be undone.`}
          confirmLabel="Cancel booking" busyLabel="Cancelling…"
          onConfirm={handleCancel}
          onCancel={() => setCancelTarget(null)}
          loading={cancelling}
        />
      )}

      {rescheduleTarget && (
        <RescheduleModal booking={rescheduleTarget} onClose={() => setRescheduleTarget(null)}
          onDone={() => { setRescheduleTarget(null); load(page); }} />
      )}

      {reassignTarget && (
        <ReassignModal booking={reassignTarget} onClose={() => setReassignTarget(null)}
          onDone={() => { setReassignTarget(null); load(page); }} />
      )}

      {reviewBooking && (
        <ReviewModal booking={reviewBooking} onClose={() => setReviewBooking(null)} onSubmitted={() => load(page)} />
      )}
    </AppLayout>
  );
}
