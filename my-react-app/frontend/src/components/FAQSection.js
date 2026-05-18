import React, { useEffect, useRef, useState } from 'react';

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
  const measureRefs = useRef([]);
  const [pairMaxHeights, setPairMaxHeights] = useState({});

  const handleToggle = (idx) => {
    setOpenIndices((prev) =>
      prev.includes(idx) ? prev.filter((i) => i !== idx) : [...prev, idx],
    );
  };

  useEffect(() => {
    const updatePairHeights = () => {
      const h0 = measureRefs.current[0]?.offsetHeight || 0;
      const h1 = measureRefs.current[1]?.offsetHeight || 0;
      const h2 = measureRefs.current[2]?.offsetHeight || 0;
      const h3 = measureRefs.current[3]?.offsetHeight || 0;

      setPairMaxHeights({
        0: Math.max(h0, h1),
        1: Math.max(h2, h3),
      });
    };

    updatePairHeights();
    window.addEventListener('resize', updatePairHeights);
    return () => window.removeEventListener('resize', updatePairHeights);
  }, []);

  const renderFaqItem = (item, idx) => {
    const isOpen = openIndices.includes(idx);
    const pairIndex = Math.floor(idx / 2);
    const reservedHeight = pairMaxHeights[pairIndex] || undefined;

    return (
      <div key={idx} className="home-faq-item relative">
        <button
          className="home-faq-item-btn flex items-center w-full text-left transition font-tt-norms font-medium"
          style={{ color: 'var(--faq-title-text)' }}
          onClick={() => handleToggle(idx)}
        >
          <span className="home-faq-item-icon-slot mr-5 flex items-center justify-center w-12 h-12 text-[1rem]" style={{ color: 'var(--faq-icon-text)' }}>
            {isOpen ? (
              <span className="rounded-full w-12 h-12 flex items-center justify-center" style={{ backgroundColor: 'var(--faq-open-bg)' }}>
                <svg width="28" height="28" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg">
                  <path d="M6 10L12 16L18 10" stroke="var(--faq-icon-open-foreground)" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" />
                </svg>
              </span>
            ) : (
              <span className="rounded-full w-12 h-12 flex items-center justify-center" style={{ backgroundColor: 'var(--faq-closed-bg)' }}>
                <svg width="28" height="28" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg">
                  <path d="M10 6L16 12L10 18" stroke="var(--faq-icon-closed-foreground)" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" />
                </svg>
              </span>
            )}
          </span>
          <span className="home-faq-item-question">{item.question}</span>
        </button>

        <div
          ref={(el) => {
            measureRefs.current[idx] = el;
          }}
          className="home-faq-item-answer-measure absolute invisible pointer-events-none left-0 right-0 font-tt-norms font-light"
          aria-hidden="true"
        >
          {item.answer}
        </div>

        {isOpen && (
          <div
            className="home-faq-item-answer font-tt-norms font-light"
            style={{
              minHeight: reservedHeight ? `${reservedHeight / 16}rem` : undefined,
              color: 'var(--faq-answer-text)',
              backgroundColor: 'var(--faq-answer-bg)'
            }}
          >
            {item.answer}
          </div>
        )}
      </div>
    );
  };

  return (
    <div className="w-full home-faq-top-gap" style={{ backgroundColor: 'var(--faq-page-bg)' }}>
      <div className="layout-12 mx-auto pl-0 pr-0">
        <p className="section-title-main home-faq-title flex justify-center text-center md:justify-start md:text-left">
          У тебя остались какие-либо вопросы?
        </p>
        <p className="home-faq-subtitle flex items-center justify-center font-tt-norms md:justify-start font-normal" style={{ color: 'var(--faq-title-text)' }}>
          Прочитай популярные ответы ниже
        </p>

        <div className="home-faq-list-mobile md:hidden space-y-6">
          {faqData.map((item, idx) => renderFaqItem(item, idx))}
        </div>

        <div className="hidden md:flex md:items-start gap-6">
          <div className="flex-1 space-y-6">
            {faqData
              .filter((_, idx) => idx % 2 === 0)
              .map((item, colIdx) => renderFaqItem(item, colIdx * 2))}
          </div>
          <div className="flex-1 space-y-6">
            {faqData
              .filter((_, idx) => idx % 2 === 1)
              .map((item, colIdx) => renderFaqItem(item, colIdx * 2 + 1))}
          </div>
        </div>
      </div>
    </div>
  );
}

export default FAQSection;
