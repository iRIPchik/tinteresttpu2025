import React from 'react';

function Header_Reg() {
  return (
    <header className="App-Header">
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
              <a className='text-[#2A2422] text-[14px] font-tt-norms font-medium' href="/chats">Чаты</a>
              <a className='text-[#2A2422] text-[14px] font-tt-norms font-medium'href="/feed">Лента</a>
              <a className='text-[#2A2422] text-[14px] font-tt-norms font-medium' href="/sympathies">Симпатии</a>
              <a className='text-[#2A2422] text-[14px] font-tt-norms font-medium' href="/search">Поиск</a>
            </nav>
          </div>
          </div>

          <div className='flex justify-center items-center w-[24%] h-[50px] bg-[#FFE9D7] rounded-[0.5vw]'>
            <div className='flex items-center justify-center space-x-1 w-full text-[#2A2422]'>
              <svg xmlns="http://www.w3.org/2000/svg" width="20" height="20" fill="currentColor" className="bi bi-person" viewBox="0 0 16 16">
                <path d="M8 8a3 3 0 1 0 0-6 3 3 0 0 0 0 6m2-3a2 2 0 1 1-4 0 2 2 0 0 1 4 0m4 8c0 1-1 1-1 1H3s-1 0-1-1 1-4 6-4 6 3 6 4m-1-.004c-.001-.246-.154-.986-.832-1.664C11.516 10.68 10.289 10 8 10s-3.516.68-4.168 1.332c-.678.678-.83 1.418-.832 1.664z"/>
              </svg>
              <a className='text-[#2A2422] text-[14px] font-tt-norms font-medium' href="/Log_in">Регистрация</a>
          </div>
          </div>

          </div>
           </div>
    </header>


    );
}

export default Header_Reg;