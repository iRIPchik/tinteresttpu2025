import React, { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import Header from '../../components/Header';
import Footer from '../../components/Footer';
import 'bootstrap-icons/font/bootstrap-icons.css';
import Header_Search from '../../components/Header_Search';

const API_BASE = 'http://127.0.0.1:7031';
const DEFAULT_COUNT = 40;

const resolveAvatar = (url) => {
  if (!url) return '/avatars/default-avatar.jpg';
  if (/^https?:\/\//i.test(url)) return url;
  if (url.startsWith('/')) return url;
  return `${API_BASE}${url}`;
};

function Search() {
  const [items, setItems] = useState([]);
  const [searchInput, setSearchInput] = useState('');
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  const load = async (query) => {
    const token = localStorage.getItem('token');
    if (!token) {
      window.location.href = '/log_in';
      return;
    }

    const q = query ? query.trim() : '';
    const params = new URLSearchParams({ count: String(DEFAULT_COUNT) });
    if (q) params.set('q', q);

    try {
      setLoading(true);
      setError('');
      const resp = await fetch(`${API_BASE}/api/Matching/feed?${params.toString()}`, {
        headers: { 'Authorization': `Bearer ${token}` }
      });

      if (resp.status === 401) {
        localStorage.removeItem('token');
        window.location.href = '/log_in';
        return;
      }

      if (!resp.ok) throw new Error('fetch failed');
      const data = await resp.json();
      const nextItems = Array.isArray(data.items) ? data.items : [];
      setItems(nextItems.map((item) => ({
        ...item,
        likedByMe: Boolean(item.likedByMe)
      })));
    } catch (e) {
      setError('Не удалось загрузить результаты поиска');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    load('');
  }, []);

  const handleSearch = () => load(searchInput);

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

  return (
    <div className="min-h-screen flex flex-col bg-[#FFF5F0]">
      <Header_Search />

      <main className="flex-grow flex flex-col items-center w-full px-4 pt-8">
        <div className="w-full max-w-[1200px] mb-4">
          <Link to="/" className="text-[#1A1A1A] text-[16px] font-tt-norms font-medium hover:opacity-70 flex items-center gap-2">
            <span>&larr;</span> Назад
          </Link>
        </div>

        <div className="w-full max-w-[1200px] mb-12">
          <div className="bg-white rounded-[12px] h-[60px] flex items-center px-4 shadow-sm border border-[#E5E5E5]">
            <i className="bi bi-search text-[#808080] text-[20px] mr-4"></i>
            <input
              type="text"
              value={searchInput}
              onChange={(e) => setSearchInput(e.target.value)}
              onKeyDown={handleKeyDown}
              placeholder="Введите имя или ник пользователя"
              className="flex-grow h-full outline-none text-[#1A1A1A] text-[16px] font-tt-norms placeholder-[#808080]"
            />
            <button className="mr-4 text-[#FF6B35] hover:text-[#e55a2b]">
              <svg xmlns="http://www.w3.org/2000/svg" width="24" height="24" fill="currentColor" className="bi bi-sliders" viewBox="0 0 16 16">
                <path fillRule="evenodd" d="M11.5 2a1.5 1.5 0 1 0 0 3 1.5 1.5 0 0 0 0-3M9.05 3a2.5 2.5 0 0 1 4.9 0H16v1h-2.05a2.5 2.5 0 0 1-4.9 0H0V3zM4.5 7a1.5 1.5 0 1 0 0 3 1.5 1.5 0 0 0 0-3M2.05 8a2.5 2.5 0 0 1 4.9 0H16v1H6.95a2.5 2.5 0 0 1-4.9 0H0V8zm9.45 4a1.5 1.5 0 1 0 0 3 1.5 1.5 0 0 0 0-3m-2.45 1a2.5 2.5 0 0 1 4.9 0H16v1h-2.05a2.5 2.5 0 0 1-4.9 0H0v-1z"/>
              </svg>
            </button>
            <button className="bg-[#FF6B35] text-white px-8 py-2 rounded-[8px] font-tt-norms font-medium hover:bg-[#e55a2b] transition-colors" onClick={handleSearch}>
              Поиск
            </button>
          </div>
        </div>

        {loading && (
          <div className="w-full max-w-[1200px] text-[#808080] mb-6">Загрузка...</div>
        )}

        {!loading && error && (
          <div className="w-full max-w-[1200px] text-[#808080] mb-6">{error}</div>
        )}

        {!loading && !error && items.length === 0 && (
          <div className="w-full max-w-[1200px] text-[#808080] mb-6">Ничего не найдено</div>
        )}

        {!loading && !error && items.length > 0 && (
          <div className="w-full max-w-[1400px] grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 xl:grid-cols-5 gap-6 mb-20">
            {items.map(user => {
              const name = [user.firstName, user.lastName].filter(Boolean).join(' ') || user.nickname || 'Без имени';
              const details = [user.city, typeof user.age === 'number' ? `${user.age} лет` : null, user.jobTitle]
                .filter(Boolean)
                .join(', ');
              const tags = Array.isArray(user.tags) ? user.tags : [];

              return (
                <div key={user.id} className="bg-[#F5F5F5] rounded-[20px] overflow-hidden shadow-md flex flex-col h-full">
                  <div className="w-full h-[180px] overflow-hidden relative bg-[#F5F5F5]">
                    <img
                      src={resolveAvatar(user.avatarUrl)}
                      alt={name}
                      className="w-full h-full object-cover"
                      style={{ borderBottomLeftRadius: '50%', borderBottomRightRadius: '50%' }}
                    />
                  </div>

                  <div className="pt-4 pb-6 px-4 flex flex-col items-center text-center flex-grow bg-[#F5F5F5]">
                    <h3 className="text-[#1A1A1A] text-[18px] font-tt-norms font-bold mb-1 leading-tight">
                      {name}
                    </h3>
                    {details && (
                      <p className="text-[#808080] text-[12px] font-tt-norms mb-3">{details}</p>
                    )}

                    {tags.length > 0 && (
                      <div className="flex flex-wrap justify-center gap-1 mb-4">
                        {tags.map((tag, index) => (
                          <span key={index} className="px-2 py-1 bg-white border border-[#FF6B35] text-[#FF6B35] text-[9px] rounded-[20px] font-tt-norms">
                            {tag}
                          </span>
                        ))}
                      </div>
                    )}

                    {user.bio && (
                      <p className="text-[#1A1A1A] text-[11px] font-tt-norms mb-4 line-clamp-4">
                        {user.bio}
                      </p>
                    )}

                    <div className="mt-auto flex items-center gap-3 w-full justify-center">
                      <button className="bg-[#FF6B35] text-white px-6 py-2 rounded-[8px] text-[14px] font-tt-norms font-medium hover:bg-[#e55a2b] transition-colors flex-grow max-w-[120px]">
                        Написать
                      </button>
                      <div className="flex gap-2 text-[#FF6B35]">
                        <button className="hover:opacity-70">
                          <i className="bi bi-person-plus text-[24px]"></i>
                        </button>
                        <button className="hover:opacity-70" onClick={() => toggleLike(user.id)}>
                          <i className={user.likedByMe ? 'bi bi-heart-fill text-[20px]' : 'bi bi-heart text-[20px]'}></i>
                        </button>
                      </div>
                    </div>
                  </div>
                </div>
              );
            })}
          </div>
        )}
      </main>

      <Footer />
    </div>
  );
}

export default Search;
