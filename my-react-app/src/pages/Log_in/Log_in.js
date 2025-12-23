import React, { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import './Log_in.css';
import { primeFeedData } from '../../utils/feedPrefetch';
import Header_Log_in from '../../components/Header_Log_in';
import Footer from '../../components/Footer';
import Google from './google.png'
import Tg from './tg.png'
import Vk from './vk.png'
import Yandex from './yandex.png'


function Log_in() {
  const navigate = useNavigate();
  const [formData, setFormData] = useState({
    email: '',
    password: ''
  });
  const [error, setError] = useState('');

  const handleChange = (e) => {
    const { name, value } = e.target;
    setFormData(prev => ({
      ...prev,
      [name]: value
    }));
  };

  const handleLogin = async (e) => {
    e.preventDefault();
    setError('');

    try {
      const response = await fetch('http://127.0.0.1:7031/api/Account/login', {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json'
        },
        body: JSON.stringify(formData)
      });

      if (!response.ok) {
        const errorText = await response.text();
        // Если сервер вернул "Email не подтверждён" (или похожий текст), показываем его
        // Если просто 401 Unauthorized, пишем "Неверный email или пароль"
        if (response.status === 400 && errorText.includes("Email не подтверждён")) {
           throw new Error("Ваш email не подтвержден. Пожалуйста, проверьте почту.");
        } else if (response.status === 401) {
           throw new Error("Неверный email или пароль");
        } else {
           throw new Error(errorText || 'Ошибка входа');
        }
      }

      const data = await response.json();
      // Сохраняем токен и данные пользователя
      localStorage.setItem('token', data.token);
      localStorage.setItem('user', JSON.stringify(data));

      primeFeedData();
      
      navigate('/profile');

    } catch (err) {
      console.error('Login error:', err);
      if (err.message === 'Failed to fetch') {
        setError('Ошибка соединения с сервером. Убедитесь, что API запущен.');
      } else {
        setError(err.message);
      }
    }
  };

  return (
    <div className="log_in">
      <Header_Log_in/>
      <main className="main-content">
        <div class="flex items-center justify-center pt-16  ">
          <div class='flex items-center justify-center  h-[48px] w-[20%] '>
            <p className='content-center text-[#2A2422] text-[50px] font-tt-norms font-bold'>
              Вход
            </p>
          </div>
        </div>

      <div className="flex min-h-full flex-col justify-center px-6 py-10 lg:px-8">

        <div className="mt-4 sm:mx-auto sm:w-full sm:max-w-sm">
          <form onSubmit={handleLogin} className="space-y-6">


             <div>
              <label htmlFor="email" className="block text-[#1A1A1A] text-[18px] font-highway font-highway-medium">
                Email 
              </label>
              <div className="mt-2 ">
                <input
                  id="email"
                  name="email"
                  type="email"
                  required
                  autoComplete="email"
                  placeholder="admin@gmail.com"
                  value={formData.email}
                  onChange={handleChange}
                  className="block w-full h-[50px] border border-[#BDBDBD] rounded-md bg-white px-3 py-2 text-base outline-1 -outline-offset-1 outline-gray-300 
  placeholder:text-[#1A1A1A80] placeholder:text-[16px] placeholder:flex  placeholder:items-center "
/>
              </div>
            </div> 

            <div>
              <div className="flex items-center justify-between">
                <label htmlFor="password" className="block text-[#1A1A1A] text-[18px] font-highway font-highway-medium">
                  Пароль
                </label>
                <div className="text-sm">
                  <a href="#" className="text-[#FF6B35] text-[16px] font-highway font-highway-medium">
                    Забыли пароль ?
                  </a>
                </div>
              </div>
              <div className="mt-2">
                <input
                  id="password"
                  name="password"
                  type="password"
                  required
                  autoComplete="current-password"
                  placeholder="введите свой пароль"
                  value={formData.password}
                  onChange={handleChange}
                  className="block content-center justify-center  w-full border border-[#BDBDBD] rounded-md bg-white px-3 py-3 text-base  
                  outline-1 -outline-offset-1 outline-gray-300 
                  placeholder:text-[#1A1A1A80]  placeholder:text-[16px] "
                />
              </div>
            </div>

            {error && (
              <div className="text-red-500 text-sm text-center">
                {error}
              </div>
            )}

            <div className="mt-6">
                <button
                    type="submit"
                    className="flex w-full justify-center rounded-md bg-[#FF6B35] px-3 py-1.5 text-[24px] font-highway font-highway-medium text-white shadow-xs hover:bg-[#FF6B35] focus-visible:outline-2 focus-visible:outline-offset-2 "
                >
                    <span>
                        Войти
                    </span>
                </button>
            </div>
           
       
          </form>

        <div class="flex items-center justify-center gap-6  my-8">
            <div class='w-[32px] h-[1px] bg-[#1A1A1A80]'></div>
                <p class="text-center text-[#1A1A1A80] text-[20px] font-highway font-highway-regular whitespace-nowrap">
                 Продолжить с помощью
                 </p>
            <div class='w-[32px] h-[1px] bg-[#1A1A1A80]'></div>
        </div>

       <div class='flex flex-row items-center justify-center gap-20 '>
        <img 
                src={Google} 
                class="  w-[25px]  h-[25px] max-w-[230px]"
                alt="Google"
              />
        <img 
                src={Yandex} 
                class=" w-[25px]  h-[25px] max-w-[230px]"
                alt="Yandex"
              />
        <img 
                src={Tg} 
                class=" w-[25px]  h-[25px] max-w-[230px]"
                alt="Тг"
              />
        <img 
                src={Vk} 
                class=" w-[25px]  h-[25px] max-w-[230px]"
                alt="Vk"
              />

        </div>





          <p className="mt-10 text-center text-[20px] font-highway font-highway-regular">
            Ещё нет аккаунта?{' '}
            <a href="/registrations" className=" text-[#FF6B35] text-[20px] font-highway font-highway-bold">
              Зарегистрироваться
            </a>
          </p>
        </div>
      </div>

      </main>
      <Footer/>
    </div>
  );
}



export default Log_in;