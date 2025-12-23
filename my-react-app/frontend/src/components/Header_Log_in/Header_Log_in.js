import React from 'react';
import './Header_Log_in.css'; // если будут стили для хедера

function Header_Log_in() {
  return (
    <header className="App-Header_Log_in">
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
              <a className='text-[#2A2422] text-[16px] font-tt-norms font-medium' href="/chats">Чаты</a>
              <a className='text-[#2A2422] text-[16px] font-tt-norms font-medium'href="/feed">Лента</a>
              <a className='text-[#2A2422] text-[16px] font-tt-norms font-medium' href="/sympathies">Симпатии</a>
              <a className='text-[#2A2422] text-[16px] font-tt-norms font-medium' href="/search">Поиск</a>
            </nav>
          </div>

          <div className=' flex items-center space-x-1 col-span-2 col-start-10 justify-center text-[#2A2422]'>
              <svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="currentColor" className="bi bi-person" viewBox="0 0 16 16">
                <path d="M8 8a3 3 0 1 0 0-6 3 3 0 0 0 0 6m2-3a2 2 0 1 1-4 0 2 2 0 0 1 4 0m4 8c0 1-1 1-1 1H3s-1 0-1-1 1-4 6-4 6 3 6 4m-1-.004c-.001-.246-.154-.986-.832-1.664C11.516 10.68 10.289 10 8 10s-3.516.68-4.168 1.332c-.678.678-.83 1.418-.832 1.664z"/>
              </svg>
            <nav>
              <a className='text-[#2A2422] text-[16px] font-tt-norms font-medium' href="/log_in">Вход</a>
            </nav>
          </div>
        </div>
    </header>
    );
}

export default Header_Log_in;