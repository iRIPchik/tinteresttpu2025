import React, { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import Header_Sympathies from '../../components/Header_Sympathies';
import Footer from '../../components/Footer';
import 'bootstrap-icons/font/bootstrap-icons.css';
import { resolveAvatarUrl, withAvatarFallback } from '../../utils/avatar';

const API_BASE = 'http://127.0.0.1:7031';
const DEFAULT_COUNT = 40;

function Sympathies() {
  const navigate = useNavigate();
  const [items, setItems] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  
  // 'likes-me' = Я нравлюсь
  // 'liked-by-me' = Мои лайки
  // 'mutual' = Взаимные симпатии
  const [activeTab, setActiveTab] = useState('likes-me');

  const load = async (tab) => {
    const token = localStorage.getItem('token');
    if (!token) {
      window.location.href = '/log_in';
      return;
    }

    let endpoint = '';
    const params = new URLSearchParams({ count: String(DEFAULT_COUNT) });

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
      setLoading(true);
      setError('');
      const resp = await fetch(`${API_BASE}${endpoint}?${params.toString()}`, {
        headers: { 'Authorization': `Bearer ${token}` }
      });

      if (resp.status === 401) {
        localStorage.removeItem('token');
        window.location.href = '/log_in';
        return;
      }

      if (!resp.ok) throw new Error('fetch failed');
      
      const data = await resp.json();
      // Adjust handling based on endpoint return type (some might return {items: []} others [])
      const nextItems = Array.isArray(data) ? data : (data.items || []);
      
      let mappedItems = nextItems.map((item) => ({
        ...item,
        likedByMe: tab === 'mutual' ? true : Boolean(item.isLikedByMe || item.likedByMe || item.isMutual)
      }));

      // Если мы в разделе "Меня лайкнули" и лайк взаимный (я тоже лайкнул), скрываем
      if (tab === 'likes-me') {
        mappedItems = mappedItems.filter(i => !i.likedByMe);
      }

      setItems(mappedItems);
    } catch (e) {
      setError('Не удалось загрузить данные');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    load(activeTab);
  }, [activeTab]);

  const toggleLike = async (userId) => {
    const token = localStorage.getItem('token');
    if (!token) {
        window.location.href = '/log_in';
        return;
    }
    
    try {
        const resp = await fetch(`${API_BASE}/api/Likes/like/${userId}`, {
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
        
        {/* Top Controls Container */}
        <div className="flex-grow w-full max-w-[82%] mx-auto">
            
            {/* Back Button (Left Aligned) */}
            <button onClick={() => navigate(-1)} className="text-[#645D59] text-[16px] flex items-center gap-2 hover:text-[#FF6B35] transition w-fit bg-transparent border-none cursor-pointer p-0">
                  <svg width="20" height="20" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg" className="rotate-0">
                        <path d="M19 12H5M5 12L12 19M5 12L12 5" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"/>
                  </svg>
                  Назад
            </button>

            {/* Tabs */}
            <div className="flex flex-wrap gap-4 my-4">
                <button 
                  onClick={() => setActiveTab('likes-me')}
                  className={`px-6 py-2.5 rounded-[8px] text-[15px] font-bold font-tt-norms transition-colors border ${
                    activeTab === 'likes-me' 
                        ? 'bg-[#FF6B35] text-white border-[#FF6B35]' 
                        : 'bg-white text-[#1A1A1A] border-[#FF6B35] hover:bg-orange-50'
                  }`}
                >
                  Я нравлюсь
                </button>
                <button 
                  onClick={() => setActiveTab('liked-by-me')}
                  className={`px-6 py-2.5 rounded-[8px] text-[15px] font-bold font-tt-norms transition-colors border ${
                    activeTab === 'liked-by-me' 
                        ? 'bg-[#FF6B35] text-white border-[#FF6B35]' 
                        : 'bg-white text-[#1A1A1A] border-[#FF6B35] hover:bg-orange-50'
                  }`}
                >
                  Мои лайки
                </button>
                <button 
                  onClick={() => setActiveTab('mutual')}
                  className={`px-6 py-2.5 rounded-[8px] text-[15px] font-bold font-tt-norms transition-colors border ${
                    activeTab === 'mutual' 
                        ? 'bg-[#FF6B35] text-white border-[#FF6B35]' 
                        : 'bg-white text-[#1A1A1A] border-[#FF6B35] hover:bg-orange-50'
                  }`}
                >
                  Взаимные симпатии
                </button>
            </div>

        </div>

        {loading && (
          <div className="w-full max-w-[1200px] text-[#808080] mb-6 text-center">Загрузка...</div>
        )}

        {!loading && error && (
          <div className="w-full max-w-[1200px] text-[#808080] mb-6 text-center">{error}</div>
        )}

        {!loading && !error && items.length === 0 && (
          <div className="w-full max-w-[1200px] text-[#808080] mb-6 text-center">Список пуст</div>
        )}

        {!loading && !error && items.length > 0 && (
          <div className="flex h-[70%] w-full max-w-[82%] mx-auto grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 gap-x-4 ">
            {items.map(user => {
              const fullNameForAlt = [user.firstName, user.lastName].filter(Boolean).join(' ') || user.nickname || 'Без имени';
              const username = user.nickname ? (user.nickname.startsWith('@') ? user.nickname : '@' + user.nickname) : '';
              
              // Construct details string: "Town, 21 yo, Job"
              const detailsParts = [];
              if (user.city) detailsParts.push(user.city);
              if (typeof user.age === 'number') detailsParts.push(`${user.age} лет`); 
              if (user.jobTitle) detailsParts.push(user.jobTitle);
              
              return (
                <div key={user.id} className="bg-white rounded-md overflow-hidden shadow-sm flex flex-col h-[85%] group hover:shadow-md transition-shadow">
                  {/* Photo */}
                  <div className="w-full aspect-square overflow-hidden relative bg-[#EAEAEA] rounded-md">
                    <img
                      src={resolveAvatarUrl(user.avatarUrl)}
                      onError={withAvatarFallback()}
                      alt={fullNameForAlt}
                      className="w-full h-full object-cover object-center"
                    />
                  </div>

                  <div className="px-4 py-4 flex flex-col flex-grow items-start text-left justify-center">
                     {/* Name + Heart Row */}
                     <div className="flex w-full justify-between items-start ">
                        <div className="text-[#1A1A1A] text-[20px] font-tt-norms font-bold leading-tight pr-2">
                            {user.firstName && <div>{user.firstName}</div>}
                            {user.lastName && <div>{user.lastName}</div>}
                            {(!user.firstName && !user.lastName) && (user.nickname || 'Без имени')}
                        </div>
                        
                        {/* Like Heart */}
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
                     
                     {/* Details */}
                     <p className="text-[#1A1A1A] text-[13px] font-tt-norms leading-snug  flex-grow opacity-90">
                         {detailsParts.join(', ')}
                     </p>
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

export default Sympathies;
