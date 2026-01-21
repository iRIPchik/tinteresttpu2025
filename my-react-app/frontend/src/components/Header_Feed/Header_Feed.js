import React from 'react';
import Notifications from '../Notifications/Notifications';

function Header_Feed() {
  return (
    <header className="App-Header_Feed">
        <div className=' flex flex-row w-[100%] h-[56px] grid grid-cols-12 bg-[#FFE9D7] items-center'>
          <div className=' flex col-start-2 col-span-2 justify-center items-center'>
            <p className='text-[#FF6B35] text-[22px] font-tt-norms font-bold'>
              Т
            </p>
            <p className='text-[#2A2422] text-[22px] font-tt-norms font-bold'>
              -Interest
            </p>
          </div>

          <div className=' flex flex-row col-span-4 col-start-5 justify-center items-center'>
            <nav className='flex items-center gap-[50px]'>
              <a className='text-[#2A2422] text-[16px] font-tt-norms font-medium' href="/"  >Главная</a>
              <div className='relative'>
                <a className='text-[#2A2422] text-[16px] font-tt-norms font-medium' href="/chats">Чаты</a>
                <span className='absolute -top-1 -right-2 w-3 h-3 bg-[#FF6B35] rounded-full border-2 border-white' />
              </div>
              <a className='text-[#FF6B35] text-[16px] font-tt-norms font-bold'href="/feed">Лента</a>
              <a className='text-[#2A2422] text-[16px] font-tt-norms font-medium' href="/sympathies">Симпатии</a>
              <a className='text-[#2A2422] text-[16px] font-tt-norms font-medium' href="/search">Поиск</a>
            </nav>
          </div>

          <div className=' flex items-center space-x-3 col-span-2 col-start-10 justify-center text-[#2A2422]'>
            <Notifications />
            <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="currentColor" className="text-[#2A2422] mr-1 bi bi-person-circle" viewBox="0 0 16 16">
              <path d="M11 6a3 3 0 1 1-6 0 3 3 0 0 1 6 0"/>
              <path fillRule="evenodd" d="M0 8a8 8 0 1 1 16 0A8 8 0 0 1 0 8m8-7a7 7 0 0 0-5.468 11.37C3.242 11.226 4.805 10 8 10s4.757 1.225 5.468 2.37A7 7 0 0 0 8 1"/>
            </svg>
            <nav>
              <a className='text-[#2A2422] text-[16px] font-tt-norms font-medium' href="/profile">Личный кабинет</a>
            </nav>
          </div>
        </div>
    </header>
    );
}

export default Header_Feed;