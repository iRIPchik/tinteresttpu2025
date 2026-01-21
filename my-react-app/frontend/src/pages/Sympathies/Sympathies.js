import React, { useEffect, useMemo, useState } from "react";
import { useNavigate } from "react-router-dom";
import Header from '../../components/Header';
import Footer from '../../components/Footer';
import 'bootstrap-icons/font/bootstrap-icons.css';
import Header_Sympathies from "../../components/Header_Sympathies";
import { resolveAvatarUrl, withAvatarFallback } from '../../utils/avatar';

const API_BASE = 'http://127.0.0.1:7031';
const NOTIFICATION_API_BASE = process.env.REACT_APP_NOTIFICATION_API_BASE || 'http://127.0.0.1:7033';
const PAGE_SIZE = 50;
const MAX_PAGES = 20;

const formatDate = (value) => {
  if (!value) return '';
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return '';
  return date.toLocaleDateString('ru-RU', {
    day: 'numeric',
    month: 'long',
    year: 'numeric'
  });
};

const buildSearchText = (user) => {
  return [user.firstName, user.lastName, user.nickname]
    .filter(Boolean)
    .join(' ')
    .toLowerCase();
};

export default function Sympathies() {
  const navigate = useNavigate();
  const [items, setItems] = useState([]);
  const [searchInput, setSearchInput] = useState('');
  const [searchQuery, setSearchQuery] = useState('');
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  const markLikeNotificationsRead = async (token) => {
    try {
      const response = await fetch(`${NOTIFICATION_API_BASE}/api/notifications`, {
        headers: { 'Authorization': `Bearer ${token}` }
      });
      if (!response.ok) return;

      const data = await response.json();
      const notifications = Array.isArray(data) ? data : [];
      const idsToRead = notifications
        .filter((item) => {
          const type = (item?.type || item?.Type || '').trim();
          return type === 'like_changed' || type === 'mutual_like';
        })
        .map((item) => item?.id || item?.Id)
        .filter(Boolean);

      if (idsToRead.length === 0) return;

      await Promise.all(idsToRead.map((id) => (
        fetch(`${NOTIFICATION_API_BASE}/api/notifications/${id}/read`, {
          method: 'POST',
          headers: { 'Authorization': `Bearer ${token}` }
        }).catch(() => null)
      )));
    } catch (e) {
      console.warn('Failed to mark notifications read', e);
    }
  };

  const load = async () => {
    const token = localStorage.getItem('token');
    if (!token) {
      window.location.href = '/log_in';
      return;
    }

    try {
      const fetchPaged = async (path) => {
        const headers = { 'Authorization': `Bearer ${token}` };
        const allItems = [];
        let cursor = null;

        for (let page = 0; page < MAX_PAGES; page += 1) {
          const params = new URLSearchParams({ count: String(PAGE_SIZE) });
          if (cursor) params.set('cursor', cursor);
          const resp = await fetch(`${API_BASE}${path}?${params.toString()}`, { headers });
          if (resp.status === 401) {
            localStorage.removeItem('token');
            window.location.href = '/log_in';
            throw new Error('unauthorized');
          }
          if (!resp.ok) throw new Error('fetch failed');

          const data = await resp.json();
          const pageItems = Array.isArray(data)
            ? data
            : (Array.isArray(data.items) ? data.items : []);

          allItems.push(...pageItems);

          cursor = data && data.nextCursor;
          if (!cursor || pageItems.length === 0) break;
        }

        return allItems;
      };

      const [likesMeItems, likedByMeItems] = await Promise.all([
        fetchPaged('/api/Likes/likes-me'),
        fetchPaged('/api/Likes/liked-by-me')
      ]);
      const likedByMeIds = new Set(likedByMeItems.map((user) => user.id));

      const nextItems = likesMeItems.map((user) => ({
        ...user,
        likedByMe: likedByMeIds.has(user.id)
      }));

      setItems(nextItems);
      setError('');
    } catch (e) {
      setError('Не удалось загрузить список симпатий');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    load();
    const token = localStorage.getItem('token');
    if (token) {
      markLikeNotificationsRead(token);
    }
  }, []);

  const handleSearch = () => setSearchQuery(searchInput.trim());

  const handleKeyDown = (e) => {
    if (e.key === 'Enter') {
      e.preventDefault();
      handleSearch();
    }
  };

  const toggleLike = async (userId) => {
    const token = localStorage.getItem('token');
    if (!token) {
      window.location.href = '/log_in';
      return;
    }

    try {
      const resp = await fetch(`${API_BASE}/api/Likes/like/${userId}`, {
        method: 'POST',
        headers: { 'Authorization': `Bearer ${token}` }
      });

      if (resp.status === 401) {
        localStorage.removeItem('token');
        window.location.href = '/log_in';
        return;
      }

      if (!resp.ok) return;
      const data = await resp.json();

      if (data && typeof data.liked === 'boolean') {
        setItems((prev) => prev.map((item) => (
          item.id === userId ? { ...item, likedByMe: data.liked } : item
        )));
        try {
          const stored = JSON.parse(localStorage.getItem('liked_candidates') || '[]');
          const next = new Set(Array.isArray(stored) ? stored : []);
          if (data.liked) next.add(userId);
          else next.delete(userId);
          localStorage.setItem('liked_candidates', JSON.stringify(Array.from(next)));
        } catch (e) {
          // ignore localStorage errors
        }
      }
    } catch (e) {
      // ignore toggle errors
    }
  };

  const handleWriteMessage = (userId) => {
    if (!userId) return;
    const token = localStorage.getItem('token');
    if (!token) {
      window.location.href = '/log_in';
      return;
    }

    navigate(`/chats?userId=${encodeURIComponent(userId)}`);
  };

  const visibleItems = useMemo(() => {
    const query = searchQuery.trim().toLowerCase();
    if (!query) return items;
    return items.filter((user) => buildSearchText(user).includes(query));
  }, [items, searchQuery]);

  return (
    <div className="bg-[#FFF8F3] min-h-screen flex flex-col font-['TT_Norms_Pro','system-ui','Segoe_UI','Arial']">
      <Header_Sympathies />
      <main className="flex-1 flex justify-center">
        <div className="w-full max-w-[980px] px-[22px] pt-[28px] pb-[80px] sm:px-[18px]">
          <button className="bg-transparent border-none text-[#6B6B6B] text-[14px] mb-[16px]" onClick={() => window.history.back()}>Назад</button>

          <div className="flex gap-[12px] items-center mb-[22px]">
            <div className="flex flex-1 items-center gap-[12px] bg-white rounded-[28px] px-[18px] py-[12px] border border-[#E7DED6]">
              <svg className="w-[20px] h-[20px] opacity-90" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg"><path d="M21 21l-4.35-4.35" stroke="#C9BEB6" strokeWidth="1.5" strokeLinecap="round" strokeLinejoin="round"/><circle cx="11" cy="11" r="6" stroke="#C9BEB6" strokeWidth="1.5"/></svg>
              <input
                value={searchInput}
                onChange={(e) => setSearchInput(e.target.value)}
                onKeyDown={handleKeyDown}
                placeholder="Введите имя или ник пользователя"
                className="border-none outline-none w-full text-[14px] text-[#6B6B6B] bg-transparent"
              />
            </div>
            <div className="flex gap-[10px] items-center">
              <button className="w-[40px] h-[40px] rounded-[10px] border-none bg-white flex items-center justify-center shadow-[0_0_0_1px_rgba(0,0,0,0.02)_inset]" aria-label="filter">
                <svg width="16" height="16" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg"><path d="M4 6h16M7 12h10M10 18h4" stroke="#FF6B35" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round"/></svg>
              </button>
              <button className="bg-[#FF6B35] text-white border-none px-[18px] py-[10px] rounded-[12px] font-semibold" onClick={handleSearch}>Поиск</button>
            </div>
          </div>

          {loading && (
            <div className="flex flex-col gap-[18px] mt-[12px]">Загрузка...</div>
          )}

          {!loading && error && (
            <div className="flex flex-col gap-[18px] mt-[12px]">{error}</div>
          )}

          {!loading && !error && items.length === 0 && (
            <div className="flex flex-col gap-[18px] mt-[12px]">Пока нет новых лайков</div>
          )}

          {!loading && !error && items.length > 0 && visibleItems.length === 0 && (
            <div className="flex flex-col gap-[18px] mt-[12px]">Ничего не найдено</div>
          )}

          {!loading && !error && visibleItems.length > 0 && (
            <div className="flex flex-col gap-[18px] mt-[12px]">
              {visibleItems.map((user) => {
                const name = [user.firstName, user.lastName].filter(Boolean).join(' ')
                  || user.nickname
                  || 'Без имени';
                const username = user.nickname ? `@${user.nickname}` : '';
                const ageLabel = typeof user.age === 'number' ? `${user.age} лет` : null;
                const details = [user.city, ageLabel, user.jobTitle]
                  .filter(Boolean)
                  .join(', ');
                const dateLabel = formatDate(user.likedAt);
                const dateTitle = user.likedByMe ? 'Взаимная симпатия:' : 'Поставили лайк:';

                return (
                  <div key={user.id} className="flex items-start gap-[18px] bg-white rounded-[14px] p-[18px] border border-[#E7DED6] relative">
                    <div className="w-[96px] h-[96px] flex-shrink-0">
                      <img src={resolveAvatarUrl(user.avatarUrl)} onError={withAvatarFallback()} alt={name} className="w-full h-full object-cover rounded-[12px]" />
                    </div>
                    <div className="flex-1">
                      <div className="text-[22px] font-bold text-[#1F1F1F] mb-[6px]">{name}</div>
                      {username && <div className="text-[13px] text-[#7D7D7D] mb-[6px]">{username}</div>}
                      {details && <div className="text-[13px] text-[#7D7D7D] mb-[8px]">{details}</div>}
                      {dateLabel && (
                        <div className="text-[14px] font-medium">
                          <span className="text-[#FF6B35] font-bold mr-[6px]">{dateTitle}</span>
                          <span className="text-[#2A2422] font-medium">{dateLabel}</span>
                        </div>
                      )}
                    </div>
                    <div className="absolute right-[16px] bottom-[12px] flex flex-row items-center gap-[10px]">
                      <button
                        className="bg-[#FF6B35] text-white border-none px-[16px] py-[10px] rounded-[10px] font-semibold min-w-[92px]"
                        onClick={() => handleWriteMessage(user.id)}
                      >
                        Написать
                      </button>
                      <button className="bg-transparent border-none text-[#FF6B35] text-[20px] flex items-center justify-center" aria-label="like" onClick={() => toggleLike(user.id)}>
                        <i className={user.likedByMe ? 'bi bi-heart-fill' : 'bi bi-heart'} />
                      </button>
                    </div>
                  </div>
                );
              })}
            </div>
          )}
        </div>
      </main>
      <Footer />
    </div>
  );
}
