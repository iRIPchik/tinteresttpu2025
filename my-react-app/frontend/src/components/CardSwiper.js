import React, { useState } from 'react';
import { motion, AnimatePresence } from 'framer-motion';
// Карточки теперь приходят через props

const swipeVariants = {
  enter: (direction) => ({
    x: direction > 0 ? 300 : -300,
    opacity: 0,
  }),
  center: {
    x: 0,
    opacity: 1,
  },
  exit: (direction) => ({
    x: direction < 0 ? 300 : -300,
    opacity: 0,
  }),
};

export default function CardSwiper({ cards }) {
  const [[page, direction], setPage] = useState([0, 0]);

  const paginate = (newDirection) => {
    setPage(([prevPage]) => {
      const nextPage = prevPage + newDirection;
      if (nextPage < 0 || nextPage >= cards.length) return [prevPage, 0];
      return [nextPage, newDirection];
    });
  };

  if (!cards || cards.length === 0) return null;

  return (
    <div style={{ position: 'relative', width: 320, height: 340, margin: '0 auto' }}>
      <AnimatePresence initial={false} custom={direction}>
        <motion.div
          key={cards[page].id}
          custom={direction}
          variants={swipeVariants}
          initial="enter"
          animate="center"
          exit="exit"
          transition={{ duration: 0.5 }}
          style={{ position: 'absolute', width: '100%', height: '100%', background: '#fff', borderRadius: 16, boxShadow: '0 4px 16px rgba(0,0,0,0.1)', display: 'flex', flexDirection: 'column', alignItems: 'center', justifyContent: 'center', fontSize: 24, padding: 24 }}
        >
          <img src={cards[page].img} alt={cards[page].text} style={{ height: 220, width: 220, objectFit: 'contain', marginBottom: 16 }} />
          <span style={{ textAlign: 'center', fontSize: 18, color: '#2A2422', fontFamily: 'TT Norms, sans-serif', fontWeight: 500 }}>{cards[page].text}</span>
        </motion.div>
      </AnimatePresence>
      <div style={{ position: 'absolute', bottom: 16, left: 0, right: 0, display: 'flex', justifyContent: 'space-between', padding: '0 24px' }}>
        <button onClick={() => paginate(-1)} disabled={page === 0} style={{ fontSize: 18 }}>
          ←
        </button>
        <button onClick={() => paginate(1)} disabled={page === cards.length - 1} style={{ fontSize: 18 }}>
          →
        </button>
      </div>
    </div>
  );
}
