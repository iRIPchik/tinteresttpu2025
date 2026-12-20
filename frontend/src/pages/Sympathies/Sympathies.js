import React, { useCallback, useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import Footer from '../../components/Footer';
import ProfileCardStats from '../shared/ProfileCardStats';
import ProfileCardLike from '../shared/ProfileCardLike';
import { resolveAvatarThumbUrl, withAvatarFallback } from '../../utils/avatar';
import { API_BASE } from '../../config';
import useOnboardingGuard from '../../hooks/useOnboardingGuard';
import useNotificationSummary from '../../hooks/useNotificationSummary';
import './Sympathies.css';

const SYMPATHY_DOT_EVENT = 'tinterest:sympathies-dot-visibility';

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
  const [hiddenIds, setHiddenIds] = useState({});
  const [enteringIds, setEnteringIds] = useState({});
  const [loading, setLoading] = useState(true);
  const [loadingMore, setLoadingMore] = useState(false);
  const [error, setError] = useState('');
  const [activeTab, setActiveTab] = useState('likes-me');
  const [tabItems, setTabItems] = useState({
    'likes-me': [],
    'liked-by-me': [],
    mutual: []
  });
  const [nextCursor, setNextCursor] = useState(null);
  const [hasMore, setHasMore] = useState(false);
  const [sessionLikeNotificationIdsByUserId, setSessionLikeNotificationIdsByUserId] = useState(() => new Map());
  const [sessionMutualNotificationIdsByUserId, setSessionMutualNotificationIdsByUserId] = useState(() => new Map());
  const [gridColumns, setGridColumns] = useState(() => (
    typeof window === 'undefined' ? 4 : getSympathiesGridColumns(window.innerWidth)
  ));
  const {
    likeNotificationIds,
    likeNotificationIdsByUserId,
    likeNotificationIdsWithoutUser,
    mutualNotificationIdsByUserId,
    markNotificationsRead,
    markSympathyNotificationsReadAll,
    reloadNotifications
  } = useNotificationSummary();
  const loadMoreRef = useRef(null);
  const gridRef = useRef(null);
  const cardRectsRef = useRef(new Map());
  const pendingShiftRef = useRef(false);
  const cardNodeMapRef = useRef(new Map());
  const handledLikeNotificationIdsRef = useRef(new Set());
  const handledMutualNotificationIdsRef = useRef(new Set());
  const initiatedMutualUserIdsRef = useRef(new Set());
  const cleanedLegacyLikeNotificationsRef = useRef(new Set());
  const claimedSympathyNotificationsRef = useRef(false);

  const pageSize = gridColumns * GRID_ROWS_PER_PAGE;
  const likesMeItems = activeTab === 'likes-me' ? items : tabItems['likes-me'];
  const mutualItems = activeTab === 'mutual' ? items : tabItems.mutual;
  const likesMeNotificationIdsByUserId = useMemo(() => {
    const mapped = new Map();

    sessionLikeNotificationIdsByUserId.forEach((ids, userId) => {
      mapped.set(userId, [...ids]);
    });

    if (likeNotificationIdsWithoutUser.length === 0) {
      return mapped;
    }

    let fallbackIndex = 0;
    likesMeItems.forEach((item) => {
      if (fallbackIndex >= likeNotificationIdsWithoutUser.length) return;
      const normalizedUserId = String(item.id);
      if (mapped.has(normalizedUserId)) return;
      mapped.set(normalizedUserId, [likeNotificationIdsWithoutUser[fallbackIndex]]);
      fallbackIndex += 1;
    });

    return mapped;
  }, [sessionLikeNotificationIdsByUserId, likeNotificationIdsWithoutUser, likesMeItems]);
  const mutualNotificationUserIds = useMemo(() => (
    new Set(Array.from(sessionMutualNotificationIdsByUserId.keys()))
  ), [sessionMutualNotificationIdsByUserId]);
  const hasLikesMeCardNotifications = useMemo(() => {
    if (likesMeItems.length === 0) return false;
    return likesMeItems.some((item) => likesMeNotificationIdsByUserId.has(String(item.id)));
  }, [likesMeItems, likesMeNotificationIdsByUserId]);
  const hasMutualCardNotifications = useMemo(() => (
    mutualItems.some((item) => (
      mutualNotificationUserIds.has(String(item.id)) &&
      !initiatedMutualUserIdsRef.current.has(String(item.id))
    ))
  ), [mutualItems, mutualNotificationUserIds]);
  const isMobileViewport = gridColumns === 1;
  const shouldShowFooter = !onboardingLoading && (!loading || items.length > 0 || Boolean(error));

  useEffect(() => {
    window.dispatchEvent(new CustomEvent(SYMPATHY_DOT_EVENT, {
      detail: {
        visible: hasLikesMeCardNotifications || hasMutualCardNotifications
      }
    }));
  }, [hasLikesMeCardNotifications, hasMutualCardNotifications]);

  useEffect(() => {
    setSessionLikeNotificationIdsByUserId((prev) => {
      const next = new Map(prev);
      likeNotificationIdsByUserId.forEach((ids, userId) => {
        const merged = Array.from(new Set([...(next.get(userId) || []), ...ids]));
        next.set(userId, merged);
      });
      return next;
    });
  }, [likeNotificationIdsByUserId]);

  useEffect(() => {
    setSessionMutualNotificationIdsByUserId((prev) => {
      const next = new Map(prev);
      mutualNotificationIdsByUserId.forEach((ids, userId) => {
        const merged = Array.from(new Set([...(next.get(userId) || []), ...ids]));
        next.set(userId, merged);
      });
      return next;
    });
  }, [mutualNotificationIdsByUserId]);

  useEffect(() => {
    const hasUnreadSympathies =
      likeNotificationIds.length > 0 ||
      Array.from(mutualNotificationIdsByUserId.values()).some((ids) => ids.length > 0);

    if (!hasUnreadSympathies) {
      claimedSympathyNotificationsRef.current = false;
      return;
    }

    if (claimedSympathyNotificationsRef.current) {
      return;
    }

    claimedSympathyNotificationsRef.current = true;
    markSympathyNotificationsReadAll().catch(() => {
      claimedSympathyNotificationsRef.current = false;
    });
  }, [likeNotificationIds, markSympathyNotificationsReadAll, mutualNotificationIdsByUserId]);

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

  const rememberCardRects = useCallback((excludedIds = new Set()) => {
    const grid = gridRef.current;
    if (!grid) return;

    const rects = new Map();
    grid.querySelectorAll('[data-sympathy-card-id]').forEach((node) => {
      if (excludedIds.has(node.dataset.sympathyCardId)) return;
      rects.set(node.dataset.sympathyCardId, node.getBoundingClientRect());
    });
    cardRectsRef.current = rects;
  }, []);

  const animateHorizontalShift = useCallback(() => {
    const grid = gridRef.current;
    if (!grid || cardRectsRef.current.size === 0) return;

    const previousRects = cardRectsRef.current;
    const animatedNodes = [];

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
      animatedNodes.push(node);
    });

    requestAnimationFrame(() => {
      animatedNodes.forEach((node) => {
        node.style.transition = 'transform 320ms ease';
        node.style.transform = '';
      });

      window.setTimeout(() => {
        animatedNodes.forEach((node) => {
          node.style.transition = '';
          node.style.willChange = '';
        });
      }, 340);

      cardRectsRef.current = new Map();
    });
  }, []);

  useLayoutEffect(() => {
    if (!pendingShiftRef.current) return;
    pendingShiftRef.current = false;
    animateHorizontalShift();
  }, [animateHorizontalShift, items]);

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
    setTabItems((prev) => ({
      ...prev,
      [activeTab]: items
    }));
  }, [activeTab, items]);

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
    setHiddenIds({});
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

      if (!shouldRemoveFromLikesMe) {
        setItems((prev) => prev.map((item) => (
          item.id === userId ? { ...item, likedByMe: nextLiked } : item
        )));
        setLikeAnimations((prev) => ({
          ...prev,
          [userId]: nextLiked ? 'like' : 'unlike'
        }));
      }

      if (shouldRemoveFromLikesMe) {
        rememberCardRects(new Set([String(userId)]));
        setRemovingIds((prev) => ({ ...prev, [userId]: true }));

        removalTimer = window.setTimeout(() => {
          const fillGap = () => {
            if (hasMore && nextCursor && !loadingMore) {
              load(activeTab, nextCursor, true);
            }
          };

          pendingShiftRef.current = true;
          setHiddenIds((prev) => ({ ...prev, [userId]: true }));
          setItems((prev) => prev.filter((item) => item.id !== userId));
          window.setTimeout(fillGap, 340);
        }, 360);
      }

      const resp = await fetch(`${API_BASE}/api/Likes/reaction/${userId}`, {
        method: 'PUT',
        headers: {
          Authorization: `Bearer ${token}`,
          'Content-Type': 'application/json'
        },
        body: JSON.stringify({ state: nextLiked ? 'like' : 'none' })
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

        if (shouldRemoveFromLikesMe && data.liked && data.isMutual) {
          initiatedMutualUserIdsRef.current.add(String(userId));
          markLikesMeNotificationsForUserRead(userId);
          markMutualNotificationsForUserRead(userId);
          window.setTimeout(() => {
            reloadNotifications();
          }, 350);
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
      setHiddenIds((prev) => {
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

  const getCardHasNotificationDot = (userId) => {
    const normalizedUserId = String(userId);
    if (activeTab === 'likes-me') {
      return likesMeNotificationIdsByUserId.has(normalizedUserId);
    }
    if (activeTab === 'mutual') {
      if (initiatedMutualUserIdsRef.current.has(normalizedUserId)) {
        return false;
      }
      return mutualNotificationUserIds.has(normalizedUserId);
    }
    return false;
  };

  const markLikesMeNotificationsForUserRead = useCallback((userId) => {
    setSessionLikeNotificationIdsByUserId((prev) => {
      const next = new Map(prev);
      next.delete(String(userId));
      return next;
    });
  }, []);

  const markMutualNotificationsForUserRead = useCallback((userId) => {
    setSessionMutualNotificationIdsByUserId((prev) => {
      const next = new Map(prev);
      next.delete(String(userId));
      return next;
    });
  }, []);

  useEffect(() => {
    const aliveIds = new Set(likeNotificationIds.filter(Boolean));
    handledLikeNotificationIdsRef.current.forEach((id) => {
      if (!aliveIds.has(id)) {
        handledLikeNotificationIdsRef.current.delete(id);
      }
    });
    cleanedLegacyLikeNotificationsRef.current.forEach((id) => {
      if (!aliveIds.has(id)) {
        cleanedLegacyLikeNotificationsRef.current.delete(id);
      }
    });
  }, [likeNotificationIds]);

  useEffect(() => {
    const aliveIds = new Set(
      Array.from(mutualNotificationIdsByUserId.values()).flat().filter(Boolean)
    );
    handledMutualNotificationIdsRef.current.forEach((id) => {
      if (!aliveIds.has(id)) {
        handledMutualNotificationIdsRef.current.delete(id);
      }
    });
  }, [mutualNotificationIdsByUserId]);

  useEffect(() => {
    initiatedMutualUserIdsRef.current.forEach((userId) => {
      const notificationIds = mutualNotificationIdsByUserId.get(String(userId)) || [];
      if (notificationIds.length === 0) return;
      markMutualNotificationsForUserRead(userId);
      initiatedMutualUserIdsRef.current.delete(String(userId));
    });
  }, [markMutualNotificationsForUserRead, mutualNotificationIdsByUserId]);

  useEffect(() => {
    const legacyUnreadIds = likeNotificationIdsWithoutUser.filter(
      (id) => !cleanedLegacyLikeNotificationsRef.current.has(id)
    );

    if (loading || legacyUnreadIds.length === 0) {
      return;
    }

    legacyUnreadIds.forEach((id) => cleanedLegacyLikeNotificationsRef.current.add(id));
    markNotificationsRead(legacyUnreadIds).catch(() => {
      legacyUnreadIds.forEach((id) => cleanedLegacyLikeNotificationsRef.current.delete(id));
    });
  }, [likeNotificationIdsWithoutUser, loading, markNotificationsRead]);

  useEffect(() => {
    if (!isMobileViewport) return undefined;
    const visibilityTolerance = 8;

    const checkVisibleCards = () => {
      const viewportHeight = window.innerHeight || document.documentElement.clientHeight || 0;

      cardNodeMapRef.current.forEach((node, userId) => {
        if (!node) return;

        const normalizedUserId = String(userId);
        if (activeTab === 'likes-me' && !likesMeNotificationIdsByUserId.has(normalizedUserId)) return;
        if (activeTab === 'mutual' && !mutualNotificationUserIds.has(normalizedUserId)) return;
        if (activeTab !== 'likes-me' && activeTab !== 'mutual') return;

        const rect = node.getBoundingClientRect();
        const isFullyVisible =
          rect.top >= -visibilityTolerance &&
          rect.bottom <= viewportHeight + visibilityTolerance;

        if (!isFullyVisible) return;

        if (activeTab === 'likes-me') {
          markLikesMeNotificationsForUserRead(userId);
          return;
        }

        if (activeTab === 'mutual') {
          markMutualNotificationsForUserRead(userId);
        }
      });
    };

    const scheduleCheck = () => {
      window.requestAnimationFrame(checkVisibleCards);
    };

    scheduleCheck();
    window.addEventListener('scroll', scheduleCheck, { passive: true });
    window.addEventListener('resize', scheduleCheck);

    return () => {
      window.removeEventListener('scroll', scheduleCheck);
      window.removeEventListener('resize', scheduleCheck);
    };
  }, [
    activeTab,
    isMobileViewport,
    items,
    likesMeNotificationIdsByUserId,
    markLikesMeNotificationsForUserRead,
    markMutualNotificationsForUserRead,
    mutualNotificationUserIds
  ]);

  return (
    <div className="sympathies-page min-h-screen flex flex-col">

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
              <span className="sympathies-page__tab-label">
                <span>Я нравлюсь</span>
                {hasLikesMeCardNotifications && <span className="sympathies-page__tab-dot" aria-hidden="true" />}
              </span>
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
              <span className="sympathies-page__tab-label">
                <span>Мои лайки</span>
              </span>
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
              <span className="sympathies-page__tab-label">
                <span>Взаимные симпатии</span>
                {hasMutualCardNotifications && <span className="sympathies-page__tab-dot" aria-hidden="true" />}
              </span>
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
          <div ref={gridRef} className="search-page__grid grid">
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
                  ref={(node) => {
                    if (node) {
                      cardNodeMapRef.current.set(String(user.id), node);
                    } else {
                      cardNodeMapRef.current.delete(String(user.id));
                    }
                  }}
                  onClick={() => navigate(`/user/${user.id}`)}
                  onMouseEnter={() => {
                    if (activeTab === 'likes-me' && !isMobileViewport) {
                      markLikesMeNotificationsForUserRead(user.id);
                    }
                    if (activeTab === 'mutual' && !isMobileViewport) {
                      markMutualNotificationsForUserRead(user.id);
                    }
                  }}
                  data-sympathy-card-id={String(user.id)}
                  className={`sympathies-page__card-motion search-page__card overflow-hidden flex flex-col group cursor-pointer ${removingIds[user.id] ? 'is-removing' : ''} ${hiddenIds[user.id] ? 'is-hidden' : ''} ${enteringIds[user.id] ? 'is-entering' : ''}`}
                  onAnimationEnd={(event) => {
                    if (event.animationName !== 'sympathy-card-enter-right') return;
                    setEnteringIds((prev) => {
                      const next = { ...prev };
                      delete next[user.id];
                      return next;
                    });
                  }}
                >
                  <div className="sympathies-page__photo-surface search-page__photo aspect-square overflow-hidden relative">
                    {getCardHasNotificationDot(user.id) && <span className="sympathies-page__card-dot" aria-hidden="true" />}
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
                    <div className="search-page__name w-full break-words">
                        {user.firstName && <div>{user.firstName}</div>}
                        {user.lastName && <div>{user.lastName}</div>}
                        {(!user.firstName && !user.lastName) && (user.nickname || 'Без имени')}
                      </div>

                    {username && (
                      <div className="search-page__username w-full truncate" title={username}>{username}</div>
                    )}

                    <p
                      className="search-page__details flex-grow opacity-90"
                      title={detailsParts.join(', ')}
                    >
                      {detailsParts.join(', ')}
                    </p>

                    <div className="search-page__card-bottom flex items-center justify-between w-full">
                      <ProfileCardStats friendsCount={user.friendsCount} photosCount={user.photosCount} />
                      <button
                        type="button"
                        className={`search-page__like-button bg-transparent border-none cursor-pointer flex items-center ${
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

      {shouldShowFooter && <Footer />}
    </div>
  );
}

export default Sympathies;
