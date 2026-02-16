import React, { useState, useEffect } from 'react';
import Footer from '../../components/Footer';
import photo6 from './6.png'; 
import onboardingStorage from '../../utils/onboardingStorage';
import { useNavigate } from 'react-router-dom';
import Header_Que from '../../components/Header_Que';

const habits = [
  { id: 601, label: 'Чёткое планирование всего'},
  { id: 602, label: 'Импровизация и спонтанные решения' },
  { id: 603, label: 'Спорт и ЗОЖ' },
  { id: 604, label: 'Ранний подъём' },
  { id: 605, label: 'Ночная активность' },
  { id: 606, label: 'Постоянное изучение нового' },
  { id: 607, label: 'Сознательное время для отдыха' },
  { id: 608, label: 'Другое' },
];

function QuestionnaireStep6() {
  const [selectedHabits, setSelectedHabits] = useState([]);
  const navigate = useNavigate();

  useEffect(() => {
    const answers = onboardingStorage.getAnswers();
    if (answers && answers[6]) {
      const sanitized = Array.isArray(answers[6]) ? answers[6].filter(id => id !== 601) : [];
      if (sanitized.length !== (answers[6] || []).length) {
        onboardingStorage.setAnswer(6, sanitized);
      }
      setSelectedHabits(sanitized);
    } else {
      setSelectedHabits([]);
    }
  }, []);

  const toggleHabit = (id) => {
    if (selectedHabits.includes(id)) {
      setSelectedHabits(selectedHabits.filter(item => item !== id));
    } else {
        setSelectedHabits([...selectedHabits, id]);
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
                Какие из этих привычек тебе ближе?
            </h1>

            <div className="flex flex-wrap justify-center items-center gap-2 md:gap-4 max-w-[1000px] mx-auto mb-8 md:mb-4">
                {habits.map(habit => (
                    <button
                        key={habit.id}
                        onClick={() => toggleHabit(habit.id)}
                        className={`px-3 py-3 rounded-lg text-sm md:text-lg font-tt-norms-pro transition-colors border border-[#E0E0E0] cursor-pointer whitespace-pre-line leading-tight text-center h-auto
                            ${selectedHabits.includes(habit.id) 
                                ? 'bg-[rgba(255,107,53,0.7)] border-[#FF6B35] text-[#1A1A1A]' 
                                : 'bg-[#FCFCFC] hover:bg-gray-50 text-[#1A1A1A]'
                            }`}
                    >
                        {habit.label}
                    </button>
                ))}
            </div>

            <div className="flex flex-col md:flex-row justify-between items-center md:items-start gap-6 md:gap-0 pb-8 md:pb-0">
                <div className="w-[200px] md:w-[300px] hidden md:block">
                    <img 
                        src={photo6}
                        alt="Illustration" 
                        className="w-full h-auto "
                    />
                </div>

                <div className="flex flex-row justify-end md:justify-start items-center gap-2 md:gap-6 w-full md:w-auto">
                    <span className={`${selectedHabits.length >= 1 ? 'font-tt-norms-pro text-[rgba(130, 130, 130, 0.8)]' : 'text-[rgba(130, 130, 130, 0.8)]'} font-medium text-right md:text-left text-xs md:text-base`}>
                        Выберите от&nbsp;1 или более вариантов ответа
                    </span>
                    <button 
                        disabled={selectedHabits.length === 0}
                        onClick={() => {
                          onboardingStorage.setAnswer(6, selectedHabits);
                          navigate('/questionnaire-step-7');
                        }} 
                        className={`w-auto px-6 py-2 md:px-10 md:py-3 rounded-lg text-sm md:text-lg font-bold transition-colors border-none cursor-pointer no-underline
                        ${selectedHabits.length === 0 
                            ? 'bg-gray-300 text-gray-500 cursor-not-allowed' 
                            : 'bg-[#FF6B35] text-[#FFFBF5] hover:bg-[#E55A2B]'
                        }`}
                    >
                      Далее
                    </button>
                </div>
            </div>
        </div>
      </main>
      <Footer />
    </div>
  );
}

export default QuestionnaireStep6;
