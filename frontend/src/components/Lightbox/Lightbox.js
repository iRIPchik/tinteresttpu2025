import React from 'react';
import './Lightbox.css';

/**
 * Shared full-screen image viewer used by profiles and chats.
 * Navigation stays in the owning page so the component only renders the
 * current view and forwards user actions.
 */
export default function Lightbox({
  isOpen,
  images = [],
  currentIndex = 0,
  onClose,
  onPrevious,
  onNext,
}) {
  if (!isOpen || images.length === 0) return null;

  const hasNavigation = images.length > 1;
  const image = images[currentIndex];

  return (
    <div className="lightbox-overlay" onClick={onClose}>
      <button
        type="button"
        className="lightbox-close"
        onClick={(event) => {
          event.stopPropagation();
          onClose();
        }}
        aria-label="Закрыть просмотр"
      >
        <i className="bi bi-x" aria-hidden="true" />
      </button>

      {hasNavigation && (
        <>
          <button
            type="button"
            className="lightbox-arrow arrow-left"
            onClick={(event) => {
              event.stopPropagation();
              onPrevious();
            }}
            aria-label="Предыдущее изображение"
          >
            <i className="bi bi-chevron-left" aria-hidden="true" />
          </button>
          <button
            type="button"
            className="lightbox-arrow arrow-right"
            onClick={(event) => {
              event.stopPropagation();
              onNext();
            }}
            aria-label="Следующее изображение"
          >
            <i className="bi bi-chevron-right" aria-hidden="true" />
          </button>
        </>
      )}

      <img
        src={image}
        alt="fullscreen preview"
        className="lightbox-image"
        onClick={(event) => event.stopPropagation()}
      />
    </div>
  );
}
