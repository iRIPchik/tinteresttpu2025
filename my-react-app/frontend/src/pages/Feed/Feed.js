import React, {useEffect, useState} from 'react';
import Header from '../../components/Header';
import Footer from '../../components/Footer';
import 'bootstrap-icons/font/bootstrap-icons.css';
import { primeFeedData, getMatchSessionId, setMatchSessionId } from '../../utils/feedPrefetch';
import Header_Feed from '../../components/Header_Feed';
import { useNavigate } from 'react-router-dom';
import { resolveAvatarUrl, withAvatarFallback } from '../../utils/avatar';

const API_BASE = 'http://127.0.0.1:7031';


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

    const demoItems = [
      {
        id: 'anfisa', firstName: 'Анфиса', age: 26, city: 'Владивосток', jobTitle: 'Mobile разработчик',
        avatarUrl: '/avatars/anfisa.jpg',
        answers: [{ selected: ['Музыка','Природа','Волейбол'] }],
        bio: 'Попугай сбежал из клетки. Вернулся через час с блокнотом.Хозяин: «Где был?»Попугай: «Записывал сплетни по двору. Теперь ты у меня в лапах» Есть джунгарик, которого зовут Хрума По жизни являюсь оптимисткой',
        isLikedByMe: false
      },
      {
        id: 'milana', firstName: 'Милана', age: 20, city: 'Омск', jobTitle: 'Дизайнер',
        avatarUrl: '/avatars/milana.jpg',
        answers: [{ selected: ['Животные','Танцы','Языки'] }],
        bio: 'Американец достает из холодильника последнюю бутылку водки и говорит «по‑русски»',
        isLikedByMe: false
      },
      {
        id: 'antonio', firstName: 'Антонио', age: 24, city: 'Санкт-Петербург', jobTitle: 'Backend разработчик',
        avatarUrl: '/avatars/antonio.jpg',
        answers: [{ selected: ['Готовка','Футбол','Гейминг'] }],
        bio: 'Собеседование. Работодатель спрашивает: «Какая ваша самая сильная сторона?»',
        isLikedByMe: false
      },
      {
        id: 'kostik', firstName: 'Константин', age: 27, city: 'Смоленск', jobTitle: 'Системный аналитик',
        avatarUrl: '/avatars/kostik.jpg',
        answers: [{ selected: ['Чтение','Настолки','Танцы'] }],
        bio: 'Коллеги обсуждают нового начальника. По жизни являюсь интровертом.',
        isLikedByMe: false
      }
    ];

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
        const nextFeed = Array.isArray(data.feed) ? data.feed : [];
        const nextHistory = Array.isArray(data.history) ? data.history : [];
        setFeed(nextFeed);
        setHistory(nextHistory);
        // sync liked ids from server response with local storage
        try{
          const localLiked = new Set(JSON.parse(localStorage.getItem('liked_candidates') || '[]'));
          const serverLiked = new Set();
          nextFeed.forEach(i => { if (i && i.isLikedByMe) serverLiked.add(i.id); });
          nextHistory.forEach(i => { if (i && i.isLikedByMe) serverLiked.add(i.id); });
          const merged = new Set([...localLiked, ...serverLiked]);
          setLikedSet(merged);
          localStorage.setItem('liked_candidates', JSON.stringify(Array.from(merged)));
        }catch(e){ /* ignore localStorage parsing errors */ }
        setHistoryOffset(data.historyOffset ?? nextHistory.length);
        setIndex(nextHistory.length);
      }catch(e){
        console.error('Feed load error', e);
      }finally{
        if (active) setLoading(false);
      }
    };
    load();
    return ()=>{ active = false; };
  },[]);

  // send 'viewed' for current card (only once) - placed before early returns to satisfy hooks rules
  useEffect(() => {
    if (isAnimating) return;
    const itemsToShow = (feed && feed.length > 0) || (history && history.length > 0) ? history.concat(feed) : demoItems;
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
    const itemsToShow = (feed && feed.length > 0) || (history && history.length > 0) ? (history.concat(feed)) : demoItems;
    return itemsToShow.length;
  };

  const next = ()=>{
    if (isAnimating) return;
    // if at the last card, show finished screen
    if (index >= getLength()-1){
      setFinished(true);
      return;
    }
    const nextIndex = Math.min(index + 1, getLength() - 1);
    setAnimDirection('right');
    // advance index immediately to avoid double/ missed increments
    setIndex(nextIndex);
    setIsAnimating(true);
    // if we are running low on feed cards, fetch more
    const feedPos = nextIndex - history.length + 1; // number of feed cards already viewed
    const remainingFeed = feed.length - feedPos;
    if (remainingFeed <= FEED_LOW_WATER) {
      const token = localStorage.getItem('token');
      if (token) {
        setIsFetching(true);
        (async () => {
          try{
            const sessionId = getMatchSessionId();
            const params = new URLSearchParams({ count: String(FEED_FETCH) });
            if (sessionId) params.set('sessionId', sessionId);
            const resp = await fetch(`${API_BASE}/api/Matching/batch?${params.toString()}`, { headers: { 'Authorization': `Bearer ${token}` } });
            const respSessionId = resp.headers.get('X-Match-Session');
            if (respSessionId) setMatchSessionId(respSessionId);
            if (resp.ok){
              const data = await resp.json();
              const hidden = JSON.parse(localStorage.getItem('hidden_candidates') || '[]');
              const filtered = Array.isArray(data) ? data.filter(d => !hidden.includes(d.id)) : [];
              setFeed(f => {
                // if any of the new items are liked on server, add to likedSet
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
                return f.concat(filtered);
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
    // if we're on finished screen, go back to last card
    if (finished){
      setFinished(false);
      return;
    }
    setAnimDirection('left');
    // move index back immediately for consistent behavior
    setIndex(i => Math.max(i-1, 0));
    setIsAnimating(true);
    // if we are showing the earliest known history and there may be more, fetch older history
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
                const ordered = hItems.slice().reverse();
                // prepend older items to history (history is oldest first)
                setHistory(h => ordered.concat(h));
                setHistoryOffset(data.nextOffset ?? (historyOffset + hItems.length));
                // keep user on the newest of the fetched older items
                setIndex(ordered.length - 1);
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
    // If we're showing demo data, simply advance to next
    const usingDemo = (!feed || feed.length === 0) && (!history || history.length === 0);
    if (usingDemo){
      setIndex(i => Math.min(i+1, demoItems.length-1));
      return;
    }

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
    const usingDemo = (!feed || feed.length === 0) && (!history || history.length === 0);
    if (usingDemo) return;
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
      const resp = await fetch(`http://127.0.0.1:7031/api/Likes/like/${id}`, { method: 'POST', headers: { 'Authorization': `Bearer ${token}` } });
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

  if (loading) return <div className="feed-root">Загрузка...</div>;

  const hasFeedOrHistory = (feed && feed.length > 0) || (history && history.length > 0);
  // Always show demo items as a fallback while server feed/history are empty.
  const itemsToShow = hasFeedOrHistory ? history.concat(feed) : demoItems;
  const usingDemo = !hasFeedOrHistory;
  const idx = Math.max(0, Math.min(index, itemsToShow.length - 1));
  const card = itemsToShow[idx];
  const leftCard = itemsToShow[idx-1];
  const rightCard = itemsToShow[idx+1];

  const leftTags = getTags(leftCard);
  const cardTags = getTags(card);
  const rightTags = getTags(rightCard);

  // `itemsToShow` now always contains at least demo items, so `card` should exist.

  return (
    <div className="bg-[#FFF8F5] min-h-screen flex flex-col font-tt-norms text-[#1A1A1A] overflow-hidden">
      <Header_Feed/>
      <main className="flex-grow relative flex items-center justify-center py-10 w-full mb-10">
        
        {finished ? (
          <div className="w-full max-w-[1100px] flex flex-col h-full relative px-4">
             <button onClick={() => { setFinished(false); setIndex(Math.max(0, getLength()-1)); }} className="absolute top-0 left-4 text-[#645D59] text-[16px] flex items-center gap-2 hover:text-[#FF6B35] transition bg-transparent border-none cursor-pointer">
                <svg width="24" height="24" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg">
                    <path d="M19 12H5M5 12L12 19M5 12L12 5" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"/>
                </svg> 
                Назад
             </button>
             <div className="flex flex-col items-center justify-center flex-grow mt-[100px] text-center">
                 <h2 className="text-[32px] font-bold mb-4 text-[#1A1A1A] leading-tight">К сожалению, сейчас мы не нашли подходящих анкет</h2>
                 <p className="text-[20px] font-medium text-[#1A1A1A]">Загляни сюда чуть позже — анкеты обновляются каждый день</p>
             </div>
          </div>
        ) : (
          <div className="relative w-[1100px] h-[600px] flex items-center justify-center">
             
             {/* Left Card (Blurred) */}
             <div 
                onClick={prev}
                className={`absolute left-0 top-1/2 -translate-y-1/2 w-[340px] h-[500px] bg-white rounded-[30px] shadow-lg opacity-40 blur-[2px] transform scale-90 transition-all duration-300 cursor-pointer z-10 hover:opacity-60 ${!leftCard ? 'hidden' : ''}`}
             >
                {leftCard && (
                    <div className="p-6 h-full flex flex-col">
                        <div className="w-[180px] h-[180px] self-center rounded-full overflow-hidden mb-4 bg-gray-200">
                             <img src={resolveAvatarUrl(leftCard.avatarUrl)} className="w-full h-full object-cover" alt="" />
                        </div>
                        <div className="text-center">
                            <h3 className="text-xl font-bold">{leftCard.firstName}</h3>
                            <p className="text-sm text-gray-500 line-clamp-3">{leftCard.bio}</p>
                        </div>
                    </div>
                )}
             </div>

             {/* Right Card (Blurred) */}
             <div 
                onClick={next}
                className={`absolute right-0 top-1/2 -translate-y-1/2 w-[340px] h-[500px] bg-white rounded-[30px] shadow-lg opacity-40 blur-[2px] transform scale-90 transition-all duration-300 cursor-pointer z-10 hover:opacity-60 ${!rightCard ? 'hidden' : ''}`}
             >
                {rightCard && (
                    <div className="p-6 h-full flex flex-col items-center">
                        <div className="w-[180px] h-[180px] rounded-full overflow-hidden mb-4 bg-gray-200 mask-top-semicircle" style={{ maskImage: 'linear-gradient(to bottom, black 80%, transparent 100%)' }}>
                            {/* Note: The mask styling is an approximation. If precise semicircle cut is needed, we'd use SVG mask or clip-path */}
                             <img src={resolveAvatarUrl(rightCard.avatarUrl)} className="w-full h-full object-cover" alt="" />
                        </div>
                        <div className="text-center w-full">
                            <h3 className="text-xl font-bold truncate">{rightCard.firstName}</h3>
                            <div className="flex justify-center gap-1 mt-2">
                                {(getTags(rightCard) || []).slice(0, 2).map((t, i) => (
                                    <span key={i} className="text-[10px] border border-[#FF6B35] text-[#FF6B35] px-2 py-0.5 rounded-lg">{t}</span>
                                ))}
                            </div>
                        </div>
                    </div>
                )}
             </div>

             {/* Main Center Card */}
             {card && (
                 <div className="relative z-30 w-[440px] bg-white rounded-[40px] shadow-2xl pb-10 text-center flex flex-col items-center transition-all duration-300">
                    
                    {/* Top Image Section - Semicircle Cutout Effect */}
                    <div className="w-full h-[220px] relative mb-4">
                        {/* Background white card shape is handled by parent div which has rounded corners. 
                            We need the image to "pop out" or be a semicircle at the top. 
                            The screenshot shows a large Circle image at the top center. 
                            Let's mimic the exact provided screenshot: Image is a Semi-Circle at the very top edge? 
                            Actually it looks like a circle masked by the card top or sitting on top. 
                            The user said "make it start like this" and attached a screenshot where image is a semicircle at top.
                        */}
                        <div className="absolute top-0 left-1/2 -translate-x-1/2 -translate-y-[60px] w-[280px] h-[280px] rounded-full overflow-hidden border-8 border-white shadow-sm z-20 bg-gray-100">
                             <img 
                                src={resolveAvatarUrl(card.avatarUrl)} 
                                onError={withAvatarFallback()} 
                                alt={card.firstName} 
                                className="w-full h-full object-cover" 
                                onClick={() => navigate(`/user/${card.id}`)}
                            />
                        </div>
                        {/* Spacer for the content below the image which pushes it down */}
                    </div>

                    <div className="px-8 flex flex-col items-center w-full pt-6">
                        <h2 className="text-[32px] font-bold mb-1 font-tt-norms leading-none">{card.firstName}</h2>
                        <p className="text-[#645D59] text-[16px] mb-4 font-medium">
                            {card.city || 'Город не указан'}{card.age ? `, ${card.age} лет` : ''}, {card.jobTitle || 'Профессия'}
                        </p>

                        {/* Tags */}
                        <div className="flex flex-wrap justify-center gap-2 mb-6 w-full">
                            {cardTags.map((t, i) => (
                                <span key={i} className="border border-[#FF6B35] text-[#FF6B35] px-4 py-1.5 rounded-xl text-[14px] font-bold bg-white">
                                    {t}
                                </span>
                            ))}
                        </div>

                        {/* Bio */}
                        <p className="text-[#1A1A1A] text-[16px] leading-relaxed mb-8 line-clamp-6 text-center w-full">
                            {card.bio}
                        </p>

                        {/* Buttons */}
                        <div className="flex items-center gap-6 justify-center w-full pb-2">
                            <button className="text-[#FF6B35] hover:scale-110 transition bg-transparent border-none cursor-pointer p-2" onClick={() => navigate(`/user/${card.id}`)}>
                                <i className="bi bi-person text-[36px]"></i>
                            </button>
                            
                            <button className="text-[#FF6B35] hover:scale-110 transition bg-transparent border-none cursor-pointer p-2" onClick={()=> toggleLike(card.id)}>
                                {likedSet.has(card.id) || card.isLikedByMe ? (
                                    <i className="bi bi-heart-fill text-[36px]"></i>
                                ) : (
                                    <i className="bi bi-heart text-[36px]"></i>
                                )}
                            </button>

                            <button className="text-[#FF6B35] hover:scale-110 transition bg-transparent border-none cursor-pointer p-2" onClick={() => markNotInterested(card.id)}>
                                <div className="relative w-9 h-9">
                                    {/* Custom crossed heart */}
                                    <svg viewBox="0 0 24 24" width="36" height="36" stroke="currentColor" fill="none" strokeWidth="1.5" className="text-[#FF6B35]">
                                        <path d="M12 21.35l-1.45-1.32C5.4 15.36 2 12.28 2 8.5 2 5.42 4.42 3 7.5 3c1.74 0 3.41.81 4.5 2.09C13.09 3.81 14.76 3 16.5 3 19.58 3 22 5.42 22 8.5c0 3.78-3.4 6.86-8.55 11.54L12 21.35z" />
                                        <line x1="4" y1="20" x2="20" y2="4" stroke="currentColor" strokeWidth="1.5" />
                                    </svg>
                                </div>
                            </button>
                        </div>
                    </div>

                    {/* Navigation Arrows - Using absolute positioning relative to the container */}
                    
                    {index > 0 && (
                        <button 
                            onClick={prev} 
                            disabled={isAnimating}
                            className="absolute -left-[100px] top-1/2 -translate-y-1/2 w-[60px] h-[60px] bg-[#FF6B35] rounded-full text-white flex items-center justify-center shadow-lg hover:bg-[#e55a2b] transition z-50 cursor-pointer border-none"
                        >
                            <i className="bi bi-arrow-left text-[28px]"></i>
                        </button>
                    )}

                    <button 
                        onClick={next} 
                        disabled={isAnimating}
                        className="absolute -right-[100px] top-1/2 -translate-y-1/2 w-[60px] h-[60px] bg-[#FF6B35] rounded-full text-white flex items-center justify-center shadow-lg hover:bg-[#e55a2b] transition z-50 cursor-pointer border-none"
                    >
                        <i className="bi bi-arrow-right text-[28px]"></i>
                    </button>
                 </div>
             )}
          </div>
        )}
      </main>
      <Footer/>
    </div>
  );
}
