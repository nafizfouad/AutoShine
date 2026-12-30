import { useEffect } from 'react';
import { Inbox, X } from 'lucide-react';

export function Spinner() {
  return <span className="spinner" role="status" aria-label="Loading" />;
}

export function PageLoader({ text = 'Loading…' }) {
  return (
    <div className="page-loader">
      <Spinner /> {text}
    </div>
  );
}

/** `icon` is a lucide-react icon component. */
export function EmptyState({ icon: Icon = Inbox, title, message, action }) {
  return (
    <div className="empty-state">
      <div className="empty-icon"><Icon size={22} /></div>
      <h3>{title}</h3>
      {message && <p>{message}</p>}
      {action && <div style={{ marginTop: 16 }}>{action}</div>}
    </div>
  );
}

const STATUS_STYLE = {
  Pending: 'badge-warning',
  Confirmed: 'badge-primary',
  InProgress: 'badge-violet',
  Completed: 'badge-success',
  Cancelled: 'badge-muted',
};
const STATUS_LABEL = { InProgress: 'In progress' };

export function StatusBadge({ status }) {
  return (
    <span className={`badge badge-dot ${STATUS_STYLE[status] || 'badge-muted'}`}>
      {STATUS_LABEL[status] ?? status}
    </span>
  );
}

const LEAVE_STYLE = { Pending: 'badge-warning', Approved: 'badge-success', Rejected: 'badge-muted' };
const LEAVE_LABEL = { Pending: 'Awaiting decision' };

export function LeaveBadge({ status }) {
  return <span className={`badge badge-dot ${LEAVE_STYLE[status] || 'badge-muted'}`}>{LEAVE_LABEL[status] ?? status}</span>;
}

const ROLE_STYLE = { Admin: 'badge-violet', Employee: 'badge-primary', Customer: 'badge-muted' };

export function RoleBadge({ role }) {
  return <span className={`badge ${ROLE_STYLE[role] || 'badge-muted'}`}>{role}</span>;
}

/** Numbered pages with ellipses once there are many. */
export function Pagination({ page, totalPages, onChange }) {
  if (totalPages <= 1) return null;

  const pages = [];
  for (let p = 1; p <= totalPages; p++) {
    if (p === 1 || p === totalPages || Math.abs(p - page) <= 1) pages.push(p);
    else if (pages[pages.length - 1] !== '…') pages.push('…');
  }

  return (
    <nav className="pagination" aria-label="Pagination">
      <button className="page-btn" disabled={page <= 1} onClick={() => onChange(page - 1)} aria-label="Previous page">‹</button>
      {pages.map((p, i) => p === '…'
        ? <span key={`gap-${i}`} className="page-btn" aria-hidden="true">…</span>
        : (
          <button key={p} className={`page-btn${p === page ? ' active' : ''}`}
            aria-current={p === page ? 'page' : undefined} onClick={() => onChange(p)}>{p}</button>
        ))}
      <button className="page-btn" disabled={page >= totalPages} onClick={() => onChange(page + 1)} aria-label="Next page">›</button>
    </nav>
  );
}

export function Modal({ title, subtitle, onClose, children, size }) {
  // Escape closes the dialog, unless a control inside (e.g. an open dropdown) already handled it.
  useEffect(() => {
    const onKey = (e) => { if (e.key === 'Escape' && !e.defaultPrevented) onClose(); };
    document.addEventListener('keydown', onKey);
    return () => document.removeEventListener('keydown', onKey);
  }, [onClose]);

  return (
    <div className="modal-overlay" onMouseDown={onClose}>
      <div className={`modal${size ? ` modal-${size}` : ''}`} role="dialog" aria-modal="true" aria-label={title}
        onMouseDown={(e) => e.stopPropagation()}>
        <div className="modal-header">
          <div>
            <h2 className="modal-title">{title}</h2>
            {subtitle && <p className="modal-subtitle">{subtitle}</p>}
          </div>
          <button type="button" className="icon-btn" onClick={onClose} aria-label="Close"><X size={18} /></button>
        </div>
        {children}
      </div>
    </div>
  );
}

export function ConfirmModal({ title, message, onConfirm, onCancel, loading, confirmLabel = 'Confirm', busyLabel = 'Working…' }) {
  return (
    <Modal title={title} onClose={onCancel} size="sm">
      <p className="modal-text">{message}</p>
      <div className="modal-footer">
        <button className="btn btn-secondary" onClick={onCancel}>Keep it</button>
        <button className="btn btn-danger" onClick={onConfirm} disabled={loading}>
          {loading ? busyLabel : confirmLabel}
        </button>
      </div>
    </Modal>
  );
}
