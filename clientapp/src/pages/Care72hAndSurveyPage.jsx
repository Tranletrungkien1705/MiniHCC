import React, { useEffect, useState } from 'react';
import { VinaDataGrid } from '../vinacore-ui';
import { apiFetch, downloadFile } from '../api';

const CARE_STATUS_LABEL = {
  P: { text: 'Chờ gọi 72h', cls: 'hcc-badge-warn' },
  C: { text: 'Đã liên hệ', cls: 'hcc-badge-info' },
  F: { text: 'Hoàn tất', cls: 'hcc-badge-ok' },
  E: { text: 'Chuyển Khiếu nại', cls: 'hcc-badge-danger' }
};

export default function Care72hAndSurveyPage({ initialTab = 'care72h', refreshKey, onNotify }) {
  const [tab, setTab] = useState(initialTab);
  const [careRows, setCareRows] = useState([]);
  const [careCalls, setCareCalls] = useState([]);
  const [careSummary, setCareSummary] = useState([]);
  const [vinRows, setVinRows] = useState([]);
  const [dealerBoard, setDealerBoard] = useState([]);

  const [callTarget, setCallTarget] = useState(null);
  const [callScore, setCallScore] = useState(5);
  const [callSec, setCallSec] = useState(140);
  const [callRemark, setCallRemark] = useState('');

  const [surveyTarget, setSurveyTarget] = useState(null);
  const [ratingSale, setRatingSale] = useState(5);
  const [ratingVehicle, setRatingVehicle] = useState(5);
  const [npsScore, setNpsScore] = useState(9);
  const [surveyRemark, setSurveyRemark] = useState('');

  const [importOpen, setImportOpen] = useState(false);
  const [importDealer, setImportDealer] = useState('HYUNDAI_HN');
  const [importCustomer, setImportCustomer] = useState('');
  const [importPhone, setImportPhone] = useState('');
  const [importVin, setImportVin] = useState('KMHJC81DXSU200999');
  const [importPlate, setImportPlate] = useState('30K-999.88');
  const [importModel, setImportModel] = useState('Hyundai Tucson 2.0 Turbo');
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    setTab(initialTab);
  }, [initialTab]);

  const loadAll = async () => {
    try {
      const [c72, calls, sum72, vin, board] = await Promise.all([
        apiFetch('/api/care72h'),
        apiFetch('/api/care72h/calls'),
        apiFetch('/api/reports/care72h-summary'),
        apiFetch('/api/vin-surveys'),
        apiFetch('/api/reports/vin-survey-by-dealer')
      ]);
      setCareRows(c72 || []);
      setCareCalls(calls || []);
      setCareSummary(sum72 || []);
      setVinRows(vin || []);
      setDealerBoard(board || []);
    } catch (e) {
      onNotify?.(e.message, true);
    }
  };

  useEffect(() => {
    loadAll();
  }, [refreshKey]);

  const submit72hCall = async (e) => {
    e.preventDefault();
    if (!callTarget) return;
    setBusy(true);
    try {
      const res = await apiFetch(`/api/care72h/${encodeURIComponent(callTarget.cusCareCodeSys)}/call`, {
        method: 'POST',
        body: JSON.stringify({
          satisfactionScore: Number(callScore),
          talkTimeSec: Number(callSec),
          remark: callRemark,
          escalateToComplaint: Number(callScore) <= 3
        })
      });
      onNotify?.(
        res.escalatedComplaint
          ? `Đã ghi nhận cuộc gọi & tự động chuyển Khiếu nại ${res.escalatedComplaint.complaintCode}!`
          : `Đã hoàn tất cuộc gọi 72h cho ${callTarget.customerName}.`
      );
      setCallTarget(null);
      setCallRemark('');
      await loadAll();
    } catch (ex) {
      onNotify?.(ex.message, true);
    } finally {
      setBusy(false);
    }
  };

  const sendZaloVin = async (row) => {
    try {
      await apiFetch(`/api/vin-surveys/${encodeURIComponent(row.dealNo)}/send-zalo`, { method: 'POST' });
      onNotify?.(`Đã gửi khảo sát Zalo ZNS cho VIN ${row.vin}.`);
      await loadAll();
    } catch (ex) {
      onNotify?.(ex.message, true);
    }
  };

  const submitVinSurvey = async (e) => {
    e.preventDefault();
    if (!surveyTarget) return;
    setBusy(true);
    try {
      await apiFetch(`/api/vin-surveys/${encodeURIComponent(surveyTarget.dealNo)}/submit`, {
        method: 'POST',
        body: JSON.stringify({
          ratingSale: Number(ratingSale),
          ratingVehicle: Number(ratingVehicle),
          npsScore: Number(npsScore),
          surveyChannel: 'Call Outbound',
          remark: surveyRemark
        })
      });
      onNotify?.(`Đã lưu khảo sát giao xe VIN ${surveyTarget.vin}.`);
      setSurveyTarget(null);
      setSurveyRemark('');
      await loadAll();
    } catch (ex) {
      onNotify?.(ex.message, true);
    } finally {
      setBusy(false);
    }
  };

  const submitVinImport = async (e) => {
    e.preventDefault();
    setBusy(true);
    try {
      await apiFetch('/api/vin-surveys/import', {
        method: 'POST',
        body: JSON.stringify({
          items: [
            {
              dealerCode: importDealer,
              dlrContractNo: `HDMB-${Date.now().toString().slice(-4)}`,
              salesManName: 'TVBH Nguyễn Thành Công',
              customerNameBuyer: importCustomer,
              customerPhoneBuyer: importPhone,
              customerEmailBuyer: '',
              vin: importVin,
              plateNo: importPlate,
              modelCode: 'TUCSON',
              modelName: importModel,
              colorName: 'Trắng'
            }
          ]
        })
      });
      onNotify?.(`Đã import lô xe VIN ${importVin} vào hàng đợi khảo sát.`);
      setImportOpen(false);
      setImportCustomer('');
      setImportPhone('');
      await loadAll();
    } catch (ex) {
      onNotify?.(ex.message, true);
    } finally {
      setBusy(false);
    }
  };

  const exportFile = async (fmt, scope) => {
    try {
      await downloadFile(`/api/export/${fmt}?scope=${scope}`, `MiniHCC_${scope}.${fmt === 'excel' ? 'xlsx' : 'pdf'}`);
      onNotify?.(`Đã xuất file ${fmt.toUpperCase()} (${scope}).`);
    } catch (e) {
      onNotify?.(e.message, true);
    }
  };

  return (
    <div style={{ display: 'grid', gap: '14px' }}>
      <div className="hcc-section-header">
        <div>
          <h2 className="hcc-section-title">Chăm sóc 72h Sau Dịch Vụ &amp; Khảo sát Giao xe VIN</h2>
          <p className="hcc-section-sub">
            Quy trình CSI 72h tự động chuyển Khiếu nại khi điểm ≤ 3 &amp; Khảo sát giao xe mới theo số VIN
          </p>
        </div>
      </div>

      <div className="hcc-tab-strip">
        <button type="button" className={`hcc-tab-btn ${tab === 'care72h' ? 'active' : ''}`} onClick={() => setTab('care72h')}>
          Chăm sóc 72h (HCCCusCare72h)
        </button>
        <button type="button" className={`hcc-tab-btn ${tab === 'vin-survey' ? 'active' : ''}`} onClick={() => setTab('vin-survey')}>
          Khảo sát Giao xe VIN (HCCDlsVINSurvey)
        </button>
        <button type="button" className={`hcc-tab-btn ${tab === 'reports' ? 'active' : ''}`} onClick={() => setTab('reports')}>
          Báo cáo Tổng hợp 72h &amp; Đại lý
        </button>
      </div>

      {tab === 'care72h' ? (
        <div style={{ display: 'grid', gap: '16px' }}>
          <VinaDataGrid
            rows={careRows}
            rowKey={(r) => r.cusCareCodeSys}
            searchPlaceholder="Tìm theo mã CSI, RO, biển số, VIN, khách hàng..."
            onExportExcel={() => exportFile('excel', '72h')}
            onExportPdf={() => exportFile('pdf', '72h')}
            columns={[
              { key: 'cusCareCodeSys', header: 'Mã CSI 72h', nowrap: true },
              { key: 'dealerName', header: 'Đại lý' },
              { key: 'roNo', header: 'Số RO', nowrap: true },
              { key: 'customerName', header: 'Khách hàng' },
              { key: 'customerPhone', header: 'SĐT', nowrap: true },
              { key: 'plateNo', header: 'Biển số', nowrap: true },
              { key: 'modelName', header: 'Dòng xe' },
              {
                key: 'cusCareStatus',
                header: 'Trạng thái',
                nowrap: true,
                render: (v) => {
                  const cfg = CARE_STATUS_LABEL[v] || { text: v, cls: 'hcc-badge-muted' };
                  return <span className={`hcc-badge ${cfg.cls}`}>{cfg.text}</span>;
                }
              },
              { key: 'satisfactionScore', header: 'Điểm', numeric: true, render: (v) => (v ? `${v}/5 ★` : '—') },
              {
                key: 'actions',
                header: 'Thao tác',
                nowrap: true,
                render: (_, row) => (
                  <button
                    type="button"
                    className="vc-btn vc-btn-primary"
                    onClick={() => {
                      setCallTarget(row);
                      setCallScore(row.satisfactionScore || 5);
                      setCallRemark('');
                    }}
                  >
                    Ghi nhận gọi 72h
                  </button>
                )
              }
            ]}
          />

          <div className="vc-card">
            <h3 style={{ margin: '0 0 10px', fontSize: '15px', color: '#0c1f3f' }}>
              Nhật ký Cuộc gọi CSKH 72h gần nhất (HCC_CusCare72hCall)
            </h3>
            <VinaDataGrid
              rows={careCalls}
              rowKey={(r) => r.id}
              searchPlaceholder="Tìm nhật ký gọi 72h..."
              columns={[
                { key: 'callId', header: 'Mã Call', nowrap: true },
                { key: 'cusCareCodeSys', header: 'Mã CSI 72h', nowrap: true },
                { key: 'remoteNumber', header: 'SĐT Khách', nowrap: true },
                { key: 'talkTimeSec', header: 'Thời lượng (s)', numeric: true },
                { key: 'satisfactionScore', header: 'Điểm', numeric: true, render: (v) => `${v}/5` },
                { key: 'outcome', header: 'Kết quả' },
                {
                  key: 'escalatedToComplaint',
                  header: 'Escalation',
                  nowrap: true,
                  render: (v) => (v ? <span className="hcc-badge hcc-badge-danger">Đã chuyển KN</span> : 'Bình thường')
                },
                { key: 'remark', header: 'Ghi chú' }
              ]}
            />
          </div>
        </div>
      ) : null}

      {tab === 'vin-survey' ? (
        <VinaDataGrid
          rows={vinRows}
          rowKey={(r) => r.dealNo}
          searchPlaceholder="Tìm theo số Giao dịch, VIN, Khách hàng, Đại lý..."
          onExportExcel={() => exportFile('excel', 'vin-survey')}
          onExportPdf={() => exportFile('pdf', 'vin-survey')}
          toolbarExtra={
            <button type="button" className="vc-btn vc-btn-primary" onClick={() => setImportOpen(true)}>
              + Import VIN Giao xe
            </button>
          }
          columns={[
            { key: 'dealNo', header: 'Số Giao dịch', nowrap: true },
            { key: 'dealerName', header: 'Đại lý' },
            { key: 'customerNameBuyer', header: 'Khách hàng' },
            { key: 'customerPhoneBuyer', header: 'SĐT', nowrap: true },
            { key: 'vin', header: 'Số VIN', nowrap: true },
            { key: 'modelName', header: 'Dòng xe' },
            { key: 'cskhStatus', header: 'Trạng thái KS', nowrap: true },
            { key: 'ratingSale', header: 'TVBH', numeric: true, render: (v) => (v ? `${v}/5` : '—') },
            { key: 'npsScore', header: 'NPS', numeric: true, render: (v) => (v ?? '—') },
            {
              key: 'actions',
              header: 'Thao tác',
              nowrap: true,
              render: (_, row) => (
                <div style={{ display: 'flex', gap: '6px' }}>
                  <button type="button" className="vc-btn" onClick={() => sendZaloVin(row)}>
                    Gửi ZNS
                  </button>
                  <button
                    type="button"
                    className="vc-btn vc-btn-primary"
                    onClick={() => {
                      setSurveyTarget(row);
                      setRatingSale(row.ratingSale || 5);
                      setRatingVehicle(row.ratingVehicle || 5);
                      setNpsScore(row.npsScore ?? 9);
                    }}
                  >
                    Nhập KS
                  </button>
                </div>
              )
            }
          ]}
        />
      ) : null}

      {tab === 'reports' ? (
        <div style={{ display: 'grid', gap: '16px' }}>
          <div>
            <h3 style={{ margin: '0 0 8px', fontSize: '15px', color: '#0c1f3f' }}>
              Báo cáo Tổng hợp Chăm sóc 72h theo Đại lý (RptHCCCusCare72hSummary)
            </h3>
            <VinaDataGrid
              rows={careSummary}
              rowKey={(r) => r.dealerCode}
              onExportExcel={() => exportFile('excel', '72h')}
              onExportPdf={() => exportFile('pdf', '72h')}
              columns={[
                { key: 'dealerCode', header: 'Mã ĐL', nowrap: true },
                { key: 'dealerName', header: 'Tên Đại lý' },
                { key: 'roAll', header: 'Tổng RO', numeric: true },
                { key: 'roCustomerPay', header: 'RO Khách trả', numeric: true },
                { key: 'roInsurance', header: 'RO Bảo hiểm', numeric: true },
                { key: 'contactedCount', header: 'Đã liên hệ', numeric: true },
                { key: 'escalatedCount', header: 'Chuyển KN', numeric: true },
                { key: 'completionRate', header: 'Tỷ lệ (%)', numeric: true, render: (v) => `${v}%` },
                { key: 'avgScore', header: 'CSAT TB', numeric: true }
              ]}
            />
          </div>

          <div>
            <h3 style={{ margin: '0 0 8px', fontSize: '15px', color: '#0c1f3f' }}>
              Bảng Xếp hạng Khảo sát VIN theo Đại lý (RptHCCDlsVINSurveyByDealerCode)
            </h3>
            <VinaDataGrid
              rows={dealerBoard}
              rowKey={(r) => r.dealerCode}
              onExportExcel={() => exportFile('excel', 'vin-survey')}
              onExportPdf={() => exportFile('pdf', 'vin-survey')}
              columns={[
                { key: 'dealerCode', header: 'Mã ĐL', nowrap: true },
                { key: 'dealerName', header: 'Tên Đại lý' },
                { key: 'region', header: 'Khu vực' },
                { key: 'vinSurveysCompleted', header: 'Lượt KS VIN', numeric: true },
                { key: 'avgCsat', header: 'CSAT TB', numeric: true },
                { key: 'avgNps', header: 'NPS TB', numeric: true },
                { key: 'care72hRate', header: 'Tỷ lệ 72h (%)', numeric: true, render: (v) => `${v}%` }
              ]}
            />
          </div>
        </div>
      ) : null}

      {/* Modal Ghi nhận cuộc gọi 72h */}
      {callTarget ? (
        <div className="vc-modal-backdrop" role="dialog" aria-modal="true" onClick={() => setCallTarget(null)}>
          <div className="vc-modal" onClick={(e) => e.stopPropagation()}>
            <h3 style={{ marginTop: 0 }}>Ghi nhận Cuộc gọi 72h · {callTarget.cusCareCodeSys}</h3>
            <p style={{ fontSize: '13px', color: '#475569' }}>
              Khách hàng: <strong>{callTarget.customerName}</strong> ({callTarget.customerPhone}) · Xe {callTarget.plateNo}
            </p>
            <form onSubmit={submit72hCall} style={{ display: 'grid', gap: '12px' }}>
              <div className="hcc-form-grid">
                <div className="hcc-field">
                  <label>Điểm hài lòng (1 - 5)</label>
                  <select value={callScore} onChange={(e) => setCallScore(Number(e.target.value))}>
                    <option value={5}>5 - Rất hài lòng</option>
                    <option value={4}>4 - Hài lòng</option>
                    <option value={3}>3 - Bình thường (Tự động mở Khiếu nại)</option>
                    <option value={2}>2 - Không hài lòng (Tự động mở Khiếu nại)</option>
                    <option value={1}>1 - Rất bức xúc (Mở Khiếu nại L1)</option>
                  </select>
                </div>
                <div className="hcc-field">
                  <label>Thời lượng đàm thoại (giây)</label>
                  <input type="number" min="10" value={callSec} onChange={(e) => setCallSec(e.target.value)} required />
                </div>
              </div>
              <div className="hcc-field">
                <label>Ghi chú phản hồi khách hàng</label>
                <textarea rows="3" value={callRemark} onChange={(e) => setCallRemark(e.target.value)} placeholder="Nhập chi tiết ý kiến khách hàng..." />
              </div>
              {Number(callScore) <= 3 ? (
                <div style={{ padding: '8px 12px', borderRadius: '8px', background: '#fef2f2', color: '#b91c1c', fontSize: '12.5px', fontWeight: 600 }}>
                  Lưu ý: Điểm ≤ 3 sẽ tự động khởi tạo hồ sơ Khiếu nại &amp; eTicket SLA cho Đại lý {callTarget.dealerCode}.
                </div>
              ) : null}
              <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '8px' }}>
                <button type="button" className="vc-btn" onClick={() => setCallTarget(null)}>Đóng</button>
                <button type="submit" className="vc-btn vc-btn-primary" disabled={busy}>Lưu kết quả gọi</button>
              </div>
            </form>
          </div>
        </div>
      ) : null}

      {/* Modal Nhập Khảo sát VIN */}
      {surveyTarget ? (
        <div className="vc-modal-backdrop" role="dialog" aria-modal="true" onClick={() => setSurveyTarget(null)}>
          <div className="vc-modal" onClick={(e) => e.stopPropagation()}>
            <h3 style={{ marginTop: 0 }}>Cập nhật Khảo sát Giao xe · {surveyTarget.dealNo}</h3>
            <form onSubmit={submitVinSurvey} style={{ display: 'grid', gap: '12px' }}>
              <div className="hcc-form-grid">
                <div className="hcc-field">
                  <label>Đánh giá TVBH (1-5)</label>
                  <input type="number" min="1" max="5" value={ratingSale} onChange={(e) => setRatingSale(e.target.value)} required />
                </div>
                <div className="hcc-field">
                  <label>Đánh giá Xe &amp; Bàn giao (1-5)</label>
                  <input type="number" min="1" max="5" value={ratingVehicle} onChange={(e) => setRatingVehicle(e.target.value)} required />
                </div>
                <div className="hcc-field">
                  <label>Điểm NPS Giới thiệu (0-10)</label>
                  <input type="number" min="0" max="10" value={npsScore} onChange={(e) => setNpsScore(e.target.value)} required />
                </div>
              </div>
              <div className="hcc-field">
                <label>Nhận xét của khách hàng</label>
                <textarea rows="3" value={surveyRemark} onChange={(e) => setSurveyRemark(e.target.value)} placeholder="Ý kiến khách hàng về lễ giao xe..." />
              </div>
              <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '8px' }}>
                <button type="button" className="vc-btn" onClick={() => setSurveyTarget(null)}>Hủy</button>
                <button type="submit" className="vc-btn vc-btn-primary" disabled={busy}>Lưu Khảo sát</button>
              </div>
            </form>
          </div>
        </div>
      ) : null}

      {/* Modal Import VIN */}
      {importOpen ? (
        <div className="vc-modal-backdrop" role="dialog" aria-modal="true" onClick={() => setImportOpen(false)}>
          <div className="vc-modal" onClick={(e) => e.stopPropagation()}>
            <h3 style={{ marginTop: 0 }}>Import Xe Giao mới theo VIN</h3>
            <form onSubmit={submitVinImport} style={{ display: 'grid', gap: '12px' }}>
              <div className="hcc-form-grid">
                <div className="hcc-field">
                  <label>Mã Đại lý</label>
                  <input value={importDealer} onChange={(e) => setImportDealer(e.target.value)} required />
                </div>
                <div className="hcc-field">
                  <label>Khách hàng mua xe *</label>
                  <input value={importCustomer} onChange={(e) => setImportCustomer(e.target.value)} required />
                </div>
                <div className="hcc-field">
                  <label>Số điện thoại *</label>
                  <input value={importPhone} onChange={(e) => setImportPhone(e.target.value)} required />
                </div>
                <div className="hcc-field">
                  <label>Số VIN *</label>
                  <input value={importVin} onChange={(e) => setImportVin(e.target.value)} required />
                </div>
                <div className="hcc-field">
                  <label>Biển số xe</label>
                  <input value={importPlate} onChange={(e) => setImportPlate(e.target.value)} required />
                </div>
                <div className="hcc-field">
                  <label>Dòng xe</label>
                  <input value={importModel} onChange={(e) => setImportModel(e.target.value)} required />
                </div>
              </div>
              <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '8px' }}>
                <button type="button" className="vc-btn" onClick={() => setImportOpen(false)}>Đóng</button>
                <button type="submit" className="vc-btn vc-btn-primary" disabled={busy}>Import ngay</button>
              </div>
            </form>
          </div>
        </div>
      ) : null}
    </div>
  );
}
