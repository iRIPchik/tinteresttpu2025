import React, { useState, useEffect } from 'react';
import { Link } from 'react-router-dom';
import Header from '../../components/Header';
import Footer from '../../components/Footer';
import 'bootstrap-icons/font/bootstrap-icons.css';
import photo3 from './3.png'; // Using the same image or a placeholder if needed
import onboardingStorage from '../../utils/onboardingStorage';
import { useNavigate } from 'react-router-dom';
import Header_Que from '../../components/Header_Que';



const atmospheres = [
   { id: 301, label: 'Лёгкий флирт' },
   { id: 302, label: 'Глубокие разговоры' },
   { id: 303, label: 'Обсуждение хобби' },
   { id: 304, label: 'Партнёрские отношения' },
   { id: 305, label: 'Философская и философская' },
   { id: 306, label: 'Непринуждённая' },
   { id: 307, label: 'Другое' },
];

  
function QuestionnaireStep3() {
  const [selectedAtmospheres, setSelectedAtmospheres] = useState([]);
  const navigate = useNavigate();

  useEffect(() => {
    const answers = onboardingStorage.getAnswers();
    if (answers && answers[3]) {
      setSelectedAtmospheres(answers[3]);
    } else {
      setSelectedAtmospheres(atmospheres.filter(i => i.selected).map(i => i.id));
    }
  }, []);

  const toggleAtmosphere = (id) => {
    if (selectedAtmospheres.includes(id)) {
      setSelectedAtmospheres(selectedAtmospheres.filter(item => item !== id));
    } else {
      if (selectedAtmospheres.length < 5) {
        setSelectedAtmospheres([...selectedAtmospheres, id]);
      }
    }
  };  

  return (
    <div className="bg-[#FFFBF5] min-h-screen flex flex-col font-['TT_Norms_Pro']">
      <Header_Que />
      <main className="flex-1 py-10 px-5 flex justify-center">
        <div className="max-w-[1200px] w-full relative">
            <div className="mb-8">
                <Link to="/questionnaire-step-2" className="text-[#2A2422] no-underline flex items-center gap-2 text-sm font-medium hover:text-[#1A1A1A]">
                    <i className="bi bi-arrow-left"></i> Назад
                </Link>
            </div>
            <h1 className="text-center text-[32px] font-bold text-[#2C2C2C] mb-12">
                Какую атмосферу общения ты предпочитаешь?
            </h1>

          

            <div className="flex flex-wrap justify-center gap-4 max-w-[1000px] mx-auto mb-20">
                {atmospheres.map(atmosphere => (
                    <button
                        key={atmosphere.id}
                        onClick={() => toggleAtmosphere(atmosphere.id)}
                        style={{ color: selectedAtmospheres.includes(atmosphere.id) ? '#9B2602' : '#333' }}
                        className={`px-8 py-4 rounded-lg text-lg font-medium transition-colors border border-[#E0E0E0] cursor-pointer
                            ${selectedAtmospheres.includes(atmosphere.id) 
                                ? 'bg-[#FF9E7D] border-[#FF9E7D]' 
                                : 'bg-[#FCFCFC] hover:bg-gray-50'
                            }`}
                    >
                        {atmosphere.label}
                    </button>
                ))}
            </div>

            <div className="flex justify-between items-start">
                <div className="ml-12 w-[400px]">
                     {/* Placeholder for the illustration */}
                    <img 
                        src={photo3}
                        alt="Meditation Illustration" 
                        className="w-full h-auto "
                    />
                </div>

                <div className="flex items-center gap-6 mt-10">
                    <span className={`${selectedAtmospheres.length >= 1 ? 'text-[#666]' : 'text-[#9B2602]'} font-medium`}>
                        Выберите минимум 1 вариант ответа
                    </span>
                    <button onClick={() => {
                      onboardingStorage.setAnswer(3, selectedAtmospheres);
                      navigate('/questionnaire-step-4');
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
    //             <Link to="/questionnaire-step-2" className="text-[#333] no-underline flex items-center gap-2 text-sm font-medium hover:opacity-70">
    //                 <i className="bi bi-arrow-left"></i> Назад
    //             </Link>
    //         </div>

    //         <h1 className="text-center text-[32px] font-bold text-[#2C2C2C] mb-12">
    //             Какую атмосферу общения ты предпочитаешь?
    //         </h1>

    //         <div className="flex flex-wrap justify-center gap-4 max-w-[1100px] mx-auto mb-20">
    //             {atmospheres.map(atmosphere => (
    //                 <button
    //                     key={atmosphere.id}
    //                     onClick={() => toggleAtmosphere(atmosphere.id)}
    //                     style={{ color: selectedAtmospheres.includes(atmosphere.id) ? '#9B2602' : '#333' }}
    //                     className={`px-6 py-4 rounded-lg text-lg font-medium transition-colors border border-[#E0E0E0] cursor-pointer
    //                         ${selectedAtmospheres.includes(atmosphere.id) 
    //                             ? 'bg-[#FF9E7D] border-[#FF9E7D]' 
    //                             : 'bg-[#FCFCFC] hover:bg-gray-50'
    //                         }`}
    //                 >
    //                     {atmosphere.label}
    //                 </button>
    //             ))}
    //         </div>

    //         <div className="flex justify-between items-start">
    //             <div className="w-[300px] ml-12">
    //                  {/* Placeholder for the illustration */}
    //                 <img 
    //                     src={photo3} 
    //                     alt="Heart Illustration" 
    //                     className="w-full h-auto"
    //                 />
    //             </div>
    //             <div className="flex items-center gap-6 mt-10">
    //                 <span className={`${selectedAtmospheres.length >= 2 && selectedAtmospheres.length <= 5 ? 'text-[#666]' : 'text-[#9B2602]'} font-medium`}>
    //                     Выберите от 2 до 5 вариантов ответа
    //                 </span>
    //                 <button onClick={() => {
    //                   onboardingStorage.setAnswer(3, selectedAtmospheres);
    //                   navigate('/questionnaire-step-4');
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

export default QuestionnaireStep3;
