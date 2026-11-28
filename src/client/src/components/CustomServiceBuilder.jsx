import { useEffect, useMemo, useState } from 'react';
import { bookingsApi } from '../api/services';
import Combobox from './Combobox';
import { ChevronLeft, Trash2, Wrench } from 'lucide-react';
import { LABOR_OPTIONS, fmtMinutes, money, moneyRange } from '../lib/custom';

/**
 * Lets a customer describe a one-off job, pick parts from stock and the labor time.
 * The price is parts plus the assigned employee's labor, so the quote is a range until someone is chosen.
 */
export default function CustomServiceBuilder({ value, onChange, onContinue, onBack, onQuote }) {
  const [catalogue, setCatalogue] = useState(null);
  const [quote, setQuote] = useState(null);
  const [quoteError, setQuoteError] = useState('');

  useEffect(() => {
    bookingsApi.getCustomParts().then((r) => setCatalogue(r.data.data || [])).catch(() => setCatalogue([]));
  }, []);

  // Re-price whenever the parts or labor time change (debounced while typing quantities).
  const quoteKey = JSON.stringify([value.laborMinutes, value.parts]);
  useEffect(() => {
    const timer = setTimeout(() => {
      bookingsApi.quoteCustom({ laborMinutes: value.laborMinutes, parts: value.parts })
        .then((r) => { setQuote(r.data.data); setQuoteError(''); onQuote?.(r.data.data); })
        .catch((err) => { setQuote(null); onQuote?.(null); setQuoteError(err.response?.data?.message || 'The price could not be worked out.'); });
    }, 250);
    return () => clearTimeout(timer);
  }, [quoteKey]); // eslint-disable-line react-hooks/exhaustive-deps

  const byId = useMemo(() => Object.fromEntries((catalogue ?? []).map((p) => [p.id, p])), [catalogue]);
  const addOptions = useMemo(() => (catalogue ?? [])
    .filter((p) => !value.parts.some((x) => x.inventoryItemId === p.id))
    .map((p) => ({ value: p.id, label: p.itemName, hint: `${money(p.unitPrice)} / ${p.unit}` })),
  [catalogue, value.parts]);

  const set = (patch) => onChange({ ...value, ...patch });
  const addPart = (id) => id && set({ parts: [...value.parts, { inventoryItemId: Number(id), quantity: 1 }] });
  const setQty = (id, quantity) => set({ parts: value.parts.map((p) => (p.inventoryItemId === id ? { ...p, quantity } : p)) });
  const removePart = (id) => set({ parts: value.parts.filter((p) => p.inventoryItemId !== id) });

  const description = value.description.trim();
  const qtyProblem = value.parts.find((p) => {
    const max = byId[p.inventoryItemId]?.available ?? 0;
    return !Number.isInteger(p.quantity) || p.quantity < 1 || p.quantity > Math.min(max, 100);
  });
  const ready = description.length >= 5 && !qtyProblem && quote && !quoteError;

  return (
    <div className="dashboard-grid" style={{ alignItems: 'start' }}>
      <div className="card">
        <div className="card-header">
          <div>
            <h2 className="card-title">Build a custom service</h2>
            <p className="card-subtitle">Tell us what your car needs and we'll price it for you.</p>
          </div>
        </div>

        <div className="form-group">
          <label className="form-label" htmlFor="custom-desc">What should we do?</label>
          <textarea id="custom-desc" className="form-control" rows={3} maxLength={500} value={value.description}
            placeholder="e.g. Replace the front brake pads and top up brake fluid"
            onChange={(e) => set({ description: e.target.value })} />
          {value.description.length > 0 && description.length < 5 && <p className="form-hint">A few more words, please.</p>}
        </div>

        <div className="form-group">
          <label className="form-label" htmlFor="custom-labor">Labor time</label>
          <select id="custom-labor" className="form-control" value={value.laborMinutes}
            onChange={(e) => set({ laborMinutes: Number(e.target.value) })}>
            {LABOR_OPTIONS.map((m) => <option key={m} value={m}>{fmtMinutes(m)}</option>)}
          </select>
          <p className="form-hint">How long your appointment is reserved for.</p>
        </div>

        <div className="form-group">
          <label className="form-label" htmlFor="custom-add-part">Parts and supplies (optional)</label>
          {catalogue === null ? <p className="form-hint">Loading parts…</p> : catalogue.length === 0 ? (
            <p className="form-hint">No parts are available right now. Describe what you need and we'll take care of it.</p>
          ) : (
            <Combobox id="custom-add-part" options={addOptions} value="" onChange={addPart}
              placeholder="Search parts to add…" emptyText="No more parts match" />
          )}
        </div>

        {value.parts.length > 0 && (
          <div className="part-rows" aria-label="Chosen parts">
            {value.parts.map((p) => {
              const item = byId[p.inventoryItemId];
              if (!item) return null;
              const over = p.quantity > item.available;
              return (
                <div key={p.inventoryItemId} className="part-row">
                  <div>
                    <div className="cell-strong">{item.itemName}</div>
                    <div className="cell-sub" style={over ? { color: 'var(--danger)' } : undefined}>
                      {money(item.unitPrice)} / {item.unit}{over ? `, only ${item.available} available` : ''}
                    </div>
                  </div>
                  <input type="number" className="form-control" min={1} max={Math.min(item.available, 100)} value={p.quantity}
                    aria-label={`Quantity of ${item.itemName}`}
                    onChange={(e) => setQty(p.inventoryItemId, e.target.value === '' ? 0 : Number(e.target.value))} />
                  <span className="part-row-price">{money(item.unitPrice * (p.quantity || 0))}</span>
                  <button type="button" className="btn btn-sm btn-ghost btn-icon" onClick={() => removePart(p.inventoryItemId)}
                    aria-label={`Remove ${item.itemName}`} title="Remove"><Trash2 size={14} /></button>
                </div>
              );
            })}
          </div>
        )}
      </div>

      <div className="card">
        <div className="card-header">
          <div>
            <h2 className="card-title">Estimated price</h2>
            <p className="card-subtitle">Labor varies by technician. You'll see the exact price when you choose one.</p>
          </div>
        </div>
        {quoteError ? <div className="alert alert-danger"><Wrench size={16} /><span>{quoteError}</span></div> : (
          <div className="quote-box" aria-live="polite">
            <div className="quote-line"><span>Parts</span><strong>{quote ? money(quote.partsCost) : '…'}</strong></div>
            <div className="quote-line">
              <span>Labor, {fmtMinutes(value.laborMinutes)}</span>
              <strong>{quote ? moneyRange(quote.minLaborCost, quote.maxLaborCost) : '…'}</strong>
            </div>
            <div className="quote-line quote-total">
              <span>Total</span><strong>{quote ? moneyRange(quote.minTotal, quote.maxTotal) : '…'}</strong>
            </div>
          </div>
        )}
        <div className="row" style={{ marginTop: 18 }}>
          <button className="btn btn-secondary" onClick={onBack}><ChevronLeft size={15} /> Services</button>
          <span className="spacer" />
          <button className="btn btn-primary" disabled={!ready} onClick={onContinue}>Choose a date</button>
        </div>
      </div>
    </div>
  );
}
