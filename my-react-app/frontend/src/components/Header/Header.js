import React from 'react';
import './Header.css'; // если будут стили для хедера

function Header() {
  return (
    <header className="App-header">
      <div className='py-10  flex justify-center items-center   w-[100%] h-[50px]'>

      <div className=' flex  justify-center items-center  mx-15   gap-[25px] w-[700px] h-[50px] bg-[#FFE9D7]  rounded-[0.5vw]'>
        <div className='  flex w-[160px]  '>
            <p className='text-[#FF6B35] text-[18px] font-tt-norms font-bold'>
              Т
            </p>
            <p className='text-[#2A2422] text-[18px] font-tt-norms font-bold'>
              -Interest
            </p>
          </div>
        
        <div className='   flex flex-row col-span-4 justify-center items-center'>
            <nav className='flex items-center gap-[30px] '>
              <a className='w-[70px] text-center   text-[#FF6B35] text-[14px] font-tt-norms font-bold' href="/"  >Главная</a>
              <a className='w-[70px] text-center   text-[#2A2422] text-[14px] font-tt-norms font-medium' href="/chats">Чаты</a>
              <a className='w-[70px] text-center   text-[#2A2422] text-[14px] font-tt-norms font-medium'href="/feed">Лента</a>
              <a className='w-[70px] text-center   text-[#2A2422] text-[14px] font-tt-norms font-medium' href="/sympathies">Симпатии</a>
              <a className='w-[70px] text-center   text-[#2A2422] text-[14px] font-tt-norms font-medium' href="/search">Поиск</a>
            </nav>
          </div>
          </div>

          <div className=' flex justify-center items-center ml-[150px]   w-[180px] h-[50px] bg-[#FFE9D7]  rounded-[0.5vw]'>
            <div className=' flex items-center space-x-1 col-span-2   text-[#2A2422]'>
              <svg xmlns="http://www.w3.org/2000/svg" width="20" height="20" fill="currentColor" className="bi bi-person" viewBox="0 0 16 16">
                <path d="M8 8a3 3 0 1 0 0-6 3 3 0 0 0 0 6m2-3a2 2 0 1 1-4 0 2 2 0 0 1 4 0m4 8c0 1-1 1-1 1H3s-1 0-1-1 1-4 6-4 6 3 6 4m-1-.004c-.001-.246-.154-.986-.832-1.664C11.516 10.68 10.289 10 8 10s-3.516.68-4.168 1.332c-.678.678-.83 1.418-.832 1.664z"/>
              </svg>
            <nav>
              <a className='text-[#2A2422] text-[16px] font-tt-norms font-medium' href="/Log_in">Вход</a>
            </nav>
          </div>
          </div>

          </div>
    </header>
    );
}

export default Header;