import { useEffect, useState } from 'react';
import AppLayout from '../components/AppLayout';
import { PageLoader, EmptyState, Pagination, ConfirmModal, Modal, RoleBadge } from '../components/UI';
import { usersApi } from '../api/services';
import { useAuth } from '../context/AuthContext';
import { Plus, Search, Pencil, UserX, Users } from 'lucide-react';
import toast from 'react-hot-toast';

const ROLES = ['Admin', 'Employee', 'Customer'];
const EMPTY_FORM = { firstName: '', lastName: '', email: '', password: '', phone: '', role: 'Employee', isActive: true, hourlyRate: '' };
const rateValue = (form) => (form.role === 'Employee' && form.hourlyRate !== '' ? Number(form.hourlyRate) : null);

export default function UsersPage() {
  const { user: currentUser } = useAuth();
  const [users, setUsers] = useState([]);
  const [loading, setLoading] = useState(true);
  const [page, setPage] = useState(1);
  const [totalPages, setTotalPages] = useState(1);
  const [searchInput, setSearchInput] = useState('');
  const [search, setSearch] = useState('');
  const [roleFilter, setRoleFilter] = useState('');
  const [modal, setModal] = useState(null); // null | 'create' | 'edit'
  const [editUser, setEditUser] = useState(null);
  const [form, setForm] = useState(EMPTY_FORM);
  const [saving, setSaving] = useState(false);
  const [deactivateTarget, setDeactivateTarget] = useState(null);
  const [deactivating, setDeactivating] = useState(false);

  // Search as you type, without a request on every keystroke.
  useEffect(() => {
    const t = setTimeout(() => { setSearch(searchInput.trim()); setPage(1); }, 300);
    return () => clearTimeout(t);
  }, [searchInput]);

  const load = async (p = page) => {
    setLoading(true);
    try {
      const res = await usersApi.getAll({ page: p, pageSize: 15, ...(roleFilter ? { role: roleFilter } : {}), ...(search ? { search } : {}) });
      setUsers(res.data.data.items || []);
      setTotalPages(res.data.data.totalPages || 1);
    } catch { toast.error('Users could not be loaded.'); }
    finally { setLoading(false); }
  };

  useEffect(() => { load(page); }, [page, roleFilter, search]);

  const set = (k) => (e) => setForm((f) => ({ ...f, [k]: e.target.value }));
  const isSelf = editUser?.id === currentUser?.userId;

  const openCreate = () => { setForm({ ...EMPTY_FORM, role: roleFilter || 'Employee' }); setEditUser(null); setModal('create'); };
  const openEdit = (u) => {
    setForm({ firstName: u.firstName, lastName: u.lastName, email: u.email, password: '', phone: u.phone || '', role: u.role, isActive: u.isActive, hourlyRate: u.hourlyRate != null ? String(u.hourlyRate) : '' });
    setEditUser(u);
    setModal('edit');
  };

  const handleSave = async (e) => {
    e.preventDefault();
    setSaving(true);
    try {
      if (modal === 'create') {
        await usersApi.create({ ...form, hourlyRate: rateValue(form) });
        toast.success(`${form.firstName} ${form.lastName} added.`);
      } else {
        await usersApi.update(editUser.id, {
          firstName: form.firstName, lastName: form.lastName, email: form.email,
          phone: form.phone, role: form.role, isActive: form.isActive, hourlyRate: rateValue(form),
        });
        toast.success('User saved.');
      }
      setModal(null);
      load(page);
    } catch (err) {
      toast.error(err.response?.data?.message || 'The user could not be saved.');
    } finally { setSaving(false); }
  };

  const handleDeactivate = async () => {
    setDeactivating(true);
    try {
      await usersApi.delete(deactivateTarget.id);
      toast.success(`${deactivateTarget.firstName} ${deactivateTarget.lastName} can no longer sign in.`);
      setDeactivateTarget(null);
      load(page);
    } catch (err) {
      toast.error(err.response?.data?.message || 'The user could not be deactivated.');
    } finally { setDeactivating(false); }
  };

  return (
    <AppLayout title="Users" actions={<button className="btn btn-primary" onClick={openCreate}><Plus size={16} /> Add user</button>}>
      <div className="card card-flush">
        <div className="card-header">
          <div className="segmented" role="group" aria-label="Filter by role">
            {['', ...ROLES].map((r) => (
              <button key={r} className={roleFilter === r ? 'is-active' : ''} onClick={() => { setRoleFilter(r); setPage(1); }}>
                {r ? `${r}s` : 'Everyone'}
              </button>
            ))}
          </div>
          <div className="input-icon" style={{ width: 280, maxWidth: '100%' }}>
            <Search size={16} />
            <input className="form-control" type="search" placeholder="Search by name or email" aria-label="Search users"
              value={searchInput} onChange={(e) => setSearchInput(e.target.value)} />
          </div>
        </div>

        <div style={{ paddingBottom: 16 }}>
          {loading ? <PageLoader /> : users.length === 0
            ? <EmptyState icon={Users} title={search ? `No one matches “${search}”` : 'No users here yet'}
                message={search ? 'Check the spelling or search by email address.' : undefined} />
            : (
              <div className="table-wrapper" style={{ margin: 0 }}>
                <table>
                  <thead><tr><th>Name</th><th>Email</th><th>Phone</th><th>Role</th><th>Status</th><th><span className="sr-only">Actions</span></th></tr></thead>
                  <tbody>
                    {users.map((u) => (
                      <tr key={u.id} style={u.isActive ? undefined : { opacity: 0.65 }}>
                        <td className="cell-strong">{u.firstName} {u.lastName}{u.id === currentUser?.userId && <span className="cell-sub"> (you)</span>}</td>
                        <td className="cell-muted">{u.email}</td>
                        <td className="cell-muted">{u.phone || '—'}</td>
                        <td><RoleBadge role={u.role} /></td>
                        <td>{u.isActive
                          ? <span className="badge badge-dot badge-success">Active</span>
                          : <span className="badge badge-dot badge-muted">Deactivated</span>}</td>
                        <td>
                          <div className="row-actions">
                            <button className="btn btn-sm btn-ghost btn-icon" onClick={() => openEdit(u)} aria-label={`Edit ${u.firstName}`} title="Edit"><Pencil size={14} /></button>
                            {u.isActive && u.id !== currentUser?.userId && (
                              <button className="btn btn-sm btn-ghost btn-icon" onClick={() => setDeactivateTarget(u)} aria-label={`Deactivate ${u.firstName}`} title="Deactivate"><UserX size={15} /></button>
                            )}
                          </div>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          <Pagination page={page} totalPages={totalPages} onChange={setPage} />
        </div>
      </div>

      {modal && (
        <Modal title={modal === 'create' ? 'Add user' : `Edit ${editUser.firstName} ${editUser.lastName}`} onClose={() => setModal(null)}>
          <form onSubmit={handleSave}>
            <div className="form-row">
              <div className="form-group"><label className="form-label" htmlFor="u-first">First name</label><input id="u-first" className="form-control" value={form.firstName} onChange={set('firstName')} required /></div>
              <div className="form-group"><label className="form-label" htmlFor="u-last">Last name</label><input id="u-last" className="form-control" value={form.lastName} onChange={set('lastName')} required /></div>
            </div>
            <div className="form-group"><label className="form-label" htmlFor="u-email">Email</label><input id="u-email" className="form-control" type="email" value={form.email} onChange={set('email')} required /></div>
            <div className="form-group"><label className="form-label" htmlFor="u-phone">Phone</label><input id="u-phone" className="form-control" value={form.phone} onChange={set('phone')} required={modal === 'create'} /></div>
            {modal === 'create' && (
              <div className="form-group">
                <label className="form-label" htmlFor="u-pass">Password</label>
                <input id="u-pass" className="form-control" type="password" value={form.password} onChange={set('password')} required minLength={8} />
                <p className="form-hint">At least 8 characters. They can change it from their profile.</p>
              </div>
            )}
            <div className="form-group">
              <span className="form-label">Role</span>
              <div className="segmented" role="radiogroup" aria-label="Role">
                {ROLES.map((r) => (
                  <button type="button" key={r} role="radio" aria-checked={form.role === r}
                    className={form.role === r ? 'is-active' : ''} disabled={modal === 'edit' && isSelf}
                    onClick={() => setForm((f) => ({ ...f, role: r }))}>{r}</button>
                ))}
              </div>
              {modal === 'edit' && isSelf && <p className="form-hint">You can't change your own role.</p>}
            </div>
            {form.role === 'Employee' && (
              <div className="form-group">
                <label className="form-label" htmlFor="u-rate">Labor rate per hour (optional)</label>
                <input id="u-rate" className="form-control" type="number" min="0" step="0.01" inputMode="decimal"
                  placeholder="Shop default" value={form.hourlyRate} onChange={set('hourlyRate')} />
                <p className="form-hint">Charged for custom services this employee carries out.</p>
              </div>
            )}
            {modal === 'edit' && (
              <label className="check">
                <input type="checkbox" checked={form.isActive} disabled={isSelf}
                  onChange={(e) => setForm((f) => ({ ...f, isActive: e.target.checked }))} />
                Can sign in
              </label>
            )}
            <div className="modal-footer">
              <button type="button" className="btn btn-secondary" onClick={() => setModal(null)}>Cancel</button>
              <button type="submit" className="btn btn-primary" disabled={saving}>{saving ? 'Saving…' : modal === 'create' ? 'Add user' : 'Save user'}</button>
            </div>
          </form>
        </Modal>
      )}

      {deactivateTarget && (
        <ConfirmModal title={`Deactivate ${deactivateTarget.firstName} ${deactivateTarget.lastName}?`}
          message="They're signed out and can't sign in again until you re-activate them. Their bookings and history are kept."
          confirmLabel="Deactivate" busyLabel="Deactivating…"
          onConfirm={handleDeactivate} onCancel={() => setDeactivateTarget(null)} loading={deactivating} />
      )}
    </AppLayout>
  );
}
