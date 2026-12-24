import React, { useEffect, useState } from 'react';
import { VinaConsentCheckbox, VinaDataGrid, useVinaPageExport, validateVinaConsentState } from '../vinacore-ui';
import { apiFetch, downloadFile } from '../api';
import HccModal from '../components/HccModal';
import { getMedia, useRecordMedia } from '../recordMedia';
import { statusText } from '../statusText';

const MEDIA_URL_SPLIT_RE = /(?:\r?\n|;\s*(?=https?:|data:|\/)|(?<!base64),\s*(?=https?:|data:|\/))/i;

function buildHccCarSvg(plate = 'XE', model = 'VinaCore') {
  const safePlate = String(plate || 'XE').slice(0, 14).replace(/[<>&"']/g, '');
  const safeModel = String(model || '3S').slice(0, 16).replace(/[<>&"']/g, '');
  const svg =
    `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 120 72">` +
    `<rect width="120" height="72" rx="8" fill="#f1f5f9"/>` +
    `<path d="M18 46 L28 28 Q36 20 52 20 L78 20 Q92 20 100 32 L106 46 Z" fill="#5c4c00"/>` +
    `<rect x="14" y="44" width="92" height="8" rx="3" fill="#433700"/>` +
    `<circle cx="34" cy="54" r="7" fill="#0f172a"/><circle cx="86" cy="54" r="7" fill="#0f172a"/>` +
    `<text x="60" y="13" text-anchor="middle" font-family="Arial,sans-serif" font-size="9" font-weight="700" fill="#0f172a">${safePlate}</text>` +
    `<text x="60" y="67" text-anchor="middle" font-family="Arial,sans-serif" font-size="7.5" fill="#475569">${safeModel}</text>` +
    `</svg>`;
  return `data:image/svg+xml;utf8,${encodeURIComponent(svg)}`;
}

function getGarageFirstThumb(vin, plateNo, modelName) {
  const first = getMedia('vin', vin).mediaUrls.split(MEDIA_URL_SPLIT_RE).map((s) => s.trim()).find((u) => u && !/^data:(video|application\/pdf)/i.test(u) && !/\.(mp4|webm|pdf)(?:[?#].*)?$/i.test(u));
  return first || buildHccCarSvg(plateNo, modelName);
}

const EXPORT_META = {
  'zalo-campaigns': {
    scope: 'zalo-campaigns',
    title: 'Chiến dịch Zalo ZNS & MiniApp',
    file: 'MiniHCC_ChienDichZaloZNS'
  },
  'zalo-templates': {
    scope: 'zalo-templates',
    title: 'Mẫu tin Zalo ZNS',
    file: 'MiniHCC_MauTinZaloZNS'
  },
  members: {
    scope: 'members',
    title: 'Đăng ký Hội viên Zalo MiniApp (NĐ 13/2023)',
    file: 'MiniHCC_DangKyHoiVien'
  },
  garage: {
    scope: 'garage',
    title: 'Garage Xe & Thẻ Hội viên VinaCore',
    file: 'MiniHCC_GarageXeKhachHang'
  }
};

export default function ZaloAndLoyaltyPage({ initialTab = 'zalo-campaigns', refreshKey, onNotify, onTabChange, onOpenVehicle }) {
  useRecordMedia('vin');
  const [tab, setTab] = useState(initialTab);
  const [campaigns, setCampaigns] = useState([]);
  const [templates, setTemplates] = useState([]);
  const [members, setMembers] = useState([]);
  const [garage, setGarage] = useState([]);

  const [memOpen, setMemOpen] = useState(false);
  const [memForm, setMemForm] = useState({
    dlCodeRegis: 'VINACORE_HN',
    customerName: '',
    customerPhoneNo: '',
    customerEmail: '',
    genderName: 'Nam',
    provinceName: 'Hà Nội',
    carNo: '30K-778.99',
    vin: 'KMHJC81DXSU300777',
    modelName: 'VinaCore CUV 1.5 Cao Cấp',
    consentProfileAndLogin: false,
    consentPreferencesAndAiHistory: false,
    remark: 'Đăng ký qua cổng Zalo MiniApp VinaCore'
  });
  const [memConsentErr, setMemConsentErr] = useState(false);
  const [memApiErr, setMemApiErr] = useState('');
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    setTab(initialTab);
  }, [initialTab]);

  const activeExport = EXPORT_META[tab] || EXPORT_META['zalo-campaigns'];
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
      const [cpns, tpls, mems, gar] = await Promise.all([
        apiFetch('/api/zalo-campaigns'),
        apiFetch('/api/zalo-templates'),
        apiFetch('/api/members'),
        apiFetch('/api/garage')
      ]);
      setCampaigns(cpns || []);
      setTemplates(tpls || []);
      setMembers(mems || []);
      setGarage(gar || []);
    } catch (e) {
      onNotify?.(e.message, true);
    }
  };

  useEffect(() => {
    loadAll();
  }, [refreshKey]);

  const dispatchCampaign = async (row) => {
    try {
      const updated = await apiFetch(`/api/zalo-campaigns/${encodeURIComponent(row.zaloCpnCode)}/dispatch`, {
        method: 'POST',
        body: JSON.stringify({ additionalRecipients: 50 })
      });
      onNotify?.(`Đã ghi nhận 50 lượt gửi của ${updated.zaloCpnCode}, chưa nối cổng Zalo nên khách chưa nhận tin.`);
      await loadAll();
    } catch (ex) {
      onNotify?.(ex.message, true);
    }
  };

  const approveMember = async (row, nextStatus) => {
    try {
      await apiFetch(`/api/members/${encodeURIComponent(row.reqMemberRegisterCode)}/status`, {
        method: 'PATCH',
        body: JSON.stringify({ status: nextStatus })
      });
      onNotify?.(`Hồ sơ hội viên ${row.reqMemberRegisterCode} -> ${nextStatus}`);
      await loadAll();
    } catch (ex) {
      onNotify?.(ex.message, true);
    }
  };

  const submitMemberRegister = async (e) => {
    e.preventDefault();
    setMemApiErr('');
    const check = validateVinaConsentState(memForm.consentProfileAndLogin);
    if (!check.valid) {
      setMemConsentErr(true);
      setMemApiErr(check.message);
      return;
    }

    setBusy(true);
    try {
      const created = await apiFetch('/api/members', {
        method: 'POST',
        body: JSON.stringify(memForm)
      });
      onNotify?.(`Đã tiếp nhận đăng ký Hội viên ${created.reqMemberRegisterCode} kèm đồng thuận NĐ 13/2023.`);
      setMemOpen(false);
      setMemForm({
        ...memForm,
        customerName: '',
        customerPhoneNo: '',
        customerEmail: '',
        consentProfileAndLogin: false,
        consentPreferencesAndAiHistory: false
      });
      await loadAll();
    } catch (ex) {
      setMemApiErr(ex.message);
    } finally {
      setBusy(false);
    }
  };

  return (
    <div style={{ display: 'grid', gap: '14px' }}>
      <div className="hcc-section-header">
        <div>
          <h2 className="hcc-section-title">Zalo MiniApp, Chiến dịch ZNS &amp; Thẻ Hội viên VinaCore</h2>
          <p className="hcc-section-sub">
            Quản trị mẫu ZNS, phát hành chiến dịch OA/MiniApp, phê duyệt Hội viên (kèm NĐ 13/2023) &amp; Garage xe khách hàng
          </p>
        </div>
      </div>

      <div className="hcc-tab-strip">
        <button type="button" className={`hcc-tab-btn ${tab === 'zalo-campaigns' ? 'active' : ''}`} onClick={() => selectTab('zalo-campaigns')}>
          Chiến dịch Zalo ZNS
        </button>
        <button type="button" className={`hcc-tab-btn ${tab === 'zalo-templates' ? 'active' : ''}`} onClick={() => selectTab('zalo-templates')}>
          Mẫu tin Zalo (ZaloTemplate)
        </button>
        <button type="button" className={`hcc-tab-btn ${tab === 'members' ? 'active' : ''}`} onClick={() => selectTab('members')}>
          Đăng ký Hội viên (NĐ 13/2023)
        </button>
        <button type="button" className={`hcc-tab-btn ${tab === 'garage' ? 'active' : ''}`} onClick={() => selectTab('garage')}>
          Garage Xe &amp; Hội viên (SerCustomerCar)
        </button>
      </div>

      {tab === 'zalo-campaigns' ? (
        <VinaDataGrid
          rows={campaigns}
          rowKey={(r) => r.zaloCpnCode}
          columns={[
            { key: 'zaloCpnCode', header: 'Mã CD', nowrap: true },
            { key: 'zaloCpnName', header: 'Tên Chiến dịch' },
            { key: 'campaignTypeCode', header: 'Nghiệp vụ', nowrap: true },
            { key: 'targetSegment', header: 'Phân khúc mục tiêu' },
            { key: 'sentCount', header: 'Đã gửi', numeric: true },
            { key: 'deliveredCount', header: 'Thành công', numeric: true },
            { key: 'surveyCompletedCount', header: 'Phản hồi', numeric: true },
            { key: 'zaloCpnStatus', header: 'Trạng thái', nowrap: true, render: (v) => statusText('zaloCpnStatus', v) },
            {
              key: 'actions',
              header: 'Phát hành',
              nowrap: true,
              render: (_, row) => (
                <button type="button" className="vc-btn vc-btn-primary" onClick={() => dispatchCampaign(row)}>
                  + Gửi 50 ZNS
                </button>
              )
            }
          ]}
        />
      ) : null}

      {tab === 'zalo-templates' ? (
        <VinaDataGrid
          rows={templates}
          rowKey={(r) => r.templateId}
          columns={[
            { key: 'templateId', header: 'Template ID', nowrap: true },
            { key: 'templateName', header: 'Tên mẫu Zalo' },
            { key: 'channelType', header: 'Kênh', nowrap: true },
            { key: 'subFormCode', header: 'SubForm', nowrap: true },
            { key: 'priceVnd', header: 'Đơn giá (đ)', numeric: true },
            { key: 'status', header: 'Trạng thái', nowrap: true },
            { key: 'previewContent', header: 'Nội dung mẫu ZNS' }
          ]}
        />
      ) : null}

      {tab === 'members' ? (
        <VinaDataGrid
          rows={members}
          rowKey={(r) => r.reqMemberRegisterCode}
          toolbarExtra={
            <button type="button" className="vc-btn vc-btn-primary" onClick={() => setMemOpen(true)}>
              + Đăng ký Hội viên MiniApp
            </button>
          }
          columns={[
            { key: 'reqMemberRegisterCode', header: 'Mã ĐK', nowrap: true },
            { key: 'dlCodeRegis', header: 'Đại lý', nowrap: true },
            { key: 'customerName', header: 'Họ và tên' },
            { key: 'customerPhoneNo', header: 'SĐT', nowrap: true },
            { key: 'carNo', header: 'Biển số', nowrap: true },
            { key: 'vin', header: 'Số VIN', nowrap: true },
            {
              key: 'consentProfileAndLogin',
              header: 'NĐ 13/2023',
              nowrap: true,
              render: (v, row) => (
                <span className={`hcc-badge ${v ? 'hcc-badge-ok' : 'hcc-badge-danger'}`}>
                  {v ? (row.consentPreferencesAndAiHistory ? 'Mức 1+2' : 'Mức 1') : 'Chưa'}
                </span>
              )
            },
            { key: 'reqMemberRegisterStatus', header: 'Trạng thái', nowrap: true, render: (v) => statusText('reqMemberRegisterStatus', v) },
            {
              key: 'actions',
              header: 'Phê duyệt',
              nowrap: true,
              render: (_, row) =>
                row.reqMemberRegisterStatus !== 'F' && row.reqMemberRegisterStatus !== 'C' ? (
                  <button type="button" className="vc-btn vc-btn-primary" onClick={() => approveMember(row, 'F')}>
                    Duyệt thẻ
                  </button>
                ) : (
                  'Đã xử lý'
                )
            }
          ]}
        />
      ) : null}

      {tab === 'garage' ? (
        <div data-no-row-detail="true" style={{ minWidth: 0 }}>
          <VinaDataGrid
            rows={garage}
            rowKey={(r) => r.vin}
            onRowClick={(row) => onOpenVehicle?.(row.vin)}
            columns={[
              {
                key: '_thumb',
                header: 'Ảnh xe',
                nowrap: true,
                render: (_, row) => {
                  const fallback = buildHccCarSvg(row.plateNo, row.modelName);
                  return (
                    <img
                      src={getGarageFirstThumb(row.vin, row.plateNo, row.modelName)}
                      alt={row.plateNo || row.vin}
                      style={{ width: 52, height: 34, objectFit: 'cover', borderRadius: 6, border: '1px solid #cbd5e1', display: 'block' }}
                      onError={(e) => { e.currentTarget.onerror = null; e.currentTarget.src = fallback; }}
                    />
                  );
                }
              },
              { key: 'customerCode', header: 'Mã KH', nowrap: true },
              { key: 'customerName', header: 'Chủ xe' },
              { key: 'customerPhone', header: 'SĐT', nowrap: true },
              { key: 'plateNo', header: 'Biển số', nowrap: true },
              { key: 'vin', header: 'Số VIN', nowrap: true },
              { key: 'modelName', header: 'Dòng xe' },
              { key: 'currentKm', header: 'Số Km', numeric: true },
              { key: 'memberNo', header: 'Số Thẻ HV', nowrap: true, render: (v) => v || 'Chưa cấp' },
              { key: 'cardTypeUse', header: 'Hạng thẻ', nowrap: true },
              { key: 'pointAvail', header: 'Điểm tích lũy', numeric: true },
              {
                key: 'actions',
                header: 'Hồ sơ 360°',
                nowrap: true,
                render: (_, row) => (
                  <button
                    type="button"
                    className="vc-btn vc-btn-primary"
                    onClick={(e) => {
                      e.stopPropagation();
                      onOpenVehicle?.(row.vin);
                    }}
                  >
                    Chi tiết xe
                  </button>
                )
              }
            ]}
          />
        </div>
      ) : null}

      {memOpen ? (
        <HccModal title="Đăng ký Thẻ Hội viên Zalo MiniApp (NĐ 13/2023)" onClose={() => setMemOpen(false)}>
          {memApiErr ? (
            <div role="alert" style={{ padding: '10px', borderRadius: '8px', background: '#fef2f2', color: '#b91c1c', fontSize: '13px', fontWeight: 600, marginBottom: '10px' }}>
              {memApiErr}
            </div>
          ) : null}
          <form onSubmit={submitMemberRegister} style={{ display: 'grid', gap: '12px' }}>
            <div className="hcc-form-grid">
              <div className="hcc-field">
                <label>Đại lý đăng ký</label>
                <input value={memForm.dlCodeRegis} onChange={(e) => setMemForm({ ...memForm, dlCodeRegis: e.target.value })} required />
              </div>
              <div className="hcc-field">
                <label>Họ và tên Hội viên *</label>
                <input value={memForm.customerName} onChange={(e) => setMemForm({ ...memForm, customerName: e.target.value })} required />
              </div>
              <div className="hcc-field">
                <label>Số điện thoại *</label>
                <input value={memForm.customerPhoneNo} onChange={(e) => setMemForm({ ...memForm, customerPhoneNo: e.target.value })} required />
              </div>
              <div className="hcc-field">
                <label>Email cá nhân *</label>
                <input type="email" value={memForm.customerEmail} onChange={(e) => setMemForm({ ...memForm, customerEmail: e.target.value })} required />
              </div>
              <div className="hcc-field">
                <label>Biển số xe *</label>
                <input value={memForm.carNo} onChange={(e) => setMemForm({ ...memForm, carNo: e.target.value })} required />
              </div>
              <div className="hcc-field">
                <label>Số VIN *</label>
                <input value={memForm.vin} onChange={(e) => setMemForm({ ...memForm, vin: e.target.value })} required />
              </div>
              <div className="hcc-field">
                <label>Dòng xe</label>
                <input value={memForm.modelName} onChange={(e) => setMemForm({ ...memForm, modelName: e.target.value })} required />
              </div>
              <div className="hcc-field">
                <label>Tỉnh / Thành phố</label>
                <input value={memForm.provinceName} onChange={(e) => setMemForm({ ...memForm, provinceName: e.target.value })} />
              </div>
            </div>

            <VinaConsentCheckbox
              consentProfileAndLogin={memForm.consentProfileAndLogin}
              consentPreferencesAndAiHistory={memForm.consentPreferencesAndAiHistory}
              onChangeTier1={(v) => {
                setMemForm((prev) => ({ ...prev, consentProfileAndLogin: v }));
                if (v) setMemConsentErr(false);
              }}
              onChangeTier2={(v) => setMemForm((prev) => ({ ...prev, consentPreferencesAndAiHistory: v }))}
              showError={memConsentErr}
            />

            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '8px' }}>
              <button type="button" className="vc-btn" onClick={() => setMemOpen(false)}>Đóng</button>
              <button type="submit" className="vc-btn vc-btn-primary" disabled={busy || !memForm.consentProfileAndLogin}>
                {busy ? 'Đang lưu...' : 'Đăng ký Hội viên'}
              </button>
            </div>
          </form>
        </HccModal>
      ) : null}
    </div>
  );
}
