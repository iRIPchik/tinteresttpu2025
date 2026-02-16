import React, { useState } from 'react';

const faqData = [
  {
    question: 'Это официальный сервис T-Bank?',
    answer: 'Пока нет. T-Interest — независимый проект, созданный для общения сотрудников.',
  },
  {
    question: 'Кто видит мой профиль?',
    answer: 'Только пользователи платформы.',
  },
  {
    question: 'Можно ли просто наблюдать и не писать?',
    answer: 'Да. Ты сам выбираешь комфортный формат участия.',
  },
  {
    question: 'Это похоже на дейтинг?',
    answer: 'Нет. Это сервис исключительно про интересы, хобби и сообщества.',
  },
];

function FAQSection() {
  const [openIndices, setOpenIndices] = useState([]);

  const handleToggle = (idx) => {
    setOpenIndices((prev) => 
      prev.includes(idx) ? prev.filter((i) => i !== idx) : [...prev, idx]
    );
  };

  return (
    <div className="w-full bg-[#FFFAF5] pt-14  ">
      <div className=" w-[82%] mx-auto px-0">
       <p className="flex text-[24px] justify-center text-center font-bold text-[#2A2422] font-tt-norms md:justify-start md:text-left md:text-3xl lg:text-4xl">
  У тебя остались какие-либо вопросы?
</p>
        <p className="flex items-center text-[#2A2422] justify-center font-tt-norms mb-6 md:justify-start">Прочитай популярные ответы ниже</p>
        <div className="grid md:grid-cols-2 gap-6">
          {faqData.map((item, idx) => {
            const isOpen = openIndices.includes(idx);
            return (
              <div key={idx} className="">
                <button
                  className={"flex items-center w-full text-left  py-3 rounded-lg transition font-medium text-[18px] font-tt-norms text-[#2A2422] "}
                  onClick={() => handleToggle(idx)}
                >
                  <span className="  mr-3 flex items-center justify-center w-10 h-10 text-[#1A1A1A] text-[16px]">
                    {isOpen ? (
                      <span className="bg-[#FF6B35] rounded-full w-8 h-8 flex items-center justify-center">
                        <svg width="24" height="24" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg">
                          <path d="M6 10L12 16L18 10" stroke="#fff" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"/>
                        </svg>
                      </span>
                    ) : (
                      <span className="  bg-[#FFE9D7] rounded-full w-8 h-8 flex items-center justify-center">
                        <svg width="24" height="24" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg">
                          <path d="M10 6L16 12L10 18" stroke="#FF6B35" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"/>
                        </svg>
                      </span>
                    )}
                  </span>
                  {item.question}
                </button>
                {isOpen && (
                  <div className="  pl-12 py-2 text-[#1A1A1A] text-[15px] font-tt-norms font-light bg-[#FFF8F5]">{item.answer}</div>
                )}
              </div>
            );
          })}
        </div>
      </div>
    </div>
  );
}

export default FAQSection;
