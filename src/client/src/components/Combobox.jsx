import { useEffect, useId, useLayoutEffect, useMemo, useRef, useState } from 'react';
import { createPortal } from 'react-dom';
import { ChevronDown } from 'lucide-react';

/**
 * Text input with a filterable dropdown.
 *
 * options:   [{ value, label, hint? }]
 * value:     selected option value, or free text when `creatable`
 * onChange:  (value, option | null) => void
 * creatable: allow values that aren't in the list (the typed text becomes the value)
 * onCreate:  optional (text) => void, called instead of onChange for new text
 */
export default function Combobox({
  options,
  value,
  onChange,
  onCreate,
  placeholder = 'Type to search…',
  creatable = false,
  emptyText = 'No matches',
  id,
  required,
  disabled,
  autoFocus,
  maxHeight = 260,
}) {
  const generatedId = useId();
  const inputId = id ?? `combo-${generatedId}`;
  const listId = `${inputId}-list`;

  const selected = options.find((o) => String(o.value) === String(value)) ?? null;
  const displayText = selected ? selected.label : (creatable ? (value ?? '') : '');

  const [open, setOpen] = useState(false);
  const [query, setQuery] = useState(displayText);
  const [typing, setTyping] = useState(false);   // true once the user has typed since opening
  const [active, setActive] = useState(0);
  const [rect, setRect] = useState(null);
  const inputRef = useRef(null);
  const listRef = useRef(null);

  // Keep the visible text in sync when the value changes from outside.
  useEffect(() => { if (!open) setQuery(displayText); }, [displayText, open]);

  const filtered = useMemo(() => {
    const q = typing ? query.trim().toLowerCase() : '';
    if (!q) return options;
    return options.filter((o) =>
      o.label.toLowerCase().includes(q) || (o.hint && String(o.hint).toLowerCase().includes(q)));
  }, [options, query, typing]);

  const trimmed = query.trim();
  const showCreate = creatable && typing && trimmed.length > 0
    && !options.some((o) => o.label.toLowerCase() === trimmed.toLowerCase());
  const items = showCreate ? [...filtered, { value: trimmed, label: trimmed, create: true }] : filtered;

  // Position the floating list under (or above) the input.
  const measure = () => {
    const r = inputRef.current?.getBoundingClientRect();
    if (!r) return;
    const below = window.innerHeight - r.bottom - 12;
    const above = r.top - 12;
    const placeAbove = below < Math.min(maxHeight, 160) && above > below;
    setRect({
      left: r.left,
      width: r.width,
      top: placeAbove ? undefined : r.bottom + 4,
      bottom: placeAbove ? window.innerHeight - r.top + 4 : undefined,
      maxHeight: Math.min(maxHeight, placeAbove ? above : below),
    });
  };
  useLayoutEffect(() => {
    if (!open) return;
    measure();
    window.addEventListener('resize', measure);
    window.addEventListener('scroll', measure, true);
    return () => {
      window.removeEventListener('resize', measure);
      window.removeEventListener('scroll', measure, true);
    };
  }, [open]); // eslint-disable-line react-hooks/exhaustive-deps

  // Keep the highlighted option in view.
  useEffect(() => {
    listRef.current?.querySelector(`[data-index="${active}"]`)?.scrollIntoView({ block: 'nearest' });
  }, [active, open]);

  const openList = () => {
    if (disabled) return;
    const index = selected ? options.indexOf(selected) : 0;
    setActive(Math.max(0, index));
    setTyping(false);
    setOpen(true);
  };

  const close = () => { setOpen(false); setTyping(false); };

  const choose = (item) => {
    if (item.create) {
      if (onCreate) onCreate(item.value);
      else onChange(item.value, null);
      setQuery(item.value);
    } else {
      onChange(item.value, item);
      setQuery(item.label);
    }
    close();
  };

  const handleBlur = () => {
    if (!open) return;
    if (creatable && typing) {
      const exact = options.find((o) => o.label.toLowerCase() === trimmed.toLowerCase());
      if (exact) onChange(exact.value, exact);
      else if (trimmed !== (value ?? '')) {
        if (onCreate && trimmed) onCreate(trimmed);
        else onChange(trimmed, null);
      }
    } else {
      setQuery(displayText);
    }
    close();
  };

  const handleKeyDown = (e) => {
    if (e.key === 'ArrowDown') {
      e.preventDefault();
      if (!open) openList();
      else setActive((i) => Math.min(items.length - 1, i + 1));
    } else if (e.key === 'ArrowUp') {
      e.preventDefault();
      setActive((i) => Math.max(0, i - 1));
    } else if (e.key === 'Enter') {
      if (open && items[active]) { e.preventDefault(); choose(items[active]); }
    } else if (e.key === 'Escape') {
      if (open) { e.preventDefault(); setQuery(displayText); close(); }
    }
  };

  return (
    <div className="combobox">
      <input
        ref={inputRef}
        id={inputId}
        className="form-control"
        role="combobox"
        aria-expanded={open}
        aria-controls={listId}
        aria-autocomplete="list"
        aria-activedescendant={open && items[active] ? `${listId}-${active}` : undefined}
        autoComplete="off"
        value={query}
        placeholder={placeholder}
        required={required}
        disabled={disabled}
        autoFocus={autoFocus}
        onFocus={(e) => { e.target.select(); openList(); }}
        onClick={() => { if (!open) openList(); }}
        onChange={(e) => {
          setQuery(e.target.value);
          setTyping(true);
          setActive(0);
          if (!open) setOpen(true);
        }}
        onBlur={handleBlur}
        onKeyDown={handleKeyDown}
      />
      <button
        type="button"
        className="combobox-caret"
        tabIndex={-1}
        aria-label="Show options"
        disabled={disabled}
        onMouseDown={(e) => {
          e.preventDefault();
          if (open) close();
          else { inputRef.current?.focus(); openList(); }
        }}
      >
        <ChevronDown size={15} />
      </button>

      {open && rect && createPortal(
        <div
          ref={listRef}
          id={listId}
          role="listbox"
          className="combobox-list"
          style={{ left: rect.left, width: rect.width, top: rect.top, bottom: rect.bottom, maxHeight: rect.maxHeight }}
        >
          {items.length === 0 && <div className="combobox-empty">{emptyText}</div>}
          {items.map((item, i) => (
            <div
              key={item.create ? '__create' : item.value}
              id={`${listId}-${i}`}
              data-index={i}
              role="option"
              aria-selected={!item.create && String(item.value) === String(value)}
              className={[
                'combobox-option',
                i === active ? 'is-active' : '',
                !item.create && String(item.value) === String(value) ? 'is-selected' : '',
                item.create ? 'is-create' : '',
              ].filter(Boolean).join(' ')}
              onMouseDown={(e) => { e.preventDefault(); choose(item); }}
              onMouseEnter={() => setActive(i)}
            >
              <span className="combobox-option-label">{item.create ? `Add “${item.label}”` : item.label}</span>
              {item.hint && <span className="combobox-option-hint">{item.hint}</span>}
            </div>
          ))}
        </div>,
        document.body,
      )}
    </div>
  );
}
