import React, { useState, useEffect } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import Footer from '../../components/Footer';
import 'bootstrap-icons/font/bootstrap-icons.css';
import { FRONT_DEFAULT_AVATAR, resolveAvatarUrl, withAvatarFallback } from '../../utils/avatar';
import { API_BASE } from '../../config';
import useOnboardingGuard from '../../hooks/useOnboardingGuard';
import './Profile2.css';

function Profile() {
  const navigate = useNavigate();
  const { loading: onboardingLoading } = useOnboardingGuard();
  const [showLogoutModal, setShowLogoutModal] = useState(false);
  const [showStorage, setShowStorage] = useState(false);
  const [userData, setUserData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [friendsCount, setFriendsCount] = useState(null);

  useEffect(() => {
    let isActive = true;

    const fetchProfile = async () => {
      const token = localStorage.getItem('token');

      if (!token) {
        if (isActive) setLoading(false);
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
          localStorage.removeItem('token');
          navigate('/log_in');
          return;
        }

        if (!response.ok) throw new Error('Failed to fetch profile');

        const data = await response.json();
        if (!isActive) return;
        setUserData(data);

        try {
          const likesResp = await fetch(`${API_BASE}/api/Likes/mutual-likes`, {
            method: 'GET',
            headers: {
              'Authorization': `Bearer ${token}`,
              'Content-Type': 'application/json'
            }
          });

          if (likesResp.status === 401) {
            localStorage.removeItem('token');
            navigate('/log_in');
            return;
          }

          if (likesResp.ok) {
            const likesData = await likesResp.json();
            if (Array.isArray(likesData)) setFriendsCount(likesData.length);
            else if (typeof likesData === 'object' && likesData !== null) setFriendsCount(likesData.length ?? null);
          }
        } catch (e) {
          console.error('Error fetching mutual likes:', e);
        }
      } catch (error) {
        console.error('Error fetching profile:', error);
      } finally {
        if (isActive) {
          setLoading(false);
        }
      }
    };

    fetchProfile();
    return () => {
      isActive = false;
    };
  }, [navigate]);

  const handleLogout = () => {
    localStorage.removeItem('token');
    localStorage.removeItem('user');
    navigate('/log_in');
  };

  if (loading) return <div className="flex justify-center items-center min-h-screen">Загрузка...</div>;

  // If server data is available use it; otherwise fallback to localStorage
  const firstName = userData?.firstName || "Name";
  const lastName = userData?.lastName || "Surname";
  const username = userData?.nickname || userData?.username || "nickname";
  const email = userData?.email || "email@example.com";
  const city = (userData?.city && userData.city.toString().trim()) ? userData.city : "Город";
  const profession = (userData?.jobTitle && userData.jobTitle.toString().trim()) ? userData.jobTitle : "Профессия";
  const birthDate = (userData?.birthDate && userData.birthDate.toString().trim()) ? userData.birthDate : "Дата рождения";
  const bio = (userData?.bio && userData.bio.toString().trim()) ? userData.bio : "Описание";
  const avatarUrl = userData?.avatarUrl ? resolveAvatarUrl(userData.avatarUrl) : FRONT_DEFAULT_AVATAR;

  // Build interest tags from server onboarding if present
  const interestTags = (() => {
    if (!userData?.onboarding) return [];
    try {
      if (Array.isArray(userData.onboarding)) {
        return userData.onboarding.flatMap(q => (q.selected || []).map(s => s.text || s.name || (s.Id || s.id) || ''))
          .filter(Boolean)
          .filter(text => text.toString().toLowerCase() !== 'другое' && !text.toString().toLowerCase().startsWith('option #'));
      }
    } catch (e) {
      console.warn('Unable to parse onboarding for tags', e);
    }
    return [];
  })();
  return (
    <div className="profile2-page min-h-screen flex flex-col">
      <main className="flex-1 flex flex-col items-center py-10 px-4">
        <h1 className="profile2-title text-[40px] font-bold mb-12">Личный кабинет</h1>
        
        <div className="flex gap-20 max-w-[1200px] w-full items-start justify-center">
            <div className="w-auto shrink-0 pt-[68px] relative">
                {/* Main Image */}
                <div className="ml-12 relative z-10 w-[339px] h-[322px] rounded-xl overflow-hidden shadow-xl border-4 border-white bg-white">
                    <img src={avatarUrl} alt="Profile" className="w-full h-full object-cover" 
                         onError={withAvatarFallback()} />
                </div>
            </div>

            <div className="flex-1">
                <div className="flex justify-between items-center mb-6">
                  <Link to="/edit-profile" className="profile2-action profile2-action--edit bg-transparent border-none text-lg font-bold cursor-pointer flex items-center gap-2 no-underline transition-colors">
                    <i className="bi bi-pencil"></i> Редактировать профиль
                  </Link>
                  <div className="relative">
                    <div className="flex items-center gap-4">
                      <button 
                        onClick={() => setShowLogoutModal(!showLogoutModal)}
                        className="profile2-action profile2-action--logout bg-transparent border-none text-lg font-bold cursor-pointer flex items-center gap-2 transition-colors"
                      >
                        <i className="bi bi-box-arrow-right"></i> Выйти из профиля
                      </button>
                    </div>
                    {showLogoutModal && (
                      <div className="profile2-popover profile2-popover--logout absolute right-0 top-full mt-2 rounded-xl shadow-lg p-4 z-20">
                        <p className="profile2-confirm-text text-center text-xs font-bold mb-3">Действительно хочешь выйти из профиля?</p>
                        <div className="flex justify-center gap-14">
                          <Link to="/" className="profile2-confirm-link px-2 py-1.5 rounded-md text-xs font-bold no-underline">
                            Да
                          </Link>
                          <button 
                            onClick={() => setShowLogoutModal(false)} 
                            className="profile2-confirm-button px-3 py-1.5 text-white rounded-md text-xs font-bold border-none cursor-pointer"
                          >
                            Нет, остаться
                          </button>
                        </div>
                      </div>
                    )}
                    {showStorage && (
                      <div className="profile2-popover profile2-popover--storage absolute right-0 top-full mt-2 rounded-xl shadow-lg p-4 z-30">
                      <div className="flex justify-between items-center mb-2">
                        <strong>localStorage</strong>
                        <button onClick={() => setShowStorage(false)} className="profile2-storage-close text-sm">Закрыть</button>
                      </div>
                      <pre className="text-xs max-h-[240px] overflow-auto">{JSON.stringify({
                        firstName: localStorage.getItem('firstName'),
                        lastName: localStorage.getItem('lastName'),
                        username: localStorage.getItem('username'),
                        email: localStorage.getItem('email'),
                        token: localStorage.getItem('token'),
                        onboarding: localStorage.getItem('onboarding_answers_v1')
                      }, null, 2)}</pre>
                      </div>
                    )}
                  </div>
                </div>
                
                <div className="flex flex-col gap-2 mb-10 max-w-[700px]">
                  <div className="flex gap-4">
                    <input type="text" value={firstName} readOnly className="profile2-field flex-1 p-3 rounded-xl text-lg outline-none" />
                    <input type="text" value={lastName} readOnly className="profile2-field flex-1 p-3 rounded-xl text-lg outline-none" />
                  </div>
                  <div className="flex gap-4">
                    <input type="text" value={username} readOnly className="profile2-field flex-1 p-3 rounded-xl text-lg outline-none" />
                    <input type="text" value={email} readOnly className="profile2-field flex-1 p-3 rounded-xl text-lg outline-none" />
                  </div>
                  <div className="flex gap-4">
                    <input type="text" value={city} readOnly className="profile2-field flex-1 p-3 rounded-xl text-lg outline-none" />
                    <input type="text" value={profession} readOnly className="profile2-field flex-1 p-3 rounded-xl text-lg outline-none" />
                  </div>
                  <div className="flex gap-4">
                    <input type="text" value={birthDate} readOnly className="profile2-field flex-1 p-3 rounded-xl text-lg outline-none" />
                    <input type="text" value={friendsCount !== null ? `${friendsCount} друзей` : '—'} readOnly className="profile2-field flex-1 p-3 rounded-xl text-lg outline-none" />
                  </div>
                  <div className="w-full">
                    <textarea readOnly className="profile2-field w-full p-3 rounded-xl text-lg resize-none min-h-[80px] font-inherit" value={bio}></textarea>
                  </div>
                </div>

                {interestTags.length > 0 && (
                <div className="profile2-tags-panel border rounded-lg p-5 min-h-[100px] w-full max-w-[700px]">
                  <div className="flex flex-wrap gap-2">
                    {interestTags.map((t, i) => (
                      <span key={i} className="profile2-tag px-3 py-2 rounded-md text-sm font-semibold">{t}</span>
                    ))}
                  </div>
                </div>
                )}
            </div>
        </div>
      </main>
      <Footer/>
    </div>
  );
}

export default Profile;

