import React, { useState, useEffect } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import Header from '../../components/Header/Header';
import Footer from '../../components/Footer';
import 'bootstrap-icons/font/bootstrap-icons.css';
import Foto_профиль from './Фото_профиль.jpeg';
import { resolveAvatarUrl } from '../../utils/avatar';
import { API_BASE } from '../../config';

function Profile() {
  const navigate = useNavigate();
  const [userData, setUserData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [friendsCount, setFriendsCount] = useState(null);
  const [showLogoutModal, setShowLogoutModal] = useState(false);
  const [isDarkMode, setIsDarkMode] = useState(() => {
    return document.documentElement.getAttribute('data-theme') === 'dark';
  });

  const toggleTheme = () => {
    const nextTheme = isDarkMode ? 'light' : 'dark';
    document.documentElement.setAttribute('data-theme', nextTheme);
    localStorage.setItem('theme', nextTheme);
    setIsDarkMode(!isDarkMode);
  };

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

        try {
          const likesResp = await fetch(`${API_BASE}/api/Likes/mutual-likes`, {
            headers: { 'Authorization': `Bearer ${token}` }
          });
          if (likesResp.ok) {
            const likes = await likesResp.json();
            setFriendsCount(Array.isArray(likes) ? likes.length : data.friendsCount ?? 0);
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
    return (
      <div className="profile-page profile-page--loading">
        <div>Загрузка...</div>
      </div>
    );
  }

  const firstName = userData?.firstName || "";
  const lastName = userData?.lastName || "";
  const birthDate = userData?.birthDate ? new Date(userData.birthDate).toLocaleDateString('ru-RU') : "";
  const username = userData?.username || userData?.nickname || "username";
  const avatarUrl = userData?.avatarUrl ? resolveAvatarUrl(userData.avatarUrl) : Foto_профиль;

  const allPhotos = (userData?.photos || []).map(p => {
    if (typeof p === 'string') return resolveAvatarUrl(p);
    return resolveAvatarUrl(p.url || p.Url);
  });
  
  const displayPhotos = allPhotos.length > 0 ? allPhotos.slice(0, 5) : Array(5).fill(null); 
  const extraPhotosCount = Math.max(0, allPhotos.length - 5);

  const rawInterests = (userData?.onboarding && userData.onboarding.length > 0)
      ? userData.onboarding.flatMap(q => q.selected?.map(s => s.text) || [])
      : [];

  const interests = rawInterests.filter(interest => {
    if (!interest) return false;
    const lower = interest.toLowerCase().trim();
    if (lower === 'другое' || lower === 'other') return false;
    if (lower.startsWith('option #')) return false;
    return true;
  });

  const description = userData?.description || userData?.bio || "";

  return (
    <div className="profile-page">
      <Header activeHref="/profile" authenticated />
      
      <div className="profile-page__canvas">
        <button onClick={() => navigate(-1)} className="profile-page__back">
          <svg width="20" height="20" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg">
            <path d="M19 12H5M5 12L12 19M5 12L12 5" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"/>
          </svg>
          <span>Назад</span>
        </button>

        <div className="profile-layout">
          {/* Left Column Card */}
          <div className="profile-card">
            <div className="profile-card__avatar-wrap">
              <img 
                src={avatarUrl} 
                alt="Avatar" 
                className="profile-card__avatar"
                onError={(e) => { e.target.onerror = null; e.target.src = Foto_профиль; }} 
              />
            </div>

            {/* Mobile Header Block */}
            <div className="profile-card__name-block-mobile">
              <h2 className="profile-card__name-mobile">{firstName} {lastName}</h2>
              <div className="profile-card__nickname-mobile">
                {username.startsWith('@') ? username : `@${username}`}
              </div>
            </div>

            {/* Edit / Switch row */}
            <div className="profile-card__edit-row">
              <button 
                className={`profile-card__switch ${isDarkMode ? 'is-on' : ''}`} 
                onClick={toggleTheme}
                title="Переключить тему"
              >
                <span></span>
              </button>
              <Link to="/edit-profile" className="profile-card__edit">
                <svg width="14" height="14" viewBox="0 0 23 22" fill="none" xmlns="http://www.w3.org/2000/svg">
                  <path d="M17.4588 0.20197C17.5256 0.137948 17.6049 0.0871543 17.6922 0.0524969C17.7795 0.0178396 17.8731 0 17.9677 0C18.0622 0 18.1558 0.0178396 18.2431 0.0524969C18.3305 0.0871543 18.4098 0.137948 18.4765 0.20197L22.7888 4.32679C22.8558 4.39065 22.9089 4.46651 22.9451 4.55003C22.9813 4.63355 23 4.72309 23 4.81352C23 4.90394 22.9813 4.99348 22.9451 5.077C22.9089 5.16052 22.8558 5.23639 22.7888 5.30025L8.41448 19.0496C8.3455 19.1152 8.26335 19.1666 8.17299 19.2009L0.985803 21.9508C0.855192 22.0008 0.712109 22.013 0.574293 21.986C0.436477 21.9589 0.309988 21.8938 0.210508 21.7986C0.111028 21.7035 0.0429317 21.5825 0.0146609 21.4507C-0.0136098 21.3189 -0.000811566 21.182 0.051469 21.0571L2.92634 14.1824C2.96218 14.0959 3.01597 14.0173 3.08446 13.9514L17.4588 0.20197ZM16.1091 3.43858L19.4051 6.59132L21.2637 4.81352L17.9677 1.66078L16.1091 3.43858ZM18.3889 7.5634L15.0928 4.41066L5.74947 13.3478V13.7506H6.46819C6.6588 13.7506 6.84161 13.8231 6.9764 13.952C7.11118 14.0809 7.18691 14.2558 7.18691 14.4381V15.1256H7.90562C8.09624 15.1256 8.27905 15.198 8.41384 15.3269C8.54862 15.4558 8.62434 15.6307 8.62434 15.813V16.5005H9.04551L18.3889 7.5634ZM4.35803 14.6787L4.20566 14.8245L2.00926 20.0781L7.50171 17.9772L7.65407 17.8314C7.51697 17.7824 7.39877 17.6946 7.31529 17.5796C7.23181 17.4646 7.18702 17.328 7.18691 17.188V16.5005H6.46819C6.27757 16.5005 6.09476 16.4281 5.95998 16.2992C5.82519 16.1702 5.74947 15.9954 5.74947 15.813V15.1256H5.03075C4.88439 15.1255 4.74155 15.0826 4.62134 15.0028C4.50112 14.9229 4.40926 14.8099 4.35803 14.6787Z" fill="#FF6B35"/>
                </svg>
                <span>Редактировать профиль</span>
              </Link>
            </div>

            {/* Meta Data Block */}
            <div className="profile-card__meta">
              {userData?.email && (
                <div>
                  <dt>Почта</dt>
                  <dd title={userData.email}>{userData.email}</dd>
                </div>
              )}
              <div>
                <dt>Дата рождения</dt>
                <dd>{birthDate || '—'}</dd>
              </div>
              <div>
                <dt>Профессия</dt>
                <dd>{userData?.jobTitle || userData?.profession || '—'}</dd>
              </div>
              <div>
                <dt>Город</dt>
                <dd>{userData?.city || '—'}</dd>
              </div>
            </div>

            {/* Logout button */}
            <button onClick={handleLogout} className="profile-card__logout">
              <i className="bi bi-box-arrow-right"></i>
              <span>Выйти из профиля</span>
            </button>

            {/* Mobile Switch row */}
            <div className="profile-card__switch-row-mobile">
              <span className="profile-card__switch-label-mobile">Темная тема</span>
              <button 
                className={`profile-card__switch--mobile ${isDarkMode ? 'is-on' : ''}`} 
                onClick={toggleTheme}
              >
                <span></span>
              </button>
            </div>
          </div>

          {/* Right Column Details */}
          <div className="profile-details">
            <div className="profile-details__header">
              <h1>{firstName} {lastName}</h1>
              <p>
                {username.startsWith('@') ? username : `@${username}`}
              </p>
            </div>

            <div className="profile-details__section">
              <h2>Описание</h2>
              <div className="profile-details__about">
                <p className={`profile-details__about-text ${description ? '' : 'is-ghost'}`}>
                  {description || "Описание отсутствует"}
                </p>
              </div>
            </div>

            {interests.length > 0 && (
              <div className="profile-tags">
                {interests.map((tag, idx) => (
                  <span key={idx}>{tag}</span>
                ))}
              </div>
            )}

            <div className="profile-photos-section">
              <h2>Фотографии</h2>
              <div className="profile-photos">
                {displayPhotos.map((p, idx) => {
                  const isMore = idx === 4 && extraPhotosCount > 0;
                  if (isMore) {
                    return (
                      <div key={idx} className="profile-photos__item profile-photos__item--more">
                        {p ? <img src={p} alt="" /> : <div className="profile-photos__empty" style={{background: '#ffffff', width: '100%', height: '100%'}}></div>}
                        <div className="profile-photos__film"></div>
                        <div className="profile-photos__more">+{extraPhotosCount}</div>
                      </div>
                    );
                  }
                  return (
                    <div key={idx} className="profile-photos__item">
                      {p ? <img src={p} alt="" /> : <div className="profile-photos__empty" style={{background: '#ffffff', width: '100%', height: '100%'}}></div>}
                    </div>
                  );
                })}
              </div>
            </div>
          </div>
        </div>
      </div>

      {showLogoutModal && (
        <div className="profile-logout-modal">
          <div className="profile-logout-modal__backdrop" onClick={() => setShowLogoutModal(false)}></div>
          <div className="profile-logout-modal__content">
            <h2>Действительно хочешь выйти<br/>из профиля?</h2>
            <div className="profile-logout-modal__actions">
              <button onClick={confirmLogout}>Да</button>
              <button onClick={() => setShowLogoutModal(false)}>Нет, остаться</button>
            </div>
          </div>
        </div>
      )}

      <Footer />
    </div>
  );
}

export default Profile;
