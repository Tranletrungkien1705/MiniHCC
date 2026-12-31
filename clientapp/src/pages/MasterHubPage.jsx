import React, { useEffect, useState } from 'react';
import { VinaDataGrid, useVinaPageExport } from '../vinacore-ui';
import { MASTER_DEFINITIONS } from '../data/masterRegistry';
import { apiFetch, exportCurrentTable } from '../api';
import HccModal from '../components/HccModal';
import './hcc-master-catalog-presentation.css';

function formatExportCell(col, row) {
  const raw = row?.[col.key];
  if (typeof col.render === 'function') {
    const rendered = col.render(raw, row);
    if (typeof rendered === 'string' || typeof rendered === 'number') {
      return rendered;
    }
  }
  if (typeof raw === 'boolean') return raw ? 'Có' : 'Không';
  return raw ?? '';
}

export default function MasterHubPage({ entityKey, refreshKey, onNotify }) {
  const def = MASTER_DEFINITIONS[entityKey] || MASTER_DEFINITIONS.dealers;
  const [rows, setRows] = useState([]);
  const [modalMode, setModalMode] = useState(null); // 'create' | 'edit' | null
  const [formState, setFormState] = useState({});
  const [editingId, setEditingId] = useState(null);
  const [busy, setBusy] = useState(false);

  useVinaPageExport(
    {
      title: `Danh mục Master: ${def.label}`,
      onExportExcel: () =>
        exportCurrentTable(
          'xlsx',
          `Danh mục Master: ${def.label}`,
          def.columns.map((c) => c.header),
          rows.map((r) => def.columns.map((c) => formatExportCell(c, r)))
        ),
      onExportPdf: () =>
        exportCurrentTable(
          'pdf',
          `DANH MỤC MASTER: ${def.label.toUpperCase()}`,
          def.columns.map((c) => c.header),
          rows.map((r) => def.columns.map((c) => formatExportCell(c, r)))
        )
    },
    [def.key, rows]
  );

  const loadRows = async () => {
    try {
      const data = await apiFetch(`/api/masters/${def.key}`);
      setRows(data || []);
    } catch (e) {
      onNotify?.(e.message, true);
    }
  };

  useEffect(() => {
    loadRows();
  }, [def.key, refreshKey]);

  const openCreate = () => {
    const initial = {};
    for (const f of def.fields) {
      initial[f.name] = f.defaultValue ?? (f.type === 'checkbox' ? false : f.type === 'select' ? f.options?.[0] || '' : '');
    }
    setFormState(initial);
    setEditingId(null);
    setModalMode('create');
  };

  const openEdit = (row) => {
    setFormState({ ...row });
    setEditingId(row.id || row[def.idField]);
    setModalMode('edit');
  };

  const saveForm = async (e) => {
    e.preventDefault();
    setBusy(true);
    try {
      const payload = { ...formState };
      for (const f of def.fields) {
        if (f.type === 'number') payload[f.name] = Number(payload[f.name] || 0);
      }

      if (modalMode === 'create') {
        await apiFetch(`/api/masters/${def.key}`, {
          method: 'POST',
          body: JSON.stringify(payload)
        });
        onNotify?.(`Đã thêm mới bản ghi vào ${def.shortLabel}.`);
      } else {
        await apiFetch(`/api/masters/${def.key}/${encodeURIComponent(editingId)}`, {
          method: 'PUT',
          body: JSON.stringify(payload)
        });
        onNotify?.(`Đã cập nhật bản ghi trong ${def.shortLabel}.`);
      }
      setModalMode(null);
      await loadRows();
    } catch (ex) {
      onNotify?.(ex.message, true);
    } finally {
      setBusy(false);
    }
  };

  const deleteRow = async (row) => {
    const targetId = row.id || row[def.idField];
    if (!window.confirm(`Xóa bản ghi '${row[def.idField]}' khỏi ${def.shortLabel}?`)) return;
    try {
      await apiFetch(`/api/masters/${def.key}/${encodeURIComponent(targetId)}`, { method: 'DELETE' });
      onNotify?.(`Đã xóa ${row[def.idField]}.`);
      await loadRows();
    } catch (ex) {
      onNotify?.(ex.message, true);
    }
  };

  const gridColumns = [
    ...def.columns,
    {
      key: '__actions',
      header: 'Thao tác',
      nowrap: true,
      render: (_, row) => (
        <div style={{ display: 'flex', gap: '6px' }}>
          <button type="button" className="vc-btn" onClick={() => openEdit(row)}>Sửa</button>
          <button type="button" className="vc-btn" style={{ color: '#b91c1c' }} onClick={() => deleteRow(row)}>Xóa</button>
        </div>
      )
    }
  ];

  return (
    <div className={entityKey === 'car-models' || entityKey === 'trademarks' ? 'hcc-master-catalog-presentation' : undefined} style={{ display: 'grid', gap: '14px' }}>
      <div className="hcc-section-header">
        <div>
          <h2 className="hcc-section-title">Danh mục Master: {def.label}</h2>
          <p className="hcc-section-sub">
            Quản trị dữ liệu gốc chuẩn 1:1 theo 2025.1.HCC — hỗ trợ Thêm/Sửa/Xóa trực tiếp DB, tìm kiếm, phân trang 15/25/50 &amp; xuất Excel/PDF
          </p>
        </div>
      </div>

      <VinaDataGrid
        rows={rows}
        rowKey={(r, i) => r.id || r[def.idField] || i}
        columns={gridColumns}
        toolbarExtra={
          <button type="button" className="vc-btn vc-btn-primary" onClick={openCreate}>
            + Thêm mới
          </button>
        }
      />

      {modalMode ? (
        <HccModal
          title={modalMode === 'create' ? `Thêm mới · ${def.shortLabel}` : `Cập nhật · ${def.shortLabel}`}
          onClose={() => setModalMode(null)}
        >
          <form onSubmit={saveForm} style={{ display: 'grid', gap: '12px' }}>
            <div className="hcc-form-grid">
              {def.fields.map((f) => {
                const disabled = modalMode === 'edit' && f.createOnly;
                if (f.type === 'checkbox') {
                  return (
                    <label key={f.name} style={{ display: 'flex', alignItems: 'center', gap: '8px', fontSize: '13.5px', fontWeight: 600 }}>
                      <input
                        type="checkbox"
                        checked={Boolean(formState[f.name])}
                        onChange={(e) => setFormState({ ...formState, [f.name]: e.target.checked })}
                      />
                      <span>{f.label}</span>
                    </label>
                  );
                }
                if (f.type === 'select') {
                  return (
                    <div key={f.name} className="hcc-field">
                      <label>{f.label}</label>
                      <select
                        value={formState[f.name] ?? ''}
                        disabled={disabled}
                        onChange={(e) => setFormState({ ...formState, [f.name]: e.target.value })}
                      >
                        {(f.options || []).length === 0 ? (
                          <option value="">— Không có lựa chọn —</option>
                        ) : (
                          (f.options || []).map((op) => (
                            <option key={op} value={op}>{op}</option>
                          ))
                        )}
                      </select>
                    </div>
                  );
                }
                return (
                  <div key={f.name} className="hcc-field">
                    <label>{f.label}{f.required ? ' *' : ''}</label>
                    <input
                      type={f.type === 'number' ? 'number' : 'text'}
                      value={formState[f.name] ?? ''}
                      disabled={disabled}
                      required={f.required}
                      onChange={(e) => setFormState({ ...formState, [f.name]: e.target.value })}
                    />
                  </div>
                );
              })}
            </div>
            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '8px' }}>
              <button type="button" className="vc-btn" onClick={() => setModalMode(null)}>Đóng</button>
              <button type="submit" className="vc-btn vc-btn-primary" disabled={busy}>
                {busy ? 'Đang lưu...' : 'Lưu thay đổi'}
              </button>
            </div>
          </form>
        </HccModal>
      ) : null}
    </div>
  );
}
