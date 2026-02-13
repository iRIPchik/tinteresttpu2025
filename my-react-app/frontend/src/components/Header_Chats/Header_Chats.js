import React from 'react';

function Header_Chats({ hasUnreadMessages }) {
  return (
    <header className="App-Header_Sympathies w-full">
    <div className="w-full flex justify-center bg-[#FFFAF5] ">
      <div className='flex flex-col md:flex-row justify-center items-center w-full px-4 md:px-0 md:w-[82%] py-4 md:h-[80px] gap-4 md:gap-14 bg-[#FFFAF5]'>

      <div className='flex flex-col md:flex-row justify-between items-center 
      px-4 md:px-16 py-2 md:h-[50px] bg-[#FFE9D7] rounded-md md:rounded-[0.5vw] w-full gap-4'>
        <div className="flex w-full md:w-auto justify-between items-center">
            <a href="/" className='flex items-center'>
                <p className='text-[#FF6B35] text-[18px] font-tt-norms font-bold'>
                Т
                </p>
                <p className='text-[#2A2422] text-[18px] font-tt-norms font-bold'>
                -Interest
                </p>
            </a>
        </div>
        
        <div className='flex flex-row items-center w-full md:w-auto overflow-x-auto'>
            <nav className='flex items-center gap-4 md:gap-[50px] whitespace-nowrap px-2'>
              <a className='text-[#2A2422] text-[14px] font-tt-norms font-medium' href="/"  >Главная</a>
              <div className="relative flex items-center">
                <a className='text-[#FF6B35] text-[14px] font-tt-norms font-bold' href="/chats">Чаты</a>
                {hasUnreadMessages && (
                  <span className="absolute -top-1 -right-2 w-2 h-2 bg-[#FF6B35] rounded-full"></span>
                )}
              </div>
              <a className='text-[#2A2422] text-[14px] font-tt-norms font-medium'href="/feed">Лента</a>
              <a className='text-[#2A2422] text-[14px] font-tt-norms font-medium' href="/sympathies">Симпатии</a>
              <a className='text-[#2A2422] text-[14px] font-tt-norms font-medium' href="/search">Поиск</a>
            </nav>
          </div>
          </div>

          <div className='flex justify-center items-center w-full md:w-[24%] h-[50px] bg-[#FFE9D7] rounded-md md:rounded-[0.5vw]'>
            <div className='flex items-center justify-center space-x-1 w-full text-[#2A2422]'>
              <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="currentColor" class="text-[#2A2422] mr-1 bi bi-person-circle" viewBox="0 0 16 16">
  <path d="M11 6a3 3 0 1 1-6 0 3 3 0 0 1 6 0"/>
  <path fill-rule="evenodd" d="M0 8a8 8 0 1 1 16 0A8 8 0 0 1 0 8m8-7a7 7 0 0 0-5.468 11.37C3.242 11.226 4.805 10 8 10s4.757 1.225 5.468 2.37A7 7 0 0 0 8 1"/>
</svg>
              <a className='text-[#2A2422] text-[14px] font-tt-norms font-medium' href="/profile">Личный кабинет</a>
          </div>
          </div>

          </div>
           </div>
    </header>


    );
}

export default Header_Chats;