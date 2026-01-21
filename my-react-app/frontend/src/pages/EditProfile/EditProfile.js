import React, { useState, useRef } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import Header from '../../components/Header';
import Footer from '../../components/Footer';
import 'bootstrap-icons/font/bootstrap-icons.css';
import Фото_профиль from '../Profile/Фото_профиль.jpeg'; // Assuming we reuse the image
import Header_Prof from '../../components/Header_Prof';
import { resolveAvatarUrl, withAvatarFallback } from '../../utils/avatar';

function EditProfile() {
  const navigate = useNavigate();
  const [showPhotoMenu, setShowPhotoMenu] = useState(false);
  const [showAddPhotoModal, setShowAddPhotoModal] = useState(false);
    const [avatarUrl, setAvatarUrl] = useState(Фото_профиль);
    const fileInputRef = useRef(null);
    const [onboarding, setOnboarding] = useState(null);

    // State for form fields
    const [firstName, setFirstName] = useState(localStorage.getItem('firstName') || "Елизавета");
    const [lastName, setLastName] = useState(localStorage.getItem('lastName') || "Хорошко");
    const [username, setUsername] = useState(localStorage.getItem('username') || "Eliza.Bet");
    const [email, setEmail] = useState(localStorage.getItem('email') || "lizokkhoroshko@gmail.com");
    // For these fields prefer server value; initialize empty and populate from API if available
    const [city, setCity] = useState("");
    const [profession, setProfession] = useState("");
    const [birthDate, setBirthDate] = useState("");
    const [bio, setBio] = useState("");
    const [citySuggestions, setCitySuggestions] = useState([]);
    const [showCitySuggestions, setShowCitySuggestions] = useState(false);
    const cityDebounceRef = useRef(null);
    const cityAbortRef = useRef(null);

    // Load profile from server if authenticated and populate fields (server wins over localStorage)
    React.useEffect(() => {
        const fetchProfile = async () => {
            const token = localStorage.getItem('token');
            if (!token) return;
            try {
                const resp = await fetch('http://127.0.0.1:7031/api/Profile/me', {
                    method: 'GET',
                    headers: {
                        'Authorization': `Bearer ${token}`,
                        'Content-Type': 'application/json'
                    }
                });
                if (!resp.ok) return;
                const data = await resp.json();
                if (data) {
                    setFirstName(data.firstName || localStorage.getItem('firstName') || firstName);
                    setLastName(data.lastName || localStorage.getItem('lastName') || lastName);
                    setUsername(data.nickname || localStorage.getItem('username') || username);
                    setEmail(data.email || localStorage.getItem('email') || email);
                    setCity((data.city && data.city.toString().trim()) ? data.city : "");
                    setProfession((data.jobTitle && data.jobTitle.toString().trim()) ? data.jobTitle : "");
                    setBirthDate((data.birthDate && data.birthDate.toString().trim()) ? data.birthDate : "");
                    setBio((data.bio && data.bio.toString().trim()) ? data.bio : "");
                    if (data.avatarUrl) setAvatarUrl(resolveAvatarUrl(data.avatarUrl));
                    setOnboarding(data.onboarding || null);
                }
            } catch (e) {
                console.error('Failed to load profile in EditProfile:', e);
            }
        };
        fetchProfile();
    }, []);

  // Refs for focus
  const usernameRef = useRef(null);
  const emailRef = useRef(null);
  const cityRef = useRef(null);
  const professionRef = useRef(null);
  const bioRef = useRef(null);

  const handleSave = () => {
        const token = localStorage.getItem('token');
        const payload = {};
        if (firstName && firstName.toString().trim()) payload.FirstName = firstName;
        if (lastName && lastName.toString().trim()) payload.LastName = lastName;
        if (username != null) payload.Nickname = username; // allow empty to be validated by server
        if (bio != null) payload.Bio = bio;
        if (profession != null) payload.JobTitle = profession;
        if (city != null) payload.City = city;

        // Try to parse birthDate (accept dd.MM.yyyy or ISO)
        const parseBirth = (s) => {
            if (!s) return null;
            const trimmed = s.toString().trim();
            // dd.MM.yyyy
            const dotMatch = trimmed.match(/^(\d{1,2})\.(\d{1,2})\.(\d{4})$/);
            if (dotMatch) {
                const d = parseInt(dotMatch[1], 10);
                const m = parseInt(dotMatch[2], 10);
                const y = parseInt(dotMatch[3], 10);
                const iso = new Date(Date.UTC(y, m - 1, d));
                return iso.toISOString().slice(0, 10); // yyyy-mm-dd
            }
            // Try ISO-like
            try {
                const iso = new Date(trimmed);
                if (!isNaN(iso.getTime())) return iso.toISOString().slice(0, 10);
            } catch { }
            return null;
        };

        const bd = parseBirth(birthDate);
        if (bd) payload.BirthDate = bd;

        if (!token) {
            // fallback: save to localStorage and navigate
            localStorage.setItem('firstName', firstName);
            localStorage.setItem('lastName', lastName);
            localStorage.setItem('username', username);
            localStorage.setItem('email', email);
            localStorage.setItem('city', city);
            localStorage.setItem('profession', profession);
            localStorage.setItem('birthDate', birthDate);
            localStorage.setItem('bio', bio);
            navigate('/profile');
            return;
        }

        fetch('http://127.0.0.1:7031/api/Profile/me', {
            method: 'PUT',
            headers: {
                'Authorization': `Bearer ${token}`,
                'Content-Type': 'application/json'
            },
            body: JSON.stringify(payload)
        }).then(async res => {
            if (!res.ok) {
                const t = await res.text();
                console.error('Update profile failed', res.status, t);
                alert('Ошибка при сохранении: ' + (t || res.statusText));
                return;
            }
            // update localStorage and navigate
            localStorage.setItem('firstName', firstName);
            localStorage.setItem('lastName', lastName);
            localStorage.setItem('username', username);
            localStorage.setItem('email', email);
            localStorage.setItem('city', city);
            localStorage.setItem('profession', profession);
            localStorage.setItem('birthDate', birthDate);
            localStorage.setItem('bio', bio);
            navigate('/profile');
        }).catch(e => {
            console.error('Update profile error', e);
            alert('Не удалось сохранить профиль');
        });
  };

    // Fetch city suggestions (debounced)
    React.useEffect(() => {
        // clear previous debounce
        if (cityDebounceRef.current) clearTimeout(cityDebounceRef.current);
        // abort previous fetch
        if (cityAbortRef.current) {
            try { cityAbortRef.current.abort(); } catch {}
            cityAbortRef.current = null;
        }

        const q = city ? city.toString().trim() : "";
        if (!q || q.length < 3) {
            setCitySuggestions([]);
            return;
        }

        cityDebounceRef.current = setTimeout(async () => {
            const token = localStorage.getItem('token');
            const controller = new AbortController();
            cityAbortRef.current = controller;
            try {
                const url = `http://127.0.0.1:7031/api/Profile/cities?q=${encodeURIComponent(q)}`;
                const headers = token ? { 'Authorization': `Bearer ${token}` } : {};
                const resp = await fetch(url, { method: 'GET', headers, signal: controller.signal });
                if (!resp.ok) {
                    setCitySuggestions([]);
                    return;
                }
                const list = await resp.json();
                if (Array.isArray(list)) setCitySuggestions(list.slice(0, 15));
                else setCitySuggestions([]);
            } catch (e) {
                if (e.name === 'AbortError') return;
                console.warn('City suggestions fetch failed', e);
                setCitySuggestions([]);
            } finally {
                cityAbortRef.current = null;
            }
        }, 300); // 300ms debounce

        return () => {
            if (cityDebounceRef.current) clearTimeout(cityDebounceRef.current);
            if (cityAbortRef.current) {
                try { cityAbortRef.current.abort(); } catch {}
                cityAbortRef.current = null;
            }
        };
    }, [city]);

    const handleFileSelect = () => {
        if (fileInputRef.current) fileInputRef.current.click();
    };

    const handleFileChange = async (e) => {
        const files = e.target.files;
        if (!files || files.length === 0) return;
        const token = localStorage.getItem('token');
        if (!token) { alert('Нужна авторизация для загрузки фото'); return; }

        const fd = new FormData();
        for (let i = 0; i < files.length; i++) fd.append('files', files[i]);

        try {
            const resp = await fetch('http://127.0.0.1:7031/api/Profile/avatars?makePrimary=true', {
                method: 'POST',
                headers: { 'Authorization': `Bearer ${token}` },
                body: fd
            });
            if (!resp.ok) {
                const txt = await resp.text();
                alert('Ошибка загрузки фото: ' + txt);
                return;
            }
            const data = await resp.json();
            if (data && data.avatarUrl) setAvatarUrl(resolveAvatarUrl(data.avatarUrl));
            alert('Фото успешно загружено');
        } catch (e) {
            console.error('Upload avatar error', e);
            alert('Ошибка при загрузке фото');
        }
    };

    // Build interest tags from server onboarding if present
    const interestTags = (() => {
        if (!onboarding) return [];
        try {
            if (Array.isArray(onboarding)) {
                return onboarding.flatMap(q => (q.selected || []).map(s => s.text || s.name || (s.Id || s.id) || '')).filter(Boolean);
            }
        } catch (e) {
            console.warn('Unable to parse onboarding for tags', e);
        }
        return [];
    })();

    return (
    <div className="bg-[#FFFBF5] min-h-screen flex flex-col font-['TT_Norms_Pro']">
      <Header_Prof />
      <main className="flex-1 flex flex-col items-center py-10 px-4">
        <div className="max-w-[1200px] w-full">
            <div className="mb-8">
                <Link to="/profile" className="text-[#333] no-underline flex items-center gap-2 text-sm font-medium hover:opacity-70">
                    <i className="bi bi-arrow-left"></i> Назад
                </Link>
            </div>
        </div>

        <h1 className="text-[40px] font-bold text-[#2C2C2C] mb-12">Профиль</h1>

        <div className="flex gap-20 max-w-[1200px] w-full items-start justify-center">
                {/* Left Column: Image */}
                <div className="w-auto shrink-0 pt-[68px] relative">
                    <div 
                        className="ml-12 relative z-10 w-[339px] h-[322px] rounded-xl overflow-hidden shadow-xl border-4 border-white bg-white cursor-pointer"
                        onClick={() => setShowPhotoMenu(!showPhotoMenu)}
                    >
                        <img src={avatarUrl} alt="Profile" className="w-full h-full object-cover brightness-75" onError={withAvatarFallback(Фото_профиль)} />
                        <div className="absolute inset-0 flex items-center justify-center">
                            <i className="bi bi-camera text-white text-6xl"></i>
                        </div>
                    </div>

                    {showPhotoMenu && (
                        <div className="absolute top-[50%] left-1/2 -translate-x-1/2 translate-y-10 bg-white rounded-xl shadow-[0_4px_20px_rgba(0,0,0,0.15)] py-2 w-[180px] z-10 border border-[#E0E0E0]">
                            <button className="w-full text-left px-4 py-2.5 hover:bg-gray-50 flex items-center gap-3 text-xs font-medium text-[#333] bg-transparent border-none cursor-pointer transition-colors">
                                <i className="bi bi-image text-[#FF7A50]"></i> Открыть фото
                            </button>
                            <div className="h-[1px] bg-[#F0F0F0] mx-2"></div>
                            <button onClick={() => handleFileSelect()} className="w-full text-left px-4 py-2.5 hover:bg-gray-50 flex items-center gap-3 text-xs font-medium text-[#333] bg-transparent border-none cursor-pointer transition-colors">
                                <i className="bi bi-pencil text-[#FF7A50]"></i> Изменить фото
                            </button>
                            <div className="h-[1px] bg-[#F0F0F0] mx-2"></div>
                            <button 
                                onClick={() => { setShowPhotoMenu(false); handleFileSelect(); }}
                                className="w-full text-left px-4 py-2.5 hover:bg-gray-50 flex items-center gap-3 text-xs font-medium text-[#333] bg-transparent border-none cursor-pointer transition-colors"
                            >
                                <i className="bi bi-camera text-[#FF7A50]"></i> Добавить фото
                            </button>
                            <div className="h-[1px] bg-[#F0F0F0] mx-2"></div>
                            <button className="w-full text-left px-4 py-2.5 hover:bg-gray-50 flex items-center gap-3 text-xs font-medium text-[#FF4444] bg-transparent border-none cursor-pointer transition-colors">
                                <i className="bi bi-trash"></i> Удалить фото
                            </button>
                        </div>
                    )}

                    {showAddPhotoModal && (
                        <div className="absolute top-[-10px] left-[-10px] w-[360px] h-[350px] z-20">
                            {/* Back Card */}
                            <div className="absolute inset-0 transform -rotate-6 translate-x-[-15px] translate-y-[10px] rounded-2xl overflow-hidden shadow-lg border-4 border-white bg-gray-200 z-10">
                                <img src={Фото_профиль} alt="" className="w-full h-full object-cover grayscale opacity-70" />
                            </div>
                            
                            {/* Front Card */}
                            <div className="absolute inset-0 rounded-2xl overflow-hidden shadow-2xl border-4 border-white bg-white z-20">
                                <img src={Фото_профиль} alt="Gallery" className="w-full h-full object-cover" />
                            </div>

                            {/* Button */}
                            <div className="absolute bottom-8 left-0 right-0 flex justify-center z-30">
                                <button 
                                    onClick={() => setShowAddPhotoModal(false)}
                                    className="bg-[#FFFBF5] text-[#2C2C2C] px-12 py-3 rounded-xl font-bold shadow-md border-2 border-[#FF7A50] cursor-pointer hover:bg-gray-50 text-base"
                                >
                                    Перейти
                                </button>
                            </div>
                        </div>
                    )}
                    {/* hidden file input for uploading avatars */}
                    <input ref={fileInputRef} type="file" accept="image/*" multiple style={{ display: 'none' }} onChange={handleFileChange} />
                </div>

                {/* Right Column: Form */}
                <div className="flex-1">
                    <div className="flex flex-col gap-2 mb-10 max-w-[700px]">
                        <div className="flex gap-4">
                            <input 
                                type="text" 
                                value={firstName} 
                                onChange={(e) => setFirstName(e.target.value)}
                                className="flex-1 p-3 border border-[#E0E0E0] rounded-xl bg-[#FFF5F2] text-lg text-[#333] outline-none" 
                            />
                            <input 
                                type="text" 
                                value={lastName} 
                                onChange={(e) => setLastName(e.target.value)}
                                className="flex-1 p-3 border border-[#E0E0E0] rounded-xl bg-[#FFF5F2] text-lg text-[#333] outline-none" 
                            />
                        </div>
                        
                        <div className="flex gap-4">
                            <div className="flex-1 relative">
                                <input 
                                    ref={usernameRef}
                                    type="text" 
                                    value={username} 
                                    onChange={(e) => setUsername(e.target.value)}
                                    className="w-full p-3 border border-[#E0E0E0] rounded-xl bg-[#FFF5F2] text-lg text-[#333] outline-none pr-20" 
                                />
                                <span 
                                    onClick={() => usernameRef.current.focus()}
                                    className="absolute right-4 top-1/2 -translate-y-1/2 text-[#FF7A50] text-xs cursor-pointer font-medium"
                                >
                                    Изменить
                                </span>
                            </div>
                            <div className="flex-1 relative">
                                <input 
                                    ref={emailRef}
                                    type="text" 
                                    value={email} 
                                    onChange={(e) => setEmail(e.target.value)}
                                    className="w-full p-3 border border-[#E0E0E0] rounded-xl bg-[#FFF5F2] text-lg text-[#333] outline-none pr-20" 
                                />
                                <span 
                                    onClick={() => emailRef.current.focus()}
                                    className="absolute right-4 top-1/2 -translate-y-1/2 text-[#FF7A50] text-xs cursor-pointer font-medium"
                                >
                                    Изменить
                                </span>
                            </div>
                        </div>

                        <div className="flex gap-4">
                            <div className="flex-1 relative">
                                <input 
                                    ref={cityRef}
                                    type="text" 
                                    value={city}
                                    placeholder="Город"
                                    onChange={(e) => { setCity(e.target.value); setShowCitySuggestions(true); }}
                                    onFocus={() => { if (city && city.toString().trim().length >= 3) setShowCitySuggestions(true); }}
                                    onBlur={() => setTimeout(() => setShowCitySuggestions(false), 150)}
                                    className="w-full p-3 border border-[#E0E0E0] rounded-xl bg-[#FFF5F2] text-lg text-[#333] outline-none pr-20" 
                                />
                                <span 
                                    onClick={() => cityRef.current.focus()}
                                    className="absolute right-4 top-1/2 -translate-y-1/2 text-[#FF7A50] text-xs cursor-pointer font-medium"
                                >
                                    Изменить
                                </span>

                                {showCitySuggestions && citySuggestions && citySuggestions.length > 0 && (
                                    <div className="absolute left-0 right-0 mt-2 bg-white rounded-xl shadow-[0_8px_30px_rgba(0,0,0,0.12)] border border-[#E8E8E8] z-20 max-h-60 overflow-auto">
                                        {citySuggestions.map((s, i) => (
                                            <div
                                                key={i}
                                                onMouseDown={(e) => { e.preventDefault(); /* keep input from blurring before click */ }}
                                                onClick={() => { setCity(s); setShowCitySuggestions(false); }}
                                                className="px-4 py-2 hover:bg-gray-50 cursor-pointer text-sm text-[#333]"
                                            >
                                                {s}
                                            </div>
                                        ))}
                                    </div>
                                )}
                            </div>
                            <div className="flex-1 relative">
                                <input 
                                    ref={professionRef}
                                    type="text" 
                                    value={profession}
                                    placeholder="Профессия"
                                    onChange={(e) => setProfession(e.target.value)}
                                    className="w-full p-3 border border-[#E0E0E0] rounded-xl bg-[#FFF5F2] text-lg text-[#333] outline-none pr-20" 
                                />
                                <span 
                                    onClick={() => professionRef.current.focus()}
                                    className="absolute right-4 top-1/2 -translate-y-1/2 text-[#FF7A50] text-xs cursor-pointer font-medium"
                                >
                                    Изменить
                                </span>
                            </div>
                        </div>

                        <div className="flex gap-4">
                            <input 
                                type="text" 
                                value={birthDate}
                                placeholder="Дата рождения"
                                onChange={(e) => setBirthDate(e.target.value)}
                                className="w-1/2 p-3 border border-[#E0E0E0] rounded-xl bg-[#FFF5F2] text-lg text-[#333] outline-none" 
                            />
                        </div>

                        <div className="w-full relative">
                            <textarea 
                                ref={bioRef}
                                placeholder="Описание"
                                className="w-full p-3 border border-[#E0E0E0] rounded-xl bg-[#FFF5F2] text-lg text-[#333] resize-none min-h-[80px] font-inherit pr-20" 
                                value={bio}
                                onChange={(e) => setBio(e.target.value)}
                            ></textarea>
                            <span 
                                onClick={() => bioRef.current.focus()}
                                className="absolute right-4 top-4 text-[#FF7A50] text-xs cursor-pointer font-medium"
                            >
                                Изменить
                            </span>
                        </div>
                    </div>

                    <div className="mb-8 max-w-[700px]">
                        <Link to="/new-questionnaire" className="text-xl font-bold text-[#2C2C2C] mb-4 flex items-center gap-2 no-underline hover:text-[#FF7A50] transition-colors">
                            <i className="bi bi-pencil text-lg"></i> Редактировать анкету
                        </Link>
                        {interestTags.length > 0 && (
                        <div className="border border-[#E0E0E0] rounded-lg p-5 bg-[#FCFCFC] min-h-[100px]  w-full max-w-[700px]">
                            <div className="flex flex-wrap gap-2">
                                {interestTags.map((t, i) => (
                                  <span key={i} className="bg-[#FF7A50] text-white px-3 py-2 rounded-md text-sm font-semibold">{t}</span>
                                ))}
                            </div>
                        </div>
                        )}
                    </div>

                    <div className="border-t border-[#E0E0E0] pt-8 flex justify-center max-w-[700px]">
                        <button 
                            onClick={handleSave}
                            className="bg-[#FF5722] text-white px-12 py-3 rounded-lg text-lg font-bold hover:bg-[#F4511E] transition-colors border-none cursor-pointer"
                        >
                            Сохранить
                        </button>
                    </div>
                </div>
            </div>
      </main>
      <Footer/>
    </div>
  );
}

export default EditProfile;
