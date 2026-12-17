import React, { useEffect, useState } from 'react';
import { VinaDataGrid, VinaWorkflowMap, useVinaPageExport } from '../vinacore-ui';
import { apiFetch, downloadFile } from '../api';

export default function DashboardPage({ onNavigate, refreshKey }) {
  const [data, setData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [err, setErr] = useState('');
  const [activeStepId, setActiveStepId] = useState('hcc-b2-72h');

  useVinaPageExport(
    {
      title: 'Báo cáo Điều hành Chăm sóc Khách hàng MiniHCC',
      onExportExcel: () => downloadFile('/api/export/excel?scope=overview', 'MiniHCC_BaoCaoDieuHanh.xlsx'),
      onExportPdf: () => downloadFile('/api/export/pdf?scope=overview', 'MiniHCC_BaoCaoDieuHanh.pdf')
    },
    []
  );

  useEffect(() => {
    let active = true;
    setLoading(true);
    apiFetch('/api/dashboard')
      .then((res) => {
        if (active) {
          setData(res);
          setErr('');
        }
      })
      .catch((e) => {
        if (active) setErr(e.message);
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, [refreshKey]);

  if (loading && !data) {
    return <div className="vc-card">Đang tải dữ liệu điều hành MiniHCC...</div>;
  }

  if (err && !data) {
    return (
      <div className="vc-card" style={{ color: '#b91c1c' }}>
        Lỗi tải Dashboard: {err}
      </div>
    );
  }

  const d = data || {};
  const trends = d.dailyTrends || [];
  const maxTrend = Math.max(10, ...trends.flatMap((t) => [t.calls72h, t.surveysCompleted, t.appointmentsBooked]));
  const leaderboard = d.dealerLeaderboard || [];

  const pending72h = Math.max(0, Number(d.total72hQueue || 0) - Number(d.completed72hCalls || 0));
  const unrescuedNoShows = Math.max(0, Number(d.totalNoShows || 0) - Number(d.rescuedNoShows || 0));
  const openComplaints = Number(d.openComplaints || 0);
  const workflowSteps = [
    {
      id: 'hcc-b1-vin',
      stepNo: 1,
      phase: 'input',
      title: 'Đồng bộ Dữ liệu Xe VIN & Xưởng 3S',
      subtitle: 'Đồng bộ hồ sơ Garage xe VIN, chủ xe & danh mục Đại lý 3S',
      role: 'Hệ thống',
      count: d.totalAppointments ?? 0,
      countLabel: 'lịch hẹn',
      status: 'ok',
      navKey: 'garage'
    },
    {
      id: 'hcc-b2-72h',
      stepNo: 2,
      phase: 'process',
      title: 'Hàng đợi Gọi Chăm sóc 72h sau Dịch vụ',
      subtitle: 'Gọi hậu kiểm 72h sau RO, chấm CSAT & chuyển tự động nếu điểm thấp',
      role: 'CSKH',
      count: pending72h > 0 ? pending72h : (d.total72hQueue ?? 0),
      countLabel: pending72h > 0 ? 'chờ gọi' : 'hồ sơ',
      status: pending72h > 0 ? 'warn' : 'ok',
      navKey: 'care72h',
      passLabel: 'CSAT Đạt → Khảo sát VIN',
      passRoute: 'vin-survey',
      failLabel: 'CSAT Thấp → Tạo Khiếu nại',
      failRoute: 'complaints'
    },
    {
      id: 'hcc-b3-vin',
      stepNo: 3,
      phase: 'process',
      title: 'Khảo sát Giao xe theo VIN (NPS)',
      subtitle: 'Thu thập điểm NPS theo từng số VIN khi bàn giao xe mới',
      role: 'CSKH',
      count: `${d.completedVinSurveys ?? 0}/${d.totalVinSurveys ?? 0}`,
      countLabel: 'VIN',
      status: 'ok',
      navKey: 'vin-survey'
    },
    {
      id: 'hcc-b4-noshow',
      stepNo: 4,
      phase: 'approve',
      title: 'Giải cứu Lịch hẹn No-Show & Đặt lại',
      subtitle: 'Điều phối gọi nhắc khách lỡ hẹn & đặt lại slot xưởng dịch vụ',
      role: 'Điều phối',
      count: unrescuedNoShows > 0 ? unrescuedNoShows : (d.totalNoShows ?? 0),
      countLabel: unrescuedNoShows > 0 ? 'cần cứu' : 'No-Show',
      status: unrescuedNoShows > 0 ? 'warn' : 'ok',
      navKey: 'noshows',
      passLabel: 'Đặt lại OK → Lịch hẹn 3S',
      passRoute: 'appointments',
      failLabel: 'Khách từ chối → Callback',
      failRoute: 'callbacks'
    },
    {
      id: 'hcc-b5-complaint',
      stepNo: 5,
      phase: 'approve',
      title: 'Xử lý Khiếu nại & Báo quá hạn',
      subtitle: 'Theo dõi phiếu khiếu nại, eTicket & cảnh báo vi phạm SLA',
      role: 'Trưởng ca',
      count: openComplaints,
      countLabel: 'đang mở',
      status: Number(d.slaBreachedComplaints || 0) > 0 ? 'danger' : openComplaints > 0 ? 'warn' : 'ok',
      navKey: 'complaints',
      passLabel: 'Đã đóng SLA → Xếp hạng CSAT',
      passRoute: 'reports',
      failLabel: 'Quá hạn SLA → Mở eTicket',
      failRoute: 'tickets'
    },
    {
      id: 'hcc-b6-zalo',
      stepNo: 6,
      phase: 'finance',
      phaseLabel: '4. Marketing & ZNS',
      title: 'Chiến dịch Zalo ZNS & MiniApp',
      subtitle: 'Gửi ZNS nhắc bảo dưỡng, khảo sát & đồng bộ hội viên Zalo',
      role: 'Marketing',
      count: `${d.zaloDeliveryRate ?? 0}%`,
      countLabel: 'tới tay',
      status: 'ok',
      navKey: 'zalo-campaigns'
    },
    {
      id: 'hcc-b7-bi',
      stepNo: 7,
      phase: 'done',
      title: 'Bảng xếp hạng Đại lý & Báo cáo CSAT',
      subtitle: 'Xếp hạng chất lượng 3S theo CSAT/NPS & xuất Excel/PDF',
      role: 'Quản lý',
      count: leaderboard.length,
      countLabel: 'đại lý',
      status: 'ok',
      navKey: 'reports'
    }
  ];

  return (
    <div style={{ display: 'grid', gridTemplateColumns: 'minmax(0, 1fr)', gap: '16px', minWidth: 0, maxWidth: '100%' }}>
      <VinaWorkflowMap
        title="Luồng Chăm sóc Khách hàng VinaCore Care Center & Zalo MiniApp (7 Bước)"
        subtitle="Từ Đồng bộ Xe VIN & Xưởng 3S → Gọi 72h → Khảo sát VIN → Giải cứu No-Show → Khiếu nại SLA → Zalo ZNS → Xếp hạng Đại lý."
        steps={workflowSteps}
        activeStepId={activeStepId}
        onSelectStep={(step) => {
          setActiveStepId(step.id);
          const target = step?.route || step?.navKey;
          if (target) onNavigate?.(target);
        }}
      />

      <div className="hcc-section-header">
        <div>
          <h2 className="hcc-section-title">Trung tâm Điều hành Chăm sóc Khách hàng &amp; Zalo MiniApp</h2>
          <p className="hcc-section-sub">
            Giám sát thời gian thực CSKH 72h sau dịch vụ, Khảo sát giao xe VIN, Giải cứu No-Show, Khiếu nại SLA &amp; Chiến dịch Zalo ZNS
          </p>
        </div>
        <button type="button" className="vc-btn vc-btn-primary" onClick={() => onNavigate?.('care72h')}>
          Vào hàng đợi gọi 72h
        </button>
      </div>

      {/* 6 Executive KPIs */}
      <div className="vc-grid-3">
        <div className="hcc-kpi-card">
          <div className="hcc-kpi-label">Chăm sóc 72h sau Dịch vụ</div>
          <div className="hcc-kpi-value">{d.completion72hRate}%</div>
          <div className="hcc-kpi-sub">
            {d.completed72hCalls}/{d.total72hQueue} hồ sơ đã liên hệ · CSAT TB {d.avg72hSatisfaction}/5
          </div>
        </div>

        <div className="hcc-kpi-card">
          <div className="hcc-kpi-label">Khảo sát Giao xe theo VIN</div>
          <div className="hcc-kpi-value">{d.avgNpsScore}/10 NPS</div>
          <div className="hcc-kpi-sub">
            {d.completedVinSurveys}/{d.totalVinSurveys} xe đã phản hồi ({d.vinSurveyResponseRate}%)
          </div>
        </div>

        <div className="hcc-kpi-card">
          <div className="hcc-kpi-label">Lịch hẹn &amp; Giải cứu No-Show</div>
          <div className="hcc-kpi-value">{d.noShowRescueRate}%</div>
          <div className="hcc-kpi-sub">
            Đã đặt lại/quay lại {d.rescuedNoShows}/{d.totalNoShows} No-Show · {d.totalAppointments} lịch hẹn
          </div>
        </div>

        <div className="hcc-kpi-card">
          <div className="hcc-kpi-label">Khiếu nại &amp; Tuân thủ SLA</div>
          <div className="hcc-kpi-value">{d.complaintSlaRate}% SLA</div>
          <div className="hcc-kpi-sub">
            Đang mở: {d.openComplaints} hồ sơ · Quá hạn SLA: {d.slaBreachedComplaints}
          </div>
        </div>

        <div className="hcc-kpi-card">
          <div className="hcc-kpi-label">Chiến dịch Zalo ZNS &amp; MiniApp</div>
          <div className="hcc-kpi-value">{d.zaloDeliveryRate}%</div>
          <div className="hcc-kpi-sub">
            Nhận thành công {d.totalZaloDelivered?.toLocaleString('vi-VN')}/{d.totalZaloSent?.toLocaleString('vi-VN')} tin
          </div>
        </div>

        <div className="hcc-kpi-card">
          <div className="hcc-kpi-label">Hội viên &amp; Tổng đài Callback</div>
          <div className="hcc-kpi-value">{d.pendingMemberApprovals + d.pendingCallbacks}</div>
          <div className="hcc-kpi-sub">
            {d.pendingMemberApprovals} thẻ Hội viên chờ duyệt · {d.pendingCallbacks} Callback chờ gọi
          </div>
        </div>
      </div>

      {/* Interactive SVG Charts */}
      <div className="vc-grid-2">
        <div className="vc-card">
          <h3 style={{ margin: '0 0 10px', fontSize: '15px', color: '#0c1f3f' }}>
            Nhịp độ Vận hành Tuần (Cuộc gọi 72h · Khảo sát VIN · Lịch hẹn)
          </h3>
          <svg className="vc-svg-chart" viewBox="0 0 560 220" role="img" aria-label="Biểu đồ nhịp độ vận hành tuần">
            <line x1="40" y1="20" x2="40" y2="180" stroke="#cbd5e1" strokeWidth="1" />
            <line x1="40" y1="180" x2="540" y2="180" stroke="#cbd5e1" strokeWidth="1" />
            {trends.map((t, idx) => {
              const xBase = 58 + idx * 80;
              const h1 = Math.round((t.calls72h / maxTrend) * 140);
              const h2 = Math.round((t.surveysCompleted / maxTrend) * 140);
              const h3 = Math.round((t.appointmentsBooked / maxTrend) * 140);
              return (
                <g key={t.dayLabel}>
                  <rect x={xBase} y={180 - h1} width="16" height={h1} rx="3" fill="#0057b8" />
                  <rect x={xBase + 19} y={180 - h2} width="16" height={h2} rx="3" fill="#0ea5e9" />
                  <rect x={xBase + 38} y={180 - h3} width="16" height={h3} rx="3" fill="#10b981" />
                  <text x={xBase + 27} y="198" textAnchor="middle" fontSize="11" fill="#475569">
                    {t.dayLabel}
                  </text>
                </g>
              );
            })}
            <g transform="translate(55, 6)">
              <rect x="0" y="2" width="10" height="10" rx="2" fill="#0057b8" />
              <text x="15" y="11" fontSize="11" fill="#334155">
                Gọi 72h
              </text>
              <rect x="80" y="2" width="10" height="10" rx="2" fill="#0ea5e9" />
              <text x="95" y="11" fontSize="11" fill="#334155">
                Khảo sát VIN
              </text>
              <rect x="185" y="2" width="10" height="10" rx="2" fill="#10b981" />
              <text x="200" y="11" fontSize="11" fill="#334155">
                Lịch hẹn xưởng
              </text>
            </g>
          </svg>
        </div>

        <div className="vc-card">
          <h3 style={{ margin: '0 0 10px', fontSize: '15px', color: '#0c1f3f' }}>
            Top Đại lý theo Điểm CSAT Khảo sát Giao xe (Thang 5.0)
          </h3>
          <svg className="vc-svg-chart" viewBox="0 0 560 220" role="img" aria-label="Biểu đồ xếp hạng CSAT đại lý">
            {leaderboard.slice(0, 6).map((row, idx) => {
              const y = 16 + idx * 32;
              const barW = Math.max(20, Math.round((row.avgCsat / 5) * 290));
              return (
                <g key={row.dealerCode}>
                  <text x="8" y={y + 15} fontSize="11.5" fontWeight="600" fill="#1e293b">
                    {row.dealerName.length > 22 ? `${row.dealerName.slice(0, 21)}…` : row.dealerName}
                  </text>
                  <rect x="185" y={y + 2} width="290" height="18" rx="6" fill="#e2e8f0" />
                  <rect x="185" y={y + 2} width={barW} height="18" rx="6" fill={row.avgCsat >= 4.7 ? '#059669' : '#2563eb'} />
                  <text x="485" y={y + 15} fontSize="11.5" fontWeight="700" fill="#0f172a">
                    {row.avgCsat.toFixed(2)} ★
                  </text>
                </g>
              );
            })}
          </svg>
        </div>
      </div>

      {/* Dealer Leaderboard DataGrid */}
      <div>
        <h3 style={{ margin: '0 0 8px', fontSize: '15px', color: '#0c1f3f' }}>
          Bảng Xếp Hạng Chất Lượng Dịch Vụ Đại Lý (RptHCCDlsVINSurveyByDealerCode)
        </h3>
        <VinaDataGrid
          rows={leaderboard}
          rowKey={(r) => r.dealerCode}
          searchPlaceholder="Tìm đại lý theo mã, tên hoặc khu vực..."
          columns={[
            { key: 'dealerCode', header: 'Mã ĐL', nowrap: true },
            { key: 'dealerName', header: 'Tên Đại lý' },
            { key: 'region', header: 'Khu vực', nowrap: true },
            { key: 'care72hTotal', header: 'Hồ sơ 72h', numeric: true },
            { key: 'care72hRate', header: 'Tỷ lệ 72h', numeric: true, render: (v) => `${v}%` },
            { key: 'vinSurveysCompleted', header: 'KS VIN xong', numeric: true },
            { key: 'avgCsat', header: 'CSAT TB', numeric: true, render: (v) => Number(v).toFixed(2) },
            { key: 'avgNps', header: 'NPS TB', numeric: true, render: (v) => Number(v).toFixed(1) },
            {
              key: 'openComplaints',
              header: 'KN Đang mở',
              numeric: true,
              render: (v) => (
                <span className={`hcc-badge ${v > 1 ? 'hcc-badge-danger' : v === 1 ? 'hcc-badge-warn' : 'hcc-badge-ok'}`}>
                  {v}
                </span>
              )
            }
          ]}
        />
      </div>
    </div>
  );
}
