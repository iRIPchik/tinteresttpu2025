import React, {useEffect, useState} from 'react';
import Header from '../../components/Header';
import Footer from '../../components/Footer';
import 'bootstrap-icons/font/bootstrap-icons.css';
import { primeFeedData, getMatchSessionId, setMatchSessionId } from '../../utils/feedPrefetch';
import Header_Feed from '../../components/Header_Feed';
import { useNavigate } from 'react-router-dom';
import { resolveAvatarThumbUrl, withAvatarFallback } from '../../utils/avatar';
import { API_BASE } from '../../config';

const uniqueById = (items) => {
  if (!Array.isArray(items) || items.length === 0) return [];
  const seen = new Set();
  const out = [];
  for (const item of items) {
    const id = item?.id;
    if (!id || seen.has(id)) continue;
    seen.add(id);
    out.push(item);
  }
  return out;
};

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
  const [feed, setFeed] = useState([]); // fresh cards from server
  const [history, setHistory] = useState([]); // previously viewed (oldest first)
  const [historyOffset, setHistoryOffset] = useState(0);
  const FEED_FETCH = 18;
  const FEED_LOW_WATER = 5;
  const MAX_TAGS = 5;
  const HISTORY_FETCH = 10;
  const [viewedSet, setViewedSet] = useState(() => new Set());
  const [likedSet, setLikedSet] = useState(() => new Set(JSON.parse(localStorage.getItem('liked_candidates') || '[]')));
  const [isFetching, setIsFetching] = useState(false);
  const [likeAnimatingId, setLikeAnimatingId] = useState(null);
  const [loading, setLoading] = useState(true);
  const [index, setIndex] = useState(0);
  const [finished, setFinished] = useState(false);
  const [isAnimating, setIsAnimating] = useState(false);
  const [animDirection, setAnimDirection] = useState(null); // 'left' or 'right'
  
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
        setLoading(false);
        return;
      }
      try{
        const data = await primeFeedData();
        if (!active) return;
        if (!data){
          if (!localStorage.getItem('token')){
            window.location.href = '/log_in';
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

  const getLength = ()=> {
    return history.length + feed.length;
  };

  const next = ()=>{
    if (isAnimating) return;
    
    let nextIndex = index + 1;
    // Loop back to the beginning if we reached the end
    if (nextIndex >= getLength()){
      setFinished(true);
    }

    setAnimDirection('right');
    // advance index immediately 
    setIndex(nextIndex);
    setIsAnimating(true);
    
    // reset animation state after a delay if handleAnimationEnd is not reliable
    setTimeout(() => {
        setIsAnimating(false);
        setAnimDirection(null);
    }, 300);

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

    setAnimDirection('left');
    setIndex(prevIndex);
    setIsAnimating(true);

    setTimeout(() => {
        setIsAnimating(false);
        setAnimDirection(null);
    }, 300);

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
    // trigger pop animation
    setLikeAnimatingId(id);
    setTimeout(() => setLikeAnimatingId(null), 260);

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
    return item.answers.flatMap(q => q.selected || []).slice(0, MAX_TAGS);
  };

  useEffect(() => {
    const handleKeyDown = (e) => {
        if (e.key === 'ArrowLeft') prev();
        if (e.key === 'ArrowRight') next();
    };
    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, [prev, next]);

  if (loading) return <div className="feed-root">Загрузка...</div>;

  const itemsToShow = history.concat(feed);

  const idx = Math.max(0, Math.min(index, itemsToShow.length - 1));
  const card = itemsToShow[idx];
  
  // Calculate indices for left and right cards supporting loop
  const leftIdx = idx === 0 ? itemsToShow.length - 1 : idx - 1;
  const rightIdx = idx === itemsToShow.length - 1 ? 0 : idx + 1;
  
  const leftCard = itemsToShow[leftIdx];
  const rightCard = itemsToShow[rightIdx];

  const leftTags = getTags(leftCard);
  const cardTags = getTags(card);
  const rightTags = getTags(rightCard);
  
  const showEmptyScreen = !loading && itemsToShow.length === 0;

  // `itemsToShow` now always contains at least demo items, so `card` should exist.

  return (
    <div className="bg-[#FFF8F5] min-h-screen flex flex-col font-tt-norms text-[#1A1A1A] overflow-hidden">
      <Header_Feed/>
      <main className="flex-grow w-full px-4 md:px-0 md:max-w-[82%] mx-auto">
        <div className="max-w-[1100px] w-full relative">
            <div className="py-2">
                <button onClick={() => navigate(-1)} className="text-[#645D59] text-[16px] flex items-center gap-2 hover:text-[#FF6B35] transition w-fit bg-transparent border-none cursor-pointer p-0">
                  <svg width="20" height="20" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg" className="rotate-0">
                        <path d="M19 12H5M5 12L12 19M5 12L12 5" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"/>
                  </svg>
                  Назад
            </button>
            </div>
        {finished || showEmptyScreen ? (
          <div className="w-full max-w-[1100px] flex flex-col h-full relative px-4">
             
             <div className="flex flex-col items-center justify-center flex-grow text-center py-28">
                 <h2 className="text-[32px] font-bold mb-4 text-[#1A1A1A] font-tt-norms leading-tight">К сожалению, сейчас мы не нашли подходящих анкет</h2>
                 <p className="text-[20px] font-medium text-[#1A1A1A] font-tt-norms">Загляни сюда чуть позже — анкеты обновляются каждый день</p>
             </div>
          </div>
        ) : (
          <div 
            className="relative w-full md:w-[1100px] min-h-[60vh] md:h-auto flex items-center justify-center pb-8 md:pb-0 touch-pan-y"
            onTouchStart={onTouchStart}
            onTouchMove={onTouchMove}
            onTouchEnd={onTouchEnd}
          >
             
             {/* Left Card (Hidden on Mobile) */}
             <div 
                onClick={prev}
                className={`hidden md:block absolute left-1/2 ml-[-275px] top-1/2 -translate-y-1/2 w-1/4  bg-white rounded-md shadow-2xl opacity-80 blur-[2px] transform scale-95 transition-all duration-300 cursor-pointer z-10 hover:opacity-100 hover:blur-[1px] hover:scale-100 ${(!leftCard || (itemsToShow.length <= 1) || index === 0) ? 'hidden' : ''}`}
             >
                {leftCard && (
                    <div className="flex flex-col items-center w-full  text-center">
                         {/* Photo container - U-shape */}
                        <div className=" w-full relative flex justify-center ">
                             <div className=" w-[200px] h-[140px] rounded-[10px_10px_100px_100px] overflow-hidden relative ">
                                <img src={resolveAvatarThumbUrl(leftCard.avatarUrl, 768, 'cover')} style={{ objectPosition: '50% 22%' }} className="w-full h-full object-cover" alt="" />
                             </div>
                        </div>
                        
                        <div className=" px-4 flex flex-col items-start w-full ">
                            <h2 className="text-[20px] font-bold font-tt-norms leading-none text-[#2A2422] mt-2">{leftCard.firstName} {leftCard.lastName}</h2>
                             <p className="text-[#1A1A1A] text-[16px] font-medium">
                                {leftCard.city || 'Город'}{leftCard.age ? `, ${leftCard.age} лет` : ''}, {leftCard.jobTitle || 'Профессия'}
                            </p>
                            
                            <div className="flex flex-wrap justify-left gap-1 w-full  my-2 ">
                                {(getTags(leftCard) || []).slice(0, MAX_TAGS).map((t, i) => (
                                    <span key={i} className="border border-[#BDBDBD] font-tt-norms text-[#FF6B35] px-2 py-0.5 rounded-md text-[14px] font-bold bg-white">{t}</span>
                                ))}
                            </div>
                            
                            {/* Blurred/small text lines to mimic bio */}
                            <p className="text-[#1A1A1A] text-[16px] font-medium font-tt-norms text-left w-full ">
                                {leftCard.bio || '...'}
                            </p>

                            {/* Buttons */}
                            <div className="flex items-center gap-4 justify-center w-full my-2">
                                <button 
                                    className="text-[#FF6B35] hover:scale-110 transition bg-transparent border-none cursor-pointer flex items-center justify-center" 
                                    onClick={(e) => { e.stopPropagation(); navigate(`/user/${leftCard.id}`); }}
                                    title="Профиль"
                                >
                                    <svg width="20" height="20" viewBox="0 0 41 41" fill="none" xmlns="http://www.w3.org/2000/svg">
                                        <path d="M20.3438 24.8965C28.5748 24.8965 33.343 27.3577 36.0508 30.0654C38.7924 32.807 39.5243 35.8989 39.5244 37.2959C39.5244 37.9401 39.3663 38.3461 39.1895 38.6113C39.0078 38.8838 38.7576 39.0807 38.4717 39.2236C38.1813 39.3688 37.8764 39.447 37.6348 39.4873C37.5169 39.5069 37.4211 39.5161 37.3594 39.5205C37.3288 39.5227 37.3071 39.524 37.2959 39.5244H3.3916C3.38052 39.524 3.35862 39.5227 3.32812 39.5205C3.26632 39.5161 3.16987 39.507 3.05176 39.4873C2.81005 39.447 2.50525 39.3688 2.21484 39.2236C1.92899 39.0807 1.67871 38.8838 1.49707 38.6113C1.32031 38.3461 1.16211 37.9399 1.16211 37.2959C1.16227 35.8989 1.89514 32.807 4.63672 30.0654C7.34459 27.3577 12.1128 24.8965 20.3438 24.8965ZM20.3438 1.16211C22.7329 1.16218 25.0244 2.11146 26.7139 3.80078C28.4034 5.49034 29.3525 7.78247 29.3525 10.1719C29.3525 12.5612 28.4034 14.8525 26.7139 16.542C25.0244 18.2315 22.7331 19.1806 20.3438 19.1807C17.9543 19.1807 15.6622 18.2316 13.9727 16.542C12.2833 14.8525 11.334 12.5611 11.334 10.1719C11.334 7.78247 12.2831 5.49034 13.9727 3.80078C15.6622 2.11126 17.9544 1.16211 20.3438 1.16211Z" stroke="#FF6B35" strokeWidth="2.32497"/>
                                    </svg>
                                </button>
                                
                                <button 
                                    className="text-[#FF6B35] hover:scale-110 transition bg-transparent border-none cursor-pointer flex items-center justify-center p-1" 
                                    onClick={(e)=> { e.stopPropagation(); toggleLike(leftCard.id); }}
                                    title="Лайк"
                                >
                                    {likedSet.has(leftCard.id) || leftCard.isLikedByMe ? (
                                        <svg width="30" height="20" viewBox="0 0 46 41" fill="none" xmlns="http://www.w3.org/2000/svg">
                                            <path d="M21.8525 4.39258C16.1671 -1.20182 6.06707 0.868066 2.46973 7.59277C0.717406 10.8688 0.459659 15.3857 3.35645 20.8564C6.21577 26.2562 12.1453 32.5531 22.668 39.3057C33.1903 32.5539 39.1193 26.257 41.9785 20.8574C44.8753 15.3868 44.6176 10.87 42.8652 7.59375C39.2678 0.868621 29.1678 -1.20174 23.4824 4.39258L22.668 5.19531L21.8525 4.39258Z" fill="#FF6B35" stroke="#FF6B35" strokeWidth="2.32497"/>
                                        </svg>
                                    ) : (
                                        <svg width="30" height="20" viewBox="0 0 46 41" fill="none" xmlns="http://www.w3.org/2000/svg">
                                            <path d="M21.8525 4.39258C16.1671 -1.20182 6.06707 0.868066 2.46973 7.59277C0.717406 10.8688 0.459659 15.3857 3.35645 20.8564C6.21577 26.2562 12.1453 32.5531 22.668 39.3057C33.1903 32.5539 39.1193 26.257 41.9785 20.8574C44.8753 15.3868 44.6176 10.87 42.8652 7.59375C39.2678 0.868621 29.1678 -1.20174 23.4824 4.39258L22.668 5.19531L21.8525 4.39258Z" stroke="#FF6B35" strokeWidth="2.32497"/>
                                        </svg>
                                    )}
                                </button>

                                <button 
                                    className="text-[#FF6B35] hover:scale-110 transition bg-transparent border-none cursor-pointer flex items-center justify-center" 
                                    onClick={(e) => { e.stopPropagation(); markNotInterested(leftCard.id); }}
                                    title="Не интересно"
                                >
                                    <svg width="30" height="20" viewBox="0 0 51 41" fill="none" xmlns="http://www.w3.org/2000/svg">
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
                onClick={next}
                className={`hidden md:block absolute left-1/2 ml-0 top-1/2 -translate-y-1/2 w-1/4  bg-white rounded-md shadow-2xl opacity-80 blur-[2px] transform scale-95 transition-all duration-300 cursor-pointer z-10 hover:opacity-100 hover:blur-[1px] hover:scale-100 ${!rightCard && itemsToShow.length <= 1 ? 'hidden' : ''}`}
             >
                {rightCard && (
                    <div className="flex flex-col items-center w-full  text-center">
                         {/* Photo container - U-shape */}
                        <div className=" w-full relative flex justify-center ">
                             <div className=" w-[200px] h-[140px] rounded-[10px_10px_100px_100px] overflow-hidden relative ">
                                <img src={resolveAvatarThumbUrl(rightCard.avatarUrl, 768, 'cover')} style={{ objectPosition: '50% 22%' }} className="w-full h-full object-cover" alt="" />
                             </div>
                        </div>
                        
                        <div className=" px-4 flex flex-col items-start w-full ">
                            <h2 className="text-[20px] font-bold font-tt-norms leading-none text-[#2A2422] mt-2">{rightCard.firstName} {rightCard.lastName}</h2>
                             <p className="text-[#1A1A1A] text-[16px] font-medium">
                                {rightCard.city || 'Город'}{rightCard.age ? `, ${rightCard.age} лет` : ''}, {rightCard.jobTitle || 'Профессия'}
                            </p>
                            
                            <div className="flex flex-wrap justify-left gap-1 w-full  my-2 ">
                                {(getTags(rightCard) || []).slice(0, MAX_TAGS).map((t, i) => (
                                    <span key={i} className="border border-[#BDBDBD] font-tt-norms text-[#FF6B35] px-2 py-0.5 rounded-md text-[14px] font-bold bg-white">{t}</span>
                                ))}
                            </div>
                            
                            {/* Blurred/small text lines to mimic bio */}
                            <p className="text-[#1A1A1A] text-[16px] font-medium font-tt-norms text-left w-full ">
                                {rightCard.bio || '...'}
                            </p>

                            {/* Buttons */}
                            <div className="flex items-center gap-4 justify-center w-full my-2">
                                <button 
                                    className="text-[#FF6B35] hover:scale-110 transition bg-transparent border-none cursor-pointer flex items-center justify-center" 
                                    onClick={(e) => { e.stopPropagation(); navigate(`/user/${rightCard.id}`); }}
                                    title="Профиль"
                                >
                                    <svg width="20" height="20" viewBox="0 0 41 41" fill="none" xmlns="http://www.w3.org/2000/svg">
                                        <path d="M20.3438 24.8965C28.5748 24.8965 33.343 27.3577 36.0508 30.0654C38.7924 32.807 39.5243 35.8989 39.5244 37.2959C39.5244 37.9401 39.3663 38.3461 39.1895 38.6113C39.0078 38.8838 38.7576 39.0807 38.4717 39.2236C38.1813 39.3688 37.8764 39.447 37.6348 39.4873C37.5169 39.5069 37.4211 39.5161 37.3594 39.5205C37.3288 39.5227 37.3071 39.524 37.2959 39.5244H3.3916C3.38052 39.524 3.35862 39.5227 3.32812 39.5205C3.26632 39.5161 3.16987 39.507 3.05176 39.4873C2.81005 39.447 2.50525 39.3688 2.21484 39.2236C1.92899 39.0807 1.67871 38.8838 1.49707 38.6113C1.32031 38.3461 1.16211 37.9399 1.16211 37.2959C1.16227 35.8989 1.89514 32.807 4.63672 30.0654C7.34459 27.3577 12.1128 24.8965 20.3438 24.8965ZM20.3438 1.16211C22.7329 1.16218 25.0244 2.11146 26.7139 3.80078C28.4034 5.49034 29.3525 7.78247 29.3525 10.1719C29.3525 12.5612 28.4034 14.8525 26.7139 16.542C25.0244 18.2315 22.7331 19.1806 20.3438 19.1807C17.9543 19.1807 15.6622 18.2316 13.9727 16.542C12.2833 14.8525 11.334 12.5611 11.334 10.1719C11.334 7.78247 12.2831 5.49034 13.9727 3.80078C15.6622 2.11126 17.9544 1.16211 20.3438 1.16211Z" stroke="#FF6B35" strokeWidth="2.32497"/>
                                    </svg>
                                </button>
                                
                                <button 
                                    className="text-[#FF6B35] hover:scale-110 transition bg-transparent border-none cursor-pointer flex items-center justify-center p-1" 
                                    onClick={(e)=> { e.stopPropagation(); toggleLike(rightCard.id); }}
                                    title="Лайк"
                                >
                                    {likedSet.has(rightCard.id) || rightCard.isLikedByMe ? (
                                        <svg width="30" height="20" viewBox="0 0 46 41" fill="none" xmlns="http://www.w3.org/2000/svg">
                                            <path d="M21.8525 4.39258C16.1671 -1.20182 6.06707 0.868066 2.46973 7.59277C0.717406 10.8688 0.459659 15.3857 3.35645 20.8564C6.21577 26.2562 12.1453 32.5531 22.668 39.3057C33.1903 32.5539 39.1193 26.257 41.9785 20.8574C44.8753 15.3868 44.6176 10.87 42.8652 7.59375C39.2678 0.868621 29.1678 -1.20174 23.4824 4.39258L22.668 5.19531L21.8525 4.39258Z" fill="#FF6B35" stroke="#FF6B35" strokeWidth="2.32497"/>
                                        </svg>
                                    ) : (
                                        <svg width="30" height="20" viewBox="0 0 46 41" fill="none" xmlns="http://www.w3.org/2000/svg">
                                            <path d="M21.8525 4.39258C16.1671 -1.20182 6.06707 0.868066 2.46973 7.59277C0.717406 10.8688 0.459659 15.3857 3.35645 20.8564C6.21577 26.2562 12.1453 32.5531 22.668 39.3057C33.1903 32.5539 39.1193 26.257 41.9785 20.8574C44.8753 15.3868 44.6176 10.87 42.8652 7.59375C39.2678 0.868621 29.1678 -1.20174 23.4824 4.39258L22.668 5.19531L21.8525 4.39258Z" stroke="#FF6B35" strokeWidth="2.32497"/>
                                        </svg>
                                    )}
                                </button>

                                <button 
                                    className="text-[#FF6B35] hover:scale-110 transition bg-transparent border-none cursor-pointer flex items-center justify-center" 
                                    onClick={(e) => { e.stopPropagation(); markNotInterested(rightCard.id); }}
                                    title="Не интересно"
                                >
                                    <svg width="30" height="20" viewBox="0 0 51 41" fill="none" xmlns="http://www.w3.org/2000/svg">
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
                 <div className="relative z-20 w-[85%] max-w-[340px] md:w-1/4 bg-white rounded-[20px] shadow-2xl text-center flex flex-col items-center transition-all bg-opacity-100 min-h-[480px] pb-6">
                    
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

                    <div className=" px-4 flex flex-col items-start  w-full ">
                        <h2 className="text-[20px] font-bold font-tt-norms leading-none text-[#2A2422] mt-2">{card.firstName} {card.lastName}</h2>
                        <p className="text-[#1A1A1A] text-[16px] font-medium">
                            {card.city || 'Город не указан'}{card.age ? `, ${card.age} лет` : ''}, {card.jobTitle || 'Профессия'}
                        </p>

                        {/* Tags */}
                        <div className="flex flex-wrap justify-left gap-1 w-full  my-2 ">
                            {cardTags.map((t, i) => (
                                <span key={i} className="border border-[#BDBDBD] font-tt-norms text-[#FF6B35] px-2 py-0.5 rounded-md text-[14px] font-bold bg-white">
                                    {t}
                                </span>
                            ))}
                        </div>

                        {/* Bio */}
                        <p className="text-[#1A1A1A] text-[16px] font-medium font-tt-norms text-left w-full ">
                            {card.bio}
                        </p>

                        {/* Buttons */}
                        <div className="flex items-center gap-4 justify-center w-full my-2">
                            <button 
                                className="text-[#FF6B35] hover:scale-110 transition bg-transparent border-none cursor-pointer flex items-center justify-center" 
                                onClick={() => navigate(`/user/${card.id}`)}
                                title="Профиль"
                            >
                                <svg width="20" height="20" viewBox="0 0 41 41" fill="none" xmlns="http://www.w3.org/2000/svg">
<path d="M20.3438 24.8965C28.5748 24.8965 33.343 27.3577 36.0508 30.0654C38.7924 32.807 39.5243 35.8989 39.5244 37.2959C39.5244 37.9401 39.3663 38.3461 39.1895 38.6113C39.0078 38.8838 38.7576 39.0807 38.4717 39.2236C38.1813 39.3688 37.8764 39.447 37.6348 39.4873C37.5169 39.5069 37.4211 39.5161 37.3594 39.5205C37.3288 39.5227 37.3071 39.524 37.2959 39.5244H3.3916C3.38052 39.524 3.35862 39.5227 3.32812 39.5205C3.26632 39.5161 3.16987 39.507 3.05176 39.4873C2.81005 39.447 2.50525 39.3688 2.21484 39.2236C1.92899 39.0807 1.67871 38.8838 1.49707 38.6113C1.32031 38.3461 1.16211 37.9399 1.16211 37.2959C1.16227 35.8989 1.89514 32.807 4.63672 30.0654C7.34459 27.3577 12.1128 24.8965 20.3438 24.8965ZM20.3438 1.16211C22.7329 1.16218 25.0244 2.11146 26.7139 3.80078C28.4034 5.49034 29.3525 7.78247 29.3525 10.1719C29.3525 12.5612 28.4034 14.8525 26.7139 16.542C25.0244 18.2315 22.7331 19.1806 20.3438 19.1807C17.9543 19.1807 15.6622 18.2316 13.9727 16.542C12.2833 14.8525 11.334 12.5611 11.334 10.1719C11.334 7.78247 12.2831 5.49034 13.9727 3.80078C15.6622 2.11126 17.9544 1.16211 20.3438 1.16211Z" stroke="#FF6B35" stroke-width="2.32497"/>
</svg>

                            </button>
                            
                            <button 
                                className="text-[#FF6B35] hover:scale-110 transition bg-transparent border-none cursor-pointer flex items-center justify-center p-1" 
                                onClick={()=> toggleLike(card.id)}
                                title="Лайк"
                            >
                                {likedSet.has(card.id) || card.isLikedByMe ? (
                                    <svg width="30" height="20" viewBox="0 0 46 41" fill="none" xmlns="http://www.w3.org/2000/svg">
                                        <path d="M21.8525 4.39258C16.1671 -1.20182 6.06707 0.868066 2.46973 7.59277C0.717406 10.8688 0.459659 15.3857 3.35645 20.8564C6.21577 26.2562 12.1453 32.5531 22.668 39.3057C33.1903 32.5539 39.1193 26.257 41.9785 20.8574C44.8753 15.3868 44.6176 10.87 42.8652 7.59375C39.2678 0.868621 29.1678 -1.20174 23.4824 4.39258L22.668 5.19531L21.8525 4.39258Z" fill="#FF6B35" stroke="#FF6B35" strokeWidth="2.32497"/>
                                    </svg>
                                ) : (
                                    <svg width="30" height="20" viewBox="0 0 46 41" fill="none" xmlns="http://www.w3.org/2000/svg">
<path d="M21.8525 4.39258C16.1671 -1.20182 6.06707 0.868066 2.46973 7.59277C0.717406 10.8688 0.459659 15.3857 3.35645 20.8564C6.21577 26.2562 12.1453 32.5531 22.668 39.3057C33.1903 32.5539 39.1193 26.257 41.9785 20.8574C44.8753 15.3868 44.6176 10.87 42.8652 7.59375C39.2678 0.868621 29.1678 -1.20174 23.4824 4.39258L22.668 5.19531L21.8525 4.39258Z" stroke="#FF6B35" stroke-width="2.32497"/>
</svg>

                                )}
                            </button>

                            <button 
                                className="text-[#FF6B35] hover:scale-110 transition bg-transparent border-none cursor-pointer flex items-center justify-center" 
                                onClick={() => markNotInterested(card.id)}
                                title="Не интересно"
                            >
                                
                                    <svg width="30" height="20" viewBox="0 0 51 41" fill="none" xmlns="http://www.w3.org/2000/svg">
<path d="M25.3428 4.3877C19.7436 -1.19337 9.79164 0.86187 6.24023 7.58691C4.5083 10.8666 4.2545 15.3883 7.11523 20.8613C9.93683 26.2593 15.7858 32.5528 26.1631 39.3008C36.5403 32.5535 42.3894 26.2601 45.2109 20.8623C48.0715 15.3896 47.8178 10.8677 46.0859 7.58789C42.5345 0.862422 32.5825 -1.19329 26.9834 4.3877L26.1631 5.20605L25.3428 4.3877Z" stroke="#FF6B35" stroke-width="2.32497"/>
<path fill-rule="evenodd" clip-rule="evenodd" d="M50.2912 2.94469L2.00061 39.1157L0 36.1714L48.2906 0.00037384L50.2912 2.94469Z" fill="#FF6B35"/>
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
                    className="hidden md:flex absolute text-white md:left-[100px] lg:left-[210px] top-1/2 -translate-y-1/2 w-[44px] h-[44px] bg-[#FF6B35] rounded-full text-white items-center justify-center shadow-lg hover:bg-[#e55a2b] transition z-50 cursor-pointer border-none opacity-80 md:opacity-100"
                >
                    <svg width="24" height="24" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg">
                        <path d="M19 12H5M5 12L12 19M5 12L12 5" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"/>
                    </svg>
                </button>
             )}
             
             <button 
                onClick={next} 
                disabled={isAnimating}
                className="hidden md:flex absolute right-2 md:right-[100px] lg:right-[210px] top-1/2 -translate-y-1/2 w-[44px] h-[44px] bg-[#FF6B35] rounded-full text-white items-center justify-center shadow-lg hover:bg-[#e55a2b] transition z-50 cursor-pointer border-none opacity-80 md:opacity-100"
             >
                <svg width="24" height="24" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg">
                    <path d="M5 12H19M19 12L12 5M19 12L12 19" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"/>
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
