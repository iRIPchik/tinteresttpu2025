import React from 'react';

const HEART_PATH = "M10.7627 2.39844C8.05366 -0.274822 3.20222 0.704711 1.47559 3.94141C0.645736 5.49712 0.503029 7.67294 1.9209 10.3584C3.3114 12.9919 6.20149 16.0907 11.3613 19.4346C16.5208 16.0912 19.4113 12.9928 20.8018 10.3594C22.2196 7.67408 22.0759 5.49819 21.2461 3.94238C19.5195 0.705388 14.669 -0.274697 11.96 2.39844L11.3613 2.98828L10.7627 2.39844Z";

function ProfileCardLike({ filled = false }) {
  const fillClassName = `search-page__like-fill${filled ? ' is-filled' : ''}`;

  return (
    <svg className="search-page__like-icon" width="23" height="21" viewBox="0 0 23 21" fill="none" xmlns="http://www.w3.org/2000/svg">
      <path
        className={fillClassName}
        d={HEART_PATH}
      />
      <path
        className="profile-card-like__stroke"
        d={HEART_PATH}
        strokeWidth="1.70426"
        fill="none"
      />
    </svg>
  );
}

export default ProfileCardLike;
