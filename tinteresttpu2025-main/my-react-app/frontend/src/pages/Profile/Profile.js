import React, { useState, useEffect } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import Header from '../../components/Header';
import Footer from '../../components/Footer';
import 'bootstrap-icons/font/bootstrap-icons.css';
import Фото_профиль from './Фото_профиль.jpeg';
import Header_Prof from '../../components/Header_Prof';
import { resolveAvatarUrl, withAvatarFallback } from '../../utils/avatar';

function Profile() {
  const navigate = useNavigate();
  const [showLogoutModal, setShowLogoutModal] = useState(false);
  const [showStorage, setShowStorage] = useState(false);
  const [userData, setUserData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [friendsCount, setFriendsCount] = useState(null);

  useEffect(() => {
    const fetchProfile = async () => {
      const token = localStorage.getItem('token');
      
      if (!token) {
        navigate('/log_in');
        return;
      }

      try {
        const response = await fetch('http://127.0.0.1:7031/api/Profile/me', {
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
            const likesResp = await fetch('http://127.0.0.1:7031/api/Likes/mutual-likes', {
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
    localStorage.removeItem('token');
    localStorage.removeItem('user');
    navigate('/log_in');
  };

  if (loading) {
    return <div className="flex justify-center items-center min-h-screen">Загрузка...</div>;
  }

  const storageSnapshot = {
    firstName: localStorage.getItem('firstName'),
    lastName: localStorage.getItem('lastName'),
    username: localStorage.getItem('username'),
    email: localStorage.getItem('email'),
    token: localStorage.getItem('token'),
    onboarding: localStorage.getItem('onboarding_answers_v1')
  };

  // Используем данные с сервера или дефолтные значения, если поле пустое
  const firstName = userData?.firstName || "Имя";
  const lastName = userData?.lastName || "Фамилия";
  const username = userData?.nickname || "nickname";
  const email = userData?.email || "email@example.com";
  const city = userData?.city || "Город";
  const profession = userData?.jobTitle || "Профессия";
  const birthDate = userData?.birthDate || "Дата рождения";
  const bio = userData?.bio || "Описание";
  const avatarUrl = userData?.avatarUrl ? resolveAvatarUrl(userData.avatarUrl) : Фото_профиль;

  return (
    <div className="bg-[#FFFBF5] min-h-screen flex flex-col font-['TT_Norms_Pro']">
      <Header_Prof/>
      <main className="flex-1 flex flex-col items-center py-10 px-4">
        <h1 className="text-[40px] font-bold text-[#2C2C2C] mb-12">Личный кабинет</h1>
        
        <div className="flex gap-20 max-w-[1200px] w-full items-start justify-center">
            <div className="w-auto shrink-0 pt-[68px] relative">
                {/* Main Image */}
                <div className="ml-12 relative z-10 w-[339px] h-[322px] rounded-xl overflow-hidden shadow-xl border-4 border-white bg-white">
                    <img src={avatarUrl} alt="Profile" className="w-full h-full object-cover" 
                         onError={withAvatarFallback(Фото_профиль)} />
                </div>
            </div>

            <div className="flex-1">
                <div className="flex justify-between items-center mb-6">
                    <Link to="/edit-profile" className="bg-transparent border-none text-lg font-bold cursor-pointer flex items-center gap-2 text-[#2C2C2C] no-underline hover:text-[#FF7A50] transition-colors">
                        <i className="bi bi-pencil"></i> Редактировать профиль
                    </Link>
                    <div className="relative">
                      <div className="flex items-center gap-4">
                        <button 
                          onClick={() => setShowLogoutModal(!showLogoutModal)}
                          className="bg-transparent border-none text-lg font-bold cursor-pointer flex items-center gap-2 text-[#C84630] hover:text-[#A03020] transition-colors"
                        >
                          <i className="bi bi-box-arrow-right"></i> Выйти из профиля
                        </button>
                      </div>
                        {showLogoutModal && (
                            <div className="absolute right-0 top-full mt-2 w-[300px] bg-white border border-[#E0E0E0] rounded-xl shadow-lg p-4 z-20">
                                <p className="text-center text-xs font-bold text-[#2C2C2C] mb-3">Действительно хочешь выйти из профиля?</p>
                                <div className="flex justify-center gap-14">
                                    <button onClick={handleLogout} className="px-2 py-1.5 border border-[#C84630] text-[#C84630] rounded-md text-xs font-bold no-underline hover:bg-red-50 bg-transparent cursor-pointer">
                                        Да
                                    </button>
                                    <button 
                                        onClick={() => setShowLogoutModal(false)} 
                                        className="px-3 py-1.5 bg-[#9B2602] text-white rounded-md text-xs font-bold border-none cursor-pointer hover:bg-[#7a1e01]"
                                    >
                                        Нет, остаться
                                    </button>
                                </div>
                            </div>
                        )}
                        {showStorage && (
                          <div className="absolute right-0 top-full mt-2 w-[360px] bg-white border border-[#E0E0E0] rounded-xl shadow-lg p-4 z-30">
                            <div className="flex justify-between items-center mb-2">
                              <strong>localStorage</strong>
                              <button onClick={() => setShowStorage(false)} className="text-sm text-[#666]">Закрыть</button>
                            </div>
                            <pre className="text-xs max-h-[240px] overflow-auto">{JSON.stringify(storageSnapshot, null, 2)}</pre>
                          </div>
                        )}
                    </div>
                </div>
                
                <div className="flex flex-col gap-2 mb-10 max-w-[700px]">
                    <div className="flex gap-4">
                        <input type="text" value={firstName} readOnly className="flex-1 p-3 border border-[#E0E0E0] rounded-xl bg-[#FFF5F2] text-lg text-[#333] outline-none" />
                        <input type="text" value={lastName} readOnly className="flex-1 p-3 border border-[#E0E0E0] rounded-xl bg-[#FFF5F2] text-lg text-[#333] outline-none" />
                    </div>
                    <div className="flex gap-4">
                        <input type="text" value={username} readOnly className="flex-1 p-3 border border-[#E0E0E0] rounded-xl bg-[#FFF5F2] text-lg text-[#333] outline-none" />
                        <input type="text" value={email} readOnly className="flex-1 p-3 border border-[#E0E0E0] rounded-xl bg-[#FFF5F2] text-lg text-[#333] outline-none" />
                    </div>
                    <div className="flex gap-4">
                        <input type="text" value={city} readOnly className="flex-1 p-3 border border-[#E0E0E0] rounded-xl bg-[#FFF5F2] text-lg text-[#333] outline-none" />
                        <input type="text" value={profession} readOnly className="flex-1 p-3 border border-[#E0E0E0] rounded-xl bg-[#FFF5F2] text-lg text-[#333] outline-none" />
                    </div>
                    <div className="flex gap-4">
                      <input type="text" value={birthDate} readOnly className="flex-1 p-3 border border-[#E0E0E0] rounded-xl bg-[#FFF5F2] text-lg text-[#333] outline-none" />
                      <input type="text" value={friendsCount !== null ? `${friendsCount} друзей` : '—'} readOnly className="flex-1 p-3 border border-[#E0E0E0] rounded-xl bg-[#FFF5F2] text-lg text-[#333] outline-none" />
                    </div>
                    <div className="w-full">
                        <textarea readOnly className="w-full p-3 border border-[#E0E0E0] rounded-xl bg-[#FFF5F2] text-lg text-[#333] resize-none min-h-[80px] font-inherit" value={bio}></textarea>
                    </div>
                </div>

               
                            <div className="border border-[#E0E0E0] rounded-lg p-5 bg-[#FCFCFC] min-h-[100px]  w-full max-w-[700px]">
                            <div className="flex flex-wrap gap-2">
                              {/* show interest tags only if onboarding answers available */}
                              {userData?.onboarding && userData.onboarding.length > 0 ? (
                                userData.onboarding.flatMap(q => q.selected).slice(0, 10).map(s => (
                                  <span key={s.id} className="bg-[#FF7A50] text-white px-3 py-2 rounded-md text-sm font-semibold">{s.text}</span>
                                ))
                              ) : null}
                            </div>
                        </div>
            </div>
        </div>
      </main>
      <Footer/>
    </div>
  );
}

export default Profile;
