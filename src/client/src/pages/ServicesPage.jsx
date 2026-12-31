import { useState, useEffect } from 'react';
import { useNavigate } from 'react-router-dom';
import AppLayout from '../components/AppLayout';
import { packagesApi } from '../api/services';
import { Clock, Sparkles, CalendarPlus, Wrench } from 'lucide-react';
import { PageLoader, EmptyState } from '../components/UI';
import toast from 'react-hot-toast';

export default function ServicesPage() {
  const [packages, setPackages] = useState(null);
  const navigate = useNavigate();

  useEffect(() => {
    packagesApi.getAll(true)
      .then((r) => setPackages(r.data.data || []))
      .catch(() => { setPackages([]); toast.error('Services could not be loaded.'); });
  }, []);

  return (
    <AppLayout title="Services" actions={<button className="btn btn-primary" onClick={() => navigate('/book')}><CalendarPlus size={16} /> Book a service</button>}>
      {packages === null ? <PageLoader /> : packages.length === 0 ? (
        <div className="card">
          <EmptyState icon={Sparkles} title="No services to book yet" message="No services are available right now. Please check back soon." />
        </div>
      ) : (
        <div className="package-grid">
          {packages.map((pkg) => (
            <article key={pkg.id} className="package-card">
              <div className="package-head">
                <h2 className="package-name">{pkg.name}</h2>
                {!pkg.isInStock && <span className="badge badge-muted">Unavailable</span>}
              </div>
              {pkg.description && <p className="package-desc">{pkg.description}</p>}
              <div className="package-meta">
                <span className="package-price">${pkg.price.toFixed(2)}</span>
                <span><Clock size={14} /> {pkg.estimatedDurationMinutes} min</span>
              </div>
              <div className="package-actions">
                <button className="btn btn-primary btn-sm" disabled={!pkg.isInStock}
                  onClick={() => navigate(`/book?serviceId=${pkg.id}`)}>
                  {pkg.isInStock ? 'Book this' : 'Temporarily unavailable'}
                </button>
              </div>
            </article>
          ))}
          <article className="package-card custom-card">
            <div className="package-head">
              <h2 className="package-name">Custom service</h2>
              <Wrench size={18} style={{ color: 'var(--primary-light)' }} />
            </div>
            <p className="package-desc">
              Need something that isn't listed? Describe the job, add any parts you'd like, and we'll price it
              as parts plus labor.
            </p>
            <div className="package-actions">
              <button className="btn btn-secondary btn-sm" onClick={() => navigate('/book?custom=1')}>Build a custom service</button>
            </div>
          </article>
        </div>
      )}
    </AppLayout>
  );
}
