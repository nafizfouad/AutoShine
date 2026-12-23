import { useAuth } from '../context/AuthContext';
import { useNavigate, useLocation } from 'react-router-dom';
import {
  LayoutDashboard, CalendarDays, Package, Users, Boxes,
  Star, LogOut, CalendarPlus, CalendarClock, Sparkles,
} from 'lucide-react';
import Logo from './Logo';

const adminNav = [
  { label: 'Dashboard', icon: LayoutDashboard, path: '/dashboard' },
  { label: 'Bookings', icon: CalendarDays, path: '/bookings' },
  { label: 'Packages', icon: Package, path: '/packages' },
  { label: 'Inventory', icon: Boxes, path: '/inventory' },
  { label: 'Schedules', icon: CalendarClock, path: '/schedule-management' },
  { label: 'Users', icon: Users, path: '/users' },
  { label: 'Reviews', icon: Star, path: '/reviews' },
];

const employeeNav = [
  { label: 'My day', icon: LayoutDashboard, path: '/dashboard' },
  { label: 'My bookings', icon: CalendarDays, path: '/bookings' },
  { label: 'My schedule', icon: CalendarClock, path: '/my-schedule' },
];

const customerNav = [
  { label: 'Dashboard', icon: LayoutDashboard, path: '/dashboard' },
  { label: 'Services', icon: Sparkles, path: '/services' },
  { label: 'Book a service', icon: CalendarPlus, path: '/book' },
  { label: 'My bookings', icon: CalendarDays, path: '/bookings' },
];

export default function Sidebar({ isOpen }) {
  const { user, logout, isAdmin, isEmployee } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();

  const nav = isAdmin ? adminNav : isEmployee ? employeeNav : customerNav;
  const [fallbackFirst = '', ...fallbackRest] = (user?.fullName ?? '').split(' ');
  const firstName = user?.firstName ?? fallbackFirst;
  const lastName = user?.lastName ?? fallbackRest.join(' ');
  const displayName = `${firstName} ${lastName}`.trim();
  const initials = user ? `${firstName[0] ?? ''}${lastName[0] ?? ''}`.toUpperCase() || '?' : '?';

  return (
    <aside className={`sidebar${isOpen ? '' : ' sidebar-collapsed'}`} aria-label="Main navigation">
      <div className="sidebar-logo">
        <Logo showName={isOpen} />
      </div>

      <nav className="sidebar-section">
        {nav.map(({ label, icon: Icon, path }) => (
          <button
            key={path}
            id={`nav-${path.replace('/', '').replace('-', '_')}`}
            className={`nav-item${location.pathname === path ? ' active' : ''}${!isOpen ? ' nav-item-icon-only' : ''}`}
            aria-current={location.pathname === path ? 'page' : undefined}
            onClick={() => navigate(path)}
            title={!isOpen ? label : undefined}
          >
            <Icon className="nav-icon" size={19} strokeWidth={1.9} />
            {isOpen && label}
          </button>
        ))}
      </nav>

      <div className="sidebar-footer">
        <button
          id="nav-profile"
          className={`user-chip-btn${!isOpen ? ' user-chip-btn-collapsed' : ''}`}
          onClick={() => navigate('/profile')}
          title={isOpen ? 'Your profile' : displayName}
        >
          <div className="user-avatar">{initials}</div>
          {isOpen && (
            <div className="user-info">
              <div className="user-name">{displayName}</div>
              <div className="user-role">{user?.role}</div>
            </div>
          )}
        </button>
        <button
          id="nav-signout"
          className={`nav-item nav-danger${!isOpen ? ' nav-item-icon-only' : ''}`}
          onClick={() => { logout(); navigate('/login'); }}
          title={!isOpen ? 'Sign out' : undefined}
        >
          <LogOut size={18} strokeWidth={1.9} />
          {isOpen && 'Sign out'}
        </button>
      </div>
    </aside>
  );
}
