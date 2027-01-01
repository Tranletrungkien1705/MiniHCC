import React, { useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react';
import { apiFetch, getSavedAuth } from '../api';
import { useVinaPageExport } from '../vinacore-ui';
import './hcc-zalo-template-workspace.css';

export const HCC_TEMPLATE_EXPORT_KEY = 'hcc-zalo-templates';
const TABS = [
  ['zalo-campaigns', 'Chiến dịch Zalo ZNS'],
  ['zalo-templates', 'Mẫu tin Zalo (ZaloTemplate)'],
  ['members', 'Đăng ký Hội viên (NĐ 13/2023)'],
  ['garage', 'Garage Xe & Hội viên (SerCustomerCar)']
];
const valueOf = (row, field) => {
  if (!row || typeof row !== 'object' || Array.isArray(row)) return undefined;
  const keys = Object.keys(row).filter(k => k.toLowerCase() === field.toLowerCase());
  return keys.length === 1 ? row[keys[0]] : undefined;
};
const safeCode = (v, max) => typeof v === 'string' && v.length > 0 && v.length <= max &&
  v.trim() === v && !/[\u0000-\u001f\u007f]/.test(v) ? v : null;
const recordedText = (v, max) => typeof v === 'string' && v.length <= max ? v : null;
const present = v => typeof v === 'string' && v.trim() ? v : 'Chưa ghi nhận';

// Observable owner only. The existing native fallback authorization and AccountGate remain authoritative.
// No tenant-specific template data contract exists; do not infer one from a display name or role.
export function templateSessionStamp(session, user) {
  if (session?.authenticated) {
    const actor = session.userId || session.email;
    const roles = Array.isArray(session.roles) ? session.roles.filter(r => typeof r === 'string' && r).slice().sort() : [];
    if (typeof actor !== 'string' || !actor.trim() || typeof session.tenant !== 'string' || !session.tenant.trim() || !roles.length) return null;
    return JSON.stringify(['sso', actor, session.email || '', session.tenant, roles]);
  }
  if (user) {
    const actor = user.userId || user.email;
    if (typeof actor !== 'string' || !actor.trim() || typeof user.role !== 'string' || !user.role.trim()) return null;
    return JSON.stringify(['local', actor, user.email || '', user.dealerCode || '', user.role]);
  }
  return null;
}
export function templateLocalMarker() {
  try { return { valid: true, token: localStorage.getItem('minihcc_token'), user: localStorage.getItem('minihcc_user') }; }
  catch { return { valid: false, token: null, user: null }; }
}
export const sameTemplateMarker = (a, b) => Boolean(a?.valid && b?.valid && a.token === b.token && a.user === b.user);

// The server returns the shared ZaloTemplate catalogue, not CRM recipient records. Check the real
// unique native keys; retain only the old seven display fields. Never expand/interpolate preview text.
export function templateCatalogue(raw) {
  if (!Array.isArray(raw)) return null;
  const ids = new Set(), codes = new Set(), rows = [];
  for (const row of raw) {
    const id = safeCode(valueOf(row, 'id'), 128);
    const templateId = safeCode(valueOf(row, 'templateId'), 48);
    if (!id || !templateId || ids.has(id) || codes.has(templateId)) return null;
    ids.add(id); codes.add(templateId);
    const price = valueOf(row, 'priceVnd');
    rows.push({
      templateId,
      templateName: recordedText(valueOf(row, 'templateName'), 180),
      channelType: safeCode(valueOf(row, 'channelType'), 32),
      subFormCode: safeCode(valueOf(row, 'subFormCode'), 48),
      priceVnd: Number.isSafeInteger(price) && price >= 0 ? price : null,
      status: safeCode(valueOf(row, 'status'), 32),
      previewContent: recordedText(valueOf(row, 'previewContent'), 600)
    });
  }
  return rows;
}
export const templateSelectOptions = (rows, key) => [...new Set(rows.map(r => r[key]).filter(v => typeof v === 'string' && v))].sort((a,b) => a.localeCompare(b, 'vi'));
export function templateFilter(rows, filter) {
  const q = String(filter?.query || '').trim().toLocaleLowerCase('vi-VN');
  return rows.filter(r =>
    (!filter?.channel || filter.channel === r.channelType) &&
    (!filter?.status || filter.status === r.status) &&
    (!q || [r.templateId, r.templateName, r.subFormCode, r.previewContent].some(v => typeof v === 'string' && v.toLocaleLowerCase('vi-VN').includes(q))));
}
const priceText = v => v === null ? 'Chưa ghi nhận' : v.toLocaleString('vi-VN') + ' đ';
const EMPTY = { query: '', channel: '', status: '' };
const PAGE_SIZE = 15;

// This is the original native Excel endpoint, gated only by the existing session and a live, observable page receipt.
// The PDF native contract asserts OA approval/sign-off without proof and silently limits rows: leave that callback held.
// No server tenant mapping, point-in-time server snapshot or invisible HttpOnly rotation proof is inferred.
export async function downloadTemplateExcel(isCurrent, marker, signal) {
  const live = () => isCurrent() && !signal.aborted && sameTemplateMarker(marker, templateLocalMarker());
  if (!live()) return false;
  const { token } = getSavedAuth();
  if ((marker.token || '') !== token || !live()) return false;
  const endpoint = '/api/export/excel?scope=zalo-templates';
  const options = { method: 'GET', credentials: 'same-origin', cache: 'no-store', redirect: 'error', _vcRefreshRetried: true, signal,
    headers: token ? { Authorization: 'Bearer ' + token } : {} };
  if (!live()) return false;
  const response = await fetch(endpoint, options);
  if (!live()) return false;
  if (response.status !== 200 || response.redirected || !response.url ||
      response.url !== new URL(endpoint, window.location.origin).href ||
      response.headers.get('content-type')?.split(';')[0].trim().toLowerCase() !== 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet') {
    throw new Error('Không nhận được tệp Excel danh mục hợp lệ.');
  }
  if (!live()) return false;
  const blob = await response.blob();
  if (!live()) return false;
  if (blob.size < 4) throw new Error('Tệp Excel danh mục không hợp lệ.');
  const magic = new Uint8Array(await blob.slice(0, 4).arrayBuffer());
  if (!live()) return false;
  if (magic[0] !== 0x50 || magic[1] !== 0x4b || magic[2] !== 0x03 || magic[3] !== 0x04) throw new Error('Tệp Excel danh mục không hợp lệ.');
  const disposition = response.headers.get('content-disposition') || '';
  const name = /filename\*?=(?:UTF-8''|")?([^";\n]+)"?/i.exec(disposition);
  let filename = 'MiniHCC_MauTinZaloZNS.xlsx';
  if (name) {
    try {
      const decoded = decodeURIComponent(name[1].replace(/"/g, ''));
      if (/^MiniHCC_MauTinZaloZNS(?:_[0-9]{8})?\.xlsx$/.test(decoded)) filename = decoded;
    } catch { /* retain the known native fallback file name */ }
  }
  if (!live()) return false;
  const url = URL.createObjectURL(blob);
  let link = null, clicked = false;
  try {
    if (!live()) return false;
    link = document.createElement('a');
    link.href = url; link.download = filename;
    document.body.appendChild(link);
    if (!live()) return false;
    link.click(); clicked = true;
    return true;
  } finally {
    link?.remove();
    if (clicked) window.setTimeout(() => URL.revokeObjectURL(url), 2000);
    else URL.revokeObjectURL(url);
  }
}

export default function HccZaloTemplatesPage({ refreshKey, scopeKey, isViewCurrent, onTabChange }) {
  const [state, setState] = useState({ phase: 'loading', receipt: null });
  const [filter, setFilter] = useState(EMPTY);
  const [selected, setSelected] = useState(null);
  const [page, setPage] = useState(1);
  const epoch = useRef(0), active = useRef(false), request = useRef(null), receipt = useRef(null), exportRead = useRef(null);
  const scopeRef = useRef(scopeKey), viewRef = useRef(isViewCurrent);
  const inspectorRef = useRef(null), selectedButtonRef = useRef(null);
  scopeRef.current = scopeKey; viewRef.current = isViewCurrent;
  const alive = owner => Boolean(owner && active.current && owner.epoch === epoch.current && owner.scopeKey &&
    owner.scopeKey === scopeRef.current && viewRef.current(owner.scopeKey) && !document.hidden &&
    sameTemplateMarker(owner.marker, templateLocalMarker()));
  const current = owner => alive(owner) && receipt.current === owner;
  const invalidate = () => {
    epoch.current += 1; request.current?.controller.abort(); request.current = null; receipt.current = null;
    exportRead.current?.abort(); exportRead.current = null;
  };
  const hold = () => { invalidate(); setState({ phase: 'held', receipt: null }); setSelected(null); };
  const load = async () => {
    const scope = scopeRef.current, marker = templateLocalMarker();
    if (!active.current || !scope || !viewRef.current(scope) || document.hidden || !marker.valid) { hold(); return; }
    invalidate(); setState({ phase: 'loading', receipt: null }); setSelected(null); setPage(1);
    const controller = new AbortController(), owner = { epoch: epoch.current, scopeKey: scope, marker, controller };
    request.current = owner;
    try {
      const raw = await apiFetch('/api/zalo-templates', { cache: 'no-store', redirect: 'error', _vcRefreshRetried: true, signal: controller.signal });
      if (!alive(owner) || controller.signal.aborted) return;
      const rows = templateCatalogue(raw);
      if (!rows) { setState({ phase: 'invalid', receipt: null }); return; }
      const snapshot = { ...owner, rows };
      receipt.current = snapshot; setState({ phase: 'ready', receipt: { epoch: snapshot.epoch, rows: snapshot.rows } });
    } catch (_) {
      if (alive(owner) && !controller.signal.aborted) setState({ phase: 'error', receipt: null });
    } finally {
      if (request.current === owner) request.current = null;
    }
  };
  useLayoutEffect(() => {
    active.current = true;
    const storage = e => { if (e.key === null || e.key === 'minihcc_token' || e.key === 'minihcc_user') hold(); };
    const hidden = () => { if (document.hidden) hold(); };
    window.addEventListener('storage', storage);
    window.addEventListener('vina:auth-changed', hold);
    window.addEventListener('pagehide', hold);
    document.addEventListener('visibilitychange', hidden);
    const timer = window.setInterval(() => {
      const owner = receipt.current || request.current;
      if (owner && !alive(owner)) hold();
    }, 500);
    return () => {
      active.current = false; invalidate();
      window.clearInterval(timer);
      window.removeEventListener('storage', storage);
      window.removeEventListener('vina:auth-changed', hold);
      window.removeEventListener('pagehide', hold);
      document.removeEventListener('visibilitychange', hidden);
    };
  }, []);
  useEffect(() => { load(); }, [refreshKey, scopeKey]);

  const accepted = state.phase === 'ready' && receipt.current?.epoch === state.receipt?.epoch && current(receipt.current) ? receipt.current : null;
  const rows = accepted?.rows || [];
  const filtered = useMemo(() => templateFilter(rows, filter), [rows, filter]);
  const pages = Math.max(1, Math.ceil(filtered.length / PAGE_SIZE));
  const visible = filtered.slice((page - 1) * PAGE_SIZE, page * PAGE_SIZE);
  const selectedRow = selected && filtered.find(r => r.templateId === selected);
  const change = (key, value) => { setFilter(f => ({ ...f, [key]: value })); setSelected(null); setPage(1); };
  const focusSection = node => {
    if (!node) return;
    node.focus({ preventScroll: true });
    node.scrollIntoView({ behavior: window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth', block: 'start' });
  };
  const choose = id => {
    if (!current(accepted) || !visible.some(r => r.templateId === id)) return;
    setSelected(id);
    // Explicit selection on stacked layouts, never an automatic jump during loading.
    if (window.matchMedia('(max-width: 1100px)').matches) window.requestAnimationFrame(() => {
      if (current(accepted)) focusSection(inspectorRef.current);
    });
  };
  const returnToRow = () => { if (current(accepted) && selectedRow) focusSection(selectedButtonRef.current); };
  const changePage = next => { if (current(accepted) && next >= 1 && next <= pages) { setPage(next); setSelected(null); } };
  const phase = accepted ? 'ready' : state.phase === 'ready' ? 'held' : state.phase;
  const status = phase === 'loading' ? 'Đang đọc danh mục' : phase === 'error' ? 'Không đọc được danh mục' :
    phase === 'invalid' ? 'Phản hồi danh mục không hợp lệ' : phase === 'held' ? 'Cần đọc lại danh mục' : 'Danh mục đã nhận';
  // Keep only the actual original Excel catalogue export. No PDF approval/sign-off claim or callback.
  const exportCatalogue = async owner => {
    if (!current(owner) || exportRead.current) return false;
    const controller = new AbortController();
    exportRead.current = controller;
    try {
      return await downloadTemplateExcel(() => current(owner) && exportRead.current === controller, owner.marker, controller.signal);
    } catch (_) {
      if (!current(owner) || controller.signal.aborted) return false;
      throw new Error('Không nhận được tệp Excel danh mục hợp lệ. Đọc lại danh mục trước khi thử lại.');
    } finally {
      if (exportRead.current === controller) exportRead.current = null;
    }
  };
  useVinaPageExport(accepted ? {
    screenKey: HCC_TEMPLATE_EXPORT_KEY,
    title: 'Mẫu tin Zalo ZNS (toàn danh mục)',
    onExportExcel: () => exportCatalogue(accepted)
  } : null);

  return <section className="hcc-zalo-workspace" data-no-row-detail="true" aria-label="Mẫu tin Zalo ZNS">
    <nav className="hcc-zalo-tabs" aria-label="Zalo và Hội viên">
      {TABS.map(([id, label]) => <button type="button" key={id} className={'hcc-zalo-tab' + (id === 'zalo-templates' ? ' active' : '')}
        aria-current={id === 'zalo-templates' ? 'page' : undefined} onClick={() => id !== 'zalo-templates' && onTabChange?.(id)}>{label}</button>)}
    </nav>
    <header className="hcc-zalo-head">
      <div>
        <p className="hcc-zalo-kicker">Chăm sóc khách hàng / Thư viện nội dung</p>
        <h2>Mẫu tin Zalo ZNS</h2>
        <p>Tra cứu nội dung mẫu đã lưu, vai trò của mẫu và kênh sử dụng. Nội dung xem trước không được gửi đến người nhận và không xác nhận phê duyệt Zalo OA.</p>
      </div>
      <button type="button" className="vc-btn vc-btn-primary" disabled={phase === 'loading'} onClick={load}>Đọc lại danh mục</button>
    </header>
    <div className="hcc-zalo-controls">
      <label htmlFor="hcc-zalo-search">Tìm mẫu<input id="hcc-zalo-search" data-no-translate="true" value={filter.query} placeholder="Mã, tên, SubForm hoặc nội dung" onChange={e => change('query', e.target.value)} /></label>
      <label htmlFor="hcc-zalo-channel">Kênh<select id="hcc-zalo-channel" value={filter.channel} onChange={e => change('channel', e.target.value)}>
        <option value="">Tất cả kênh</option>{templateSelectOptions(rows, 'channelType').map(v => <option data-no-translate="true" key={v} value={v}>{v}</option>)}
      </select></label>
      <label htmlFor="hcc-zalo-status">Trạng thái lưu<select id="hcc-zalo-status" value={filter.status} onChange={e => change('status', e.target.value)}>
        <option value="">Tất cả trạng thái</option>{templateSelectOptions(rows, 'status').map(v => <option data-no-translate="true" key={v} value={v}>{v}</option>)}
      </select></label>
      <button type="button" className="vc-btn" disabled={!filter.query && !filter.channel && !filter.status} onClick={() => { setFilter(EMPTY); setPage(1); setSelected(null); }}>Xóa lọc</button>
    </div>
    <div className="hcc-zalo-rail" role="status" aria-live="polite">
      <span><span className={'hcc-zalo-dot hcc-zalo-dot--' + phase} aria-hidden="true"/>{status}</span>
      <span>{accepted ? filtered.length + ' mẫu khớp / ' + rows.length + ' mẫu trong danh mục' : 'Chưa xác nhận số mẫu'}</span>
      <span>Chỉ xem · Excel gốc là toàn danh mục, không theo lọc tại màn hình</span>
    </div>
    <p className="hcc-zalo-pdf-note">PDF chưa mở: bản in gốc giới hạn 40 dòng, còn thông tin duyệt mẫu và ký xác nhận chưa có nguồn kiểm chứng.</p>
    <div className="hcc-zalo-stage">
      <div className="hcc-zalo-index" aria-busy={phase === 'loading'}>
        <table role="table" aria-label="Danh mục mẫu Zalo" data-no-row-detail="true">
          <thead role="rowgroup"><tr role="row">{['Template ID / Tên mẫu','Kênh','SubForm','Đơn giá lưu','Trạng thái lưu'].map(v => <th scope="col" role="columnheader" key={v}>{v}</th>)}</tr></thead>
          <tbody role="rowgroup">
            {!accepted && <tr role="row" className="hcc-zalo-state"><td colSpan={5} role="cell"><strong>{status}</strong><span>{phase === 'loading' ? 'Đợi dữ liệu danh mục hiện tại.' : 'Không sử dụng dữ liệu cũ. Đọc lại khi phiên hiện tại sẵn sàng.'}</span></td></tr>}
            {accepted && !filtered.length && <tr role="row" className="hcc-zalo-state"><td colSpan={5} role="cell"><strong>{rows.length ? 'Không có mẫu khớp bộ lọc.' : 'Danh mục chưa có mẫu.'}</strong><span>{rows.length ? 'Thử xóa lọc hoặc nhập từ khóa khác.' : 'Chưa có mẫu nào trong phản hồi.'}</span></td></tr>}
            {visible.map(r => <tr role="row" key={r.templateId} className={'hcc-zalo-index-row' + (selectedRow === r ? ' selected' : '')}>
              <td role="cell" data-label="Template ID / Tên mẫu"><button type="button" className="hcc-zalo-choice" ref={selectedRow === r ? selectedButtonRef : null} aria-pressed={selectedRow === r} onClick={() => choose(r.templateId)}>
                <strong data-no-translate="true">{r.templateId}</strong><span data-no-translate="true">{present(r.templateName)}</span>
              </button></td>
              <td role="cell" data-label="Kênh" data-no-translate="true">{present(r.channelType)}</td>
              <td role="cell" data-label="SubForm" data-no-translate="true">{present(r.subFormCode)}</td>
              <td role="cell" data-label="Đơn giá lưu" data-no-translate="true">{priceText(r.priceVnd)}</td>
              <td role="cell" data-label="Trạng thái lưu" data-no-translate="true"><span className="hcc-zalo-recorded">{present(r.status)}</span></td>
            </tr>)}
          </tbody>
        </table>
        <footer className="hcc-zalo-footer">
          <b>Trang {page}{accepted ? '/' + pages : ''}</b>
          <div><button type="button" className="vc-btn" disabled={!accepted || page <= 1} onClick={() => changePage(page - 1)}>‹ Trước</button><button type="button" className="vc-btn" disabled={!accepted || page >= pages} onClick={() => changePage(page + 1)}>Sau ›</button></div>
        </footer>
      </div>
      <aside className="hcc-zalo-inspector" ref={inspectorRef} tabIndex={-1} aria-label="Nội dung mẫu đã chọn" aria-live="polite">
        <div className="hcc-zalo-inspector-label">Nội dung mẫu ZNS</div>
        {selectedRow ? <>
          <h3 data-no-translate="true">{present(selectedRow.templateName)}</h3>
          <p className="hcc-zalo-id" data-no-translate="true">{selectedRow.templateId}</p>
          <dl><div><dt>Kênh</dt><dd data-no-translate="true">{present(selectedRow.channelType)}</dd></div><div><dt>SubForm</dt><dd data-no-translate="true">{present(selectedRow.subFormCode)}</dd></div><div><dt>Trạng thái lưu</dt><dd data-no-translate="true">{present(selectedRow.status)}</dd></div><div><dt>Đơn giá lưu trong danh mục</dt><dd data-no-translate="true">{priceText(selectedRow.priceVnd)}</dd></div></dl>
          <div className="hcc-zalo-preview" data-no-translate="true">{present(selectedRow.previewContent)}</div>
          <p className="hcc-zalo-hint">Hiển thị nguyên văn mẫu đã lưu, không thay thế biến bằng thông tin khách hàng.</p>
          <button type="button" className="vc-btn hcc-zalo-back" onClick={returnToRow}>Về mẫu đã chọn</button>
        </> : <div className="hcc-zalo-inspector-empty"><b>Chọn một mã mẫu để đối chiếu</b><p>Thông tin của mẫu sẽ xuất hiện tại đây, không tự chọn hay tự gửi nội dung.</p></div>}
      </aside>
    </div>
  </section>;
}
