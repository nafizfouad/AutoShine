import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { authApi } from '../api/services';
import { useAuth } from '../context/AuthContext';
import toast from 'react-hot-toast';
import { Mail, Lock, AlertCircle } from 'lucide-react';
import AuthLayout from '../components/AuthLayout';
import { Spinner } from '../components/UI';

export default function LoginPage() {
  const [form, setForm] = useState({ email: '', password: '' });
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
      const res = await authApi.login(form);
      const { token, ...userData } = res.data.data;
      login(userData, token);
      toast.success(`Welcome back, ${userData.firstName ?? userData.fullName}.`);
      navigate('/dashboard');
    } catch (err) {
      setError(err.response?.data?.message || 'Sign-in failed. Check your connection and try again.');
    } finally {
      setLoading(false);
    }
  };

  return (
    <AuthLayout>
      <h2 className="auth-title">Sign in</h2>
      <p className="auth-subtitle">Use the email and password for your AutoShine account.</p>

      {error && (
        <div className="alert alert-danger" role="alert">
          <AlertCircle size={16} /> {error}
        </div>
      )}

      <form onSubmit={handleSubmit}>
        <div className="form-group">
          <label className="form-label" htmlFor="email">Email</label>
          <div className="input-icon">
            <Mail size={16} />
            <input id="email" className="form-control" type="email" placeholder="you@example.com"
              value={form.email} onChange={set('email')} required autoComplete="email" autoFocus />
          </div>
        </div>

        <div className="form-group">
          <label className="form-label" htmlFor="password">Password</label>
          <div className="input-icon">
            <Lock size={16} />
            <input id="password" className="form-control" type="password"
              value={form.password} onChange={set('password')} required autoComplete="current-password" />
          </div>
        </div>

        <button id="login-submit" className="btn btn-primary btn-lg" style={{ width: '100%', marginTop: 6 }}
          type="submit" disabled={loading}>
          {loading ? <><Spinner /> Signing in…</> : 'Sign in'}
        </button>
      </form>

      <div className="auth-footer">
        New customer? <Link to="/register">Create an account</Link>
      </div>
    </AuthLayout>
  );
}
