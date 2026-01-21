import React from 'react';
import main_page from './main_page.png'
import Единомышленники from './like_minded.png'
import Ежедневное_общение from './daily_communication.png'
import CardSwiper from '../../components/CardSwiper';
import Header from '../../components/Header';
import Footer from '../../components/Footer';
import FAQSection from '../../components/FAQSection';
import image1 from './image1.png'
import Клубы from './clubs.png'
import Групповые_чаты from './group_chats.png'
import digit1 from './цифра1.png'
import digit2 from './цифра2.png'
import digit3 from './цифра3.png'
import digit4 from './цифра4.png'

function Home() {
  return (
    <div className="home">
      <Header/>
      <main className="main-content">
        <div className="border-2 border-black flex flex-col md:flex-row items-center justify-center min-h-[70vh] bg-[#FFF8F5]  my-8">
  {/* Левая часть: текст и кнопка */}
  <div className="border-2 border-black flex flex-col items-start mr-12">

    <div className="flex mb-6">
      <span className="   text-[#FF6B35] text-[44px] items-center flex ">*</span>
      <span className="   text-[#1A1A1A] text-[18px] mt-4 flex font-tt-norms"> Найди людей, с которыми хочется общаться</span>
    </div>


    <h1 className=" text-xl md:text-3xl font-medium  font-tt-norms text-[#1A1A1A] mb-6">
      <span className="text-[#FF6B35] font-bold ">T</span>
      <span className="text-[#1A1A1A] font-bold ">-Interest</span>
       — независимый сервис<br />
      для поиска коллег по интересам,<br />
      общению и совместным активностям
    </h1>
    <p className=" text-[#1A1A1A] font-medium text-lg ">
      Без дейтинга. Без неловкости. Только живое общение и интересы.
    </p>
    <div className="flex items-center space-x-8 mt-10">
      <form action="/log_in" method="get">
        <button
          type="submit"
          className="bg-[#FF6B35] hover:bg-[#ff7c4d] text-[#FFFAF5] text-lg font-medium rounded-lg px-6 py-3 transition"
        >
          Подобрать людей по интересам
        </button>
      </form>
      <span className="text-[#1A1A1A] text-sm">Это займет 2-3 минуты</span>
    </div>
  </div>
  {/* Правая часть: карточка пользователя и иллюстрация */}
  <div className="hidden md:flex flex-col items-center ml-12">
    {/* Здесь можно вставить картинку или компонент карточки пользователя */}
    <img src={image1} alt="Карточка пользователя" className="w-[380px] h-[380px]  rounded-2xl shadow-lg" />
  </div>
</div>

        {/* Лента "Когда будет полезно" */}
        <div className="w-full flex justify-center my-16">
            <CardSwiper cards={[ 
            { id: 1, img: require('./1.png'), text: 'Ты новичок и не знаешь, с кем общаться' },
            { id: 2, img: require('./2.png'), text: 'Хочешь найти людей для спорта, игр или хобби' },
            { id: 3, img: require('./3.png'), text: 'Нужны живые разговоры, а не только рабочие чаты' },
            { id: 4, img: require('./4.png'), text: 'Ищешь команду для стартапа или хакатона' },
            { id: 5, img: require('./5.png'), text: 'Хочешь расширить круг общения без неловкости' }
            ]} />
        </div>

        {/* Что мы предлагаем */}
        <div className="max-w-7xl mx-auto px-4 py-16">
            <h2 className="text-3xl md:text-4xl font-bold text-[#1A1A1A] mb-12 font-tt-norms">Что мы предлагаем</h2>
            <div className="grid grid-cols-1 md:grid-cols-12 gap-8">
                {/* Card 1 */}
                <div className="md:col-span-7 bg-[#FFF8F5] border-2 border-[#FF6B35] rounded-2xl relative overflow-hidden h-48 shadow-sm hover:shadow-md transition">
                    <div className="absolute left-0 bottom-0 h-full w-[50%]">
                         <img src={require('./new_connections.png')} alt="Новые знакомства" className="h-full w-full object-contain object-left-bottom" />
                    </div>
                    <div className="absolute right-0 top-0 h-full w-[55%] flex flex-col justify-center items-end pr-8">
                        <h3 className="text-2xl font-bold text-[#1A1A1A] mb-3 text-right">Новые знакомства</h3>
                        <p className="text-[#1A1A1A] text-sm leading-relaxed text-right">Подбор людей по общим интересам,<br/>а не случайным совпадениям</p>
                    </div>
                </div>

                {/* Card 2 */}
                <div className="md:col-span-5 bg-[#FFF8F5] border-2 border-[#FF6B35] rounded-2xl relative overflow-hidden h-48 shadow-sm hover:shadow-md transition">
                    <div className="absolute left-0 top-0 h-full w-[60%] flex flex-col justify-center pl-8 z-10">
                        <h3 className="text-2xl font-bold text-[#1A1A1A] mb-3">Живое общение</h3>
                        <p className="text-[#1A1A1A] text-sm leading-relaxed">Диалоги один на один<br/>и без формальностей</p>
                    </div>
                    <div className="absolute right-0 bottom-0 h-full w-[55%]">
                        <img src={Ежедневное_общение} alt="Живое общение" className="h-full w-full object-cover object-right-top" />
                    </div>
                </div>

                {/* Card 3 */}
                <div className="md:col-span-5 bg-[#FFF8F5] border-2 border-[#FF6B35] rounded-2xl relative overflow-hidden h-48 shadow-sm hover:shadow-md transition">
                    <div className="absolute left-0 top-0 h-full w-[60%] flex flex-col justify-center pl-8 z-10">
                        <h3 className="text-2xl font-bold text-[#1A1A1A] mb-3">Клубы по интересам</h3>
                        <p className="text-[#1A1A1A] text-sm leading-relaxed">Создавай свои сообщества<br/>или вступай в существующие</p>
                    </div>
                    <div className="absolute right-0 bottom-0 h-full w-[55%]">
                        <img src={Клубы} alt="Клубы по интересам" className="h-full w-full object-cover object-right-bottom" />
                    </div>
                </div>

                {/* Card 4 */}
                <div className="md:col-span-7 bg-[#FFF8F5] border-2 border-[#FF6B35] rounded-2xl relative overflow-hidden h-48 shadow-sm hover:shadow-md transition">
                    <div className="absolute left-0 bottom-0 h-full w-[50%]">
                        <img src={Групповые_чаты} alt="Групповые чаты" className="h-full w-full object-contain object-left-bottom" />
                    </div>
                    <div className="absolute right-0 top-0 h-full w-[55%] flex flex-col justify-center items-end pr-8">
                        <h3 className="text-2xl font-bold text-[#1A1A1A] mb-3 text-right">Групповые чаты</h3>
                        <p className="text-[#1A1A1A] text-sm leading-relaxed text-right">Общайся сразу с несколькими<br/>людьми по одной теме</p>
                    </div>
                </div>
            </div>
        </div>

        {/* Всего несколько шагов */}
        <div className="bg-[#FFF8F5] py-8  border-2 border-black ">
            <div className="max-w-5xl mx-auto px-4  border-2 border-black "> 
                <h2 className="text-3xl md:text-4xl font-bold text-[#1A1A1A] mb-16 font-tt-norms">Всего несколько шагов до живого общения</h2>
                
                <div className="relative space-y-12 md:space-y-0 border-2 border-black">
                    {/* Step 1 */}
                    <div className="flex flex-col md:flex-row items-start md:items-center relative z-10">
                        <div className="flex-shrink-0 mr-6 mb-4 md:mb-0">
                            <img src={digit1} alt="1" className="w-20 h-20 object-contain" />
                        </div>
                        <div className="pt-2">
                            <h3 className="text-2xl font-bold text-[#1A1A1A] mb-1">Расскажи о себе</h3>
                            <p className="text-[#666666] text-lg">Укажи интересы, хобби и формат общения</p>
                        </div>
                    </div>
                    
                    {/* Arrow 1-2 (Desktop only) */}
                    <div className="hidden md:block absolute left-10 top-16 w-12 h-[88px] border-l-4 border-b-4 border-[#CCCCCC] rounded-bl-3xl -z-0">
                        <div className="absolute -right-1 -bottom-[10px] w-5 h-5 border-t-4 border-r-4 border-[#CCCCCC] transform rotate-45"></div>
                    </div>

                    {/* Step 2 */}
                    <div className="flex flex-col md:flex-row items-start md:items-center relative z-10 md:ml-24 md:mt-8">
                        <div className="flex-shrink-0 mr-6 mb-4 md:mb-0">
                            <img src={digit2} alt="2" className="w-20 h-20 object-contain" />
                        </div>
                        <div className="pt-2">
                            <h3 className="text-2xl font-bold text-[#1A1A1A] mb-1">Получи персональные рекомендации</h3>
                            <p className="text-[#666666] text-lg">Мы подберём людей, которые тебе реально подходят</p>
                        </div>
                    </div>

                    {/* Arrow 2-3 (Desktop only) */}
                    <div className="hidden md:block absolute left-32 top-48 w-12 h-[88px] border-l-4 border-b-4 border-[#CCCCCC] rounded-bl-3xl -z-0" style={{top: '176px'}}>
                        <div className="absolute -right-1 -bottom-[10px] w-5 h-5 border-t-4 border-r-4 border-[#CCCCCC] transform rotate-45"></div>
                    </div>


                    {/* Step 3 */}
                    <div className="flex flex-col md:flex-row items-start md:items-center relative z-10 md:ml-48 md:mt-8">
                        <div className="flex-shrink-0 mr-6 mb-4 md:mb-0">
                            <img src={digit3} alt="3" className="w-20 h-20 object-contain" />
                        </div>
                        <div className="pt-2">
                            <h3 className="text-2xl font-bold text-[#1A1A1A] mb-1">Выбери тех, кто откликнулся</h3>
                            <p className="text-[#666666] text-lg">Просматривай профили и интересы</p>
                        </div>
                    </div>

                     {/* Arrow 3-4 (Desktop only) */}
                     <div className="hidden md:block absolute left-56 top-80 w-12 h-[88px] border-l-4 border-b-4 border-[#CCCCCC] rounded-bl-3xl -z-0" style={{top: '288px'}}>
                        <div className="absolute -right-1 -bottom-[10px] w-5 h-5 border-t-4 border-r-4 border-[#CCCCCC] transform rotate-45"></div>
                     </div>

                        
                    
                    {/* Step 4 */}
                    <div className="flex flex-col md:flex-row items-start md:items-center relative z-10 md:ml-72 md:mt-8">
                        <div className="flex-shrink-0 mr-6 mb-4 md:mb-0">
                            <img src={digit4} alt="4" className="w-20 h-20 object-contain" />
                        </div>
                        <div className="pt-2">
                            <h3 className="text-2xl font-bold text-[#1A1A1A] mb-1">Начни диалог</h3>
                            <p className="text-[#666666] text-lg">Пиши первым и находи свою компанию</p>
                        </div>
                    </div>
                </div>

                <div className="mt-16 flex justify-end">
                     <form action="/log_in" method="get">
                        <button className="bg-[#FF6B35] hover:bg-[#ff7c4d] text-white font-bold py-4 px-10 rounded-lg shadow-md transition text-xl">
                            Начать подбор
                        </button>
                    </form>
                </div>
            </div>
        </div>

      </main>
      <FAQSection />
      <Footer/>
    </div>
  );
}

export default Home;

