import React, { useState, useRef } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import Header_Prof from '../../components/Header_Prof';
import Footer from '../../components/Footer';
import 'bootstrap-icons/font/bootstrap-icons.css';
import ProfilePhotoPlaceholder from '../Profile/Фото_профиль.jpeg';
import { resolveAvatarUrl, withAvatarFallback } from '../../utils/avatar';
import { API_BASE } from '../../config';

function EditProfile() {
  const navigate = useNavigate();
  const [showPhotoMenu, setShowPhotoMenu] = useState(false);
  const [showPhotoModal, setShowPhotoModal] = useState(false);
  const normalizeNicknameBody = (value) =>
    (value || '')
      .trim()
      .replace(/^@+/, '')
      .replace(/[^a-zA-Z0-9_.-]/g, '');

    const [avatarUrl, setAvatarUrl] = useState(ProfilePhotoPlaceholder);
    const [currentPhotoId, setCurrentPhotoId] = useState(null); // ID фото, которое сейчас в большом превью
    const [galleryPhotos, setGalleryPhotos] = useState([]); // Array of objects { id, url, isPrimary }
    const fileInputRef = useRef(null);
    const galleryInputRef = useRef(null);
    const [onboarding, setOnboarding] = useState(null);

    // State for form fields
    const [firstName, setFirstName] = useState(localStorage.getItem('firstName') || "Елизавета");
    const [lastName, setLastName] = useState(localStorage.getItem('lastName') || "Хорошко");
    const [username, setUsername] = useState(localStorage.getItem('username') || "Eliza.Bet");
    const [email, setEmail] = useState(localStorage.getItem('email') || "lizokkhoroshko@gmail.com");
    const [phoneNumber, setPhoneNumber] = useState(localStorage.getItem('phoneNumber') || "");
    
    const [city, setCity] = useState("");
    const [profession, setProfession] = useState("");
    const [birthDate, setBirthDate] = useState("");
    const [bio, setBio] = useState("");
    const [citySuggestions, setCitySuggestions] = useState([]);
    const [showCitySuggestions, setShowCitySuggestions] = useState(false);
    const cityDebounceRef = useRef(null);
    const cityAbortRef = useRef(null);

    // Load profile from server
    React.useEffect(() => {
        const fetchProfile = async () => {
            const token = localStorage.getItem('token');
            if (!token) return;
            try {
                const resp = await fetch(`${API_BASE}/api/Profile/me`, {
                    method: 'GET',
                    headers: { 'Authorization': `Bearer ${token}` }
                });
                if (!resp.ok) return;
                const data = await resp.json();
                if (data) {
                    setFirstName(data.firstName || "");
                    setLastName(data.lastName || "");
                    
                    const uname = normalizeNicknameBody(data.username || data.nickname || "");
                    setUsername(uname);

                    setEmail(data.email || "");
                    setPhoneNumber(data.phoneNumber || "");
                    setCity(data.city || "");
                    setProfession(data.profession || data.jobTitle || "");
                    
                    if (data.birthDate) {
                        const dateObj = new Date(data.birthDate);
                        // Format to YYYY-MM-DD for input type="date" or just keep string if text
                        // Let's use text input with DD.MM.YYYY format pref, but for editing, standard date input is easier,
                        // or text input if we want to match style exactly. 
                        // API usually returns ISO. Let's try to format it nicely.
                        setBirthDate(dateObj.toLocaleDateString('ru-RU')); 
                    }

                    setBio(data.description || data.bio || "");
                    if (data.avatarUrl) setAvatarUrl(resolveAvatarUrl(data.avatarUrl));
                    
                    if (data.photos && Array.isArray(data.photos)) {
                       // Map each photo. If new object format, it has (id, url, isPrimary). If old (string), map to object.
                       const mapped = data.photos.map(p => {
                           if (typeof p === 'string') return { id: null, url: resolveAvatarUrl(p), isPrimary: false };
                           return { ...p, url: resolveAvatarUrl(p.url || p.Url) };
                       });
                       setGalleryPhotos(mapped);
                       
                       // Find if current avatarUrl matches any photo to set ID
                        const current = mapped.find(p => p.isPrimary || p.url === resolveAvatarUrl(data.avatarUrl));
                        if(current) setCurrentPhotoId(current.id || current.Id);
                    }
                    setOnboarding(data.onboarding || null);
                }
            } catch (e) {
                console.error('Failed to load profile in EditProfile:', e);
            }
        };
        fetchProfile();
    }, []);

    const handleSave = async () => {
        const token = localStorage.getItem('token');
        const nicknameBody = normalizeNicknameBody(username);
        if (!nicknameBody) {
            alert('Никнейм обязателен');
            return;
        }
        const payload = {
            FirstName: firstName,
            LastName: lastName,
            // Гарантируем формат @nickname
            Nickname: `@${nicknameBody}`,
            Bio: bio,
            JobTitle: profession,
            City: city,
            PhoneNumber: phoneNumber
        };

        // Parse birthDate
        // Assuming input is DD.MM.YYYY
        if (birthDate) {
             const parts = birthDate.split('.');
             if (parts.length === 3) {
                 const d = parts[0].trim().padStart(2, '0');
                 const m = parts[1].trim().padStart(2, '0');
                 const y = parts[2].trim();
                 if (!isNaN(parseInt(d)) && !isNaN(parseInt(m)) && !isNaN(parseInt(y))) {
                    // Send YYYY-MM-DD because backend expects DateOnly
                    payload.BirthDate = `${y}-${m}-${d}`;
                 }
             } else {
                 // Try parsing as standard date
                 const d = new Date(birthDate);
                 if (!isNaN(d.getTime())) {
                     // extract YYYY-MM-DD
                     payload.BirthDate = d.toISOString().split('T')[0];
                 }
             }
        }

        if (!token) {
            localStorage.setItem('firstName', firstName);
            localStorage.setItem('lastName', lastName);
            localStorage.setItem('username', nicknameBody);
            localStorage.setItem('email', email);
            localStorage.setItem('phoneNumber', phoneNumber);
            localStorage.setItem('city', city);
            localStorage.setItem('profession', profession);
            localStorage.setItem('birthDate', birthDate);
            localStorage.setItem('bio', bio);
            navigate('/profile');
            return;
        }

        try {
            // 1. If we have a selected photo, make it primary
            if (currentPhotoId) {
                // We don't block saving profile if this fails, but it's good to await
                await fetch(`${API_BASE}/api/Profile/avatars/${currentPhotoId}/primary`, {
                    method: 'PUT',
                    headers: { 'Authorization': `Bearer ${token}` }
                }).catch(err => console.error("Failed to set primary avatar", err));
            }

            // 2. Save profile fields
            const res = await fetch(`${API_BASE}/api/Profile/me`, {
                method: 'PUT',
                headers: {
                    'Authorization': `Bearer ${token}`,
                    'Content-Type': 'application/json'
                },
                body: JSON.stringify(payload)
            });

             if (!res.ok) {
                const t = await res.text();
                alert('Ошибка при сохранении: ' + (t || res.statusText));
                return;
            }
            navigate('/profile');
        } catch (e) {
            console.error(e);
            alert('Не удалось сохранить профиль: ' + e.message);
        }
  };

  const handleFileSelect = () => {
        if (fileInputRef.current) fileInputRef.current.click();
  };

  const handleGalleryFileSelect = () => {
        if (galleryInputRef.current) galleryInputRef.current.click();
  };

  const handleFileChange = async (e) => {
        const files = e.target.files;
        if (!files || files.length === 0) return;
        const token = localStorage.getItem('token');
        if (!token) { alert('Нужна авторизация'); return; }

        const fd = new FormData();
        Array.from(files).forEach(f => fd.append('files', f));

        try {
            const resp = await fetch(`${API_BASE}/api/Profile/avatars?makePrimary=true`, {
                method: 'POST',
                headers: { 'Authorization': `Bearer ${token}` },
                body: fd
            });
            if (resp.ok) {
                 const data = await resp.json();
                 if (data.avatarUrl) setAvatarUrl(resolveAvatarUrl(data.avatarUrl));
                 
                 if (data.uploaded && data.uploaded.length > 0) {
                     // Since we uploaded with makePrimary=true, the LAST one is the primary one
                     const lastUploaded = data.uploaded[data.uploaded.length - 1];
                     const newId = lastUploaded.id || lastUploaded.Id;
                     
                     setCurrentPhotoId(newId);

                     const newPhotos = data.uploaded.map(u => ({ 
                         id: u.id || u.Id, 
                         url: resolveAvatarUrl(u.url || u.Url), 
                         isPrimary: (u.id || u.Id) === newId 
                     }));

                     setGalleryPhotos(prev => {
                         // Mark old photos as not primary
                         const oldPhotos = prev.map(p => ({ ...p, isPrimary: false }));
                         return [...newPhotos, ...oldPhotos];
                     });
                 } else {
                     alert("Фото не удалось загрузить или список пуст");
                 }
                 setShowPhotoMenu(false);
            } else {
                let errText = "Ошибка сервера при загрузке фото";
                try {
                    const errorText = await resp.text();
                    errText = errorText || errText;
                } catch(e) {}
                console.error("Upload error:", errText);
                alert(errText);
            }
        } catch (e) {
            console.error(e);
            alert("Ошибка сети при смене фото");
        } finally {
            if (fileInputRef.current) fileInputRef.current.value = '';
        }
  };

  const handleGalleryFileChange = async (e) => {
        const files = e.target.files;
        if (!files || files.length === 0) return;
        const token = localStorage.getItem('token');
        if (!token) { alert('Нужна авторизация'); return; }

        const fd = new FormData();
        Array.from(files).forEach(f => fd.append('files', f));

        try {
            // makePrimary=false -> just add to gallery
            const resp = await fetch(`${API_BASE}/api/Profile/avatars?makePrimary=false`, {
                method: 'POST',
                headers: { 'Authorization': `Bearer ${token}` },
                body: fd
            });
            if (resp.ok) {
                 const data = await resp.json();
                 if (data.uploaded && data.uploaded.length > 0) {
                     const newPhotos = data.uploaded.map(u => ({ 
                         id: u.id || u.Id, 
                         url: resolveAvatarUrl(u.url || u.Url), 
                         isPrimary: false 
                     }));
                     // Add new photos at the beginning (Newest First)
                     setGalleryPhotos(prev => [...newPhotos, ...prev]);
                 } 
                 setShowPhotoMenu(false);
            } else {
                alert("Ошибка при загрузке фото");
            }
        } catch (e) {
            console.error(e);
            alert("Ошибка сети");
        } finally {
            if (galleryInputRef.current) galleryInputRef.current.value = '';
        }
  };

  const handleDeleteAvatar = async () => {
        const token = localStorage.getItem('token');
        if (!token) return;
        
        // If we are deleting a specific photo (currentPhotoId) which is NOT the main avatar
        // OR if the endpoint only supports deleting the *current* avatar...
        // My backend endpoint DELETE /avatar deletes the *current primary* avatar or resets it.
        // It does NOT take an ID.
        // Wait, I also have DELETE /avatars/{id}.
        // If I am viewing a non-primary photo, I should use DELETE /avatars/{id}.
        // If I am viewing the primary photo, I can use DELETE /avatar or DELETE /avatars/{id}.
        
        if (!window.confirm("Удалить фото?")) return;

        // If we have an ID for the current view, use it
        if (currentPhotoId) {
             try {
                const resp = await fetch(`${API_BASE}/api/Profile/avatars/${currentPhotoId}`, {
                    method: 'DELETE',
                    headers: { 'Authorization': `Bearer ${token}` }
                });
                if (resp.ok) {
                    setGalleryPhotos(prev => prev.filter(p => p.id !== currentPhotoId));
                    if (avatarUrl === ProfilePhotoPlaceholder) {
                        // it was default?
                    } else {
                        // If it was primary, the backend might have promoted another.
                        // We need to refresh or guess.
                        // Let's just reset view to default or first available
                         setAvatarUrl(ProfilePhotoPlaceholder);
                         setCurrentPhotoId(null);
                    }
                    setShowPhotoMenu(false);
                    // Refresh profile to be sure
                    // fetchProfile(); // better approach
                }
             } catch(e) { console.error(e); }
             return;
        }

        // Fallback to old behavior if no ID (shouldn't happen with new logic)
        try {
            const resp = await fetch(`${API_BASE}/api/Profile/avatar`, {
                method: 'DELETE',
                headers: { 'Authorization': `Bearer ${token}` }
            });
            if (resp.ok) {
                const data = await resp.json();
                if (data.avatarUrl) {
                    setAvatarUrl(resolveAvatarUrl(data.avatarUrl));
                } else {
                    setAvatarUrl(ProfilePhotoPlaceholder);
                }
                // Refetch to sync gallery
                setShowPhotoMenu(false);
            }
        } catch (e) {
            console.error(e);
        }
  };

  const handleDeleteSpecificPhoto = async (photoId, e) => {
        e.stopPropagation();
        if (!window.confirm("Удалить это фото?")) return;
        
        const token = localStorage.getItem('token');
        if (!token) return;

        try {
            const resp = await fetch(`${API_BASE}/api/Profile/avatars/${photoId}`, {
                method: 'DELETE',
                headers: { 'Authorization': `Bearer ${token}` }
            });
            if (resp.ok) {
                setGalleryPhotos(prev => prev.filter(p => p.id !== photoId));
                if (photoId === currentPhotoId) {
                     setAvatarUrl(ProfilePhotoPlaceholder);
                     setCurrentPhotoId(null);
                }
            }
        } catch(e) { console.error(e); }
  };

  const handleMakePrimary = async () => {
        if (!currentPhotoId) return;
        const token = localStorage.getItem('token');
        try {
            const resp = await fetch(`${API_BASE}/api/Profile/avatars/${currentPhotoId}/primary`, {
                method: 'PUT',
                headers: { 'Authorization': `Bearer ${token}` }
            });
            if (resp.ok) {
                const data = await resp.json();
                // Update local state: this photo becomes primary
                setAvatarUrl(resolveAvatarUrl(data.avatarUrl));
                // Update gallery flags if needed
                setGalleryPhotos(prev => prev.map(p => ({
                    ...p, 
                    isPrimary: p.id === currentPhotoId
                })));
                setShowPhotoMenu(false);
                alert("Фото установлено как главное!");
            }
        } catch(e) {
            console.error(e);
        }
  };

  // Logic to show photos
  // Gallery photos are now objects.
  const displayPhotos = (() => {
      const photos = [...galleryPhotos];
      const slots = 5;
      if (photos.length < slots) {
          const placeholders = Array(slots - photos.length).fill({ id: null, url: null, isPlaceholder: true });
          return [...photos, ...placeholders];
      }
      return photos;
  })();

  // Interests
  const interests = (onboarding && onboarding.flatMap) 
      ? onboarding.flatMap(q => q.selected?.map(s => s.text) || [])
      : ['Хоббихорсинг', 'Фотография', 'Просмотр фильмов', 'Милые животные', 'Дайвинг', 'Музыка', 'Непринужденная атмосфера', 'Встречи с друзьями', 'Ночная активность'];

  return (
    <div className="bg-[#FFFBF5] min-h-screen flex flex-col font-tt-norms text-[#1A1A1A]">
      <Header_Prof />
      
      <div className="flex-grow w-full max-w-[90%] md:max-w-[82%] mx-auto md:pb-0">
         {/* Back Button */}
         <button onClick={() => navigate(-1)} className="hidden md:flex text-[#645D59] text-[16px] items-center gap-2 hover:text-[#FF6B35] transition w-fit  bg-transparent border-none cursor-pointer ">
           <svg width="20" height="20" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg">
                <path d="M19 12H5M5 12L12 19M5 12L12 5" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"/>
           </svg>
           Назад
         </button>

         {/* Mobile View - Matches Profile Card Style */}
         <div className="md:hidden flex flex-col items-center w-full pt-0 space-y-4">
             <div className="bg-white rounded-[24px] p-4 shadow-sm w-full flex flex-col relative">
                 
                 <div className="flex gap-4">
                    {/* Left: Avatar */}
                    <div className="w-[124px] h-[124px] flex-shrink-0 rounded-[16px] overflow-hidden bg-gray-100 relative group cursor-pointer"
                         onClick={() => setShowPhotoMenu(true)}>
                         <img 
                            src={avatarUrl} 
                            alt="Avatar" 
                            className="w-full h-full object-cover"
                            onError={(e) => { e.target.onerror = null; e.target.src = ProfilePhotoPlaceholder; }} 
                         />
                         <div className="absolute inset-0 bg-black/20 flex items-center justify-center">
                            <i className="bi bi-camera-fill text-white text-2xl drop-shadow-md"></i>
                         </div>
                         
                           {/* Context Menu (Mobile) */}
                           {showPhotoMenu && (
                             <div 
                                className="absolute top-full left-0 mt-2 w-[200px] bg-[#FFFBF5] rounded-2xl shadow-[0_10px_40px_-5px_rgba(0,0,0,0.3)] z-50 py-2 animate-in fade-in zoom-in-95 duration-200 border border-gray-100"
                                onClick={(e) => e.stopPropagation()}
                             >
                                <button className="rounded-2xl w-full px-4 py-2 flex items-center gap-3 hover:bg-orange-50 transition-colors bg-transparent border-none cursor-pointer" onClick={(e) => { e.stopPropagation(); setShowPhotoModal(true); setShowPhotoMenu(false); }}>
                                    <i className="bi bi-card-image text-[#FF6B35] text-[16px]"></i>
                                    <span className="font-bold text-[#1A1A1A] text-[13px]">Открыть фото</span>
                                </button>
                                <div className="h-px bg-[#EAEAEA] mx-4 my-0.5"></div>
                                
                                <button className="w-full px-4 py-2 flex items-center gap-3 hover:bg-orange-50 transition-colors bg-transparent border-none cursor-pointer" onClick={(e) => { e.stopPropagation(); handleFileSelect(); setShowPhotoMenu(false); }}>
                                    <i className="bi bi-pencil text-[#FF6B35] text-[16px]"></i>
                                    <span className="font-bold text-[#1A1A1A] text-[13px]">Изменить фото</span>
                                </button>
                                <div className="h-px bg-[#EAEAEA] mx-4 my-0.5"></div>

                                <button className="w-full px-4 py-2 flex items-center gap-3 hover:bg-orange-50 transition-colors bg-transparent border-none cursor-pointer" onClick={(e) => { e.stopPropagation(); handleGalleryFileSelect(); setShowPhotoMenu(false); }}>
                                    <i className="bi bi-camera text-[#FF6B35] text-[16px]"></i>
                                    <span className="font-bold text-[#1A1A1A] text-[13px]">Добавить фото</span>
                                </button>
                                <div className="h-px bg-[#EAEAEA] mx-4 my-0.5"></div>

                                <button className=" rounded-2xl w-full px-4 py-2 flex items-center gap-3 hover:bg-red-50 transition-colors group/del bg-transparent border-none cursor-pointer" onClick={(e) => { e.stopPropagation(); handleDeleteAvatar(); setShowPhotoMenu(false); }}>
                                    <i className="bi bi-trash3 text-[#FF4B4B] text-[16px] group-hover/del:text-[#FF2222]"></i>
                                    <span className="font-bold text-[#FF4B4B] text-[13px] group-hover/del:text-[#FF2222]">Удалить фото</span>
                                </button>
                             </div>
                           )}
                    </div>

                    {/* Right: Info + Fields */}
                    <div className="flex-grow min-w-0 flex flex-col gap-1">
                        
                        {/* Name & Username */}
                        <div>
                            <input 
                                type="text"
                                value={firstName + ' ' + lastName} 
                                onChange={(e) => {
                                    const parts = e.target.value.split(' ');
                                    setFirstName(parts[0] || '');
                                    setLastName(parts.slice(1).join(' ') || '');
                                }}
                                className="text-[20px] font-bold text-[#1A1A1A] leading-tight break-words bg-transparent border-b border-dashed border-gray-300 w-full mb-1 outline-none placeholder-gray-400 p-0"
                                placeholder="Имя Фамилия"
                            />
                            
                            <div className="text-[#808080] text-[13px] font-medium truncate mb-2 flex items-center gap-1">
                                <span>@</span>
                                <input 
                                    type="text"
                                    value={username.replace(/^@/, '')}
                                    onChange={(e) => setUsername(e.target.value)}
                                    className="bg-transparent border-b border-dashed border-gray-300 w-full outline-none text-[#808080] p-0"
                                    placeholder="username" 
                                />
                            </div>
                        </div>

                        {/* Fields Grid - Same as Profile but with Inputs */}
                        <div className="grid grid-cols-[max-content_1fr] gap-x-3 gap-y-1 text-[12px] mt-1 items-center">
                             
                            {/* Email */}
                            <span className="font-bold text-[#1A1A1A]">Почта<span className="text-[#FF6B35]">*</span></span>
                            <div className="text-right">
                                <input 
                                    type="email"
                                    value={email}
                                    onChange={(e) => setEmail(e.target.value)}
                                    className="text-[#645D59] text-right bg-transparent border-b border-dashed border-gray-200 w-full outline-none p-0 truncate font-tt-norms placeholder-[#D1D1D1]"
                                    placeholder="email@example.com"
                                />
                            </div>

                            {/* Birth Date */}
                            <span className="font-bold text-[#1A1A1A]">Дата рождения</span>
                            <div className="text-right">
                                <input 
                                    type="text"
                                    value={birthDate}
                                    onChange={(e) => setBirthDate(e.target.value)}
                                    className="text-[#645D59] text-right bg-transparent border-b border-dashed border-gray-200 w-full outline-none p-0 truncate font-tt-norms placeholder-[#D1D1D1]"
                                    placeholder="ДД.ММ.ГГГГ"
                                />
                            </div>

                            {/* Profession */}
                            <span className="font-bold text-[#1A1A1A]">Профессия<span className="text-[#FF6B35]">*</span></span>
                            <div className="text-right">
                                <input 
                                    type="text"
                                    value={profession}
                                    onChange={(e) => setProfession(e.target.value)}
                                    className="text-[#645D59] text-right bg-transparent border-b border-dashed border-gray-200 w-full outline-none p-0 truncate font-tt-norms placeholder-[#D1D1D1]"
                                    placeholder="Ваша профессия"
                                />
                            </div>

                            {/* City */}
                            <span className="font-bold text-[#1A1A1A]">Город<span className="text-[#FF6B35]">*</span></span>
                             <div className="text-right">
                                <input 
                                    type="text"
                                    value={city}
                                    onChange={(e) => setCity(e.target.value)}
                                    className="text-[#645D59] text-right bg-transparent border-b border-dashed border-gray-200 w-full outline-none p-0 truncate font-tt-norms placeholder-[#D1D1D1]"
                                    placeholder="Город"
                                />
                            </div>
                        </div>

                    </div>
                 </div>
             </div>

             {/* Description Section */}
             <div className="w-full flex flex-col gap-2 mb-6">
                <h3 className="text-[20px] font-bold text-[#1A1A1A] m-0 flex items-center gap-1">
                    Описание<span className="text-[#FF6B35]">*</span>
                </h3>
                <div className="relative w-full">
                    <textarea 
                        className="w-full min-h-[100px] text-[15px] text-[#413C3A] leading-relaxed bg-transparent border-none p-0 focus:outline-none resize-none font-tt-norms placeholder:text-gray-400"
                        value={bio}
                        onChange={(e) => e.target.value.length <= 1000 && setBio(e.target.value)}
                        placeholder="Люблю кислые мармеладки и спать)))"
                    ></textarea>
                     <div className="font-tt-norms text-right text-[12px] text-[#63230E] mt-1 opacity-60">
                        Не более 1000 символов
                     </div>
                </div>
             </div>

             {/* Edit Questionnaire Title */}
             <Link to="/new-questionnaire" className="w-full flex items-center justify-start gap-2 text-[#FF6B35] font-bold text-[18px] mb-4 no-underline">
                 <svg width="18" height="18" viewBox="0 0 23 22" fill="none" xmlns="http://www.w3.org/2000/svg">
                    <path d="M17.4588 0.20197C17.5256 0.137948 17.6049 0.0871543 17.6922 0.0524969C17.7795 0.0178396 17.8731 0 17.9677 0C18.0622 0 18.1558 0.0178396 18.2431 0.0524969C18.3305 0.0871543 18.4098 0.137948 18.4765 0.20197L22.7888 4.32679C22.8558 4.39065 22.9089 4.46651 22.9451 4.55003C22.9813 4.63355 23 4.72309 23 4.81352C23 4.90394 22.9813 4.99348 22.9451 5.077C22.9089 5.16052 22.8558 5.23639 22.7888 5.30025L8.41448 19.0496C8.3455 19.1152 8.26335 19.1666 8.17299 19.2009L0.985803 21.9508C0.855192 22.0008 0.712109 22.013 0.574293 21.986C0.436477 21.9589 0.309988 21.8938 0.210508 21.7986C0.111028 21.7035 0.0429317 21.5825 0.0146609 21.4507C-0.0136098 21.3189 -0.000811566 21.182 0.051469 21.0571L2.92634 14.1824C2.96218 14.0959 3.01597 14.0173 3.08446 13.9514L17.4588 0.20197ZM16.1091 3.43858L19.4051 6.59132L21.2637 4.81352L17.9677 1.66078L16.1091 3.43858ZM18.3889 7.5634L15.0928 4.41066L5.74947 13.3478V13.7506H6.46819C6.6588 13.7506 6.84161 13.8231 6.9764 13.952C7.11118 14.0809 7.18691 14.2558 7.18691 14.4381V15.1256H7.90562C8.09624 15.1256 8.27905 15.198 8.41384 15.3269C8.54862 15.4558 8.62434 15.6307 8.62434 15.813V16.5005H9.04551L18.3889 7.5634ZM4.35803 14.6787L4.20566 14.8245L2.00926 20.0781L7.50171 17.9772L7.65407 17.8314C7.51697 17.7824 7.39877 17.6946 7.31529 17.5796C7.23181 17.4646 7.18702 17.328 7.18691 17.188V16.5005H6.46819C6.27757 16.5005 6.09476 16.4281 5.95998 16.2992C5.82519 16.1702 5.74947 15.9954 5.74947 15.813V15.1256H5.03075C4.88439 15.1255 4.74155 15.0826 4.62134 15.0028C4.50112 14.9229 4.40926 14.8099 4.35803 14.6787Z" fill="#FF6B35"/>
                 </svg>
                 <span>Редактировать анкету</span>
             </Link>

              {/* Interests Grid */}
             <div className="w-full flex flex-wrap gap-1.5 mb-6">
                {interests.map((tag, idx) => (
                    <span key={idx} className="bg-white border text-[#1A1A1A] border-[#FFD8CC] px-2.5 py-1 rounded-[6px] text-[12px] font-bold shadow-sm leading-tight">
                        {tag}
                    </span>
                ))}
             </div>

             {/* Photos Grid */}
             <div className="w-full flex flex-col gap-3 mb-8">
                <h3 className="text-[20px] font-bold text-[#1A1A1A] m-0">Фотографии</h3>
                <div className="grid grid-cols-3 gap-2">
                     {displayPhotos.slice(0, 3).map((photo, idx) => (
                           <div 
                               key={photo.id || `mobile-ph-${idx}`} 
                               className={`aspect-square rounded-[12px] overflow-hidden relative shadow-sm ${photo.isPlaceholder ? 'bg-[#FFFBF5]' : 'bg-white'}`}
                           >
                               {photo.url && <img src={photo.url} alt="" className="w-full h-full object-cover" />}
                               {/* Add/Remove Overlay for mobile if needed, or simple click to manage */}
                               {photo.url && !photo.isPlaceholder && (
                                   <div className="absolute top-1 right-1 bg-white/80 w-6 h-6 flex items-center justify-center rounded-full cursor-pointer shadow-sm hover:bg-white transition-colors" onClick={(e) => handleDeleteSpecificPhoto(photo.id, e)}>
                                     <i className="bi bi-x text-[#FF4B4B] text-[20px] pb-0.5 pr-[0.5px]"></i>
                                   </div>
                               )}
                           </div>
                       ))}
                       {/* Add Photo Button if less than max or just a + icon? Reference shows photos. */}
                </div>
             </div>
             
             {/* Save Button */}
             <button 
                 onClick={handleSave}
                 className="bg-[#FF6B35] text-white text-[16px] font-bold py-3.5 w-full rounded-[16px] hover:bg-[#E55A2B] transition shadow-md"
             >
                 Сохранить
             </button>

         </div>


         <div className="hidden md:flex flex-col lg:flex-row gap-8 items-start">
            {/* Left Column */}
            <div className="w-full lg:w-[340px] bg-white rounded-3xl p-8 flex flex-col gap-4 flex-shrink-0 relative shadow-sm">
               {/* Photo */}
               <div 
                   className="w-full aspect-square relative group cursor-pointer"
                   onClick={() => setShowPhotoMenu(!showPhotoMenu)}
               >
                   <div className="w-full aspect-square rounded-2xl overflow-hidden shadow-sm relative bg-gray-200">
                       <img 
                          src={avatarUrl} 
                          alt="Avatar" 
                          className={`w-full h-full object-cover transition duration-300 ${showPhotoMenu ? 'brightness-75 blur-[2px]' : 'group-hover:brightness-90'}`}
                          onError={(e) => { e.target.onerror = null; e.target.src = ProfilePhotoPlaceholder; }} 
                       />
                       <div className={`absolute inset-0 flex items-center justify-center transition-opacity duration-300 ${showPhotoMenu ? 'opacity-100' : 'opacity-0 group-hover:opacity-100'}`}>
                            <i className="bi bi-camera-fill text-white text-[80px] drop-shadow-lg"></i>
                       </div>
                   </div>

                   

                   {/* Context Menu */}
                   {showPhotoMenu && (
                     <div className="absolute top-1/2 left-1/2 -translate-x-1/2 translate-y-[-10%] w-[200px] bg-[#FFFBF5] rounded-2xl shadow-[0_10px_40px_-5px_rgba(0,0,0,0.3)] z-30 py-2 animate-in fade-in zoom-in-95 duration-200">
                        <button className="rounded-2xl w-full px-4 py-2 flex items-center gap-3 hover:bg-orange-50 transition-colors bg-transparent border-none cursor-pointer" onClick={(e) => { e.stopPropagation(); setShowPhotoModal(true); setShowPhotoMenu(false); }}>
                            <i className="bi bi-card-image text-[#FF6B35] text-[16px]"></i>
                            <span className="font-bold text-[#1A1A1A] text-[13px]">Открыть фото</span>
                        </button>
                        <div className="h-px bg-[#EAEAEA] mx-4 my-0.5"></div>
                        
                        <button className="w-full px-4 py-2 flex items-center gap-3 hover:bg-orange-50 transition-colors bg-transparent border-none cursor-pointer" onClick={(e) => { e.stopPropagation(); handleFileSelect(); }}>
                            <i className="bi bi-pencil text-[#FF6B35] text-[16px]"></i>
                            <span className="font-bold text-[#1A1A1A] text-[13px]">Изменить фото</span>
                        </button>
                        <div className="h-px bg-[#EAEAEA] mx-4 my-0.5"></div>

                        <button className="w-full px-4 py-2 flex items-center gap-3 hover:bg-orange-50 transition-colors bg-transparent border-none cursor-pointer" onClick={(e) => { e.stopPropagation(); handleGalleryFileSelect(); }}>
                            <i className="bi bi-camera text-[#FF6B35] text-[16px]"></i>
                            <span className="font-bold text-[#1A1A1A] text-[13px]">Добавить фото</span>
                        </button>
                        <div className="h-px bg-[#EAEAEA] mx-4 my-0.5"></div>

                        <button className=" rounded-2xl w-full px-4 py-2 flex items-center gap-3 hover:bg-red-50 transition-colors group/del bg-transparent border-none cursor-pointer" onClick={(e) => { e.stopPropagation(); handleDeleteAvatar(); }}>
                            <i className="bi bi-trash3 text-[#FF4B4B] text-[16px] group-hover/del:text-[#FF2222]"></i>
                            <span className="font-bold text-[#FF4B4B] text-[13px] group-hover/del:text-[#FF2222]">Удалить фото</span>
                        </button>
                     </div>
                   )}
                   
                   <input type="file" ref={fileInputRef} className="hidden" accept="image/*" onChange={handleFileChange} />
                   <input type="file" ref={galleryInputRef} className="hidden" accept="image/*" multiple onChange={handleGalleryFileChange} />
               </div>

               {/* Left Fields */}
               <div className="flex flex-col text-[14px]">
                  <div className="flex justify-between items-center"> 
                      <span className="font-bold text-[#1A1A1A]">Почта<span className="text-[#FF6B35]">*</span></span> 
                      <input 
                        className="text-[#645D59] text-right truncate bg-transparent border-b border-transparent hover:border-gray-300 focus:border-[#FF6B35] focus:outline-none transition-colors max-w-[180px]" 
                        value={email}
                        onChange={(e) => setEmail(e.target.value)}
                      />
                  </div>
                  <div className="flex justify-between items-center"> 
                      <span className="font-bold text-[#1A1A1A]">Дата рождения</span> 
                      <span className="text-[#645D59] text-right truncate max-w-[150px] border-b border-transparent box-border ">
                        {birthDate}
                      </span>
                  </div>
                  <div className="flex justify-between items-center"> 
                      <span className="font-bold text-[#1A1A1A]">Профессия<span className="text-[#FF6B35]">*</span></span> 
                      <input 
                        className="text-[#645D59] text-right truncate bg-transparent border-b border-transparent hover:border-gray-300 focus:border-[#FF6B35] focus:outline-none transition-colors max-w-[150px]" 
                        value={profession}
                        onChange={(e) => setProfession(e.target.value)}
                        placeholder="Дизайнер"
                      />
                  </div>
                  <div className="flex justify-between items-center relative"> 
                      <span className="font-bold text-[#1A1A1A] shrink-0">Город<span className="text-[#FF6B35]">*</span></span> 
                      <div className="relative flex-1 flex justify-end">
                        <input 
                            className="text-[#645D59] text-right truncate bg-transparent border-b border-transparent hover:border-gray-300 focus:border-[#FF6B35] focus:outline-none transition-colors max-w-[150px]" 
                            value={city}
                            onChange={(e) => { setCity(e.target.value); setShowCitySuggestions(true); }}
                            onBlur={() => setTimeout(() => setShowCitySuggestions(false), 200)}
                            placeholder="Москва"
                        />
                        {showCitySuggestions && citySuggestions.length > 0 && (
                            <div className="absolute top-full right-0 mt-1 w-[150px] bg-white shadow-lg rounded-md z-50 border border-gray-100 py-1">
                                {citySuggestions.map((s, i) => (
                                    <div key={i} className="px-3 py-1 hover:bg-gray-50 cursor-pointer text-xs" onClick={() => setCity(s)}>{s}</div>
                                ))}
                            </div>
                        )}
                      </div>
                  </div>
                  
               </div>
            </div>

            {/* Right Column */}
            <div className="flex-1 flex flex-col gap-6 max-w-6xl min-w-0">
                
                {/* Name & Handle */}
                <div>
                   <div className="flex gap-2 pt-8">
                       <span className="text-[30px] font-bold leading-none text-[#1A1A1A]">
                           {firstName}
                       </span>
                       <span className="text-[30px] font-bold leading-none text-[#1A1A1A]">
                           {lastName}
                       </span>
                   </div>
                   <div className="flex items-center text-[#645D59] text-[18px] font-medium gap-1 w-full relative">
                       <span className="text-[#645D59]">@</span>
                       <span className="bg-transparent border-b border-transparent w-full ">
                          {username.startsWith('@') ? username.slice(1) : username}
                       </span>
                   </div>
                </div>

                {/* Description */}
                <div>
                   <h3 className="font-bold text-[24px] flex items-center gap-1">Описание<span className="text-[#FF6B35]">*</span></h3>
                   <div className="relative">
                       <textarea 
                          className="w-full min-h-[120px] text-[15px] text-[#413C3A] leading-relaxed bg-transparent rounded-lg focus:border-[#FF6B35] focus:outline-none resize-none"
                          value={bio}
                          onChange={(e) => e.target.value.length <= 1000 && setBio(e.target.value)}
                          placeholder="Расскажите о себе..."
                       ></textarea>
                       <div className="font-tt-norms text-right text-[12px] text-[#63230E] mt-1">Не более 1000 символов</div>
                   </div>
                </div>

                {/* Questionnaire Edit Link */}
                <Link to="/new-questionnaire" className="flex items-center font-tt-norms gap-2 text-[#FF6B35] font-bold text-[16px] hover:opacity-80 transition w-fit">
                    <svg width="16" height="16" viewBox="0 0 23 22" fill="none" xmlns="http://www.w3.org/2000/svg">
<path d="M17.4588 0.20197C17.5256 0.137948 17.6049 0.0871543 17.6922 0.0524969C17.7795 0.0178396 17.8731 0 17.9677 0C18.0622 0 18.1558 0.0178396 18.2431 0.0524969C18.3305 0.0871543 18.4098 0.137948 18.4765 0.20197L22.7888 4.32679C22.8558 4.39065 22.9089 4.46651 22.9451 4.55003C22.9813 4.63355 23 4.72309 23 4.81352C23 4.90394 22.9813 4.99348 22.9451 5.077C22.9089 5.16052 22.8558 5.23639 22.7888 5.30025L8.41448 19.0496C8.3455 19.1152 8.26335 19.1666 8.17299 19.2009L0.985803 21.9508C0.855192 22.0008 0.712109 22.013 0.574293 21.986C0.436477 21.9589 0.309988 21.8938 0.210508 21.7986C0.111028 21.7035 0.0429317 21.5825 0.0146609 21.4507C-0.0136098 21.3189 -0.000811566 21.182 0.051469 21.0571L2.92634 14.1824C2.96218 14.0959 3.01597 14.0173 3.08446 13.9514L17.4588 0.20197ZM16.1091 3.43858L19.4051 6.59132L21.2637 4.81352L17.9677 1.66078L16.1091 3.43858ZM18.3889 7.5634L15.0928 4.41066L5.74947 13.3478V13.7506H6.46819C6.6588 13.7506 6.84161 13.8231 6.9764 13.952C7.11118 14.0809 7.18691 14.2558 7.18691 14.4381V15.1256H7.90562C8.09624 15.1256 8.27905 15.198 8.41384 15.3269C8.54862 15.4558 8.62434 15.6307 8.62434 15.813V16.5005H9.04551L18.3889 7.5634ZM4.35803 14.6787L4.20566 14.8245L2.00926 20.0781L7.50171 17.9772L7.65407 17.8314C7.51697 17.7824 7.39877 17.6946 7.31529 17.5796C7.23181 17.4646 7.18702 17.328 7.18691 17.188V16.5005H6.46819C6.27757 16.5005 6.09476 16.4281 5.95998 16.2992C5.82519 16.1702 5.74947 15.9954 5.74947 15.813V15.1256H5.03075C4.88439 15.1255 4.74155 15.0826 4.62134 15.0028C4.50112 14.9229 4.40926 14.8099 4.35803 14.6787Z" fill="#FF6B35"/>
</svg>
                    Редактировать анкету
                </Link>

                {/* Interests */}
                <div className="flex flex-wrap gap-2">
                   {interests.map((tag, idx) => (
                      <span key={idx} className="border border-[#FF6B35] px-3 py-1.5 rounded-lg text-[13px] font-bold text-[#413C3A]">
                          {tag}
                      </span>
                   ))}
                </div>

                   {/* Photos */}
                <div>
                   <h3 className="font-bold text-[24px] ">Фотографии</h3>
                   <div className="grid grid-cols-2 md:grid-cols-5 gap-3">
                       {displayPhotos.map((photo, idx) => (
                           <div 
                               key={photo.id || `placeholder-${idx}`} 
                               className={`aspect-square rounded-2xl overflow-hidden relative group cursor-pointer  transition ${photo.isPlaceholder ? 'cursor-default hover:opacity-100 bg-[#FFFBF5]' : ''}`}
                               onClick={() => {
                                   if (photo.isPlaceholder) return;
                                   setAvatarUrl(photo.url);
                                   setCurrentPhotoId(photo.id);
                               }}
                           >
                               {photo.url && <img src={photo.url} alt="" className="w-full h-full object-cover hover:border-4 hover:border-[#FF6B35] rounded-2xl" />}
                               
                               {/* Indication if this is the primary or currently viewed */}
                               {photo.id === currentPhotoId && !photo.isPlaceholder && (
                                   <div className="absolute inset-0 border-4 border-[#FF6B35] rounded-2xl pointer-events-none"></div>
                               )}
                               
                               {!photo.isPlaceholder && photo.url && (
                                   <button 
                                       onClick={(e) => handleDeleteSpecificPhoto(photo.id, e)}
                                       className="absolute top-2 right-2 bg-[#FFFBF5]/90 p-1.5 rounded-full text-[#FF4B4B] hover:text-white hover:bg-[#FF4B4B] transition-all opacity-0 group-hover:opacity-100 z-10 shadow-sm"
                                       title="Удалить фото"
                                   >
                                       <i className="bi bi-x-lg text-[12px] flex"></i> 
                                   </button>
                               )}
                           </div>
                       ))}
                   </div>
                </div>
            </div>
         </div>

         {/* Save Button */}
         <div className="hidden md:flex justify-center mt-8">
             <button 
                 onClick={handleSave}
                 className="bg-[#FF6B35] text-white text-[16px] font-bold py-3 px-12 rounded-xl hover:bg-[#E55A2B] transition shadow-lg hover:shadow-xl transform hover:-translate-y-0.5 active:translate-y-0"
             >
                 Сохранить
             </button>
         </div>
      </div>
      <Footer/>      {showPhotoModal && (
        <div className="fixed inset-0 z-[100] flex items-center justify-center bg-black/80 backdrop-blur-sm" onClick={() => setShowPhotoModal(false)}>
            <div className="relative max-w-[90vw] max-h-[90vh]" onClick={e => e.stopPropagation()}>
                <img src={avatarUrl} alt="Full size avatar" className="max-w-full max-h-[90vh] rounded-lg shadow-2xl" />
                <button 
                    className="absolute top-4 left-[-40px] text-white hover:text-gray-300 transition drop-shadow-lg"
                    onClick={() => setShowPhotoModal(false)}
                >
                    <i className="bi bi-arrow-left text-3xl"></i>
                </button>
            </div>
        </div>
      )}    </div>
  );
};

export default EditProfile;
