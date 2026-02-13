import React, { useState } from 'react';

function Header_Search() {
  const [isMenuOpen, setIsMenuOpen] = useState(false);

  return (
    <header className="App-Header relative z-50">
    <div className="w-full flex justify-center bg-[#FFFAF5] ">
      <div className='flex justify-between items-center w-full px-4 md:px-0 md:w-[82%] h-[80px] md:gap-14 bg-[#FFFAF5] '>

      <div className='flex justify-between items-center md:px-16 h-[50px] md:bg-[#FFE9D7] md:rounded-[0.5vw] w-full gap-4'>
        
         {/* Mobile: Burger Icon */}
         <div className="md:hidden flex items-center">
            <button onClick={() => setIsMenuOpen(!isMenuOpen)} className="text-[#2A2422] focus:outline-none bg-transparent border-none">
                <svg xmlns="http://www.w3.org/2000/svg" width="28" height="28" fill="currentColor" className="bi bi-list" viewBox="0 0 16 16">
                    <path fillRule="evenodd" d="M2.5 12a.5.5 0 0 1 .5-.5h10a.5.5 0 0 1 0 1H3a.5.5 0 0 1-.5-.5m0-4a.5.5 0 0 1 .5-.5h10a.5.5 0 0 1 0 1H3a.5.5 0 0 1-.5-.5m0-4a.5.5 0 0 1 .5-.5h10a.5.5 0 0 1 0 1H3a.5.5 0 0 1-.5-.5"/>
                </svg>
            </button>
        </div>

        <a href="/" className='flex items-center mx-auto md:mx-0 no-underline'>
            <p className='text-[#FF6B35] text-[18px] font-tt-norms font-bold m-0'>
              Т
            </p>
            <p className='text-[#2A2422] text-[18px] font-tt-norms font-bold m-0'>
              -Interest
            </p>
          </a>
        
        <div className='hidden md:flex flex-row items-center'>
            <nav className='flex items-center gap-[50px] '>
              <a className='text-[#2A2422] text-[14px] font-tt-norms font-medium no-underline' href="/"  >Главная</a>
              <a className='text-[#2A2422] text-[14px] font-tt-norms font-medium no-underline' href="/chats">Чаты</a>
              <a className='text-[#2A2422] text-[14px] font-tt-norms font-medium no-underline'href="/feed">Лента</a>
              <a className='text-[#2A2422] text-[14px] font-tt-norms font-medium no-underline' href="/sympathies">Симпатии</a>
              <a className='text-[#FF6B35] text-[14px] font-tt-norms font-bold no-underline' href="/search">Поиск</a>
            </nav>
          </div>
           {/* Spacer for mobile to center logo if relying on space-between */}
           <div className="md:hidden w-[28px] hidden"></div> 
          </div>

          <div className='flex justify-center items-center md:w-[24%] h-[50px] md:bg-[#FFE9D7] md:rounded-[0.5vw]'>
            <div className='flex items-center justify-center space-x-1 w-full text-[#2A2422]'>
             {/* Desktop Icon */}
              <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="currentColor" className="text-[#2A2422] mr-1 bi bi-person-circle hidden md:block" viewBox="0 0 16 16">
                 <path d="M11 6a3 3 0 1 1-6 0 3 3 0 0 1 6 0"/>
                 <path fillRule="evenodd" d="M0 8a8 8 0 1 1 16 0A8 8 0 0 1 0 8m8-7a7 7 0 0 0-5.468 11.37C3.242 11.226 4.805 10 8 10s4.757 1.225 5.468 2.37A7 7 0 0 0 8 1"/>
               </svg>
                 {/* Mobile Icon */}
               <div className="md:hidden bg-[#FFE9D7] p-2 rounded-lg flex items-center justify-center">
                  <svg xmlns="http://www.w3.org/2000/svg" width="20" height="20" fill="currentColor" className="bi bi-person-circle" viewBox="0 0 16 16">
                     <path d="M11 6a3 3 0 1 1-6 0 3 3 0 0 1 6 0"/>
                     <path fillRule="evenodd" d="M0 8a8 8 0 1 1 16 0A8 8 0 0 1 0 8m8-7a7 7 0 0 0-5.468 11.37C3.242 11.226 4.805 10 8 10s4.757 1.225 5.468 2.37A7 7 0 0 0 8 1"/>
                  </svg>
               </div>
              <a className='text-[#2A2422] text-[14px] font-tt-norms font-medium hidden md:block no-underline' href="/profile">Личный кабинет</a>
          </div>
          </div>

          </div>
           </div>
            {/* Mobile Menu Dropdown */}
            {isMenuOpen && (
                <div className="absolute top-[80px] left-0 w-full bg-[#FFFAF5] shadow-md py-4 px-6 md:hidden flex flex-col gap-4 z-50">
                    <a className='text-[#2A2422] text-lg font-tt-norms font-medium py-2 no-underline' href="/">Главная</a>
                    <a className='text-[#2A2422] text-lg font-tt-norms font-medium py-2 no-underline' href="/chats">Чаты</a>
                    <a className='text-[#2A2422] text-lg font-tt-norms font-medium py-2 no-underline' href="/feed">Лента</a>
                    <a className='text-[#2A2422] text-lg font-tt-norms font-medium py-2 no-underline' href="/sympathies">Симпатии</a>
                    <a className='text-[#FF6B35] text-lg font-tt-norms font-bold py-2 no-underline' href="/search">Поиск</a>
                    <a className='text-[#2A2422] text-lg font-tt-norms font-medium py-2 no-underline' href="/profile">Личный кабинет</a>
                </div>
            )}
    </header>


    );
}

export default Header_Search;