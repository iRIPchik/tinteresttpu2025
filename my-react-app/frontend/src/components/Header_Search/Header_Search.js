import React from 'react';
import Header from '../Header';

function Header_Search({ hasUnreadMessages }) {
  return (
    <Header
      variant="auth"
      activeHref="/search"
      accountHref="/profile"
      accountLabel="Личный кабинет"
      accountIcon="circle"
      hasUnreadMessages={hasUnreadMessages}
      className="app-header--search"
    />
  );
}

export default Header_Search;
