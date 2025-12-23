import React, { useState, useEffect } from 'react';
import { Link } from 'react-router-dom';
import Header from '../../components/Header';
import Footer from '../../components/Footer';
import 'bootstrap-icons/font/bootstrap-icons.css';
import photo2 from './2.png'; // Using the same image or a placeholder if needed
import onboardingStorage from '../../utils/onboardingStorage';
import { useNavigate } from 'react-router-dom';
import Header_Que from '../../components/Header_Que';

const activities = [
  { id: 201, label: 'Посещение мероприятий (концерты, театр, выставки)' },
  { id: 202, label: 'Путешествия и экскурсии' },
  { id: 203, label: 'Активно (походы и велосипеды)' },
  { id: 204, label: 'Встречи с друзьями'},
  { id: 205, label: 'Спокойно (дом, книги, кино)' },
  { id: 206, label: 'Другое' },
];
  
function QuestionnaireStep2() {
  const [selectedActivities, setSelectedActivities] = useState([]);
  const navigate = useNavigate();

  useEffect(() => {
    const answers = onboardingStorage.getAnswers();
    if (answers && answers[2]) {
      setSelectedActivities(answers[2]);
    } else {
      setSelectedActivities(activities.filter(i => i.selected).map(i => i.id));
    }
  }, []);

  const toggleActivity = (id) => {
    if (selectedActivities.includes(id)) {
      setSelectedActivities(selectedActivities.filter(item => item !== id));
    } else {
      if (selectedActivities.length < 5) {
        setSelectedActivities([...selectedActivities, id]);
      }
    }
  };



  return (
    <div className="bg-[#FFFBF5] min-h-screen flex flex-col font-['TT_Norms_Pro']">
      <Header_Que />
      <main className="flex-1 py-10 px-5 flex justify-center">
        <div className="max-w-[1200px] w-full relative">
            <div className="mb-8">
                <Link to="/new-questionnaire" className="text-[#2A2422] no-underline flex items-center gap-2 text-sm font-medium hover:text-[#1A1A1A]">
                    <i className="bi bi-arrow-left"></i> Назад
                </Link>
            </div>
            <h1 className="text-center text-[32px] font-bold text-[#2C2C2C] mb-12">
                Как предпочитаешь проводить свободное время?
            </h1>

          

            <div className="flex flex-wrap justify-center gap-4 max-w-[1000px] mx-auto mb-20">
                {activities.map(activity => (
                    <button
                        key={activity.id}
                        onClick={() => toggleActivity(activity.id)}
                        style={{ color: selectedActivities.includes(activity.id) ? '#9B2602' : '#333' }}
                        className={`px-8 py-4 rounded-lg text-lg font-medium transition-colors border border-[#E0E0E0] cursor-pointer
                            ${selectedActivities.includes(activity.id) 
                                ? 'bg-[#FF9E7D] border-[#FF9E7D]' 
                                : 'bg-[#FCFCFC] hover:bg-gray-50'
                            }`}
                    >
                        {activity.label}
                    </button>
                ))}
            </div>

            <div className="flex justify-between items-start">
                <div className="ml-12 w-[400px]">
                     {/* Placeholder for the illustration */}
                    <img 
                        src={photo2}
                        alt="Meditation Illustration" 
                        className="w-full h-auto "
                    />
                </div>

                <div className="flex items-center gap-6 mt-10">
                    <span className={`${selectedActivities.length >= 1 ? 'text-[#666]' : 'text-[#9B2602]'} font-medium`}>
                        Выберите минимум 1 вариант ответа
                    </span>
                    <button onClick={() => {
                      onboardingStorage.setAnswer(2, selectedActivities);
                      navigate('/questionnaire-step-3');
                    }} className="bg-[#FF5722] text-white px-12 py-3 rounded-lg text-lg font-bold hover:bg-[#F4511E] transition-colors border-none cursor-pointer no-underline">
                      Далее
                    </button>
                </div>
            </div>
        </div>
      </main>
      <Footer />
    </div>
    // <div className="bg-[#FFFBF5] min-h-screen flex flex-col font-['TT_Norms_Pro']">
    //   <Header />
    //   <main className="flex-1 py-10 px-5 flex justify-center">
    //     <div className="max-w-[1200px] w-full relative">
    //         <div className="mb-8">
    //             <Link to="/new-questionnaire" className="text-[#333] no-underline flex items-center gap-2 text-sm font-medium hover:opacity-70">
    //                 <i className="bi bi-arrow-left"></i> Назад
    //             </Link>
    //         </div>

    //         <h1 className="text-center text-[32px] font-bold text-[#2C2C2C] mb-12">
    //             Как предпочитаешь проводить свободное время?
    //         </h1>

    //         <div className="grid grid-cols-3 gap-4 max-w-[1000px] mx-auto mb-20">
    //             {activities.map(activity => (
    //                 <button
    //                     key={activity.id}
    //                     onClick={() => toggleActivity(activity.id)}
    //                     style={{ color: selectedActivities.includes(activity.id) ? '#9B2602' : '#333' }}
    //                     className={`px-8 py-4 rounded-lg text-lg font-medium transition-colors border border-[#E0E0E0] cursor-pointer
    //                         ${selectedActivities.includes(activity.id) 
    //                             ? 'bg-[#FF9E7D] border-[#FF9E7D]' 
    //                             : 'bg-[#FCFCFC] hover:bg-gray-50'
    //                         }`}
    //                 >
    //                     {activity.label}
    //                 </button>
    //             ))}
    //         </div>

    //         <div className="flex justify-between items-start">
    //             <div className="w-[400px] ml-12">
    //                  {/* Placeholder for the illustration - using the same one or a new one if provided */}
    //                 <img 
    //                     src={photo2} 
    //                     alt="Reading Illustration" 
    //                     className="w-full h-auto"
    //                 />
    //             </div>
    //             <div className="flex items-center gap-6 mt-10">
    //                 <span className={`${selectedActivities.length >= 2 && selectedActivities.length <= 5 ? 'text-[#666]' : 'text-[#9B2602]'} font-medium`}>
    //                     Выберите от 2 до 5 вариантов ответа
    //                 </span>
    //                 <button onClick={() => {
    //                   onboardingStorage.setAnswer(2, selectedActivities);
    //                   navigate('/questionnaire-step-3');
    //                 }} className="bg-[#FF5722] text-white px-12 py-3 rounded-lg text-lg font-bold hover:bg-[#F4511E] transition-colors border-none cursor-pointer">
    //                   Далее
    //                 </button>
    //             </div>
    //         </div>
    //     </div>
    //   </main>
    //   <Footer />
    // </div>
  );
}

export default QuestionnaireStep2;
