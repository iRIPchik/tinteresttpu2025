import React, { useState, useEffect } from 'react';
import { useParams, useNavigate } from 'react-router-dom';
import Header_Prof from '../../components/Header_Prof';
import Footer from '../../components/Footer';
import { resolveAvatarUrl } from '../../utils/avatar';
import Header_Feed from '../../components/Header_Feed';
import { API_BASE } from '../../config';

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
        const response = await fetch(`${API_BASE}/api/Profile/by-id/${userId}`, {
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
      birthDate, // Add birthDate
      avatarUrl, 
      friendsCount, 
      onboarding,
      photos
  } = userData;

  // Extract interests from onboarding data
  const interests = (onboarding || []).flatMap(q => q.selected?.map(s => s.text) || []);
  
  // Prepare photos
  const userPhotos = (photos || []).map(p => resolveAvatarUrl(p.url || p.Url));

  return (
    <div className="bg-[#FFFAF5] min-h-screen flex flex-col font-tt-norms text-[#1A1A1A]">
      <Header_Feed />
      
      <div className="flex-grow w-full max-w-[90%] md:max-w-[82%] mx-auto pb-20 md:pb-0">
         {/* Back Button */}
         <div className="py-6">
             <button onClick={() => navigate(-1)} className="text-[#645D59] text-[16px] flex items-center gap-2 hover:text-[#FF6B35] transition w-fit bg-transparent border-none cursor-pointer p-0">
                  <svg width="20" height="20" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg" className="rotate-0">
                        <path d="M19 12H5M5 12L12 19M5 12L12 5" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"/>
                  </svg>
                  Назад
            </button>
         </div>

         {/* Main Profile Card (Header) */}
         <div className="bg-white rounded-[30px] p-6 shadow-sm mb-8">
            <div className="flex flex-row gap-6 items-start">
                
                {/* Photo (Left) */}
                <div className="flex-shrink-0">
                    <div className="w-[120px] h-[120px] sm:w-[150px] sm:h-[150px] rounded-[20px] overflow-hidden bg-gray-200">
                        <img 
                            src={resolveAvatarUrl(avatarUrl)} 
                            alt={`${firstName} ${lastName}`} 
                            className="w-full h-full object-cover"
                            onError={(e) => { e.target.onerror = null; e.target.src = '/avatars/default-avatar.jpg'; }}
                        />
                    </div>
                </div>

                {/* Info (Right) */}
                <div className="flex-grow min-w-0">
                    <h1 className="text-[24px] sm:text-[32px] font-bold leading-tight mb-1 text-[#1A1A1A]">
                        {firstName} {lastName}
                    </h1>
                    <p className="text-[#9CA3AF] text-[14px] sm:text-[16px] font-medium mb-4">
                        {(nickname || "").startsWith('@') ? nickname : (nickname ? `@${nickname}` : "")}
                    </p>

                    <div className="grid grid-cols-[auto_1fr] sm:grid-cols-[max-content_auto] gap-x-4 sm:gap-x-8  text-[14px] sm:text-[15px]">
                        <div className="contents">
                            <span className="font-bold text-[#1A1A1A]">Дата рождения</span>
                            <span className="text-[#6B7280] text-right sm:text-left">{birthDate ? new Date(birthDate).toLocaleDateString('ru-RU') : 'Не указана'}</span>
                        </div>
                        <div className="contents">
                             <span className="font-bold text-[#1A1A1A]">Профессия</span>
                             <span className="text-[#6B7280] text-right sm:text-left">{jobTitle || 'Не указана'}</span>
                        </div>
                        <div className="contents">
                             <span className="font-bold text-[#1A1A1A]">Город</span>
                             <span className="text-[#6B7280] text-right sm:text-left">{city || 'Не указан'}</span>
                        </div>
                        <div className="contents">
                             <span className="font-bold text-[#1A1A1A]">Единомышленники</span>
                             <span className="text-[#6B7280] text-right sm:text-left">{friendsCount ?? 0}</span>
                        </div>
                    </div>
                    
                
                </div>
            </div>
         </div>

         {/* Content Sections */}
         <div className="space-y-8 pl-2">
             
             {/* Bio */}
             {bio && (
                 <div>
                     <h3 className="text-[20px] font-bold mb-3 text-[#1A1A1A]">Описание</h3>
                     <p className="text-[#4B5563] text-[16px] leading-relaxed whitespace-pre-wrap">
                        {bio}
                     </p>
                 </div>
             )}

             {/* Interests / Tags */}
             {interests.length > 0 && (
                 <div>
                      <div className="flex flex-wrap gap-2">
                         {interests.map((tag, i) => (
                             <span key={i} className="border border-[#FF6B35] text-[#FF6B35] px-4 py-1.5 rounded-[12px] text-[14px] font-medium bg-transparent">
                                 {tag}
                             </span>
                         ))}
                      </div>
                 </div>
             )}

             {/* Photos */}
             <div>
                 <h3 className="text-[20px] font-bold mb-4 text-[#1A1A1A]">Фотографии</h3>
                 <div className="flex flex-wrap gap-4">
                     {userPhotos.length > 0 ? (
                         userPhotos.map((photoUrl, i) => (
                             <div key={i} className="w-[100px] h-[100px] sm:w-[150px] sm:h-[150px] rounded-2xl overflow-hidden relative bg-gray-100 shadow-sm transition hover:scale-105 duration-200">
                                <img 
                                   src={photoUrl} 
                                   alt={`User Photo ${i}`} 
                                   className="w-full h-full object-cover"
                                   onError={(e) => { e.target.onerror = null; e.target.style.display = 'none'; }} 
                                />
                             </div>
                         ))
                     ) : (
                          <div className="text-gray-400 italic">Нет фотографий</div>
                     )}
                 </div>
             </div>
         </div>

      </div>
      
      <Footer />
    </div>
  );
}
