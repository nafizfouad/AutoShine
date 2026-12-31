import { useEffect, useMemo, useState } from 'react';
import AppLayout from '../components/AppLayout';
import { PageLoader, EmptyState, ConfirmModal } from '../components/UI';
import { reviewsApi, usersApi } from '../api/services';
import { Trash2, Star, Search, MessageSquareText } from 'lucide-react';
import toast from 'react-hot-toast';

function StarDisplay({ rating, size = 14 }) {
  return (
    <span className="stars" aria-label={`${rating} out of 5 stars`}>
      {[1, 2, 3, 4, 5].map((n) => (
        <Star key={n} size={size} className={`star-btn${n <= rating ? ' filled' : ''}`} style={{ padding: 0 }}
          fill={n <= rating ? 'currentColor' : 'none'} />
      ))}
    </span>
  );
}

export default function ReviewsPage() {
  const [employees, setEmployees] = useState(null);
  const [query, setQuery] = useState('');
  const [selectedEmp, setSelectedEmp] = useState(null);
  const [reviews, setReviews] = useState([]);
  const [loading, setLoading] = useState(false);
  const [deleteTarget, setDeleteTarget] = useState(null);
  const [deleting, setDeleting] = useState(false);

  useEffect(() => {
    usersApi.getAll({ role: 'Employee', pageSize: 1000, page: 1 })
      .then((res) => {
        const emps = res.data.data.items || [];
        setEmployees(emps);
        if (emps.length > 0) setSelectedEmp(emps[0]);
      }).catch(() => { setEmployees([]); toast.error('Employees could not be loaded.'); });
  }, []);

  const loadReviews = (emp) => {
    setLoading(true);
    reviewsApi.getByEmployee(emp.id)
      .then((res) => setReviews(res.data.data || []))
      .catch(() => toast.error('Reviews could not be loaded.'))
      .finally(() => setLoading(false));
  };

  useEffect(() => { if (selectedEmp) loadReviews(selectedEmp); }, [selectedEmp]);

  const shownEmployees = useMemo(() => {
    const q = query.trim().toLowerCase();
    return (employees ?? []).filter((e) => !q || `${e.firstName} ${e.lastName} ${e.email}`.toLowerCase().includes(q));
  }, [employees, query]);

  const handleDelete = async () => {
    setDeleting(true);
    try {
      await reviewsApi.delete(deleteTarget.id);
      toast.success('Review deleted.');
      setDeleteTarget(null);
      loadReviews(selectedEmp);
    } catch (err) { toast.error(err.response?.data?.message || 'The review could not be deleted.'); }
    finally { setDeleting(false); }
  };

  const avg = reviews.length > 0 ? reviews.reduce((s, r) => s + r.rating, 0) / reviews.length : 0;

  return (
    <AppLayout title="Reviews">
      <div style={{ display: 'grid', gridTemplateColumns: 'minmax(220px, 260px) minmax(0, 1fr)', gap: 'var(--gap)', alignItems: 'start' }}>
        <div className="card card-sm">
          <div className="input-icon" style={{ marginBottom: 10 }}>
            <Search size={16} />
            <input className="form-control" type="search" placeholder="Find an employee" aria-label="Find an employee"
              value={query} onChange={(e) => setQuery(e.target.value)} />
          </div>
          {employees === null ? <PageLoader /> : (
            <div className="search-list">
              {shownEmployees.length === 0 && <p className="cell-sub" style={{ padding: '8px 10px' }}>No employees match.</p>}
              {shownEmployees.map((emp) => (
                <button key={emp.id} className={`nav-item${selectedEmp?.id === emp.id ? ' active' : ''}`} onClick={() => setSelectedEmp(emp)}>
                  <span className="user-avatar" style={{ width: 28, height: 28, fontSize: 12 }}>{emp.firstName[0]}{emp.lastName[0]}</span>
                  <span style={{ overflow: 'hidden', textOverflow: 'ellipsis' }}>{emp.firstName} {emp.lastName}</span>
                </button>
              ))}
            </div>
          )}
        </div>

        <div className="card">
          {selectedEmp && (
            <div className="card-header">
              <div>
                <div className="card-title">{selectedEmp.firstName} {selectedEmp.lastName}</div>
                <div className="card-subtitle">{reviews.length} review{reviews.length === 1 ? '' : 's'}</div>
              </div>
              {reviews.length > 0 && (
                <div className="row" style={{ gap: 8 }}>
                  <span className="package-price" style={{ fontSize: 28 }}>{avg.toFixed(1)}</span>
                  <StarDisplay rating={Math.round(avg)} size={16} />
                </div>
              )}
            </div>
          )}
          {loading ? <PageLoader /> : reviews.length === 0
            ? <EmptyState icon={MessageSquareText} title="No reviews yet" message="Customers can rate a job once it's marked completed." />
            : reviews.map((r) => (
              <div key={r.id} className="list-row" style={{ alignItems: 'flex-start' }}>
                <div style={{ minWidth: 0 }}>
                  <div className="row" style={{ gap: 10, flexWrap: 'wrap' }}>
                    <span className="cell-strong">{r.customerName}</span>
                    <StarDisplay rating={r.rating} />
                    <span className="cell-sub">{new Date(r.createdAt).toLocaleDateString(undefined, { day: 'numeric', month: 'short', year: 'numeric' })}</span>
                  </div>
                  {r.comment && <p className="muted" style={{ marginTop: 4, fontSize: 14.5 }}>{r.comment}</p>}
                </div>
                <button className="btn btn-sm btn-ghost btn-icon" onClick={() => setDeleteTarget(r)} aria-label="Delete review" title="Delete review">
                  <Trash2 size={14} />
                </button>
              </div>
            ))}
        </div>
      </div>

      {deleteTarget && (
        <ConfirmModal title="Delete this review?" message={`${deleteTarget.customerName}'s review is removed permanently.`}
          confirmLabel="Delete review" busyLabel="Deleting…"
          onConfirm={handleDelete} onCancel={() => setDeleteTarget(null)} loading={deleting} />
      )}
    </AppLayout>
  );
}
