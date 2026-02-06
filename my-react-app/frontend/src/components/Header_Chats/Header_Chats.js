import React from 'react';

function Header_Chats({ hasUnreadMessages }) {
  return (
    <header className="App-Header_Sympathies">
    <div className="w-full flex justify-center bg-[#FFFAF5] ">
      <div className='flex justify-center items-center w-[82%] h-[80px] gap-14 bg-[#FFFAF5] '>

      <div className='flex justify-between items-center 
      px-16 h-[50px] bg-[#FFE9D7] rounded-[0.5vw] w-full gap-4'>
        <a href="/" className='flex items-center'>
            <p className='text-[#FF6B35] text-[18px] font-tt-norms font-bold'>
              Т
            </p>
            <p className='text-[#2A2422] text-[18px] font-tt-norms font-bold'>
              -Interest
            </p>
          </a>
        
        <div className='flex flex-row items-center'>
            <nav className='flex items-center gap-[50px] '>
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

          <div className='flex justify-center items-center w-[24%] h-[50px] bg-[#FFE9D7] rounded-[0.5vw]'>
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