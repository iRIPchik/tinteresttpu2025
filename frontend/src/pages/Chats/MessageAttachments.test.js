import React from 'react';
import { fireEvent, render, screen } from '@testing-library/react';
import MessageAttachments from './MessageAttachments';

const urls = Array.from({ length: 6 }, (_, index) => `/image-${index}.jpg`);
const renderAttachments = (overrides = {}) => {
  const props = {
    attachmentUrls: [], text: '', isOutgoing: false, isRead: false,
    timeLabel: '12:34', onImageLoad: jest.fn(), onOpen: jest.fn(), ...overrides,
  };
  return { ...render(<MessageAttachments {...props} />), props };
};

test('renders nothing without attachments', () => {
  const { container } = renderAttachments();
  expect(container.firstChild).toBeNull();
});

test.each([1, 2, 3, 4, 6])('renders and opens the correct image for %i attachments', (count) => {
  const attachmentUrls = urls.slice(0, count);
  const { container, props } = renderAttachments({ attachmentUrls, isOutgoing: true, isRead: true });
  const images = screen.getAllByRole('img');
  expect(images).toHaveLength(Math.min(count, 4));
  expect(container.querySelector('.chats-attachment-group').classList.contains('is-outgoing')).toBe(true);
  expect(container.querySelector('.message-media-check-icon').classList.contains('is-read')).toBe(true);
  expect(container.querySelector('.message-media-time').textContent).toBe('12:34');
  if (count === 1) {
    expect(images[0].classList.contains('message-media-single')).toBe(true);
  } else {
    expect(container.querySelector(`.collage-grid-${Math.min(count, 4)}`)).not.toBeNull();
    expect(Boolean(container.querySelector('.tile-main'))).toBe(count === 3);
  }
  const clickedIndex = images.length - 1;
  fireEvent.click(images[clickedIndex]);
  expect(props.onOpen).toHaveBeenCalledWith(attachmentUrls, clickedIndex);
  fireEvent.load(images[0]);
  expect(props.onImageLoad).toHaveBeenCalledTimes(1);
  expect(container.querySelector('.message-media-blur-overlay')?.textContent || null)
    .toBe(count > 4 ? `+${count - 3}` : null);
});

test.each([false, true])('renders a caption and its outgoing read status: %s', (isRead) => {
  const { container } = renderAttachments({ attachmentUrls: urls.slice(0, 2), text: 'Подпись', isOutgoing: true, isRead });
  expect(screen.getByText('Подпись')).toBeTruthy();
  expect(container.querySelector('.message-media-shutter')).toBeNull();
  expect(container.querySelector('.chats-bubble-status').classList.contains(isRead ? 'is-read' : 'is-unread')).toBe(true);
  expect(container.querySelector('.chats-bubble-time').textContent).toBe('12:34');
});

test('incoming attachments have no outgoing status', () => {
  const { container } = renderAttachments({ attachmentUrls: urls.slice(0, 1), text: 'Подпись' });
  expect(container.querySelector('.chats-attachment-group').classList.contains('is-incoming')).toBe(true);
  expect(container.querySelector('.chats-bubble-status')).toBeNull();
});
