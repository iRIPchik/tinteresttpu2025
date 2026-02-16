import React, { useState, useEffect } from 'react';
import { useNavigate } from 'react-router-dom';
import Footer from '../../components/Footer';
import photo7 from './7.png'; 
import onboardingStorage from '../../utils/onboardingStorage';
import Header_Que from '../../components/Header_Que';
import { API_BASE } from '../../config';

const topics = [
  { id: 701, label: 'Искусство и культура' },
  { id: 702, label: 'Наука и технологии' },
  { id: 703, label: 'Животные и природа' },
  { id: 704, label: 'Кино и музыка' },
  { id: 705, label: 'Психология и саморазвитие' },
  { id: 706, label: 'Дружеское общение' },
  { id: 707, label: 'Другое' },
];

function QuestionnaireStep7() {
  const [selectedTopics, setSelectedTopics] = useState([]);
  const navigate = useNavigate();

  useEffect(() => {
    const answers = onboardingStorage.getAnswers();
    if (answers && answers[7]) setSelectedTopics(answers[7]);
  }, []);

  const toggleTopic = (id) => {
    if (selectedTopics.includes(id)) {
      setSelectedTopics(selectedTopics.filter(item => item !== id));
    } else {
        setSelectedTopics([...selectedTopics, id]);
    }
  };

  return (
    <div className="bg-[#FFFBF5] min-h-screen flex flex-col font-['TT_Norms_Pro']">
      <Header_Que />
      <main className="flex-1 flex justify-center">
        <div className="flex-grow w-full px-4 md:max-w-[82%] md:px-0 mx-auto">
            {/* Back Button */}
            <button onClick={() => navigate(-1)} className="text-[#645D59] text-[16px] flex items-center gap-2 hover:text-[#FF6B35] transition w-fit bg-transparent border-none cursor-pointer mt-4">
              <svg width="20" height="20" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg" className="rotate-0">
                    <path d="M19 12H5M5 12L12 19M5 12L12 5" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"/>
              </svg>
              Назад
            </button>
            <h1 className="text-center text-[22px] md:text-[30px] font-bold text-[#2C2C2C] mb-6 mt-2 md:mt-0">
                Какие темы для разговора тебе интересны?
            </h1>

            <div className="flex flex-wrap justify-center items-center gap-2 md:gap-4 max-w-[1000px] mx-auto mb-8 md:mb-4">
                {topics.map(topic => (
                    <button
                        key={topic.id}
                        onClick={() => toggleTopic(topic.id)}
                        className={`px-3 py-3 rounded-lg text-sm md:text-lg font-tt-norms-pro transition-colors border border-[#E0E0E0] cursor-pointer whitespace-pre-line leading-tight text-center h-auto
                            ${selectedTopics.includes(topic.id) 
                                ? 'bg-[rgba(255,107,53,0.7)] border-[#FF6B35] text-[#1A1A1A]' 
                                : 'bg-[#FCFCFC] hover:bg-gray-50 text-[#1A1A1A]'
                            }`}
                    >
                        {topic.label}
                    </button>
                ))}
            </div>

            <div className="flex flex-col md:flex-row justify-between items-center md:items-start gap-6 md:gap-0 pb-8 md:pb-0">
                <div className="w-[200px] md:w-[300px] hidden md:block">
                    <img 
                        src={photo7}
                        alt="Illustration" 
                        className="w-full h-auto "
                    />
                </div>

                <div className="flex flex-row justify-end md:justify-start items-center gap-2 md:gap-6 w-full md:w-auto">
                    <span className={`${selectedTopics.length >= 1 ? 'font-tt-norms-pro text-[rgba(130, 130, 130, 0.8)]' : 'text-[rgba(130, 130, 130, 0.8)]'} font-medium text-right md:text-left text-xs md:text-base`}>
                        Выберите от&nbsp;1 или более вариантов ответа
                    </span>
                    <button 
                        disabled={selectedTopics.length === 0}
                        onClick={async () => {
                            // save this step
                            onboardingStorage.setAnswer(7, selectedTopics);
          
                            // collect all answers, normalize keys to numbers and values to arrays of numbers
                            const raw = onboardingStorage.getAnswers();
                            const payload = {};
                            Object.keys(raw).forEach(k => {
                              const idx = Number(k);
                              if (!Number.isNaN(idx)) {
                                payload[idx] = Array.isArray(raw[k]) ? raw[k].map(v => Number(v)) : [];
                              } 
                            } );
                            console.log('Sending onboarding payload', payload);
          
                            try {
                              const headers = { 'Content-Type': 'application/json' };
                              const token = localStorage.getItem('token');
                              if (token) headers['Authorization'] = `Bearer ${token}`;
          
                              const resp = await fetch(`${API_BASE}/api/Onboarding/answers/by-index`, {
                                method: 'PUT',
                                headers,
                                // include credentials if backend uses cookies
                                credentials: token ? 'omit' : 'include',
                                body: JSON.stringify(payload)
                              } );
          
                              if (!resp.ok) {
                                const text = await resp.text();
                                alert(`Ошибка отправки ответов: ${resp.status} ${resp.statusText}\n${text}`);
                                return;
                              }
          
                              // success: очистим ответы и обновим локальное представление профиля
                              onboardingStorage.clearAnswers();
          
                              // Попробуем получить актуальный профиль с сервера и сохранить в localStorage
                              try {
                                const token = localStorage.getItem('token');
                                if (token) {
                                  const profileResp = await fetch(`${API_BASE}/api/Profile/me`, {
                                    method: 'GET',
                                    headers: { 'Authorization': `Bearer ${token}`, 'Content-Type': 'application/json' }
                                  });
                                  if (profileResp.ok) {
                                    const profile = await profileResp.json();
                                    try {
                                      localStorage.setItem('firstName', profile.firstName || '');
                                      localStorage.setItem('lastName', profile.lastName || '');
                                      // nickname может идти с @ — сохраняем без @
                                      const nick = profile.nickname ? profile.nickname.replace(/^@+/, '') : '';
                                      localStorage.setItem('username', nick);
                                      localStorage.setItem('email', profile.email || '');
                                      if (profile.city) localStorage.setItem('city', profile.city);
                                      if (profile.jobTitle) localStorage.setItem('profession', profile.jobTitle);
                                      if (profile.birthDate) localStorage.setItem('birthDate', profile.birthDate);
                                      if (profile.bio) localStorage.setItem('bio', profile.bio);
                                    } catch (e) {
                                      console.warn('Failed to write profile to localStorage', e);
                                    }
                                  }
                                }
                              } catch (e) {
                                console.warn('Failed to refresh profile after onboarding', e);
                              }
          
                              navigate('/edit-profile');
                            } catch (err) {
                              console.error('Submit onboarding error', err);
                              alert('Ошибка соединения с сервером при отправке ответов.');
                            }
                          }}
                        className={`w-auto px-6 py-2 md:px-10 md:py-3 rounded-lg text-sm md:text-lg font-bold transition-colors border-none cursor-pointer no-underline
                        ${selectedTopics.length === 0 
                            ? 'bg-gray-300 text-gray-500 cursor-not-allowed' 
                            : 'bg-[#FF6B35] text-[#FFFBF5] hover:bg-[#E55A2B]'
                        }`}
                    >
                      Завершить
                    </button>
                </div>
            </div>
        </div>
      </main>
      <Footer />
    </div>
  );
}

export default QuestionnaireStep7;
