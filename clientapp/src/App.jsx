import React, { useMemo, useState } from 'react';
import { VinaCopilotDrawer, VinaExportBar, VinaMobileDrawer } from './vinacore-ui';
import { MASTER_LIST } from './data/masterRegistry';
import { downloadFile, getSavedAuth, saveAuth } from './api';
import AuthModal from './components/AuthModal';
import DashboardPage from './pages/DashboardPage';
import Care72hAndSurveyPage from './pages/Care72hAndSurveyPage';
import WorkshopOpsPage from './pages/WorkshopOpsPage';
import ComplaintsAndCallPage from './pages/ComplaintsAndCallPage';
import ZaloAndLoyaltyPage from './pages/ZaloAndLoyaltyPage';
import MasterHubPage from './pages/MasterHubPage';

const NAV_GROUPS = [
  {
    group: 'Tầng 1 · Đầu vào Xe VIN & Master (Input)',
    items: [
      { key: 'dashboard', label: 'Tổng quan Điều hành HCC', icon: '📊', scope: 'overview' },
      { key: 'garage', label: 'Đồng bộ Xe VIN & Garage KH', icon: '🚘', scope: 'zalo' },
      { key: 'members', label: 'Đăng ký Hội viên (NĐ 13)', icon: '🪪', scope: 'zalo' },
      ...MASTER_LIST.map((m) => ({
        key: `master:${m.key}`,
        label: m.shortLabel,
        icon: '🗂️',
        scope: 'master'
      }))
    ]
  },
  {
    group: 'Tầng 2 · Chăm sóc 72h, VIN & Xưởng 3S (Process)',
    items: [
      { key: 'care72h', label: 'Hàng đợi Chăm sóc 72h sau DV', icon: '📞', scope: '72h' },
      { key: 'vin-survey', label: 'Khảo sát Giao xe theo VIN (NPS)', icon: '🚗', scope: 'vin-survey' },
      { key: 'appointments', label: 'Lịch hẹn Dịch vụ Xưởng 3S', icon: '📅', scope: 'appointments' },
      { key: 'ro-history', label: 'Tiến độ Xưởng RO', icon: '🔧', scope: 'appointments' },
      { key: 'reminders', label: 'Nhắc Bảo dưỡng & CareCar', icon: '🔔', scope: 'appointments' }
    ]
  },
  {
    group: 'Tầng 3 · Giải cứu No-Show, Khiếu nại & SLA (Approve)',
    items: [
      { key: 'noshows', label: 'Giải cứu Lịch hẹn No-Show', icon: '🚨', scope: 'appointments' },
      { key: 'complaints', label: 'Xử lý Khiếu nại & Leo thang SLA', icon: '⚖️', scope: 'complaints' },
      { key: 'tickets', label: 'eTicket Hỗ trợ', icon: '🎫', scope: 'complaints' },
      { key: 'callbacks', label: 'Tổng đài Callback', icon: '🎧', scope: 'complaints' }
    ]
  },
  {
    group: 'Tầng 4 · Zalo MiniApp & Xếp hạng ĐL BI (Marketing & BI)',
    items: [
      { key: 'zalo-campaigns', label: 'Chiến dịch Zalo ZNS & MiniApp', icon: '💬', scope: 'zalo' },
      { key: 'zalo-templates', label: 'Mẫu tin Zalo ZNS', icon: '🧩', scope: 'zalo' },
      { key: 'reports', label: 'Bảng xếp hạng ĐL & Báo cáo CSAT', icon: '📈', scope: 'vin-survey' }
    ]
  }
];

export default function App() {
  const [activeKey, setActiveKey] = useState('dashboard');
  const [mobileNavOpen, setMobileNavOpen] = useState(false);
  const [navSearch, setNavSearch] = useState('');
  const [auth, setAuth] = useState(() => getSavedAuth());
  const [authModalOpen, setAuthModalOpen] = useState(false);
  const [refreshKey, setRefreshKey] = useState(0);
  const [toast, setToast] = useState(null);

  const notify = (text, isError = false) => {
    setToast({ text, isError });
    window.setTimeout(() => {
      setToast((prev) => (prev?.text === text ? null : prev));
    }, 3800);
  };

  const filteredGroups = useMemo(() => {
    const q = navSearch.trim().toLowerCase();
    if (!q) return NAV_GROUPS;
    return NAV_GROUPS.map((g) => ({
      ...g,
      items: g.items.filter((it) => it.label.toLowerCase().includes(q) || it.key.toLowerCase().includes(q))
    })).filter((g) => g.items.length > 0);
  }, [navSearch]);

  const activeMeta = useMemo(() => {
    for (const g of NAV_GROUPS) {
      const found = g.items.find((i) => i.key === activeKey);
      if (found) return found;
    }
    return NAV_GROUPS[0].items[0];
  }, [activeKey]);

  const handleTopbarExport = async (fmt) => {
    const scope = activeMeta.scope || 'overview';
    try {
      await downloadFile(
        `/api/export/${fmt}?scope=${encodeURIComponent(scope)}`,
        `MiniHCC_${scope}.${fmt === 'excel' ? 'xlsx' : 'pdf'}`
      );
      notify(`Đã xuất ${fmt.toUpperCase()} (${activeMeta.label}).`);
    } catch (e) {
      notify(e.message, true);
    }
  };

  const logout = () => {
    saveAuth('', null);
    setAuth({ token: '', user: null });
    notify('Đã đăng xuất về chế độ Khách truy cập.');
  };

  const renderPage = () => {
    if (activeKey === 'dashboard') {
      return <DashboardPage onNavigate={setActiveKey} refreshKey={refreshKey} onNotify={notify} />;
    }
    if (activeKey === 'care72h' || activeKey === 'vin-survey' || activeKey === 'reports') {
      return <Care72hAndSurveyPage initialTab={activeKey} refreshKey={refreshKey} onNotify={notify} />;
    }
    if (activeKey === 'appointments' || activeKey === 'noshows' || activeKey === 'reminders' || activeKey === 'ro-history') {
      return <WorkshopOpsPage initialTab={activeKey} refreshKey={refreshKey} onNotify={notify} />;
    }
    if (activeKey === 'complaints' || activeKey === 'tickets' || activeKey === 'callbacks') {
      return <ComplaintsAndCallPage initialTab={activeKey} refreshKey={refreshKey} onNotify={notify} />;
    }
    if (activeKey === 'zalo-campaigns' || activeKey === 'zalo-templates' || activeKey === 'members' || activeKey === 'garage') {
      return <ZaloAndLoyaltyPage initialTab={activeKey} refreshKey={refreshKey} onNotify={notify} />;
    }
    if (activeKey.startsWith('master:')) {
      return <MasterHubPage entityKey={activeKey.slice(7)} refreshKey={refreshKey} onNotify={notify} />;
    }
    return <DashboardPage onNavigate={setActiveKey} refreshKey={refreshKey} onNotify={notify} />;
  };

  return (
    <div className="vc-shell">
      <VinaMobileDrawer
        open={mobileNavOpen}
        onClose={() => setMobileNavOpen(false)}
        brandTitle="MiniHCC · Customer Care"
        footerSlot={
          <div style={{ fontSize: '12px', color: '#94a3b8', borderTop: '1px solid rgba(255,255,255,0.1)', paddingTop: '10px' }}>
            <div>VinaCore Platform · .NET 10 + React 19</div>
            <div>Chuẩn bảo mật NĐ 13/2023/NĐ-CP</div>
          </div>
        }
      >
        <input
          type="search"
          className="hcc-nav-search"
          value={navSearch}
          onChange={(e) => setNavSearch(e.target.value)}
          placeholder="Lọc nhanh phân hệ & Master..."
          aria-label="Lọc thanh điều hướng"
        />
        {filteredGroups.map((grp) => (
          <div key={grp.group}>
            <div className="hcc-nav-group-label">{grp.group}</div>
            {grp.items.map((item) => (
              <button
                key={item.key}
                type="button"
                className={`vc-nav-item ${activeKey === item.key ? 'active' : ''}`}
                onClick={() => {
                  setActiveKey(item.key);
                  setMobileNavOpen(false);
                }}
              >
                <span>{item.icon}</span>
                <span>{item.label}</span>
              </button>
            ))}
          </div>
        ))}
      </VinaMobileDrawer>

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
            <div>
              <div className="vc-topbar-title">{activeMeta.label}</div>
              <div style={{ fontSize: '11.5px', color: '#64748b' }}>
                Hệ thống Chăm sóc Khách hàng &amp; Zalo MiniApp
              </div>
            </div>
          </div>

          <VinaExportBar
            onExportExcel={() => handleTopbarExport('excel')}
            onExportPdf={() => handleTopbarExport('pdf')}
            extraActions={
              <>
                <button
                  type="button"
                  className="vc-btn"
                  onClick={() => setAuthModalOpen(true)}
                >
                  {auth.user ? `${auth.user.fullName.split('(')[0].trim()} (${auth.user.role})` : 'Đăng nhập / Vai trò'}
                </button>
                {auth.user ? (
                  <button type="button" className="vc-btn" onClick={logout} title="Đăng xuất">
                    Thoát
                  </button>
                ) : null}
              </>
            }
          />
        </header>

        <main className="vc-main-content">{renderPage()}</main>
      </div>

      {authModalOpen ? (
        <AuthModal
          onClose={() => setAuthModalOpen(false)}
          onNotify={notify}
          onSuccess={(user) => setAuth({ ...getSavedAuth(), user })}
        />
      ) : null}

      <VinaCopilotDrawer
        key={auth.user?.role || 'guest'}
        botName="HccCareCopilot"
        roleLabel={auth.user?.role || 'Guest'}
        authToken={auth.token || null}
        welcomeMessage={
          auth.user
            ? `Xin chào ${auth.user.fullName} (Vai trò: ${auth.user.role}). Tôi có thể tra cứu danh sách gọi 72h, No-Show, báo cáo VIN hoặc chuẩn bị tạo lịch hẹn / khiếu nại / chiến dịch Zalo ZNS.`
            : 'Xin chào! Hãy bấm "Đăng nhập / Vai trò" trên thanh công cụ để chọn vai trò (Tổng đài 72h, CVDV, Zalo Marketer, Admin) trước khi dùng các lệnh thao tác HccCareCopilot.'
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
