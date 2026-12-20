import React, { useCallback, useEffect, useState, useRef } from 'react';
import { useNavigate } from 'react-router-dom';
import Footer from '../../components/Footer';
import ProfileCardStats from '../shared/ProfileCardStats';
import ProfileCardLike from '../shared/ProfileCardLike';
import 'bootstrap-icons/font/bootstrap-icons.css';
import { resolveAvatarThumbUrl, withAvatarFallback } from '../../utils/avatar';
import { API_BASE } from '../../config';
import useOnboardingGuard from '../../hooks/useOnboardingGuard';
import './Search.css';

const GRID_ROWS_PER_PAGE = 4;
const SEARCH_GRID_BREAKPOINTS = {
  mobile: 767.84,
  twoCols: 959.98,
  threeCols: 1279.98,
  fourCols: 1679.98
};

function getSearchGridColumns(width) {
  if (width <= SEARCH_GRID_BREAKPOINTS.mobile) return 1;
  if (width <= SEARCH_GRID_BREAKPOINTS.twoCols) return 2;
  if (width <= SEARCH_GRID_BREAKPOINTS.threeCols) return 3;
  if (width <= SEARCH_GRID_BREAKPOINTS.fourCols) return 4;
  return 5;
}

const INTERESTS_MAP = {
  'путешествия': 101,
  'кино и сериалы': 102,
  'музыка и концерты': 103,
  'чтение и литература': 104,
  'видеоигры и гейминг': 105,
  'спорт и активный отдых': 106,
  'кулинария и гастрономия': 107,
  'другое': 108
};

function Search() {
  const navigate = useNavigate();
  const { loading: onboardingLoading } = useOnboardingGuard();
  const [items, setItems] = useState([]);
  const [likeAnimations, setLikeAnimations] = useState({});
  const [searchInput, setSearchInput] = useState('');
  const [loading, setLoading] = useState(true);
  const [loadingMore, setLoadingMore] = useState(false);
  const [error, setError] = useState('');
  const [nextCursor, setNextCursor] = useState(null);
  const [hasMore, setHasMore] = useState(false);
  const [gridColumns, setGridColumns] = useState(() => (
    typeof window === 'undefined' ? 5 : getSearchGridColumns(window.innerWidth)
  ));
  
  // Filter states
  const [filterMode, setFilterMode] = useState('search'); // 'search' | 'city' | 'age' | 'hobby' | 'profession'
  const [showFilterMenu, setShowFilterMenu] = useState(false);
  const filterMenuRef = useRef(null);
  const loadMoreRef = useRef(null);
  const currentQueryRef = useRef('');
  const currentFilterRef = useRef('search');

  // Close filter menu when clicking outside
  useEffect(() => {
    function handleClickOutside(event) {
      if (filterMenuRef.current && !filterMenuRef.current.contains(event.target)) {
        setShowFilterMenu(false);
      }
    }
    document.addEventListener("mousedown", handleClickOutside);
    return () => {
      document.removeEventListener("mousedown", handleClickOutside);
    };
  }, []);

  useEffect(() => {
    function updateGridColumns() {
      setGridColumns(getSearchGridColumns(window.innerWidth));
    }

    updateGridColumns();
    window.addEventListener('resize', updateGridColumns);
    return () => window.removeEventListener('resize', updateGridColumns);
  }, []);

  const getPlaceholder = () => {
    switch(filterMode) {
      case 'city': return 'Введите город';
      case 'age': return 'Введите возраст';
      case 'hobby': return 'Введите хобби';
      case 'profession': return 'Введите профессию';
      default: return 'Введите имя или никнейм';
    }
  };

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

  const pageSize = gridColumns * GRID_ROWS_PER_PAGE;

  const fetchPage = useCallback(async ({ query = '', mode = 'search', cursor = null, append = false }) => {
    const token = localStorage.getItem('token');
    if (!token) {
      window.location.href = '/log_in';
      return;
    }

    const q = query ? query.trim() : '';
    const params = new URLSearchParams({ count: String(pageSize) });
    if (cursor) params.set('cursor', cursor);

    if (q) {
      switch (mode) {
        case 'city':
          params.set('city', q);
          break;
        case 'age': {
          const age = parseInt(q, 10);
          if (!isNaN(age)) {
            params.set('minAge', age);
            params.set('maxAge', age);
          }
          break;
        }
        case 'profession':
          params.set('jobTitle', q);
          break;
        case 'hobby': {
          const lowerQ = q.toLowerCase();
          const matchedIds = [];
          for (const [key, id] of Object.entries(INTERESTS_MAP)) {
            if (key.includes(lowerQ)) matchedIds.push(id);
          }
          if (matchedIds.length > 0) {
            params.set('hobbies', matchedIds.join(','));
          }
          break;
        }
        case 'search':
        default:
          params.set('q', q);
          break;
      }
    }

    try {
      if (append) {
        setLoadingMore(true);
      } else {
        setLoading(true);
      }
      setError('');

      const resp = await fetch(`${API_BASE}/api/Matching/feed?${params.toString()}`, {
        headers: { Authorization: `Bearer ${token}` }
      });

      if (resp.status === 401) {
        localStorage.removeItem('token');
        window.location.href = '/log_in';
        return;
      }

      if (!resp.ok) throw new Error('fetch failed');
      const data = await resp.json();
      const pageItems = Array.isArray(data.items) ? data.items : [];
      const pageCursor = data?.nextCursor || null;
      const mapped = pageItems.map((item) => ({
        ...item,
        likedByMe: Boolean(item.isLikedByMe || item.likedByMe || item.isMutual)
      }));

      setItems((prev) => (append ? mergeUniqueById(prev, mapped) : mapped));
      setNextCursor(pageCursor);
      setHasMore(Boolean(pageCursor));
    } catch (e) {
      setError('Не удалось загрузить результаты поиска');
    } finally {
      if (append) {
        setLoadingMore(false);
      } else {
        setLoading(false);
      }
    }
  }, [pageSize]);

  const load = useCallback((query) => {
    const q = query ? query.trim() : '';
    currentQueryRef.current = q;
    currentFilterRef.current = filterMode;
    setItems([]);
    setNextCursor(null);
    setHasMore(false);
    fetchPage({ query: q, mode: filterMode, cursor: null, append: false });
  }, [fetchPage, filterMode]);

  const loadMore = useCallback(() => {
    if (loading || loadingMore || !hasMore || !nextCursor) return;
    fetchPage({
      query: currentQueryRef.current,
      mode: currentFilterRef.current,
      cursor: nextCursor,
      append: true
    });
  }, [fetchPage, hasMore, loading, loadingMore, nextCursor]);

  useEffect(() => {
    currentQueryRef.current = '';
    currentFilterRef.current = 'search';
    fetchPage({ query: '', mode: 'search', cursor: null, append: false });
  }, [fetchPage]);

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
  }, [items.length, loadMore]);

  const handleSearch = () => load(searchInput);

  const handleKeyDown = (e) => {
    if (e.key === 'Enter') {
      e.preventDefault();
      handleSearch();
    }
  };

  const shouldShowFooter = !onboardingLoading && (!loading || items.length > 0 || Boolean(error));

  const toggleLike = async (userId) => {
    const token = localStorage.getItem('token');
    if (!token) {
        window.location.href = '/log_in';
        return;
    }

    const currentItem = items.find((item) => item.id === userId);
    if (!currentItem) return;

    const nextLiked = !currentItem.likedByMe;

    setItems((prev) => prev.map((item) => (
      item.id === userId ? { ...item, likedByMe: nextLiked } : item
    )));
    setLikeAnimations((prev) => ({
      ...prev,
      [userId]: nextLiked ? 'like' : 'unlike'
    }));
    
    try {
        const resp = await fetch(`${API_BASE}/api/Likes/reaction/${userId}`, {
        method: 'PUT',
        headers: {
          'Authorization': `Bearer ${token}`,
          'Content-Type': 'application/json'
        },
        body: JSON.stringify({ state: nextLiked ? 'like' : 'none' })
        });
    
        if (resp.status === 401) {
        localStorage.removeItem('token');
        window.location.href = '/log_in';
        return;
        }
    
        if (!resp.ok) {
          throw new Error('like failed');
        }
        const data = await resp.json();
    
        if (data && typeof data.liked === 'boolean') {
          setItems((prev) => prev.map((item) => (
            item.id === userId ? { ...item, likedByMe: data.liked } : item
          )));
        }
    } catch (e) {
        setItems((prev) => prev.map((item) => (
          item.id === userId ? { ...item, likedByMe: currentItem.likedByMe } : item
        )));
        setLikeAnimations((prev) => ({
          ...prev,
          [userId]: currentItem.likedByMe ? 'like' : 'unlike'
        }));
    }
  };

  return (
    <div className="search-page min-h-screen flex flex-col">

      <main className="search-page__main flex-grow mx-auto">
        {/* Back Button */}
        <div className="search-page__back md:mt-0">
          <button onClick={() => navigate(-1)} className="search-page__back-button">
                <svg width="20" height="20" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg" className="rotate-0">
                      <path d="M19 12H5M5 12L12 19M5 12L12 5" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"/>
                </svg>
                Назад
          </button>
        </div>

        {/* Search Bar */}
        <div className="search-page__search relative z-10">
          <div className="search-page__search-inner flex items-center w-full">
            <i className="search-page__search-icon bi bi-search flex-shrink-0"></i>
            <input
              type="text"
              value={searchInput}
              onChange={(e) => setSearchInput(e.target.value)}
              onKeyDown={handleKeyDown}
              placeholder={getPlaceholder()}
              className="search-page__input flex-grow h-full outline-none font-tt-norms min-w-0"
            />
            
            {/* Filter Button */}
            <div className="search-page__filter-wrap" ref={filterMenuRef}>
                <button
                  className={`search-page__filter rounded-full border-2 flex items-center justify-center transition-colors ${
                    showFilterMenu ? 'is-open' : ''
                  }`}
                  onClick={() => setShowFilterMenu(!showFilterMenu)}
                >
                  <svg className="search-page__filter-icon" width="20" height="20" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg">
                    <path d="M6 4V14" stroke="var(--search-filter-icon)" strokeWidth="1" strokeLinecap="round"/>
                    <path d="M6 18V20" stroke="var(--search-filter-icon)" strokeWidth="1" strokeLinecap="round"/>
                    <circle cx="6" cy="16" r="2" stroke="var(--search-filter-icon)" strokeWidth="1"/>
                    
                    <path d="M12 4V6" stroke="var(--search-filter-icon)" strokeWidth="1" strokeLinecap="round"/>
                    <path d="M12 10V20" stroke="var(--search-filter-icon)" strokeWidth="1" strokeLinecap="round"/>
                    <circle cx="12" cy="8" r="2" stroke="var(--search-filter-icon)" strokeWidth="1"/>
                    <path d="M18 4V14" stroke="var(--search-filter-icon)" strokeWidth="1" strokeLinecap="round"/>
                    <path d="M18 18V20" stroke="var(--search-filter-icon)" strokeWidth="1" strokeLinecap="round"/>
                    <circle cx="18" cy="16" r="2" stroke="var(--search-filter-icon)" strokeWidth="1"/>
                  </svg>
                </button>
                
                {/* Filter Popup Menu */}
                {showFilterMenu && (
                  <div className="search-page__filter-menu text-left">
                    <div className="search-page__filter-options">
                         {[
                           { key: 'city', label: 'По городу' },
                           { key: 'age', label: 'По возрасту' },
                           { key: 'hobby', label: 'По хобби' },
                           { key: 'profession', label: 'По профессии' }
                         ].map(opt => (
                           <button
                              key={opt.key}
                              type="button"
                              className="search-page__filter-option"
                              onClick={() => {
                                setFilterMode((currentMode) => (
                                  currentMode === opt.key ? 'search' : opt.key
                                ));
                              }}
                            >
                              <div className="search-page__filter-radio">
                                {filterMode === opt.key ? (
                                  <svg className="search-page__filter-radio-icon is-selected" width="13" height="13" viewBox="0 0 13 13" fill="none" xmlns="http://www.w3.org/2000/svg">
                                    <circle cx="6.5" cy="6.5" r="4.8" stroke="currentColor" strokeWidth="3"/>
                                    <circle cx="6.5" cy="6.5" r="2" fill="currentColor"/>
                                  </svg>
                                ) : (
                                   <svg className="search-page__filter-radio-icon" width="13" height="13" viewBox="0 0 13 13" fill="none" xmlns="http://www.w3.org/2000/svg">
                                    <circle cx="6.5" cy="6.5" r="5.3" stroke="currentColor" strokeWidth="2"/>
                                   </svg>
                                )}
                              </div>
                              <span className="search-page__filter-option-text">{opt.label}</span>
                           </button>
                         ))}
                    </div>
                  </div>
                )}
            </div>

            <button
              className="search-page__submit transition-colors flex-shrink-0"
              onClick={handleSearch}
            >
              Поиск
            </button>
          </div>
        </div>

        {loading && items.length === 0 && (
          <div className="search-page__status w-full max-w-[1200px] mb-6 text-center">Загрузка...</div>
        )}

        {!loading && error && (
          <div className="search-page__status w-full max-w-[1200px] mb-6 text-center">{error}</div>
        )}

        {!loading && !error && items.length === 0 && (
          <div className="search-page__status w-full max-w-[1200px] mb-6 text-center">Ничего не найдено</div>
        )}

        {!loading && !error && items.length > 0 && (
          <div className="search-page__grid grid">
            {items.map(user => {
              const fullNameForAlt = [user.firstName, user.lastName].filter(Boolean).join(' ') || user.nickname || 'Без имени';
              const username = user.nickname ? (user.nickname.startsWith('@') ? user.nickname : '@' + user.nickname) : '';
              
              // Construct details string: "Town, 21 yo, Job"
              const detailsParts = [];
              if (user.city) detailsParts.push(user.city);
              if (typeof user.age === 'number') detailsParts.push(`${user.age} лет`); 
              if (user.jobTitle) detailsParts.push(user.jobTitle);
              
              return (
                <div key={user.id} onClick={() => navigate(`/user/${user.id}`)} className="search-page__card overflow-hidden flex flex-col group transition-shadow w-full cursor-pointer">
                  {/* Photo */}
                  <div className="search-page__photo aspect-square overflow-hidden relative">
                    <img
                      src={resolveAvatarThumbUrl(user.avatarUrl, 512, 'cover')}
                      onError={withAvatarFallback()}
                      alt={fullNameForAlt}
                      loading="lazy"
                      decoding="async"
                      className="w-full h-full object-cover"
                    />
                  </div>

                  <div className="search-page__card-body flex flex-col flex-grow items-start text-left">
                     {/* Name */}
                     <div className="search-page__name w-full break-words">
                       {user.firstName && <div>{user.firstName}</div>}
                       {user.lastName && <div>{user.lastName}</div>}
                       {(!user.firstName && !user.lastName) && (user.nickname || 'Без имени')}
                     </div>

                     {username && (
                        <div className="search-page__username w-full truncate" title={username}>{username}</div>
                     )}
                     
                     {/* Details */}
                     <p
                         className="search-page__details flex-grow opacity-90"
                         title={detailsParts.join(', ')}
                     >
                         {detailsParts.join(', ')}
                     </p>

                     {/* Bottom Icons Row */}
                     <div className="search-page__card-bottom flex items-center justify-between w-full">
                          <ProfileCardStats friendsCount={user.friendsCount} photosCount={user.photosCount} />
                          {/* Like Heart */}
                          <button 
                             className={`search-page__like-button bg-transparent border-none cursor-pointer flex items-center ${
                               likeAnimations[user.id] ? `is-${likeAnimations[user.id]}` : ''
                             }`}
                             onClick={(e) => { e.stopPropagation(); toggleLike(user.id); }}
                             onAnimationEnd={() => {
                               setLikeAnimations((prev) => {
                                 if (!prev[user.id]) return prev;
                                 const next = { ...prev };
                                 delete next[user.id];
                                 return next;
                               });
                             }}
                          >
                              <ProfileCardLike filled={user.likedByMe} />

                          </button>
                     </div>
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
          <div className="search-page__status w-full max-w-[1200px] my-4 text-center">Загрузка...</div>
        )}

        {!loading && !loadingMore && !error && hasMore && (
          <div className="w-full flex justify-center mb-6">
            <button
              type="button"
              onClick={loadMore}
              className="search-page__load-more px-6 py-2.5 rounded-[8px] text-[15px] font-bold font-tt-norms border"
            >
              Показать еще
            </button>
          </div>
        )}
      </main>

      {shouldShowFooter && <Footer />}
    </div>
  );
}

export default Search;


