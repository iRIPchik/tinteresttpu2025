import React, { useState } from 'react';
import { Link } from 'react-router-dom';

function Header_Chats({ hasUnreadMessages }) {
  const [isMenuOpen, setIsMenuOpen] = useState(false);
  const isAuthenticated = Boolean(localStorage.getItem('token'));

  return (
    <header className="App-Header_Sympathies relative z-50">
      <div className="w-full flex justify-center bg-[#FFFAF5]">
        <div className='flex justify-between items-center w-full px-4 md:px-0 md:w-[82%] h-[80px] gap-3 md:gap-14 bg-[#FFFAF5]'>

          {/* Nav Container */}
          <div className='flex items-center justify-start md:justify-between px-4 md:px-16 h-[38px] md:h-[50px] bg-[#FFE9D7] rounded-md w-full'>
            
            {/* Menu Trigger (Mobile Only) */}
            <div className="flex items-center md:hidden">
                <button onClick={() => setIsMenuOpen(!isMenuOpen)} className="text-[#2A2422] focus:outline-none flex items-center justify-center p-2">
                    <svg width="13" height="10" viewBox="0 0 13 10" fill="none" xmlns="http://www.w3.org/2000/svg">
                        <path d="M12.4583 10C12.602 10 12.7398 9.94732 12.8413 9.85355C12.9429 9.75979 13 9.63261 13 9.5C13 9.36739 12.9429 9.24021 12.8413 9.14645C12.7398 9.05268 12.602 9 12.4583 9L0.541665 9C0.398007 9 0.260231 9.05268 0.158649 9.14645C0.0570673 9.24021 3.57628e-07 9.36739 3.57628e-07 9.5C3.57628e-07 9.63261 0.0570673 9.75979 0.158649 9.85355C0.260231 9.94732 0.398007 10 0.541665 10L12.4583 10ZM7.04167 7C7.18533 7 7.3231 6.94732 7.42468 6.85355C7.52626 6.75978 7.58333 6.63261 7.58333 6.5C7.58333 6.36739 7.52626 6.24022 7.42468 6.14645C7.3231 6.05268 7.18533 6 7.04167 6L0.541665 6C0.398007 6 0.260231 6.05268 0.158649 6.14645C0.0570673 6.24022 3.57628e-07 6.36739 3.57628e-07 6.5C3.57628e-07 6.63261 0.0570673 6.75978 0.158649 6.85355C0.260231 6.94732 0.398007 7 0.541665 7L7.04167 7ZM7.04167 4C7.18533 4 7.3231 3.94732 7.42468 3.85355C7.52626 3.75979 7.58333 3.63261 7.58333 3.5C7.58333 3.36739 7.52626 3.24021 7.42468 3.14645C7.3231 3.05268 7.18533 3 7.04167 3L0.541665 3C0.398007 3 0.260231 3.05268 0.158649 3.14645C0.0570673 3.24021 3.57628e-07 3.36739 3.57628e-07 3.5C3.57628e-07 3.63261 0.0570673 3.75979 0.158649 3.85355C0.260231 3.94732 0.398007 4 0.541665 4L7.04167 4ZM12.4583 1C12.602 1 12.7398 0.947322 12.8413 0.853554C12.9429 0.759786 13 0.632607 13 0.5C13 0.367391 12.9429 0.240215 12.8413 0.146447C12.7398 0.0526788 12.602 -2.38418e-07 12.4583 -2.38418e-07L0.541665 -2.38418e-07C0.398007 -2.38418e-07 0.260231 0.0526788 0.158649 0.146447C0.0570673 0.240215 3.57628e-07 0.367391 3.57628e-07 0.5C3.57628e-07 0.632607 0.0570673 0.759786 0.158649 0.853554C0.260231 0.947322 0.398007 1 0.541665 1L12.4583 1Z" fill="#2A2422"/>
                    </svg>
                </button>
            </div>

            {/* Logo */}
            <Link to="/" className='flex items-center'>
              <p className='text-[#FF6B35] text-[18px] font-tt-norms font-bold'>
                Т
              </p>
              <p className='text-[#2A2422] text-[18px] font-tt-norms font-bold'>
                -Interest
              </p>
            </Link>

            {/* Desktop Navigation Links */}
            <nav className='hidden md:flex items-center gap-[50px]'>
              <Link className='text-[#2A2422] text-[14px] font-tt-norms font-medium' to="/">Главная</Link>
              <div className="relative flex items-center">
                <Link className='text-[#FF6B35] text-[14px] font-tt-norms font-bold' to="/chats">Чаты</Link>
                {hasUnreadMessages && (
                <span className="absolute -top-1 -right-2 w-2 h-2 bg-[#FF6B35] rounded-full"></span>
                )}
              </div>
              <Link className='text-[#2A2422] text-[14px] font-tt-norms font-medium' to="/feed">Лента</Link>
              <Link className='text-[#2A2422] text-[14px] font-tt-norms font-medium' to="/sympathies">Симпатии</Link>
              <Link className='text-[#2A2422] text-[14px] font-tt-norms font-medium' to="/search">Поиск</Link>
            </nav>
          </div>

          {/* Profile Button */}
          <div className='flex justify-center items-center w-[24%] h-[38px] md:w-[24%] md:h-[50px] bg-[#FFE9D7] rounded-md mx-2'>
            <Link to={isAuthenticated ? "/profile" : "/log_in"} className='flex items-center justify-center space-x-1 mx-2 w-full text-[#2A2422]'>
            <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="currentColor" className="text-[#2A2422] mr-1 bi bi-person-circle hidden md:block" viewBox="0 0 16 16">
  <path d="M11 6a3 3 0 1 1-6 0 3 3 0 0 1 6 0"/>
  <path fillRule="evenodd" d="M0 8a8 8 0 1 1 16 0A8 8 0 0 1 0 8m8-7a7 7 0 0 0-5.468 11.37C3.242 11.226 4.805 10 8 10s4.757 1.225 5.468 2.37A7 7 0 0 0 8 1"/>
</svg>
             <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="currentColor" className="text-[#2A2422] bi bi-person-circle md:hidden" viewBox="0 0 16 16">
  <path d="M11 6a3 3 0 1 1-6 0 3 3 0 0 1 6 0"/>
  <path fillRule="evenodd" d="M0 8a8 8 0 1 1 16 0A8 8 0 0 1 0 8m8-7a7 7 0 0 0-5.468 11.37C3.242 11.226 4.805 10 8 10s4.757 1.225 5.468 2.37A7 7 0 0 0 8 1"/>
</svg>
              <span className='text-[#2A2422] text-[14px] font-tt-norms font-medium hidden md:block'>{isAuthenticated ? 'Личный кабинет' : 'Вход'}</span>
            </Link>
          </div>

        </div>
      </div>

      {/* Menu Dropdown */}
      {isMenuOpen && (
        <div className="absolute top-[80px] left-0 w-full bg-[#FFFAF5] shadow-md py-4 px-6 flex flex-col gap-4 z-50">
            <div className="relative flex items-center md:hidden w-fit">
                <Link className='text-[#FF6B35] text-lg font-tt-norms font-bold py-2' to="/chats">Чаты</Link>
                 {hasUnreadMessages && (
                  <span className="absolute top-2 -right-3 w-2 h-2 bg-[#FF6B35] rounded-full"></span>
                )}
            </div>
            <Link className='text-[#2A2422] text-lg font-tt-norms font-medium py-2' to="/feed">Лента</Link>
            <Link className='text-[#2A2422] text-lg font-tt-norms font-medium py-2' to="/sympathies">Симпатии</Link>
            <Link className='text-[#2A2422] text-lg font-tt-norms font-medium py-2' to="/search">Поиск</Link>
        </div>
      )}
    </header>
  );
}

export default Header_Chats;