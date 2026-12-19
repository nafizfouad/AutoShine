import { useState } from 'react';
import Sidebar from './Sidebar';
import ThemeToggle from './ThemeToggle';
import NotificationBell from './NotificationBell';
import { PanelLeft } from 'lucide-react';

const prefersWide = () => typeof window === 'undefined' || window.innerWidth > 900;

export default function AppLayout({ children, title, actions }) {
  const [sidebarOpen, setSidebarOpen] = useState(prefersWide);

  return (
    <div className="app-layout">
      <Sidebar isOpen={sidebarOpen} />
      <div className="main-content">
        <header className="topbar">
          <button
            id="sidebar-toggle"
            className="icon-btn"
            onClick={() => setSidebarOpen((o) => !o)}
            aria-label={sidebarOpen ? 'Collapse sidebar' : 'Expand sidebar'}
            title={sidebarOpen ? 'Collapse sidebar' : 'Expand sidebar'}
          >
            <PanelLeft size={18} />
          </button>
          <h1 className="topbar-title">{title}</h1>
          <div className="topbar-actions">
            {actions}
            <NotificationBell />
            <ThemeToggle />
          </div>
        </header>
        <main className="page-content">{children}</main>
      </div>
    </div>
  );
}
