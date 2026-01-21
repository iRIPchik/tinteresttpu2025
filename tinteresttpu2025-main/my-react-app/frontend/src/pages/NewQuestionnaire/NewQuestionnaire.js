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
      if (selectedInterests.length < 5) {
        setSelectedInterests([...selectedInterests, id]);
      }
    }
  };

  return (
    <div className="bg-[#FFFBF5] min-h-screen flex flex-col font-['TT_Norms_Pro']">
      <Header_Que />
      <main className="flex-1 py-10 px-5 flex justify-center">
        <div className="max-w-[1200px] w-full relative">
            <div className="mb-8">
                <Link to="/edit-profile" className="text-[#2A2422] no-underline flex items-center gap-2 text-sm font-medium hover:text-[#1A1A1A]">
                    <i className="bi bi-arrow-left"></i> Назад
                </Link>
            </div>
            <h1 className="text-center text-[32px] font-bold text-[#2C2C2C] mb-12">
                Какое направление досуга тебе ближе?
            </h1>

          

            <div className="flex flex-wrap justify-center gap-4 max-w-[1000px] mx-auto mb-20">
                {interests.map(interest => (
                    <button
                        key={interest.id}
                        onClick={() => toggleInterest(interest.id)}
                        style={{ color: selectedInterests.includes(interest.id) ? '#9B2602' : '#333' }}
                        className={`px-8 py-4 rounded-lg text-lg font-medium transition-colors border border-[#E0E0E0] cursor-pointer
                            ${selectedInterests.includes(interest.id) 
                                ? 'bg-[#FF9E7D] border-[#FF9E7D]' 
                                : 'bg-[#FCFCFC] hover:bg-gray-50'
                            }`}
                    >
                        {interest.label}
                    </button>
                ))}
            </div>

            <div className="flex justify-between items-start">
                <div className="ml-12 w-[400px]">
                     {/* Placeholder for the illustration */}
                    <img 
                        src={photo1}
                        alt="Meditation Illustration" 
                        className="w-full h-auto "
                    />
                </div>

                <div className="flex items-center gap-6 mt-10">
                    <span className={`${selectedInterests.length >= 1 ? 'text-[#666]' : 'text-[#9B2602]'} font-medium`}>
                        Выберите минимум 1 вариант ответа
                    </span>
                    <button onClick={() => {
                      onboardingStorage.setAnswer(1, selectedInterests);
                      navigate('/questionnaire-step-2');
                    }} className="bg-[#FF5722] text-white px-12 py-3 rounded-lg text-lg font-bold hover:bg-[#F4511E] transition-colors border-none cursor-pointer no-underline">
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
