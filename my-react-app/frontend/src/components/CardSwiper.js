import React, { useRef, useState, useEffect } from 'react';
import { motion, useScroll, useTransform } from 'framer-motion';

export default function CardSwiper({ cards }) {
  const targetRef = useRef(null);
  const [transformRange, setTransformRange] = useState(["20%", "-30%"]);
  const [isMobile, setIsMobile] = useState(() => {
    if (typeof window !== 'undefined') {
        return window.innerWidth < 640;
    }
    return false;
  });

  const { scrollYProgress } = useScroll({
    target: targetRef,
    offset: ["start start", "end end"]
  });

  useEffect(() => {
    const updateLayout = () => {
      const width = window.innerWidth;
      const mobile = width < 640;
      setIsMobile(mobile);

      // Animation logic (only needed for desktop)
      if (!mobile) {
        const gap = 32; 
        let cardWidth;

        if (width < 768) {
          cardWidth = width * 0.75; 
        } else if (width < 1024) {
          cardWidth = width * 0.42; 
        } else {
          cardWidth = width * 0.30; 
        }

        const count = cards ? cards.length : 0;
        if (count > 0) {
          const totalWidth = (count * cardWidth) + ((count - 1) * gap);
          const startX = width * 0.09;
          const endX = (width * 0.91) - totalWidth;
          
          setTransformRange([`${startX}px`, `${endX}px`]);
        }
      }
    };

    updateLayout();
    window.addEventListener('resize', updateLayout);
    return () => window.removeEventListener('resize', updateLayout);
  }, [cards]);

  const x = useTransform(scrollYProgress, [0, 1], transformRange);

  if (!cards || cards.length === 0) return null;

  // Mobile Layout
  if (isMobile) {
    return (
      <section ref={targetRef} className="bg-[#FFFAF5] py-10 relative">
        <div className="w-[82%] mx-auto mb-8">
          <h3 className="flex items-center justify-center text-[24px]  font-bold text-[#2A2422] font-tt-norms">
            Когда будет полезно
          </h3>
        </div>
        <div className="flex flex-col gap-6 w-[82%] mx-auto">
          {cards.map((card) => (
            <div
              key={card.id}
              className="flex flex-col items-center bg-[#FFFAF5] border-2 border-[#FF6B35] rounded-2xl p-6 shadow-sm"
            >
              <div className="flex items-center justify-center mb-4 w-full h-full">
                <img
                  src={card.img}
                  alt={card.text}
                  className="max-h-full max-w-full object-contain pointer-events-none"
                />
              </div>
              <p className="tracking-tight text-[#1A1A1A] text-lg font-medium font-tt-norms text-center leading-tight">
                {card.text}
              </p>
            </div>
          ))}
        </div>
      </section>
    );
  }

  // Desktop / Tablet Layout
  return (
    <section ref={targetRef} className="relative h-[500vh] bg-[#FFFAF5]">
      <div className="sticky top-0 flex h-screen flex-col justify-center overflow-hidden">
        <div className="w-[82%] mx-auto mb-4">
            <p className="text-[14px] md:text-4xl font-bold text-[#2A2422] font-tt-norms">
              Когда будет полезно
              </p>
        </div>
        <motion.div style={{ x }} className="flex gap-9  ">
          {cards.map((card) => (
            <div
              key={card.id}
              className="flex-shrink-0 w-[30%] flex flex-col bg-[#FFFAF5] border-2 border-[#FF6B35] rounded-2xl p-6 shadow-sm hover:shadow-md transition-shadow"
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
