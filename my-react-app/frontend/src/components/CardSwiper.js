import React, { useRef } from 'react';
import { motion, useScroll, useTransform } from 'framer-motion';

export default function CardSwiper({ cards }) {
  const targetRef = useRef(null);
  const { scrollYProgress } = useScroll({
    target: targetRef,
    offset: ["start start", "end end"]
  });

  const x = useTransform(scrollYProgress, [0, 1], ["85vw", "-100%"]);

  if (!cards || cards.length === 0) return null;

  return (
    <section ref={targetRef} className="relative h-[500vh] bg-[#FFF8F5]">
      <div className="sticky top-0 flex h-screen flex-col justify-center overflow-hidden">
        <div className="w-full max-w-7xl mx-auto px-4 mb-12">
            <h2 className="text-3xl md:text-4xl font-bold text-[#1A1A1A] font-tt-norms">Когда будет полезно</h2>
        </div>
        <motion.div style={{ x }} className="flex gap-8 pl-4 md:pl-[max(2rem,calc((100vw-80rem)/2))]">
          {cards.map((card) => (
            <div
              key={card.id}
              className="flex-shrink-0 h-[420px] w-[320px] flex flex-col bg-white border-2 border-[#FF6B35] rounded-2xl p-6 shadow-sm hover:shadow-md transition-shadow"
            >
              <div className="flex-grow flex items-center justify-center mb-6">
                <img
                  src={card.img}
                  alt={card.text}
                  className="max-h-[220px] w-full object-contain"
                />
              </div>
              <p className="text-[#1A1A1A] text-lg font-medium leading-snug font-tt-norms">
                {card.text}
              </p>
            </div>
          ))}
        </motion.div>
      </div>
    </section>
  );
}
