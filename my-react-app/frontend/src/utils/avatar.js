const API_BASE = process.env.REACT_APP_API_BASE || 'http://127.0.0.1:7031';
const FRONT_DEFAULT_AVATAR = '/avatars/default-avatar.jpg';
const LOCAL_PUBLIC_AVATARS = new Set([
  '/avatars/anfisa.jpg',
  '/avatars/milana.jpg',
  '/avatars/antonio.jpg',
  '/avatars/kostik.jpg'
]);

export const resolveAvatarUrl = (url) => {
  if (!url || typeof url !== 'string') return FRONT_DEFAULT_AVATAR;
  const trimmed = url.trim();
  if (!trimmed) return FRONT_DEFAULT_AVATAR;

  if (/^https?:\/\//i.test(trimmed)) return trimmed;

  if (trimmed.startsWith('/')) {
    if (trimmed.startsWith('/avatars/') && LOCAL_PUBLIC_AVATARS.has(trimmed)) {
      return trimmed;
    }
    return `${API_BASE}${trimmed}`;
  }

  return `${API_BASE}/${trimmed}`;
};

export const withAvatarFallback = (fallback = FRONT_DEFAULT_AVATAR) => (e) => {
  const target = e?.currentTarget;
  if (!target) return;
  target.onerror = null;
  target.src = fallback;
};

export { FRONT_DEFAULT_AVATAR };
