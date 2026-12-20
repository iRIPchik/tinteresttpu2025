import { useCallback, useState } from 'react';

const CLOSED_LIGHTBOX = {
  isOpen: false,
  images: [],
  currentIndex: 0,
};

export default function useLightbox() {
  const [lightbox, setLightbox] = useState(CLOSED_LIGHTBOX);

  const openLightbox = useCallback((images, index = 0) => {
    const nextImages = Array.isArray(images) ? images : [];
    if (nextImages.length === 0) {
      setLightbox(CLOSED_LIGHTBOX);
      return;
    }

    const nextIndex = Number.isInteger(index)
      ? Math.min(Math.max(index, 0), nextImages.length - 1)
      : 0;
    setLightbox({
      isOpen: true,
      images: nextImages,
      currentIndex: nextIndex,
    });
  }, []);

  const closeLightbox = useCallback(() => {
    setLightbox(CLOSED_LIGHTBOX);
  }, []);

  const nextLightboxImage = useCallback(() => {
    setLightbox((previous) => {
      if (previous.images.length === 0) return previous;
      return {
        ...previous,
        currentIndex: (previous.currentIndex + 1) % previous.images.length,
      };
    });
  }, []);

  const prevLightboxImage = useCallback(() => {
    setLightbox((previous) => {
      if (previous.images.length === 0) return previous;
      return {
        ...previous,
        currentIndex: (previous.currentIndex - 1 + previous.images.length) % previous.images.length,
      };
    });
  }, []);

  return {
    lightbox,
    openLightbox,
    closeLightbox,
    nextLightboxImage,
    prevLightboxImage,
  };
}
