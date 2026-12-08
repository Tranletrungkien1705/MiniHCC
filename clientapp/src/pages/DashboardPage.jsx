import React, { useEffect, useState } from 'react';
import { VinaDataGrid, VinaExportBar } from '../vinacore-ui';
import { apiFetch, downloadFile } from '../api';

export default function DashboardPage({ onNavigate, refreshKey, onNotify }) {
  const [data, setData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [err, setErr] = useState('');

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
    return () => { active = false; };
  }, [refreshKey]);

  const handleExport = async (fmt) => {
    try {
      await downloadFile(`/api/export/${fmt}?scope=overview`, `MiniHCC_BaoCaoDieuHanh.${fmt === 'excel' ? 'xlsx' : 'pdf'}`);
      onNotify?.(`Đã xuất file ${fmt.toUpperCase()} báo cáo điều hành.`);
    } catch (e) {
      onNotify?.(e.message, true);
    }
  };

  if (loading && !data) {
    return <div className="vc-card">Đang tải dữ liệu điều hành MiniHCC...</div>;
  }

  if (err && !data) {
    return <div className="vc-card" style={{ color: '#b91c1c' }}>Lỗi tải Dashboard: {err}</div>;
  }

  const d = data || {};
  const trends = d.dailyTrends || [];
  const maxTrend = Math.max(10, ...trends.flatMap((t) => [t.calls72h, t.surveysCompleted, t.appointmentsBooked]));
  const leaderboard = d.dealerLeaderboard || [];

  return (
    <div style={{ display: 'grid', gridTemplateColumns: 'minmax(0, 1fr)', gap: '16px', minWidth: 0, maxWidth: '100%' }}>
      <div className="hcc-section-header">
        <div>
          <h2 className="hcc-section-title">Trung tâm Điều hành Chăm sóc Khách hàng &amp; Zalo MiniApp</h2>
          <p className="hcc-section-sub">
            Giám sát thời gian thực CSKH 72h sau dịch vụ, Khảo sát giao xe VIN, Giải cứu No-Show, Khiếu nại SLA &amp; Chiến dịch Zalo ZNS
          </p>
        </div>
        <VinaExportBar
          onExportExcel={() => handleExport('excel')}
          onExportPdf={() => handleExport('pdf')}
          extraActions={
            <button type="button" className="vc-btn vc-btn-primary" onClick={() => onNavigate?.('care72h')}>
              Vào hàng đợi gọi 72h
            </button>
          }
        />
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
                  <text x={xBase + 27} y="198" textAnchor="middle" fontSize="11" fill="#475569">{t.dayLabel}</text>
                </g>
              );
            })}
            <g transform="translate(55, 6)">
              <rect x="0" y="2" width="10" height="10" rx="2" fill="#0057b8" />
              <text x="15" y="11" fontSize="11" fill="#334155">Gọi 72h</text>
              <rect x="80" y="2" width="10" height="10" rx="2" fill="#0ea5e9" />
              <text x="95" y="11" fontSize="11" fill="#334155">Khảo sát VIN</text>
              <rect x="185" y="2" width="10" height="10" rx="2" fill="#10b981" />
              <text x="200" y="11" fontSize="11" fill="#334155">Lịch hẹn xưởng</text>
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
          onExportExcel={() => handleExport('excel')}
          onExportPdf={() => handleExport('pdf')}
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
