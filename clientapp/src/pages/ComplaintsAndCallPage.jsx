import React, { useEffect, useState } from 'react';
import { VinaDataGrid, useVinaPageExport } from '../vinacore-ui';
import { apiFetch, downloadFile } from '../api';
import HccModal from '../components/HccModal';
import { statusText } from '../statusText';

const COMP_STATUS = {
  P: { text: 'Mới tiếp nhận', cls: 'hcc-badge-danger' },
  A1: { text: 'Đại lý đang xử lý', cls: 'hcc-badge-warn' },
  A2: { text: 'NPP hỗ trợ', cls: 'hcc-badge-info' },
  F: { text: 'Đã xử lý', cls: 'hcc-badge-ok' },
  C: { text: 'Đã đóng', cls: 'hcc-badge-muted' }
};

const EXPORT_META = {
  complaints: {
    scope: 'complaints',
    title: 'Quản lý Khiếu nại & Báo quá hạn',
    file: 'MiniHCC_KhieuNaiSLA'
  },
  tickets: {
    scope: 'tickets',
    title: 'Danh sách eTicket Hỗ trợ',
    file: 'MiniHCC_eTicketHoTro'
  },
  callbacks: {
    scope: 'callbacks',
    title: 'Tổng đài Callback & Báo cáo Cuộc gọi',
    file: 'MiniHCC_TongDaiCallback'
  }
};

export default function ComplaintsAndCallPage({ initialTab = 'complaints', refreshKey, onNotify, onTabChange, onOpenComplaint, onOpenVehicle }) {
  const [tab, setTab] = useState(initialTab);
  const [complaints, setComplaints] = useState([]);
  const [tickets, setTickets] = useState([]);
  const [callbacks, setCallbacks] = useState([]);
  const [callReport, setCallReport] = useState([]);

  const [newCompOpen, setNewCompOpen] = useState(false);
  const [compForm, setCompForm] = useState({
    dealerCode: 'VINACORE_HN',
    customerName: '',
    customerPhone: '',
    plateNo: '30K-451.18',
    vin: 'KMHJC81DXSU100201',
    modelName: 'VinaCore SUV-D Hybrid 2026',
    complaintTagCode: 'DV_SAU_SC',
    complaintLevelCode: 'L2',
    complaintSourceName: 'Hotline 1900',
    complaintDescriptions: ''
  });
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    setTab(initialTab);
  }, [initialTab]);

  const activeExport = EXPORT_META[tab] || EXPORT_META.complaints;
  useVinaPageExport(
    {
      title: activeExport.title,
      onExportExcel: () => downloadFile(`/api/export/excel?scope=${encodeURIComponent(activeExport.scope)}`, `${activeExport.file}.xlsx`),
      onExportPdf: () => downloadFile(`/api/export/pdf?scope=${encodeURIComponent(activeExport.scope)}`, `${activeExport.file}.pdf`)
    },
    [tab]
  );

  const selectTab = (next) => {
    setTab(next);
    onTabChange?.(next);
  };

  const loadAll = async () => {
    try {
      const [comps, tks, cbs, rpt] = await Promise.all([
        apiFetch('/api/complaints'),
        apiFetch('/api/tickets'),
        apiFetch('/api/callbacks'),
        apiFetch('/api/reports/call-detail')
      ]);
      setComplaints(comps || []);
      setTickets(tks || []);
      setCallbacks(cbs || []);
      setCallReport(rpt || []);
    } catch (e) {
      onNotify?.(e.message, true);
    }
  };

  useEffect(() => {
    loadAll();
  }, [refreshKey]);

  const createComplaint = async (e) => {
    e.preventDefault();
    setBusy(true);
    try {
      const res = await apiFetch('/api/complaints', {
        method: 'POST',
        body: JSON.stringify(compForm)
      });
      onNotify?.(`Đã mở Khiếu nại ${res.complaint.complaintCode} & eTicket ${res.ticket.ticketID}`);
      setNewCompOpen(false);
      setCompForm({ ...compForm, customerName: '', customerPhone: '', complaintDescriptions: '' });
      await loadAll();
    } catch (ex) {
      onNotify?.(ex.message, true);
    } finally {
      setBusy(false);
    }
  };

  const updateCompStatus = async (row, nextStatus) => {
    try {
      await apiFetch(`/api/complaints/${encodeURIComponent(row.complaintCodeSys)}/status`, {
        method: 'PATCH',
        body: JSON.stringify({
          status: nextStatus,
          processDescription: nextStatus === 'F' ? 'Đã liên hệ xử lý triệt để & khách xác nhận hài lòng' : 'Đang xử lý theo SLA'
        })
      });
      onNotify?.(`Đã chuyển trạng thái khiếu nại ${row.complaintCode} -> ${nextStatus}`);
      await loadAll();
    } catch (ex) {
      onNotify?.(ex.message, true);
    }
  };

  const completeCallback = async (row) => {
    try {
      await apiFetch(`/api/callbacks/${encodeURIComponent(row.callBackId)}/status`, {
        method: 'PATCH',
        body: JSON.stringify({ status: 'COMPLETED', remark: 'Đã gọi lại tư vấn xong' })
      });
      onNotify?.(`Đã hoàn tất gọi lại ${row.callBackId}.`);
      await loadAll();
    } catch (ex) {
      onNotify?.(ex.message, true);
    }
  };

  return (
    <div className="hcc-complaints-workspace" style={{ display: 'grid', gap: '14px' }}>
      <div className="hcc-section-header">
        <div>
          <h2 className="hcc-section-title">Quản lý Khiếu nại SLA, eTicket &amp; Tổng đài Callback</h2>
          <p className="hcc-section-sub">
            Theo dõi đồng bộ hồ sơ Khiếu nại (HCCComplaint) ↔ eTicket đa kênh ↔ Hàng đợi cuộc gọi nhỡ (CallCallBack)
          </p>
        </div>
      </div>

      <div className="hcc-tab-strip">
        <button type="button" className={`hcc-tab-btn ${tab === 'complaints' ? 'active' : ''}`} onClick={() => selectTab('complaints')}>
          Khiếu nại &amp; SLA (HCCComplaint)
        </button>
        <button type="button" className={`hcc-tab-btn ${tab === 'tickets' ? 'active' : ''}`} onClick={() => selectTab('tickets')}>
          eTicket Hỗ trợ (ETTicket)
        </button>
        <button type="button" className={`hcc-tab-btn ${tab === 'callbacks' ? 'active' : ''}`} onClick={() => selectTab('callbacks')}>
          Tổng đài Callback &amp; Báo cáo Call
        </button>
      </div>

      {tab === 'complaints' ? (
        <div data-no-row-detail="true">
          <VinaDataGrid
            rows={complaints}
            rowKey={(r) => r.complaintCodeSys}
            onRowClick={(row) => onOpenComplaint?.(row.complaintCodeSys)}
            toolbarExtra={
              <button type="button" className="vc-btn vc-btn-primary" onClick={() => setNewCompOpen(true)}>
                + Mở Khiếu nại mới
              </button>
            }
            columns={[
              { key: 'complaintCode', header: 'Mã Khiếu nại', nowrap: true },
              { key: 'ticketID', header: 'eTicket', nowrap: true },
              { key: 'dealerCode', header: 'Đại lý', nowrap: true },
              { key: 'customerName', header: 'Khách hàng' },
              { key: 'customerPhone', header: 'SĐT', nowrap: true },
              {
                key: 'plateNo',
                header: 'Biển số',
                nowrap: true,
                render: (v, row) =>
                  row.vin || v ? (
                    <button
                      type="button"
                      className="vc-btn"
                      style={{ padding: '2px 8px', fontSize: '12px' }}
                      onClick={(e) => {
                        e.stopPropagation();
                        onOpenVehicle?.(row.vin || v);
                      }}
                    >
                      {v || row.vin}
                    </button>
                  ) : (
                    '—'
                  )
              },
              { key: 'complaintTagName', header: 'Phân loại' },
              { key: 'complaintLevelName', header: 'Cấp độ', nowrap: true },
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
                header: 'Xử lý SLA',
                nowrap: true,
                render: (_, row) => (
                  <div style={{ display: 'flex', gap: '6px' }} onClick={(e) => e.stopPropagation()}>
                    <button type="button" className="vc-btn" onClick={() => onOpenComplaint?.(row.complaintCodeSys)}>Chi tiết</button>
                    {row.complaintStatus === 'P' ? (
                      <button type="button" className="vc-btn" onClick={() => updateCompStatus(row, 'A1')}>Nhận xử lý</button>
                    ) : null}
                    {row.complaintStatus !== 'F' && row.complaintStatus !== 'C' ? (
                      <button type="button" className="vc-btn vc-btn-primary" onClick={() => updateCompStatus(row, 'F')}>Hoàn tất</button>
                    ) : null}
                  </div>
                )
              }
            ]}
          />
        </div>
      ) : null}

      {tab === 'tickets' ? (
        <VinaDataGrid
          rows={tickets}
          rowKey={(r) => r.ticketID}
          columns={[
            { key: 'ticketID', header: 'Mã Ticket', nowrap: true },
            { key: 'ticketName', header: 'Tiêu đề xử lý' },
            { key: 'customerName', header: 'Khách hàng' },
            { key: 'customerPhoneNo', header: 'SĐT', nowrap: true },
            { key: 'departmentName', header: 'Bộ phận' },
            { key: 'slaLevel', header: 'Mức SLA', nowrap: true },
            { key: 'ticketPriority', header: 'Ưu tiên', nowrap: true },
            { key: 'ticketStatus', header: 'Trạng thái', nowrap: true, render: (v) => statusText('ticketStatus', v) }
          ]}
        />
      ) : null}

      {tab === 'callbacks' ? (
        <div style={{ display: 'grid', gap: '16px' }}>
          <VinaDataGrid
            rows={callbacks}
            rowKey={(r) => r.callBackId}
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
                    {statusText('callBackStatus', v)}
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
                    'Xong'
                  )
              }
            ]}
          />

          <div className="vc-card">
            <h3 style={{ margin: '0 0 10px', fontSize: '15px', color: '#0c1f3f' }}>
              Báo cáo Tổng đài Callback theo Đại lý (RptCallDetail)
            </h3>
            <VinaDataGrid
              rows={callReport}
              rowKey={(r) => r.dealerCode}
              columns={[
                { key: 'dealerCode', header: 'Mã ĐL', nowrap: true },
                { key: 'dealerName', header: 'Đại lý' },
                { key: 'totalMissedCalls', header: 'Tổng gọi nhỡ', numeric: true },
                { key: 'completedCallbacks', header: 'Đã gọi lại', numeric: true },
                { key: 'pendingCallbacks', header: 'Đang chờ', numeric: true },
                { key: 'avgResponseSec', header: 'Phản hồi TB (s)', numeric: true },
                { key: 'callbackRate', header: 'Tỷ lệ (%)', numeric: true, render: (v) => `${v}%` }
              ]}
            />
          </div>
        </div>
      ) : null}

      {newCompOpen ? (
        <HccModal title="Mở Hồ sơ Khiếu nại & eTicket Mới" onClose={() => setNewCompOpen(false)}>
          <form onSubmit={createComplaint} style={{ display: 'grid', gap: '12px' }}>
            <div className="hcc-form-grid">
              <div className="hcc-field">
                <label>Mã Đại lý</label>
                <input value={compForm.dealerCode} onChange={(e) => setCompForm({ ...compForm, dealerCode: e.target.value })} required />
              </div>
              <div className="hcc-field">
                <label>Mức độ SLA</label>
                <select value={compForm.complaintLevelCode} onChange={(e) => setCompForm({ ...compForm, complaintLevelCode: e.target.value })}>
                  <option value="L1">Mức 1 - Nghiêm trọng (SLA 12h)</option>
                  <option value="L2">Mức 2 - Khẩn (SLA 24h)</option>
                </select>
              </div>
              <div className="hcc-field">
                <label>Khách hàng *</label>
                <input value={compForm.customerName} onChange={(e) => setCompForm({ ...compForm, customerName: e.target.value })} required />
              </div>
              <div className="hcc-field">
                <label>Số điện thoại *</label>
                <input value={compForm.customerPhone} onChange={(e) => setCompForm({ ...compForm, customerPhone: e.target.value })} required />
              </div>
              <div className="hcc-field">
                <label>Biển số xe</label>
                <input value={compForm.plateNo} onChange={(e) => setCompForm({ ...compForm, plateNo: e.target.value })} />
              </div>
              <div className="hcc-field">
                <label>Phân loại Tag</label>
                <select value={compForm.complaintTagCode} onChange={(e) => setCompForm({ ...compForm, complaintTagCode: e.target.value })}>
                  <option value="DV_SAU_SC">Lỗi tái phát sau sửa chữa</option>
                  <option value="TRE_HEN">Giao xe trễ hẹn cam kết</option>
                  <option value="CHO_PHU_TUNG">Thiếu phụ tùng chờ nhập</option>
                  <option value="GIAO_XE_MOI">Phản ánh quy trình giao xe</option>
                </select>
              </div>
            </div>
            <div className="hcc-field">
              <label>Mô tả chi tiết phản ánh *</label>
              <textarea rows="3" value={compForm.complaintDescriptions} onChange={(e) => setCompForm({ ...compForm, complaintDescriptions: e.target.value })} required />
            </div>
            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '8px' }}>
              <button type="button" className="vc-btn" onClick={() => setNewCompOpen(false)}>Đóng</button>
              <button type="submit" className="vc-btn vc-btn-primary" disabled={busy}>Tạo Khiếu nại &amp; eTicket</button>
            </div>
          </form>
        </HccModal>
      ) : null}
    </div>
  );
}
