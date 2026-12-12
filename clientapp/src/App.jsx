import React, { useCallback, useEffect, useMemo, useState } from 'react';
import {
  VinaAppSwitcherButton,
  VinaCopilotDrawer,
  VinaI18nProvider,
  VinaLanguageSwitcher,
  VinaNotifBell,
  VinaPageExportProvider,
  VinaRowDetailHost,
  useVinaPageExportContext
} from './vinacore-ui';
import { MASTER_LIST } from './data/masterRegistry';
import { getSavedAuth, saveAuth, setUnauthorizedHandler } from './api';
import AuthModal from './components/AuthModal';
import HccModal from './components/HccModal';
import DashboardPage from './pages/DashboardPage';
import Care72hAndSurveyPage from './pages/Care72hAndSurveyPage';
import WorkshopOpsPage from './pages/WorkshopOpsPage';
import ComplaintsAndCallPage from './pages/ComplaintsAndCallPage';
import ZaloAndLoyaltyPage from './pages/ZaloAndLoyaltyPage';
import MasterHubPage from './pages/MasterHubPage';
import { HccComplaintDetailPage, HccVehicleDetailPage } from './pages/HccDetailPages';

function parseDetailRoute(pathname) {
  const path = String(pathname || '/').replace(/\/+$/, '') || '/';
  const compMatch = /^\/complaints\/([^/]+)$/i.exec(path);
  if (compMatch) return { kind: 'complaint', id: decodeURIComponent(compMatch[1]) };
  const vehMatch = /^\/vehicles\/([^/]+)$/i.exec(path);
  if (vehMatch) return { kind: 'vehicle', id: decodeURIComponent(vehMatch[1]) };
  return null;
}

const MenuIcon = () => (
  <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    <line x1="4" x2="20" y1="6" y2="6" />
    <line x1="4" x2="20" y1="12" y2="12" />
    <line x1="4" x2="20" y1="18" y2="18" />
  </svg>
);

const PanelLeftCloseIcon = () => (
  <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.85" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    <rect width="18" height="18" x="3" y="3" rx="2" />
    <path d="M9 3v18" />
    <path d="m16 15-3-3 3-3" />
  </svg>
);

const PanelLeftOpenIcon = () => (
  <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.85" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    <rect width="18" height="18" x="3" y="3" rx="2" />
    <path d="M9 3v18" />
    <path d="m14 9 3 3-3 3" />
  </svg>
);

const ChevronDownIcon = () => (
  <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    <path d="m6 9 6 6 6-6" />
  </svg>
);

const ChevronRightIcon = () => (
  <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    <path d="m9 18 6-6-6-6" />
  </svg>
);

const CloseIcon = () => (
  <svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    <path d="M18 6 6 18" />
    <path d="m6 6 12 12" />
  </svg>
);

const LogOutIcon = () => (
  <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.85" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    <path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4" />
    <polyline points="16 17 21 12 16 7" />
    <line x1="21" x2="9" y1="12" y2="12" />
  </svg>
);

const NAV_GROUPS = [
  {
    group: 'Dữ liệu xe & Danh mục',
    items: [
      { key: 'dashboard', label: 'Tổng quan Điều hành HCC', icon: '📊' },
      { key: 'garage', label: 'Đồng bộ Xe VIN & Garage KH', icon: '🚘' },
      { key: 'members', label: 'Đăng ký Hội viên (NĐ 13)', icon: '🪪' },
      ...MASTER_LIST.map((m) => ({
        key: `master:${m.key}`,
        label: m.shortLabel,
        icon: '🗂️'
      }))
    ]
  },
  {
    group: 'Chăm sóc khách & Xưởng dịch vụ',
    items: [
      { key: 'care72h', label: 'Hàng đợi Chăm sóc 72h sau DV', icon: '📞' },
      { key: 'vin-survey', label: 'Khảo sát Giao xe theo VIN (NPS)', icon: '🚗' },
      { key: 'appointments', label: 'Lịch hẹn Dịch vụ Xưởng 3S', icon: '📅' },
      { key: 'ro-history', label: 'Tiến độ Xưởng RO', icon: '🔧' },
      { key: 'reminders', label: 'Nhắc Bảo dưỡng & CareCar', icon: '🔔' }
    ]
  },
  {
    group: 'Khách bỏ hẹn & Khiếu nại',
    items: [
      { key: 'noshows', label: 'Giải cứu Lịch hẹn No-Show', icon: '🚨' },
      { key: 'complaints', label: 'Xử lý Khiếu nại & Báo quá hạn', icon: '⚖️' },
      { key: 'tickets', label: 'eTicket Hỗ trợ', icon: '🎫' },
      { key: 'callbacks', label: 'Tổng đài Callback', icon: '🎧' }
    ]
  },
  {
    group: 'Zalo & Báo cáo đại lý',
    items: [
      { key: 'zalo-campaigns', label: 'Chiến dịch Zalo ZNS & MiniApp', icon: '💬' },
      { key: 'zalo-templates', label: 'Mẫu tin Zalo ZNS', icon: '🧩' },
      { key: 'reports', label: 'Bảng xếp hạng ĐL & Báo cáo CSAT', icon: '📈' }
    ]
  }
];

const ALL_NAV_ITEMS = NAV_GROUPS.flatMap((g) => g.items.map((it) => ({ ...it, group: g.group })));

const DEFAULT_SESSION = {
  authenticated: false,
  checked: false,
  name: null,
  email: null,
  tenant: null,
  roles: [],
  ssoAuthority: 'https://minisso-pw2f.onrender.com',
  ssoLoginUrl: '/api/auth/sso/login',
  ssoRegisterUrl: 'https://minisso-pw2f.onrender.com/register',
  ssoPortalUrl: 'https://minisso-pw2f.onrender.com/portal'
};

function AppInner() {
  const [activeKey, setActiveKey] = useState('dashboard');
  const [detailRoute, setDetailRoute] = useState(() => parseDetailRoute(window.location.pathname));
  const [mobileNavOpen, setMobileNavOpen] = useState(false);
  const [sidebarCollapsed, setSidebarCollapsed] = useState(false);
  const [openGroups, setOpenGroups] = useState({});
  const [navSearch, setNavSearch] = useState('');
  const [cmdOpen, setCmdOpen] = useState(false);
  const [cmdQuery, setCmdQuery] = useState('');

  const [auth, setAuth] = useState(() => getSavedAuth());
  const [session, setSession] = useState(DEFAULT_SESSION);
  const [ssoError, setSsoError] = useState('');
  const [authModalOpen, setAuthModalOpen] = useState(false);
  const [sessionModalOpen, setSessionModalOpen] = useState(false);
  const [refreshKey, setRefreshKey] = useState(0);
  const [toast, setToast] = useState(null);
  const [exportBusy, setExportBusy] = useState('');

  const { exportConfig, setExportConfig } = useVinaPageExportContext();

  const notify = useCallback((text, isError = false) => {
    setToast({ text, isError });
    window.setTimeout(() => {
      setToast((prev) => (prev?.text === text ? null : prev));
    }, 4200);
  }, []);

  const fetchSession = useCallback(async () => {
    const saved = getSavedAuth();
    const headers = saved.token ? { Authorization: `Bearer ${saved.token}` } : {};
    try {
      const r = await fetch('/api/auth/session', {
        headers,
        credentials: 'same-origin'
      });
      if (r.ok) {
        const data = await r.json();
        setSession((prev) => ({ ...prev, ...data, checked: true }));
        return data;
      }
    } catch {
      // ignore network error on fallback
    }
    const fallback = { ...DEFAULT_SESSION, checked: true };
    setSession(fallback);
    return fallback;
  }, []);

  useEffect(() => {
    const params = new URLSearchParams(window.location.search);
    const ssoErr = params.get('sso_error');
    if (ssoErr) {
      setSsoError(ssoErr);
      notify(`Đăng nhập tập trung MiniSSO chưa hoàn tất (${ssoErr}). Vui lòng bấm Đăng nhập MiniSSO để thử lại.`, true);
      params.delete('sso_error');
      const clean = `${window.location.pathname}${params.toString() ? `?${params}` : ''}${window.location.hash}`;
      window.history.replaceState({}, '', clean);
    }
  }, [notify]);

  useEffect(() => {
    setUnauthorizedHandler(() => {
      saveAuth('', null);
      setAuth({ token: '', user: null });
      setSession((s) => ({ ...s, authenticated: false, name: null, email: null, tenant: null, roles: [] }));
      notify('Phiên làm việc đã hết hạn. Vui lòng đăng nhập lại qua MiniSSO.', true);
    });
    fetchSession();
  }, [fetchSession, notify]);

  useEffect(() => {
    const onKey = (e) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault();
        setCmdQuery('');
        setCmdOpen(true);
      } else if (e.key === 'Escape') {
        setCmdOpen(false);
        setSessionModalOpen(false);
        setMobileNavOpen(false);
      }
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, []);

  const startSsoLogin = useCallback(() => {
    const returnTo = `${window.location.pathname}${window.location.search}${window.location.hash}`;
    const base = session?.ssoLoginUrl || '/api/auth/sso/login';
    window.location.assign(`${base}?returnTo=${encodeURIComponent(returnTo)}`);
  }, [session?.ssoLoginUrl]);

  const logout = async () => {
    const hadLocalToken = Boolean(getSavedAuth().token);
    let ssoLogoutUrl = null;
    try {
      const res = await fetch('/api/auth/logout', { method: 'POST', credentials: 'same-origin' });
      const data = await res.json().catch(() => ({}));
      ssoLogoutUrl = data?.ssoLogoutUrl || null;
    } catch {
      // ignore
    }
    saveAuth('', null);
    setAuth({ token: '', user: null });
    setSession((prev) => ({ ...prev, authenticated: false, checked: true, name: null, email: null, tenant: null, roles: [] }));
    setSessionModalOpen(false);

    if (!hadLocalToken && ssoLogoutUrl) {
      window.location.assign(ssoLogoutUrl);
      return;
    }
    notify('Đã đăng xuất về chế độ Khách truy cập.');
  };

  useEffect(() => {
    const onPop = () => {
      setDetailRoute(parseDetailRoute(window.location.pathname));
    };
    window.addEventListener('popstate', onPop);
    return () => window.removeEventListener('popstate', onPop);
  }, []);

  const navigateSection = useCallback((nextKey) => {
    setActiveKey(nextKey);
    setDetailRoute(null);
    if (window.location.pathname !== '/') {
      window.history.pushState({}, '', '/');
    }
  }, []);

  const openComplaintDetail = useCallback((id) => {
    if (!id) return;
    const url = `/complaints/${encodeURIComponent(id)}`;
    window.history.pushState({}, '', url);
    setActiveKey('complaints');
    setDetailRoute({ kind: 'complaint', id: String(id) });
  }, []);

  const openVehicleDetail = useCallback((vin) => {
    if (!vin) return;
    const url = `/vehicles/${encodeURIComponent(vin)}`;
    window.history.pushState({}, '', url);
    setActiveKey('garage');
    setDetailRoute({ kind: 'vehicle', id: String(vin) });
  }, []);

  const filteredGroups = useMemo(() => {
    const q = navSearch.trim().toLowerCase();
    if (!q) return NAV_GROUPS;
    return NAV_GROUPS.map((g) => ({
      ...g,
      items: g.items.filter((it) => it.label.toLowerCase().includes(q) || it.key.toLowerCase().includes(q))
    })).filter((g) => g.items.length > 0);
  }, [navSearch]);

  const activeMeta = useMemo(() => {
    if (detailRoute?.kind === 'complaint') {
      return { key: 'complaints', label: `Chi tiết Khiếu nại ${detailRoute.id}`, group: 'Khách bỏ hẹn & Khiếu nại' };
    }
    if (detailRoute?.kind === 'vehicle') {
      return { key: 'garage', label: `Hồ sơ Xe 360° · ${detailRoute.id}`, group: 'Dữ liệu xe & Danh mục' };
    }
    return ALL_NAV_ITEMS.find((i) => i.key === activeKey) || ALL_NAV_ITEMS[0];
  }, [activeKey, detailRoute]);

  useEffect(() => {
    setExportConfig(null);
  }, [activeKey, detailRoute, setExportConfig]);

  const toggleGroup = (grpName) => {
    setOpenGroups((prev) => ({ ...prev, [grpName]: !prev[grpName] }));
  };

  const handleTopbarExport = async (kind) => {
    if (exportBusy) return;
    const handler = kind === 'xlsx' ? exportConfig?.onExportExcel : exportConfig?.onExportPdf;
    if (!handler) {
      notify(`Màn hình "${activeMeta.label}" đang tải dữ liệu để xuất ${kind.toUpperCase()}. Vui lòng thử lại sau giây lát.`, true);
      return;
    }
    setExportBusy(kind);
    try {
      await handler();
      notify(`Đã xuất ${kind === 'xlsx' ? 'Excel (.xlsx)' : 'PDF (.pdf)'} · ${exportConfig?.title || activeMeta.label}.`);
    } catch (e) {
      notify(e.message || 'Xuất tệp thất bại.', true);
    } finally {
      setExportBusy('');
    }
  };

  const isAuthenticated = Boolean(session.authenticated || auth.user);
  const displayName = session.name || auth.user?.fullName?.split('(')[0].trim() || session.email || 'Tài khoản';
  const displayEmail = session.email || auth.user?.email || '—';
  const displayTenant = session.tenant || auth.user?.dealerCode || 'VinaCore';
  const effectiveRoles = session.roles?.length ? session.roles : auth.user?.role ? [auth.user.role] : ['Guest'];
  const ssoPortalUrl = session.ssoPortalUrl || 'https://minisso-pw2f.onrender.com/portal';
  const ssoAuthority = session.ssoAuthority || 'https://minisso-pw2f.onrender.com';
  const ssoRegisterUrl = session.ssoRegisterUrl || 'https://minisso-pw2f.onrender.com/register';

  const ssoRetrying = Boolean(
    ssoError &&
      (() => {
        try {
          return sessionStorage.getItem('vc_sso_retried') !== '1';
        } catch {
          return false;
        }
      })()
  );

  useEffect(() => {
    if (isAuthenticated) {
      try { sessionStorage.removeItem('vc_sso_retried'); } catch {}
      return;
    }
    if (!session.checked) return;
    if (!ssoError) {
      startSsoLogin();
      return;
    }
    try {
      if (sessionStorage.getItem('vc_sso_retried') !== '1') {
        const t = setTimeout(() => {
          try { sessionStorage.setItem('vc_sso_retried', '1'); } catch {}
          startSsoLogin();
        }, 1200);
        return () => clearTimeout(t);
      }
    } catch {}
  }, [session.checked, isAuthenticated, ssoError, startSsoLogin]);

  const renderPage = () => {
    if (detailRoute?.kind === 'complaint') {
      return (
        <HccComplaintDetailPage
          complaintId={detailRoute.id}
          onBack={(section) => navigateSection(section || 'complaints')}
          onOpenVehicle={openVehicleDetail}
          onNotify={notify}
        />
      );
    }
    if (detailRoute?.kind === 'vehicle') {
      return (
        <HccVehicleDetailPage
          vin={detailRoute.id}
          onBack={(section) => navigateSection(section || 'garage')}
          onOpenComplaint={openComplaintDetail}
          onNotify={notify}
        />
      );
    }
    if (activeKey === 'dashboard') {
      return <DashboardPage onNavigate={navigateSection} refreshKey={refreshKey} onNotify={notify} />;
    }
    if (activeKey === 'care72h' || activeKey === 'vin-survey' || activeKey === 'reports') {
      return (
        <Care72hAndSurveyPage
          initialTab={activeKey}
          onTabChange={navigateSection}
          refreshKey={refreshKey}
          onNotify={notify}
        />
      );
    }
    if (activeKey === 'appointments' || activeKey === 'noshows' || activeKey === 'reminders' || activeKey === 'ro-history') {
      return (
        <WorkshopOpsPage
          initialTab={activeKey}
          onTabChange={navigateSection}
          onOpenVehicle={openVehicleDetail}
          refreshKey={refreshKey}
          onNotify={notify}
        />
      );
    }
    if (activeKey === 'complaints' || activeKey === 'tickets' || activeKey === 'callbacks') {
      return (
        <ComplaintsAndCallPage
          initialTab={activeKey}
          onTabChange={navigateSection}
          onOpenComplaint={openComplaintDetail}
          onOpenVehicle={openVehicleDetail}
          refreshKey={refreshKey}
          onNotify={notify}
        />
      );
    }
    if (activeKey === 'zalo-campaigns' || activeKey === 'zalo-templates' || activeKey === 'members' || activeKey === 'garage') {
      return (
        <ZaloAndLoyaltyPage
          initialTab={activeKey}
          onTabChange={navigateSection}
          onOpenVehicle={openVehicleDetail}
          refreshKey={refreshKey}
          onNotify={notify}
        />
      );
    }
    if (activeKey.startsWith('master:')) {
      return <MasterHubPage entityKey={activeKey.slice(7)} refreshKey={refreshKey} onNotify={notify} />;
    }
    return <DashboardPage onNavigate={navigateSection} refreshKey={refreshKey} onNotify={notify} />;
  };

  if (!session.checked || (!isAuthenticated && (!ssoError || ssoRetrying))) {
    return (
      <div style={{ minHeight: '100dvh', display: 'grid', placeItems: 'center', background: '#0f172a', padding: 20 }}>
        <div style={{ maxWidth: 420, width: '100%', textAlign: 'center', padding: 28, background: '#1e293b', color: '#f8fafc', borderRadius: 16, border: '1px solid rgba(148,163,184,0.25)' }}>
          <div className="hcc-brand-mark" style={{ margin: '0 auto 12px', width: 44, height: 44, fontSize: 16 }}>HC</div>
          <h2 style={{ margin: '0 0 8px', fontSize: 18, fontWeight: 800 }}>MiniHCC · Đang chuyển tới MiniSSO</h2>
          <p style={{ margin: 0, color: '#94a3b8', fontSize: 14 }}>Đang đồng bộ phiên đăng nhập tập trung MiniSSO...</p>
        </div>
      </div>
    );
  }

  if (!isAuthenticated) {
    return (
      <div style={{ minHeight: '100dvh', display: 'grid', placeItems: 'center', background: '#0f172a', padding: 20 }}>
        <div style={{ maxWidth: 460, width: '100%', textAlign: 'center', padding: 28, background: '#1e293b', color: '#f8fafc', borderRadius: 16, border: '1px solid rgba(148,163,184,0.25)' }}>
          <div className="hcc-brand-mark" style={{ margin: '0 auto 12px', width: 44, height: 44, fontSize: 16 }}>HC</div>
          <h2 style={{ margin: '0 0 8px', fontSize: 19, fontWeight: 800 }}>Đăng nhập tập trung MiniSSO</h2>
          <p style={{ margin: '0 0 18px', color: '#cbd5e1', fontSize: 14, lineHeight: 1.5 }}>
            Phiên đăng nhập chưa hoàn tất ({ssoError}). Vui lòng xác thực tập trung qua MiniSSO.
          </p>
          <div style={{ display: 'flex', gap: 10, justifyContent: 'center', flexWrap: 'wrap' }}>
            <button type="button" className="vc-btn vc-btn-primary" onClick={startSsoLogin}>
              Đăng nhập qua MiniSSO
            </button>
          </div>
        </div>
      </div>
    );
  }

  const hasSearch = Boolean(navSearch.trim());
  const showPageExport = Boolean(exportConfig?.onExportExcel || exportConfig?.onExportPdf);

  return (
    <div className={`vc-shell${sidebarCollapsed ? ' sidebar-collapsed' : ''}`}>
      <VinaRowDetailHost />
      {mobileNavOpen ? (
        <div
          className="vc-mobile-backdrop mobile-nav-backdrop"
          onClick={() => setMobileNavOpen(false)}
          aria-hidden="true"
        />
      ) : null}

      <aside
        className={`vc-sidebar${sidebarCollapsed ? ' collapsed' : ''}${mobileNavOpen ? ' mobile-open' : ''}`}
        aria-label="Điều hướng MiniHCC"
      >
        <div className="vc-sidebar-header hcc-sidebar-head">
          <div className="hcc-brand-block">
            <div className="hcc-brand-mark" aria-hidden="true">HC</div>
            <div className="hcc-brand-text">
              <div className="hcc-brand-name">MiniHCC</div>
              <div className="hcc-brand-sub">Chăm sóc Khách hàng &amp; Zalo</div>
            </div>
          </div>
          <button
            type="button"
            className="vc-sidebar-close hcc-sidebar-close"
            onClick={() => setMobileNavOpen(false)}
            aria-label="Đóng menu"
          >
            <CloseIcon />
          </button>
        </div>

        <div className="hcc-nav-search-wrap">
          <input
            type="search"
            className="hcc-nav-search"
            value={navSearch}
            onChange={(e) => setNavSearch(e.target.value)}
            placeholder="Lọc nhanh phân hệ & Master..."
            aria-label="Lọc thanh điều hướng"
          />
        </div>

        <nav className="vc-sidebar-nav hcc-sidebar-nav">
          {filteredGroups.map((grp) => {
            const isOpen = hasSearch || Boolean(openGroups[grp.group]);
            return (
              <div key={grp.group} className="hcc-nav-group">
                <button
                  type="button"
                  className="hcc-nav-group-btn"
                  aria-expanded={isOpen}
                  onClick={() => toggleGroup(grp.group)}
                >
                  <span className="hcc-nav-group-title">{grp.group}</span>
                  <span className="hcc-nav-group-chev" aria-hidden="true">
                    {isOpen ? <ChevronDownIcon /> : <ChevronRightIcon />}
                  </span>
                </button>
                {isOpen ? (
                  <div className="hcc-nav-group-items">
                    {grp.items.map((item) => (
                      <button
                        key={item.key}
                        type="button"
                        title={item.label}
                        className={`vc-nav-item hcc-nav-item${activeKey === item.key ? ' active' : ''}`}
                        onClick={() => {
                          navigateSection(item.key);
                          setMobileNavOpen(false);
                        }}
                      >
                        <span className="hcc-nav-icon" aria-hidden="true">{item.icon}</span>
                        <span className="hcc-nav-label">{item.label}</span>
                      </button>
                    ))}
                  </div>
                ) : null}
              </div>
            );
          })}
        </nav>

        <div className="hcc-sidebar-foot">
          <a href={ssoPortalUrl} target="_blank" rel="noreferrer" className="hcc-sidebar-portal-link">
            ← Cổng Ứng dụng VinaCore
          </a>
          <div className="hcc-sidebar-foot-meta">VinaCore .NET 10 + React 19</div>
        </div>
      </aside>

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
              <MenuIcon />
            </button>
            <button
              type="button"
              className="vc-sidebar-toggle-btn hcc-desktop-toggle"
              onClick={() => setSidebarCollapsed((c) => !c)}
              title={sidebarCollapsed ? 'Mở rộng menu trái' : 'Thu gọn menu trái'}
              aria-label={sidebarCollapsed ? 'Mở rộng menu trái' : 'Thu gọn menu trái'}
            >
              {sidebarCollapsed ? <PanelLeftOpenIcon /> : <PanelLeftCloseIcon />}
            </button>
            <VinaAppSwitcherButton />
            <div className="hcc-topbar-meta">
              <div className="vc-topbar-title">{activeMeta.label}</div>
              <div className="hcc-topbar-crumb">
                MiniHCC · {activeMeta.group}
              </div>
            </div>
          </div>

          <div className="vc-topbar-actions hcc-topbar-actions" role="toolbar" aria-label="Công cụ hệ thống">
            <button
              type="button"
              className="vc-tb-btn hcc-cmd-btn"
              onClick={() => {
                setCmdQuery('');
                setCmdOpen(true);
              }}
              title="Tìm nhanh phân hệ (Ctrl+K)"
            >
              <span>Tìm nhanh</span>
              <span className="hcc-kbd">Ctrl+K</span>
            </button>

            <VinaNotifBell />
            <VinaLanguageSwitcher />
            <button
              type="button"
              className="vc-tb-btn hcc-user-btn"
              onClick={() => setSessionModalOpen(true)}
              title="Thông tin phiên MiniSSO & Tổ chức"
            >
              <span className="hcc-user-label">[{displayTenant}] {displayName}</span>
            </button>
            <button
              type="button"
              className="vc-tb-btn hcc-logout-btn"
              onClick={logout}
              title="Đăng xuất"
            >
              <LogOutIcon />
              <span className="hcc-logout-label">Đăng xuất</span>
            </button>
          </div>
        </header>

        <main className="vc-main-content">
          {showPageExport ? (
            <div className="hcc-page-subbar" role="toolbar" aria-label="Xuất dữ liệu màn hình hiện tại">
              <span className="hcc-subbar-label">{exportConfig?.title || activeMeta.label}</span>
              <div className="hcc-subbar-actions">
                {exportConfig?.onExportExcel ? (
                  <button
                    type="button"
                    className="vc-btn vc-btn-excel"
                    disabled={Boolean(exportBusy)}
                    onClick={() => handleTopbarExport('xlsx')}
                  >
                    {exportBusy === 'xlsx' ? 'Đang xuất Excel...' : 'Xuất Excel (.xlsx)'}
                  </button>
                ) : null}
                {exportConfig?.onExportPdf ? (
                  <button
                    type="button"
                    className="vc-btn vc-btn-pdf"
                    disabled={Boolean(exportBusy)}
                    onClick={() => handleTopbarExport('pdf')}
                  >
                    {exportBusy === 'pdf' ? 'Đang tạo PDF...' : 'In / Tải PDF'}
                  </button>
                ) : null}
              </div>
            </div>
          ) : null}
          {renderPage()}
        </main>
      </div>

      {authModalOpen ? (
        <AuthModal
          onClose={() => setAuthModalOpen(false)}
          onNotify={notify}
          onStartSsoLogin={startSsoLogin}
          ssoRegisterUrl={ssoRegisterUrl}
          onSuccess={async (user) => {
            setAuth({ ...getSavedAuth(), user });
            await fetchSession();
          }}
        />
      ) : null}

      {sessionModalOpen ? (
        <HccModal
          small
          title="Tài khoản & Tổ chức (MiniSSO Tập trung)"
          onClose={() => setSessionModalOpen(false)}
          footer={
            <>
              <button type="button" className="vc-btn" onClick={() => { setSessionModalOpen(false); setAuthModalOpen(true); }}>
                Đổi vai trò / Tài khoản
              </button>
              <a
                href={`${ssoAuthority}/privacy-consent`}
                target="_blank"
                rel="noreferrer"
                className="vc-btn"
                style={{ textDecoration: 'none' }}
              >
                Quản trị NĐ 13
              </a>
              <button type="button" className="vc-btn vc-btn-pdf" onClick={logout}>
                Đăng xuất
              </button>
            </>
          }
        >
          <div className="hcc-session-grid">
            <div className="hcc-session-item">
              <span className="hcc-session-k">Tổ chức (Tenant)</span>
              <span className="hcc-session-v">{displayTenant}</span>
            </div>
            <div className="hcc-session-item">
              <span className="hcc-session-k">Người dùng</span>
              <span className="hcc-session-v">{displayName}</span>
            </div>
            <div className="hcc-session-item">
              <span className="hcc-session-k">Email</span>
              <span className="hcc-session-v">{displayEmail}</span>
            </div>
            <div className="hcc-session-item">
              <span className="hcc-session-k">Vai trò</span>
              <span className="hcc-session-v">{effectiveRoles.join(', ')}</span>
            </div>
          </div>
        </HccModal>
      ) : null}

      {cmdOpen ? (
        <HccModal
          title="Tìm nhanh phân hệ & Master (Ctrl+K)"
          onClose={() => setCmdOpen(false)}
        >
          <input
            type="search"
            className="vc-input"
            style={{ width: '100%', marginBottom: '10px' }}
            placeholder="Gõ tên màn hình (VD: 72h, VIN, No-Show, Khiếu nại, Đại lý, Zalo)..."
            value={cmdQuery}
            onChange={(e) => setCmdQuery(e.target.value)}
            autoFocus
          />
          <div className="hcc-cmd-list">
            {ALL_NAV_ITEMS.filter(
              (it) => !cmdQuery.trim() || `${it.label} ${it.group} ${it.key}`.toLowerCase().includes(cmdQuery.trim().toLowerCase())
            ).map((it) => (
              <button
                key={it.key}
                type="button"
                className="hcc-cmd-item"
                onClick={() => {
                  navigateSection(it.key);
                  setCmdOpen(false);
                }}
              >
                <span>
                  {it.icon} <strong>{it.label}</strong>
                </span>
                <span style={{ fontSize: '11.5px', color: '#64748b' }}>{it.group}</span>
              </button>
            ))}
          </div>
        </HccModal>
      ) : null}

      <VinaCopilotDrawer
        key={session.email || auth.user?.email || 'guest'}
        botName="HccCareCopilot"
        ssoLoginUrl="/api/auth/sso/login"
        roleLabel={effectiveRoles.join(', ')}
        authToken={auth.token || null}
        welcomeMessage={
          isAuthenticated
            ? `Xin chào ${displayName} (Tổ chức: ${displayTenant} · Vai trò: ${effectiveRoles.join(', ')}). Tôi có thể tra cứu danh sách gọi 72h, No-Show, báo cáo VIN hoặc chuẩn bị tạo lịch hẹn / khiếu nại / chiến dịch Zalo ZNS.`
            : 'Xin chào! Hãy bấm "Đăng nhập MiniSSO" trên thanh công cụ để đăng nhập tập trung trước khi dùng các lệnh thao tác HccCareCopilot.'
        }
        suggestedPrompts={[
          'Danh sách cần gọi CSKH 72h',
          'Kiểm tra danh sách giải cứu No-Show',
          'Báo cáo khảo sát VIN theo đại lý',
          'Ghi nhận kết quả gọi 72h CSI72-2605-001 đạt 5 điểm',
          'Đặt lịch hẹn bảo dưỡng cho anh Hùng 0903888999 ngày mai',
          'Mở khiếu nại khách Nguyễn Minh Khang 0910123400 xe kêu phanh',
          'Gửi Zalo ZNS chiến dịch ZCP-2605-001 50 khách'
        ]}
        onActionConfirmed={() => {
          setRefreshKey((k) => k + 1);
          notify('HccCareCopilot đã xác nhận thực thi & đồng bộ dữ liệu.');
        }}
      />

      {toast ? (
        <div className={`hcc-toast ${toast.isError ? 'hcc-toast-err' : 'hcc-toast-ok'}`} role="status">
          {toast.text}
        </div>
      ) : null}
    </div>
  );
}

export default function App() {
  return (
    <VinaI18nProvider>
      <VinaPageExportProvider>
        <AppInner />
      </VinaPageExportProvider>
    </VinaI18nProvider>
  );
}
