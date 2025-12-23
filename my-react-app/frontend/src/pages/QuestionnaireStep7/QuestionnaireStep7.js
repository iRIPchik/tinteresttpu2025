import React, { useState, useEffect } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import Header from '../../components/Header';
import Footer from '../../components/Footer';
import photo7 from './7.png'; 
import onboardingStorage from '../../utils/onboardingStorage';
import Header_Que from '../../components/Header_Que';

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
      if (selectedTopics.length < 5) {
        setSelectedTopics([...selectedTopics, id]);
      }
    }
  };

  return (
    <div className="min-h-screen flex flex-col bg-[#FFF5F0]">
      <Header_Que />
      
      <main className="flex-grow flex flex-col items-center w-full px-4 pt-8">
        {/* Back Link */}
        <div className="w-full max-w-[1200px] mb-4">
             <Link to="/questionnaire-step-6" className="text-[#1A1A1A] text-[16px] font-tt-norms font-medium hover:opacity-70 flex items-center gap-2">
                <span>&larr;</span> Назад
            </Link>
        </div>

        {/* Title */}
        <h1 className="text-[#1A1A1A] text-[32px] md:text-[40px] font-tt-norms font-bold text-center mb-10">
            Какие темы для разговора тебе интересны?
        </h1>

        {/* Options */}
        <div className="flex flex-wrap justify-center gap-4 max-w-[1000px] mx-auto mb-20">
                {topics.map(topic => (
                    <button
                        key={topic.id}
                        onClick={() => toggleTopic(topic.id)}
                        style={{ color: selectedTopics.includes(topic.id) ? '#9B2602' : '#333' }}
                        className={`px-8 py-4 rounded-lg text-lg font-medium transition-colors border border-[#E0E0E0] cursor-pointer
                            ${selectedTopics.includes(topic.id) 
                                ? 'bg-[#FF9E7D] border-[#FF9E7D]' 
                                : 'bg-[#FCFCFC] hover:bg-gray-50'
                            }`}
                    >
                        {topic.label}
                    </button>
                ))}
            </div>

        {/* Bottom Section: Image and Next Button */}
        <div className="flex justify-between items-start">
            {/* Image */}
            <div className="mb-8 md:mb-0">
                <img src={photo7} alt="Illustration" className="max-w-[300px] md:max-w-[400px] h-auto mr-20" />
            </div>

            {/* Next Button Area */}
            <div className="flex items-center gap-6 mt-10">
                <span className={`${selectedTopics.length >= 1 ? 'text-[#666]' : 'text-[#9B2602]'} font-medium`}>
                        Выберите минимум 1 вариант ответа
                    </span>
                    {/* <button onClick={() => {
                                          onboardingStorage.setAnswer(6, selectedHabits);
                                          navigate('/questionnaire-step-7');
                                        }} className="bg-[#FF5722] text-white px-12 py-3 rounded-lg text-lg font-bold hover:bg-[#F4511E] transition-colors border-none cursor-pointer no-underline">
                                          Далее
                                        </button> */}
                <button onClick={async () => {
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

                    const resp = await fetch('http://127.0.0.1:7031/api/Onboarding/answers/by-index', {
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
                        const profileResp = await fetch('http://127.0.0.1:7031/api/Profile/me', {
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

                    navigate('/profile2');
                  } catch (err) {
                    console.error('Submit onboarding error', err);
                    alert('Ошибка соединения с сервером при отправке ответов.');
                  }
                }} className="bg-[#FF5722] text-white px-12 py-3 rounded-lg text-lg font-bold hover:bg-[#F4511E] transition-colors border-none cursor-pointer no-underline">
                  Завершить
                </button>
            </div>
        </div>

      </main>

      <Footer />
    </div>
  );
}

export default QuestionnaireStep7;
