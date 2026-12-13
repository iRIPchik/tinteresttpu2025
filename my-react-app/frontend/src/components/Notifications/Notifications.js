import React, { useEffect, useRef, useState } from 'react';
import { NOTIFICATION_API_BASE } from '../../config';
import './Notifications.css';

const normalizeNotification = (raw) => ({
  id: raw?.id || raw?.Id,
  type: (raw?.type || raw?.Type || '').trim(),
  payloadJson: raw?.payloadJson ?? raw?.PayloadJson,
  createdAt: raw?.createdAt || raw?.CreatedAt
});

const isLikeNotification = (type) => type === 'like_changed';
const isMutualNotification = (type) => type === 'mutual_like';

export default function Notifications() {
  const [notifications, setNotifications] = useState([]);
  const [open, setOpen] = useState(false);
  const polling = useRef(null);
  const wasOpen = useRef(false);

  useEffect(() => {
    const loadNotifications = async () => {
      const token = localStorage.getItem('token');
      if (!token) {
        setNotifications([]);
        return;
      }

      try {
        const res = await fetch(`${NOTIFICATION_API_BASE}/api/notifications`, {
          headers: {
            'Authorization': `Bearer ${token}`
          }
        });
        if (!res.ok) {
          if (res.status === 401) setNotifications([]);
          return;
        }
        const data = await res.json();
        const parsed = Array.isArray(data)
          ? data
              .map(normalizeNotification)
              .filter((item) => isLikeNotification(item.type) || isMutualNotification(item.type))
          : [];
        setNotifications(parsed);
      } catch (e) {
        console.warn('notifications fetch', e);
      }
    };

    loadNotifications();
    polling.current = window.setInterval(loadNotifications, 8000);
    return () => {
      if (polling.current) window.clearInterval(polling.current);
    };
  }, []);

  useEffect(() => {
    if (open) {
      wasOpen.current = true;
      return;
    }
    if (!wasOpen.current) return;
    wasOpen.current = false;

    const idsToRead = notifications
      .filter((item) => isLikeNotification(item.type) || isMutualNotification(item.type))
      .map((item) => item.id)
      .filter(Boolean);
    if (idsToRead.length === 0) return;

    const markRead = async () => {
      const token = localStorage.getItem('token');
      if (!token || idsToRead.length === 0) return;

      const uniqueIds = Array.from(new Set(idsToRead));
      await Promise.all(uniqueIds.map((id) => (
        fetch(`${NOTIFICATION_API_BASE}/api/notifications/${id}/read`, {
          method: 'POST',
          headers: {
            'Authorization': `Bearer ${token}`
          }
        }).catch(() => null)
      )));

      setNotifications((prev) => prev.filter((item) => !uniqueIds.includes(item.id)));
    };

    markRead();
  }, [open, notifications]);

  const hasLikes = notifications.some((item) => isLikeNotification(item.type));
  const hasMutual = notifications.some((item) => isMutualNotification(item.type));
  const hasAny = hasLikes || hasMutual;

  const items = [];
  if (hasLikes) {
    items.push({ key: 'like', label: 'Появился лайк' });
  }
  if (hasMutual) {
    items.push({ key: 'mutual', label: 'Взаимная симпатия' });
  }

  return (
    <div className="notifications">
      <button className="notifications__trigger" onClick={() => setOpen((o) => !o)} aria-label="notifications">
        <svg width="22" height="22" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg">
          <path d="M12 22c1.1 0 2-.9 2-2h-4a2 2 0 0 0 2 2z" fill="currentColor"/>
          <path d="M18 16v-5a6 6 0 1 0-12 0v5l-1.7 1.7A1 1 0 0 0 5 20h14a1 1 0 0 0 .7-1.7L18 16z" stroke="currentColor" strokeWidth="1.2" fill="none"/>
        </svg>
        {hasAny && <span className="notifications__badge" aria-hidden="true" />}
      </button>

      {open && (
        <div className="notifications__panel">
          <div className="notifications__title">Уведомления</div>
          {items.length === 0 && (
            <div className="notifications__empty">Нет новых уведомлений</div>
          )}
          {items.map((item) => (
            <div className="notifications__item" key={item.key}>
              <span className="notifications__item-dot" aria-hidden="true" />
              <span className="notifications__item-label">{item.label}</span>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
