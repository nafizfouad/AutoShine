import { useEffect, useState } from 'react';
import AppLayout from '../components/AppLayout';
import { PageLoader, EmptyState, ConfirmModal, Modal } from '../components/UI';
import Combobox from '../components/Combobox';
import { packagesApi, inventoryApi } from '../api/services';
import { Plus, Pencil, Clock, Package as PackageIcon, X, EyeOff, Eye } from 'lucide-react';
import toast from 'react-hot-toast';

const EMPTY_FORM = { name: '', description: '', price: '', estimatedDurationMinutes: '', isActive: true, items: [] };

const toPayload = (form) => ({
  ...form,
  price: Number(form.price),
  estimatedDurationMinutes: Number(form.estimatedDurationMinutes),
  items: form.items.filter((i) => i.inventoryItemId).map((i) => ({ inventoryItemId: Number(i.inventoryItemId), quantityRequired: Number(i.quantityRequired) })),
});

export default function PackagesPage() {
  const [packages, setPackages] = useState([]);
  const [inventory, setInventory] = useState([]);
  const [loading, setLoading] = useState(true);
  const [modal, setModal] = useState(null);
  const [form, setForm] = useState(EMPTY_FORM);
  const [editId, setEditId] = useState(null);
  const [saving, setSaving] = useState(false);
  const [deactivateTarget, setDeactivateTarget] = useState(null);
  const [busy, setBusy] = useState(false);

  const load = async () => {
    setLoading(true);
    try {
      const [pkgRes, invRes] = await Promise.all([packagesApi.getAll(false), inventoryApi.getAll({ page: 1, pageSize: 1000 })]);
      setPackages(pkgRes.data.data || []);
      setInventory(invRes.data.data.items || []);
    } catch { toast.error('Packages could not be loaded.'); }
    finally { setLoading(false); }
  };

  useEffect(() => { load(); }, []);

  const set = (k) => (e) => setForm((f) => ({ ...f, [k]: e.target.value }));
  const addItem = () => setForm((f) => ({ ...f, items: [...f.items, { inventoryItemId: '', quantityRequired: 1 }] }));
  const removeItem = (i) => setForm((f) => ({ ...f, items: f.items.filter((_, idx) => idx !== i) }));
  const setItem = (i, k, v) => setForm((f) => ({ ...f, items: f.items.map((it, idx) => (idx === i ? { ...it, [k]: v } : it)) }));

  // Each row offers the items not already used in another row.
  const optionsFor = (rowIndex) => {
    const taken = new Set(form.items.filter((_, i) => i !== rowIndex).map((i) => String(i.inventoryItemId)));
    return inventory
      .filter((inv) => !taken.has(String(inv.id)))
      .map((inv) => ({ value: inv.id, label: inv.itemName, hint: `${inv.currentStock} ${inv.unit}` }));
  };
  const unitOf = (id) => inventory.find((inv) => String(inv.id) === String(id))?.unit;

  const openCreate = () => { setForm(EMPTY_FORM); setEditId(null); setModal('form'); };
  const openEdit = (pkg) => {
    setForm({
      name: pkg.name, description: pkg.description, price: pkg.price,
      estimatedDurationMinutes: pkg.estimatedDurationMinutes, isActive: pkg.isActive,
      items: pkg.items.map((i) => ({ inventoryItemId: i.inventoryItemId, quantityRequired: i.quantityRequired })),
    });
    setEditId(pkg.id);
    setModal('form');
  };

  const handleSave = async (e) => {
    e.preventDefault();
    if (form.items.some((i) => !i.inventoryItemId)) return toast.error('Choose an item for every supply row, or remove the empty row.');
    setSaving(true);
    try {
      if (editId) await packagesApi.update(editId, toPayload(form));
      else await packagesApi.create(toPayload(form));
      toast.success(editId ? 'Package saved.' : 'Package created.');
      setModal(null);
      load();
    } catch (err) {
      toast.error(err.response?.data?.message || 'The package could not be saved.');
    } finally { setSaving(false); }
  };

  const handleActivate = async (pkg) => {
    try {
      await packagesApi.update(pkg.id, toPayload({ ...pkg, isActive: true, items: pkg.items }));
      toast.success(`${pkg.name} is visible to customers again.`);
      load();
    } catch (err) { toast.error(err.response?.data?.message || 'The package could not be activated.'); }
  };

  const handleDeactivate = async () => {
    setBusy(true);
    try {
      await packagesApi.delete(deactivateTarget.id);
      toast.success(`${deactivateTarget.name} is hidden from customers.`);
      setDeactivateTarget(null);
      load();
    } catch (err) { toast.error(err.response?.data?.message || 'The package could not be deactivated.'); }
    finally { setBusy(false); }
  };

  return (
    <AppLayout title="Packages" actions={<button className="btn btn-primary" onClick={openCreate}><Plus size={16} /> New package</button>}>
      {loading ? <PageLoader /> : packages.length === 0
        ? <div className="card"><EmptyState icon={PackageIcon} title="No packages yet" message="Create the services customers can book."
            action={<button className="btn btn-primary" onClick={openCreate}><Plus size={16} /> New package</button>} /></div>
        : (
          <div className="package-grid">
            {packages.map((pkg) => (
              <article className={`package-card${pkg.isActive ? '' : ' is-inactive'}`} key={pkg.id}>
                <div className="package-head">
                  <div className="package-name">{pkg.name}</div>
                  {!pkg.isActive
                    ? <span className="badge badge-muted">Hidden</span>
                    : !pkg.isInStock && <span className="badge badge-danger">Out of stock</span>}
                </div>
                {pkg.description && <div className="package-desc">{pkg.description}</div>}
                <div className="package-meta">
                  <span className="package-price">${pkg.price.toFixed(2)}</span>
                  <span><Clock size={14} /> {pkg.estimatedDurationMinutes} min</span>
                </div>
                {pkg.items?.length > 0 && (
                  <div className="package-items">
                    {pkg.items.map((item) => (
                      <div key={item.inventoryItemId}><span>{item.itemName}</span><span>{item.quantityRequired} {item.unit}</span></div>
                    ))}
                  </div>
                )}
                <div className="package-actions">
                  <button className="btn btn-sm btn-secondary" onClick={() => openEdit(pkg)}><Pencil size={14} /> Edit</button>
                  {pkg.isActive
                    ? <button className="btn btn-sm btn-ghost" onClick={() => setDeactivateTarget(pkg)}><EyeOff size={14} /> Hide</button>
                    : <button className="btn btn-sm btn-ghost" onClick={() => handleActivate(pkg)}><Eye size={14} /> Show to customers</button>}
                </div>
              </article>
            ))}
          </div>
        )}

      {modal === 'form' && (
        <Modal title={editId ? 'Edit package' : 'New package'} onClose={() => setModal(null)} size="wide">
          <form onSubmit={handleSave}>
            <div className="form-group">
              <label className="form-label" htmlFor="pkg-name">Name</label>
              <input id="pkg-name" className="form-control" value={form.name} onChange={set('name')} required />
            </div>
            <div className="form-group">
              <label className="form-label" htmlFor="pkg-desc">Description</label>
              <textarea id="pkg-desc" className="form-control" value={form.description} onChange={set('description')} />
            </div>
            <div className="form-row">
              <div className="form-group">
                <label className="form-label" htmlFor="pkg-price">Price ($)</label>
                <input id="pkg-price" className="form-control" type="number" step="0.01" min="0" value={form.price} onChange={set('price')} required />
              </div>
              <div className="form-group">
                <label className="form-label" htmlFor="pkg-duration">Duration (minutes)</label>
                <input id="pkg-duration" className="form-control" type="number" min="1" max="1440" value={form.estimatedDurationMinutes} onChange={set('estimatedDurationMinutes')} required />
              </div>
            </div>

            <div className="form-group">
              <div className="row" style={{ marginBottom: 8 }}>
                <span className="form-label" style={{ marginBottom: 0 }}>Supplies used per job</span>
                <span className="spacer" />
                <button type="button" className="btn btn-sm btn-secondary" onClick={addItem} disabled={form.items.length >= inventory.length}>
                  <Plus size={14} /> Add supply
                </button>
              </div>
              {form.items.length === 0 && <p className="form-hint" style={{ marginTop: 0 }}>No supplies. Stock won't change when this service is completed.</p>}
              <div className="stack" style={{ gap: 8 }}>
                {form.items.map((item, i) => (
                  <div key={i} className="row" style={{ alignItems: 'center' }}>
                    <div style={{ flex: 1, minWidth: 0 }}>
                      <Combobox
                        options={optionsFor(i)}
                        value={item.inventoryItemId}
                        onChange={(v) => setItem(i, 'inventoryItemId', v)}
                        placeholder="Search inventory…"
                        emptyText="No matching items"
                        autoFocus={!item.inventoryItemId}
                      />
                    </div>
                    <input className="form-control" style={{ width: 84 }} type="number" min="1" aria-label="Quantity"
                      value={item.quantityRequired} onChange={(e) => setItem(i, 'quantityRequired', e.target.value)} />
                    <span className="dim" style={{ width: 72, fontSize: 14 }}>{unitOf(item.inventoryItemId) ?? ''}</span>
                    <button type="button" className="btn btn-sm btn-ghost btn-icon" onClick={() => removeItem(i)} aria-label="Remove supply"><X size={15} /></button>
                  </div>
                ))}
              </div>
            </div>

            <label className="check">
              <input type="checkbox" checked={form.isActive} onChange={(e) => setForm((f) => ({ ...f, isActive: e.target.checked }))} />
              Visible to customers
            </label>

            <div className="modal-footer">
              <button type="button" className="btn btn-secondary" onClick={() => setModal(null)}>Cancel</button>
              <button type="submit" className="btn btn-primary" disabled={saving}>{saving ? 'Saving…' : editId ? 'Save package' : 'Create package'}</button>
            </div>
          </form>
        </Modal>
      )}

      {deactivateTarget && (
        <ConfirmModal title={`Hide ${deactivateTarget.name}?`}
          message="Customers won't see or book it. Existing bookings stay as they are, and you can show it again at any time."
          confirmLabel="Hide package" busyLabel="Hiding…"
          onConfirm={handleDeactivate} onCancel={() => setDeactivateTarget(null)} loading={busy} />
      )}
    </AppLayout>
  );
}
