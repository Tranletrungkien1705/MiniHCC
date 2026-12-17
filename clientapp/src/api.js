const TOKEN_KEY = 'minihcc_token';
const USER_KEY = 'minihcc_user';

let onUnauthorizedHandler = null;
export function setUnauthorizedHandler(fn) {
  onUnauthorizedHandler = fn;
}

export function getSavedAuth() {
  try {
    const token = localStorage.getItem(TOKEN_KEY) || '';
    const user = JSON.parse(localStorage.getItem(USER_KEY) || 'null');
    return { token, user };
  } catch {
    return { token: '', user: null };
  }
}

export function saveAuth(token, user) {
  if (token) localStorage.setItem(TOKEN_KEY, token);
  else localStorage.removeItem(TOKEN_KEY);

  if (user) localStorage.setItem(USER_KEY, JSON.stringify(user));
  else localStorage.removeItem(USER_KEY);
}

export async function apiFetch(path, options = {}) {
  const { token } = getSavedAuth();
  const headers = { ...(options.headers || {}) };
  if (!(options.body instanceof FormData) && options.body !== undefined && !headers['Content-Type']) {
    headers['Content-Type'] = 'application/json';
  }
  if (token && !headers.Authorization) {
    headers.Authorization = `Bearer ${token}`;
  }

  const res = await fetch(path, {
    ...options,
    headers,
    credentials: 'same-origin'
  });

  if (res.status === 401 && onUnauthorizedHandler) {
    onUnauthorizedHandler();
  }

  if (!res.ok) {
    let message = `Lỗi HTTP ${res.status}`;
    try {
      const err = await res.json();
      message = err.message || err.error || message;
    } catch (e) {
      console.warn('Không phân tích được JSON lỗi từ phản hồi API:', e);
    }
    throw new Error(message);
  }

  if (res.status === 204) return null;
  const ct = res.headers.get('content-type') || '';
  if (ct.includes('application/json')) {
    return res.json();
  }
  return res.text();
}

export async function downloadFile(url, fallbackName, options = {}) {
  const { token } = getSavedAuth();
  const headers = { ...(options.headers || {}) };
  if (options.body !== undefined && !headers['Content-Type']) {
    headers['Content-Type'] = 'application/json';
  }
  if (token && !headers.Authorization) {
    headers.Authorization = `Bearer ${token}`;
  }

  const res = await fetch(url, {
    method: options.method || 'GET',
    headers,
    credentials: 'same-origin',
    body: options.body !== undefined ? JSON.stringify(options.body) : undefined
  });

  if (res.status === 401 && onUnauthorizedHandler) {
    onUnauthorizedHandler();
  }

  if (!res.ok) {
    let message = `Không thể xuất file (${res.status}).`;
    try {
      const err = await res.json();
      if (err?.message || err?.error) message = err.message || err.error;
    } catch (e) {
      console.warn('Không phân tích được JSON lỗi khi tải tệp:', e);
    }
    throw new Error(message);
  }

  const blob = await res.blob();
  const objectUrl = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = objectUrl;
  const disp = res.headers.get('content-disposition') || '';
  const match = /filename\*?=(?:UTF-8''|")?([^";\n]+)"?/i.exec(disp);
  a.download = match ? decodeURIComponent(match[1].replace(/"/g, '')) : fallbackName;
  document.body.appendChild(a);
  a.click();
  a.remove();
  window.setTimeout(() => URL.revokeObjectURL(objectUrl), 2000);
}

export function exportCurrentTable(kind, title, columns, rows) {
  const isXlsx = kind === 'xlsx';
  const url = isXlsx ? '/api/export/table.xlsx' : '/api/export/table.pdf';
  const slug = String(title || 'du-lieu-minihcc')
    .toLowerCase()
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/đ/g, 'd')
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/(^-|-$)/g, '');
  const filename = `${slug || 'du-lieu-minihcc'}.${kind}`;
  return downloadFile(url, filename, {
    method: 'POST',
    body: { title, columns, rows }
  });
}
