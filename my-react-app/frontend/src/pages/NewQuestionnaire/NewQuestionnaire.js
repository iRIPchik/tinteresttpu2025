import React, { useState, useEffect } from 'react';
import { Link } from 'react-router-dom';
import Header from '../../components/Header';
import Footer from '../../components/Footer';
import 'bootstrap-icons/font/bootstrap-icons.css';
import photo1 from './1.png'
import onboardingStorage from '../../utils/onboardingStorage';
import { useNavigate } from 'react-router-dom';
import Header_Que from '../../components/Header_Que';


const interests = [
  { id: 101, label: 'Путешествия' },
  { id: 102, label: 'Кино и сериалы' },
  { id: 103, label: 'Музыка и концерты' },
  { id: 104, label: 'Чтение и литература'},
  { id: 105, label: 'Видеоигры и гейминг' },
  { id: 106, label: 'Спорт и активный отдых'},
  { id: 107, label: 'Кулинария и гастрономия' },
  { id: 108, label: 'Другое' },
];

function NewQuestionnaire() {
  const [selectedInterests, setSelectedInterests] = useState([]);
  const navigate = useNavigate();

  useEffect(() => {
    window.scrollTo(0, 0);
    const answers = onboardingStorage.getAnswers();
    if (answers && answers[1]) {
      setSelectedInterests(answers[1]);
    } else {
      setSelectedInterests(interests.filter(i => i.selected).map(i => i.id));
    }
  }, []);

  const toggleInterest = (id) => {
    if (selectedInterests.includes(id)) {
      setSelectedInterests(selectedInterests.filter(item => item !== id));
    } else {
      setSelectedInterests([...selectedInterests, id]);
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
                Какое направление досуга тебе ближе?
            </h1>

          

            <div className="flex flex-wrap justify-center items-center gap-2 md:gap-4 max-w-[1000px] mx-auto mb-8 md:mb-4">
                {interests.map(interest => (
                    <button
                        key={interest.id}
                        onClick={() => toggleInterest(interest.id)}
                        className={`px-3 py-3 rounded-lg text-sm md:text-lg font-tt-norms-pro transition-colors border border-[#E0E0E0] cursor-pointer whitespace-pre-line leading-tight text-center h-auto
                            ${selectedInterests.includes(interest.id) 
                                ? 'bg-[rgba(255,107,53,0.7)] border-[#FF6B35] text-[#1A1A1A]' 
                                : 'bg-[#FCFCFC] hover:bg-gray-50 text-[#1A1A1A]'
                            }`}
                    >
                        {interest.label}
                    </button>
                ))}
            </div>

            <div className="flex flex-col md:flex-row justify-between items-center md:items-start gap-6 md:gap-0 pb-8 md:pb-0">
                <div className="w-[200px] md:w-[300px] hidden md:block">
                     {/* Placeholder for the illustration */}
                    <img 
                        src={photo1}
                        alt="Meditation Illustration" 
                        className="w-full h-auto"
                    />
                </div>

                <div className="flex flex-row justify-end md:justify-start items-center gap-2 md:gap-6 w-full md:w-auto">
                    <span className={`${selectedInterests.length >= 1 ? 'font-tt-norms-pro text-[rgba(130, 130, 130, 0.8)]' : 'text-[rgba(130, 130, 130, 0.8)]'} font-medium text-right md:text-left text-xs md:text-base`}>
                        Выберите от&nbsp;1 или более вариантов ответа
                    </span>
                    <button 
                        disabled={selectedInterests.length === 0}
                        onClick={() => {
                          onboardingStorage.setAnswer(1, selectedInterests);
                          navigate('/questionnaire-step-2');
                        }} 
                        className={`w-auto px-6 py-2 md:px-10 md:py-3 rounded-lg text-sm md:text-lg font-bold transition-colors border-none cursor-pointer no-underline
                          ${selectedInterests.length === 0 
                            ? 'bg-gray-300 text-gray-500 cursor-not-allowed' 
                            : 'bg-[#FF6B35] text-[#FFFAF5] hover:bg-[#F4511E]'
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

export default NewQuestionnaire;
