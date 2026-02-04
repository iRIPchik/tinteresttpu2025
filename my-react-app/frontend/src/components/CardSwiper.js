import React, { useRef } from 'react';
import { motion, useScroll, useTransform } from 'framer-motion';

export default function CardSwiper({ cards }) {
  const targetRef = useRef(null);
  const { scrollYProgress } = useScroll({
    target: targetRef,
    offset: ["start start", "end end"]
  });

  const x = useTransform(scrollYProgress, [0, 1], ["9%", "-44%"]);

  if (!cards || cards.length === 0) return null;

  return (
    <section ref={targetRef} className="relative h-[500vh] bg-[#FFFAF5]">
      <div className="sticky top-0 flex h-screen flex-col justify-center overflow-hidden">
        <div className="w-[82%] mx-auto mb-4">
            <h3 className="text-3xl md:text-4xl font-bold text-[#2A2422] font-tt-norms">
              Когда будет полезно
              </h3>
        </div>
        <motion.div style={{ x }} className="flex gap-8  ">
          {cards.map((card) => (
            <div
              key={card.id}
              className="flex-shrink-0 h-[100%] w-[25%] flex flex-col bg-[#FFFAF5] border-2 border-[#FF6B35] rounded-2xl p-6 shadow-sm hover:shadow-md transition-shadow"
            >
              <div className="flex-grow flex items-center justify-center  h-[30%]">
                <img
                  src={card.img}
                  alt={card.text}
                  className="max-h-[100%] w-full object-contain pointer-events-none"
                />
              </div>
              <p className="tracking-tight text-[#1A1A1A] w-[83%] text-lg font-medium  font-tt-norms">
                {card.text}
              </p>
            </div>
          ))}
        </motion.div>
      </div>
    </section>
  );
}
