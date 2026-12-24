import React, { useEffect, useState } from 'react';
import { VinaDataGrid, useVinaPageExport } from '../vinacore-ui';
import { apiFetch, downloadFile } from '../api';
import HccModal from '../components/HccModal';
import { statusText } from '../statusText';

const APT_STATUS = {
  P: { text: 'Mới tạo', cls: 'hcc-badge-muted' },
  C: { text: 'Đã xác nhận', cls: 'hcc-badge-info' },
  W: { text: 'Chờ tiếp nhận', cls: 'hcc-badge-warn' },
  F: { text: 'Hoàn tất', cls: 'hcc-badge-ok' },
  R: { text: 'Đã hủy', cls: 'hcc-badge-muted' },
  N: { text: 'No-Show', cls: 'hcc-badge-danger' }
};

const EXPORT_META = {
  appointments: {
    scope: 'appointments',
    title: 'Lịch hẹn Dịch vụ Xưởng 3S',
    file: 'MiniHCC_LichHenDichVu'
  },
  noshows: {
    scope: 'noshows',
    title: 'Giải cứu Lịch hẹn No-Show',
    file: 'MiniHCC_GiaiCuuNoShow'
  },
  reminders: {
    scope: 'reminders',
    title: 'Nhắc Bảo dưỡng & Chiến dịch CareCar',
    file: 'MiniHCC_NhacBaoDuong'
  },
  'ro-history': {
    scope: 'ro-history',
    title: 'Tiến độ Sửa chữa Xưởng RO',
    file: 'MiniHCC_TienDoXuongRO'
  }
};

export default function WorkshopOpsPage({ initialTab = 'appointments', refreshKey, onNotify, onTabChange, onOpenVehicle }) {
  const [tab, setTab] = useState(initialTab);
  const [appointments, setAppointments] = useState([]);
  const [noShows, setNoShows] = useState([]);
  const [reminders, setReminders] = useState([]);
  const [careCars, setCareCars] = useState([]);
  const [roList, setRoList] = useState([]);

  const [newAptOpen, setNewAptOpen] = useState(false);
  const [aptForm, setAptForm] = useState({
    dealerCode: 'VINACORE_HN',
    appointmentType: 'BDĐK',
    customerName: '',
    customerPhone: '',
    plateNo: '30K-668.86',
    vin: 'KMHJC81DXSU200555',
    modelName: 'VinaCore Sedan 1.5 AT Đặc Biệt',
    appointmentRequest: 'Bảo dưỡng định kỳ 10.000 km'
  });

  const [rescueTarget, setRescueTarget] = useState(null);
  const [rescueRemark, setRescueRemark] = useState('Ưu tiên khoang Express 60 phút & tặng kiểm tra điều hòa');
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    setTab(initialTab);
  }, [initialTab]);

  const activeExport = EXPORT_META[tab] || EXPORT_META.appointments;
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
      const [apts, ns, rems, cc, ros] = await Promise.all([
        apiFetch('/api/appointments'),
        apiFetch('/api/noshows'),
        apiFetch('/api/reminders'),
        apiFetch('/api/care-cars'),
        apiFetch('/api/ro-history')
      ]);
      setAppointments(apts || []);
      setNoShows(ns || []);
      setReminders(rems || []);
      setCareCars(cc || []);
      setRoList(ros || []);
    } catch (e) {
      onNotify?.(e.message, true);
    }
  };

  useEffect(() => {
    loadAll();
  }, [refreshKey]);

  const createAppointment = async (e) => {
    e.preventDefault();
    setBusy(true);
    try {
      const tomorrow = new Date(Date.now() + 86400_000).toISOString();
      await apiFetch('/api/appointments', {
        method: 'POST',
        body: JSON.stringify({ ...aptForm, appointmentDTimeUtc: tomorrow, appointmentSourceName: 'Web MiniHCC' })
      });
      onNotify?.(`Đã đặt lịch hẹn mới cho ${aptForm.customerName}.`);
      setNewAptOpen(false);
      await loadAll();
    } catch (ex) {
      onNotify?.(ex.message, true);
    } finally {
      setBusy(false);
    }
  };

  const changeAptStatus = async (row, status) => {
    try {
      await apiFetch(`/api/appointments/${encodeURIComponent(row.appointmentCodeSys)}/status`, {
        method: 'PATCH',
        body: JSON.stringify({ status })
      });
      onNotify?.(
        status === 'N'
          ? 'Đã đánh dấu No-Show & tự động đưa vào hàng đợi giải cứu!'
          : `Đã cập nhật trạng thái lịch hẹn ${row.appointmentCodeSys}.`
      );
      await loadAll();
    } catch (ex) {
      onNotify?.(ex.message, true);
    }
  };

  const rescueNoShow = async (e) => {
    e.preventDefault();
    if (!rescueTarget) return;
    setBusy(true);
    try {
      const res = await apiFetch(`/api/noshows/${encodeURIComponent(rescueTarget.noShowCodeSys)}/rescue`, {
        method: 'POST',
        body: JSON.stringify({
          newAppointmentDTimeUtc: new Date(Date.now() + 86400_000).toISOString(),
          serviceAdvisor: 'CVDV Lê Đức Thịnh',
          remark: rescueRemark
        })
      });
      onNotify?.(`Giải cứu thành công! Đã tạo lịch hẹn mới ${res.rebookedAppointment?.appointmentCodeSys}.`);
      setRescueTarget(null);
      await loadAll();
    } catch (ex) {
      onNotify?.(ex.message, true);
    } finally {
      setBusy(false);
    }
  };

  const sendReminderZalo = async (row) => {
    try {
      await apiFetch(`/api/reminders/${encodeURIComponent(row.cusReminderCodeSys)}/send-zalo`, { method: 'POST' });
      onNotify?.(`Đã ghi nhận lượt nhắc ${row.customerName}, chưa nối cổng Zalo nên khách chưa nhận tin.`);
      await loadAll();
    } catch (ex) {
      onNotify?.(ex.message, true);
    }
  };

  const advanceRoStage = async (row, stageStatus) => {
    try {
      await apiFetch(`/api/ro-history/${encodeURIComponent(row.roNo)}/stage`, {
        method: 'PATCH',
        body: JSON.stringify({ stageStatus })
      });
      onNotify?.(`Cập nhật tiến độ RO ${row.roNo}: ${statusText('stageStatus', stageStatus)}`);
      await loadAll();
    } catch (ex) {
      onNotify?.(ex.message, true);
    }
  };

  return (
    <div style={{ display: 'grid', gap: '14px' }}>
      <div className="hcc-section-header">
        <div>
          <h2 className="hcc-section-title">Điều phối Lịch hẹn, Giải cứu No-Show &amp; Tiến độ Xưởng RO</h2>
          <p className="hcc-section-sub">
            Quản lý trọn vẹn vòng đời từ Nhắc bảo dưỡng → Đặt lịch hẹn → Giải cứu No-Show → Tiến độ sửa chữa RO
          </p>
        </div>
      </div>

      <div className="hcc-tab-strip">
        <button type="button" className={`hcc-tab-btn ${tab === 'appointments' ? 'active' : ''}`} onClick={() => selectTab('appointments')}>
          Lịch hẹn Dịch vụ (HCCAppointment)
        </button>
        <button type="button" className={`hcc-tab-btn ${tab === 'noshows' ? 'active' : ''}`} onClick={() => selectTab('noshows')}>
          Giải cứu No-Show (HCCNoShow)
        </button>
        <button type="button" className={`hcc-tab-btn ${tab === 'reminders' ? 'active' : ''}`} onClick={() => selectTab('reminders')}>
          Nhắc Bảo dưỡng &amp; CareCar
        </button>
        <button type="button" className={`hcc-tab-btn ${tab === 'ro-history' ? 'active' : ''}`} onClick={() => selectTab('ro-history')}>
          Tiến độ Xưởng RO (SerRO)
        </button>
      </div>

      {tab === 'appointments' ? (
        <div data-no-row-detail="true">
          <VinaDataGrid
            rows={appointments}
            rowKey={(r) => r.appointmentCodeSys}
            onRowClick={(row) => onOpenVehicle?.(row.vin || row.plateNo)}
            toolbarExtra={
              <button type="button" className="vc-btn vc-btn-primary" onClick={() => setNewAptOpen(true)}>
                + Đặt lịch hẹn mới
              </button>
            }
            columns={[
              { key: 'appointmentCodeSys', header: 'Mã Hẹn', nowrap: true },
              { key: 'dealerName', header: 'Đại lý' },
              { key: 'appointmentTypeName', header: 'Loại hẹn' },
              { key: 'customerName', header: 'Khách hàng' },
              { key: 'customerPhone', header: 'SĐT', nowrap: true },
              { key: 'plateNo', header: 'Biển số', nowrap: true },
              { key: 'modelName', header: 'Dòng xe' },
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
                  <div style={{ display: 'flex', gap: '6px' }} onClick={(e) => e.stopPropagation()}>
                    <button type="button" className="vc-btn" onClick={() => onOpenVehicle?.(row.vin || row.plateNo)}>Xe 360°</button>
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
      ) : null}

      {tab === 'noshows' ? (
        <div data-no-row-detail="true">
          <VinaDataGrid
            rows={noShows}
            rowKey={(r) => r.noShowCodeSys}
            onRowClick={(row) => onOpenVehicle?.(row.vin || row.plateNo)}
            columns={[
              { key: 'noShowCodeSys', header: 'Mã No-Show', nowrap: true },
              { key: 'dealerName', header: 'Đại lý' },
              { key: 'customerName', header: 'Khách hàng' },
              { key: 'customerPhone', header: 'SĐT', nowrap: true },
              { key: 'plateNo', header: 'Biển số', nowrap: true },
              { key: 'modelName', header: 'Dòng xe' },
              { key: 'qtyNoShow', header: 'Số lần', numeric: true },
              {
                key: 'noShowStatus',
                header: 'Trạng thái',
                nowrap: true,
                render: (v) => (
                  <span className={`hcc-badge ${v === 'F' || v === 'B' ? 'hcc-badge-ok' : 'hcc-badge-danger'}`}>
                    {v === 'F' ? 'Đã quay lại xưởng' : v === 'B' ? 'Đã đặt lại lịch' : v === 'C' ? 'Đã liên hệ' : 'Chờ giải cứu'}
                  </span>
                )
              },
              { key: 'rebookedAppointmentCode', header: 'Mã lịch mới', nowrap: true, render: (v) => v || '—' },
              {
                key: 'actions',
                header: 'Thao tác',
                nowrap: true,
                render: (_, row) => (
                  <div style={{ display: 'flex', gap: '6px' }} onClick={(e) => e.stopPropagation()}>
                    <button type="button" className="vc-btn" onClick={() => onOpenVehicle?.(row.vin || row.plateNo)}>Xe 360°</button>
                    <button type="button" className="vc-btn vc-btn-primary" onClick={() => setRescueTarget(row)}>
                      Giải cứu &amp; Đặt lại
                    </button>
                  </div>
                )
              }
            ]}
          />
        </div>
      ) : null}

      {tab === 'reminders' ? (
        <div style={{ display: 'grid', gap: '16px' }} data-no-row-detail="true">
          <VinaDataGrid
            rows={reminders}
            rowKey={(r) => r.cusReminderCodeSys}
            onRowClick={(row) => onOpenVehicle?.(row.vin || row.plateNo)}
            columns={[
              { key: 'cusReminderCodeSys', header: 'Mã Nhắc', nowrap: true },
              { key: 'cusReminderType', header: 'Loại nhắc' },
              { key: 'customerName', header: 'Khách hàng' },
              { key: 'customerPhone', header: 'SĐT', nowrap: true },
              { key: 'plateNo', header: 'Biển số', nowrap: true },
              { key: 'km', header: 'Km hiện tại', numeric: true },
              { key: 'cusReminderKm', header: 'Mốc nhắc Km', numeric: true },
              { key: 'reminderStatus', header: 'Trạng thái', nowrap: true },
              {
                key: 'actions',
                header: 'Zalo ZNS',
                nowrap: true,
                render: (_, row) => (
                  <div style={{ display: 'flex', gap: '6px' }} onClick={(e) => e.stopPropagation()}>
                    <button type="button" className="vc-btn" onClick={() => onOpenVehicle?.(row.vin || row.plateNo)}>Xe 360°</button>
                    <button type="button" className="vc-btn" onClick={() => sendReminderZalo(row)}>
                      Gửi ZNS nhắc
                    </button>
                  </div>
                )
              }
            ]}
          />

          <div className="vc-card">
            <h3 style={{ margin: '0 0 10px', fontSize: '15px', color: '#0c1f3f' }}>
              Chiến dịch Chăm sóc Xe định kỳ (HCCCareCar)
            </h3>
            <VinaDataGrid
              rows={careCars}
              rowKey={(r) => r.careCarCodeSys}
              onRowClick={(row) => onOpenVehicle?.(row.vin || row.plateNo)}
              columns={[
                { key: 'careCarCodeSys', header: 'Mã CareCar', nowrap: true },
                { key: 'newsletterType', header: 'Bản tin / Chiến dịch' },
                { key: 'customerNameHolder', header: 'Chủ xe' },
                { key: 'plateNo', header: 'Biển số', nowrap: true },
                { key: 'modelName', header: 'Dòng xe' },
                { key: 'contactStatus', header: 'Liên hệ', nowrap: true },
                { key: 'careCarStatus', header: 'Trạng thái', nowrap: true }
              ]}
            />
          </div>
        </div>
      ) : null}

      {tab === 'ro-history' ? (
        <div data-no-row-detail="true">
          <VinaDataGrid
            rows={roList}
            rowKey={(r) => r.roNo}
            onRowClick={(row) => onOpenVehicle?.(row.vin || row.plateNo)}
            columns={[
              { key: 'roNo', header: 'Số RO', nowrap: true },
              { key: 'dealerName', header: 'Đại lý' },
              { key: 'customerName', header: 'Khách hàng' },
              { key: 'plateNo', header: 'Biển số', nowrap: true },
              { key: 'modelName', header: 'Dòng xe' },
              { key: 'serviceAdvisor', header: 'CVDV' },
              { key: 'totalAmount', header: 'Tổng dự toán', numeric: true, render: (v) => `${Number(v || 0).toLocaleString('vi-VN')} đ` },
              { key: 'stageStatus', header: 'Công đoạn hiện tại', nowrap: true, render: (v) => statusText('stageStatus', v) },
              {
                key: 'actions',
                header: 'Chuyển công đoạn',
                nowrap: true,
                render: (_, row) => (
                  <div style={{ display: 'flex', gap: '6px' }} onClick={(e) => e.stopPropagation()}>
                    <button type="button" className="vc-btn" onClick={() => onOpenVehicle?.(row.vin || row.plateNo)}>Xe 360°</button>
                    <select
                      className="vc-select"
                      value={row.stageStatus}
                      onChange={(e) => advanceRoStage(row, e.target.value)}
                      aria-label={`Đổi công đoạn ${row.roNo}`}
                    >
                      <option value="TiepNhan">Tiếp nhận</option>
                      <option value="DangSuaChua">Đang sửa chữa</option>
                      <option value="ChoPhuTung">Chờ phụ tùng</option>
                      <option value="KiemTraCL">Kiểm tra CL</option>
                      <option value="SanSangGiao">Sẵn sàng giao</option>
                      <option value="DaGiaoXe">Đã giao xe</option>
                    </select>
                  </div>
                )
              }
            ]}
          />
        </div>
      ) : null}

      {newAptOpen ? (
        <HccModal title="Đặt Lịch hẹn Dịch vụ Mới" onClose={() => setNewAptOpen(false)}>
          <form onSubmit={createAppointment} style={{ display: 'grid', gap: '12px' }}>
            <div className="hcc-form-grid">
              <div className="hcc-field">
                <label>Mã Đại lý</label>
                <input value={aptForm.dealerCode} onChange={(e) => setAptForm({ ...aptForm, dealerCode: e.target.value })} required />
              </div>
              <div className="hcc-field">
                <label>Loại lịch hẹn</label>
                <select value={aptForm.appointmentType} onChange={(e) => setAptForm({ ...aptForm, appointmentType: e.target.value })}>
                  <option value="BDĐK">Bảo dưỡng định kỳ</option>
                  <option value="BDNHANH">Bảo dưỡng nhanh 60 phút</option>
                  <option value="SUACHUA">Sửa chữa chung</option>
                  <option value="DONGSON">Đồng sơn &amp; Bảo hiểm</option>
                </select>
              </div>
              <div className="hcc-field">
                <label>Tên khách hàng *</label>
                <input value={aptForm.customerName} onChange={(e) => setAptForm({ ...aptForm, customerName: e.target.value })} required />
              </div>
              <div className="hcc-field">
                <label>Số điện thoại *</label>
                <input value={aptForm.customerPhone} onChange={(e) => setAptForm({ ...aptForm, customerPhone: e.target.value })} required />
              </div>
              <div className="hcc-field">
                <label>Biển số xe</label>
                <input value={aptForm.plateNo} onChange={(e) => setAptForm({ ...aptForm, plateNo: e.target.value })} required />
              </div>
              <div className="hcc-field">
                <label>Dòng xe</label>
                <input value={aptForm.modelName} onChange={(e) => setAptForm({ ...aptForm, modelName: e.target.value })} required />
              </div>
            </div>
            <div className="hcc-field">
              <label>Yêu cầu dịch vụ</label>
              <textarea rows="2" value={aptForm.appointmentRequest} onChange={(e) => setAptForm({ ...aptForm, appointmentRequest: e.target.value })} />
            </div>
            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '8px' }}>
              <button type="button" className="vc-btn" onClick={() => setNewAptOpen(false)}>Hủy</button>
              <button type="submit" className="vc-btn vc-btn-primary" disabled={busy}>Xác nhận đặt lịch</button>
            </div>
          </form>
        </HccModal>
      ) : null}

      {rescueTarget ? (
        <HccModal
          title={`Giải cứu No-Show · ${rescueTarget.noShowCodeSys}`}
          subtitle={`Khách hàng: ${rescueTarget.customerName} (${rescueTarget.customerPhone}) · ${rescueTarget.plateNo}`}
          onClose={() => setRescueTarget(null)}
        >
          <form onSubmit={rescueNoShow} style={{ display: 'grid', gap: '12px' }}>
            <div className="hcc-field">
              <label>Ghi chú ưu đãi đặt lại lịch</label>
              <textarea rows="3" value={rescueRemark} onChange={(e) => setRescueRemark(e.target.value)} />
            </div>
            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '8px' }}>
              <button type="button" className="vc-btn" onClick={() => setRescueTarget(null)}>Đóng</button>
              <button type="submit" className="vc-btn vc-btn-primary" disabled={busy}>Đặt lại lịch hẹn mới</button>
            </div>
          </form>
        </HccModal>
      ) : null}
    </div>
  );
}
