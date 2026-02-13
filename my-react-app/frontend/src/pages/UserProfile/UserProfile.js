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

  // Shared action buttons (helper)
  const ActionButtons = () => (
     <div className="flex items-center gap-6 justify-center w-full mt-6 mb-2">
        <button className="text-[#FF6B35] hover:scale-110 transition bg-transparent border-none cursor-pointer flex items-center justify-center">
            <svg width="24" height="24" viewBox="0 0 41 41" fill="none" xmlns="http://www.w3.org/2000/svg">
                <path d="M20.3438 24.8965C28.5748 24.8965 33.343 27.3577 36.0508 30.0654C38.7924 32.807 39.5243 35.8989 39.5244 37.2959C39.5244 37.9401 39.3663 38.3461 39.1895 38.6113C39.0078 38.8838 38.7576 39.0807 38.4717 39.2236C38.1813 39.3688 37.8764 39.447 37.6348 39.4873C37.5169 39.5069 37.4211 39.5161 37.3594 39.5205C37.3288 39.5227 37.3071 39.524 37.2959 39.5244H3.3916C3.38052 39.524 3.35862 39.5227 3.32812 39.5205C3.26632 39.5161 3.16987 39.507 3.05176 39.4873C2.81005 39.447 2.50525 39.3688 2.21484 39.2236C1.92899 39.0807 1.67871 38.8838 1.49707 38.6113C1.32031 38.3461 1.16211 37.9399 1.16211 37.2959C1.16227 35.8989 1.89514 32.807 4.63672 30.0654C7.34459 27.3577 12.1128 24.8965 20.3438 24.8965ZM20.3438 1.16211C22.7329 1.16218 25.0244 2.11146 26.7139 3.80078C28.4034 5.49034 29.3525 7.78247 29.3525 10.1719C29.3525 12.5612 28.4034 14.8525 26.7139 16.542C25.0244 18.2315 22.7331 19.1806 20.3438 19.1807C17.9543 19.1807 15.6622 18.2316 13.9727 16.542C12.2833 14.8525 11.334 12.5611 11.334 10.1719C11.334 7.78247 12.2831 5.49034 13.9727 3.80078C15.6622 2.11126 17.9544 1.16211 20.3438 1.16211Z" stroke="#FF6B35" strokeWidth="2.3"/>
            </svg>
        </button>
        <button className="text-[#FF6B35] hover:scale-110 transition bg-transparent border-none cursor-pointer flex items-center justify-center p-1">
            <svg width="34" height="24" viewBox="0 0 46 41" fill="none" xmlns="http://www.w3.org/2000/svg">
                <path d="M21.8525 4.39258C16.1671 -1.20182 6.06707 0.868066 2.46973 7.59277C0.717406 10.8688 0.459659 15.3857 3.35645 20.8564C6.21577 26.2562 12.1453 32.5531 22.668 39.3057C33.1903 32.5539 39.1193 26.257 41.9785 20.8574C44.8753 15.3868 44.6176 10.87 42.8652 7.59375C39.2678 0.868621 29.1678 -1.20174 23.4824 4.39258L22.668 5.19531L21.8525 4.39258Z" stroke="#FF6B35" strokeWidth="2.3"/>
            </svg>
        </button>
        <button className="text-[#FF6B35] hover:scale-110 transition bg-transparent border-none cursor-pointer flex items-center justify-center">
            <svg width="34" height="24" viewBox="0 0 51 41" fill="none" xmlns="http://www.w3.org/2000/svg">
                <path d="M25.3428 4.3877C19.7436 -1.19337 9.79164 0.86187 6.24023 7.58691C4.5083 10.8666 4.2545 15.3883 7.11523 20.8613C9.93683 26.2593 15.7858 32.5528 26.1631 39.3008C36.5403 32.5535 42.3894 26.2601 45.2109 20.8623C48.0715 15.3896 47.8178 10.8677 46.0859 7.58789C42.5345 0.862422 32.5825 -1.19329 26.9834 4.3877L26.1631 5.20605L25.3428 4.3877Z" stroke="#FF6B35" strokeWidth="2.3"/>
                <path fillRule="evenodd" clipRule="evenodd" d="M50.2912 2.94469L2.00061 39.1157L0 36.1714L48.2906 0.00037384L50.2912 2.94469Z" fill="#FF6B35"/>
            </svg>
        </button>
     </div>
  );

  return (
    <div className="bg-[#FFFAF5] min-h-screen flex flex-col font-tt-norms text-[#1A1A1A]">
      <Header_Feed />
      
      <div className="flex-grow w-full max-w-[82%] mx-auto ">
         {/* Back Button */}
         <div className="py-2 px-4 md:px-0">
             <button onClick={() => navigate(-1)} className="text-[#645D59] text-[16px] flex items-center gap-2 hover:text-[#FF6B35] transition w-fit bg-transparent border-none cursor-pointer p-0">
                  <svg width="20" height="20" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg" className="rotate-0">
                        <path d="M19 12H5M5 12L12 19M5 12L12 5" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"/>
                  </svg>
                  Назад
            </button>
         </div>

         {/* Mobile Card Layout */}
         <div className="md:hidden flex flex-col items-center justify-center p-4">
             <div className="bg-white rounded-[20px] shadow-xl p-5 w-full max-w-sm flex flex-col items-center text-center">
                 {/* Photo */}
                 <div className="w-full flex justify-center mb-4">
                     <div className="w-[200px] h-[140px] rounded-[10px_10px_100px_100px] overflow-hidden relative shadow-sm bg-gray-200">
                        <img 
                            src={resolveAvatarUrl(avatarUrl)} 
                            alt={`${firstName} ${lastName}`} 
                            style={{ objectPosition: '50% 22%' }}
                            className="w-full h-full object-cover"
                            onError={(e) => { e.target.onerror = null; e.target.src = '/avatars/default-avatar.jpg'; }}
                        />
                     </div>
                 </div>

                 {/* Name & Details */}
                 <h2 className="text-[22px] font-bold leading-tight mb-1">{firstName} {lastName}</h2>
                 <p className="text-[#1A1A1A] text-[15px] font-medium mb-3">
                    {city || 'Город'}{age ? `, ${age} лет` : ''}, {jobTitle || 'Профессия'}
                 </p>

                 {/* Tags */}
                 <div className="flex flex-wrap justify-center gap-2 mb-4">
                    {interests.map((tag, i) => (
                        <span key={i} className="border border-[#FF6B35] text-[#FF6B35] px-3 py-1 rounded-[10px] text-[13px] font-bold bg-white">{tag}</span>
                    ))}
                 </div>

                 {/* Bio */}
                 <p className="text-[#1A1A1A] text-[14px] font-medium text-left w-full mb-4 px-1 leading-relaxed">
                    {bio || "Нет информации"}
                 </p>

                 {/* Actions */}
                 <ActionButtons />
             </div>
         </div>

         {/* Desktop Layout (hidden on mobile) */}
         <div className="hidden md:flex flex-col lg:flex-row gap-6 items-start mt-2">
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
                      <span className="font-bold text-[#2A2422]">Дата рождения</span> 
                      <span className="text-[#645D59] text-right">{birthDate ? new Date(birthDate).toLocaleDateString('ru-RU') : 'Не указана'}</span> 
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
