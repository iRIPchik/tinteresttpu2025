import React, { useCallback, useEffect, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import Header_Sympathies from '../../components/Header_Sympathies';
import Footer from '../../components/Footer';
import 'bootstrap-icons/font/bootstrap-icons.css';
import { resolveAvatarThumbUrl, withAvatarFallback } from '../../utils/avatar';
import { API_BASE } from '../../config';

const PAGE_SIZE = 16;

function Sympathies() {
  const navigate = useNavigate();
  const [items, setItems] = useState([]);
  const [loading, setLoading] = useState(true);
  const [loadingMore, setLoadingMore] = useState(false);
  const [error, setError] = useState('');
  const [activeTab, setActiveTab] = useState('likes-me');
  const [nextCursor, setNextCursor] = useState(null);
  const [hasMore, setHasMore] = useState(false);
  const loadMoreRef = useRef(null);

  const mergeUniqueById = (current, incoming) => {
    const seen = new Set(current.map((x) => x.id));
    const merged = [...current];
    for (const item of incoming) {
      if (!seen.has(item.id)) {
        seen.add(item.id);
        merged.push(item);
      }
    }
    return merged;
  };

  const load = useCallback(async (tab, cursor = null, append = false) => {
    const token = localStorage.getItem('token');
    if (!token) {
      window.location.href = '/log_in';
      return;
    }

    let endpoint = '';
    const params = new URLSearchParams({ count: String(PAGE_SIZE) });
    if (cursor) params.set('cursor', cursor);

    switch (tab) {
      case 'likes-me':
        endpoint = '/api/Likes/likes-me';
        break;
      case 'liked-by-me':
        endpoint = '/api/Likes/liked-by-me';
        break;
      case 'mutual':
        endpoint = '/api/Likes/mutual-likes';
        break;
      default:
        endpoint = '/api/Likes/likes-me';
    }

    try {
      if (append) {
        setLoadingMore(true);
      } else {
        setLoading(true);
      }
      setError('');

      const resp = await fetch(`${API_BASE}${endpoint}?${params.toString()}`, {
        headers: { Authorization: `Bearer ${token}` }
      });

      if (resp.status === 401) {
        localStorage.removeItem('token');
        window.location.href = '/log_in';
        return;
      }

      if (!resp.ok) throw new Error('fetch failed');

      const data = await resp.json();
      const nextItems = Array.isArray(data) ? data : (data.items || []);
      const pageCursor = !Array.isArray(data) ? data.nextCursor : null;

      let mappedItems = nextItems.map((item) => ({
        ...item,
        likedByMe: tab === 'mutual' ? true : Boolean(item.isLikedByMe || item.likedByMe || item.isMutual)
      }));

      // In "likes-me", hide users already liked back by current user.
      if (tab === 'likes-me') {
        mappedItems = mappedItems.filter((item) => !item.likedByMe);
      }

      setItems((prev) => (append ? mergeUniqueById(prev, mappedItems) : mappedItems));
      setNextCursor(pageCursor || null);
      setHasMore(Boolean(pageCursor));
    } catch (e) {
      setError('Не удалось загрузить данные');
    } finally {
      if (append) {
        setLoadingMore(false);
      } else {
        setLoading(false);
      }
    }
  }, []);

  const loadMore = useCallback(() => {
    if (loading || loadingMore || !hasMore || !nextCursor) return;
    load(activeTab, nextCursor, true);
  }, [activeTab, hasMore, load, loading, loadingMore, nextCursor]);

  useEffect(() => {
    setItems([]);
    setNextCursor(null);
    setHasMore(false);
    load(activeTab, null, false);
  }, [activeTab, load]);

  useEffect(() => {
    const node = loadMoreRef.current;
    if (!node) return;

    const observer = new IntersectionObserver(
      (entries) => {
        if (entries[0]?.isIntersecting) {
          loadMore();
        }
      },
      { root: null, rootMargin: '200px 0px', threshold: 0 }
    );

    observer.observe(node);
    return () => observer.disconnect();
  }, [loadMore, items.length]);

  const toggleLike = async (userId) => {
    const token = localStorage.getItem('token');
    if (!token) {
      window.location.href = '/log_in';
      return;
    }

    try {
      const resp = await fetch(`${API_BASE}/api/Likes/like/${userId}`, {
        method: 'POST',
        headers: { Authorization: `Bearer ${token}` }
      });

      if (resp.status === 401) {
        localStorage.removeItem('token');
        window.location.href = '/log_in';
        return;
      }

      if (!resp.ok) return;
      const data = await resp.json();

      if (data && typeof data.liked === 'boolean') {
        if (activeTab === 'likes-me' && data.liked) {
          setItems((prev) => prev.filter((item) => item.id !== userId));
        } else {
          setItems((prev) => prev.map((item) => (
            item.id === userId ? { ...item, likedByMe: data.liked } : item
          )));
        }
      }
    } catch (e) {
      // ignore
    }
  };

  return (
    <div className="bg-[#FFFBF5] min-h-screen flex flex-col font-['TT_Norms_Pro']">
      <Header_Sympathies />

      <main className="flex-grow w-full flex flex-col items-center ">

        <div className="w-full px-4 md:px-0 md:max-w-[82%] mx-auto">
          <button onClick={() => navigate(-1)} className="text-[#645D59] text-[16px] flex items-center gap-2 hover:text-[#FF6B35] transition w-fit bg-transparent border-none cursor-pointer p-0">
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg" className="rotate-0">
              <path d="M19 12H5M5 12L12 19M5 12L12 5" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"/>
            </svg>
            Назад
          </button>

          <div className=" flex overflow-x-auto gap-2 md:gap-4 my-4  md:pb-0 scrollbar-hide">
            <button
              onClick={() => setActiveTab('likes-me')}
              className={`flex-shrink-0 px-3 py-1.5 md:px-6 md:py-2.5 rounded-[8px] text-[12px] md:text-[15px] font-bold font-tt-norms transition-colors border whitespace-nowrap ${
                activeTab === 'likes-me'
                  ? 'bg-[#FF6B35] text-white border-[#FF6B35]'
                  : 'bg-white text-[#1A1A1A] border-[#FF6B35] hover:bg-orange-50'
              }`}
            >
              Я нравлюсь
            </button>
            <button
              onClick={() => setActiveTab('liked-by-me')}
              className={`flex-shrink-0 px-3 py-1.5 md:px-6 md:py-2.5 rounded-[8px] text-[12px] md:text-[15px] font-bold font-tt-norms transition-colors border whitespace-nowrap ${
                activeTab === 'liked-by-me'
                  ? 'bg-[#FF6B35] text-white border-[#FF6B35]'
                  : 'bg-white text-[#1A1A1A] border-[#FF6B35] hover:bg-orange-50'
              }`}
            >
              Мои лайки
            </button>
            <button
              onClick={() => setActiveTab('mutual')}
              className={`flex-shrink-0 px-3 py-1.5 md:px-6 md:py-2.5 rounded-[8px] text-[12px] md:text-[15px] font-bold font-tt-norms transition-colors border whitespace-nowrap ${
                activeTab === 'mutual'
                  ? 'bg-[#FF6B35] text-white border-[#FF6B35]'
                  : 'bg-white text-[#1A1A1A] border-[#FF6B35] hover:bg-orange-50'
              }`}
            >
              Взаимные симпатии
            </button>
          </div>
        </div>

        {loading && items.length === 0 && (
          <div className="w-full max-w-[1200px] text-[#808080] mb-6 text-center">Загрузка...</div>
        )}

        {!loading && error && (
          <div className="w-full max-w-[1200px] text-[#808080] mb-6 text-center">{error}</div>
        )}

        {!loading && !error && items.length === 0 && (
          <div className="w-full max-w-[1200px] text-[#808080] mb-6 text-center">Список пуст</div>
        )}

        {!loading && !error && items.length > 0 && (
          <div className="w-full px-4 md:px-0 md:max-w-[82%] mx-auto grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 gap-4 pb-8">
            {items.map((user) => {
              const fullNameForAlt = [user.firstName, user.lastName].filter(Boolean).join(' ') || user.nickname || 'Без имени';
              const username = user.nickname ? (user.nickname.startsWith('@') ? user.nickname : '@' + user.nickname) : '';

              const detailsParts = [];
              if (user.city) detailsParts.push(user.city);
              if (typeof user.age === 'number') detailsParts.push(`${user.age} лет`);
              if (user.jobTitle) detailsParts.push(user.jobTitle);

              return (
                <div key={user.id} className="bg-white rounded-md overflow-hidden shadow-sm flex flex-col h-[85%] group hover:shadow-md transition-shadow">
                  <div className="w-full aspect-square overflow-hidden relative bg-[#EAEAEA] rounded-md">
                    <img
                      src={resolveAvatarThumbUrl(user.avatarUrl, 512, 'cover')}
                      onError={withAvatarFallback()}
                      alt={fullNameForAlt}
                      loading="lazy"
                      decoding="async"
                      style={{ objectPosition: '50% 22%' }}
                      className="w-full h-full object-cover"
                    />
                  </div>

                  <div className="px-4 py-4 flex flex-col flex-grow items-start text-left justify-center">
                    <div className="flex w-full justify-between items-start ">
                      <div className="text-[#1A1A1A] text-[20px] font-tt-norms font-bold leading-tight pr-2">
                        {user.firstName && <div>{user.firstName}</div>}
                        {user.lastName && <div>{user.lastName}</div>}
                        {(!user.firstName && !user.lastName) && (user.nickname || 'Без имени')}
                      </div>

                      <button
                        className="bg-transparent border-none cursor-pointer hover:scale-110 transition-transform active:scale-95 flex-shrink-0 mt-1"
                        onClick={() => toggleLike(user.id)}
                      >
                        <i className={`${user.likedByMe ? 'bi bi-heart-fill text-[#FF6B35]' : 'bi bi-heart text-[#FF6B35]'} text-[20px]`}></i>
                      </button>
                    </div>

                    {username && (
                      <div className="text-[#808080] text-[13px] font-medium">{username}</div>
                    )}

                    <p className="text-[#1A1A1A] text-[13px] font-tt-norms leading-snug  flex-grow opacity-90">
                      {detailsParts.join(', ')}
                    </p>
                  </div>
                </div>
              );
            })}
          </div>
        )}

        {!loading && !error && items.length > 0 && hasMore && (
          <div ref={loadMoreRef} className="w-full h-10" />
        )}

        {loadingMore && (
          <div className="w-full max-w-[1200px] text-[#808080] my-4 text-center">Загрузка...</div>
        )}

        {!loading && !loadingMore && !error && hasMore && (
          <div className="w-full flex justify-center mb-6">
            <button
              type="button"
              onClick={loadMore}
              className="px-6 py-2.5 rounded-[8px] text-[15px] font-bold font-tt-norms bg-white text-[#1A1A1A] border border-[#FF6B35] hover:bg-orange-50"
            >
              Показать еще
            </button>
          </div>
        )}
      </main>

      <Footer />
    </div>
  );
}

export default Sympathies;
