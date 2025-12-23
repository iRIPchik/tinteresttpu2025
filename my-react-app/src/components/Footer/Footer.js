import React from 'react';
import vk from './vk.png'
import tg from './tg.png'
import ok from './ok.png'

function Footer() {
  return (
    <footer className="w-full flex justify-center pt-10 bg-transparent">
      <div className="w-full max-w-[1100px] bg-[#FFE9D7] rounded-lg border border-[#F1E0D6] p-7 flex flex-col md:flex-row justify-between gap-6">
        
        {/* Left Side */}
        <div className="flex flex-col items-start max-w-full md:max-w-[40%]">
          {/* Logo */}
          <div className="flex flex-row items-center mb-6">
            <span className="text-[#FF6B35] text-[20px] font-tt-norms font-bold">T</span>
            <span className="text-[#2A2422] text-[20px] font-tt-norms font-bold">-Interest</span>
          </div>

          {/* Navigation Links */}
          <div className="flex gap-8 mb-6 flex-wrap">
            <a href="/" className="text-[#2A2422] text-[14px] font-tt-norms font-bold hover:text-[#FF6B35] underline underline-offset-2">Главная</a>
            <a href="/chats" className="text-[#2A2422] text-[14px] font-tt-norms font-bold hover:text-[#FF6B35] underline underline-offset-2">Чаты</a>
            <a href="/feed" className="text-[#2A2422] text-[14px] font-tt-norms font-bold hover:text-[#FF6B35] underline underline-offset-2">Лента</a>
            <a href="/search" className="text-[#2A2422] text-[14px] font-tt-norms font-bold hover:text-[#FF6B35] underline underline-offset-2">Поиск</a>
            <a href="/likes" className="text-[#2A2422] text-[14px] font-tt-norms font-bold hover:text-[#FF6B35] underline underline-offset-2">Симпатии</a>
          </div>

          {/* Cookie Text */}
          <p className="text-[#2A2422] text-[14px] font-tt-norms font-normal mb-4 leading-relaxed w-[950px]">
            АНО «T-Interest» использует файлы «cookie», с целью персонализации сервисов и повышения удобства пользования веб-сайтом. «Cookie» представляют собой небольшие файлы, содержащие информацию о предыдущих посещениях веб-сайта
          </p>

          {/* Email */}
          <p className="text-[#2A2422] text-[14px] font-tt-norms font-normal mb-6">
            По всем вопросам обращайся на <a href="mailto:tinterest@tbank.ru" className="underline underline-offset-2">tinterest@tbank.ru</a>
          </p>

          <div className="w-[1060px] h-px bg-[#1A1A1A] my-2" />

          {/* Copyright */}
          <p className="text-[#2A2422] text-[14px] font-tt-norms font-normal mt-2">
            © 2025, АНО «T-Interest». Все права защищены
          </p>
        </div>

        {/* Right Side */}
        <div className="flex flex-col items-start md:items-end justify-between mt-10 md:mt-0">
          {/* Phone Info */}
          <div className="text-left md:text-right">
            <p className="text-[#2A2422] text-[20px] font-tt-norms font-bold mb-1">
              8 800 555 35 35 или 555
            </p>
            <p className="text-[#2A2422] text-[14px] font-tt-norms font-normal">
              Бесплатно для звонков по России
            </p>
          </div>

          {/* Social Icons */}
          <div className="flex gap-3 mt-30">
            <div className=" flex gap-3 self-end mt-10">
               {/* VK Icon */}
               <a href="#" className=" w-[50px] h-[50px]  rounded flex items-center justify-center text-white pt-8 mt-20">
                 <img src={vk} alt="VK" className="w-[30px] h-[30px] opacity-70 object-contain" />
               </a>
               {/* Telegram Icon */}
               <a href="#" className="w-[50px] h-[50px]  rounded flex items-center justify-center text-white pt-8 mt-20">
                 <img src={tg} alt="Telegram" className="w-[30px] h-[30px] opacity-70 object-contain" />
               </a>
               {/* OK Icon */}
               <a href="#" className="w-[50px] h-[50px]  rounded flex items-center justify-center text-white pt-8 mt-20">
                 <img src={ok} alt="OK" className="w-[30px] h-[30px] opacity-70 object-contain" />
               </a>
          </div>
        </div>
</div>
      </div>
    </footer>
  );
}

export default Footer;