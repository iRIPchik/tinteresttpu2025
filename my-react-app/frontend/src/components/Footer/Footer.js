import React from 'react';
import vk from './vk.png'
import tg from './tg.png'
import ok from './ok.png'

function Footer() {
  return (
    <footer className="w-full flex justify-center pt-14 bg-[#FFFAF5] px-4 md:px-0">
      <div className="w-full px-6 md:px-12 md:w-[82%] max-w-[1200px] bg-[#FFE9D7] rounded-t-2xl md:rounded-t-md py-4 flex flex-col">
        
        {/* Top Section: Logo */}
        <div className="mb-2">
             <div className="flex  items-center text-[24px] font-bold font-tt-norms">
                <span className="text-[#FF6B35]">T</span>
                <span className="text-[#1A1A1A]">-Interest</span>
             </div>
        </div>

        {/* Navigation Links & Phone */}
        <div className="flex flex-col md:flex-row justify-between items-start md:items-center mb-2">
            <div className="flex flex-wrap gap-x-6 md:gap-x-12 gap-y-2 mb-4 md:mb-0">
                 <a href="/" className="text-[#1A1A1A] text-[12px] md:text-[14px] font-bold font-tt-norms underline decoration-1 underline-offset-4 hover:text-[#FF6B35]">Главная</a>
                 <a href="/chats" className="text-[#1A1A1A] text-[12px] md:text-[14px] font-bold font-tt-norms underline decoration-1 underline-offset-4 hover:text-[#FF6B35]">Чаты</a>
                 <a href="/feed" className="text-[#1A1A1A] text-[12px] md:text-[14px] font-bold font-tt-norms underline decoration-1 underline-offset-4 hover:text-[#FF6B35]">Лента</a>
                 <a href="/search" className="text-[#1A1A1A] text-[12px] md:text-[14px] font-bold font-tt-norms underline decoration-1 underline-offset-4 hover:text-[#FF6B35]">Поиск</a>
                 <a href="/likes" className="text-[#1A1A1A] text-[12px] md:text-[14px] font-bold font-tt-norms underline decoration-1 underline-offset-4 hover:text-[#FF6B35]">Симпатии</a>
            </div>
            
            <div className="hidden md:block text-right">
                <p className="text-[#1A1A1A] text-[14px] font-bold font-tt-norms ">
                    8 (800) 555-35-35 <span className="font-normal text-[14px]">или</span> 555
                </p>
                <p className="text-[#1A1A1A] text-[14px] font-tt-norms">
                   Бесплатно для звонков по России
                </p>
            </div>
        </div>

        {/* Text Section: Cookie + Email */}
        <div className="mb-2">
             <p className="text-[#1A1A1A] text-[12px] md:text-[14px] leading-relaxed font-tt-norms max-w-5xl mb-4 font-normal">
                АНО «T-Interest» использует файлы «cookie», с целью персонализации сервисов и повышения удобства пользования веб-сайтом. «Cookie» представляют собой небольшие файлы, содержащие информацию о предыдущих посещениях веб-сайта
             </p>
             <p className="text-[#1A1A1A] text-[12px] md:text-[14px] font-tt-norms font-normal">
                По всем вопросам обращайся на <a href="mailto:tinterest@tbank.ru" className="underline underline-offset-2 hover:text-[#FF6B35]">tinterest@tbank.ru</a>
             </p>
        </div>

        {/* Divider */}
        <div className="w-full h-px bg-[#D6C1B5] mb-2"></div>

        {/* Bottom Section: Copyright + Socials */}
        <div className="flex flex-col md:flex-row justify-between items-start md:items-center gap-2 md:gap-0">
            
             {/* Mobile: Phone and Socials Row */}
             <div className="flex justify-between items-center w-full md:hidden">
                 <div className="text-left">
                    <p className="text-[#1A1A1A] text-[12px] font-bold font-tt-norms ">
                        8 (800) 555-35-35 <span className="font-normal text-[12px]">или</span> 555
                    </p>
                    <p className="text-[#1A1A1A] text-[12px] font-tt-norms">
                       Бесплатно для звонков по России
                    </p>
                 </div>
                 <div className="flex gap-3">
                    <a href="#" className="opacity-70 transition"><img src={vk} alt="VK" className="w-[24px] h-[24px]" /></a>
                    <a href="#" className="opacity-70 transition"><img src={tg} alt="TG" className="w-[24px] h-[24px]" /></a>
                    <a href="#" className="opacity-70 transition"><img src={ok} alt="OK" className="w-[24px] h-[24px]" /></a>
                 </div>
            </div>

            {/* Mobile Divider */}
            <div className="w-full h-px bg-[#D6C1B5]  md:hidden"></div>

            <p className="text-[#1A1A1A] text-[12px] md:text-[14px] font-tt-norms">
                 © 2026, АНО «T-Interest». Все права защищены
            </p>
            <div className="hidden md:flex gap-3">
                <a href="#" className="opacity-70 transition"><img src={vk} alt="VK" className="w-[32px] h-[32px]" /></a>
                <a href="#" className="opacity-70 transition"><img src={tg} alt="TG" className="w-[32px] h-[32px]" /></a>
                <a href="#" className="opacity-70 transition"><img src={ok} alt="OK" className="w-[32px] h-[32px]" /></a>
            </div>
        </div>

      </div>
    </footer>
  );
}

export default Footer;