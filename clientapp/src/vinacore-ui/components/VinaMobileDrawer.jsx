import React, { useEffect, useRef, useState } from 'react';

export function VinaMobileDrawer({
  open,
  onClose,
  collapsed = false,
  onToggleCollapse = null,
  brandTitle = 'VinaCore',
  navItems = [],
  activeKey,
  onSelect,
  footerSlot = null,
  children
}) {
  const downOnBackdrop = useRef(false);

  useEffect(() => {
    if (!open) return undefined;
    const onKeyDown = (e) => {
      if (e.key === 'Escape') onClose?.();
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [open, onClose]);

  const handleNavClick = (item) => {
    onSelect?.(item);
    onClose?.();
  };

  return (
    <>
      {open ? (
        <div
          className="vc-mobile-backdrop mobile-nav-backdrop"
          onMouseDown={(e) => {
            downOnBackdrop.current = e.target === e.currentTarget;
          }}
          onClick={(e) => {
            if (downOnBackdrop.current && e.target === e.currentTarget) {
              onClose?.();
            }
            downOnBackdrop.current = false;
          }}
          aria-hidden="true"
        />
      ) : null}
      <aside
        className={`vc-sidebar ${collapsed ? 'collapsed' : ''} ${open ? 'mobile-open' : ''}`}
        aria-label="Thanh điều hướng chính"
      >
        <div className="vc-sidebar-header">
          <span className="vc-sidebar-brand">{brandTitle}</span>
          <div style={{ display: 'flex', alignItems: 'center', gap: '6px' }}>
            {onToggleCollapse ? (
              <button
                type="button"
                className="vc-collapse-btn"
                onClick={onToggleCollapse}
                title={collapsed ? 'Mở rộng menu' : 'Thu gọn menu'}
                aria-label={collapsed ? 'Mở rộng menu' : 'Thu gọn menu'}
              >
                ⇄
              </button>
            ) : null}
            <button
              type="button"
              className="vc-sidebar-close"
              onClick={onClose}
              aria-label="Đóng menu"
            >
              ✕
            </button>
          </div>
        </div>

        <nav className="vc-sidebar-nav">
          {children
            ? children
            : navItems.map((item) => {
                const key = item.key ?? item.id ?? item.label;
                const isActive = activeKey === key;
                return (
                  <button
                    key={key}
                    type="button"
                    className={`vc-nav-item ${isActive ? 'active' : ''}`}
                    onClick={() => handleNavClick(item)}
                  >
                    {item.icon ? <span>{item.icon}</span> : null}
                    <span>{item.label}</span>
                  </button>
                );
              })}
        </nav>

        {footerSlot ? <div style={{ padding: '12px' }}>{footerSlot}</div> : null}
      </aside>
    </>
  );
}

export function VinaAppShell({
  brandTitle = 'VinaCore',
  pageTitle = '',
  navItems = [],
  activeKey,
  onSelect,
  topbarActions = null,
  sidebarFooter = null,
  children
}) {
  const [mobileNavOpen, setMobileNavOpen] = useState(false);

  return (
    <div className="vc-shell">
      <VinaMobileDrawer
        open={mobileNavOpen}
        onClose={() => setMobileNavOpen(false)}
        brandTitle={brandTitle}
        navItems={navItems}
        activeKey={activeKey}
        onSelect={onSelect}
        footerSlot={sidebarFooter}
      />
      <div className="vc-main-wrap">
        <header className="vc-topbar">
          <div className="vc-topbar-left">
            <button
              type="button"
              className="vc-hamburger-btn"
              onClick={() => setMobileNavOpen((prev) => !prev)}
              aria-label="Mở menu"
              aria-expanded={mobileNavOpen}
            >
              ☰
            </button>
            <div className="vc-topbar-title">{pageTitle || brandTitle}</div>
          </div>
          {topbarActions ? <div className="vc-export-bar">{topbarActions}</div> : null}
        </header>
        <main className="vc-main-content">{children}</main>
      </div>
    </div>
  );
}
