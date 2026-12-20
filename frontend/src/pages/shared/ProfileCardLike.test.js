import React from 'react';
import { render } from '@testing-library/react';
import ProfileCardLike from './ProfileCardLike';

test.each([false, true])('renders a heart with filled=%s', (filled) => {
  const { container } = render(<ProfileCardLike filled={filled} />);
  const [fill, stroke] = container.querySelectorAll('path');

  expect(fill.getAttribute('d')).toBe(stroke.getAttribute('d'));
  expect(fill.classList.contains('is-filled')).toBe(filled);
  expect(fill.classList.contains('search-page__like-fill')).toBe(true);
  expect(stroke.classList.contains('profile-card-like__stroke')).toBe(true);
});
