import React from 'react';
import './Home.css';
import main_page from './main_page.png'
import Единомышленники from './Единомышленники.png'
import Ежедневное_общение from './Ежедневное_общение.png'
import img1 from './1.png';
import img2 from './2.png';
import img3 from './3.png';
import img4 from './4.png';
import img5 from './5.png';
import Header from '../../components/Header';
import Footer from '../../components/Footer';
import image from './image.png'

function Home() {
  return (
    <div className="home">
      <Header/>
      <main className="main-content">
        <div className="   flex flex-col md:flex-row items-center justify-center min-h-[70vh] bg-[#FFF8F5]  my-8">
  {/* Левая часть: текст и кнопка */}
  <div className=" flex flex-col items-start mr-12">

    <div className="flex  space-x-2">
      <span className="   text-[#FF6B35] text-[44px] items-center flex ">*</span>
      <span className="   text-[#1A1A1A] text-[18px] mt-4 flex font-tt-norms">Найди людей, с которыми хочется общаться</span>
    </div>


    <h1 className="text-xl md:text-3xl font-bold  font-tt-norms text-[#1A1A1A]">
      <span className="text-[#FF6B35] font-bold ">T</span>
      <span className="text-[#1A1A1A] font-bold ">-Interest</span>
       — независимый сервис<br />
      для поиска коллег по интересам,<br />
      общению и совместным активностям
    </h1>
    <p className="text-[#1A1A1A] text-500 ">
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
    <img src={image} alt="Карточка пользователя" className="w-[380px] h-[380px]  rounded-2xl shadow-lg" />
  </div>
</div>

 

 {/* Лента "Когда будет полезно" — горизонтальный скролл */}
  <div className="border-2 border-black w-full overflow-x-auto my-10" style={{ marginLeft: '122px' }}>
  <div className="border-2 border-black flex flex-row gap-8 " >
     {/* Карточка 1 */}
     <div className="border-2 border-black flex-shrink-0 flex flex-col items-center border-2 border-[#FF6B35] rounded-xl bg-white w-[280px] h-[340px] p-6">
       <img src={img1} alt="Ты новичок и не знаешь, с кем общаться" className="h-[220px] w-[220px] object-contain mb-4" />
       <span className="text-center text-[18px] text-[#2A2422] font-tt-norms font-medium">Ты новичок и не знаешь,<br/>с кем общаться</span>
     </div>
     {/* Карточка 2 */}
     <div className="flex-shrink-0 flex flex-col items-center border-2 border-[#FF6B35] rounded-xl bg-white w-[280px] h-[340px] p-6">
       <img src={img2} alt="Хочешь найти людей для спорта, игр или хобби" className="h-[220px] w-[220px] object-contain mb-4" />
       <span className="text-center text-[18px] text-[#2A2422] font-tt-norms font-medium">Хочешь найти людей<br/>для спорта, игр или хобби</span>
     </div>
     {/* Карточка 3 */}
     <div className="flex-shrink-0 flex flex-col items-center border-2 border-[#FF6B35] rounded-xl bg-white w-[280px] h-[340px] p-6">
       <img src={img3} alt="Нужны живые разговоры, а не только рабочие чаты" className="h-[220px] w-[220px] object-contain mb-4" />
       <span className="text-center text-[18px] text-[#2A2422] font-tt-norms font-medium">Нужны живые разговоры,<br/>а не только рабочие чаты</span>
     </div>
     {/* Карточка 4 */}
     <div className="flex-shrink-0 flex flex-col items-center border-2 border-[#FF6B35] rounded-xl bg-white w-[280px] h-[340px] p-6">
       <img src={img4} alt="Ищешь команду для стартапа или хакатона" className="h-[220px] w-[220px] object-contain mb-4" />
       <span className="text-center text-[18px] text-[#2A2422] font-tt-norms font-medium">Ищешь команду для<br/>стартапа или хакатона</span>
     </div>
     {/* Карточка 5 */}
     <div className="flex-shrink-0 flex flex-col items-center border-2 border-[#FF6B35] rounded-xl bg-white w-[280px] h-[340px] p-6">
       <img src={img5} alt="Хочешь расширить круг общения без неловкости" className="h-[220px] w-[220px] object-contain mb-4" />
       <span className="text-center text-[18px] text-[#2A2422] font-tt-norms font-medium">Хочешь расширить круг<br/>общения без неловкости</span>
     </div>
   </div>
 </div>













        <div className="flex flex-col items-center pt-10 space-y-2">
          <div className="flex items-center justify-center h-[35px] w-[20%]">
            <p className="content-center text-[#FF6B35] text-[35px] font-tt-norms font-bold">Т</p>
            <p className="content-center text-[#2A2422] text-[35px] font-tt-norms font-bold">-Interest</p>
          </div>
          <div className="flex items-center justify-center h-[48px] w-[65%] text-center">
            <p className="content-center text-[#1A1A1A] text-[18px] font-tt-norms font-normal">
              Приложение, с помощью которого сотрудники Т-банк могут искать себе коллег по интересам, общаться и заводить новые знакомства
            </p>
          </div>
          <form action="/log_in" method="get">
            <button type="submit" className="flex justify-center items-center h-[50px] w-[150px] bg-[#FF6B35] rounded-[0.5vw] hover:bg-[#FF7C4D] transition">
              <span className="text-[#FFFFFF] text-[15px] font-tt-norms font-medium">Заполнить анкету</span>
            </button>
          </form>
        </div>
        <div className="h-[25%]">
          <img src={main_page} className="App-logo" alt="logo" />
        </div>


      <div className="flex flex-col items-center justify-center pt-10 space-y-5">
        <div className="flex flex-col items-center h-[48px] w-[28%]">
          <p className="text-[#2A2422] text-[35px] font-tt-norms font-bold">Что тебя ждет</p>
        </div>
      </div>

        <div className="flex flex-col items-center justify-center pt-5">
          <div className="flex flex-row items-center justify-center space-x-7 h-[170px] w-[62%] mx-auto">
            <div className="flex flex-col border-2 border-[#FF6B35] h-[170px] w-[38%] rounded-[0.5vw] bg-white">
              <p className="text-[#2A2422] text-[22px] font-tt-norms font-bold pt-8 pl-6">Новые знакомства</p>
              <p className="text-[#1A1A1A] text-[15px] font-highway font-highway-light pl-6 mr-9">Выбирай человека по интересам и знакомься с ним</p>
            </div>
            <div className="flex flex-row border-2 border-[#FF6B35] h-[170px] w-[62%] rounded-[0.5vw] overflow-hidden bg-white">
              <div className="flex flex-col">
                <p className="text-[#2A2422] text-[22px] font-tt-norms font-bold pt-8 pl-6">Ежедневное общение</p>
                <p className="text-[#1A1A1A] text-[15px] font-highway font-highway-light pl-6">Задавай вопросы и рассказывай о себе понравившимся людям в режиме реального времени</p>
              </div>
              <div className="flex items-center justify-center h-full">
                <img src={Ежедневное_общение} className="h-full w-auto object-contain max-w-[200px]" alt="Ежедневное общение" />
              </div>
            </div>
          </div>
        </div>
        
        <div className="flex flex-col items-center justify-center pt-5">
          <div className="flex flex-row items-center justify-center space-x-7 h-[170px] w-[62%] mx-auto">
            <div className="flex flex-row border-2 border-[#FF6B35] h-[170px] w-[62%] rounded-[0.5vw] overflow-hidden bg-white">
              <div className="flex flex-col">
                <p className="text-[#2A2422] text-[22px] font-tt-norms font-bold pt-8 pl-6">Единомышленники</p>
                <p className="text-[#1A1A1A] text-[15px] font-highway font-highway-light pl-6">Создавай клубы по интересам, чтобы весело проводить время</p>
              </div>
              <div className="flex items-center justify-center h-full">
                <img src={Единомышленники} className="h-full w-auto object-contain max-w-[200px]" alt="Единомышленники" />
              </div>
            </div>
            <div className="flex flex-col border-2 border-[#FF6B35] h-[170px] w-[38%] rounded-[0.5vw] bg-white">
              <p className="text-[#2A2422] text-[22px] font-tt-norms font-bold pt-8 pl-6">Групповые чаты</p>
              <p className="text-[#1A1A1A] text-[15px] font-highway font-highway-light pl-6 mr-4">Обсуждай увлекательные темы вместе с товарищами по интересам</p>
            </div>
          </div>
        </div>


      {/* Horizontal scroll strip of five cards */}


      <div className="flex flex-col items-center justify-center pt-10 space-y-5">
        <div className="flex flex-col items-center h-[48px] w-[35%]">
          <p className="text-[#2A2422] text-[35px] font-tt-norms font-bold">Всего несколько шагов</p>
        </div>
      </div>


      <div className="grid place-items-center min-h-screen">
        <div className="flex flex-row items-center mt-8 gap-8 h-[623px] w-[830px]">
          <div className="flex flex-col items-center justify-center gap-5 h-[623px] w-[70px]">
            {[1, 2, 3, 4].map((num, idx) => (
              <React.Fragment key={num}>
                <div className="flex items-center justify-center h-[70px] w-[70px] bg-[#FF6B35] rounded-[0.5vw]">
                  <p className="content-center text-[#2A2422] text-[32px] font-tt-norms font-bold">{num}</p>
                </div>
                {idx !== 3 && <div className="w-[1px] h-[60px] bg-[#1A1A1A80]"></div>}
              </React.Fragment>
            ))}
          </div>
          <div className="flex flex-col items-center justify-center gap-14 h-[623px] w-[720px]">
            <div className="flex flex-row items-center border-2 border-[#FF6B35] h-[114px] w-[720px] rounded-[0.5vw] overflow-hidden bg-white">
              <div className="flex flex-col">
                <p className="content-center text-[#2A2422] text-[25px] font-tt-norms font-bold ml-10">Заполни анкету</p>
                <p className="content-center clear-left text-[#2A2422] text-[20px] font-highway font-highway-light ml-10">Отправь анкету, нажав на кнопку снизу</p>
              </div>
            </div>
            <div className="flex flex-row items-center border-2 border-[#FF6B35] h-[114px] w-[720px] rounded-[0.5vw] overflow-hidden bg-white">
              <div className="flex flex-col">
                <p className="content-center text-[#2A2422] text-[25px] font-tt-norms font-bold ml-10">Добавь подробности</p>
                <p className="content-center clear-left text-[#2A2422] text-[20px] font-highway font-highway-light ml-10">Заполни дополнительную информацию о себе в личном кабинете</p>
              </div>
            </div>
            <div className="flex flex-row items-center border-2 border-[#FF6B35] h-[114px] w-[720px] rounded-[0.5vw] overflow-hidden bg-white">
              <div className="flex flex-col">
                <p className="content-center text-[#2A2422] text-[25px] font-tt-norms font-bold ml-10">Найди человека по душе</p>
                <p className="content-center clear-left text-[#2A2422] text-[20px] font-highway font-highway-light ml-10">Выбери из десятков людей того, кто нравится именно тебе</p>
              </div>
            </div>
            <div className="flex flex-row items-center border-2 border-[#FF6B35] h-[114px] w-[720px] rounded-[0.5vw] overflow-hidden bg-white">
              <div className="flex flex-col">
                <p className="content-center text-[#2A2422] text-[25px] font-tt-norms font-bold ml-10">Начни общение</p>
                <p className="content-center clear-left text-[#2A2422] text-[20px] font-highway font-highway-light ml-10">Пиши понравившемуся человеку, создавай чаты</p>
              </div>
            </div>
          </div>
        </div>
      </div>
      <div className="grid place-items-center">
        <form action="/log_in" method="get">
          <button type="submit" className="flex mt-8 justify-center items-center h-[65px] w-[218px] bg-[#FF6B35] rounded-[0.5vw] hover:bg-[#FF7C4D] transition">
            <span className="text-[#FFFFFF] text-[20px] font-tt-norms font-medium">Заполнить анкету</span>
          </button>
        </form>
      </div>
      </main>
      <Footer/>
    </div>
  );
}

export default Home;

