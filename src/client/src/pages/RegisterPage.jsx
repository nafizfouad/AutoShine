import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { authApi } from '../api/services';
import { useAuth } from '../context/AuthContext';
import toast from 'react-hot-toast';
import { AlertCircle } from 'lucide-react';
import AuthLayout from '../components/AuthLayout';
import { Spinner } from '../components/UI';

export default function RegisterPage() {
  const [form, setForm] = useState({ firstName: '', lastName: '', email: '', password: '', phone: '' });
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');
  const { login } = useAuth();
  const navigate = useNavigate();

  const set = (k) => (e) => setForm((f) => ({ ...f, [k]: e.target.value }));

  const handleSubmit = async (e) => {
    e.preventDefault();
    setError('');
    setLoading(true);
    try {
      const res = await authApi.register(form);
      const { token, ...userData } = res.data.data;
      login(userData, token);
      toast.success('Account created.');
      navigate('/dashboard');
    } catch (err) {
      setError(err.response?.data?.message || 'Registration failed. Check your connection and try again.');
    } finally {
      setLoading(false);
    }
  };

  return (
    <AuthLayout>
      <h2 className="auth-title">Create an account</h2>
      <p className="auth-subtitle">Book services and keep track of your appointments.</p>

      {error && <div className="alert alert-danger" role="alert"><AlertCircle size={16} /> {error}</div>}

      <form onSubmit={handleSubmit}>
        <div className="form-row">
          <div className="form-group">
            <label className="form-label" htmlFor="firstName">First name</label>
            <input id="firstName" className="form-control" value={form.firstName} onChange={set('firstName')} required autoComplete="given-name" />
          </div>
          <div className="form-group">
            <label className="form-label" htmlFor="lastName">Last name</label>
            <input id="lastName" className="form-control" value={form.lastName} onChange={set('lastName')} required autoComplete="family-name" />
          </div>
        </div>
        <div className="form-group">
          <label className="form-label" htmlFor="email">Email</label>
          <input id="email" className="form-control" type="email" placeholder="you@example.com" value={form.email} onChange={set('email')} required autoComplete="email" />
        </div>
        <div className="form-group">
          <label className="form-label" htmlFor="phone">Phone</label>
          <input id="phone" className="form-control" type="tel" value={form.phone} onChange={set('phone')} required autoComplete="tel" />
        </div>
        <div className="form-group">
          <label className="form-label" htmlFor="password">Password</label>
          <input id="password" className="form-control" type="password" value={form.password} onChange={set('password')} required minLength={8} autoComplete="new-password" />
          <p className="form-hint">At least 8 characters.</p>
        </div>
        <button className="btn btn-primary btn-lg" style={{ width: '100%', marginTop: 6 }} type="submit" disabled={loading}>
          {loading ? <><Spinner /> Creating account…</> : 'Create account'}
        </button>
      </form>

      <div className="auth-footer">
        Already have an account? <Link to="/login">Sign in</Link>
      </div>
    </AuthLayout>
  );
}
