import React, { useState, useEffect } from 'react';
import { Link } from 'react-router-dom';
import Header from '../../components/Header';
import Footer from '../../components/Footer';
import photo5 from './5.png'; 
import onboardingStorage from '../../utils/onboardingStorage';
import { useNavigate } from 'react-router-dom';
import Header_Que from '../../components/Header_Que';

const formats = [
  { id: 501, label: 'Онлайн-общение' },
  { id: 502, label: 'Встречи в живую' },
  { id: 503, label: 'Совместные занятия' },
  { id: 504, label: 'Групповые мероприятия' },
  { id: 505, label: 'Текстовые сообщения' },
  { id: 506, label: 'Другое' },
];

function QuestionnaireStep5() {
  const [selectedFormats, setSelectedFormats] = useState([]);
  const navigate = useNavigate();

  useEffect(() => {
    const answers = onboardingStorage.getAnswers();
    if (answers && answers[5]) {
      setSelectedFormats(answers[5]);
    } else {
      setSelectedFormats(formats.filter(i => i.selected).map(i => i.id));
    }
  }, []);

  const toggleFormat = (id) => {
    if (selectedFormats.includes(id)) {
      setSelectedFormats(selectedFormats.filter(item => item !== id));
    } else {
      if (selectedFormats.length < 5) {
        setSelectedFormats([...selectedFormats, id]);
      }
    }
  }; 

  return (
    <div className="bg-[#FFFBF5] min-h-screen flex flex-col font-['TT_Norms_Pro']">
      <Header_Que />
      <main className="flex-1 py-10 px-5 flex justify-center">
        <div className="max-w-[1200px] w-full relative">
            <div className="mb-8">
                <Link to="/questionnaire-step-4" className="text-[#2A2422] no-underline flex items-center gap-2 text-sm font-medium hover:text-[#1A1A1A]">
                    <i className="bi bi-arrow-left"></i> Назад
                </Link>
            </div>
            <h1 className="text-center text-[32px] font-bold text-[#2C2C2C] mb-12">
                Какой формат знакомства тебе предпочтителен?
            </h1>

        

            <div className="flex flex-wrap justify-center gap-4 max-w-[1000px] mx-auto mb-20">
                {formats.map(format => (
                    <button
                        key={format.id}
                        onClick={() => toggleFormat(format.id)}
                        style={{ color: selectedFormats.includes(format.id) ? '#9B2602' : '#333' }}
                        className={`px-8 py-4 rounded-lg text-lg font-medium transition-colors border border-[#E0E0E0] cursor-pointer
                            ${selectedFormats.includes(format.id) 
                                ? 'bg-[#FF9E7D] border-[#FF9E7D]' 
                                : 'bg-[#FCFCFC] hover:bg-gray-50'
                            }`}
                    >
                        {format.label}
                    </button>
                ))}
            </div>

            <div className="flex justify-between items-start">
                <div className="ml-12 w-[400px]">
                     {/* Placeholder for the illustration */}
                    <img 
                        src={photo5}
                        alt="Meditation Illustration" 
                        className="w-full h-auto "
                    />
                </div>

                <div className="flex items-center gap-6 mt-10">
                    <span className={`${selectedFormats.length >= 1 ? 'text-[#666]' : 'text-[#9B2602]'} font-medium`}>
                        Выберите минимум 1 вариант ответа
                    </span>
                    <button onClick={() => {
                      onboardingStorage.setAnswer(5, selectedFormats);
                      navigate('/questionnaire-step-6');
                    }} className="bg-[#FF5722] text-white px-12 py-3 rounded-lg text-lg font-bold hover:bg-[#F4511E] transition-colors border-none cursor-pointer no-underline">
                      Далее
                    </button>
                </div>
            </div>
        </div>
      </main>
      <Footer />
    </div>
    // <div className="min-h-screen flex flex-col bg-[#FFF5F0]">
    //   <Header />
      
    //   <main className="flex-grow flex flex-col items-center w-full px-4 pt-8">
    //     {/* Back Link */}
    //     <div className="w-full max-w-[1200px] mb-4">
    //          <Link to="/questionnaire-step-4" className="text-[#1A1A1A] text-[16px] font-tt-norms font-medium hover:opacity-70 flex items-center gap-2">
    //             <span>&larr;</span> Назад
    //         </Link>
    //     </div>

    //     {/* Title */}
    //     <h1 className="text-[#1A1A1A] text-[32px] md:text-[40px] font-tt-norms font-bold text-center mb-10">
    //         Какой формат знакомства тебе предпочтителен?
    //     </h1>

    //     {/* Options */}
    //     <div className="flex flex-wrap justify-center gap-4 max-w-[1000px] mb-12">
    //         {formats.map(format => (
    //             <button
    //                 key={format.id}
    //                 onClick={() => toggleFormat(format.id)}
    //                 className={`
    //                     px-6 py-3 rounded-[12px] border transition-all duration-200
    //                     text-[18px] font-tt-norms font-medium
    //                     ${selectedFormats.includes(format.id)
    //                         ? 'bg-[#FF6B35] text-white border-[#FF6B35]'
    //                         : 'bg-white text-[#1A1A1A] border-[#E5E5E5] hover:border-[#FF6B35]'
    //                     }
    //                 `}
    //             >
    //                 {format.label}
    //             </button>
    //         ))}
    //     </div>

    //     {/* Bottom Section: Image and Next Button */}
    //     <div className="w-full max-w-[1000px] flex flex-col md:flex-row justify-between items-end">
    //         {/* Image */}
    //         <div className="mb-8 md:mb-0">
    //             <img src={photo5} alt="Illustration" className="max-w-[300px] md:max-w-[400px] h-auto" />
    //         </div>

    //         {/* Next Button Area */}
    //         <div className="flex flex-col items-end gap-4 mb-10">
    //             <span className="text-[#808080] text-[16px] font-tt-norms font-medium">
    //                 Выберите от 1 до 5 вариантов ответа
    //             </span>
    //             <button onClick={() => {
    //               onboardingStorage.setAnswer(5, selectedFormats);
    //               navigate('/questionnaire-step-6');
    //             }} className="w-[180px] h-[50px] bg-[#FF6B35] text-white rounded-[8px] text-[18px] font-tt-norms font-medium hover:bg-[#e55a2b] transition-colors">
    //               Далее
    //             </button>
    //         </div>
    //     </div>

    //   </main>

    //   <Footer />
    // </div>
  );
}

export default QuestionnaireStep5;
