import React from 'react';
import dailyCommunication from './daily_communication.png';
import CardSwiper from '../../components/CardSwiper';
import Header from '../../components/Header';
import Footer from '../../components/Footer';
import FAQSection from '../../components/FAQSection';
import image1 from './image1.png';
import clubsImage from './clubs.png';
import groupChatsImage from './group_chats.png';
import digit1 from './digit_step_1.png';
import digit2 from './digit_step_2.png';
import digit3 from './digit_step_3.png';
import digit4 from './digit_step_4.png';

function Home() {
  return (
    <div className="home">
      <Header />
      <main className="home-main-content">
        <section className="layout-12 mx-auto home-hero">
          <div className="home-hero__text">
            <div className="home-hero__lead">
              <span className="home-hero__asterisk">*</span>
              <span className="home-hero__lead-text">
                Найди людей, с которыми хочется общаться
              </span>
            </div>

            <h1 className="home-hero__title">
              <span className="text-[#FF6B35] font-bold">T</span>
              <span className="text-[#1A1A1A] font-bold">-Interest </span>
              — независимый сервис
              <br />
              для поиска коллег по интересам, общению и совместным активностям
            </h1>

            <p className="home-hero__desc">
              Без дейтинга. Без неловкости. Только живое общение и интересы
            </p>

            <div className="home-hero__cta-row">
              <form action="/log_in" method="get" className="w-auto">
                <button
                  type="submit"
                  className="home-hero__cta-btn"
                >
                  Подобрать людей по интересам
                </button>
              </form>
              <span className="home-hero__cta-note">
                Это займёт 2-3 минуты
              </span>
            </div>
          </div>

          <div className="home-hero__image-wrap">
            <img
              src={image1}
              alt="Карточка пользователя"
              className="home-hero__image"
            />
          </div>
        </section>

        <div className="home-gap-100" />

        <CardSwiper
          cards={[
            { id: 1, img: require('./1.png'), text: 'Ты новичок и не знаешь,\nс кем общаться' },
            { id: 2, img: require('./2.png'), text: 'Хочешь найти людей\nдля спорта, игр или хобби' },
            { id: 3, img: require('./3.png'), text: 'Нужны живые разговоры,\nа не только рабочие чаты' },
            { id: 4, img: require('./4.png'), text: 'Ищешь команду для\nстартапа или хакатона' },
            { id: 5, img: require('./5.png'), text: 'Хочешь расширить круг общения без неловкости' },
          ]}
        />

        <div className="home-gap-100" />

        <div className="layout-12 mx-auto pb-14 md:pb-0">
          <h2 className="section-title-main home-title-gap flex items-center justify-center text-center md:justify-start md:text-left">
            Что мы предлагаем
          </h2>
          <div className="flex flex-col md:flex-row md:flex-wrap gap-4 md:gap-x-[clamp(1.5rem,2.2vw,2.625rem)] md:gap-y-[clamp(1rem,1.7vw,2rem)]">
            <div className="w-full md:w-[calc((100%_-_clamp(1.5rem,2.2vw,2.625rem))*0.5549)] bg-[#FFFAF5] border-2 border-[#FF6B35] rounded-md relative overflow-hidden h-28 md:h-[clamp(11.25rem,11.2vw,27rem)] shadow-[0_0.25rem_0.25rem_rgba(42,36,34,0.25)] group">
              <img src={require('./DancingDoodle.png')} alt="Новые знакомства" className="absolute inset-0 h-full w-full pointer-events-none object-contain object-left-top" />
              <div className="absolute right-0 top-0 z-10 h-full w-[58%] md:w-[62%] flex flex-col justify-center items-end pr-4 md:pr-[clamp(1rem,2.1vw,2.5rem)]">
                <h3 className="offer-card-title mb-0 text-right">Новые знакомства</h3>
                <p className="offer-card-desc text-right md:mt-1">
                  <span className="block whitespace-nowrap">Подбор людей по общим интересам,</span>
                  <span className="block whitespace-nowrap">а не случайным совпадениям</span>
                </p>
              </div>
            </div>

            <div className="w-full md:w-[calc((100%_-_clamp(1.5rem,2.2vw,2.625rem))*0.4451)] bg-[#FFFAF5] border-2 border-[#FF6B35] rounded-md relative overflow-hidden h-28 md:h-[clamp(11.25rem,11.2vw,27rem)] shadow-[0_0.25rem_0.25rem_rgba(42,36,34,0.25)]">
              <div className="absolute left-0 top-0 z-10 h-full w-[60%] flex flex-col justify-center pl-4 md:pl-[clamp(1rem,2.1vw,2.5rem)]">
                <h3 className="offer-card-title mb-0">Живое общение</h3>
                <p className="offer-card-desc md:mt-1">
                  <span className="block whitespace-nowrap">Диалоги один на один</span>
                  <span className="block whitespace-nowrap">и без формальностей</span>
                </p>
              </div>
              <div className="absolute inset-0 h-full w-full">
                <img src={dailyCommunication} alt="Живое общение" className="h-full w-full object-contain object-right-top" />
              </div>
            </div>

            <div className="order-last md:order-none w-full md:w-[calc((100%_-_clamp(1.5rem,2.2vw,2.625rem))*0.4451)] bg-[#FFFAF5] border-2 border-[#FF6B35] rounded-md relative overflow-hidden h-28 md:h-[clamp(11.25rem,11.2vw,27rem)] shadow-[0_0.25rem_0.25rem_rgba(42,36,34,0.25)]">
              <div className="absolute left-0 top-0 z-10 h-full w-[62%] md:w-[58%] flex flex-col justify-center pl-4 md:pl-[clamp(1rem,2.1vw,2.5rem)]">
                <h3 className="offer-card-title mb-0 whitespace-nowrap">Клубы по интересам</h3>
                <p className="offer-card-desc md:mt-1">
                  <span className="block whitespace-nowrap">Создавай свои сообщества</span>
                  <span className="block whitespace-nowrap">или вступай в существующие</span>
                </p>
              </div>
              <div className="absolute inset-0 h-full w-full">
                <img src={clubsImage} alt="Клубы по интересам" className="h-full w-full object-contain object-right-top pointer-events-none" />
              </div>
            </div>

            <div className="w-full md:w-[calc((100%_-_clamp(1.5rem,2.2vw,2.625rem))*0.5549)] bg-[#FFFAF5] border-2 border-[#FF6B35] rounded-md relative overflow-hidden h-28 md:h-[clamp(11.25rem,11.2vw,27rem)] shadow-[0_0.25rem_0.25rem_rgba(42,36,34,0.25)]">
              <div className="absolute inset-0 h-full w-full">
                <img src={groupChatsImage} alt="Групповые чаты" className="h-full w-full object-contain object-left-top" />
              </div>
              <div className="absolute right-0 top-0 z-10 h-full w-[56%] flex flex-col justify-center items-end pr-4 md:pr-[clamp(1rem,2.1vw,2.5rem)]">
                <h3 className="offer-card-title mb-0 text-right">Групповые чаты</h3>
                <p className="offer-card-desc text-right md:mt-1">
                  <span className="block whitespace-nowrap">Общайся сразу с несколькими</span>
                  <span className="block whitespace-nowrap">людьми по одной теме</span>
                </p>
              </div>
            </div>
          </div>
        </div>

        <div className="home-gap-100" />

        <div className="bg-[#FFFAF5] pb-10">
          <div className="layout-12 mx-auto">
            <h2 className="section-title-main home-title-gap flex justify-center text-center md:justify-start md:text-left">
              Всего несколько шагов до живого общения
            </h2>

            <div className="relative space-y-8 md:space-y-0 md:h-[clamp(32.5rem,36.5vw,90rem)]">
              <div className="flex flex-row items-center relative z-10 md:absolute md:left-0 md:top-0">
                <div className="flex-shrink-0 mr-4 md:mr-6 mb-0">
                  <img src={digit1} alt="1" className="w-[clamp(4.5rem,7.29vw,20rem)] h-[clamp(4.5rem,7.29vw,20rem)] object-contain" />
                </div>
                <div className="pt-0 flex flex-col justify-center">
                  <h3 className="text-lg md:text-[clamp(1.5rem,2.08vw,5.25rem)] md:leading-[1] md:tracking-[0.01em] font-tt-norms font-bold text-[#2A2422]">Расскажи о себе</h3>
                  <p className="text-[rgba(26,26,26,0.6)] text-sm md:text-[clamp(1.125rem,1.875vw,4.75rem)] md:leading-[1] md:tracking-[0.06em] font-light">Укажи интересы, хобби и формат общения</p>
                </div>
              </div>

              <div className="hidden md:block absolute left-[clamp(1.75rem,3.02vw,8rem)] top-[clamp(4.5rem,7.29vw,20rem)] z-0">
                <svg width="90" height="140" viewBox="0 0 90 140" fill="none" xmlns="http://www.w3.org/2000/svg">
                  <path d="M4 0V88C8 100 26 120 18 106H86" stroke="#B9B2B2" strokeWidth="8" strokeLinecap="round" strokeLinejoin="round" />
                  <path d="M66 74L80 86L66 98" stroke="#B9B2B2" strokeWidth="12" strokeLinecap="round" strokeLinejoin="round" />
                </svg>
              </div>

              <div className="flex flex-row items-center relative z-10 md:absolute md:left-[clamp(4.875rem,7.81vw,24rem)] md:top-[clamp(5.625rem,9vw,28rem)]">
                <div className="flex-shrink-0 mr-4 md:mr-6 mb-0">
                  <img src={digit2} alt="2" className="w-[clamp(4.5rem,7.29vw,20rem)] h-[clamp(4.5rem,7.29vw,20rem)] object-contain" />
                </div>
                <div className="pt-0 flex flex-col justify-center">
                  <h3 className="text-lg md:text-[clamp(1.5rem,2.08vw,5.25rem)] md:leading-[1] md:tracking-[0.01em] font-tt-norms font-bold text-[#2A2422]">Получи персональные рекомендации</h3>
                  <p className="text-[rgba(26,26,26,0.6)] text-sm md:text-[clamp(1.125rem,1.875vw,4.75rem)] md:leading-[1] md:tracking-[0.06em] font-light">Мы подберём людей, которые тебе реально подходят</p>
                </div>
              </div>

              <div className="hidden md:block absolute left-[clamp(7.375rem,12vw,36rem)] top-[clamp(10rem,16.3vw,50rem)] z-0">
                <svg width="86" height="103" viewBox="0 0 86 103" fill="none" xmlns="http://www.w3.org/2000/svg">
                  <path d="M8 0V62C8 75.2548 18.7452 86 32 86H80" stroke="#B9B2B2" strokeWidth="12" strokeLinecap="round" strokeLinejoin="round" />
                  <path d="M66 74L80 86L66 98" stroke="#B9B2B2" strokeWidth="12" strokeLinecap="round" strokeLinejoin="round" />
                </svg>
              </div>

              <div className="flex flex-row items-center relative z-10 md:absolute md:left-[clamp(9.75rem,15.6vw,48rem)] md:top-[clamp(11.25rem,18vw,55rem)]">
                <div className="flex-shrink-0 mr-4 md:mr-6 mb-0">
                  <img src={digit3} alt="3" className="w-[clamp(4.5rem,7.29vw,20rem)] h-[clamp(4.5rem,7.29vw,20rem)] object-contain" />
                </div>
                <div className="pt-0 flex flex-col justify-center">
                  <h3 className="text-lg md:text-[clamp(1.5rem,2.08vw,5.25rem)] md:leading-[1] md:tracking-[0.01em] font-tt-norms font-bold text-[#2A2422]">Выбери тех, кто откликнулся</h3>
                  <p className="text-[rgba(26,26,26,0.6)] text-sm md:text-[clamp(1.125rem,1.875vw,4.75rem)] md:leading-[1] md:tracking-[0.06em] font-light">Просматривай профили и интересы</p>
                </div>
              </div>

              <div className="hidden md:block absolute left-[clamp(12.375rem,19.8vw,60rem)] top-[clamp(15.75rem,25.3vw,76rem)] z-0">
                <svg width="86" height="103" viewBox="0 0 86 103" fill="none" xmlns="http://www.w3.org/2000/svg">
                  <path d="M8 0V62C8 75.2548 18.7452 86 32 86H80" stroke="#B9B2B2" strokeWidth="12" strokeLinecap="round" strokeLinejoin="round" />
                  <path d="M66 74L80 86L66 98" stroke="#B9B2B2" strokeWidth="12" strokeLinecap="round" strokeLinejoin="round" />
                </svg>
              </div>

              <div className="flex flex-row items-center relative z-10 md:absolute md:left-[clamp(14.625rem,23.4vw,72rem)] md:top-[clamp(16.875rem,27vw,82rem)]">
                <div className="flex-shrink-0 mr-4 md:mr-6 mb-0">
                  <img src={digit4} alt="4" className="w-[clamp(4.5rem,7.29vw,20rem)] h-[clamp(4.5rem,7.29vw,20rem)] object-contain" />
                </div>
                <div className="pt-0 flex flex-col justify-center">
                  <h3 className="text-lg md:text-[clamp(1.5rem,2.08vw,5.25rem)] md:leading-[1] md:tracking-[0.01em] font-tt-norms font-bold text-[#2A2422]">Начни диалог</h3>
                  <p className="text-[rgba(26,26,26,0.6)] text-sm md:text-[clamp(1.125rem,1.875vw,4.75rem)] md:leading-[1] md:tracking-[0.06em] font-light">Пиши первым и находи свою компанию</p>
                </div>
              </div>
            </div>

            <div className="home-steps-cta-gap flex justify-center md:justify-end">
              <form action="/log_in" method="get" className="w-full md:w-auto">
                <button className="bg-[#FF6B35] hover:bg-[#ff7c4d] text-[#FFFAF5] font-tt-norms font-medium rounded-lg shadow-md transition w-full md:w-[clamp(13.75rem,14.6vw,17.5rem)] md:h-[clamp(3.875rem,4vw,4.8125rem)] md:text-[clamp(1.5rem,1.67vw,2rem)] md:leading-[1.4] md:tracking-[0.0125rem] md:flex md:items-center md:justify-center">
                  Начать подбор
                </button>
              </form>
            </div>
          </div>
        </div>
      </main>

      <FAQSection />
      <Footer />
    </div>
  );
}

export default Home;
