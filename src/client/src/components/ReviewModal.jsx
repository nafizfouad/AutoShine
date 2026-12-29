import { useState, useEffect } from 'react';
import { reviewsApi } from '../api/services';
import toast from 'react-hot-toast';
import { Star } from 'lucide-react';
import { Modal, PageLoader } from './UI';

const LABELS = ['', 'Poor', 'Fair', 'Good', 'Very good', 'Excellent'];

function StarPicker({ value, onChange }) {
  const [hovered, setHovered] = useState(0);
  const shown = hovered || value;
  return (
    <div className="row" style={{ gap: 12 }}>
      <div className="stars" role="radiogroup" aria-label="Rating">
        {[1, 2, 3, 4, 5].map((n) => (
          <button
            key={n}
            type="button"
            role="radio"
            aria-checked={value === n}
            aria-label={`${n} star${n === 1 ? '' : 's'}`}
            className={`star-btn${n <= shown ? ' filled' : ''}`}
            onMouseEnter={() => setHovered(n)}
            onMouseLeave={() => setHovered(0)}
            onClick={() => onChange(n)}
          >
            <Star size={26} fill={n <= shown ? 'currentColor' : 'none'} strokeWidth={1.6} />
          </button>
        ))}
      </div>
      <span className="muted" style={{ fontSize: 14.5 }}>{LABELS[shown]}</span>
    </div>
  );
}

export default function ReviewModal({ booking, onClose, onSubmitted }) {
  const [rating, setRating] = useState(5);
  const [comment, setComment] = useState('');
  const [loading, setLoading] = useState(false);
  const [existingReview, setExistingReview] = useState(null);
  const [checking, setChecking] = useState(true);

  useEffect(() => {
    reviewsApi.getByBooking(booking.id)
      .then((res) => setExistingReview(res.data.data))
      .catch(() => setExistingReview(null))
      .finally(() => setChecking(false));
  }, [booking.id]);

  const handleSubmit = async (e) => {
    e.preventDefault();
    setLoading(true);
    try {
      await reviewsApi.create({ bookingId: booking.id, rating, comment });
      toast.success('Thanks, your review was posted.');
      onSubmitted?.();
      onClose();
    } catch (err) {
      toast.error(err.response?.data?.message || 'The review could not be posted.');
    } finally {
      setLoading(false);
    }
  };

  return (
    <Modal title="Rate your service" subtitle={`${booking.packageName} with ${booking.employeeName || 'our team'}`} onClose={onClose}>
      {checking ? <PageLoader text="Checking…" /> : existingReview ? (
        <>
          <div className="alert alert-success">You've already reviewed this booking.</div>
          <div className="stars">
            {[1, 2, 3, 4, 5].map((n) => (
              <Star key={n} size={20} className={`star-btn${n <= existingReview.rating ? ' filled' : ''}`}
                fill={n <= existingReview.rating ? 'currentColor' : 'none'} />
            ))}
          </div>
          {existingReview.comment && <p className="muted" style={{ marginTop: 10 }}>{existingReview.comment}</p>}
          <div className="modal-footer"><button className="btn btn-secondary" onClick={onClose}>Close</button></div>
        </>
      ) : (
        <form onSubmit={handleSubmit}>
          <div className="form-group">
            <span className="form-label">Your rating</span>
            <StarPicker value={rating} onChange={setRating} />
          </div>
          <div className="form-group">
            <label className="form-label" htmlFor="review-comment">Comment (optional)</label>
            <textarea id="review-comment" className="form-control" maxLength={1000} rows={4}
              placeholder="What went well, or what could be better?" value={comment} onChange={(e) => setComment(e.target.value)} />
          </div>
          <div className="modal-footer">
            <button type="button" className="btn btn-secondary" onClick={onClose}>Cancel</button>
            <button type="submit" className="btn btn-primary" disabled={loading || !rating}>{loading ? 'Posting…' : 'Post review'}</button>
          </div>
        </form>
      )}
    </Modal>
  );
}
