import React, { useCallback, useEffect, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import Header from '../../components/Header';
import Footer from '../../components/Footer';
import { resolveAvatarThumbUrl, withAvatarFallback } from '../../utils/avatar';
import { API_BASE } from '../../config';
import useOnboardingGuard from '../../hooks/useOnboardingGuard';

const GRID_ROWS_PER_PAGE = 4;
const SYMPATHIES_GRID_BREAKPOINTS = {
  mobile: 767.84,
  twoCols: 1119.98,
  threeCols: 1679.98
};

function getSympathiesGridColumns(width) {
  if (width <= SYMPATHIES_GRID_BREAKPOINTS.mobile) return 1;
  if (width <= SYMPATHIES_GRID_BREAKPOINTS.twoCols) return 2;
  if (width <= SYMPATHIES_GRID_BREAKPOINTS.threeCols) return 3;
  return 4;
}

function Sympathies() {
  const navigate = useNavigate();
  const { loading: onboardingLoading } = useOnboardingGuard();
  const [items, setItems] = useState([]);
  const [likeAnimations, setLikeAnimations] = useState({});
  const [removingIds, setRemovingIds] = useState({});
  const [enteringIds, setEnteringIds] = useState({});
  const [loading, setLoading] = useState(true);
  const [loadingMore, setLoadingMore] = useState(false);
  const [error, setError] = useState('');
  const [activeTab, setActiveTab] = useState('likes-me');
  const [nextCursor, setNextCursor] = useState(null);
  const [hasMore, setHasMore] = useState(false);
  const [gridColumns, setGridColumns] = useState(() => (
    typeof window === 'undefined' ? 4 : getSympathiesGridColumns(window.innerWidth)
  ));
  const loadMoreRef = useRef(null);
  const gridRef = useRef(null);
  const cardRectsRef = useRef(new Map());

  const pageSize = gridColumns * GRID_ROWS_PER_PAGE;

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

  const normalizeItems = useCallback((rawItems, tab) => (
    rawItems.map((item) => ({
      ...item,
      likedByMe: tab === 'mutual' ? true : Boolean(item.isLikedByMe || item.likedByMe || item.isMutual)
    }))
  ), []);

  const rememberCardRects = useCallback(() => {
    const grid = gridRef.current;
    if (!grid) return;

    const rects = new Map();
    grid.querySelectorAll('[data-sympathy-card-id]').forEach((node) => {
      rects.set(node.dataset.sympathyCardId, node.getBoundingClientRect());
    });
    cardRectsRef.current = rects;
  }, []);

  const animateHorizontalShift = useCallback(() => {
    const grid = gridRef.current;
    if (!grid || cardRectsRef.current.size === 0) return;

    const previousRects = cardRectsRef.current;

    requestAnimationFrame(() => {
      grid.querySelectorAll('[data-sympathy-card-id]').forEach((node) => {
        const previousRect = previousRects.get(node.dataset.sympathyCardId);
        if (!previousRect) return;

        const nextRect = node.getBoundingClientRect();
        const changedRows = Math.abs(previousRect.top - nextRect.top) > 2;
        const dx = changedRows
          ? Math.max(nextRect.width, nextRect.left - previousRect.left)
          : previousRect.left - nextRect.left;

        if (Math.abs(dx) < 1) return;

        node.style.transition = 'none';
        node.style.transform = `translateX(${dx}px)`;
        node.style.willChange = 'transform';

        requestAnimationFrame(() => {
          node.style.transition = 'transform 320ms ease';
          node.style.transform = '';

          window.setTimeout(() => {
            node.style.transition = '';
            node.style.willChange = '';
          }, 340);
        });
      });

      cardRectsRef.current = new Map();
    });
  }, []);

  const load = useCallback(async (tab, cursor = null, append = false) => {
    const token = localStorage.getItem('token');
    if (!token) {
      window.location.href = '/log_in';
      return;
    }

    let endpoint = '';

    switch (tab) {
      case 'likes-me':
        endpoint = '/api/Likes';
        break;
      case 'liked-by-me':
        endpoint = '/api/Likes';
        break;
      case 'mutual':
        endpoint = '/api/Likes';
        break;
      default:
        endpoint = '/api/Likes';
    }

    try {
      if (append) {
        setLoadingMore(true);
      } else {
        setLoading(true);
      }
      setError('');

      let requestCursor = cursor;
      let pageCursor = null;
      let mappedItems = [];

      do {
        const pageParams = new URLSearchParams({ count: String(pageSize) });
        pageParams.set('variant', tab);
        if (requestCursor) pageParams.set('cursor', requestCursor);

        const resp = await fetch(`${API_BASE}${endpoint}?${pageParams.toString()}`, {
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
        pageCursor = !Array.isArray(data) ? data.nextCursor : null;
        mappedItems = mappedItems.concat(normalizeItems(nextItems, tab));
        requestCursor = pageCursor;
      } while (mappedItems.length === 0 && pageCursor);

      setItems((prev) => (append ? mergeUniqueById(prev, mappedItems) : mappedItems));
      if (append && mappedItems.length > 0) {
        setEnteringIds((prev) => {
          const next = { ...prev };
          mappedItems.forEach((item) => {
            next[item.id] = true;
          });
          return next;
        });
      }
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
  }, [normalizeItems, pageSize]);

  useEffect(() => {
    function updateGridColumns() {
      setGridColumns(getSympathiesGridColumns(window.innerWidth));
    }

    updateGridColumns();
    window.addEventListener('resize', updateGridColumns);
    return () => window.removeEventListener('resize', updateGridColumns);
  }, []);

  const loadMore = useCallback(() => {
    if (loading || loadingMore || !hasMore || !nextCursor) return;
    load(activeTab, nextCursor, true);
  }, [activeTab, hasMore, load, loading, loadingMore, nextCursor]);

  useEffect(() => {
    setItems([]);
    setNextCursor(null);
    setHasMore(false);
    setLikeAnimations({});
    setRemovingIds({});
    setEnteringIds({});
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

    const currentItem = items.find((item) => item.id === userId);
    if (!currentItem) return;

    let removalTimer = null;

    try {
      const nextLiked = !currentItem.likedByMe;
      const shouldRemoveFromLikesMe = activeTab === 'likes-me' && nextLiked;

      setItems((prev) => prev.map((item) => (
        item.id === userId ? { ...item, likedByMe: nextLiked } : item
      )));
      setLikeAnimations((prev) => ({
        ...prev,
        [userId]: nextLiked ? 'like' : 'unlike'
      }));

      if (shouldRemoveFromLikesMe) {
        setRemovingIds((prev) => ({ ...prev, [userId]: true }));

        removalTimer = window.setTimeout(() => {
          const fillGap = () => {
            if (hasMore && nextCursor && !loadingMore) {
              load(activeTab, nextCursor, true);
            }
          };

          rememberCardRects();
          setItems((prev) => prev.filter((item) => item.id !== userId));
          setRemovingIds((prev) => {
            const next = { ...prev };
            delete next[userId];
            return next;
          });
          setLikeAnimations((prev) => {
            const next = { ...prev };
            delete next[userId];
            return next;
          });
          requestAnimationFrame(animateHorizontalShift);
          fillGap();
        }, 360);
      }

      const resp = await fetch(`${API_BASE}/api/Likes/like/${userId}`, {
        method: 'POST',
        headers: { Authorization: `Bearer ${token}` }
      });

      if (resp.status === 401) {
        localStorage.removeItem('token');
        window.location.href = '/log_in';
        return;
      }

      if (!resp.ok) throw new Error('like failed');
      const data = await resp.json();

      if (data && typeof data.liked === 'boolean') {
        if (!shouldRemoveFromLikesMe) {
          setItems((prev) => prev.map((item) => (
            item.id === userId ? { ...item, likedByMe: data.liked } : item
          )));
        }
      }
    } catch (e) {
      if (removalTimer !== null) {
        window.clearTimeout(removalTimer);
      }

      setRemovingIds((prev) => {
        const next = { ...prev };
        delete next[userId];
        return next;
      });
      setItems((prev) => prev.map((item) => (
        item.id === userId ? { ...item, likedByMe: currentItem.likedByMe } : item
      )));
      setItems((prev) => (
        prev.some((item) => item.id === userId)
          ? prev
          : [{ ...currentItem }, ...prev]
      ));
      setLikeAnimations((prev) => ({
        ...prev,
        [userId]: currentItem.likedByMe ? 'like' : 'unlike'
      }));
    }
  };

  return (
    <div className="sympathies-page bg-[#FFFBF5] min-h-screen flex flex-col font-['TT_Norms_Pro']">
      <Header activeHref="/sympathies" authenticated />

      <main className="sympathies-page__main flex-grow mx-auto">

        <div className="sympathies-page__back">
          <button onClick={() => navigate(-1)} className="sympathies-page__back-button">
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg" className="rotate-0">
              <path d="M19 12H5M5 12L12 19M5 12L12 5" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"/>
            </svg>
            Назад
          </button>

        </div>

          <div className="sympathies-page__tabs scrollbar-hide">
            <button
              type="button"
              onClick={() => setActiveTab('likes-me')}
              className={`sympathies-page__tab sympathies-page__tab--likes-me ${
                activeTab === 'likes-me'
                  ? 'sympathies-page__tab--active'
                  : ''
              }`}
            >
              Я нравлюсь
            </button>
            <button
              type="button"
              onClick={() => setActiveTab('liked-by-me')}
              className={`sympathies-page__tab sympathies-page__tab--liked-by-me ${
                activeTab === 'liked-by-me'
                  ? 'sympathies-page__tab--active'
                  : ''
              }`}
            >
              Мои лайки
            </button>
            <button
              type="button"
              onClick={() => setActiveTab('mutual')}
              className={`sympathies-page__tab sympathies-page__tab--mutual ${
                activeTab === 'mutual'
                  ? 'sympathies-page__tab--active'
                  : ''
              }`}
            >
              Взаимные симпатии
            </button>
          </div>

        {loading && items.length === 0 && (
          <div className="sympathies-page__message">Загрузка...</div>
        )}

        {!loading && error && (
          <div className="sympathies-page__message">{error}</div>
        )}

        {!loading && !error && items.length === 0 && (
          <div className="sympathies-page__message">Список пуст</div>
        )}

        {!loading && !error && items.length > 0 && (
          <div ref={gridRef} className="sympathies-page__grid grid">
            {items.map((user) => {
              const fullNameForAlt = [user.firstName, user.lastName].filter(Boolean).join(' ') || user.nickname || 'Без имени';
              const username = user.nickname ? (user.nickname.startsWith('@') ? user.nickname : '@' + user.nickname) : '';
              const detailsParts = [];
              if (user.city) detailsParts.push(user.city);
              if (typeof user.age === 'number') detailsParts.push(`${user.age} лет`);
              if (user.jobTitle) detailsParts.push(user.jobTitle);

              return (
                <div
                  key={user.id}
                  onClick={() => navigate(`/user/${user.id}`)}
                  data-sympathy-card-id={String(user.id)}
                  className={`sympathies-page__card overflow-hidden flex flex-col group cursor-pointer ${removingIds[user.id] ? 'is-removing' : ''} ${enteringIds[user.id] ? 'is-entering' : ''}`}
                  onAnimationEnd={(event) => {
                    if (event.animationName !== 'sympathy-card-enter-right') return;
                    setEnteringIds((prev) => {
                      const next = { ...prev };
                      delete next[user.id];
                      return next;
                    });
                  }}
                >
                  <div className="sympathies-page__photo overflow-hidden relative bg-[#F7F7F7]">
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

                  <div className="sympathies-page__card-body flex flex-col flex-grow items-start text-left">
                    <div className="sympathies-page__card-top flex w-full justify-between items-start">
                      <div className="sympathies-page__name w-full break-words">
                        {user.firstName && <div>{user.firstName}</div>}
                        {user.lastName && <div>{user.lastName}</div>}
                        {(!user.firstName && !user.lastName) && (user.nickname || 'Без имени')}
                      </div>

                      <button
                        type="button"
                        className={`sympathies-page__like-button bg-transparent border-none cursor-pointer flex-shrink-0 ${
                          likeAnimations[user.id] ? `is-${likeAnimations[user.id]}` : ''
                        }`}
                        onClick={(e) => { e.stopPropagation(); toggleLike(user.id); }}
                        onAnimationEnd={() => {
                          setLikeAnimations((prev) => {
                            const next = { ...prev };
                            delete next[user.id];
                            return next;
                          });
                        }}
                      >
                        <svg className="sympathies-page__like-icon" width="23" height="20" viewBox="0 0 23 20" fill="none" xmlns="http://www.w3.org/2000/svg" aria-hidden>
                          <path
                            className={`sympathies-page__like-fill ${user.likedByMe ? 'is-filled' : ''}`}
                            d="M10.752 2.905C8.046 0.235 3.199 1.214 1.475 4.447C0.646 6.001 0.503 8.175 1.919 10.857C3.308 13.488 6.195 16.584 11.35 19.924C16.504 16.584 19.391 13.489 20.78 10.858C22.197 8.176 22.053 6.002 21.225 4.448C19.5 1.215 14.653 0.235 11.947 2.905L11.35 3.495L10.752 2.905Z"
                            fill="#FF6B35"
                          />
                          <path
                            d="M10.752 2.905C8.046 0.235 3.199 1.214 1.475 4.447C0.646 6.001 0.503 8.175 1.919 10.857C3.308 13.488 6.195 16.584 11.35 19.924C16.504 16.584 19.391 13.489 20.78 10.858C22.197 8.176 22.053 6.002 21.225 4.448C19.5 1.215 14.653 0.235 11.947 2.905L11.35 3.495L10.752 2.905Z"
                            fill="none"
                            stroke="#FF6B35"
                            strokeWidth="1.70246"
                          />
                        </svg>
                      </button>
                    </div>

                    {username && (
                      <div className="sympathies-page__username">{username}</div>
                    )}

                    <p className="sympathies-page__details flex-grow">
                      {detailsParts.join(', ')}
                    </p>
                  </div>
                </div>
              );
            })}
          </div>
        )}

        {!loading && !error && items.length > 0 && hasMore && (
          <div ref={loadMoreRef} className="sympathies-page__sentinel" />
        )}

        {loadingMore && (
          <div className="sympathies-page__message sympathies-page__message--more">Загрузка...</div>
        )}

        {!loading && !loadingMore && !error && hasMore && (
          <div className="sympathies-page__more">
            <button
              type="button"
              onClick={loadMore}
              className="sympathies-page__more-button"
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
