import React, { useState, useEffect } from 'react';
import { Link } from 'react-router-dom';
import Header from '../../components/Header';
import Footer from '../../components/Footer';
import 'bootstrap-icons/font/bootstrap-icons.css';
import photo4 from './4.png'; // Placeholder
import onboardingStorage from '../../utils/onboardingStorage';
import { useNavigate } from 'react-router-dom';
import Header_Que from '../../components/Header_Que';

const priorities = [
  { id: 401, label: 'Саморазвитие и новые знания' },
  { id: 402, label: 'Успех и признание' },
  { id: 403, label: 'Помощь другим' },
  { id: 404, label: 'Творчество' },
  { id: 405, label: 'Семья и друзья' },
  { id: 406, label: 'Другое' },
];
function QuestionnaireStep4() {
  const [selectedPriorities, setSelectedPriorities] = useState([]);
  const navigate = useNavigate();

  useEffect(() => {
    const answers = onboardingStorage.getAnswers();
    if (answers && answers[4]) {
      setSelectedPriorities(answers[4]);
    } else {
      setSelectedPriorities(priorities.filter(i => i.selected).map(i => i.id));
    }
  }, []);

  const togglePriority = (id) => {
    if (selectedPriorities.includes(id)) {
      setSelectedPriorities(selectedPriorities.filter(item => item !== id));
    } else {
      if (selectedPriorities.length < 5) {
        setSelectedPriorities([...selectedPriorities, id]);
      }
    }
  }; 



  return (
    <div className="bg-[#FFFBF5] min-h-screen flex flex-col font-['TT_Norms_Pro']">
      <Header_Que />
      <main className="flex-1 py-10 px-5 flex justify-center">
        <div className="max-w-[1200px] w-full relative">
            <div className="mb-8">
                <Link to="/questionnaire-step-3" className="text-[#2A2422] no-underline flex items-center gap-2 text-sm font-medium hover:text-[#1A1A1A]">
                    <i className="bi bi-arrow-left"></i> Назад
                </Link>
            </div>
            <h1 className="text-center text-[32px] font-bold text-[#2C2C2C] mb-12">
                Что для тебя главное в жизни?
            </h1>

        

            <div className="flex flex-wrap justify-center gap-4 max-w-[1000px] mx-auto mb-20">
                {priorities.map(priority => (
                    <button
                        key={priority.id}
                        onClick={() => togglePriority(priority.id)}
                        style={{ color: selectedPriorities.includes(priority.id) ? '#9B2602' : '#333' }}
                        className={`px-8 py-4 rounded-lg text-lg font-medium transition-colors border border-[#E0E0E0] cursor-pointer
                            ${selectedPriorities.includes(priority.id) 
                                ? 'bg-[#FF9E7D] border-[#FF9E7D]' 
                                : 'bg-[#FCFCFC] hover:bg-gray-50'
                            }`}
                    >
                        {priority.label}
                    </button>
                ))}
            </div>

            <div className="flex justify-between items-start">
                <div className="ml-12 w-[400px]">
                     {/* Placeholder for the illustration */}
                    <img 
                        src={photo4}
                        alt="Meditation Illustration" 
                        className="w-full h-auto "
                    />
                </div>

                <div className="flex items-center gap-6 mt-10">
                    <span className={`${selectedPriorities.length >= 1 ? 'text-[#666]' : 'text-[#9B2602]'} font-medium`}>
                        Выберите минимум 1 вариант ответа
                    </span>
                    <button onClick={() => {
                      onboardingStorage.setAnswer(4, selectedPriorities);
                      navigate('/questionnaire-step-5');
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
    //             <Link to="/questionnaire-step-3" className="text-[#333] no-underline flex items-center gap-2 text-sm font-medium hover:opacity-70">
    //                 <i className="bi bi-arrow-left"></i> Назад
    //             </Link>
    //         </div>

    //         <h1 className="text-center text-[32px] font-bold text-[#2C2C2C] mb-12">
    //             Что для тебя главное в жизни?
    //         </h1>

    //         <div className="flex flex-wrap justify-center gap-4 max-w-[1100px] mx-auto mb-20">
    //             {priorities.map(priority => (
    //                 <button
    //                     key={priority.id}
    //                     onClick={() => togglePriority(priority.id)}
    //                     style={{ color: selectedPriorities.includes(priority.id) ? '#9B2602' : '#333' }}
    //                     className={`px-6 py-4 rounded-lg text-lg font-medium transition-colors border border-[#E0E0E0] cursor-pointer min-w-[200px]
    //                         ${selectedPriorities.includes(priority.id) 
    //                             ? 'bg-[#FF9E7D] border-[#FF9E7D]' 
    //                             : 'bg-[#FCFCFC] hover:bg-gray-50'
    //                         }`}
    //                 >
    //                     {priority.label}
    //                 </button>
    //             ))}
    //         </div>

    //         <div className="flex justify-between items-start">
    //             <div className="w-[300px] ml-20">
    //                  {/* Placeholder for the illustration */}
    //                 <img 
    //                     src={photo4} 
    //                     alt="Running Illustration" 
    //                     className="w-full h-auto"
    //                 />
    //             </div>
    //             <div className="flex items-center gap-6 mb-10">
    //                 <span className={`${selectedPriorities.length >= 2 && selectedPriorities.length <= 5 ? 'text-[#666]' : 'text-[#9B2602]'} font-medium`}>
    //                     Выберите от 2 до 5 вариантов ответа
    //                 </span>
    //                 <button onClick={() => {
    //                   onboardingStorage.setAnswer(4, selectedPriorities);
    //                   navigate('/questionnaire-step-5');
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

export default QuestionnaireStep4;
