import React from 'react';
import { fireEvent, render, screen } from '@testing-library/react';
import Lightbox from './Lightbox';

test('closes on the backdrop but keeps navigation and image clicks inside the viewer', () => {
  const onClose = jest.fn();
  const onPrevious = jest.fn();
  const onNext = jest.fn();
  const { container } = render(
    <Lightbox
      isOpen
      images={['first.jpg', 'second.jpg']}
      currentIndex={1}
      onClose={onClose}
      onPrevious={onPrevious}
      onNext={onNext}
    />
  );

  const image = screen.getByAltText('fullscreen preview');
  expect(image.getAttribute('src')).toBe('second.jpg');
  fireEvent.click(image);
  fireEvent.click(screen.getByRole('button', { name: 'Предыдущее изображение' }));
  fireEvent.click(screen.getByRole('button', { name: 'Следующее изображение' }));
  expect(onPrevious).toHaveBeenCalledTimes(1);
  expect(onNext).toHaveBeenCalledTimes(1);
  expect(onClose).not.toHaveBeenCalled();

  fireEvent.click(container.querySelector('.lightbox-overlay'));
  expect(onClose).toHaveBeenCalledTimes(1);
  fireEvent.click(screen.getByRole('button', { name: 'Закрыть просмотр' }));
  expect(onClose).toHaveBeenCalledTimes(2);
});

test('shows no navigation for a single image and nothing when closed', () => {
  const { rerender } = render(<Lightbox isOpen images={['first.jpg']} />);
  expect(screen.queryByRole('button', { name: 'Следующее изображение' })).toBeNull();
  rerender(<Lightbox isOpen={false} images={['first.jpg']} />);
  expect(screen.queryByAltText('fullscreen preview')).toBeNull();
});
