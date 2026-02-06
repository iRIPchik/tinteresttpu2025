import React, { useState, useEffect } from 'react';
import { useParams, useNavigate } from 'react-router-dom';
import Header_Prof from '../../components/Header_Prof';
import Footer from '../../components/Footer';
import { resolveAvatarUrl } from '../../utils/avatar';
import Header_Feed from '../../components/Header_Feed';

export default function UserProfile() {
  const { userId } = useParams();
  const navigate = useNavigate();
  const [userData, setUserData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);

  useEffect(() => {
    const fetchProfile = async () => {
      const token = localStorage.getItem('token');
      
      if (!token) {
        navigate('/log_in');
        return;
      }

      try {
        const response = await fetch(`http://127.0.0.1:7031/api/Profile/by-id/${userId}`, {
          method: 'GET',
          headers: {
            'Authorization': `Bearer ${token}`,
            'Content-Type': 'application/json'
          }
        });

        if (response.status === 401) {
          localStorage.removeItem('token');
          localStorage.removeItem('user');
          navigate('/log_in');
          return;
        }

        if (response.status === 404) {
             throw new Error('Пользователь не найден');
        }

        if (!response.ok) {
          throw new Error('Failed to fetch profile');
        }

        const data = await response.json();
        setUserData(data);
      } catch (error) {
        console.error('Error fetching profile:', error);
        setError(error.message);
      } finally {
        setLoading(false);
      }
    };

    if (userId) {
        fetchProfile();
    }
  }, [userId, navigate]);

  if (loading) {
    return <div className="flex justify-center items-center min-h-screen">Загрузка...</div>;
  }

  if (error) {
    return (
        <div className="flex flex-col justify-center items-center min-h-screen gap-4">
            <div className="text-red-500 text-xl">{error}</div>
            <button onClick={() => navigate(-1)} className="text-[#FF6B35] underline">Назад</button>
        </div>
    );
  }

  if (!userData) return null;

  const { 
      firstName, 
      lastName, 
      nickname, 
      bio, 
      city, 
      jobTitle, 
      age, 
      avatarUrl, 
      friendsCount, 
      onboarding,
      photos
  } = userData;

  // Extract interests from onboarding data
  const interests = (onboarding || []).flatMap(q => q.selected?.map(s => s.text) || []);
  
  // Prepare photos
  const userPhotos = (photos || []).map(p => resolveAvatarUrl(p.url || p.Url));

  const formatAge = (n) => {
    if (!n) return "";
    let suffix = "лет";
    const lastDigit = n % 10;
    const lastTwoDigits = n % 100;
    if (lastDigit === 1 && lastTwoDigits !== 11) suffix = "год";
    else if ([2, 3, 4].includes(lastDigit) && ![12, 13, 14].includes(lastTwoDigits)) suffix = "года";
    return `${n} ${suffix}`;
  };

  return (
    <div className="bg-[#FFFAF5] min-h-screen flex flex-col font-tt-norms text-[#1A1A1A]">
      <Header_Feed />
      
      <div className="flex-grow w-full max-w-[82%] mx-auto ">
         {/* Back Button */}
         <button onClick={() => navigate(-1)} className="text-[#645D59] text-[16px] flex items-center gap-2 hover:text-[#FF6B35] transition w-fit bg-transparent border-none cursor-pointer p-0">
                  <svg width="20" height="20" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg" className="rotate-0">
                        <path d="M19 12H5M5 12L12 19M5 12L12 5" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"/>
                  </svg>
                  Назад
            </button>

         <div className="flex flex-col lg:flex-row gap-6 items-start mt-2">
            {/* Left Column - Fixed Width */}
            <div className="w-full lg:w-[340px] bg-white rounded-[30px] p-8 shadow-sm flex flex-col gap-4 flex-shrink-0">
               <div className="w-full aspect-square rounded-2xl overflow-hidden shadow-sm relative bg-gray-200">
                   <img 
                      src={resolveAvatarUrl(avatarUrl)} 
                      alt={`${firstName} ${lastName}`} 
                      className="w-full h-full object-cover"
                      onError={(e) => { e.target.onerror = null; e.target.src = '/avatars/default-avatar.jpg'; }} 
                   />
               </div>
               
               <div className="flex flex-col text-[14px] font-tt-norms">
                  <div className="flex justify-between items-start "> 
                      <span className="font-bold text-[#2A2422]">Возраст</span> 
                      <span className="text-[#645D59] text-right">{age ? formatAge(age) : 'Не указан'}</span> 
                  </div>
                  <div className="flex justify-between items-start "> 
                      <span className="font-bold text-[#2A2422]">Профессия</span> 
                      <span className="text-[#645D59] text-right">{jobTitle || 'Не указана'}</span> 
                  </div>
                  <div className="flex justify-between items-start "> 
                      <span className="font-bold text-[#2A2422]">Город</span> 
                      <span className="text-[#645D59] text-right">{city || 'Не указан'}</span> 
                  </div>
                  <div className="flex justify-between items-start"> 
                      <span className="font-bold text-[#2A2422]">Единомышленники</span> 
                      <span className="text-[#645D59] text-right">{friendsCount ?? 0}</span> 
                  </div>
               </div>
            </div>

            {/* Right Column - Fluid */}
            <div className="flex-1 flex flex-col gap-8 max-w-6xl pt-8 min-w-0">
                <div>
                   <h1 className="text-[36px] font-bold leading-none">{firstName} {lastName}</h1>
                   <p className="text-[#645D59] text-[20px] font-medium">
                      {(nickname || "").startsWith('@') ? nickname : (nickname ? `@${nickname}` : "")}
                   </p>
                </div>

                {bio && (
                    <div>
                        <h3 className="text-[20px] font-bold ">Описание</h3>
                        <p className="text-[#1A1A1A] text-[16px] leading-[1.6] whitespace-pre-wrap">
                           {bio}
                        </p>
                    </div>
                )}

                {interests.length > 0 && (
                    <div>
                        <h3 className="text-[20px] font-bold ">Интересы</h3>
                        <div className="flex flex-wrap gap-3">
                            {interests.map((tag, i) => (
                                <span key={i} className="border border-[#BDBDBD] px-3 py-1.5 rounded-lg text-[13px] font-bold 
                                text-[#FF6B35] bg-transparent">
                                    {tag}
                                </span>
                            ))}
                        </div>
                    </div>
                )}

                <div>
                    <h3 className="text-[20px] font-bold mb-4">Фотографии</h3>
                    <div className="flex flex-wrap gap-4">
                        {userPhotos.length > 0 ? (
                            userPhotos.map((photoUrl, i) => (
                                <div key={i} className="w-[150px] h-[150px] rounded-2xl overflow-hidden relative bg-gray-100 shadow-sm">
                                   <img 
                                      src={photoUrl} 
                                      alt={`User Photo ${i}`} 
                                      className="w-full h-full object-cover"
                                      onError={(e) => { e.target.onerror = null; e.target.style.display = 'none'; }} 
                                   />
                                </div>
                            ))
                        ) : (
                             <div className="text-gray-500 italic">Нет фотографий</div>
                        )}
                    </div>
                </div>
            </div>
         </div>
      </div>
      
      <Footer />
    </div>
  );
}
