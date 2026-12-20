import { act, renderHook } from '@testing-library/react';
import useLightbox from './useLightbox';

test('opens, wraps in both directions and clears state on close', () => {
  const { result } = renderHook(() => useLightbox());

  act(() => result.current.openLightbox(['one.jpg', 'two.jpg']));
  expect(result.current.lightbox).toEqual({
    isOpen: true,
    images: ['one.jpg', 'two.jpg'],
    currentIndex: 0,
  });
  act(() => result.current.prevLightboxImage());
  expect(result.current.lightbox.currentIndex).toBe(1);
  act(() => result.current.nextLightboxImage());
  expect(result.current.lightbox.currentIndex).toBe(0);
  act(() => result.current.closeLightbox());
  expect(result.current.lightbox).toEqual({ isOpen: false, images: [], currentIndex: 0 });
});

test('does not open an empty list and clamps an out-of-range index', () => {
  const { result } = renderHook(() => useLightbox());
  act(() => result.current.openLightbox([], 2));
  expect(result.current.lightbox.isOpen).toBe(false);
  act(() => result.current.nextLightboxImage());
  expect(result.current.lightbox.currentIndex).toBe(0);
  act(() => result.current.openLightbox(['one.jpg', 'two.jpg'], 10));
  expect(result.current.lightbox.currentIndex).toBe(1);
});
