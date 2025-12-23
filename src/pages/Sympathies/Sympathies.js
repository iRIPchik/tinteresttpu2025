import React, { useEffect, useMemo, useState } from "react";
import Header from '../../components/Header';
import Footer from '../../components/Footer';
import './Sympathies.css';
import 'bootstrap-icons/font/bootstrap-icons.css';
import Header_Sympathies from "../../components/Header_Sympathies";

const API_BASE = 'http://127.0.0.1:7031';

const resolveAvatar = (url) => {
  if (!url) return '/avatars/default-avatar.jpg';
  if (/^https?:\/\//i.test(url)) return url;
  // keep public demo avatars in /avatars/ served by frontend
  if (url.startsWith('/avatars/')) return url;
  // root-relative paths (likely from backend) should be requested from API server
  if (url.startsWith('/')) return `${API_BASE}${url}`;
  return `${API_BASE}/${url}`;
};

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
  const [items, setItems] = useState([]);
  const [searchInput, setSearchInput] = useState('');
  const [searchQuery, setSearchQuery] = useState('');
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  const load = async () => {
    const token = localStorage.getItem('token');
    if (!token) {
      window.location.href = '/log_in';
      return;
    }

    try {
      const [likesMeResp, likedByMeResp] = await Promise.all([
        fetch(`${API_BASE}/api/Likes/likes-me`, {
          headers: { 'Authorization': `Bearer ${token}` }
        }),
        fetch(`${API_BASE}/api/Likes/liked-by-me`, {
          headers: { 'Authorization': `Bearer ${token}` }
        })
      ]);

      if (likesMeResp.status === 401 || likedByMeResp.status === 401) {
        localStorage.removeItem('token');
        window.location.href = '/log_in';
        return;
      }

      if (!likesMeResp.ok) throw new Error('fetch failed');

      const likesMeData = await likesMeResp.json();
      const likedByMeData = likedByMeResp.ok ? await likedByMeResp.json() : [];

      const likesMeItems = Array.isArray(likesMeData)
        ? likesMeData
        : (Array.isArray(likesMeData.items) ? likesMeData.items : []);
      const likedByMeItems = Array.isArray(likedByMeData) ? likedByMeData : [];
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
      const resp = await fetch(`${API_BASE}/api/Likes/${userId}`, {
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
      }
    } catch (e) {
      // ignore toggle errors
    }
  };

  const visibleItems = useMemo(() => {
    const query = searchQuery.trim().toLowerCase();
    if (!query) return items;
    return items.filter((user) => buildSearchText(user).includes(query));
  }, [items, searchQuery]);

  return (
    <div className="sympage-root">
      <Header_Sympathies />
      <main className="sympage-container">
        <div className="sympage-inner">
          <button className="sym-back" onClick={() => window.history.back()}>Назад</button>

          <div className="sym-search">
            <div className="sym-search-input">
              <svg className="search-icon" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg"><path d="M21 21l-4.35-4.35" stroke="#C9BEB6" strokeWidth="1.5" strokeLinecap="round" strokeLinejoin="round"/><circle cx="11" cy="11" r="6" stroke="#C9BEB6" strokeWidth="1.5"/></svg>
              <input
                value={searchInput}
                onChange={(e) => setSearchInput(e.target.value)}
                onKeyDown={handleKeyDown}
                placeholder="Введите имя или ник пользователя"
              />
            </div>
            <div className="sym-search-actions">
              <button className="filter-btn" aria-label="filter">
                <svg width="16" height="16" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg"><path d="M4 6h16M7 12h10M10 18h4" stroke="#FF6B35" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round"/></svg>
              </button>
              <button className="search-btn" onClick={handleSearch}>Поиск</button>
            </div>
          </div>

          {loading && (
            <div className="sym-list">Загрузка...</div>
          )}

          {!loading && error && (
            <div className="sym-list">{error}</div>
          )}

          {!loading && !error && items.length === 0 && (
            <div className="sym-list">Пока нет новых лайков</div>
          )}

          {!loading && !error && items.length > 0 && visibleItems.length === 0 && (
            <div className="sym-list">Ничего не найдено</div>
          )}

          {!loading && !error && visibleItems.length > 0 && (
            <div className="sym-list">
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
                  <div key={user.id} className="sym-card">
                    <div className="sym-avatar-wrap">
                      <img src={resolveAvatar(user.avatarUrl)} alt={name} className="sym-avatar" />
                    </div>
                    <div className="sym-content">
                      <div className="sym-name">{name}</div>
                      {username && <div className="sym-username">{username}</div>}
                      {details && <div className="sym-details">{details}</div>}
                      {dateLabel && (
                        <div className="sym-mutual">
                          <span className="sym-mutual-label">{dateTitle}</span>
                          <span className="sym-date">{dateLabel}</span>
                        </div>
                      )}
                    </div>
                    <div className="sym-actions">
                      <button className="sym-write">Написать</button>
                      <button className="sym-heart" aria-label="like" onClick={() => toggleLike(user.id)}>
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
