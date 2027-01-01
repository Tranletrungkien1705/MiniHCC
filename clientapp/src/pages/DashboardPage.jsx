// Overview of the service hall: what is waiting on the left, the hall itself (scene/counterhall.js) stays on the right.
import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { VinaWorkflowMap, useVinaPageExport } from '../vinacore-ui';
import { apiFetch, downloadFile } from '../api';
import { VinaScene } from '../scene/VinaScene.jsx';
import { HccPending } from '../components/hccMotion.jsx';

const num = (n) => Number(n || 0).toLocaleString('vi-VN');
const dec = (n) => (n === null || n === undefined ? '—' : Number(n).toLocaleString('vi-VN', { maximumFractionDigits: 1 }));
const when = (v) => new Date(v).toLocaleString('vi-VN', { hour: '2-digit', minute: '2-digit', day: '2-digit', month: '2-digit' });
/** Time left until the promised answer. */
const due = (v) => {
  const h = (new Date(v) - Date.now()) / 36e5;
  const text = Math.abs(h) >= 48 ? `${Math.round(Math.abs(h) / 24)} ngày` : Math.abs(h) >= 1 ? `${Math.round(Math.abs(h))} giờ` : `${Math.max(1, Math.round(Math.abs(h) * 60))} phút`;
  return h < 0 ? { late: true, text: `Quá hạn ${text}` } : { late: false, text: `Còn ${text}` };
};

/** One block loads by itself: undefined = loading, null = failed. */
function useBlock(url, refreshKey) {
  const [data, setData] = useState();
  const load = useCallback(() => apiFetch(url).then(setData).catch(() => setData((old) => old ?? null)), [url]);
  useEffect(() => { load(); }, [load, refreshKey]);
  return [data, load];
}
const Wait = ({ label }) => <HccPending compact label={label} />;
const Fail = ({ again }) => <p className="ch-fail" role="alert">Không tải được. <button type="button" className="ch-link" onClick={again}>Thử lại</button></p>;

function Week({ rows, field, label }) {
  const top = Math.max(1, ...rows.map((r) => r[field]));
  const sum = rows.reduce((s, r) => s + r[field], 0);
  return (
    <div className="ch-week">
      <p>{label}<b>{num(sum)}</b></p>
      <ol>{rows.map((r) => <li key={r.dayLabel} title={`${r.dayLabel}: ${num(r[field])}`}><i style={{ height: `${(r[field] / top) * 100}%` }} /></li>)}</ol>
    </div>
  );
}

export default function DashboardPage({ onNavigate, onOpenComplaint, refreshKey }) {
  const [d, loadD] = useBlock('/api/dashboard', refreshKey);
  const [complaints, loadC] = useBlock('/api/complaints', refreshKey);
  const [calls, loadCalls] = useBlock('/api/care72h/calls', refreshKey);

  useVinaPageExport({
    title: 'Báo cáo Điều hành Chăm sóc Khách hàng MiniHCC',
    onExportExcel: () => downloadFile('/api/export/excel?scope=overview', 'MiniHCC_BaoCaoDieuHanh.xlsx'),
    onExportPdf: () => downloadFile('/api/export/pdf?scope=overview', 'MiniHCC_BaoCaoDieuHanh.pdf')
  }, []);

  const counters = useMemo(() => (d ? [
    { label: 'Gọi 72 giờ', value: d.total72hQueue - d.completed72hCalls, to: 'care72h', unit: 'khách' },
    { label: 'Khách lỡ hẹn', value: d.totalNoShows - d.rescuedNoShows, to: 'noshows', unit: 'khách' },
    { label: 'Khiếu nại', value: d.openComplaints, to: 'complaints', unit: 'hồ sơ' },
    { label: 'Gọi lại', value: d.pendingCallbacks, to: 'callbacks', unit: 'cuộc' },
    { label: 'Duyệt hội viên', value: d.pendingMemberApprovals, to: 'members', unit: 'hồ sơ' }
  ] : []), [d]);
  const items = useMemo(() => counters.map((c) => ({ label: c.label, note: `${num(c.value)} ${c.unit}` })), [counters]);
  const total = counters.reduce((s, c) => s + c.value, 0);

  const open = useMemo(() => (complaints || []).filter((c) => !['F', 'C'].includes(c.complaintStatus)).sort((a, b) => new Date(a.complaintMaxDTimeUtc) - new Date(b.complaintMaxDTimeUtc)), [complaints]);
  const late = open.filter((c) => due(c.complaintMaxDTimeUtc).late).length;
  const board = d?.dealerLeaderboard || [];
  const week = d?.dailyTrends || [];
  const at = (i) => counters[i]?.value;

  const steps = [
    { id: 'b1', stepNo: 1, phase: 'input', title: 'Hồ sơ xe và lịch hẹn', role: 'Cố vấn dịch vụ', count: d?.totalAppointments, countLabel: 'lịch hẹn', status: 'ok', to: 'garage' },
    { id: 'b2', stepNo: 2, phase: 'process', title: 'Gọi hỏi thăm sau 72 giờ', role: 'CSKH', count: at(0), countLabel: 'chờ gọi', status: at(0) ? 'warn' : 'ok', to: 'care72h' },
    { id: 'b3', stepNo: 3, phase: 'process', title: 'Khảo sát xe mới giao', role: 'CSKH', count: d && d.totalVinSurveys - d.completedVinSurveys, countLabel: 'chờ trả lời', status: 'ok', to: 'vin-survey' },
    { id: 'b4', stepNo: 4, phase: 'approve', title: 'Đặt lại lịch lỡ hẹn', role: 'Điều phối', count: at(1), countLabel: 'chờ gọi', status: at(1) ? 'warn' : 'ok', to: 'noshows' },
    { id: 'b5', stepNo: 5, phase: 'approve', title: 'Xử lý khiếu nại', role: 'Trưởng ca', count: at(2), countLabel: 'đang mở', status: d?.slaBreachedComplaints ? 'danger' : at(2) ? 'warn' : 'ok', to: 'complaints' },
    { id: 'b6', stepNo: 6, phase: 'finance', phaseLabel: '4. Tiếp thị', title: 'Chiến dịch Zalo', role: 'Tiếp thị', count: d?.totalZaloSent, countLabel: 'lượt gửi', status: 'ok', to: 'zalo-campaigns' },
    { id: 'b7', stepNo: 7, phase: 'done', title: 'Xếp hạng đại lý', role: 'Quản lý', count: d && board.length, countLabel: 'đại lý', status: 'ok', to: 'reports' }
  ];

  return (
    <div className="ch" data-dash="cot-dung">
      <div className="ch-main">
        <section className="ch-hero">
          {d ? <><h1>Hồ sơ chờ xử lý<strong>{num(total)}</strong></h1><p>{late ? <button type="button" className="ch-link" onClick={() => onNavigate?.('complaints')}>{num(late)} khiếu nại đã quá hạn trả lời</button> : total ? 'Không có khiếu nại nào quá hạn.' : 'Các quầy đều trống, không còn ai phải chờ.'}</p></>
            : d === null ? <><h1>Hồ sơ chờ xử lý</h1><Fail again={loadD} /></> : <Wait label="Đang tải hồ sơ chờ xử lý…" />}
        </section>

        <section>
          <div className="ch-top"><h2>Khiếu nại cần trả lời</h2><button type="button" className="ch-link" onClick={() => onNavigate?.('complaints')}>Tất cả khiếu nại</button></div>
          {complaints === undefined ? <Wait label="Đang tải khiếu nại cần trả lời…" /> : complaints === null ? <Fail again={loadC} /> : !open.length ? <p className="ch-note">Không còn khiếu nại nào đang mở.</p> : (
            <ul className="ch-due">
              {open.slice(0, 5).map((c) => { const t = due(c.complaintMaxDTimeUtc); return (
                <li key={c.complaintCodeSys}><button type="button" onClick={() => onOpenComplaint?.(c.complaintCodeSys)}><strong>{c.customerName}</strong><em className={t.late ? 'late' : undefined}>{t.text}</em><span>{c.complaintTagName || 'Chưa phân loại'}</span><span>{c.plateNo || c.customerPhone}</span></button></li>
              ); })}
            </ul>
          )}
        </section>

        <section>
          <div className="ch-top"><h2>Bảy ngày qua</h2>{week.length > 0 && <span className="ch-note">{week[0].dayLabel} – {week[week.length - 1].dayLabel}</span>}</div>
          {d === undefined ? <Wait label="Đang tải nhịp chăm sóc…" /> : d === null ? <Fail again={loadD} /> : (
            <div className="ch-weeks"><Week rows={week} field="calls72h" label="Cuộc gọi 72 giờ" /><Week rows={week} field="surveysCompleted" label="Khảo sát xong" /><Week rows={week} field="appointmentsBooked" label="Lịch hẹn đến xưởng" /></div>
          )}
        </section>
      </div>

      <div className="ch-hall">
        <VinaScene load={() => import('../scene/counterhall.js')} data={counters} items={items} onPick={(i) => counters[i] && onNavigate?.(counters[i].to)} label="Sảnh phục vụ, mỗi quầy một loại việc đang chờ" />
        {d && !total && <p className="ch-none">Sảnh đang trống</p>}
      </div>

      <section className="ch-low">
        <div className="ch-top"><h2>Cuộc gọi vừa xong</h2><button type="button" className="ch-link" onClick={() => onNavigate?.('care72h')}>Hàng đợi 72 giờ</button></div>
        {calls === undefined ? <Wait label="Đang tải cuộc gọi vừa xong…" /> : calls === null ? <Fail again={loadCalls} /> : !calls.length ? <p className="ch-note">Chưa có cuộc gọi nào.</p> : (
          <ul className="ch-calls">{calls.slice(0, 6).map((c) => <li key={c.id || c.callId}><time>{when(c.startDTime)}</time><span>{c.outcome}</span><b className={c.satisfactionScore <= 3 ? 'low' : undefined}>{c.satisfactionScore}/5</b></li>)}</ul>
        )}
      </section>
      <section className="ch-low">
        <div className="ch-top"><h2>Đại lý</h2><button type="button" className="ch-link" onClick={() => onNavigate?.('reports')}>Bảng xếp hạng</button></div>
        {d === undefined ? <Wait label="Đang tải số liệu đại lý…" /> : d === null ? <Fail again={loadD} /> : !board.length ? <p className="ch-note">Chưa có đại lý nào.</p> : (
          <table className="ch-table"><thead><tr><th>Đại lý</th><th>Đã gọi 72 giờ</th><th>Khách chấm</th><th>Khiếu nại</th></tr></thead>
            <tbody>{board.slice(0, 6).map((r) => <tr key={r.dealerCode}><td>{r.dealerName}</td><td>{r.care72hRate === null ? '—' : `${dec(r.care72hRate)}%`}</td><td>{r.avgCsat === null ? '—' : `${dec(r.avgCsat)}/5`}</td><td>{num(r.openComplaints)}</td></tr>)}</tbody></table>
        )}
      </section>

      <div className="ch-flow"><VinaWorkflowMap title="Quy trình chăm sóc khách hàng" steps={steps} activeStepId={late ? 'b5' : 'b2'} onSelectStep={(s) => s?.to && onNavigate?.(s.to)} defaultCollapsed /></div>
    </div>
  );
}
