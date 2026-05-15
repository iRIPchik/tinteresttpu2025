import React, {useEffect, useLayoutEffect, useRef, useState} from 'react';
import Header from '../../components/Header';
import Footer from '../../components/Footer';
import 'bootstrap-icons/font/bootstrap-icons.css';
import { primeFeedData, getMatchSessionId, setMatchSessionId } from '../../utils/feedPrefetch';
import { useNavigate } from 'react-router-dom';
import { resolveAvatarThumbUrl, withAvatarFallback } from '../../utils/avatar';
import { API_BASE } from '../../config';
import useOnboardingGuard from '../../hooks/useOnboardingGuard';

const uniqueById = (items) => {
  if (!Array.isArray(items) || items.length === 0) return [];
  const seen = new Set();
  const out = [];
  for (const item of items) {
    const normalized = normalizeCandidate(item);
    const id = normalized?.id;
    if (!id || seen.has(id)) continue;
    seen.add(id);
    out.push(normalized);
  }
  return out;
};

const normalizeCandidate = (item) => {
  if (!item) return item;
  return {
    ...item,
    id: item.id ?? item.Id,
    firstName: item.firstName ?? item.FirstName ?? '',
    lastName: item.lastName ?? item.LastName ?? '',
    nickname: item.nickname ?? item.Nickname ?? '',
    bio: item.bio ?? item.Bio,
    city: item.city ?? item.City,
    jobTitle: item.jobTitle ?? item.JobTitle,
    avatarUrl: item.avatarUrl ?? item.AvatarUrl,
    answers: item.answers ?? item.Answers ?? [],
    matchPercentage: item.matchPercentage ?? item.MatchPercentage,
    isLikedByMe: item.isLikedByMe ?? item.IsLikedByMe ?? false,
    isMutual: item.isMutual ?? item.IsMutual ?? false
  };
};

const getDisplayName = (item) => (
  [item?.firstName, item?.lastName].filter(Boolean).join(' ') || item?.nickname || 'Имя Фамилия'
);

const mergeUniqueById = (left, right, blockedIds = new Set()) => {
  const out = [];
  const seen = new Set();

  const add = (item) => {
    const id = item?.id;
    if (!id || seen.has(id) || blockedIds.has(id)) return;
    seen.add(id);
    out.push(item);
  };

  (left || []).forEach(add);
  (right || []).forEach(add);
  return out;
};


export default function Feed(){
  const navigate = useNavigate();
  const { loading: onboardingLoading } = useOnboardingGuard();
  const [feed, setFeed] = useState([]); // fresh cards from server
  const [history, setHistory] = useState([]); // previously viewed (oldest first)
  const [historyOffset, setHistoryOffset] = useState(0);
  const FEED_FETCH = 18;
  const FEED_LOW_WATER = 5;
  const MAX_TAGS = 16;
  const MAX_TAG_LENGTH = 24;
  const MAX_TAG_WORD_LENGTH = 18;
  const HISTORY_FETCH = 10;
  const CARD_TRANSITION_RESET_MS = 1120;
  const [viewedSet, setViewedSet] = useState(() => new Set());
  const [likedSet, setLikedSet] = useState(() => new Set(JSON.parse(localStorage.getItem('liked_candidates') || '[]')));
  const [isFetching, setIsFetching] = useState(false);
  const [likeAnimations, setLikeAnimations] = useState({});
  const [loading, setLoading] = useState(true);
  const [index, setIndex] = useState(0);
  const [finished, setFinished] = useState(false);
  const [isAnimating, setIsAnimating] = useState(false);
  const [animDirection, setAnimDirection] = useState(null); // 'left' or 'right'
  const [cardTransition, setCardTransition] = useState(null);
  const leftCardRef = useRef(null);
  const mainCardRef = useRef(null);
  const rightCardRef = useRef(null);
  const replacementLeftCardRef = useRef(null);
  const replacementRightCardRef = useRef(null);
  const nameHydrationRef = useRef(new Set());
  const transitionRunRef = useRef(0);
  const defaultCardLayout = {
    '--feed-visible-tag-rows': 2,
    '--feed-description-lines': 4,
    '--feed-tags-center-top': '0px',
    '--feed-tags-center-bottom': '0px'
  };
  const [cardLayouts, setCardLayouts] = useState({});
  
  // Touch state for swipe
  const [touchStart, setTouchStart] = useState(null);
  const [touchEnd, setTouchEnd] = useState(null);
  const minSwipeDistance = 50;

  const onTouchStart = (e) => {
    setTouchEnd(null);
    setTouchStart(e.targetTouches[0].clientX);
  };

  const onTouchMove = (e) => {
    setTouchEnd(e.targetTouches[0].clientX);
  };

  const onTouchEnd = () => {
    if (!touchStart || !touchEnd) return;
    const distance = touchStart - touchEnd;
    const isLeftSwipe = distance > minSwipeDistance;
    const isRightSwipe = distance < -minSwipeDistance;
    
    if (isLeftSwipe) {
       // Swipe Left -> Next card (conceptually "next" in carousel usually means moving current to left)
       // navigate next
       next();
    } else if (isRightSwipe) {
       // Swipe Right -> Prev
       prev();
    }
  };

  useEffect(()=>{
    let active = true;
    const load = async ()=>{
      const token = localStorage.getItem('token');
      if (!token){
        navigate('/log_in');
        return;
      }
      try{
        const data = await primeFeedData();
        if (!active) return;
        if (!data){
          if (!localStorage.getItem('token')){
            navigate('/log_in');
            return;
          }
          return;
        }
        const nextFeed = Array.isArray(data.feed) ? uniqueById(data.feed) : [];
        const nextHistory = Array.isArray(data.history) ? uniqueById(data.history) : [];
        const historyIdSet = new Set(nextHistory.map((x) => x.id));
        const filteredFeed = nextFeed.filter((x) => !historyIdSet.has(x.id));

        setFeed(filteredFeed);
        setHistory(nextHistory);
        // sync liked ids from server response with local storage
        try{
          const localLiked = new Set(JSON.parse(localStorage.getItem('liked_candidates') || '[]'));
          const serverLiked = new Set();
          filteredFeed.forEach(i => { if (i && i.isLikedByMe) serverLiked.add(i.id); });
          nextHistory.forEach(i => { if (i && i.isLikedByMe) serverLiked.add(i.id); });
          const merged = new Set([...localLiked, ...serverLiked]);
          setLikedSet(merged);
          localStorage.setItem('liked_candidates', JSON.stringify(Array.from(merged)));
        }catch(e){ /* ignore localStorage parsing errors */ }
        setHistoryOffset(data.historyOffset ?? nextHistory.length);
        setIndex(0);
      }catch(e){
        console.error('Feed load error', e);
      }finally{
        if (active) setLoading(false);
      }
    };
    load();
    return ()=>{ active = false; };
  },[]);

  // Reset finished state if we receive more data while showing the "finished" screen
  useEffect(() => {
    if (finished && index < history.length + feed.length) {
      setFinished(false);
    }
  }, [feed, history, index, finished]);

  // send 'viewed' for current card (only once) - placed before early returns to satisfy hooks rules
  useEffect(() => {
    if (isAnimating) return;
    const itemsToShow = history.concat(feed); 
    if (itemsToShow.length === 0) return;

    const idx = Math.max(0, Math.min(index, itemsToShow.length - 1));
    const card = itemsToShow[idx];
    if (!card) return;
    const id = card.id;
    if (!id || viewedSet.has(id)) return;

    const token = localStorage.getItem('token');
    if (!token) return;

    (async () => {
      try{
        const sessionId = getMatchSessionId();
        const viewedUrl = sessionId
          ? `${API_BASE}/api/Matching/viewed?sessionId=${encodeURIComponent(sessionId)}`
          : `${API_BASE}/api/Matching/viewed`;
        await fetch(viewedUrl, {
          method: 'POST',
          headers: { 'Authorization': `Bearer ${token}`, 'Content-Type': 'application/json' },
          body: JSON.stringify({ userId: id })
        });
        setViewedSet(prev => {
          const s = new Set(prev);
          s.add(id);
          return s;
        });
      }catch(e){ console.warn('mark viewed failed', e); }
    })();
  }, [index, feed, history, viewedSet, isAnimating]);

  useEffect(() => {
    if (loading) return;
    const token = localStorage.getItem('token');
    if (!token) return;

    const itemsToShow = history.concat(feed);
    if (itemsToShow.length === 0) return;

    const idx = Math.max(0, Math.min(index, itemsToShow.length - 1));
    const visibleCards = [
      itemsToShow[idx === 0 ? itemsToShow.length - 1 : idx - 1],
      itemsToShow[idx],
      itemsToShow[idx === itemsToShow.length - 1 ? 0 : idx + 1]
    ];

    const missingNames = [];
    const seen = new Set();
    visibleCards.forEach((item) => {
      const id = item?.id;
      if (!id || item.lastName || nameHydrationRef.current.has(id) || seen.has(id)) return;
      seen.add(id);
      missingNames.push(item);
    });
    if (missingNames.length === 0) return;

    const mergeProfileName = (profile) => {
      const normalized = normalizeCandidate(profile);
      if (!normalized?.id) return;
      const merge = (item) => item?.id === normalized.id
        ? {
            ...item,
            firstName: normalized.firstName || item.firstName,
            lastName: normalized.lastName || item.lastName,
            nickname: normalized.nickname || item.nickname
          }
        : item;
      setFeed((prev) => prev.map(merge));
      setHistory((prev) => prev.map(merge));
    };

    missingNames.forEach((item) => {
      const id = item.id;
      nameHydrationRef.current.add(id);
      (async () => {
        try {
          const resp = await fetch(`${API_BASE}/api/Profile/by-id/${encodeURIComponent(id)}`, {
            headers: { 'Authorization': `Bearer ${token}` }
          });
          if (!resp.ok) return;
          mergeProfileName(await resp.json());
        } catch (e) {
          nameHydrationRef.current.delete(id);
          console.warn('profile name hydration failed', e);
        }
      })();
    });
  }, [loading, feed, history, index]);

  const getLength = ()=> {
    return history.length + feed.length;
  };

  const finishCardTransition = (nextIndex) => {
    setIndex(nextIndex);
    setIsAnimating(false);
    setAnimDirection(null);
    setCardTransition(null);
  };

  const createCardTransition = (direction, fromIndex, toIndex) => {
    transitionRunRef.current += 1;
    return { direction, fromIndex, toIndex, runId: transitionRunRef.current };
  };

  const next = ()=>{
    if (isAnimating) return;
    
    let nextIndex = index + 1;
    // Loop back to the beginning if we reached the end
    if (nextIndex >= getLength()){
      setFinished(true);
    }

    setAnimDirection('next');
    setCardTransition(createCardTransition('next', index, nextIndex));
    setIsAnimating(true);
    
    const transitionMs = window.innerWidth < 768 ? 500 : CARD_TRANSITION_RESET_MS;
    setTimeout(() => {
        finishCardTransition(nextIndex);
    }, transitionMs);

    // if we are running low on feed cards, fetch more
    // Note: if we looped to 0, feedPos might be negative or small, which is fine
    const feedPos = nextIndex - history.length + 1; 
    const remainingFeed = feed.length - feedPos;
    
    // Only fetch if we are actually in the feed section (not history) and running low
    if (nextIndex >= history.length && remainingFeed <= FEED_LOW_WATER) {
      const token = localStorage.getItem('token');
      if (token) {
        setIsFetching(true);
        (async () => {
          try{
            const headers = { 'Authorization': `Bearer ${token}` };
            const fetchBatch = async (sessionId) => {
              const params = new URLSearchParams({ count: String(FEED_FETCH) });
              if (sessionId) params.set('sessionId', sessionId);
              const resp = await fetch(`${API_BASE}/api/Matching/batch?${params.toString()}`, { headers });
              const respSessionId = resp.headers.get('X-Match-Session');
              if (respSessionId) setMatchSessionId(respSessionId);
              if (!resp.ok) return { ok: false, items: [] };
              const payload = await resp.json();
              return { ok: true, items: Array.isArray(payload) ? payload : [] };
            };

            const currentSessionId = getMatchSessionId();
            let result = await fetchBatch(currentSessionId);

            // Session may be exhausted; reset and retry once.
            if (result.ok && result.items.length === 0 && currentSessionId) {
              setMatchSessionId(null);
              result = await fetchBatch(null);
            }

            if (result.ok){
              const hidden = JSON.parse(localStorage.getItem('hidden_candidates') || '[]');
              const filtered = uniqueById(result.items.filter(d => !hidden.includes(d.id)));
              setFeed(f => {
                try{
                  const serverLiked = new Set();
                  filtered.forEach(i => { if (i && i.isLikedByMe) serverLiked.add(i.id); });
                  if (serverLiked.size > 0){
                    setLikedSet(prev => {
                      const merged = new Set(prev);
                      serverLiked.forEach(id => merged.add(id));
                      localStorage.setItem('liked_candidates', JSON.stringify(Array.from(merged)));
                      return merged;
                    });
                  }
                }catch(e){}
                const historyIdSet = new Set(history.map((x) => x.id));
                return mergeUniqueById(f, filtered, historyIdSet);
              });
            }
          }catch(e){ console.warn('fetch more batch failed', e); }
          finally { setIsFetching(false); }
        })();
      }
    }
  };

  const prev = ()=>{
    if (isAnimating) return;
    
    let prevIndex = index - 1;
    // Loop to the end if we reached the start
    if (prevIndex < 0){
        prevIndex = Math.max(0, getLength() - 1);
    }

    setAnimDirection('prev');
    setCardTransition(createCardTransition('prev', index, prevIndex));
    setIsAnimating(true);

    const transitionMs = window.innerWidth < 768 ? 500 : CARD_TRANSITION_RESET_MS;
    setTimeout(() => {
        finishCardTransition(prevIndex);
    }, transitionMs);

    // if we are showing the earliest known history and there may be more, fetch older history.
    // NOTE: fetching history changes indices, which might be tricky during loop. 
    // We only fetch if we are logically at the start of history (index 0 before loop).
    if (index === 0) {
      const token = localStorage.getItem('token');
      if (token) {
        setIsFetching(true);
        (async () => {
          try{
            const resp = await fetch(`${API_BASE}/api/Matching/history?limit=${HISTORY_FETCH}&offset=${historyOffset}`, { headers: { 'Authorization': `Bearer ${token}` } });
            if (resp.ok){
              const data = await resp.json();
              const hItems = Array.isArray(data.items) ? data.items : [];
              if (hItems.length > 0){
                const ordered = uniqueById(hItems.slice().reverse());
                setHistory(h => mergeUniqueById(ordered, h));
                setHistoryOffset(data.nextOffset ?? (historyOffset + hItems.length));
                // shift index so user stays on same card (which is now pushed forward)
                // However, we just moved to prevIndex (end of list?). 
                // If we looped, we are at end. If we didn't loop (impossible if index=0), we are at new end?
                // Actually if we just looped from 0 -> end, index is `feed.length + history.length - 1`.
                // Adding to history increases `history.length`.
                // So the "end" index increases.
                setIndex(prev => prev + hItems.length);
              }
            }
          }catch(e){ console.warn('fetch more history failed', e); }
          finally { setIsFetching(false); }
        })();
      }
    }
  };

  const handleAnimationEnd = ()=>{
    if (!isAnimating) return;
    // index already updated in next/prev; just clear animation state
    setIsAnimating(false);
    setAnimDirection(null);
    setCardTransition(null);
  };

  const markNotInterested = async (id)=>{
    if (isAnimating) return;
    
    // add to local hidden list
    const hidden = JSON.parse(localStorage.getItem('hidden_candidates') || '[]');
    if (!hidden.includes(id)){
      hidden.push(id);
      localStorage.setItem('hidden_candidates', JSON.stringify(hidden));
    }

    // Instead of removing the card, we just advance to the next one so we can go back later
    next();

    // notify server (so backend may exclude in future queries)
    const token = localStorage.getItem('token');
    if (token){
      try{
        const sessionId = getMatchSessionId();
        const viewedUrl = sessionId
          ? `${API_BASE}/api/Matching/viewed?sessionId=${encodeURIComponent(sessionId)}`
          : `${API_BASE}/api/Matching/viewed`;
        await fetch(viewedUrl, {
          method: 'POST',
          headers: { 'Authorization': `Bearer ${token}`, 'Content-Type': 'application/json' },
          body: JSON.stringify({ userId: id })
        });
      }catch(e){ console.warn('notify viewed failed', e); }
    }
  };

  const toggleLike = async (id)=>{
    if (isAnimating) return;
    
    const token = localStorage.getItem('token');
    if (!token) { window.location.href = '/log_in'; return; }

    const currentItem = feed.find((item) => item.id === id) || history.find((item) => item.id === id);
    const currentLiked = likedSet.has(id) || Boolean(currentItem?.isLikedByMe);
    const nextLiked = !currentLiked;

    // optimistic UI: toggle locally so heart fills right away and update likedSet
    let prevFeed;
    let prevHistory;
    let prevLiked;
    setFeed(f => {
      prevFeed = f;
      return f.map(x => x.id === id ? {...x, isLikedByMe: !x.isLikedByMe} : x);
    });
    setHistory(h => {
      prevHistory = h;
      return h.map(x => x.id === id ? {...x, isLikedByMe: !x.isLikedByMe} : x);
    });
    // optimistic likedSet update
    setLikedSet(prev => {
      prevLiked = new Set(prev);
      const s = new Set(prev);
      if (s.has(id)) s.delete(id); else s.add(id);
      try{ localStorage.setItem('liked_candidates', JSON.stringify(Array.from(s))); }catch(e){}
      return s;
    });
    setLikeAnimations((prev) => ({
      ...prev,
      [id]: nextLiked ? 'like' : 'unlike'
    }));

    try{
      const resp = await fetch(`${API_BASE}/api/Likes/like/${id}`, { method: 'POST', headers: { 'Authorization': `Bearer ${token}` } });
      if (!resp.ok) {
        console.warn('like failed, reverting');
        // revert optimistic change
        if (prevFeed) setFeed(() => prevFeed);
        if (prevHistory) setHistory(() => prevHistory);
        if (prevLiked) {
          setLikedSet(() => prevLiked);
          try{ localStorage.setItem('liked_candidates', JSON.stringify(Array.from(prevLiked))); }catch(e){}
        }
        return;
      }
      const body = await resp.json();
      const liked = body.liked === undefined ? true : !!body.liked;
      // ensure server-confirmed state and persist likedSet
      setFeed(f => f.map(x => x.id === id ? {...x, isLikedByMe: liked} : x));
      setHistory(h => h.map(x => x.id === id ? {...x, isLikedByMe: liked} : x));
      setLikedSet(prev => {
        const s = new Set(prev);
        if (liked) s.add(id); else s.delete(id);
        try{ localStorage.setItem('liked_candidates', JSON.stringify(Array.from(s))); }catch(e){}
        return s;
      });
    }catch(e){
      console.error(e);
      // revert on error
      if (prevFeed) setFeed(() => prevFeed);
      if (prevHistory) setHistory(() => prevHistory);
    }
  };


  const getTags = (item) => {
    if (!item || !item.answers || item.answers.length === 0) return [];
    const seen = new Set();
    return item.answers
      .flatMap(q => q.selected || [])
      .map(tag => {
        if (typeof tag === 'string') return tag;
        return tag?.text || tag?.name || tag?.Name || '';
      })
      .map(tag => String(tag).trim())
      .filter(tag => {
        const hasTooLongWord = tag.split(/\s+/).some(word => word.length > MAX_TAG_WORD_LENGTH);
        if (tag.length > MAX_TAG_LENGTH || hasTooLongWord) return false;
        if (!tag || seen.has(tag)) return false;
        if (tag.toLowerCase() === 'другое' || tag.toLowerCase().startsWith('option #')) return false;
        seen.add(tag);
        return true;
      })
      .slice(0, MAX_TAGS);
  };

  const getStaticCardLayout = (card) => {
    if (!card) return defaultCardLayout;
    
    const isMobileView = window.innerWidth < 768;
    const tagsList = getTags(card) || [];
    const bioText = card.bio || '';
    
    if (isMobileView) {
      const estimatedTagRows = Math.min(4, Math.max(1, Math.ceil(tagsList.length / 2)));
      const estimatedBioLines = Math.max(1, Math.ceil(bioText.length / 30));
      const targetBioLines = Math.min(3, estimatedBioLines);
      
      let nextTagRows = 0;
      let nextDescriptionLines = targetBioLines;
      
      for (let rows = estimatedTagRows; rows >= 0; rows -= 1) {
        const tagHeight = rows <= 0 ? 0 : (28.2 * rows) + (4 * Math.max(0, rows - 1));
        const remainingHeight = 130 - tagHeight;
        const availableBioLines = Math.max(1, Math.floor(remainingHeight / 19));
        if (availableBioLines >= targetBioLines) {
          nextTagRows = rows;
          nextDescriptionLines = Math.min(estimatedBioLines, availableBioLines);
          break;
        }
      }
      
      if (nextTagRows === 0) {
        nextDescriptionLines = Math.max(1, Math.floor(130 / 19));
      }
      
      const isTruncated = estimatedBioLines > nextDescriptionLines ? 1 : 0;
      
      return {
        '--feed-visible-tag-rows': nextTagRows,
        '--feed-description-lines': nextDescriptionLines,
        '--feed-tags-center-top': '4px',
        '--feed-tags-center-bottom': '4px',
        '--feed-description-truncated': isTruncated
      };
    } else {
      return {
        '--feed-visible-tag-rows': 2,
        '--feed-description-lines': 3,
        '--feed-tags-center-top': '10px',
        '--feed-tags-center-bottom': '10px',
        '--feed-description-truncated': 0
      };
    }
  };

  useEffect(() => {
    const handleKeyDown = (e) => {
        if (e.key === 'ArrowLeft') prev();
        if (e.key === 'ArrowRight') next();
    };
    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, [prev, next]);

  useLayoutEffect(() => {
    const currentItems = history.concat(feed);
    const currentIdx = Math.max(0, Math.min(index, currentItems.length - 1));
    const currentCard = currentItems[currentIdx];
    const currentLeftCard = currentItems[currentIdx === 0 ? currentItems.length - 1 : currentIdx - 1];
    const currentRightCard = currentItems[currentIdx === currentItems.length - 1 ? 0 : currentIdx + 1];
    const currentReplacementLeftCard = currentItems.length > 2 ? currentItems[(currentIdx - 2 + currentItems.length) % currentItems.length] : null;
    const currentReplacementRightCard = currentItems.length > 2 ? currentItems[(currentIdx + 2) % currentItems.length] : null;
    const cardsToMeasure = [
      { id: currentLeftCard?.id, ref: leftCardRef },
      { id: currentCard?.id, ref: mainCardRef },
      { id: currentRightCard?.id, ref: rightCardRef },
      { id: currentReplacementLeftCard?.id, ref: replacementLeftCardRef },
      { id: currentReplacementRightCard?.id, ref: replacementRightCardRef }
    ].filter((item) => item.id && item.ref.current);
    if (cardsToMeasure.length === 0) return undefined;

    let frame = 0;
    const px = (value) => {
      const parsed = Number.parseFloat(value);
      return Number.isFinite(parsed) ? parsed : 0;
    };
    const outerHeight = (node) => {
      const styles = window.getComputedStyle(node);
      return node.offsetHeight + px(styles.marginTop) + px(styles.marginBottom);
    };
    const countTagRows = (tags) => {
      const children = Array.from(tags.children);
      if (children.length === 0) return { rows: 0, rowHeight: 0 };
      const previousMaxHeight = tags.style.maxHeight;
      tags.style.maxHeight = 'none';
      const tops = [];
      children.forEach((child) => {
        const top = Math.round(child.offsetTop);
        if (!tops.some((item) => Math.abs(item - top) <= 1)) tops.push(top);
      });
      const rowHeight = Math.max(...children.map((child) => child.offsetHeight));
      tags.style.maxHeight = previousMaxHeight;
      return { rows: tops.length, rowHeight };
    };
    const getFullBioLines = (bio, lineHeight) => {
      const previous = {
        display: bio.style.display,
        maxHeight: bio.style.maxHeight,
        overflow: bio.style.overflow,
        webkitLineClamp: bio.style.webkitLineClamp
      };
      bio.style.display = 'block';
      bio.style.maxHeight = 'none';
      bio.style.overflow = 'visible';
      bio.style.webkitLineClamp = 'unset';
      const lines = Math.max(1, Math.ceil(bio.scrollHeight / lineHeight));
      bio.style.display = previous.display;
      bio.style.maxHeight = previous.maxHeight;
      bio.style.overflow = previous.overflow;
      bio.style.webkitLineClamp = previous.webkitLineClamp;
      return lines;
    };
    const measureCardLayout = (root) => {
      if (!root || root.offsetHeight === 0 || window.getComputedStyle(root).display === 'none') {
        return null;
      }
      const body = root.querySelector('.feed-page__card-body-content');
      const tags = root.querySelector('.feed-page__card-tags');
      const bio = root.querySelector('.feed-page__card-bio');
      const actions = root.querySelector('.feed-page__card-actions');
      const title = body?.querySelector('h2');
      const meta = title?.nextElementSibling;
      if (!body || !tags || !bio || !actions || !title || !meta) return null;

      const tagStyles = window.getComputedStyle(tags);
      const bioStyles = window.getComputedStyle(bio);
      const { rows: possibleTagRows, rowHeight } = countTagRows(tags);
      const rowGap = px(tagStyles.rowGap);
      const tagPaddingBottom = px(tagStyles.paddingBottom);
      const lineHeight = px(bioStyles.lineHeight) || 1;
      const fullBioLines = getFullBioLines(bio, lineHeight);
      const minTagRows = Math.min(2, possibleTagRows);
      const tagHeightForRows = (rows) => {
        if (rows <= 0) return 0;
        return (rowHeight * rows) + (rowGap * Math.max(0, rows - 1)) + tagPaddingBottom;
      };
      const fixedHeight = outerHeight(title) + outerHeight(meta) + outerHeight(actions);
      const linesForRows = (rows) => {
        const remaining = body.clientHeight - fixedHeight - tagHeightForRows(rows);
        return Math.max(1, Math.floor((remaining + 0.5) / lineHeight));
      };

      const targetBioLines = Math.min(3, fullBioLines);
      let nextTagRows = 0;
      let nextDescriptionLines = targetBioLines;

      for (let rows = possibleTagRows; rows >= 0; rows -= 1) {
        const availableLines = linesForRows(rows);
        if (availableLines >= targetBioLines) {
          nextTagRows = rows;
          nextDescriptionLines = Math.min(fullBioLines, availableLines);
          break;
        }
      }

      if (nextTagRows === 0 && linesForRows(0) < targetBioLines) {
        nextDescriptionLines = Math.max(1, linesForRows(0));
      }
      const isMobile = window.innerWidth < 768;
      const tagContentHeight = tagHeightForRows(nextTagRows);
      const bioHeight = nextDescriptionLines * lineHeight;
      const freeSpace = Math.max(0, body.clientHeight - fixedHeight - tagContentHeight - bioHeight);
      
      let topSpace, bottomSpace;
      if (isMobile) {
        // Force margins to exactly 4px on mobile to align with getStaticCardLayout and prevent layout shifting
        topSpace = 4;
        bottomSpace = 4;
      } else {
        topSpace = Math.round((freeSpace / 2) * 100) / 100;
        bottomSpace = Math.round((freeSpace - topSpace) * 100) / 100;
      }
      const topSpaceValue = `${topSpace}px`;
      const bottomSpaceValue = `${bottomSpace}px`;

      return {
        '--feed-visible-tag-rows': nextTagRows,
        '--feed-description-lines': nextDescriptionLines,
        '--feed-tags-center-top': topSpaceValue,
        '--feed-tags-center-bottom': bottomSpaceValue,
        '--feed-description-truncated': fullBioLines > nextDescriptionLines ? 1 : 0
      };
    };
    const recalculate = () => {
      const nextLayouts = {};
      cardsToMeasure.forEach(({ id, ref }) => {
        const layout = measureCardLayout(ref.current);
        if (layout) nextLayouts[id] = layout;
      });
      if (Object.keys(nextLayouts).length === 0) return;
      setCardLayouts((prev) => {
        let changed = false;
        const merged = { ...prev };
        Object.entries(nextLayouts).forEach(([id, layout]) => {
          const old = prev[id];
          const same = old &&
            old['--feed-visible-tag-rows'] === layout['--feed-visible-tag-rows'] &&
            old['--feed-description-lines'] === layout['--feed-description-lines'] &&
            old['--feed-tags-center-top'] === layout['--feed-tags-center-top'] &&
            old['--feed-tags-center-bottom'] === layout['--feed-tags-center-bottom'];
          if (!same) {
            merged[id] = layout;
            changed = true;
          }
        });
        return changed ? merged : prev;
      });
    };
    const schedule = () => {
      window.cancelAnimationFrame(frame);
      frame = window.requestAnimationFrame(recalculate);
    };

    schedule();
    const observer = new ResizeObserver(schedule);
    cardsToMeasure.forEach(({ ref }) => observer.observe(ref.current));
    if (document.fonts?.ready) document.fonts.ready.then(schedule).catch(() => {});
    window.addEventListener('resize', schedule);
    return () => {
      window.cancelAnimationFrame(frame);
      observer.disconnect();
      window.removeEventListener('resize', schedule);
    };
  }, [feed, history, index, cardTransition]);

  if (loading) return <div className="feed-page feed-root">Загрузка...</div>;

  const itemsToShow = history.concat(feed);

  const transitionFromIndex = cardTransition
    ? Math.max(0, Math.min(cardTransition.fromIndex, itemsToShow.length - 1))
    : null;
  const displayIndex = transitionFromIndex ?? index;
  const idx = Math.max(0, Math.min(displayIndex, itemsToShow.length - 1));
  const card = itemsToShow[idx];
  
  // Calculate indices for left and right cards supporting loop
  const leftIdx = idx === 0 ? itemsToShow.length - 1 : idx - 1;
  const rightIdx = idx === itemsToShow.length - 1 ? 0 : idx + 1;
  const replacementLeftIdx = itemsToShow.length > 0 ? (idx - 2 + itemsToShow.length) % itemsToShow.length : 0;
  const replacementRightIdx = itemsToShow.length > 0 ? (idx + 2) % itemsToShow.length : 0;
  
  const leftCard = itemsToShow[leftIdx];
  const rightCard = itemsToShow[rightIdx];
  const replacementLeftCard = itemsToShow.length > 2 ? itemsToShow[replacementLeftIdx] : null;
  const replacementRightCard = itemsToShow.length > 2 ? itemsToShow[replacementRightIdx] : null;

  const leftTags = getTags(leftCard);
  const cardTags = getTags(card);
  const rightTags = getTags(rightCard);
  const renderSideCardPreview = (previewCard) => previewCard && (
    <div className="flex flex-col items-center w-full text-center">
      <div className="w-full relative flex justify-center">
        <div className="w-[200px] h-[140px] rounded-[10px_10px_100px_100px] overflow-hidden relative">
          <img
            src={resolveAvatarThumbUrl(previewCard.avatarUrl, 768, 'cover')}
            style={{ objectPosition: '50% 22%' }}
            className="w-full h-full object-cover"
            alt=""
          />
        </div>
      </div>

      <div className="feed-page__card-body-content px-4 flex flex-col items-start w-full">
        <h2 className="feed-page__card-title text-[20px] font-bold font-tt-norms leading-none text-[#2A2422] mt-2">{getDisplayName(previewCard)}</h2>
        <p className="feed-page__card-meta text-[#1A1A1A] text-[16px] font-medium">
          {previewCard.city || 'Город'}{previewCard.age ? `, ${previewCard.age} лет` : ''}, {previewCard.jobTitle || 'Профессия'}
        </p>

        <div 
          className="feed-page__card-tags flex flex-wrap justify-left gap-1 w-full my-2"
          style={{ display: cardLayouts[previewCard.id]?.['--feed-visible-tag-rows'] === 0 ? 'none' : 'flex' }}
        >
          {(getTags(previewCard) || []).slice(0, MAX_TAGS).map((t, i) => (
            <span key={i} className="border border-[#BDBDBD] font-tt-norms text-[#FF6B35] px-2 py-0.5 rounded-md text-[14px] font-bold bg-white">{t}</span>
          ))}
        </div>

        <div 
          className="feed-page__card-bio-container relative w-full cursor-pointer hover:text-[#FF6B35] transition-colors" 
          onClick={() => navigate(`/user/${previewCard.id}`)}
          style={{ '--feed-description-truncated': cardLayouts[previewCard.id]?.['--feed-description-truncated'] ?? 0 }}
        >
          <p className="feed-page__card-bio text-[#1A1A1A] text-[16px] font-medium font-tt-norms text-left w-full">
            {previewCard.bio || '...'}
          </p>
        </div>

        <div className="feed-page__card-actions feed-page__side-card-actions flex items-center gap-4 justify-center w-full my-2">
          <button className="feed-page__card-action text-[#FF6B35] bg-transparent border-none flex items-center justify-center" type="button" tabIndex="-1">
            <svg className="feed-page__card-icon feed-page__card-icon--profile" viewBox="0 0 42 42" fill="none" xmlns="http://www.w3.org/2000/svg">
              <path d="M20.5283 25.1221C28.8341 25.1221 33.6456 27.6065 36.3779 30.3389C39.1444 33.1056 39.8828 36.2253 39.8828 37.6348C39.8828 38.2846 39.7243 38.6943 39.5459 38.9619C39.3627 39.2368 39.1096 39.4349 38.8213 39.5791C38.5282 39.7256 38.2205 39.805 37.9766 39.8457C37.8574 39.8656 37.7606 39.8744 37.6982 39.8789C37.6673 39.8811 37.645 39.8824 37.6338 39.8828H3.42188C3.41061 39.8824 3.38829 39.8811 3.35742 39.8789C3.29512 39.8744 3.19871 39.8655 3.08008 39.8457C2.83616 39.805 2.52845 39.7256 2.23535 39.5791C1.94684 39.4348 1.69406 39.2369 1.51074 38.9619C1.33232 38.6943 1.17285 38.2848 1.17285 37.6348C1.17285 36.2253 1.91198 33.1056 4.67871 30.3389C7.4111 27.6065 12.2223 25.1221 20.5283 25.1221ZM20.5283 1.17285C22.9393 1.17292 25.2512 2.13114 26.9561 3.83594C28.6609 5.54075 29.619 7.85272 29.6191 10.2637C29.6191 12.6748 28.6609 14.9875 26.9561 16.6924C25.2512 18.3971 22.9392 19.3554 20.5283 19.3555C18.1172 19.3555 15.8045 18.3973 14.0996 16.6924C12.3947 14.9875 11.4375 12.6747 11.4375 10.2637C11.4376 7.8528 12.3949 5.54073 14.0996 3.83594C15.8045 2.13105 18.1172 1.17285 20.5283 1.17285Z" stroke="#FF6B35" strokeWidth="2.34606"/>
            </svg>
          </button>
          <button className="feed-page__card-action text-[#FF6B35] bg-transparent border-none flex items-center justify-center" type="button" tabIndex="-1">
            <svg className="feed-page__card-icon feed-page__card-icon--like feed-page__like-icon" viewBox="0 0 46 42" fill="none" xmlns="http://www.w3.org/2000/svg">
              <path className={`feed-page__like-fill ${likedSet.has(previewCard.id) || previewCard.isLikedByMe ? 'is-filled' : ''}`} d="M22.0508 4.43262C16.3137 -1.21216 6.12312 0.875587 2.49316 7.66113C0.724758 10.9669 0.464632 15.5244 3.3877 21.0449C6.2729 26.4938 12.2556 32.8491 22.874 39.6631C33.4923 32.8498 39.4752 26.4946 42.3604 21.0459C45.2833 15.5256 45.0233 10.968 43.2549 7.66211C39.6248 0.87598 29.4333 -1.21245 23.6963 4.43262L22.874 5.24219L22.0508 4.43262Z" fill="#FF6B35"/>
              <path d="M22.0508 4.43262C16.3137 -1.21216 6.12312 0.875587 2.49316 7.66113C0.724758 10.9669 0.464632 15.5244 3.3877 21.0449C6.2729 26.4938 12.2556 32.8491 22.874 39.6631C33.4923 32.8498 39.4752 26.4946 42.3604 21.0459C45.2833 15.5256 45.0233 10.968 43.2549 7.66211C39.6248 0.87598 29.4333 -1.21245 23.6963 4.43262L22.874 5.24219L22.0508 4.43262Z" fill="none" stroke="#FF6B35" strokeWidth="2.34606"/>
            </svg>
          </button>
          <button className="feed-page__card-action text-[#FF6B35] bg-transparent border-none flex items-center justify-center" type="button" tabIndex="-1">
            <svg className="feed-page__card-icon feed-page__card-icon--dislike" viewBox="0 0 51 42" fill="none" xmlns="http://www.w3.org/2000/svg">
              <path d="M25.5723 4.42773C19.9223 -1.20397 9.8805 0.87019 6.29688 7.65625C4.5494 10.9657 4.29306 15.5283 7.17969 21.0508C10.0269 26.4977 15.929 32.848 26.4004 39.6572C36.8718 32.8487 42.7739 26.4985 45.6211 21.0518C48.5077 15.5295 48.2514 10.9668 46.5039 7.65723C42.9202 0.870738 32.8784 -1.20389 27.2285 4.42773L26.4004 5.25293L25.5723 4.42773Z" stroke="#FF6B35" strokeWidth="2.34606"/>
              <path fillRule="evenodd" clipRule="evenodd" d="M50.7475 2.97149L2.01876 39.4707L0 36.4997L48.7287 0.000457764L50.7475 2.97149Z" fill="#FF6B35"/>
            </svg>
          </button>
        </div>
      </div>
    </div>
  );
  
  const showEmptyScreen = !loading && itemsToShow.length === 0;

  // `itemsToShow` now always contains at least demo items, so `card` should exist.

  return (
    <div className="feed-page bg-[#FFF8F5] min-h-screen flex flex-col font-tt-norms text-[#1A1A1A] overflow-hidden">
      <Header activeHref="/feed" authenticated />
      <main className="feed-page__main flex-grow mx-auto">
        {/* Back Button */}
        <div className="feed-page__back">
          <button onClick={() => navigate(-1)} className="feed-page__back-button">
            <svg viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg">
              <path d="M19 12H5M5 12L12 19M5 12L12 5" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"/>
            </svg>
            Назад
          </button>
        </div>

        <div className="feed-page__shell w-full relative mx-auto">
        {finished || showEmptyScreen ? (
          <div className="feed-page__empty w-full flex flex-col h-full relative">
             
             <div className="feed-page__empty-content flex flex-col items-center justify-center flex-grow text-center">
                 <h2 className="text-[32px] font-bold mb-4 text-[#1A1A1A] font-tt-norms leading-tight">К сожалению, сейчас мы не нашли подходящих анкет</h2>
                 <p className="text-[20px] font-medium text-[#1A1A1A] font-tt-norms">Загляни сюда чуть позже — анкеты обновляются каждый день</p>
             </div>
          </div>
        ) : (
          <div 
            className="feed-page__carousel relative w-full min-h-[60vh] flex items-center justify-center touch-pan-y"
            onTouchStart={onTouchStart}
            onTouchMove={onTouchMove}
            onTouchEnd={onTouchEnd}
          >
             
             {cardTransition?.direction === 'prev' && replacementLeftCard && (
               <div
                  key={`replacement-left-${replacementLeftCard.id}-${cardTransition.runId}`}
                  ref={replacementLeftCardRef}
                  className="feed-page__side-card feed-page__side-card--left feed-page__side-card--replacement hidden md:block absolute left-1/2 ml-[-275px] top-1/2 -translate-y-1/2 w-1/4 bg-white rounded-md shadow-2xl z-10"
                  style={cardLayouts[replacementLeftCard.id] || getStaticCardLayout(replacementLeftCard)}
               >
                  {renderSideCardPreview(replacementLeftCard)}
               </div>
             )}

             {cardTransition?.direction === 'next' && replacementRightCard && (
               <div
                  key={`replacement-right-${replacementRightCard.id}-${cardTransition.runId}`}
                  ref={replacementRightCardRef}
                  className="feed-page__side-card feed-page__side-card--right feed-page__side-card--replacement hidden md:block absolute left-1/2 ml-0 top-1/2 -translate-y-1/2 w-1/4 bg-white rounded-md shadow-2xl z-10"
                  style={cardLayouts[replacementRightCard.id] || getStaticCardLayout(replacementRightCard)}
               >
                  {renderSideCardPreview(replacementRightCard)}
               </div>
             )}

             {/* Left Card (Hidden on Mobile) */}
             <div 
                key={`left-${leftCard?.id || 'empty'}-${cardTransition?.runId || 0}`}
                ref={leftCardRef}
                onClick={prev}
                className={`feed-page__side-card feed-page__side-card--left hidden md:block absolute left-1/2 ml-[-275px] top-1/2 -translate-y-1/2 w-1/4 bg-white rounded-md shadow-2xl transition-all duration-300 cursor-pointer z-10 ${cardTransition?.direction === 'prev' ? 'is-feed-card-entering' : ''} ${(!leftCard || (itemsToShow.length <= 1) || (index === 0 && cardTransition?.direction !== 'prev')) ? 'hidden' : ''}`}
                style={leftCard ? (cardLayouts[leftCard.id] || getStaticCardLayout(leftCard)) : defaultCardLayout}
             >
                {leftCard && (
                    <div className="flex flex-col items-center w-full  text-center">
                         {/* Photo container - U-shape */}
                        <div className=" w-full relative flex justify-center ">
                             <div className=" w-[200px] h-[140px] rounded-[10px_10px_100px_100px] overflow-hidden relative ">
                                <img src={resolveAvatarThumbUrl(leftCard.avatarUrl, 768, 'cover')} style={{ objectPosition: '50% 22%' }} className="w-full h-full object-cover" alt="" />
                             </div>
                        </div>
                        
                        <div className="feed-page__card-body-content px-4 flex flex-col items-start w-full ">
                            <h2 className="feed-page__card-title text-[20px] font-bold font-tt-norms leading-none text-[#2A2422] mt-2">{getDisplayName(leftCard)}</h2>
                             <p className="feed-page__card-meta text-[#1A1A1A] text-[16px] font-medium">
                                {leftCard.city || 'Город'}{leftCard.age ? `, ${leftCard.age} лет` : ''}, {leftCard.jobTitle || 'Профессия'}
                            </p>
                            
                            <div 
                              className="feed-page__card-tags flex flex-wrap justify-left gap-1 w-full  my-2 "
                              style={{ display: cardLayouts[leftCard.id]?.['--feed-visible-tag-rows'] === 0 ? 'none' : 'flex' }}
                            >
                                {(getTags(leftCard) || []).slice(0, MAX_TAGS).map((t, i) => (
                                    <span key={i} className="border border-[#BDBDBD] font-tt-norms text-[#FF6B35] px-2 py-0.5 rounded-md text-[14px] font-bold bg-white">{t}</span>
                                ))}
                            </div>
                            
                            <div 
                              className="feed-page__card-bio-container relative w-full cursor-pointer hover:text-[#FF6B35] transition-colors" 
                              onClick={(e) => { e.stopPropagation(); navigate(`/user/${leftCard.id}`); }}
                              style={{ '--feed-description-truncated': cardLayouts[leftCard.id]?.['--feed-description-truncated'] ?? 0 }}
                            >
                                <p className="feed-page__card-bio text-[#1A1A1A] text-[16px] font-medium font-tt-norms text-left w-full ">
                                    {leftCard.bio || '...'}
                                </p>
                            </div>

                            {/* Buttons */}
                            <div className="feed-page__card-actions feed-page__side-card-actions flex items-center gap-4 justify-center w-full my-2">
                                <button 
                                    className="feed-page__card-action text-[#FF6B35] hover:scale-110 transition bg-transparent border-none cursor-pointer flex items-center justify-center" 
                                    onClick={(e) => { e.stopPropagation(); navigate(`/user/${leftCard.id}`); }}
                                    title="Профиль"
                                >
                                    <svg className="feed-page__card-icon feed-page__card-icon--profile" viewBox="0 0 41 41" fill="none" xmlns="http://www.w3.org/2000/svg">
                                        <path d="M20.3438 24.8965C28.5748 24.8965 33.343 27.3577 36.0508 30.0654C38.7924 32.807 39.5243 35.8989 39.5244 37.2959C39.5244 37.9401 39.3663 38.3461 39.1895 38.6113C39.0078 38.8838 38.7576 39.0807 38.4717 39.2236C38.1813 39.3688 37.8764 39.447 37.6348 39.4873C37.5169 39.5069 37.4211 39.5161 37.3594 39.5205C37.3288 39.5227 37.3071 39.524 37.2959 39.5244H3.3916C3.38052 39.524 3.35862 39.5227 3.32812 39.5205C3.26632 39.5161 3.16987 39.507 3.05176 39.4873C2.81005 39.447 2.50525 39.3688 2.21484 39.2236C1.92899 39.0807 1.67871 38.8838 1.49707 38.6113C1.32031 38.3461 1.16211 37.9399 1.16211 37.2959C1.16227 35.8989 1.89514 32.807 4.63672 30.0654C7.34459 27.3577 12.1128 24.8965 20.3438 24.8965ZM20.3438 1.16211C22.7329 1.16218 25.0244 2.11146 26.7139 3.80078C28.4034 5.49034 29.3525 7.78247 29.3525 10.1719C29.3525 12.5612 28.4034 14.8525 26.7139 16.542C25.0244 18.2315 22.7331 19.1806 20.3438 19.1807C17.9543 19.1807 15.6622 18.2316 13.9727 16.542C12.2833 14.8525 11.334 12.5611 11.334 10.1719C11.334 7.78247 12.2831 5.49034 13.9727 3.80078C15.6622 2.11126 17.9544 1.16211 20.3438 1.16211Z" stroke="#FF6B35" strokeWidth="2.32497"/>
                                    </svg>
                                </button>
                                
                                <button 
                                    className={`feed-page__card-action feed-page__like-button text-[#FF6B35] bg-transparent border-none cursor-pointer flex items-center justify-center p-1 ${
                                      likeAnimations[leftCard.id] ? `is-${likeAnimations[leftCard.id]}` : ''
                                    }`}
                                    onClick={(e)=> { e.stopPropagation(); toggleLike(leftCard.id); }}
                                    onAnimationEnd={() => {
                                      setLikeAnimations((prev) => {
                                        if (!prev[leftCard.id]) return prev;
                                        const next = { ...prev };
                                        delete next[leftCard.id];
                                        return next;
                                      });
                                    }}
                                    title="Лайк"
                                >
                                    <svg className="feed-page__card-icon feed-page__card-icon--like feed-page__like-icon" viewBox="0 0 46 41" fill="none" xmlns="http://www.w3.org/2000/svg">
                                        <path
                                          className={`feed-page__like-fill ${likedSet.has(leftCard.id) || leftCard.isLikedByMe ? 'is-filled' : ''}`}
                                          d="M21.8525 4.39258C16.1671 -1.20182 6.06707 0.868066 2.46973 7.59277C0.717406 10.8688 0.459659 15.3857 3.35645 20.8564C6.21577 26.2562 12.1453 32.5531 22.668 39.3057C33.1903 32.5539 39.1193 26.257 41.9785 20.8574C44.8753 15.3868 44.6176 10.87 42.8652 7.59375C39.2678 0.868621 29.1678 -1.20174 23.4824 4.39258L22.668 5.19531L21.8525 4.39258Z"
                                          fill="#FF6B35"
                                        />
                                        <path d="M21.8525 4.39258C16.1671 -1.20182 6.06707 0.868066 2.46973 7.59277C0.717406 10.8688 0.459659 15.3857 3.35645 20.8564C6.21577 26.2562 12.1453 32.5531 22.668 39.3057C33.1903 32.5539 39.1193 26.257 41.9785 20.8574C44.8753 15.3868 44.6176 10.87 42.8652 7.59375C39.2678 0.868621 29.1678 -1.20174 23.4824 4.39258L22.668 5.19531L21.8525 4.39258Z" fill="none" stroke="#FF6B35" strokeWidth="2.32497"/>
                                    </svg>
                                </button>

                                <button 
                                    className="feed-page__card-action text-[#FF6B35] hover:scale-110 transition bg-transparent border-none cursor-pointer flex items-center justify-center" 
                                    onClick={(e) => { e.stopPropagation(); markNotInterested(leftCard.id); }}
                                    title="Не интересно"
                                >
                                    <svg className="feed-page__card-icon feed-page__card-icon--dislike" viewBox="0 0 51 41" fill="none" xmlns="http://www.w3.org/2000/svg">
                                        <path d="M25.3428 4.3877C19.7436 -1.19337 9.79164 0.86187 6.24023 7.58691C4.5083 10.8666 4.2545 15.3883 7.11523 20.8613C9.93683 26.2593 15.7858 32.5528 26.1631 39.3008C36.5403 32.5535 42.3894 26.2601 45.2109 20.8623C48.0715 15.3896 47.8178 10.8677 46.0859 7.58789C42.5345 0.862422 32.5825 -1.19329 26.9834 4.3877L26.1631 5.20605L25.3428 4.3877Z" stroke="#FF6B35" strokeWidth="2.32497"/>
                                        <path fillRule="evenodd" clipRule="evenodd" d="M50.2912 2.94469L2.00061 39.1157L0 36.1714L48.2906 0.00037384L50.2912 2.94469Z" fill="#FF6B35"/>
                                    </svg>
                                </button>
                            </div>
                        </div>
                    </div>
                )}
             </div>

             {/* Right Card (Hidden on Mobile) */}
             <div 
                key={`right-${rightCard?.id || 'empty'}-${cardTransition?.runId || 0}`}
                ref={rightCardRef}
                onClick={next}
                className={`feed-page__side-card feed-page__side-card--right hidden md:block absolute left-1/2 ml-0 top-1/2 -translate-y-1/2 w-1/4 bg-white rounded-md shadow-2xl transition-all duration-300 cursor-pointer z-10 ${cardTransition?.direction === 'next' ? 'is-feed-card-entering' : ''} ${!rightCard && itemsToShow.length <= 1 ? 'hidden' : ''}`}
                style={rightCard ? (cardLayouts[rightCard.id] || getStaticCardLayout(rightCard)) : defaultCardLayout}
             >
                {rightCard && (
                    <div className="flex flex-col items-center w-full  text-center">
                         {/* Photo container - U-shape */}
                        <div className=" w-full relative flex justify-center ">
                             <div className=" w-[200px] h-[140px] rounded-[10px_10px_100px_100px] overflow-hidden relative ">
                                <img src={resolveAvatarThumbUrl(rightCard.avatarUrl, 768, 'cover')} style={{ objectPosition: '50% 22%' }} className="w-full h-full object-cover" alt="" />
                             </div>
                        </div>
                        
                        <div className="feed-page__card-body-content px-4 flex flex-col items-start w-full ">
                            <h2 className="feed-page__card-title text-[20px] font-bold font-tt-norms leading-none text-[#2A2422] mt-2">{getDisplayName(rightCard)}</h2>
                             <p className="feed-page__card-meta text-[#1A1A1A] text-[16px] font-medium">
                                {rightCard.city || 'Город'}{rightCard.age ? `, ${rightCard.age} лет` : ''}, {rightCard.jobTitle || 'Профессия'}
                            </p>
                            
                            <div 
                              className="feed-page__card-tags flex flex-wrap justify-left gap-1 w-full  my-2 "
                              style={{ display: cardLayouts[rightCard.id]?.['--feed-visible-tag-rows'] === 0 ? 'none' : 'flex' }}
                            >
                                {(getTags(rightCard) || []).slice(0, MAX_TAGS).map((t, i) => (
                                    <span key={i} className="border border-[#BDBDBD] font-tt-norms text-[#FF6B35] px-2 py-0.5 rounded-md text-[14px] font-bold bg-white">{t}</span>
                                ))}
                            </div>
                            
                            <div 
                              className="feed-page__card-bio-container relative w-full cursor-pointer hover:text-[#FF6B35] transition-colors" 
                              onClick={(e) => { e.stopPropagation(); navigate(`/user/${rightCard.id}`); }}
                              style={{ '--feed-description-truncated': cardLayouts[rightCard.id]?.['--feed-description-truncated'] ?? 0 }}
                            >
                                <p className="feed-page__card-bio text-[#1A1A1A] text-[16px] font-medium font-tt-norms text-left w-full ">
                                    {rightCard.bio || '...'}
                                </p>
                            </div>

                            {/* Buttons */}
                            <div className="feed-page__card-actions feed-page__side-card-actions flex items-center gap-4 justify-center w-full my-2">
                                <button 
                                    className="feed-page__card-action text-[#FF6B35] hover:scale-110 transition bg-transparent border-none cursor-pointer flex items-center justify-center" 
                                    onClick={(e) => { e.stopPropagation(); navigate(`/user/${rightCard.id}`); }}
                                    title="Профиль"
                                >
                                    <svg className="feed-page__card-icon feed-page__card-icon--profile" viewBox="0 0 41 41" fill="none" xmlns="http://www.w3.org/2000/svg">
                                        <path d="M20.3438 24.8965C28.5748 24.8965 33.343 27.3577 36.0508 30.0654C38.7924 32.807 39.5243 35.8989 39.5244 37.2959C39.5244 37.9401 39.3663 38.3461 39.1895 38.6113C39.0078 38.8838 38.7576 39.0807 38.4717 39.2236C38.1813 39.3688 37.8764 39.447 37.6348 39.4873C37.5169 39.5069 37.4211 39.5161 37.3594 39.5205C37.3288 39.5227 37.3071 39.524 37.2959 39.5244H3.3916C3.38052 39.524 3.35862 39.5227 3.32812 39.5205C3.26632 39.5161 3.16987 39.507 3.05176 39.4873C2.81005 39.447 2.50525 39.3688 2.21484 39.2236C1.92899 39.0807 1.67871 38.8838 1.49707 38.6113C1.32031 38.3461 1.16211 37.9399 1.16211 37.2959C1.16227 35.8989 1.89514 32.807 4.63672 30.0654C7.34459 27.3577 12.1128 24.8965 20.3438 24.8965ZM20.3438 1.16211C22.7329 1.16218 25.0244 2.11146 26.7139 3.80078C28.4034 5.49034 29.3525 7.78247 29.3525 10.1719C29.3525 12.5612 28.4034 14.8525 26.7139 16.542C25.0244 18.2315 22.7331 19.1806 20.3438 19.1807C17.9543 19.1807 15.6622 18.2316 13.9727 16.542C12.2833 14.8525 11.334 12.5611 11.334 10.1719C11.334 7.78247 12.2831 5.49034 13.9727 3.80078C15.6622 2.11126 17.9544 1.16211 20.3438 1.16211Z" stroke="#FF6B35" strokeWidth="2.32497"/>
                                    </svg>
                                </button>
                                
                                <button 
                                    className={`feed-page__card-action feed-page__like-button text-[#FF6B35] bg-transparent border-none cursor-pointer flex items-center justify-center p-1 ${
                                      likeAnimations[rightCard.id] ? `is-${likeAnimations[rightCard.id]}` : ''
                                    }`}
                                    onClick={(e)=> { e.stopPropagation(); toggleLike(rightCard.id); }}
                                    onAnimationEnd={() => {
                                      setLikeAnimations((prev) => {
                                        if (!prev[rightCard.id]) return prev;
                                        const next = { ...prev };
                                        delete next[rightCard.id];
                                        return next;
                                      });
                                    }}
                                    title="Лайк"
                                >
                                    <svg className="feed-page__card-icon feed-page__card-icon--like feed-page__like-icon" viewBox="0 0 46 41" fill="none" xmlns="http://www.w3.org/2000/svg">
                                        <path
                                          className={`feed-page__like-fill ${likedSet.has(rightCard.id) || rightCard.isLikedByMe ? 'is-filled' : ''}`}
                                          d="M21.8525 4.39258C16.1671 -1.20182 6.06707 0.868066 2.46973 7.59277C0.717406 10.8688 0.459659 15.3857 3.35645 20.8564C6.21577 26.2562 12.1453 32.5531 22.668 39.3057C33.1903 32.5539 39.1193 26.257 41.9785 20.8574C44.8753 15.3868 44.6176 10.87 42.8652 7.59375C39.2678 0.868621 29.1678 -1.20174 23.4824 4.39258L22.668 5.19531L21.8525 4.39258Z"
                                          fill="#FF6B35"
                                        />
                                        <path d="M21.8525 4.39258C16.1671 -1.20182 6.06707 0.868066 2.46973 7.59277C0.717406 10.8688 0.459659 15.3857 3.35645 20.8564C6.21577 26.2562 12.1453 32.5531 22.668 39.3057C33.1903 32.5539 39.1193 26.257 41.9785 20.8574C44.8753 15.3868 44.6176 10.87 42.8652 7.59375C39.2678 0.868621 29.1678 -1.20174 23.4824 4.39258L22.668 5.19531L21.8525 4.39258Z" fill="none" stroke="#FF6B35" strokeWidth="2.32497"/>
                                    </svg>
                                </button>

                                <button 
                                    className="feed-page__card-action text-[#FF6B35] hover:scale-110 transition bg-transparent border-none cursor-pointer flex items-center justify-center" 
                                    onClick={(e) => { e.stopPropagation(); markNotInterested(rightCard.id); }}
                                    title="Не интересно"
                                >
                                    <svg className="feed-page__card-icon feed-page__card-icon--dislike" viewBox="0 0 51 41" fill="none" xmlns="http://www.w3.org/2000/svg">
                                        <path d="M25.3428 4.3877C19.7436 -1.19337 9.79164 0.86187 6.24023 7.58691C4.5083 10.8666 4.2545 15.3883 7.11523 20.8613C9.93683 26.2593 15.7858 32.5528 26.1631 39.3008C36.5403 32.5535 42.3894 26.2601 45.2109 20.8623C48.0715 15.3896 47.8178 10.8677 46.0859 7.58789C42.5345 0.862422 32.5825 -1.19329 26.9834 4.3877L26.1631 5.20605L25.3428 4.3877Z" stroke="#FF6B35" strokeWidth="2.32497"/>
                                        <path fillRule="evenodd" clipRule="evenodd" d="M50.2912 2.94469L2.00061 39.1157L0 36.1714L48.2906 0.00037384L50.2912 2.94469Z" fill="#FF6B35"/>
                                    </svg>
                                </button>
                            </div>
                        </div>
                    </div>
                )}
             </div>

             {/* Main Center Card */}
             {card && (
                 <div
                    key={`main-${card.id}-${cardTransition?.runId || 0}`}
                    ref={mainCardRef}
                    className={`feed-page__main-card relative z-20 w-[85%] max-w-[340px] md:w-1/4 bg-white rounded-[20px] shadow-2xl text-center flex flex-col items-center transition-all bg-opacity-100 min-h-[480px] pb-6 ${cardTransition ? 'is-feed-card-exiting' : ''} ${cardTransition?.direction === 'next' ? 'is-feed-card-exiting-left' : ''} ${cardTransition?.direction === 'prev' ? 'is-feed-card-exiting-right' : ''}`}
                    style={card ? (cardLayouts[card.id] || getStaticCardLayout(card)) : defaultCardLayout}
                 >
                    
                    {/* Top Image Section - U-shape */}
                    <div className=" w-full relative flex justify-center ">
                         <div className=" w-[200px] h-[140px] rounded-[10px_10px_100px_100px] overflow-hidden relative ">
                             <img 
                                src={resolveAvatarThumbUrl(card.avatarUrl, 768, 'cover')} 
                                onError={withAvatarFallback()} 
                                alt={card.firstName} 
                                style={{ objectPosition: '50% 22%' }}
                                className="w-full h-full object-cover cursor-pointer" 
                                onClick={() => navigate(`/user/${card.id}`)}
                            />
                         </div>
                    </div>

                    <div className="feed-page__card-body-content feed-page__main-card-body px-4 flex flex-col items-start  w-full ">
                        <h2 className="feed-page__card-title text-[20px] font-bold font-tt-norms leading-none text-[#2A2422] mt-2">
                            {getDisplayName(card)}
                        </h2>
                        <p className="feed-page__card-meta text-[#1A1A1A] text-[16px] font-medium">
                            {card.city || 'Город не указан'}{card.age ? `, ${card.age} лет` : ''}, {card.jobTitle || 'Профессия'}
                        </p>

                        {/* Tags */}
                        <div 
                          className="feed-page__card-tags feed-page__main-card-tags flex flex-wrap justify-left gap-1 w-full  my-2 "
                          style={{ display: cardLayouts[card.id]?.['--feed-visible-tag-rows'] === 0 ? 'none' : 'flex' }}
                        >
                            {cardTags.map((t, i) => (
                                <span key={i} className="border border-[#BDBDBD] font-tt-norms text-[#FF6B35] px-2 py-0.5 rounded-md text-[14px] font-bold bg-white">
                                    {t}
                                </span>
                            ))}
                        </div>

                        {/* Bio */}
                        <div 
                          className="feed-page__card-bio-container relative w-full cursor-pointer hover:text-[#FF6B35] transition-colors" 
                          onClick={() => navigate(`/user/${card.id}`)}
                          style={{ '--feed-description-truncated': cardLayouts[card.id]?.['--feed-description-truncated'] ?? 0 }}
                        >
                            <p className="feed-page__card-bio feed-page__main-card-bio text-[#1A1A1A] text-[16px] font-medium font-tt-norms text-left w-full ">
                                {card.bio}
                            </p>
                        </div>

                        {/* Buttons */}
                        <div className="feed-page__card-actions flex items-center gap-4 justify-center w-full my-2">
                            <button 
                                className="feed-page__card-action text-[#FF6B35] hover:scale-110 transition bg-transparent border-none cursor-pointer flex items-center justify-center" 
                                onClick={() => navigate(`/user/${card.id}`)}
                                title="Профиль"
                            >
                                <svg className="feed-page__card-icon feed-page__card-icon--profile" viewBox="0 0 42 42" fill="none" xmlns="http://www.w3.org/2000/svg">
                                    <path d="M20.5283 25.1221C28.8341 25.1221 33.6456 27.6065 36.3779 30.3389C39.1444 33.1056 39.8828 36.2253 39.8828 37.6348C39.8828 38.2846 39.7243 38.6943 39.5459 38.9619C39.3627 39.2368 39.1096 39.4349 38.8213 39.5791C38.5282 39.7256 38.2205 39.805 37.9766 39.8457C37.8574 39.8656 37.7606 39.8744 37.6982 39.8789C37.6673 39.8811 37.645 39.8824 37.6338 39.8828H3.42188C3.41061 39.8824 3.38829 39.8811 3.35742 39.8789C3.29512 39.8744 3.19871 39.8655 3.08008 39.8457C2.83616 39.805 2.52845 39.7256 2.23535 39.5791C1.94684 39.4348 1.69406 39.2369 1.51074 38.9619C1.33232 38.6943 1.17285 38.2848 1.17285 37.6348C1.17285 36.2253 1.91198 33.1056 4.67871 30.3389C7.4111 27.6065 12.2223 25.1221 20.5283 25.1221ZM20.5283 1.17285C22.9393 1.17292 25.2512 2.13114 26.9561 3.83594C28.6609 5.54075 29.619 7.85272 29.6191 10.2637C29.6191 12.6748 28.6609 14.9875 26.9561 16.6924C25.2512 18.3971 22.9392 19.3554 20.5283 19.3555C18.1172 19.3555 15.8045 18.3973 14.0996 16.6924C12.3947 14.9875 11.4375 12.6747 11.4375 10.2637C11.4376 7.8528 12.3949 5.54073 14.0996 3.83594C15.8045 2.13105 18.1172 1.17285 20.5283 1.17285Z" stroke="#FF6B35" strokeWidth="2.34606"/>
                                </svg>

                            </button>
                            
                            <button 
                                className={`feed-page__card-action feed-page__like-button text-[#FF6B35] bg-transparent border-none cursor-pointer flex items-center justify-center p-1 ${
                                  likeAnimations[card.id] ? `is-${likeAnimations[card.id]}` : ''
                                }`}
                                onClick={()=> toggleLike(card.id)}
                                onAnimationEnd={() => {
                                  setLikeAnimations((prev) => {
                                    if (!prev[card.id]) return prev;
                                    const next = { ...prev };
                                    delete next[card.id];
                                    return next;
                                  });
                                }}
                                title="Лайк"
                            >
                                <svg className="feed-page__card-icon feed-page__card-icon--like feed-page__like-icon" viewBox="0 0 46 42" fill="none" xmlns="http://www.w3.org/2000/svg">
                                    <path
                                      className={`feed-page__like-fill ${likedSet.has(card.id) || card.isLikedByMe ? 'is-filled' : ''}`}
                                      d="M22.0508 4.43262C16.3137 -1.21216 6.12312 0.875587 2.49316 7.66113C0.724758 10.9669 0.464632 15.5244 3.3877 21.0449C6.2729 26.4938 12.2556 32.8491 22.874 39.6631C33.4923 32.8498 39.4752 26.4946 42.3604 21.0459C45.2833 15.5256 45.0233 10.968 43.2549 7.66211C39.6248 0.87598 29.4333 -1.21245 23.6963 4.43262L22.874 5.24219L22.0508 4.43262Z"
                                      fill="#FF6B35"
                                    />
                                    <path d="M22.0508 4.43262C16.3137 -1.21216 6.12312 0.875587 2.49316 7.66113C0.724758 10.9669 0.464632 15.5244 3.3877 21.0449C6.2729 26.4938 12.2556 32.8491 22.874 39.6631C33.4923 32.8498 39.4752 26.4946 42.3604 21.0459C45.2833 15.5256 45.0233 10.968 43.2549 7.66211C39.6248 0.87598 29.4333 -1.21245 23.6963 4.43262L22.874 5.24219L22.0508 4.43262Z" fill="none" stroke="#FF6B35" strokeWidth="2.34606"/>
                                </svg>
                            </button>

                            <button 
                                className="feed-page__card-action text-[#FF6B35] hover:scale-110 transition bg-transparent border-none cursor-pointer flex items-center justify-center" 
                                onClick={() => markNotInterested(card.id)}
                                title="Не интересно"
                            >
                                
                                    <svg className="feed-page__card-icon feed-page__card-icon--dislike" viewBox="0 0 51 42" fill="none" xmlns="http://www.w3.org/2000/svg">
                                        <path d="M25.5723 4.42773C19.9223 -1.20397 9.8805 0.87019 6.29688 7.65625C4.5494 10.9657 4.29306 15.5283 7.17969 21.0508C10.0269 26.4977 15.929 32.848 26.4004 39.6572C36.8718 32.8487 42.7739 26.4985 45.6211 21.0518C48.5077 15.5295 48.2514 10.9668 46.5039 7.65723C42.9202 0.870738 32.8784 -1.20389 27.2285 4.42773L26.4004 5.25293L25.5723 4.42773Z" stroke="#FF6B35" strokeWidth="2.34606"/>
                                        <path fillRule="evenodd" clipRule="evenodd" d="M50.7475 2.97149L2.01876 39.4707L0 36.4997L48.7287 0.000457764L50.7475 2.97149Z" fill="#FF6B35"/>
                                    </svg>
                            </button>
                        </div>
                    </div>
                 </div>
             )}

             {/* Navigation Arrows - Hidden on mobile, shown on desktop */}
             {itemsToShow.length > 1 && index > 0 && (
                <button 
                    onClick={prev} 
                    disabled={isAnimating}
                    className="feed-page__arrow feed-page__arrow--prev hidden md:flex absolute text-white md:left-[100px] lg:left-[210px] top-1/2 -translate-y-1/2 w-[44px] h-[44px] bg-[#FF6B35] rounded-full text-white items-center justify-center shadow-lg hover:bg-[#e55a2b] transition z-50 cursor-pointer border-none opacity-80 md:opacity-100"
                >
                    <svg viewBox="0 0 46 46" fill="none" xmlns="http://www.w3.org/2000/svg">
                        <path d="M22.5205 6.76801e-05C16.5477 6.74191e-05 10.8196 2.37275 6.59616 6.59616C2.37275 10.8196 6.991e-05 16.5477 6.9649e-05 22.5205C6.93879e-05 28.4933 2.37275 34.2215 6.59616 38.4449C10.8196 42.6683 16.5477 45.041 22.5205 45.041C28.4933 45.041 34.2215 42.6683 38.4449 38.4449C42.6683 34.2215 45.041 28.4933 45.041 22.5205C45.041 16.5477 42.6683 10.8196 38.4449 6.59616C34.2215 2.37275 28.4933 6.79412e-05 22.5205 6.76801e-05ZM32.3733 21.113C32.7466 21.113 33.1046 21.2613 33.3685 21.5253C33.6325 21.7892 33.7808 22.1472 33.7808 22.5205C33.7808 22.8938 33.6325 23.2519 33.3685 23.5158C33.1046 23.7798 32.7466 23.9281 32.3732 23.9281L16.0656 23.9281L22.1095 29.9692C22.3738 30.2335 22.5223 30.5919 22.5223 30.9657C22.5223 31.3395 22.3738 31.698 22.1095 31.9622C21.8452 32.2265 21.4868 32.375 21.113 32.375C20.7392 32.375 20.3808 32.2265 20.1165 31.9622L11.6713 23.5171C11.5402 23.3863 11.4362 23.231 11.3653 23.06C11.2943 22.889 11.2578 22.7057 11.2578 22.5205C11.2578 22.3354 11.2943 22.1521 11.3653 21.9811C11.4362 21.8101 11.5402 21.6548 11.6713 21.524L20.1165 13.0788C20.3808 12.8145 20.7392 12.6661 21.113 12.6661C21.4868 12.6661 21.8452 12.8145 22.1095 13.0788C22.3738 13.3431 22.5223 13.7016 22.5223 14.0754C22.5223 14.4491 22.3738 14.8076 22.1095 15.0719L16.0656 21.113L32.3733 21.113Z" fill="#FF6B35"/>
                    </svg>
                </button>
             )}
             
             <button 
                onClick={next} 
                disabled={isAnimating}
                className="feed-page__arrow feed-page__arrow--next hidden md:flex absolute right-2 md:right-[100px] lg:right-[210px] top-1/2 -translate-y-1/2 w-[44px] h-[44px] bg-[#FF6B35] rounded-full text-white items-center justify-center shadow-lg hover:bg-[#e55a2b] transition z-50 cursor-pointer border-none opacity-80 md:opacity-100"
             >
                <svg viewBox="0 0 46 46" fill="none" xmlns="http://www.w3.org/2000/svg">
                    <path d="M22.5205 6.76801e-05C28.4933 6.74191e-05 34.2214 2.37275 38.4449 6.59616C42.6683 10.8196 45.0409 16.5477 45.0409 22.5205C45.0409 28.4933 42.6683 34.2215 38.4449 38.4449C34.2214 42.6683 28.4933 45.041 22.5205 45.041C16.5477 45.041 10.8195 42.6683 6.5961 38.4449C2.37269 34.2215 1.24548e-06 28.4933 9.84402e-07 22.5205C7.23323e-07 16.5477 2.37269 10.8196 6.59609 6.59616C10.8195 2.37275 16.5477 6.79412e-05 22.5205 6.76801e-05ZM12.6678 21.113C12.2945 21.113 11.9365 21.2613 11.6725 21.5253C11.4085 21.7892 11.2602 22.1472 11.2602 22.5205C11.2602 22.8938 11.4085 23.2519 11.6725 23.5158C11.9365 23.7798 12.2945 23.9281 12.6678 23.9281L28.9754 23.9281L22.9315 29.9692C22.6672 30.2335 22.5187 30.5919 22.5187 30.9657C22.5187 31.3395 22.6672 31.698 22.9315 31.9622C23.1958 32.2265 23.5542 32.375 23.928 32.375C24.3018 32.375 24.6602 32.2265 24.9245 31.9622L33.3697 23.5171C33.5008 23.3863 33.6048 23.231 33.6757 23.06C33.7467 22.889 33.7832 22.7057 33.7832 22.5205C33.7832 22.3354 33.7467 22.1521 33.6757 21.9811C33.6048 21.8101 33.5008 21.6548 33.3697 21.524L24.9245 13.0788C24.6602 12.8145 24.3018 12.6661 23.928 12.6661C23.5542 12.6661 23.1958 12.8145 22.9315 13.0788C22.6672 13.3431 22.5187 13.7016 22.5187 14.0754C22.5187 14.4491 22.6672 14.8076 22.9315 15.0719L28.9754 21.113L12.6678 21.113Z" fill="#FF6B35"/>
                </svg>
             </button>
          </div>
        )}
        </div>
      </main>
      <Footer/>
    </div>
  );
}
