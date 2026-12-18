import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { VinaDataGrid, useVinaPageExport } from '../vinacore-ui';
import { apiFetch, exportCurrentTable } from '../api';

const MEDIA_URL_SPLIT_RE = /(?:\r?\n|;\s*(?=https?:|data:|\/)|,\s*(?=https?:|data:|\/))/i;

function splitHccMediaUrls(raw) {
  return String(raw || '')
    .split(MEDIA_URL_SPLIT_RE)
    .map((s) => s.trim())
    .filter(Boolean);
}

function classifyHccMedia(url) {
  const u = String(url || '').trim();
  if (/^data:video\//i.test(u) || /\.(mp4|webm|ogg|mov)(?:[?#].*)?$/i.test(u)) return 'video';
  if (/^data:application\/pdf/i.test(u) || /\.pdf(?:[?#].*)?$/i.test(u)) return 'pdf';
  return 'image';
}

function buildHccVehicleSvg(plate = 'XE', model = 'VinaCore') {
  const safePlate = String(plate || 'XE').slice(0, 14).replace(/[<>&"']/g, '');
  const safeModel = String(model || '3S').slice(0, 16).replace(/[<>&"']/g, '');
  const svg =
    `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 140 84">` +
    `<rect width="140" height="84" rx="8" fill="#f1f5f9"/>` +
    `<path d="M22 54 L34 32 Q42 22 60 22 L92 22 Q108 22 118 36 L124 54 Z" fill="#00703c"/>` +
    `<rect x="16" y="52" width="108" height="9" rx="3" fill="#005a30"/>` +
    `<circle cx="40" cy="63" r="8" fill="#0f172a"/><circle cx="100" cy="63" r="8" fill="#0f172a"/>` +
    `<text x="70" y="14" text-anchor="middle" font-family="Arial,sans-serif" font-size="10" font-weight="700" fill="#0f172a">${safePlate}</text>` +
    `<text x="70" y="78" text-anchor="middle" font-family="Arial,sans-serif" font-size="8" fill="#475569">${safeModel}</text>` +
    `</svg>`;
  return `data:image/svg+xml;utf8,${encodeURIComponent(svg)}`;
}

const COMP_STATUS = {
  P: { text: 'Mới tiếp nhận', cls: 'hcc-badge-danger', step: 0 },
  A1: { text: 'Đại lý đang xử lý', cls: 'hcc-badge-warn', step: 1 },
  A2: { text: 'NPP hỗ trợ', cls: 'hcc-badge-info', step: 2 },
  F: { text: 'Đã xử lý', cls: 'hcc-badge-ok', step: 3 },
  C: { text: 'Đã đóng', cls: 'hcc-badge-muted', step: 4 }
};

const COMP_STEPS = [
  { code: 'P', label: 'Tiếp nhận (P)' },
  { code: 'A1', label: 'Đại lý xử lý (A1)' },
  { code: 'A2', label: 'NPP hỗ trợ (A2)' },
  { code: 'F', label: 'Hoàn tất (F)' },
  { code: 'C', label: 'Đóng hồ sơ (C)' }
];

const APT_STATUS = {
  P: { text: 'Mới tạo', cls: 'hcc-badge-muted' },
  C: { text: 'Đã xác nhận', cls: 'hcc-badge-info' },
  W: { text: 'Chờ tiếp nhận', cls: 'hcc-badge-warn' },
  F: { text: 'Hoàn tất', cls: 'hcc-badge-ok' },
  R: { text: 'Đã hủy', cls: 'hcc-badge-muted' },
  N: { text: 'No-Show', cls: 'hcc-badge-danger' }
};

const CARE_STATUS = {
  P: { text: 'Chờ gọi 72h', cls: 'hcc-badge-warn' },
  C: { text: 'Đã liên hệ', cls: 'hcc-badge-info' },
  F: { text: 'Hoàn tất', cls: 'hcc-badge-ok' },
  E: { text: 'Chuyển Khiếu nại', cls: 'hcc-badge-danger' }
};

function fmtDateTime(val) {
  if (!val) return '—';
  const d = new Date(val);
  return Number.isNaN(d.getTime()) ? String(val) : d.toLocaleString('vi-VN');
}

function fmtMoney(val) {
  const n = Number(val || 0);
  return `${n.toLocaleString('vi-VN')} đ`;
}

function SlaStepper({ currentStep = 0 }) {
  return (
    <div
      style={{
        display: 'grid',
        gridTemplateColumns: `repeat(${COMP_STEPS.length}, minmax(0, 1fr))`,
        gap: '8px',
        marginBottom: '14px'
      }}
    >
      {COMP_STEPS.map((st, idx) => {
        const done = idx < currentStep;
        const active = idx === currentStep;
        return (
          <div
            key={st.code}
            style={{
              padding: '10px 12px',
              borderRadius: '10px',
              border: `1px solid ${active ? '#00703c' : done ? '#a7f3d0' : '#e2e8f0'}`,
              background: active ? '#ecfdf5' : done ? '#f0fdf4' : '#f8fafc',
              display: 'flex',
              alignItems: 'center',
              gap: '8px'
            }}
          >
            <span
              style={{
                width: '24px',
                height: '24px',
                borderRadius: '50%',
                display: 'inline-grid',
                placeItems: 'center',
                fontWeight: 800,
                fontSize: '12px',
                flexShrink: 0,
                background: active || done ? '#00703c' : '#cbd5e1',
                color: '#ffffff'
              }}
            >
              {done ? '✓' : idx + 1}
            </span>
            <span style={{ fontSize: '12.5px', fontWeight: active ? 700 : 600, color: active || done ? '#0f172a' : '#64748b' }}>
              {st.label}
            </span>
          </div>
        );
      })}
    </div>
  );
}

function KpiGrid({ items }) {
  return (
    <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(200px, 1fr))', gap: '12px' }}>
      {items.map((it, idx) => (
        <div key={idx} className="vc-card" style={{ padding: '14px 16px' }}>
          <div style={{ fontSize: '12px', color: '#64748b', marginBottom: '4px' }}>{it.label}</div>
          <div style={{ fontSize: '18px', fontWeight: 800, color: it.color || '#0f172a', wordBreak: 'break-word' }}>
            {it.value}
          </div>
          {it.sub ? <div style={{ fontSize: '11.5px', color: '#64748b', marginTop: '3px' }}>{it.sub}</div> : null}
        </div>
      ))}
    </div>
  );
}

function KeyValGrid({ rows }) {
  return (
    <div className="hcc-session-grid" style={{ gridTemplateColumns: 'repeat(auto-fit, minmax(230px, 1fr))' }}>
      {rows.map((r, i) => (
        <div key={i} className="hcc-session-item">
          <span className="hcc-session-k">{r.k}</span>
          <span className="hcc-session-v">{r.v ?? '—'}</span>
        </div>
      ))}
    </div>
  );
}

/* ============================================================================
 * 1. FULL-PAGE COMPLAINT DETAIL: /complaints/:id  (4 tabs)
 * ============================================================================ */
export function HccComplaintDetailPage({ complaintId, onBack, onOpenVehicle, onNotify }) {
  const [tab, setTab] = useState('overview');
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [processNote, setProcessNote] = useState('');

  const [complaint, setComplaint] = useState(null);
  const [tickets, setTickets] = useState([]);
  const [callbacks, setCallbacks] = useState([]);
  const [careCalls, setCareCalls] = useState([]);
  const [garage, setGarage] = useState([]);
  const [appointments, setAppointments] = useState([]);
  const [ros, setRos] = useState([]);

  const loadAll = useCallback(async () => {
    setLoading(true);
    try {
      const [comps, tks, cbs, calls, gar, apts, roList] = await Promise.all([
        apiFetch('/api/complaints'),
        apiFetch('/api/tickets'),
        apiFetch('/api/callbacks'),
        apiFetch('/api/care72h/calls').catch(() => []),
        apiFetch('/api/garage').catch(() => []),
        apiFetch('/api/appointments').catch(() => []),
        apiFetch('/api/ro-history').catch(() => [])
      ]);
      const idLow = String(complaintId || '').toLowerCase();
      const found = (comps || []).find(
        (c) =>
          String(c.complaintCodeSys || '').toLowerCase() === idLow ||
          String(c.complaintCode || '').toLowerCase() === idLow
      );
      setComplaint(found || null);
      setProcessNote(found?.complaintProcessDescriptions || '');
      setTickets(tks || []);
      setCallbacks(cbs || []);
      setCareCalls(calls || []);
      setGarage(gar || []);
      setAppointments(apts || []);
      setRos(roList || []);
    } catch (e) {
      onNotify?.(e.message || 'Không tải được chi tiết Khiếu nại.', true);
    } finally {
      setLoading(false);
    }
  }, [complaintId, onNotify]);

  useEffect(() => {
    setTab('overview');
    loadAll();
  }, [loadAll]);

  const linkedTickets = useMemo(() => {
    if (!complaint) return [];
    return tickets.filter(
      (t) =>
        (complaint.ticketID && t.ticketID === complaint.ticketID) ||
        (complaint.customerPhone && t.customerPhoneNo === complaint.customerPhone)
    );
  }, [complaint, tickets]);

  const linkedCallbacks = useMemo(() => {
    if (!complaint) return [];
    const byPhone = callbacks.filter(
      (cb) =>
        (complaint.customerPhone && cb.remoteNumber === complaint.customerPhone) ||
        (complaint.dealerCode && cb.dealerCode === complaint.dealerCode)
    );
    return byPhone.length > 0 ? byPhone : callbacks.slice(0, 10);
  }, [complaint, callbacks]);

  const linkedCareCalls = useMemo(() => {
    if (!complaint) return [];
    return careCalls.filter(
      (c) =>
        (complaint.customerPhone && c.remoteNumber === complaint.customerPhone) ||
        (complaint.refNoSys && c.cusCareCodeSys === complaint.refNoSys)
    );
  }, [complaint, careCalls]);

  const matchedVehicle = useMemo(() => {
    if (!complaint) return null;
    return (
      garage.find(
        (g) =>
          (complaint.vin && String(g.vin || '').toLowerCase() === String(complaint.vin).toLowerCase()) ||
          (complaint.plateNo && String(g.plateNo || '').toLowerCase() === String(complaint.plateNo).toLowerCase()) ||
          (complaint.customerPhone && g.customerPhone === complaint.customerPhone)
      ) || null
    );
  }, [complaint, garage]);

  const vehicleApts = useMemo(() => {
    if (!complaint) return [];
    return appointments.filter(
      (a) =>
        (complaint.vin && a.vin === complaint.vin) ||
        (complaint.plateNo && a.plateNo === complaint.plateNo) ||
        (complaint.customerPhone && a.customerPhone === complaint.customerPhone)
    );
  }, [complaint, appointments]);

  const vehicleRos = useMemo(() => {
    if (!complaint) return [];
    return ros.filter(
      (r) =>
        (complaint.plateNo && r.plateNo === complaint.plateNo) ||
        (complaint.customerName && r.customerName === complaint.customerName)
    );
  }, [complaint, ros]);

  const exportRows = useCallback(() => {
    if (!complaint) return [];
    return [
      ['Mã Khiếu nại', complaint.complaintCode || complaint.complaintCodeSys || ''],
      ['Mã eTicket', complaint.ticketID || '—'],
      ['Đại lý phụ trách', complaint.dealerCode || '—'],
      ['Khách hàng', `${complaint.customerName || '—'} (${complaint.customerPhone || '—'})`],
      ['Xe / VIN', `${complaint.plateNo || '—'} · ${complaint.vin || '—'} · ${complaint.modelName || '—'}`],
      ['Phân loại / Mức độ', `${complaint.complaintTagName || complaint.complaintTagCode || '—'} · ${complaint.complaintLevelName || complaint.complaintLevelCode || '—'}`],
      ['Trạng thái SLA', COMP_STATUS[complaint.complaintStatus]?.text || complaint.complaintStatus || '—'],
      ['Nội dung phản ánh', complaint.complaintDescriptions || '—'],
      ['Kết quả xử lý', complaint.complaintProcessDescriptions || '—']
    ];
  }, [complaint]);

  useVinaPageExport(
    {
      title: `Hồ sơ Khiếu nại ${complaint?.complaintCode || complaintId}`,
      onExportExcel: () =>
        exportCurrentTable('xlsx', `HoSo_KhieuNai_${complaint?.complaintCode || complaintId}`, ['Hạng mục', 'Thông tin chi tiết'], exportRows()),
      onExportPdf: () =>
        exportCurrentTable('pdf', `HoSo_KhieuNai_${complaint?.complaintCode || complaintId}`, ['Hạng mục', 'Thông tin chi tiết'], exportRows())
    },
    [complaint, complaintId, exportRows]
  );

  const updateStatus = async (nextStatus) => {
    if (!complaint) return;
    setBusy(true);
    try {
      await apiFetch(`/api/complaints/${encodeURIComponent(complaint.complaintCodeSys)}/status`, {
        method: 'PATCH',
        body: JSON.stringify({
          status: nextStatus,
          processDescription:
            processNote.trim() ||
            (nextStatus === 'F'
              ? 'Đã liên hệ xử lý triệt để & khách hàng xác nhận hài lòng'
              : nextStatus === 'A2'
                ? 'Đã chuyển NPP phối hợp kỹ thuật & phụ tùng'
                : 'Đang xử lý theo SLA chuẩn MiniHCC')
        })
      });
      onNotify?.(`Đã chuyển trạng thái khiếu nại ${complaint.complaintCode} → ${nextStatus}`);
      await loadAll();
    } catch (e) {
      onNotify?.(e.message, true);
    } finally {
      setBusy(false);
    }
  };

  const completeCallback = async (row) => {
    try {
      await apiFetch(`/api/callbacks/${encodeURIComponent(row.callBackId)}/status`, {
        method: 'PATCH',
        body: JSON.stringify({ status: 'COMPLETED', remark: `Đã gọi lại xử lý khiếu nại ${complaint?.complaintCode || ''}` })
      });
      onNotify?.(`Đã hoàn tất cuộc gọi lại ${row.callBackId}.`);
      await loadAll();
    } catch (e) {
      onNotify?.(e.message, true);
    }
  };

  if (loading) {
    return (
      <div className="vc-card" style={{ padding: '28px', textAlign: 'center', color: '#64748b' }}>
        Đang tải Hồ sơ Khiếu nại {complaintId}...
      </div>
    );
  }

  if (!complaint) {
    return (
      <div className="vc-card" style={{ display: 'grid', gap: '12px' }}>
        <h2 style={{ margin: 0, fontSize: '18px' }}>Không tìm thấy Hồ sơ Khiếu nại ({complaintId})</h2>
        <div>
          <button type="button" className="vc-btn vc-btn-primary" onClick={() => onBack?.('complaints')}>
            ← Quay lại Danh sách Khiếu nại
          </button>
        </div>
      </div>
    );
  }

  const stCfg = COMP_STATUS[complaint.complaintStatus] || { text: complaint.complaintStatus || '—', cls: 'hcc-badge-muted', step: 0 };
  const targetVin = complaint.vin || matchedVehicle?.vin || '';

  return (
    <div style={{ display: 'grid', gap: '14px' }}>
      <div className="vc-card" style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: '12px', flexWrap: 'wrap' }}>
        <div style={{ display: 'grid', gap: '6px' }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: '8px', flexWrap: 'wrap' }}>
            <button type="button" className="vc-btn" onClick={() => onBack?.('complaints')}>
              ← Danh sách Khiếu nại
            </button>
            <span className={`hcc-badge ${stCfg.cls}`}>{stCfg.text}</span>
            <span className="hcc-badge hcc-badge-info">{complaint.complaintLevelName || complaint.complaintLevelCode || 'L2'}</span>
            {complaint.ticketID ? <span className="hcc-badge hcc-badge-muted">eTicket: {complaint.ticketID}</span> : null}
          </div>
          <h2 className="hcc-section-title" style={{ margin: '2px 0 0' }}>
            Hồ sơ Khiếu nại {complaint.complaintCode || complaint.complaintCodeSys} — {complaint.customerName}
          </h2>
          <p className="hcc-section-sub" style={{ margin: 0 }}>
            Đại lý {complaint.dealerCode} · SĐT {complaint.customerPhone} · Biển số {complaint.plateNo || '—'} · VIN {targetVin || '—'}
          </p>
        </div>

        <div style={{ display: 'flex', gap: '8px', flexWrap: 'wrap' }}>
          {targetVin ? (
            <button type="button" className="vc-btn" onClick={() => onOpenVehicle?.(targetVin)}>
              🚘 Mở Hồ sơ Xe VIN 360°
            </button>
          ) : null}
          {complaint.complaintStatus === 'P' ? (
            <button type="button" className="vc-btn vc-btn-primary" disabled={busy} onClick={() => updateStatus('A1')}>
              Nhận xử lý (A1)
            </button>
          ) : null}
          {complaint.complaintStatus === 'A1' ? (
            <button type="button" className="vc-btn" disabled={busy} onClick={() => updateStatus('A2')}>
              Chuyển NPP hỗ trợ (A2)
            </button>
          ) : null}
          {complaint.complaintStatus !== 'F' && complaint.complaintStatus !== 'C' ? (
            <button type="button" className="vc-btn vc-btn-primary" disabled={busy} onClick={() => updateStatus('F')}>
              Hoàn tất xử lý (F)
            </button>
          ) : null}
          {complaint.complaintStatus === 'F' ? (
            <button type="button" className="vc-btn" disabled={busy} onClick={() => updateStatus('C')}>
              Đóng hồ sơ (C)
            </button>
          ) : null}
        </div>
      </div>

      <div className="hcc-tab-strip">
        <button type="button" className={`hcc-tab-btn ${tab === 'overview' ? 'active' : ''}`} onClick={() => setTab('overview')}>
          1. Hồ sơ Khiếu nại &amp; SLA Stepper
        </button>
        <button type="button" className={`hcc-tab-btn ${tab === 'ticket' ? 'active' : ''}`} onClick={() => setTab('ticket')}>
          2. eTicket &amp; Xử lý đại lý ({linkedTickets.length})
        </button>
        <button type="button" className={`hcc-tab-btn ${tab === 'calls' ? 'active' : ''}`} onClick={() => setTab('calls')}>
          3. Lịch sử Cuộc gọi / Callback ({linkedCallbacks.length + linkedCareCalls.length})
        </button>
        <button type="button" className={`hcc-tab-btn ${tab === 'vehicle' ? 'active' : ''}`} onClick={() => setTab('vehicle')}>
          4. Thông tin Xe VIN &amp; Chủ xe
        </button>
      </div>

      {tab === 'overview' ? (
        <>
          <KpiGrid
            items={[
              { label: 'Mã Khiếu nại', value: complaint.complaintCode || complaint.complaintCodeSys, color: '#00703c' },
              { label: 'Mức SLA cam kết', value: complaint.complaintLevelName || complaint.complaintLevelCode || 'Mức 2', sub: `Nguồn: ${complaint.complaintSourceName || 'Hotline 1900'}` },
              { label: 'Phân loại phản ánh', value: complaint.complaintTagName || complaint.complaintTagCode || '—', sub: `Đại lý ${complaint.dealerCode || '—'}` },
              { label: 'eTicket liên kết', value: complaint.ticketID || 'Chưa tạo', sub: `Trạng thái: ${stCfg.text}` }
            ]}
          />

          <div className="vc-card" style={{ display: 'grid', gap: '14px' }}>
            <h3 style={{ margin: 0, fontSize: '15px', color: '#0c1f3f' }}>Tiến trình Xử lý Khiếu nại theo SLA</h3>
            <SlaStepper currentStep={stCfg.step} />

            <KeyValGrid
              rows={[
                { k: 'Mã hệ thống (Sys)', v: complaint.complaintCodeSys },
                { k: 'Mã Khiếu nại', v: complaint.complaintCode },
                { k: 'Khách hàng', v: complaint.customerName },
                { k: 'Số điện thoại', v: complaint.customerPhone },
                { k: 'Đại lý tiếp nhận', v: complaint.dealerCode },
                { k: 'Biển số xe', v: complaint.plateNo },
                { k: 'Số khung VIN', v: targetVin || '—' },
                { k: 'Dòng xe', v: complaint.modelName || '—' },
                { k: 'Nguồn tiếp nhận', v: complaint.complaintSourceName || 'Hotline 1900' },
                { k: 'Thời gian tạo', v: fmtDateTime(complaint.complaintDTimeUtc) }
              ]}
            />

            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(280px, 1fr))', gap: '12px' }}>
              <div style={{ padding: '12px 14px', borderRadius: '10px', border: '1px solid #fecaca', background: '#fef2f2' }}>
                <div style={{ fontSize: '12px', fontWeight: 700, color: '#991b1b', marginBottom: '6px' }}>Nội dung Khách hàng phản ánh</div>
                <div style={{ fontSize: '13.5px', color: '#0f172a', lineHeight: 1.5 }}>
                  {complaint.complaintDescriptions || 'Chưa ghi nhận mô tả chi tiết.'}
                </div>
              </div>
              <div style={{ padding: '12px 14px', borderRadius: '10px', border: '1px solid #a7f3d0', background: '#ecfdf5', display: 'grid', gap: '8px' }}>
                <div style={{ fontSize: '12px', fontWeight: 700, color: '#065f46' }}>Ghi chú &amp; Phương án xử lý của Đại lý / NPP</div>
                <textarea
                  rows="3"
                  className="vc-input"
                  style={{ width: '100%', background: '#ffffff' }}
                  placeholder="Nhập nội dung làm việc với khách hàng, phương án khắc phục kỹ thuật..."
                  value={processNote}
                  onChange={(e) => setProcessNote(e.target.value)}
                />
                <div style={{ display: 'flex', gap: '8px', flexWrap: 'wrap' }}>
                  <button type="button" className="vc-btn" disabled={busy} onClick={() => updateStatus(complaint.complaintStatus === 'P' ? 'A1' : complaint.complaintStatus)}>
                    Lưu ghi chú xử lý
                  </button>
                  {complaint.complaintStatus !== 'F' && complaint.complaintStatus !== 'C' ? (
                    <button type="button" className="vc-btn vc-btn-primary" disabled={busy} onClick={() => updateStatus('F')}>
                      Lưu &amp; Chốt Hoàn tất (F)
                    </button>
                  ) : null}
                </div>
              </div>
            </div>
          </div>
        </>
      ) : null}

      {tab === 'ticket' ? (
        <div className="vc-card" style={{ display: 'grid', gap: '14px' }}>
          <h3 style={{ margin: 0, fontSize: '15px', color: '#0c1f3f' }}>
            eTicket Đồng bộ &amp; Phân luồng Xử lý Đại lý ({linkedTickets.length})
          </h3>
          {linkedTickets[0] ? (
            <KeyValGrid
              rows={[
                { k: 'Mã eTicket chính', v: linkedTickets[0].ticketID },
                { k: 'Tiêu đề eTicket', v: linkedTickets[0].ticketName },
                { k: 'Bộ phận phụ trách', v: linkedTickets[0].departmentName || 'CSKH Đại lý' },
                { k: 'Mức SLA', v: linkedTickets[0].slaLevel || '—' },
                { k: 'Độ ưu tiên', v: linkedTickets[0].ticketPriority || '—' },
                { k: 'Trạng thái eTicket', v: linkedTickets[0].ticketStatus || '—' }
              ]}
            />
          ) : null}
          <div data-no-row-detail="true">
            <VinaDataGrid
              rows={linkedTickets}
              rowKey={(r) => r.ticketID}
              emptyText="Chưa có eTicket liên kết với khiếu nại này."
              columns={[
                { key: 'ticketID', header: 'Mã Ticket', nowrap: true },
                { key: 'ticketName', header: 'Tiêu đề xử lý' },
                { key: 'customerName', header: 'Khách hàng' },
                { key: 'customerPhoneNo', header: 'SĐT', nowrap: true },
                { key: 'departmentName', header: 'Bộ phận' },
                { key: 'slaLevel', header: 'SLA', nowrap: true },
                { key: 'ticketPriority', header: 'Ưu tiên', nowrap: true },
                { key: 'ticketStatus', header: 'Trạng thái', nowrap: true }
              ]}
            />
          </div>
        </div>
      ) : null}

      {tab === 'calls' ? (
        <div style={{ display: 'grid', gap: '14px' }}>
          <div className="vc-card" style={{ display: 'grid', gap: '10px' }}>
            <h3 style={{ margin: 0, fontSize: '15px', color: '#0c1f3f' }}>
              Hàng đợi Tổng đài Callback liên quan ({linkedCallbacks.length})
            </h3>
            <div data-no-row-detail="true">
              <VinaDataGrid
                rows={linkedCallbacks}
                rowKey={(r) => r.callBackId}
                emptyText="Chưa có cuộc gọi nhỡ / Callback liên quan."
                columns={[
                  { key: 'callBackId', header: 'Mã Callback', nowrap: true },
                  { key: 'dealerName', header: 'Đại lý' },
                  { key: 'remoteNumber', header: 'SĐT Gọi nhỡ', nowrap: true },
                  { key: 'callBranchQueueName', header: 'Nhánh Queue' },
                  { key: 'agentName', header: 'Agent phụ trách' },
                  { key: 'timeDifferenceSec', header: 'Độ trễ (s)', numeric: true },
                  {
                    key: 'callBackStatus',
                    header: 'Trạng thái',
                    nowrap: true,
                    render: (v) => (
                      <span className={`hcc-badge ${v === 'COMPLETED' ? 'hcc-badge-ok' : v === 'PENDING' ? 'hcc-badge-danger' : 'hcc-badge-warn'}`}>
                        {v}
                      </span>
                    )
                  },
                  {
                    key: 'actions',
                    header: 'Thao tác',
                    nowrap: true,
                    render: (_, row) =>
                      row.callBackStatus !== 'COMPLETED' ? (
                        <button type="button" className="vc-btn vc-btn-primary" onClick={() => completeCallback(row)}>
                          Xác nhận đã gọi
                        </button>
                      ) : (
                        'Hoàn tất'
                      )
                  }
                ]}
              />
            </div>
          </div>

          <div className="vc-card" style={{ display: 'grid', gap: '10px' }}>
            <h3 style={{ margin: 0, fontSize: '15px', color: '#0c1f3f' }}>
              Lịch sử Cuộc gọi Chăm sóc 72h liên quan ({linkedCareCalls.length})
            </h3>
            <div data-no-row-detail="true">
              <VinaDataGrid
                rows={linkedCareCalls}
                rowKey={(r, i) => r.callId || r.id || i}
                emptyText="Chưa có lịch sử cuộc gọi 72h khớp SĐT hoặc mã hồ sơ."
                columns={[
                  { key: 'cusCareCodeSys', header: 'Mã 72h', nowrap: true },
                  { key: 'remoteNumber', header: 'SĐT khách', nowrap: true },
                  { key: 'outcome', header: 'Kết quả', nowrap: true },
                  { key: 'satisfactionScore', header: 'Điểm hài lòng', numeric: true },
                  { key: 'talkTimeSec', header: 'Thời lượng (s)', numeric: true },
                  { key: 'logLUBy', header: 'Nhân viên gọi', nowrap: true },
                  { key: 'remark', header: 'Ghi chú cuộc gọi' }
                ]}
              />
            </div>
          </div>
        </div>
      ) : null}

      {tab === 'vehicle' ? (
        <div style={{ display: 'grid', gap: '14px' }}>
          <div className="vc-card" style={{ display: 'grid', gap: '12px' }}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: '8px' }}>
              <h3 style={{ margin: 0, fontSize: '15px', color: '#0c1f3f' }}>Thông tin Xe VIN &amp; Chủ sở hữu</h3>
              {targetVin ? (
                <button type="button" className="vc-btn vc-btn-primary" onClick={() => onOpenVehicle?.(targetVin)}>
                  Mở Hồ sơ Xe 360° ({targetVin}) →
                </button>
              ) : null}
            </div>
            <KeyValGrid
              rows={[
                { k: 'Số khung VIN', v: targetVin || '—' },
                { k: 'Biển số xe', v: matchedVehicle?.plateNo || complaint.plateNo || '—' },
                { k: 'Dòng xe', v: matchedVehicle?.modelName || complaint.modelName || '—' },
                { k: 'Chủ xe', v: matchedVehicle?.customerName || complaint.customerName || '—' },
                { k: 'SĐT chủ xe', v: matchedVehicle?.customerPhone || complaint.customerPhone || '—' },
                { k: 'Số Km hiện tại', v: matchedVehicle?.currentKm != null ? `${Number(matchedVehicle.currentKm).toLocaleString('vi-VN')} km` : '—' },
                { k: 'Số thẻ Hội viên', v: matchedVehicle?.memberNo || 'Chưa cấp thẻ' },
                { k: 'Hạng thẻ / Điểm', v: matchedVehicle ? `${matchedVehicle.cardTypeUse || '—'} · ${Number(matchedVehicle.pointAvail || 0).toLocaleString('vi-VN')} điểm` : '—' }
              ]}
            />
          </div>

          <div className="vc-card" style={{ display: 'grid', gap: '10px' }}>
            <h3 style={{ margin: 0, fontSize: '15px', color: '#0c1f3f' }}>
              Lịch hẹn gần nhất ({vehicleApts.length}) &amp; Lệnh sửa chữa RO ({vehicleRos.length})
            </h3>
            <div data-no-row-detail="true">
              <VinaDataGrid
                rows={vehicleRos}
                rowKey={(r) => r.roNo}
                emptyText="Chưa có lịch sử Lệnh sửa chữa RO cho xe này."
                columns={[
                  { key: 'roNo', header: 'Số RO', nowrap: true },
                  { key: 'dealerName', header: 'Đại lý' },
                  { key: 'plateNo', header: 'Biển số', nowrap: true },
                  { key: 'serviceAdvisor', header: 'CVDV' },
                  { key: 'totalAmount', header: 'Tổng tiền', numeric: true, render: (v) => fmtMoney(v) },
                  { key: 'stageStatus', header: 'Công đoạn', nowrap: true }
                ]}
              />
            </div>
          </div>
        </div>
      ) : null}
    </div>
  );
}

/* ============================================================================
 * 2. FULL-PAGE VEHICLE 360° DETAIL: /vehicles/:vin  (5 tabs)
 * ============================================================================ */
export function HccVehicleDetailPage({ vin, onBack, onOpenComplaint, onNotify }) {
  const [tab, setTab] = useState('profile');
  const [loading, setLoading] = useState(true);
  const [vehicle, setVehicle] = useState(null);
  const [members, setMembers] = useState([]);
  const [appointments, setAppointments] = useState([]);
  const [noShows, setNoShows] = useState([]);
  const [ros, setRos] = useState([]);
  const [care72h, setCare72h] = useState([]);
  const [careCalls, setCareCalls] = useState([]);
  const [callbacks, setCallbacks] = useState([]);
  const [vinSurveys, setVinSurveys] = useState([]);
  const [complaints, setComplaints] = useState([]);
  const [reminders, setReminders] = useState([]);
  const [careCars, setCareCars] = useState([]);
  const [mediaUrls, setMediaUrls] = useState(() => {
    try { return window.localStorage.getItem(`minihcc_vin_media_${vin}`) || ''; }
    catch (err) { console.warn('Đọc media xe từ localStorage thất bại:', err); return ''; }
  });
  const [mediaDraft, setMediaDraft] = useState('');

  useEffect(() => {
    try {
      setMediaUrls(window.localStorage.getItem(`minihcc_vin_media_${vin}`) || '');
    } catch (err) {
      console.warn('Đồng bộ media xe theo VIN từ localStorage thất bại:', err);
      setMediaUrls('');
    }
    setMediaDraft('');
  }, [vin]);

  const loadAll = useCallback(async () => {
    setLoading(true);
    try {
      const [gar, mems, apts, ns, roList, c72, calls, cbs, vs, comps, rems, cc] = await Promise.all([
        apiFetch('/api/garage').catch(() => []),
        apiFetch('/api/members').catch(() => []),
        apiFetch('/api/appointments').catch(() => []),
        apiFetch('/api/noshows').catch(() => []),
        apiFetch('/api/ro-history').catch(() => []),
        apiFetch('/api/care72h').catch(() => []),
        apiFetch('/api/care72h/calls').catch(() => []),
        apiFetch('/api/callbacks').catch(() => []),
        apiFetch('/api/vin-surveys').catch(() => []),
        apiFetch('/api/complaints').catch(() => []),
        apiFetch('/api/reminders').catch(() => []),
        apiFetch('/api/care-cars').catch(() => [])
      ]);

      const keyLow = String(vin || '').trim().toLowerCase();
      const matchKey = (x) =>
        String(x?.vin || '').toLowerCase() === keyLow ||
        String(x?.plateNo || '').toLowerCase() === keyLow ||
        String(x?.carNo || '').toLowerCase() === keyLow;

      const foundCar = (gar || []).find(matchKey) || null;
      const plateLow = String(foundCar?.plateNo || '').toLowerCase();
      const phone = foundCar?.customerPhone || '';

      const matchRelated = (x) =>
        matchKey(x) ||
        (plateLow && (String(x?.plateNo || '').toLowerCase() === plateLow || String(x?.carNo || '').toLowerCase() === plateLow)) ||
        (phone && (x?.customerPhone === phone || x?.customerPhoneNo === phone || x?.remoteNumber === phone));

      const fallbackSource =
        foundCar ||
        (apts || []).find(matchKey) ||
        (roList || []).find(matchKey) ||
        (comps || []).find(matchKey) ||
        (vs || []).find(matchKey) ||
        (mems || []).find(matchKey) ||
        null;

      setVehicle(
        fallbackSource
          ? {
              vin: fallbackSource.vin || vin,
              plateNo: fallbackSource.plateNo || fallbackSource.carNo || '—',
              modelName: fallbackSource.modelName || '—',
              customerCode: fallbackSource.customerCode || '—',
              customerName: fallbackSource.customerName || '—',
              customerPhone: fallbackSource.customerPhone || fallbackSource.customerPhoneNo || '—',
              currentKm: fallbackSource.currentKm ?? fallbackSource.km ?? null,
              memberNo: fallbackSource.memberNo || '',
              cardTypeUse: fallbackSource.cardTypeUse || 'Standard',
              pointAvail: fallbackSource.pointAvail ?? 0,
              dealerCode: fallbackSource.dealerCode || fallbackSource.dlCodeRegis || '—',
              dealerName: fallbackSource.dealerName || '—'
            }
          : null
      );
      setMembers((mems || []).filter(matchRelated));
      setAppointments((apts || []).filter(matchRelated));
      setNoShows((ns || []).filter(matchRelated));
      setRos((roList || []).filter(matchRelated));
      setCare72h((c72 || []).filter(matchRelated));
      setCareCalls((calls || []).filter(matchRelated));
      setCallbacks((cbs || []).filter(matchRelated));
      setVinSurveys((vs || []).filter(matchRelated));
      setComplaints((comps || []).filter(matchRelated));
      setReminders((rems || []).filter(matchRelated));
      setCareCars((cc || []).filter(matchRelated));
    } catch (e) {
      onNotify?.(e.message || 'Không tải được Hồ sơ Xe 360°.', true);
    } finally {
      setLoading(false);
    }
  }, [vin, onNotify]);

  useEffect(() => {
    setTab('profile');
    loadAll();
  }, [loadAll]);

  const exportRows = useCallback(() => {
    return [
      ['Số khung VIN', vehicle?.vin || vin],
      ['Biển số xe', vehicle?.plateNo || '—'],
      ['Dòng xe', vehicle?.modelName || '—'],
      ['Chủ xe', `${vehicle?.customerName || '—'} (${vehicle?.customerPhone || '—'})`],
      ['Số Km hiện tại', vehicle?.currentKm != null ? `${vehicle.currentKm} km` : '—'],
      ['Thẻ Hội viên / Hạng / Điểm', `${vehicle?.memberNo || 'Chưa cấp'} · ${vehicle?.cardTypeUse || '—'} · ${vehicle?.pointAvail ?? 0} điểm`],
      ['Lịch hẹn / RO / No-Show', `${appointments.length} lịch hẹn · ${ros.length} RO · ${noShows.length} No-Show`],
      ['Chăm sóc 72h / Khảo sát VIN', `${care72h.length} lượt 72h · ${vinSurveys.length} khảo sát VIN`],
      ['Khiếu nại / Nhắc bảo dưỡng', `${complaints.length} khiếu nại · ${reminders.length} nhắc BD`]
    ];
  }, [vehicle, vin, appointments.length, ros.length, noShows.length, care72h.length, vinSurveys.length, complaints.length, reminders.length]);

  useVinaPageExport(
    {
      title: `Hồ sơ Xe 360° — ${vehicle?.plateNo || vin}`,
      onExportExcel: () =>
        exportCurrentTable('xlsx', `HoSo_Xe360_${vehicle?.vin || vin}`, ['Hạng mục', 'Thông tin tổng hợp'], exportRows()),
      onExportPdf: () =>
        exportCurrentTable('pdf', `HoSo_Xe360_${vehicle?.vin || vin}`, ['Hạng mục', 'Thông tin tổng hợp'], exportRows())
    },
    [vehicle, vin, exportRows]
  );

  const changeAptStatus = async (row, status) => {
    try {
      await apiFetch(`/api/appointments/${encodeURIComponent(row.appointmentCodeSys)}/status`, {
        method: 'PATCH',
        body: JSON.stringify({ status })
      });
      onNotify?.(`Đã cập nhật lịch hẹn ${row.appointmentCodeSys} → ${status}`);
      await loadAll();
    } catch (e) {
      onNotify?.(e.message, true);
    }
  };

  const advanceRoStage = async (row, stageStatus) => {
    try {
      await apiFetch(`/api/ro-history/${encodeURIComponent(row.roNo)}/stage`, {
        method: 'PATCH',
        body: JSON.stringify({ stageStatus })
      });
      onNotify?.(`Cập nhật tiến độ RO ${row.roNo} → ${stageStatus}`);
      await loadAll();
    } catch (e) {
      onNotify?.(e.message, true);
    }
  };

  const sendReminderZalo = async (row) => {
    try {
      await apiFetch(`/api/reminders/${encodeURIComponent(row.cusReminderCodeSys)}/send-zalo`, { method: 'POST' });
      onNotify?.(`Đã gửi Zalo ZNS nhắc bảo dưỡng đến ${row.customerName}.`);
      await loadAll();
    } catch (e) {
      onNotify?.(e.message, true);
    }
  };

  if (loading) {
    return (
      <div className="vc-card" style={{ padding: '28px', textAlign: 'center', color: '#64748b' }}>
        Đang tải Hồ sơ Xe 360° ({vin})...
      </div>
    );
  }

  if (!vehicle) {
    return (
      <div className="vc-card" style={{ display: 'grid', gap: '12px' }}>
        <h2 style={{ margin: 0, fontSize: '18px' }}>Không tìm thấy Hồ sơ Xe ({vin})</h2>
        <div>
          <button type="button" className="vc-btn vc-btn-primary" onClick={() => onBack?.('garage')}>
            ← Quay lại Garage Xe &amp; Hội viên
          </button>
        </div>
      </div>
    );
  }

  const avgNps = vinSurveys.length
    ? (vinSurveys.reduce((s, x) => s + Number(x.npsScore || x.ratingVehicle || 0), 0) / vinSurveys.length).toFixed(1)
    : '—';

  const fallbackCarImg = buildHccVehicleSvg(vehicle.plateNo, vehicle.modelName);
  const mediaList = splitHccMediaUrls(mediaUrls);
  const saveMediaList = (nextList) => {
    const joined = nextList.join('\n');
    setMediaUrls(joined);
    try {
      if (joined) window.localStorage.setItem(`minihcc_vin_media_${vin}`, joined);
      else window.localStorage.removeItem(`minihcc_vin_media_${vin}`);
    } catch (e) {
      console.warn('Lưu media xe vào localStorage thất bại:', e);
      onNotify?.('Không thể lưu danh sách ảnh xe vào bộ nhớ trình duyệt.', true);
    }
  };

  return (
    <div style={{ display: 'grid', gap: '14px' }}>
      <div className="vc-card" style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: '12px', flexWrap: 'wrap' }}>
        <div style={{ display: 'flex', gap: '12px', alignItems: 'center', flexWrap: 'wrap' }}>
          <img
            src={mediaList.find((u) => classifyHccMedia(u) === 'image') || fallbackCarImg}
            alt={vehicle.plateNo || vehicle.vin}
            style={{ width: 84, height: 52, objectFit: 'cover', borderRadius: 8, border: '1px solid #cbd5e1', flexShrink: 0 }}
            onError={(e) => { e.currentTarget.onerror = null; e.currentTarget.src = fallbackCarImg; }}
          />
          <div style={{ display: 'grid', gap: '6px' }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: '8px', flexWrap: 'wrap' }}>
              <button type="button" className="vc-btn" onClick={() => onBack?.('garage')}>
                ← Garage Xe &amp; Xưởng
              </button>
              <span className="hcc-badge hcc-badge-ok">{vehicle.cardTypeUse || 'Hội viên'}</span>
              {vehicle.memberNo ? <span className="hcc-badge hcc-badge-info">Thẻ: {vehicle.memberNo}</span> : null}
              {complaints.length > 0 ? <span className="hcc-badge hcc-badge-danger">{complaints.length} khiếu nại</span> : null}
            </div>
            <h2 className="hcc-section-title" style={{ margin: '2px 0 0' }}>
              Hồ sơ Xe 360°: {vehicle.plateNo} · {vehicle.modelName}
            </h2>
            <p className="hcc-section-sub" style={{ margin: 0 }}>
              VIN: <strong>{vehicle.vin}</strong> · Chủ xe: {vehicle.customerName} ({vehicle.customerPhone})
            </p>
          </div>
        </div>
      </div>

      <div className="hcc-tab-strip">
        <button type="button" className={`hcc-tab-btn ${tab === 'profile' ? 'active' : ''}`} onClick={() => setTab('profile')}>
          1. Hồ sơ Xe &amp; Hội viên Zalo
        </button>
        <button type="button" className={`hcc-tab-btn ${tab === 'workshop' ? 'active' : ''}`} onClick={() => setTab('workshop')}>
          2. Lịch hẹn &amp; Lệnh SC RO ({appointments.length + ros.length})
        </button>
        <button type="button" className={`hcc-tab-btn ${tab === 'care72h' ? 'active' : ''}`} onClick={() => setTab('care72h')}>
          3. Chăm sóc 72h &amp; Cuộc gọi ({care72h.length + careCalls.length + callbacks.length})
        </button>
        <button type="button" className={`hcc-tab-btn ${tab === 'surveys' ? 'active' : ''}`} onClick={() => setTab('surveys')}>
          4. Khảo sát VIN/NPS ({vinSurveys.length})
        </button>
        <button type="button" className={`hcc-tab-btn ${tab === 'complaints' ? 'active' : ''}`} onClick={() => setTab('complaints')}>
          5. Khiếu nại &amp; Nhắc bảo dưỡng ({complaints.length + reminders.length})
        </button>
      </div>

      {tab === 'profile' ? (
        <>
          <KpiGrid
            items={[
              { label: 'Số Km hiện tại', value: vehicle.currentKm != null ? `${Number(vehicle.currentKm).toLocaleString('vi-VN')} km` : '—', color: '#00703c' },
              { label: 'Điểm Hội viên khả dụng', value: Number(vehicle.pointAvail || 0).toLocaleString('vi-VN'), sub: `Hạng ${vehicle.cardTypeUse || '—'} · Thẻ ${vehicle.memberNo || 'Chưa cấp'}` },
              { label: 'Lượt Dịch vụ Xưởng', value: `${ros.length} RO · ${appointments.length} Hẹn`, sub: `${noShows.length} lượt No-Show` },
              { label: 'Chỉ số NPS / Khiếu nại', value: `${avgNps} / ${complaints.length} KN`, sub: `${vinSurveys.length} khảo sát VIN` }
            ]}
          />
          <div className="vc-card" style={{ display: 'grid', gap: '12px' }}>
            <h3 style={{ margin: 0, fontSize: '15px', color: '#0c1f3f' }}>Thông tin Chi tiết Xe &amp; Chủ sở hữu</h3>
            <KeyValGrid
              rows={[
                { k: 'Số khung VIN', v: vehicle.vin },
                { k: 'Biển số xe', v: vehicle.plateNo },
                { k: 'Dòng xe / Phiên bản', v: vehicle.modelName },
                { k: 'Mã khách hàng', v: vehicle.customerCode },
                { k: 'Họ tên chủ xe', v: vehicle.customerName },
                { k: 'Số điện thoại', v: vehicle.customerPhone },
                { k: 'Số thẻ Hội viên', v: vehicle.memberNo || 'Chưa cấp' },
                { k: 'Hạng thẻ hiện tại', v: vehicle.cardTypeUse || '—' },
                { k: 'Điểm tích lũy khả dụng', v: Number(vehicle.pointAvail || 0).toLocaleString('vi-VN') },
                { k: 'Đại lý quản lý', v: vehicle.dealerName !== '—' ? vehicle.dealerName : vehicle.dealerCode }
              ]}
            />
          </div>
          <div className="vc-card" style={{ display: 'grid', gap: '10px' }}>
            <h3 style={{ margin: 0, fontSize: '15px', color: '#0c1f3f' }}>Ảnh, Video Kiểm tra Xưởng &amp; Tài liệu PDF Xe</h3>
            <div style={{ display: 'flex', gap: '8px', flexWrap: 'wrap', alignItems: 'center' }}>
              <input
                type="text"
                style={{ flex: 1, minWidth: '210px', padding: '7px 10px', borderRadius: '8px', border: '1px solid #cbd5e1' }}
                value={mediaDraft}
                onChange={(e) => setMediaDraft(e.target.value)}
                placeholder="Dán URL Ảnh / Video / PDF hoặc data: URI..."
              />
              <button
                type="button"
                className="vc-btn"
                onClick={() => {
                  const parts = splitHccMediaUrls(mediaDraft);
                  if (!parts.length) return;
                  saveMediaList([...mediaList, ...parts.filter((p) => !mediaList.includes(p))]);
                  setMediaDraft('');
                }}
              >
                + Thêm URL
              </button>
              <input
                type="file"
                accept="image/*,video/*,application/pdf"
                onChange={(e) => {
                  const f = e.target.files?.[0];
                  e.target.value = '';
                  if (!f) return;
                  const reader = new FileReader();
                  reader.onload = () => {
                    const dataUrl = String(reader.result || '');
                    if (dataUrl) saveMediaList([...mediaList, dataUrl]);
                  };
                  reader.readAsDataURL(f);
                }}
              />
              {mediaList.length > 0 && (
                <button type="button" className="vc-btn" onClick={() => saveMediaList([])}>Xóa media</button>
              )}
            </div>
            <div style={{ display: 'flex', gap: '10px', flexWrap: 'wrap', alignItems: 'center' }}>
              {(mediaList.length > 0 ? mediaList : [fallbackCarImg]).map((url, idx) => {
                const kind = classifyHccMedia(url);
                if (kind === 'video') {
                  return <video key={`${idx}-v`} src={url} controls preload="metadata" style={{ width: 230, maxHeight: 140, borderRadius: 8, border: '1px solid #cbd5e1', background: '#0f172a' }} />;
                }
                if (kind === 'pdf') {
                  return <a key={`${idx}-p`} href={url} target="_blank" rel="noopener noreferrer" className="vc-btn">Tài liệu PDF #{idx + 1} ↗</a>;
                }
                return (
                  <img
                    key={`${idx}-i`}
                    src={url}
                    alt={vehicle.plateNo || vehicle.vin}
                    style={{ width: 92, height: 58, objectFit: 'cover', borderRadius: 8, border: '1px solid #cbd5e1', display: 'block' }}
                    onError={(e) => { e.currentTarget.onerror = null; e.currentTarget.src = fallbackCarImg; }}
                  />
                );
              })}
            </div>
          </div>
          <div className="vc-card" style={{ display: 'grid', gap: '10px' }}>
            <h3 style={{ margin: 0, fontSize: '15px', color: '#0c1f3f' }}>
              Hồ sơ Đăng ký Hội viên Zalo MiniApp &amp; Đồng thuận NĐ 13/2023 ({members.length})
            </h3>
            <div data-no-row-detail="true">
              <VinaDataGrid
                rows={members}
                rowKey={(r) => r.reqMemberRegisterCode}
                emptyText="Chưa có yêu cầu đăng ký Hội viên Zalo MiniApp cho xe này."
                columns={[
                  { key: 'reqMemberRegisterCode', header: 'Mã ĐK', nowrap: true },
                  { key: 'dlCodeRegis', header: 'Đại lý', nowrap: true },
                  { key: 'customerName', header: 'Họ và tên' },
                  { key: 'customerPhoneNo', header: 'SĐT', nowrap: true },
                  {
                    key: 'consentProfileAndLogin',
                    header: 'Đồng thuận NĐ 13',
                    nowrap: true,
                    render: (v, row) => (
                      <span className={`hcc-badge ${v ? 'hcc-badge-ok' : 'hcc-badge-danger'}`}>
                        {v ? (row.consentPreferencesAndAiHistory ? 'Mức 1+2' : 'Mức 1') : 'Chưa'}
                      </span>
                    )
                  },
                  { key: 'reqMemberRegisterStatus', header: 'Trạng thái', nowrap: true }
                ]}
              />
            </div>
          </div>
        </>
      ) : null}

      {tab === 'workshop' ? (
        <div style={{ display: 'grid', gap: '14px' }}>
          <div className="vc-card" style={{ display: 'grid', gap: '10px' }}>
            <h3 style={{ margin: 0, fontSize: '15px', color: '#0c1f3f' }}>Lịch hẹn Dịch vụ Xưởng 3S ({appointments.length})</h3>
            <div data-no-row-detail="true">
              <VinaDataGrid
                rows={appointments}
                rowKey={(r) => r.appointmentCodeSys}
                emptyText="Chưa có lịch hẹn dịch vụ cho xe này."
                columns={[
                  { key: 'appointmentCodeSys', header: 'Mã Hẹn', nowrap: true },
                  { key: 'dealerName', header: 'Đại lý' },
                  { key: 'appointmentTypeName', header: 'Loại hẹn' },
                  { key: 'appointmentRequest', header: 'Yêu cầu DV' },
                  {
                    key: 'appointmentStatus',
                    header: 'Trạng thái',
                    nowrap: true,
                    render: (v) => {
                      const cfg = APT_STATUS[v] || { text: v, cls: 'hcc-badge-muted' };
                      return <span className={`hcc-badge ${cfg.cls}`}>{cfg.text}</span>;
                    }
                  },
                  {
                    key: 'actions',
                    header: 'Điều chuyển',
                    nowrap: true,
                    render: (_, row) => (
                      <div style={{ display: 'flex', gap: '6px' }}>
                        {row.appointmentStatus !== 'F' ? (
                          <button type="button" className="vc-btn" onClick={() => changeAptStatus(row, 'F')}>Hoàn tất</button>
                        ) : null}
                        {row.appointmentStatus !== 'N' && row.appointmentStatus !== 'F' ? (
                          <button type="button" className="vc-btn" onClick={() => changeAptStatus(row, 'N')}>Báo No-Show</button>
                        ) : null}
                      </div>
                    )
                  }
                ]}
              />
            </div>
          </div>

          <div className="vc-card" style={{ display: 'grid', gap: '10px' }}>
            <h3 style={{ margin: 0, fontSize: '15px', color: '#0c1f3f' }}>Lịch sử Lệnh sửa chữa Xưởng RO ({ros.length})</h3>
            <div data-no-row-detail="true">
              <VinaDataGrid
                rows={ros}
                rowKey={(r) => r.roNo}
                emptyText="Chưa có Lệnh sửa chữa RO cho xe này."
                columns={[
                  { key: 'roNo', header: 'Số RO', nowrap: true },
                  { key: 'dealerName', header: 'Đại lý' },
                  { key: 'serviceAdvisor', header: 'CVDV' },
                  { key: 'totalAmount', header: 'Tổng tiền', numeric: true, render: (v) => fmtMoney(v) },
                  { key: 'stageStatus', header: 'Công đoạn', nowrap: true },
                  {
                    key: 'actions',
                    header: 'Chuyển công đoạn',
                    nowrap: true,
                    render: (_, row) => (
                      <select
                        className="vc-select"
                        value={row.stageStatus}
                        onChange={(e) => advanceRoStage(row, e.target.value)}
                      >
                        <option value="TiepNhan">Tiếp nhận</option>
                        <option value="DangSuaChua">Đang sửa chữa</option>
                        <option value="ChoPhuTung">Chờ phụ tùng</option>
                        <option value="KiemTraCL">Kiểm tra CL</option>
                        <option value="SanSangGiao">Sẵn sàng giao</option>
                        <option value="DaGiaoXe">Đã giao xe</option>
                      </select>
                    )
                  }
                ]}
              />
            </div>
          </div>
        </div>
      ) : null}

      {tab === 'care72h' ? (
        <div style={{ display: 'grid', gap: '14px' }}>
          <div className="vc-card" style={{ display: 'grid', gap: '10px' }}>
            <h3 style={{ margin: 0, fontSize: '15px', color: '#0c1f3f' }}>Hàng đợi Chăm sóc 72h sau dịch vụ ({care72h.length})</h3>
            <div data-no-row-detail="true">
              <VinaDataGrid
                rows={care72h}
                rowKey={(r) => r.cusCareCodeSys}
                emptyText="Chưa có lượt chăm sóc 72h cho xe này."
                columns={[
                  { key: 'cusCareCodeSys', header: 'Mã 72h', nowrap: true },
                  { key: 'dealerName', header: 'Đại lý' },
                  { key: 'roNo', header: 'Số RO', nowrap: true },
                  { key: 'satisfactionScore', header: 'Điểm CSAT', numeric: true },
                  {
                    key: 'cusCareStatus',
                    header: 'Trạng thái',
                    nowrap: true,
                    render: (v) => {
                      const cfg = CARE_STATUS[v] || { text: v, cls: 'hcc-badge-muted' };
                      return <span className={`hcc-badge ${cfg.cls}`}>{cfg.text}</span>;
                    }
                  },
                  { key: 'remark', header: 'Ghi chú' }
                ]}
              />
            </div>
          </div>

          <div className="vc-card" style={{ display: 'grid', gap: '10px' }}>
            <h3 style={{ margin: 0, fontSize: '15px', color: '#0c1f3f' }}>
              Nhật ký Cuộc gọi 72h ({careCalls.length}) &amp; Tổng đài Callback ({callbacks.length})
            </h3>
            <div data-no-row-detail="true">
              <VinaDataGrid
                rows={[
                  ...careCalls.map((c, i) => ({
                    id: `call-${c.callId || i}`,
                    channel: 'Gọi 72h',
                    code: c.cusCareCodeSys || '—',
                    agent: c.agentName || 'CSKH',
                    metric: `${c.satisfactionScore ?? '—'} điểm · ${c.talkTimeSec ?? 0}s`,
                    status: 'COMPLETED',
                    note: c.remark || '—'
                  })),
                  ...callbacks.map((cb) => ({
                    id: `cb-${cb.callBackId}`,
                    channel: 'Callback',
                    code: cb.callBackId,
                    agent: cb.agentName || 'Tổng đài',
                    metric: `Trễ ${cb.timeDifferenceSec ?? 0}s`,
                    status: cb.callBackStatus,
                    note: cb.callBranchQueueName || '—'
                  }))
                ]}
                rowKey={(r) => r.id}
                emptyText="Chưa có nhật ký cuộc gọi cho xe này."
                columns={[
                  { key: 'channel', header: 'Kênh', nowrap: true },
                  { key: 'code', header: 'Mã phiếu', nowrap: true },
                  { key: 'agent', header: 'Nhân viên' },
                  { key: 'metric', header: 'Chỉ số', nowrap: true },
                  { key: 'status', header: 'Trạng thái', nowrap: true },
                  { key: 'note', header: 'Ghi chú' }
                ]}
              />
            </div>
          </div>
        </div>
      ) : null}

      {tab === 'surveys' ? (
        <div className="vc-card" style={{ display: 'grid', gap: '10px' }}>
          <h3 style={{ margin: 0, fontSize: '15px', color: '#0c1f3f' }}>Khảo sát Giao xe theo VIN / Chỉ số NPS ({vinSurveys.length})</h3>
          <div data-no-row-detail="true">
            <VinaDataGrid
              rows={vinSurveys}
              rowKey={(r, i) => r.vinSurveyCodeSys || r.surveyCode || r.vin || i}
              emptyText="Chưa có dữ liệu khảo sát VIN/NPS cho xe này."
              columns={[
                { key: 'vinSurveyCodeSys', header: 'Mã KS', nowrap: true },
                { key: 'dealerName', header: 'Đại lý' },
                { key: 'ratingSale', header: 'Điểm Bán hàng', numeric: true },
                { key: 'ratingVehicle', header: 'Điểm Xe', numeric: true },
                { key: 'npsScore', header: 'Điểm NPS', numeric: true },
                { key: 'surveyStatus', header: 'Trạng thái', nowrap: true },
                { key: 'remark', header: 'Ý kiến khách hàng' }
              ]}
            />
          </div>
        </div>
      ) : null}

      {tab === 'complaints' ? (
        <div style={{ display: 'grid', gap: '14px' }}>
          <div className="vc-card" style={{ display: 'grid', gap: '10px' }}>
            <h3 style={{ margin: 0, fontSize: '15px', color: '#0c1f3f' }}>Hồ sơ Khiếu nại liên quan ({complaints.length})</h3>
            <div data-no-row-detail="true">
              <VinaDataGrid
                rows={complaints}
                rowKey={(r) => r.complaintCodeSys}
                onRowClick={(r) => onOpenComplaint?.(r.complaintCodeSys)}
                emptyText="Xe chưa phát sinh khiếu nại."
                columns={[
                  { key: 'complaintCode', header: 'Mã Khiếu nại', nowrap: true },
                  { key: 'ticketID', header: 'eTicket', nowrap: true },
                  { key: 'complaintTagName', header: 'Phân loại' },
                  { key: 'complaintLevelName', header: 'Mức SLA', nowrap: true },
                  {
                    key: 'complaintStatus',
                    header: 'Trạng thái',
                    nowrap: true,
                    render: (v) => {
                      const cfg = COMP_STATUS[v] || { text: v, cls: 'hcc-badge-muted' };
                      return <span className={`hcc-badge ${cfg.cls}`}>{cfg.text}</span>;
                    }
                  },
                  {
                    key: 'actions',
                    header: 'Chi tiết',
                    nowrap: true,
                    render: (_, row) => (
                      <button
                        type="button"
                        className="vc-btn"
                        onClick={(e) => {
                          e.stopPropagation();
                          onOpenComplaint?.(row.complaintCodeSys);
                        }}
                      >
                        Mở hồ sơ →
                      </button>
                    )
                  }
                ]}
              />
            </div>
          </div>

          <div className="vc-card" style={{ display: 'grid', gap: '10px' }}>
            <h3 style={{ margin: 0, fontSize: '15px', color: '#0c1f3f' }}>
              Nhắc Bảo dưỡng định kỳ ({reminders.length}) &amp; Chiến dịch CareCar ({careCars.length})
            </h3>
            <div data-no-row-detail="true">
              <VinaDataGrid
                rows={reminders}
                rowKey={(r) => r.cusReminderCodeSys}
                emptyText="Chưa có lịch nhắc bảo dưỡng cho xe này."
                columns={[
                  { key: 'cusReminderCodeSys', header: 'Mã Nhắc', nowrap: true },
                  { key: 'cusReminderType', header: 'Loại nhắc' },
                  { key: 'km', header: 'Km hiện tại', numeric: true },
                  { key: 'cusReminderKm', header: 'Mốc nhắc Km', numeric: true },
                  { key: 'reminderStatus', header: 'Trạng thái', nowrap: true },
                  {
                    key: 'actions',
                    header: 'Zalo ZNS',
                    nowrap: true,
                    render: (_, row) => (
                      <button type="button" className="vc-btn vc-btn-primary" onClick={() => sendReminderZalo(row)}>
                        Gửi ZNS nhắc
                      </button>
                    )
                  }
                ]}
              />
            </div>
          </div>
        </div>
      ) : null}
    </div>
  );
}
