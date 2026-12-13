import React from 'react';
import { render } from '@testing-library/react';
import ProfileCardStats from './ProfileCardStats';

test('keeps counts and assigns an independent mask to each icon', () => {
  const { container } = render(<><ProfileCardStats friendsCount={3} photosCount={4} /><ProfileCardStats /></>);
  expect(Array.from(container.querySelectorAll('.search-page__stat-count'), (element) => element.textContent)).toEqual(['3', '4', '0', '1']);
  const masks = Array.from(container.querySelectorAll('mask'), (element) => element.id);
  expect(new Set(masks).size).toBe(4);
  container.querySelectorAll('g[mask]').forEach((group) => {
    expect(masks).toContain(group.getAttribute('mask').slice(5, -1));
  });
  expect(container.querySelectorAll('.profile-card-stat__shape')).toHaveLength(4);
});
