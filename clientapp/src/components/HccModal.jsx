import React, { useEffect, useRef } from 'react';

export default function HccModal({
  title,
  subtitle = null,
  onClose,
  children,
  footer = null,
  small = false,
  ariaLabel
}) {
  const downOnBackdrop = useRef(false);

  useEffect(() => {
    const onKey = (e) => {
      if (e.key === 'Escape') onClose?.();
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [onClose]);

  return (
    <div
      className="vc-modal-backdrop"
      role="dialog"
      aria-modal="true"
      aria-label={ariaLabel || title || 'Hộp thoại'}
      onMouseDown={(e) => {
        downOnBackdrop.current = e.target === e.currentTarget;
      }}
      onClick={(e) => {
        if (downOnBackdrop.current && e.target === e.currentTarget) {
          onClose?.();
        }
        downOnBackdrop.current = false;
      }}
    >
      <div className={`vc-modal ${small ? 'hcc-modal-sm' : ''}`}>
        {(title || onClose) ? (
          <div className="hcc-section-header hcc-modal-head">
            <div>
              {title ? <h3 className="hcc-section-title" style={{ fontSize: '17px' }}>{title}</h3> : null}
              {subtitle ? <p className="hcc-section-sub">{subtitle}</p> : null}
            </div>
            {onClose ? (
              <button type="button" className="vc-btn" onClick={onClose} aria-label="Đóng">
                ✕
              </button>
            ) : null}
          </div>
        ) : null}
        {children}
        {footer ? (
          <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '8px', marginTop: '14px', flexWrap: 'wrap' }}>
            {footer}
          </div>
        ) : null}
      </div>
    </div>
  );
}
