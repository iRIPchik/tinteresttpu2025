import React, { useState } from 'react';

function Header() {
  const [isMenuOpen, setIsMenuOpen] = useState(false);

  return (
    <header className="App-Header relative z-50">
      <div className="w-full flex justify-center bg-[#FFFAF5]">
        <div className='flex justify-between items-center w-full px-4 md:px-0 md:w-[82%] h-[80px] md:gap-14 bg-[#FFFAF5]'>

          {/* Nav Container */}
          <div className='flex justify-between items-center md:px-16 h-[50px] md:bg-[#FFE9D7] md:rounded-[0.5vw] w-full gap-4'>
            
            {/* Mobile: Burger Icon */}
            <div className="md:hidden flex items-center">
                <button onClick={() => setIsMenuOpen(!isMenuOpen)} className="text-[#2A2422] focus:outline-none">
                    <svg xmlns="http://www.w3.org/2000/svg" width="28" height="28" fill="currentColor" className="bi bi-list" viewBox="0 0 16 16">
                        <path fillRule="evenodd" d="M2.5 12a.5.5 0 0 1 .5-.5h10a.5.5 0 0 1 0 1H3a.5.5 0 0 1-.5-.5m0-4a.5.5 0 0 1 .5-.5h10a.5.5 0 0 1 0 1H3a.5.5 0 0 1-.5-.5m0-4a.5.5 0 0 1 .5-.5h10a.5.5 0 0 1 0 1H3a.5.5 0 0 1-.5-.5"/>
                    </svg>
                </button>
            </div>

            {/* Logo */}
            <a href="/" className='flex items-center mx-auto md:mx-0'>
              <p className='text-[#FF6B35] text-[18px] font-tt-norms font-bold'>
                Т
              </p>
              <p className='text-[#2A2422] text-[18px] font-tt-norms font-bold'>
                -Interest
              </p>
            </a>
            
            {/* Desktop Navigation */}
            <div className='hidden md:flex flex-row items-center'>
              <nav className='flex items-center gap-[50px]'>
                <a className='text-[#FF6B35] text-[14px] font-tt-norms font-bold' href="/"  >Главная</a>
                <a className='text-[#2A2422] text-[14px] font-tt-norms font-medium' href="/chats">Чаты</a>
                <a className='text-[#2A2422] text-[14px] font-tt-norms font-medium'href="/feed">Лента</a>
                <a className='text-[#2A2422] text-[14px] font-tt-norms font-medium' href="/sympathies">Симпатии</a>
                <a className='text-[#2A2422] text-[14px] font-tt-norms font-medium' href="/search">Поиск</a>
              </nav>
            </div>
            
             {/* Mobile Spacer to balance layout if needed, or keeping it empty */}
             <div className="md:hidden w-[28px]"></div> 
          </div>

          {/* Login Button */}
          <div className='flex justify-center items-center md:w-[24%] h-[50px] md:bg-[#FFE9D7] md:rounded-[0.5vw]'>
            <div className='flex items-center justify-center space-x-1 w-full text-[#2A2422]'>
              <svg xmlns="http://www.w3.org/2000/svg" width="20" height="20" fill="currentColor" className="bi bi-person hidden md:block" viewBox="0 0 16 16">
                <path d="M8 8a3 3 0 1 0 0-6 3 3 0 0 0 0 6m2-3a2 2 0 1 1-4 0 2 2 0 0 1 4 0m4 8c0 1-1 1-1 1H3s-1 0-1-1 1-4 6-4 6 3 6 4m-1-.004c-.001-.246-.154-.986-.832-1.664C11.516 10.68 10.289 10 8 10s-3.516.68-4.168 1.332c-.678.678-.83 1.418-.832 1.664z"/>
              </svg>
              {/* Mobile Login Icon */}
               <svg xmlns="http://www.w3.org/2000/svg" width="24" height="24" fill="currentColor" className="bi bi-person md:hidden mr-2" viewBox="0 0 16 16">
                <path d="M8 8a3 3 0 1 0 0-6 3 3 0 0 0 0 6m2-3a2 2 0 1 1-4 0 2 2 0 0 1 4 0m4 8c0 1-1 1-1 1H3s-1 0-1-1 1-4 6-4 6 3 6 4m-1-.004c-.001-.246-.154-.986-.832-1.664C11.516 10.68 10.289 10 8 10s-3.516.68-4.168 1.332c-.678.678-.83 1.418-.832 1.664z"/>
              </svg>
              <a className='text-[#2A2422] text-[14px] font-tt-norms font-medium' href="/Log_in">Вход</a>
            </div>
          </div>

        </div>
      </div>

      {/* Mobile Menu Dropdown */}
      {isMenuOpen && (
        <div className="absolute top-[80px] left-0 w-full bg-[#FFFAF5] shadow-md py-4 px-6 md:hidden flex flex-col gap-4 z-50">
            <h3 className="text-[#888] text-sm uppercase font-bold tracking-wider mb-2">Фильтр</h3>
            <a className='text-[#2A2422] text-lg font-tt-norms font-medium py-2' href="/chats">Чаты</a>
            <a className='text-[#2A2422] text-lg font-tt-norms font-medium py-2' href="/feed">Лента</a>
            <a className='text-[#2A2422] text-lg font-tt-norms font-medium py-2' href="/sympathies">Симпатии</a>
            <a className='text-[#2A2422] text-lg font-tt-norms font-medium py-2' href="/search">Поиск</a>
        </div>
      )}
    </header>
  );
}

export default Header;