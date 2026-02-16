import React, { useState, useEffect } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import Header from '../../components/Header';
import Header_Feed from '../../components/Header_Feed';
import Footer from '../../components/Footer';
import 'bootstrap-icons/font/bootstrap-icons.css';
import Фото_профиль from './Фото_профиль.jpeg';
import Header_Prof from '../../components/Header_Prof';
import { resolveAvatarUrl, withAvatarFallback } from '../../utils/avatar';
import { API_BASE } from '../../config';

function Profile() {
  const navigate = useNavigate();
  const [userData, setUserData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [friendsCount, setFriendsCount] = useState(null);
  const [showPhotoMenu, setShowPhotoMenu] = useState(false);
  const [showLogoutModal, setShowLogoutModal] = useState(false);

  useEffect(() => {
    const fetchProfile = async () => {
      const token = localStorage.getItem('token');
      
      if (!token) {
        navigate('/log_in');
        return;
      }

      try {
        const response = await fetch(`${API_BASE}/api/Profile/me`, {
          method: 'GET',
          headers: {
            'Authorization': `Bearer ${token}`,
            'Content-Type': 'application/json'
          }
        });

        if (response.status === 401) {
          // Токен истек или невалиден
          localStorage.removeItem('token');
          localStorage.removeItem('user');
          navigate('/log_in');
          return;
        }

        if (!response.ok) {
          throw new Error('Failed to fetch profile');
        }

        const data = await response.json();
        setUserData(data);
        // fetch mutual likes count from LikesController
        try {
          const token = localStorage.getItem('token');
          if (token) {
            const likesResp = await fetch(`${API_BASE}/api/Likes/mutual-likes`, {
              headers: { 'Authorization': `Bearer ${token}` }
            });
            if (likesResp.ok) {
              const likes = await likesResp.json();
              setFriendsCount(Array.isArray(likes) ? likes.length : data.friendsCount ?? 0);
            } else {
              setFriendsCount(data.friendsCount ?? 0);
            }
          } else {
            setFriendsCount(data.friendsCount ?? 0);
          }
        } catch (e) {
          console.warn('Failed to fetch mutual likes', e);
          setFriendsCount(data.friendsCount ?? 0);
        }
      } catch (error) {
        console.error('Error fetching profile:', error);
      } finally {
        setLoading(false);
      }
    };

    fetchProfile();
  }, [navigate]);

  const handleLogout = () => {
    setShowLogoutModal(true);
  };

  const confirmLogout = () => {
    localStorage.removeItem('token');
    localStorage.removeItem('user');
    navigate('/log_in');
  };

  if (loading) {
    return <div className="flex justify-center items-center min-h-screen">Загрузка...</div>;
  }

  const firstName = userData?.firstName || "";
  const lastName = userData?.lastName || "";
  const birthDate = userData?.birthDate ? new Date(userData.birthDate).toLocaleDateString('ru-RU') : "";
  
  // Safe avatar resolution
  const avatarUrl = userData?.avatarUrl ? resolveAvatarUrl(userData.avatarUrl) : Фото_профиль;

  // Use photos from user data if available, or fallbacks if empty
  // Assuming the API returns a list of photo URLs in userData.photos
  // If not, we simulate a list if 'userData' is present but has no photos for demo purposes?
  // User asked "Other photos will come...". Let's try to map real photos.
  
  // Logic to show photos
  const allPhotos = (userData?.photos || []).map(p => {
    if (typeof p === 'string') return resolveAvatarUrl(p);
    return resolveAvatarUrl(p.url || p.Url);
  });
  
  // displayPhotos should be empty if there are no photos, 
  // OR if we want to show placeholders, we should use a flag. 
  // User requested "white background" instead of gray placeholders if empty,
  // or just hidden if completely empty?
  // "когда в профиле нет фотографий то в данном разделе они не отображаются и даже вот эти фото" 
  // -> implies they want to see empty slots but NOT gray silhouettes.
  // "убери вообще эти фотографии и вместо них белый фон" -> implies white placeholders.
  
  const displayPhotos = allPhotos.length > 0 ? allPhotos.slice(0, 5) : Array(5).fill(null); 
  const extraPhotosCount = Math.max(0, allPhotos.length - 5);

  // Extract interests from onboarding data
  const interests = (userData?.onboarding && userData.onboarding.length > 0)
      ? userData.onboarding.flatMap(q => q.selected?.map(s => s.text) || [])
      : [];

  const description = userData?.description || userData?.bio || "";


  return (
    <div className="bg-[#FFFAF5] min-h-screen flex flex-col font-tt-norms text-[#1A1A1A]">
      {/* Desktop Header */}
      <div className="hidden md:block">
        <Header_Prof />
      </div>
      {/* Mobile Header */}
      <div className="md:hidden">
         <Header_Prof />
      </div>
      
      <div className="flex-grow w-full max-w-[90%] md:max-w-[82%] mx-auto pb-20 md:pb-0">
         {/* Back Button (Desktop) */}
         <button onClick={() => navigate(-1)} className="hidden md:flex text-[#645D59] text-[16px] items-center gap-2 hover:text-[#FF6B35] transition w-fit  bg-transparent border-none cursor-pointer ">
           <svg width="20" height="20" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg">
                <path d="M19 12H5M5 12L12 19M5 12L12 5" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"/>
           </svg>
           Назад
         </button>

         {/* Mobile View */}
         <div className="md:hidden flex flex-col w-full pb-8 space-y-6">
            
            {/* 1. Header Card (White Background) */}
            <div className="bg-white rounded-[24px] p-4 shadow-sm w-full flex flex-col relative">
                
                <div className="flex gap-4">
                    {/* Left: Avatar */}
                    <div className="w-[124px] h-[124px] flex-shrink-0 rounded-[16px] overflow-hidden bg-gray-100">
                       <img 
                          src={avatarUrl} 
                          alt="Avatar" 
                          className="w-full h-full object-cover"
                          onError={(e) => { e.target.onerror = null; e.target.src = Фото_профиль; }} 
                       />
                    </div>

                    {/* Right: Info */}
                    <div className="flex-grow min-w-0 flex flex-col gap-1">
                        
                        {/* Name & Nickname */}
                        <div>
                            <h2 className="text-[20px] font-bold text-[#1A1A1A] leading-tight break-words">
                                {firstName} {lastName}
                            </h2>
                            <div className="text-[#808080] text-[13px] font-medium truncate mb-2">
                                {(userData?.username || userData?.nickname || "").startsWith('@') 
                                    ? (userData?.username || userData?.nickname) 
                                    : `@${(userData?.username || userData?.nickname || "username").replace(/^@/, '')}`}
                            </div>
                        </div>

                         {/* Edit Profile Button (Inside Card) */}
                         <Link to="/edit-profile" className="flex items-center gap-2 text-[#FF6B35] text-[13px] font-bold hover:opacity-80 transition bg-transparent mb-1 p-0 h-auto self-start border-none">
                            <svg width="14" height="14" viewBox="0 0 23 22" fill="none" xmlns="http://www.w3.org/2000/svg">
                                <path d="M17.4588 0.20197C17.5256 0.137948 17.6049 0.0871543 17.6922 0.0524969C17.7795 0.0178396 17.8731 0 17.9677 0C18.0622 0 18.1558 0.0178396 18.2431 0.0524969C18.3305 0.0871543 18.4098 0.137948 18.4765 0.20197L22.7888 4.32679C22.8558 4.39065 22.9089 4.46651 22.9451 4.55003C22.9813 4.63355 23 4.72309 23 4.81352C23 4.90394 22.9813 4.99348 22.9451 5.077C22.9089 5.16052 22.8558 5.23639 22.7888 5.30025L8.41448 19.0496C8.3455 19.1152 8.26335 19.1666 8.17299 19.2009L0.985803 21.9508C0.855192 22.0008 0.712109 22.013 0.574293 21.986C0.436477 21.9589 0.309988 21.8938 0.210508 21.7986C0.111028 21.7035 0.0429317 21.5825 0.0146609 21.4507C-0.0136098 21.3189 -0.000811566 21.182 0.051469 21.0571L2.92634 14.1824C2.96218 14.0959 3.01597 14.0173 3.08446 13.9514L17.4588 0.20197ZM16.1091 3.43858L19.4051 6.59132L21.2637 4.81352L17.9677 1.66078L16.1091 3.43858ZM18.3889 7.5634L15.0928 4.41066L5.74947 13.3478V13.7506H6.46819C6.6588 13.7506 6.84161 13.8231 6.9764 13.952C7.11118 14.0809 7.18691 14.2558 7.18691 14.4381V15.1256H7.90562C8.09624 15.1256 8.27905 15.198 8.41384 15.3269C8.54862 15.4558 8.62434 15.6307 8.62434 15.813V16.5005H9.04551L18.3889 7.5634ZM4.35803 14.6787L4.20566 14.8245L2.00926 20.0781L7.50171 17.9772L7.65407 17.8314C7.51697 17.7824 7.39877 17.6946 7.31529 17.5796C7.23181 17.4646 7.18702 17.328 7.18691 17.188V16.5005H6.46819C6.27757 16.5005 6.09476 16.4281 5.95998 16.2992C5.82519 16.1702 5.74947 15.9954 5.74947 15.813V15.1256H5.03075C4.88439 15.1255 4.74155 15.0826 4.62134 15.0028C4.50112 14.9229 4.40926 14.8099 4.35803 14.6787Z" fill="#FF6B35"/>
                            </svg>
                            <span className="leading-none pt-[1px]" style={{textDecoration: 'none'}}>Редактировать профиль</span>
                         </Link>

                        {/* Meta Data Grid */}
                        <div className="grid grid-cols-[max-content_1fr] gap-x-3 gap-y-1 text-[12px] mt-2">
                             
                            {/* Email if available (like in ref) */}
                            {userData?.email && (
                                <>
                                    <span className="font-bold text-[#1A1A1A]">Почта</span>
                                    <span className="text-[#645D59] text-right truncate" title={userData.email}>{userData.email}</span>
                                </>
                            )}
                            
                            {/* Birth Date */}
                            <span className="font-bold text-[#1A1A1A]">Дата рождения</span>
                            <span className="text-[#645D59] text-right truncate">{birthDate || '—'}</span>

                            {/* Profession */}
                            <span className="font-bold text-[#1A1A1A]">Профессия</span>
                            <span className="text-[#645D59] text-right truncate">{userData?.jobTitle || userData?.profession || '—'}</span>

                            {/* City */}
                            <span className="font-bold text-[#1A1A1A]">Город</span>
                            <span className="text-[#645D59] text-right truncate">{userData?.city || '—'}</span>
                            
                        </div>

                         {/* Logout Button (Centered at bottom inside card) */}
                         <div className="flex justify-center w-full mt-4">
                            <button onClick={handleLogout} className="flex items-center gap-2 text-[#671F05] text-[15px] font-bold hover:text-[#FF6B35] transition bg-transparent border-none p-0 cursor-pointer">
                               <i className="bi bi-box-arrow-right text-[18px]"></i>
                               <span className="pt-[1px]">Выйти из профиля</span>
                            </button>
                        </div>
                    </div>
                </div>
            </div>

            {/* 2. Description (Separate Title + Text) */}
            {description && (
                <div className="flex flex-col gap-2">
                    <h3 className="text-[22px] font-bold text-[#1A1A1A] m-0">Описание</h3>
                    <p className="text-[15px] text-[#413C3A] leading-relaxed whitespace-pre-wrap">
                        {description}
                    </p>
                </div>
            )}

            {/* 3. Interests (Below Description) */}
            {interests.length > 0 && (
                <div className="flex flex-wrap gap-2">
                    {interests.map((tag, idx) => (
                      <span key={idx} className="bg-white border text-[#1A1A1A] border-[#FFD8CC] px-3 py-1.5 rounded-[8px] text-[13px] font-bold shadow-sm">
                          {tag}
                      </span>
                   ))}
                </div>
            )}

            {/* 4. Photos (Below Interests) */}
            <div className="flex flex-col gap-3">
               <h3 className="text-[22px] font-bold text-[#1A1A1A] m-0">Фотографии</h3>
               <div className="grid grid-cols-3 gap-2">
                  {/* Reuse displayPhotos logic but customized for mobile grid */}
                  {displayPhotos.length > 0 && displayPhotos.slice(0, 3).map((p, idx) => (
                      <div key={idx} className="aspect-square rounded-[12px] overflow-hidden bg-white shadow-sm relative">
                        {p ? (
                             <img src={p} className="w-full h-full object-cover" alt={`photo${idx}`} />
                        ) : null}
                         {/* Show +count on the last one if there are more */}
                         {idx === 2 && extraPhotosCount > 2 && (
                             <div className="absolute inset-0 bg-black/40 flex items-center justify-center text-white text-lg font-bold backdrop-blur-[2px]">
                                 +{extraPhotosCount + (displayPhotos.length > 3 ? (displayPhotos.length - 3) : 0)}
                             </div>
                         )}
                      </div>
                  ))}
               </div>
            </div>

         </div>


         {/* Desktop View */}
         <div className="hidden md:flex flex-col lg:flex-row gap-6 items-start">
            {/* Left Column - Fixed Width */}
            <div className="w-full lg:w-[340px] bg-white rounded-[30px] p-8 shadow-sm flex flex-col gap-4 flex-shrink-0">
               <div className="w-full aspect-square rounded-2xl overflow-hidden shadow-sm relative bg-gray-200">
                   <img 
                      src={avatarUrl} 
                      alt="Avatar" 
                      className="w-full h-full object-cover"
                      onError={(e) => { e.target.onerror = null; e.target.src = Фото_профиль; }} 
                   />
               </div>
               
               <Link to="/edit-profile" className="flex font-tt-norms items-center justify-center gap-2 text-[#FF6B35] text-[16px] font-bold hover:opacity-80 transition w-full">
                   <svg width="16" height="16" viewBox="0 0 23 22" fill="none" xmlns="http://www.w3.org/2000/svg">
<path d="M17.4588 0.20197C17.5256 0.137948 17.6049 0.0871543 17.6922 0.0524969C17.7795 0.0178396 17.8731 0 17.9677 0C18.0622 0 18.1558 0.0178396 18.2431 0.0524969C18.3305 0.0871543 18.4098 0.137948 18.4765 0.20197L22.7888 4.32679C22.8558 4.39065 22.9089 4.46651 22.9451 4.55003C22.9813 4.63355 23 4.72309 23 4.81352C23 4.90394 22.9813 4.99348 22.9451 5.077C22.9089 5.16052 22.8558 5.23639 22.7888 5.30025L8.41448 19.0496C8.3455 19.1152 8.26335 19.1666 8.17299 19.2009L0.985803 21.9508C0.855192 22.0008 0.712109 22.013 0.574293 21.986C0.436477 21.9589 0.309988 21.8938 0.210508 21.7986C0.111028 21.7035 0.0429317 21.5825 0.0146609 21.4507C-0.0136098 21.3189 -0.000811566 21.182 0.051469 21.0571L2.92634 14.1824C2.96218 14.0959 3.01597 14.0173 3.08446 13.9514L17.4588 0.20197ZM16.1091 3.43858L19.4051 6.59132L21.2637 4.81352L17.9677 1.66078L16.1091 3.43858ZM18.3889 7.5634L15.0928 4.41066L5.74947 13.3478V13.7506H6.46819C6.6588 13.7506 6.84161 13.8231 6.9764 13.952C7.11118 14.0809 7.18691 14.2558 7.18691 14.4381V15.1256H7.90562C8.09624 15.1256 8.27905 15.198 8.41384 15.3269C8.54862 15.4558 8.62434 15.6307 8.62434 15.813V16.5005H9.04551L18.3889 7.5634ZM4.35803 14.6787L4.20566 14.8245L2.00926 20.0781L7.50171 17.9772L7.65407 17.8314C7.51697 17.7824 7.39877 17.6946 7.31529 17.5796C7.23181 17.4646 7.18702 17.328 7.18691 17.188V16.5005H6.46819C6.27757 16.5005 6.09476 16.4281 5.95998 16.2992C5.82519 16.1702 5.74947 15.9954 5.74947 15.813V15.1256H5.03075C4.88439 15.1255 4.74155 15.0826 4.62134 15.0028C4.50112 14.9229 4.40926 14.8099 4.35803 14.6787Z" fill="#FF6B35"/>
</svg>

                   Редактировать анкету
               </Link>

               <div className="flex flex-col text-[14px]">
                  <div className="flex justify-between items-start"> 
                      <span className="font-bold text-[#2A2422]">Почта</span> 
                      <span className="text-[#645D59] text-right truncate max-w-[180px]" title={userData?.email}>{userData?.email}</span> 
                  </div>
                  <div className="flex justify-between items-start"> 
                      <span className="font-bold text-[#2A2422]">Дата рождения</span> 
                      <span className="text-[#645D59] text-right">{birthDate}</span> 
                  </div>
                  <div className="flex justify-between items-start"> 
                      <span className="font-bold text-[#2A2422]">Профессия</span> 
                      <span className="text-[#645D59] text-right">{userData?.jobTitle || userData?.profession}</span> 
                  </div>
                  <div className="flex justify-between items-start"> 
                      <span className="font-bold text-[#2A2422]">Город</span> 
                      <span className="text-[#645D59] text-right">{userData?.city}</span> 
                  </div>
               </div>

               <button onClick={handleLogout} className="flex font-tt-norms items-center justify-center gap-2 text-[#671F05] text-[16px] font-bold hover:text-[#FF6B35] transition mt-2 w-full">
                   <i className="bi bi-box-arrow-right text-[18px]"></i>
                   Выйти из профиля
               </button>
            </div>

            {/* Right Column - Fluid */}
            <div className="flex-1 flex flex-col gap-6 max-w-6xl pt-8 min-w-0">
                <div>
                   <h1 className="text-[30px] font-bold leading-none ">{firstName} {lastName}</h1>
                   <p className="text-[#645D59] text-[18px] font-medium">
                      {
                        (userData?.username || userData?.nickname || "").startsWith('@') 
                          ? (userData?.username || userData?.nickname) 
                          : `@${(userData?.username || userData?.nickname || "username")}`
                      }
                   </p>
                </div>

                <div>
                   <h3 className="font-bold text-[24px] mb-0">Описание</h3>
                   <div className="text-[15px] text-[#413C3A] leading-relaxed max-w-2xl whitespace-pre-wrap">
                      {description}
                   </div>
                </div>

                <div className="flex flex-wrap gap-2">
                   {interests.map((tag, idx) => (
                      <span key={idx} className="border border-[#FF6B35] px-3 py-1.5 rounded-lg text-[13px] font-bold text-[#413C3A] bg-transparent">
                          {tag}
                      </span>
                   ))}
                </div>

                <div>
                   <h3 className="font-bold text-[24px]">Фотографии</h3>
                   <div className="flex gap-4 overflow-x-auto pb-2 scrollbar-hide">
                      {displayPhotos.map((p, idx) => (
                         <div key={idx} className={`${idx < 4 ? 'w-[110px]' : 'w-[60px]'} h-[120px] rounded-md overflow-hidden flex-shrink-0 relative ${!p ? 'bg-transparent' : ''}`}>
                            {p ? (
                                <img src={p} className="w-full h-full object-cover" alt={`photo${idx}`} />
                            ) : (
                                // White placeholder or transparent
                                <div className="w-full h-full bg-[#FFFAF5]"></div>
                            )}
                            {idx === 4 && extraPhotosCount > 0 && (
                                <div className="absolute inset-0 bg-black/40 flex items-center justify-center text-white text-xl font-bold backdrop-blur-[2px]">
                                    +{extraPhotosCount}
                                </div>
                            )}
                         </div>
                      ))}
                   </div>
                </div>
            </div>
         </div>
      </div>

      {showLogoutModal && (
        <div className="fixed inset-0 z-50 flex items-center justify-center">
            {/* Backdrop with blur */}
            <div className="absolute inset-0 bg-black/20 backdrop-blur-sm" onClick={() => setShowLogoutModal(false)}></div>
            
            {/* Modal Content */}
            <div className="bg-white rounded-2xl p-8 shadow-2xl z-10 max-w-[500px] w-full flex flex-col items-center animate-in fade-in zoom-in-95 duration-200 mx-4">
                <h2 className="text-[26px] font-medium text-[#1A1A1A] text-center leading-tight mb-10 font-tt-norms">
                    Действительно хочешь выйти<br/>из профиля?
                </h2>
                
                <div className="flex gap-6 w-full justify-center">
                    <button 
                        onClick={confirmLogout}
                        className="border-[1.5px] border-[#CCC] rounded-2xl px-10 py-3 text-[20px] font-medium text-[#1A1A1A] hover:bg-gray-50 transition w-[110px]"
                    >
                        Да
                    </button>
                    <button 
                        onClick={() => setShowLogoutModal(false)}
                        className="bg-[#FF7A50] rounded-2xl px-8 py-3 text-[20px] font-medium text-[#FFFAF5] hover:bg-[#FF6B35] transition w-[190px]"
                    >
                        Нет, остаться
                    </button>
                </div>
            </div>
        </div>
      )}

      <Footer />
    </div>
  );
}

export default Profile;
