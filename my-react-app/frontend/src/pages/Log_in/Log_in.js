import React, { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { primeFeedData } from '../../utils/feedPrefetch';
import Header_Log_in from '../../components/Header_Log_in';
import Footer from '../../components/Footer';
import Google from './google.png'
import Tg from './tg.png'
import Vk from './vk.png'
import Yandex from './yandex.png'
import { API_BASE } from '../../config';


function Log_in() {
  const navigate = useNavigate();
  const [formData, setFormData] = useState({
    email: '',
    password: ''
  });
  const [error, setError] = useState('');
  const [showPassword, setShowPassword] = useState(false);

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
      const response = await fetch(`${API_BASE}/api/Account/login`, {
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
    <div className="log_in min-h-screen flex flex-col">
      <Header_Log_in/>
      <main className="main-content flex-grow">
        <div className="flex items-center justify-center pt-8 md:pt-4">
          <div className='flex items-center justify-center h-[48px] w-full md:w-[20%]'>
            <p className='content-center text-[#2A2422] text-3xl md:text-[38px] font-tt-norms font-bold'>
              Вход
            </p>
          </div>
        </div>

      <div className="flex min-h-full flex-col justify-center px-4 md:px-6 py-0 lg:px-8">

        <div className="mt-4 md:mt-2 justify-center w-full mx-auto max-w-[400px] md:max-w-sm">
          <form onSubmit={handleLogin} className="space-y-4 md:space-y-3">

             <div>
              <label htmlFor="email" className="block text-[#1A1A1A] text-[16px] font-tt-norms font-medium mb-2">
                Email 
              </label>
              <div className=" ">
                <input
                  id="email"
                  name="email"
                  type="email"
                  required
                  autoComplete="email"
                  placeholder="admin@gmail.com"
                  value={formData.email}
                  onChange={handleChange}
                  className="block w-full h-[46px] border border-[#BDBDBD] rounded-md bg-white px-3 py-2 outline-none focus:outline-none
  placeholder:text-[#1A1A1A80] placeholder:text-[16px] placeholder:flex  placeholder:items-center "
/>
              </div>
            </div> 

            <div>
              <div className="flex items-center justify-between mb-2">
                <label htmlFor="password" className="block text-[#1A1A1A] text-[16px] font-tt-norms font-medium">
                  Пароль
                </label>
                <div className="text-sm">
                  <a href="#" className="text-[#FF6B35] text-[14px] font-tt-norms font-medium">
                    Забыли пароль ?
                  </a>
                </div>
              </div>
              <div className="relative">
                <input
                  id="password"
                  name="password"
                  type={showPassword ? "text" : "password"}
                  required
                  autoComplete="current-password"
                  placeholder="введите свой пароль"
                  value={formData.password}
                  onChange={handleChange}
                  className="block w-full h-[46px] border border-[#BDBDBD] rounded-md bg-white px-3 text-base  
                  outline-none focus:outline-none 
                  placeholder:text-[#1A1A1A80]  placeholder:text-[16px] pr-10"
                />
                <button
                  type="button"
                  onClick={() => setShowPassword(!showPassword)}
                  className="absolute inset-y-0 right-0 flex items-center pr-4 text-[#1A1A1A80] hover:text-[#FF6B35]"
                >
                  {showPassword ? (
                    <svg width="18" height="18" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg">
                      <path d="M1 12s4-8 11-8 11 8 11 8-4 8-11 8-11-8-11-8z" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"/>
                      <circle cx="12" cy="12" r="3" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"/>
                    </svg>
                  ) : (
                    <svg width="18" height="18" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg">
                      <path d="M17.94 17.94A10.07 10.07 0 0112 20c-7 0-11-8-11-8a18.45 18.45 0 015.06-5.94M9.9 4.24A9.12 9.12 0 0112 4c7 0 11 8 11 8a18.5 18.5 0 01-2.16 3.19m-6.72-1.07a3 3 0 11-4.24-4.24M1 1l22 22" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"/>
                    </svg>
                  )}
                </button>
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
                    className="flex w-full justify-center items-center rounded-md bg-[#FF6B35] px-3 py-2 text-[18px] font-tt-norms font-medium text-white shadow-xs hover:bg-[#FF6B35] focus-visible:outline-2 focus-visible:outline-offset-2 "
                >
                    <span>
                        Войти
                    </span>
                </button>
            </div>
           
       
          </form>

       <div className="flex items-center justify-center gap-4 md:gap-6 my-6 md:my-4 w-full">
            <div className='w-[32px] md:w-[60px] h-[1px] bg-[#1A1A1A80]'></div>
                <p className="text-center text-[#1A1A1A80] text-sm md:text-[18px] font-tt-norms font-normal whitespace-nowrap">
                 Продолжить с помощью
                 </p>
            <div className='w-[32px] md:w-[60px] h-[1px] bg-[#1A1A1A80]'></div>
        </div>

       <div className='flex flex-row items-center justify-center gap-3 mt-2 w-full'>
          <button type="button" className='flex items-center justify-center w-full h-[46px] bg-white border border-[#E0E0E0] rounded-xl hover:shadow-sm transition-all'>
             <img src={Google} className="w-[24px] h-[24px]" alt="Google" />
          </button>
          <button type="button" className='flex items-center justify-center w-full h-[46px] bg-white border border-[#E0E0E0] rounded-xl hover:shadow-sm transition-all'>
             <img src={Yandex} className="w-[24px] h-[24px]" alt="Yandex" />
          </button>
          <button type="button" className='flex items-center justify-center w-full h-[46px] bg-white border border-[#E0E0E0] rounded-xl hover:shadow-sm transition-all'>
             <img src={Tg} className="w-[24px] h-[24px]" alt="Telegram" />
          </button>
          <button type="button" className='flex items-center justify-center w-full h-[46px] bg-white border border-[#E0E0E0] rounded-xl hover:shadow-sm transition-all'>
             <img src={Vk} className="w-[24px] h-[24px]" alt="VK" />
          </button>
       </div>
          <p className="mt-8 mb-8 text-center text-sm md:text-[18px] font-tt-norms font-normal text-[#9E9E9E]">
            Ещё нет аккаунта?{' '}
            <a href="/registrations" className=" text-[#FF6B35] text-sm md:text-[18px] font-tt-norms font-bold">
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