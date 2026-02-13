    import React from 'react';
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
    <div className="home overflow-x-hidden">
      <Header/>
      <main className="main-content bg-[#FFFAF5] ">
            <div className="w-full px-4 md:px-0 md:w-[82%] mx-auto flex flex-col md:flex-row items-center justify-between bg-[#FFFAF5] mt-4 md:mt-10">
  {/* Левая часть: текст и кнопка */}
  <div className="flex flex-col items-start gap-4 md:gap-6 w-full md:w-1/2 z-10">

    <div className="flex items-center">
      <span className="text-[#FF6B35] text-[32px] md:text-[44px] leading-none translate-y-1 mr-2">*</span>
      <span className="text-[#1A1A1A] text-[16px] md:text-[18px] font-tt-norms">Найди людей, с которыми хочется общаться</span>
    </div>


    <h1 className="text-2xl md:text-3xl font-medium font-tt-norms text-[#1A1A1A]">
      <span className="text-[#FF6B35] font-bold ">T</span>
      <span className="text-[#1A1A1A] font-bold ">-Interest </span>
       — независимый сервис<br className="hidden md:block"/>
      для поиска коллег по интересам,<br className="hidden md:block"/>
      общению и совместным активностям
    </h1>
    <p className="text-[#1A1A1A] font-medium text-base md:text-lg">
      Без дейтинга. Без неловкости. Только живое общение и интересы
    </p>
    <div className="flex flex-col md:flex-row items-center md:space-x-8 mt-6 md:mt-10 w-full md:w-auto gap-4 md:gap-0">
      <form action="/log_in" method="get" className="w-full md:w-auto">
        <button
          type="submit"
          className="bg-[#FF6B35] hover:bg-[#ff7c4d] text-[#FFFAF5] text-lg font-medium rounded-lg px-6 py-3 transition w-full md:w-auto"
        >
          Подобрать людей по интересам
        </button>
      </form>
      <span className="text-[#1A1A1A] text-sm">Это займет 2-3 минуты</span>
    </div>
  </div>
  {/* Правая часть: карточка пользователя и иллюстрация */}
  <div className="flex flex-col items-center w-full md:w-1/2 mt-8 md:mt-0">
    <img src={image1} alt="Карточка пользователя" className="w-full max-w-[320px] md:max-w-[380px] h-auto pointer-events-none" />
  </div>
</div>

        {/* Лента "Когда будет полезно" */}
        <div className="w-full flex justify-center mt-8 md:mt-0">
            <CardSwiper cards={[ 
            { id: 1, img: require('./1.png'), text: 'Ты новичок и не знаешь, с кем общаться' },
            { id: 2, img: require('./2.png'), text: 'Хочешь найти людей для спорта, игр или хобби' },
            { id: 3, img: require('./3.png'), text: 'Нужны живые разговоры, а не только рабочие чаты' },
            { id: 4, img: require('./4.png'), text: 'Ищешь команду для стартапа или хакатона' },
            { id: 5, img: require('./5.png'), text: 'Хочешь расширить круг общения без неловкости' }
            ]} />
        </div>

        {/* Что мы предлагаем */}
        <div className="w-full px-4 md:px-0 md:w-[82%] mx-auto pb-14 mt-8 md:mt-0">
            <h2 className="text-2xl md:text-3xl md:text-4xl font-bold text-[#2A2422] font-tt-norms mb-6">Что мы предлагаем</h2>
            <div className="grid grid-cols-1 md:grid-cols-12 gap-4">
                {/* Card 1 */}
                <div className="md:col-span-7 bg-[#FFFAF5] border-2 border-[#FF6B35] rounded-md relative overflow-hidden h-40 md:h-40 shadow-sm hover:shadow-md transition group">
                    <img src={require('./DancingDoodle.png')} alt="Новые знакомства" className="w-[52%] h-full pointer-events-none object-contain md:object-cover align-bottom" />
                    <div className="absolute right-0 top-0 h-full w-[52%] flex flex-col justify-center items-end pr-4 md:pr-6">
                        <h3 className="text-[18px] md:text-[20px] font-tt-norms font-bold text-[#2A2422] mb-0 text-right">Новые знакомства</h3>
                        <p className="text-[#1A1A1A] font-tt-norms text-xs md:text-sm leading-relaxed text-right">Подбор людей по общим интересам,<br/>а не случайным совпадениям</p>
                    </div>
                </div>

                {/* Card 2 */}
                <div className="md:col-span-5 bg-[#FFFAF5] border-2 border-[#FF6B35] rounded-md relative overflow-hidden h-40 shadow-sm hover:shadow-md transition">
                    <div className="absolute left-0 top-0 h-full w-[60%] flex flex-col justify-center pl-4 md:pl-6 z-10">
                        <h3 className="text-[18px] md:text-[20px] font-tt-norms font-bold text-[#2A2422] mb-0">Живое общение</h3>
                        <p className="text-[#1A1A1A] font-tt-norms text-xs md:text-sm leading-relaxed">Диалоги один на один<br/>и без формальностей</p>
                    </div>
                    <div className="absolute right-0 bottom-0 h-full w-[50%]">
                        <img src={Ежедневное_общение} alt="Живое общение" className="h-full w-full object-cover object-top" />
                    </div>
                </div>

                {/* Card 3 */}
                <div className="md:col-span-5 bg-[#FFFAF5] border-2 border-[#FF6B35] rounded-md relative overflow-hidden h-40 shadow-sm hover:shadow-md transition">
                    <div className="absolute left-0 top-0 h-full w-[70%] flex flex-col justify-center pl-4 md:pl-6">
                        <h3 className="text-[18px] md:text-[20px] font-tt-norms font-bold text-[#2A2422] mb-0">Клубы по интересам</h3>
                        <p className="text-[#1A1A1A] font-tt-norms text-xs md:text-sm leading-relaxed">Создавай свои сообщества<br/>или вступай в существующие</p>
                    </div>
                    <div className="absolute left-[166px] bottom-0 h-[103%] w-[58%] hidden md:block">
                        <img src={Клубы} alt="Клубы по интересам" className="h-full w-full object-right-bottom pointer-events-none" />
                    </div>
                     <div className="absolute -right-4 bottom-0 h-[90%] w-[50%] md:hidden">
                        <img src={Клубы} alt="Клубы по интересам" className="h-full w-full object-contain pointer-events-none" />
                    </div>
                </div>

                {/* Card 4 */}
                <div className="md:col-span-7 bg-[#FFFAF5] border-2 border-[#FF6B35] rounded-md relative overflow-hidden h-40 shadow-sm hover:shadow-md transition">
                    <div className="absolute left-0 bottom-0 h-full w-[50%] md:w-[56%]">
                        <img src={Групповые_чаты} alt="Групповые чаты" className="h-full w-full object-contain object-left-bottom" />
                    </div>
                    <div className="absolute right-0 top-0 h-full w-[56%] flex flex-col justify-center items-end pr-4 md:pr-6">
                        <h3 className="text-[18px] md:text-[20px] font-tt-norms font-bold text-[#2A2422] mb-0 text-right">Групповые чаты</h3>
                        <p className="text-[#1A1A1A] font-tt-norms text-xs md:text-sm leading-relaxed text-right">Общайся сразу с несколькими<br/>людьми по одной теме</p>
                    </div>
                </div>
            </div>
        </div>

        {/* Всего несколько шагов */}
        <div className="bg-[#FFFAF5] pb-10">
            <div className="w-full px-4 md:px-0 md:w-[82%] mx-auto"> 
                <h2 className="text-2xl md:text-3xl md:text-4xl font-bold text-[#2A2422] mb-8 font-tt-norms text-left md:text-center">Всего несколько шагов до живого общения</h2>
                
                <div className="relative space-y-8 md:space-y-0 ">
                    {/* Step 1 */}
                    <div className="flex flex-row md:flex-row items-center md:items-center relative z-10">
                        <div className="flex-shrink-0 mr-4 md:mr-6 mb-0">
                            <img src={digit1} alt="1" className="w-16 h-16 md:w-20 md:h-20 object-contain" />
                        </div>
                        <div className="pt-0">
                            <h3 className="text-lg md:text-2xl font-tt-norms font-bold text-[#2A2422] ">Расскажи о себе</h3>
                            <p className="text-[#666666] text-sm md:text-lg font-light ">Укажи интересы, хобби и формат общения</p>
                        </div>
                    </div>
                    
                    {/* Arrow 1-2 (Desktop only) */}
                    <div className="hidden md:block absolute left-9 top-16 w-[54px] h-[62px] border-l-4 border-b-4 border-[#CCCCCC] rounded-bl-md -z-4">
                        <div className="absolute -right-0 -bottom-[12px] w-5 h-5 border-t-4 border-r-4 border-[#CCCCCC] transform rotate-45"></div>
                    </div>

                    {/* Step 2 */}
                    <div className="flex flex-row md:flex-row items-center md:items-center relative z-10 md:ml-24 md:mt-8">
                        <div className="flex-shrink-0 mr-4 md:mr-6 mb-0">
                            <img src={digit2} alt="2" className="w-16 h-16 md:w-20 md:h-20 object-contain" />
                        </div>
                        <div className="pt-0">
                            <h3 className="text-lg md:text-2xl font-tt-norms font-bold text-[#2A2422] ">Получи персональные рекомендации</h3>
                            <p className="text-[#666666] text-sm md:text-lg font-light">Мы подберём людей, которые тебе реально подходят</p>
                        </div>
                    </div>

                    {/* Arrow 2-3 (Desktop only) */}
                    <div className="hidden md:block absolute left-[138px] top-36 w-[50px] h-[62px] border-l-4 border-b-4 border-[#CCCCCC] rounded-bl-md -z-0">
                        <div className="absolute -right-0 -bottom-[12px] w-5 h-5 border-t-4 border-r-4 border-[#CCCCCC] transform rotate-45"></div>
                    </div>


                    {/* Step 3 */}
                    <div className="flex flex-row md:flex-row items-center md:items-center relative z-10 md:ml-48 md:mt-8">
                        <div className="flex-shrink-0 mr-4 md:mr-6 mb-0">
                            <img src={digit3} alt="3" className="w-16 h-16 md:w-20 md:h-20 object-contain" />
                        </div>
                        <div className="pt-0">
                            <h3 className="text-lg md:text-2xl font-tt-norms font-bold text-[#2A2422] ">Выбери тех, кто откликнулся</h3>
                            <p className="text-[#666666] text-sm md:text-lg font-light">Просматривай профили и интересы</p>
                        </div>
                    </div>

                     {/* Arrow 3-4 (Desktop only) */}
                     <div className="hidden md:block absolute left-[230px] top-56 w-[54px] h-[62px] border-l-4 border-b-4 border-[#CCCCCC] rounded-bl-md -z-0">
                        <div className="absolute -right-0 -bottom-[12px] w-5 h-5 border-t-4 border-r-4 border-[#CCCCCC] transform rotate-45"></div>
                     </div>

                        
                    
                    {/* Step 4 */}
                    <div className="flex flex-row md:flex-row items-center md:items-center relative z-10 md:ml-72 md:mt-8">
                        <div className="flex-shrink-0 mr-4 md:mr-6 mb-0">
                            <img src={digit4} alt="4" className="w-16 h-16 md:w-20 md:h-20 object-contain" />
                        </div>
                        <div className="pt-0">
                            <h3 className="text-lg md:text-2xl font-tt-norms font-bold text-[#2A2422] ">Начни диалог</h3>
                            <p className="text-[#666666] text-sm md:text-lg font-light">Пиши первым и находи свою компанию</p>
                        </div>
                    </div>
                </div>

                <div className="mt-12 flex justify-center md:justify-end">
                     <form action="/log_in" method="get" className="w-full md:w-auto">
                        <button className="bg-[#FF6B35] hover:bg-[#ff7c4d] text-white font-medium 
                        py-4 px-8 rounded-lg shadow-md transition text-lg md:text-xl w-full md:w-auto">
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

