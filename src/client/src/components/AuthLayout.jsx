import { CalendarCheck, Boxes, Users } from 'lucide-react';
import Logo from './Logo';
import ThemeToggle from './ThemeToggle';

/** Light streaks, like reflections across a freshly waxed bonnet. */
function Streaks() {
  return (
    <svg className="auth-streaks" viewBox="0 0 600 800" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
      <defs>
        <linearGradient id="streak" x1="0" y1="0" x2="1" y2="0">
          <stop offset="0" stopColor="#fff" stopOpacity="0" />
          <stop offset="0.5" stopColor="#fff" stopOpacity="0.16" />
          <stop offset="1" stopColor="#fff" stopOpacity="0" />
        </linearGradient>
        <linearGradient id="streak-soft" x1="0" y1="0" x2="1" y2="0">
          <stop offset="0" stopColor="#fff" stopOpacity="0" />
          <stop offset="0.5" stopColor="#fff" stopOpacity="0.07" />
          <stop offset="1" stopColor="#fff" stopOpacity="0" />
        </linearGradient>
      </defs>
      <g transform="rotate(-24 300 400)">
        <rect x="-200" y="250" width="1000" height="38" fill="url(#streak)" />
        <rect x="-200" y="300" width="1000" height="10" fill="url(#streak)" />
        <rect x="-200" y="470" width="1000" height="120" fill="url(#streak-soft)" />
        <rect x="-200" y="640" width="1000" height="6" fill="url(#streak)" />
      </g>
    </svg>
  );
}

export default function AuthLayout({ children }) {
  return (
    <div className="auth-page">
      <aside className="auth-panel">
        <Streaks />
        <Logo tone="light" size={34} />
        <div>
          <h1 className="auth-headline">Car care, booked in minutes.</h1>
          <p className="auth-lede">
            Washes, servicing and repairs at a time that suits you, with the technician of your choice.
          </p>
        </div>
        <ul className="auth-points">
          <li><CalendarCheck size={18} /> See open times and book online</li>
          <li><Users size={18} /> Choose your technician, or let us pick</li>
          <li><Boxes size={18} /> Custom jobs priced up front</li>
        </ul>
      </aside>
      <main className="auth-main" style={{ position: 'relative' }}>
        <div className="auth-theme"><ThemeToggle /></div>
        <div className="auth-card">
          <div className="auth-logo"><Logo size={34} /></div>
          {children}
        </div>
      </main>
    </div>
  );
}
