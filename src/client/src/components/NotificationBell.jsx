import { useCallback, useEffect, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { Bell, BellOff, CheckCheck } from 'lucide-react';
import { notificationsApi } from '../api/services';

const POLL_MS = 60_000;

const timeAgo = (iso) => {
  const seconds = Math.max(0, (Date.now() - new Date(iso).getTime()) / 1000);
  if (seconds < 60) return 'Just now';
  const minutes = Math.floor(seconds / 60);
  if (minutes < 60) return `${minutes} min ago`;
  const hours = Math.floor(minutes / 60);
  if (hours < 24) return `${hours} h ago`;
  const days = Math.floor(hours / 24);
  if (days === 1) return 'Yesterday';
  if (days < 7) return `${days} days ago`;
  return new Date(iso).toLocaleDateString(undefined, { day: 'numeric', month: 'short' });
};

/** Bell with the unread count; opens a panel listing the latest notifications. */
export default function NotificationBell() {
  const [open, setOpen] = useState(false);
  const [unread, setUnread] = useState(0);
  const [items, setItems] = useState(null);
  const wrapRef = useRef(null);
  const navigate = useNavigate();

  const refreshCount = useCallback(() => {
    notificationsApi.unreadCount().then((r) => setUnread(r.data.data ?? 0)).catch(() => {});
  }, []);

  // Count on load, every minute, and whenever the tab comes back into focus.
  useEffect(() => {
    refreshCount();
    const timer = setInterval(refreshCount, POLL_MS);
    window.addEventListener('focus', refreshCount);
    return () => { clearInterval(timer); window.removeEventListener('focus', refreshCount); };
  }, [refreshCount]);

  const toggle = () => {
    if (open) { setOpen(false); return; }
    setOpen(true);
    notificationsApi.list().then((r) => {
      setItems(r.data.data.items);
      setUnread(r.data.data.unreadCount);
    }).catch(() => setItems([]));
  };

  // Close on outside click or Escape.
  useEffect(() => {
    if (!open) return undefined;
    const onDown = (e) => { if (!wrapRef.current?.contains(e.target)) setOpen(false); };
    const onKey = (e) => { if (e.key === 'Escape') setOpen(false); };
    document.addEventListener('mousedown', onDown);
    document.addEventListener('keydown', onKey);
    return () => { document.removeEventListener('mousedown', onDown); document.removeEventListener('keydown', onKey); };
  }, [open]);

  const openItem = async (n) => {
    if (!n.isRead) {
      setItems((list) => list.map((x) => (x.id === n.id ? { ...x, isRead: true } : x)));
      setUnread((c) => Math.max(0, c - 1));
      // Wait for the server so the next page's bell doesn't count it again.
      await notificationsApi.markRead(n.id).catch(() => {});
    }
    setOpen(false);
    if (n.link) navigate(n.link);
  };

  const markAll = () => {
    setItems((list) => list?.map((x) => ({ ...x, isRead: true })));
    setUnread(0);
    notificationsApi.markAllRead().catch(refreshCount);
  };

  const label = unread > 0 ? `Notifications, ${unread} unread` : 'Notifications';

  return (
    <div className="notif-wrap" ref={wrapRef}>
      <button type="button" className="icon-btn notif-bell" onClick={toggle} aria-label={label} title="Notifications"
        aria-haspopup="dialog" aria-expanded={open}>
        <Bell size={18} />
        {unread > 0 && <span className="notif-count" aria-hidden="true">{unread > 99 ? '99+' : unread}</span>}
      </button>

      {open && (
        <div className="notif-panel" role="dialog" aria-label="Notifications">
          <div className="notif-head">
            <span className="notif-heading">Notifications</span>
            {unread > 0 && (
              <button type="button" className="btn btn-sm btn-ghost" onClick={markAll}><CheckCheck size={15} /> Mark all as read</button>
            )}
          </div>
          <div className="notif-list">
            {items === null ? (
              <div className="notif-empty"><span className="spinner" /></div>
            ) : items.length === 0 ? (
              <div className="notif-empty">
                <BellOff size={22} />
                <span>You're all caught up.</span>
              </div>
            ) : items.map((n) => (
              <button key={n.id} type="button" className={`notif-item${n.isRead ? '' : ' is-unread'}`} onClick={() => openItem(n)}>
                <span className="notif-dot" aria-hidden="true" />
                <span className="notif-body">
                  <span className="notif-title">{n.title}{!n.isRead && <span className="sr-only"> (unread)</span>}</span>
                  <span className="notif-text">{n.message}</span>
                  <span className="notif-time">{timeAgo(n.createdAt)}</span>
                </span>
              </button>
            ))}
          </div>
        </div>
      )}
    </div>
  );
}
