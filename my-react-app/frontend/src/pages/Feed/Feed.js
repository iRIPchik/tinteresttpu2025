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

    // remove from feed or history
    setFeed(f => f.filter(x => x.id !== id));
    setHistory(h => h.filter(x => x.id !== id));

    // normalize index so it points to the first feed item (history length may have changed)
    setIndex(i => Math.max(0, Math.min(i, (history.length + feed.length) - 1)));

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
    <div className="bg-[#FFF7F2] min-h-screen flex flex-col font-['TT_Norms_Pro'] text-[#2c2c2c]">
      <Header_Feed/>
      <main className="relative max-w-[1100px] mx-auto my-9 px-5 flex-1">
      

        <div className=" flex  items-center justify-center gap-5">
          {finished && (
            <button onClick={() => { setFinished(false); setIndex(Math.max(0, getLength()-1)); }} className="font-[PF Highway Sans Pro] absolute left-6 top-6 z-50 w-15 h-10 rounded-full 
            text-[#2A2422] flex items-center justify-center text-sm">← Назад</button>
          )}

          {finished ? (
            <div className="  min-h-[420px] flex items-center justify-center w-[100%]">
              <div className="w-[1000px] bg-white   rounded-xl p-2 text-center shadow-md">
                <h2 className="text-[30px] font-[TT_Norms_Pro] font-bold mb-0">К сожалению, сейчас мы не нашли подходящих анкет</h2>
                <p className="text-[20px] font-[TT_Norms_Pro]  font-medium text-[#1A1A1A]">Загляни сюда чуть позже — анкеты обновляются каждый день</p>
              </div>
            </div>
          ) : (
            <>
              <div className="relative w-[820px] h-[560px] flex items-center justify-center" style={{ perspective: 1200 }}>
                {isFetching && (
                  <div className="absolute top-3 right-6 z-50 bg-white px-3 py-1 rounded shadow text-sm">Загрузка...</div>
                )}
                {leftCard && (
                  <article
                    className="absolute w-[360px] top-9 -left-40 opacity-90 filter blur-sm scale-95 translate-y-3 bg-white rounded-xl p-6 text-left shadow-lg"
                      style={{
                        transition: 'transform 260ms ease, opacity 260ms ease',
                      transform: isAnimating && animDirection === 'left'
                        ? 'translateX(80px) translateY(-6px) rotateY(-6deg) scale(1)'
                        : 'translateX(0) translateY(3px) rotateY(-10deg) scale(0.95)',
                      opacity: isAnimating && animDirection === 'left' ? 1 : 0.9,
                      zIndex: isAnimating && animDirection === 'left' ? 30 : undefined,
                      transformStyle: 'preserve-3d',
                      backfaceVisibility: 'hidden'
                    }}
                  >
                    <div className="w-[180px] h-[110px] overflow-hidden mx-auto rounded-t-none rounded-b-full flex items-center justify-center shadow-md">
                      <img className="w-[220px] h-[220px] object-cover border-4 border-white block -translate-y-[40px]" src={resolveAvatarUrl(leftCard.avatarUrl)} onError={withAvatarFallback()} alt="avatar" />
                    </div>
                    <div className="pt-3">
                      <h3 className="text-base font-semibold">{leftCard.firstName}{leftCard.age ? `, ${leftCard.age}` : ''}</h3>
                      <p className="text-sm text-[#777]">{leftCard.city || ''}{leftCard.city && leftCard.jobTitle ? ', ' : ''}{leftCard.jobTitle || ''}</p>

                      {leftTags.length > 0 && (
                        <div className="flex flex-wrap gap-2 mt-2 mb-3">
                          {leftTags.map((t,i)=> (
                            <span
                              key={i}
                              className={`px-3 py-1 rounded-full text-sm ${['Музыка','Природа','Волейбол'].includes(t) ? ' text-[#806e0a] bg-white' : 'bg-[#fff4f0] text-[#ff6b44] border border-[rgba(255,122,80,0.08)]'}`}
                            >
                              {t}
                            </span>
                          ))}
                        </div>
                      )}

                      <p className="text-sm text-[#444] leading-6 h-[80px] overflow-hidden">{leftCard.bio}</p>
                    </div>
                  </article>
                )}

                <article
                  onTransitionEnd={handleAnimationEnd}
                  className={`  rounded-md absolute w-[420px] bg-white mt-0 px-7 pt-0 pb-[70px] text-left transition-transform ${usingDemo ? 'z-40' : 'z-20'} -translate-y-10`}
                    style={{
                      transition: 'transform 200ms',
                    transform: isAnimating
                      ? (animDirection === 'left'
                          ? 'translateX(0px) translateY(-10px) rotateY(25deg) scale(0.82)'
                          : 'translateX(0px) translateY(-10px) rotateY(-25deg) scale(0.82)')
                      : 'translateX(0) translateY(0) rotateY(0) scale(1)',
                    opacity: isAnimating ? 0 : 1,
                    transformStyle: 'preserve-3d',
                    backfaceVisibility: 'hidden'
                  }}
                >
                  <div className="  w-[300px] h-[160px] rounded-t-sm overflow-hidden mx-auto  rounded-b-full   flex items-bottom justify-center shadow-md">
                    <img className="w-[340px] h-[260px] object-cover border-4 border-white  block -translate-y-[6px]" src={resolveAvatarUrl(card.avatarUrl)} onError={withAvatarFallback()} alt="avatar" />
                  </div>
                  <div className="pt-4">
                    <h2 className="text-xl font-semibold">{card.firstName} {card.age ? `, ${card.age}` : ''}</h2>
                    <p className="text-sm text-[#777] mb-2">{card.city || ''}{card.city && card.jobTitle ? ', ' : ''}{card.jobTitle || ''}</p>

                    {cardTags.length > 0 && (
                      <div className="  flex flex-wrap gap-2 mt-2 mb-4">
                        {cardTags.map((t,i)=> (
                            <span
                              key={i}
                              className={`font-['TT_Norms_Pro'] font-bold px-3 py-1 rounded-md text-sm ${['Музыка','Природа','Волейбол'].includes(t) ? 'border-2 border-[#BDBDBD] text-[#ff6b44] bg-white' : ' text-[#ff6b44] border border-[#BDBDBD]'}`}
                            >
                              {t}
                            </span>
                        ))}
                      </div>
                    )}

                    <p className="font-['TT_Norms_Pro']   text-mb text-[#1A1A1A] leading-6 h-auto overflow-hidden mb-3">{card.bio}</p>

                    
                    <div className="absolute left-1/2 transform -translate-x-1/2 bottom-4 flex gap-4">
                      <button className="w-14 h-14   rounded-full bg-white text-[#FF6B35] flex items-center justify-center text-2xl" onClick={() => navigate(`/user/${card.id}`)}><i className="bi bi-person "/></button>
                      {(() => {
                        const liked = !!card?.isLikedByMe || likedSet.has(card.id);
                        const anim = likeAnimatingId === card.id;
                        return (
                          <button onClick={()=> toggleLike(card.id)} className="w-14 h-14 rounded-full bg-white border border-[rgba(44,44,44,0.06)] flex items-center justify-center text-xl">
                            <i className={`${liked ? 'bi bi-heart-fill' : 'bi bi-heart'} ${liked ? 'text-[#FF6B35]' : 'text-[#FF6B35]'} transform transition-transform duration-200 ${anim ? 'scale-125' : 'scale-100'}`} />
                          </button>
                        );
                      })()}
                      <button className="w-14 h-13 mb-1 flex items-center justify-center" aria-label="Перечеркнутое сердце">
                        <svg viewBox="0 0 24 24" width="30" height="30" className="text-[#FF6B35]">
                          <path d="M12.1 21.35l-1.1-1.02C5.14 15.36 2 12.28 2 8.5 2 6 3.99 4 6.5 4c1.74 0 3.41 1.01 4.1 2.44C11.09 
                          5.01 12.76 4 14.5 4 17.01 4 19 6 19 8.5c0 3.78-3.14 6.86-8.9 11.83l-1 1.02z" 
                          fill="none" stroke="currentColor" strokeWidth=""/>
                          <line x1="4" y1="20" x2="20" y2="4" stroke="currentColor" strokeWidth="" strokeLinecap="round" />
                        </svg>
                      </button>
                    </div>
                  </div>
                </article>

                {rightCard && (
                  <article
                    className="absolute w-[360px] top-9 -right-40 opacity-90 filter blur-sm scale-95 translate-y-3 bg-white rounded-xl p-6 text-left shadow-lg"
                      style={{
                        transition: 'transform 260ms ease, opacity 260ms ease',
                      transform: isAnimating && animDirection === 'right'
                        ? 'translateX(-80px) translateY(-6px) rotateY(6deg) scale(1)'
                        : 'translateX(0) translateY(3px) rotateY(10deg) scale(0.95)',
                      opacity: isAnimating && animDirection === 'right' ? 1 : 0.9,
                      zIndex: isAnimating && animDirection === 'right' ? 30 : undefined,
                      transformStyle: 'preserve-3d',
                      backfaceVisibility: 'hidden'
                    }}
                  >
                    <div className="w-[180px] h-[110px] overflow-hidden mx-auto rounded-t-none rounded-b-full flex items-center justify-center shadow-md">
                      <img className="w-[220px] h-[220px] object-cover border-4 border-white block -translate-y-[40px]" src={resolveAvatarUrl(rightCard.avatarUrl)} onError={withAvatarFallback()} alt="avatar" />
                    </div>
                    <div className="pt-3">
                      <h3 className="text-base font-semibold">{rightCard.firstName}{rightCard.age ? `, ${rightCard.age}` : ''}</h3>
                      <p className="text-sm text-[#777]">{rightCard.city || ''}{rightCard.city && rightCard.jobTitle ? ', ' : ''}{rightCard.jobTitle || ''}</p>

                      {rightTags.length > 0 && (
                        <div className="flex flex-wrap gap-2 mt-2 mb-3">
                          {rightTags.map((t,i)=> (
                            <span
                              key={i}
                              className={`font-['TT_Norms_Pro'] font-bold px-3 py-1 rounded-md text-sm ${['Музыка','Природа','Волейбол'].includes(t) ? 'border-2 border-[#BDBDBD] text-[#ff6b44] bg-white' : ' text-[#ff6b44] border border-[#BDBDBD]'}`}
                            >
                              {t}
                            </span>
                          ))}
                        </div>
                      )}

                      <p className="text-sm text-[#444] leading-6 h-[80px] overflow-hidden">{rightCard.bio}</p>
                    </div>
                  </article>
                )}

                {/* floating right arrow (visible over blurred card) */}
                <button onClick={next} disabled={isAnimating} className="absolute -right-20 top-1/2 transform -translate-y-1/2 w-12 h-12 rounded-full bg-[#ff7a50] text-white flex items-center justify-center shadow-lg z-40">
                  <i className="bi bi-arrow-right"/>
                </button>

                {/* floating left arrow */}
                <button onClick={prev} disabled={isAnimating} className="absolute -left-20 top-1/2 transform -translate-y-1/2 w-12 h-12 rounded-full bg-[#ff7a50] text-white flex items-center justify-center shadow-lg z-40">
                  <i className="bi bi-arrow-left"/>
                </button>
              </div>
            </>
          )}
        </div>

      </main>
      <Footer/>
    </div>
  );
}
