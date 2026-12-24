import React, { useState } from 'react';
import { VinaConsentCheckbox, validateVinaConsentState } from '../vinacore-ui';
import { apiFetch, saveAuth } from '../api';
import HccModal from './HccModal';

// Tài khoản mẫu chỉ mở trên máy phát triển, máy chủ thật từ chối mật khẩu này.
const IS_LOCAL = ['localhost', '127.0.0.1'].includes(window.location.hostname);

const DEMO_ACCOUNTS = [
  { label: 'Admin HCC', email: 'admin@vinahcc.vn', role: 'Admin' },
  { label: 'Tổng đài 72h', email: 'care72h@vinahcc.vn', role: 'CareAgent' },
  { label: 'CVDV Xưởng', email: 'cvdv@vinahcc.vn', role: 'ServiceAdvisor' },
  { label: 'GĐ Đại lý', email: 'dealer@vinahcc.vn', role: 'DealerManager' },
  { label: 'Zalo Marketing', email: 'zalo@vinahcc.vn', role: 'ZaloMarketer' }
];

export default function AuthModal({
  onClose,
  onSuccess,
  onNotify,
  onStartSsoLogin,
  ssoRegisterUrl = 'https://minisso-pw2f.onrender.com/register'
}) {
  const [mode, setMode] = useState('login');
  const [email, setEmail] = useState(IS_LOCAL ? 'care72h@vinahcc.vn' : '');
  const [password, setPassword] = useState(IS_LOCAL ? 'Hcc@2026' : '');
  const [showPw, setShowPw] = useState(false);
  const [fullName, setFullName] = useState('');
  const [phone, setPhone] = useState('');
  const [role, setRole] = useState('CareAgent');
  const [dealerCode, setDealerCode] = useState('VINACORE_HN');
  const [consentTier1, setConsentTier1] = useState(false);
  const [consentTier2, setConsentTier2] = useState(false);
  const [showConsentErr, setShowConsentErr] = useState(false);
  const [err, setErr] = useState('');
  const [busy, setBusy] = useState(false);

  const loginWithCredentials = async (targetEmail, targetPassword) => {
    setBusy(true);
    setErr('');
    try {
      const data = await apiFetch('/api/auth/login', {
        method: 'POST',
        body: JSON.stringify({ email: targetEmail, password: targetPassword })
      });
      saveAuth(data.token, data.user);
      onNotify?.(`Đã đăng nhập: ${data.user.fullName} (${data.user.role})`);
      await onSuccess?.(data.user);
      onClose();
    } catch (e) {
      setErr(e.message);
    } finally {
      setBusy(false);
    }
  };

  const handleSubmit = async (e) => {
    e.preventDefault();
    setErr('');

    if (mode === 'login') {
      await loginWithCredentials(email, password);
      return;
    }

    const check = validateVinaConsentState(consentTier1);
    if (!check.valid) {
      setShowConsentErr(true);
      setErr(check.message);
      return;
    }

    setBusy(true);
    try {
      const data = await apiFetch('/api/auth/register', {
        method: 'POST',
        body: JSON.stringify({
          email,
          password,
          fullName,
          phone,
          role,
          dealerCode,
          consentProfileAndLogin: consentTier1,
          consentPreferencesAndAiHistory: consentTier2
        })
      });
      saveAuth(data.token, data.user);
      onNotify?.(`Đăng ký & xác nhận NĐ 13/2023 thành công: ${data.user.fullName}`);
      await onSuccess?.(data.user);
      onClose();
    } catch (ex) {
      setErr(ex.message);
    } finally {
      setBusy(false);
    }
  };

  return (
    <HccModal
      title={mode === 'login' ? 'Đăng nhập MiniHCC' : 'Đăng ký Tài khoản mới (NĐ 13/2023)'}
      subtitle={
        mode === 'login'
          ? 'Đăng nhập một lần qua MiniSSO Tập trung cho hệ sinh thái VinaCore'
          : 'Tạo tài khoản mới kèm lưu trữ đồng thuận 2 mức chuẩn Nghị định 13/2023/NĐ-CP'
      }
      onClose={onClose}
      ariaLabel="Đăng nhập hoặc Đăng ký MiniHCC"
    >
      <div className="hcc-tab-strip">
        <button
          type="button"
          className={`hcc-tab-btn ${mode === 'login' ? 'active' : ''}`}
          onClick={() => {
            setMode('login');
            setErr('');
          }}
        >
          Đăng nhập
        </button>
        <button
          type="button"
          className={`hcc-tab-btn ${mode === 'register' ? 'active' : ''}`}
          onClick={() => {
            setMode('register');
            setErr('');
          }}
        >
          Đăng ký mới (NĐ 13/2023)
        </button>
      </div>

      {mode === 'login' ? (
        <div className="hcc-sso-panel">
          <div style={{ fontWeight: 700, fontSize: '14px', color: '#0c1f3f', marginBottom: '6px' }}>
            Định danh Tập trung MiniSSO (VinaCore Fleet)
          </div>
          <p style={{ margin: '0 0 12px', fontSize: '13px', color: '#475569', lineHeight: 1.5 }}>
            Sử dụng tài khoản MiniSSO dùng chung toàn hệ sinh thái để tự động đồng bộ Tổ chức (Tenant) &amp; Phân quyền.
          </p>
          <div style={{ display: 'flex', flexWrap: 'wrap', gap: '8px', alignItems: 'center' }}>
            <button
              type="button"
              className="vc-btn vc-btn-primary"
              onClick={() => onStartSsoLogin?.()}
            >
              Đăng nhập tập trung qua MiniSSO →
            </button>
            <a
              href={ssoRegisterUrl}
              className="vc-btn"
              style={{ textDecoration: 'none' }}
            >
              Đăng ký tài khoản mới
            </a>
          </div>
        </div>
      ) : (
        <div className="hcc-sso-panel" style={{ marginBottom: '12px' }}>
          <div style={{ fontSize: '13px', color: '#334155', lineHeight: 1.5 }}>
            Khuyến nghị tạo tài khoản dùng chung trên{' '}
            <a href={ssoRegisterUrl} style={{ color: '#0057b8', fontWeight: 700 }}>
              Cổng Đăng ký MiniSSO Tập trung
            </a>
            , hoặc đăng ký tài khoản nghiệp vụ nội bộ MiniHCC ngay bên dưới:
          </div>
        </div>
      )}

      {mode === 'login' && IS_LOCAL ? (
        <div style={{ margin: '12px 0' }}>
          <div style={{ fontSize: '12px', fontWeight: 700, color: '#475569', marginBottom: '6px' }}>
            Hoặc chuyển nhanh tài khoản nghiệp vụ nội bộ (Demo · MK: Hcc@2026):
          </div>
          <div style={{ display: 'flex', flexWrap: 'wrap', gap: '6px' }}>
            {DEMO_ACCOUNTS.map((acc) => (
              <button
                key={acc.email}
                type="button"
                className="vc-btn"
                disabled={busy}
                onClick={() => loginWithCredentials(acc.email, 'Hcc@2026')}
              >
                {acc.label}
              </button>
            ))}
          </div>
        </div>
      ) : null}

      {err ? (
        <div role="alert" style={{ padding: '10px 12px', borderRadius: '8px', background: '#fef2f2', border: '1px solid #fecaca', color: '#b91c1c', fontSize: '13px', fontWeight: 600, marginBottom: '12px' }}>
          {err}
        </div>
      ) : null}

      <form onSubmit={handleSubmit} style={{ display: 'grid', gap: '12px' }}>
        <div className="hcc-form-grid">
          <div className="hcc-field">
            <label>Email công việc *</label>
            <input type="email" value={email} onChange={(e) => setEmail(e.target.value)} required />
          </div>
          <div className="hcc-field">
            <label>Mật khẩu *</label>
            <div style={{ position: 'relative' }}>
              <input
                type={showPw ? 'text' : 'password'}
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                required
                style={{ width: '100%', paddingRight: 38, boxSizing: 'border-box' }}
              />
              <button
                type="button"
                onClick={() => setShowPw((v) => !v)}
                aria-label={showPw ? 'Ẩn mật khẩu' : 'Hiện mật khẩu'}
                style={{ position: 'absolute', right: 6, top: '50%', transform: 'translateY(-50%)', background: 'none', border: 0, cursor: 'pointer', fontSize: 12 }}
              >
                {showPw ? 'Ẩn' : 'Hiện'}
              </button>
            </div>
          </div>
        </div>

        {mode === 'register' ? (
          <>
            <div className="hcc-form-grid">
              <div className="hcc-field">
                <label>Họ và tên *</label>
                <input value={fullName} onChange={(e) => setFullName(e.target.value)} placeholder="VD: Nguyễn Văn An" required />
              </div>
              <div className="hcc-field">
                <label>Số điện thoại</label>
                <input value={phone} onChange={(e) => setPhone(e.target.value)} placeholder="0903xxxxxx" />
              </div>
              <div className="hcc-field">
                <label>Vai trò nghiệp vụ</label>
                <select value={role} onChange={(e) => setRole(e.target.value)}>
                  <option value="CareAgent">Tổng đài CSKH 72h (CareAgent)</option>
                  <option value="ServiceAdvisor">Cố vấn Dịch vụ (ServiceAdvisor)</option>
                  <option value="DealerManager">Quản lý Đại lý (DealerManager)</option>
                  <option value="ZaloMarketer">Chiến dịch Zalo ZNS (ZaloMarketer)</option>
                </select>
              </div>
              <div className="hcc-field">
                <label>Mã Đại lý</label>
                <input value={dealerCode} onChange={(e) => setDealerCode(e.target.value)} />
              </div>
            </div>

            <VinaConsentCheckbox
              consentProfileAndLogin={consentTier1}
              consentPreferencesAndAiHistory={consentTier2}
              onChangeTier1={(v) => {
                setConsentTier1(v);
                if (v) setShowConsentErr(false);
              }}
              onChangeTier2={setConsentTier2}
              showError={showConsentErr}
            />
          </>
        ) : null}

        <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '8px', marginTop: '4px' }}>
          <button type="button" className="vc-btn" onClick={onClose}>Hủy</button>
          <button
            type="submit"
            className="vc-btn vc-btn-primary"
            disabled={busy || (mode === 'register' && !consentTier1)}
          >
            {busy ? 'Đang xử lý...' : mode === 'login' ? 'Đăng nhập nội bộ' : 'Đăng ký tài khoản'}
          </button>
        </div>
      </form>
    </HccModal>
  );
}
