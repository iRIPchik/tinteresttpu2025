import React, { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import Header from '../../components/Header';
import Footer from '../../components/Footer';
import Google from './google.png'
import Tg from './tg.png'
import Vk from './vk.png'
import Yandex from './yandex.png'
import Header_Reg from '../../components/Header_Reg';
import { API_BASE } from '../../config';

function Log_in() {
  const normalizeNicknameBody = (value) => {
    return value.replace(/[^a-zA-Z0-9_.-]/g, '');
  };
  const navigate = useNavigate();
  const [formData, setFormData] = useState({
    firstName: '',
    lastName: '',
    nickname: '',
    email: '',
    password: '',
    confirmPassword: ''
  });
  const [error, setError] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  const [showConfirmPassword, setShowConfirmPassword] = useState(false);

  const handleChange = (e) => {
    const { name, value } = e.target;
    // Для nickname добавляем @, если его нет
    if (name === 'nickname') {
      setFormData(prev => ({
        ...prev,
        [name]: normalizeNicknameBody(value)
      }));
    } else {
      setFormData(prev => ({
        ...prev,
        [name]: value
      }));
    }
  };

  const handleSubmit = async (e) => {
    e.preventDefault();
    setError('');

    if (formData.password !== formData.confirmPassword) {
      setError('Пароли не совпадают');
      return;
    }

    try {
      // Гарантируем, что nickname начинается с @
      const nicknameBody = normalizeNicknameBody(formData.nickname);
      if (!nicknameBody) {
        setError('Никнейм обязателен');
        return;
      }

      const response = await fetch(`${API_BASE}/api/Account/register`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json'
        },
        body: JSON.stringify({
          email: formData.email,
          password: formData.password,
          confirmPassword: formData.confirmPassword,
          firstName: formData.firstName,
          lastName: formData.lastName,
          // Send nickname without '@' (UI already shows it); backend normalizes to '@nickname'.
          nickname: nicknameBody
        })
      });

      if (!response.ok) {
        const errorData = await response.text();
        throw new Error(errorData || 'Ошибка регистрации');
      }

      alert('Регистрация успешна! Проверьте email для подтверждения.');
      
      navigate('/log_in');

    } catch (err) {
      console.error('Registration error:', err);
      if (err.message === 'Failed to fetch') {
        setError('Ошибка соединения с сервером. Убедитесь, что API запущен.');
      } else {
        setError(err.message);
      }
    }
  };

  return (
    <div className="log_in min-h-screen flex flex-col">
      <Header_Reg/>
      <main className="main-content flex-grow">
  <div className="flex items-center justify-center pt-8 md:pt-4">
    <div className='flex items-center justify-center h-[48px] w-full md:w-[20%]'>
      <p className='content-center text-[#2A2422] text-3xl md:text-[38px] font-tt-norms font-bold'>
        Регистрация
      </p>
    </div>
  </div>

  <div className="flex min-h-full flex-col justify-center px-4 md:px-6 py-0 lg:px-8">
    <div className="w-full justify-center mx-auto max-w-[400px] md:max-w-sm">
      <form onSubmit={handleSubmit} className="mt-4 md:mt-2 space-y-4 md:space-y-3">
        
        {/* Первая строка: Имя и Фамилия */}
        <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
          <div>
            <label htmlFor="firstName" className="block text-[#1A1A1A] text-[16px] font-tt-norms font-medium mb-1 md:mb-0">
              Имя
            </label>
            <div className="">
              <input
                id="firstName"
                name="firstName"
                type="text"
                required
                autoComplete="given-name"
                placeholder="введите имя"
                value={formData.firstName}
                onChange={handleChange}
                className="block w-full h-[46px] border border-[#BDBDBD] rounded-md bg-white px-3 py-2 outline-none focus:outline-none
                  placeholder:text-[#1A1A1A80] placeholder:text-[16px] placeholder:flex placeholder:items-center"
              />
            </div>
          </div>
          
          <div>
            <label htmlFor="lastName" className="block text-[#1A1A1A] text-[16px] font-tt-norms font-medium mb-1 md:mb-0">
              Фамилия
            </label>
            <div className="">
              <input
                id="lastName"
                name="lastName"
                type="text"
                required
                autoComplete="family-name"
                placeholder="введите фамилию"
                value={formData.lastName}
                onChange={handleChange}
                className="block w-full h-[46px] border border-[#BDBDBD] rounded-md bg-white px-3 py-2 outline-none focus:outline-none
                  placeholder:text-[#1A1A1A80] placeholder:text-[16px] placeholder:flex placeholder:items-center"
              />
            </div>
          </div>
        </div>

        {/* Вторая строка: Никнейм и Email */}
        <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
          <div>
            <label htmlFor="nickname" className="block text-[#1A1A1A] text-[16px] font-tt-norms font-medium mb-1 md:mb-0">
              Никнейм
            </label>
            <div className="relative">
              <span className="absolute inset-y-0 left-2.5 flex items-center text-[#1A1A1A80] pointer-events-none">
                @
              </span>
              <input
                id="nickname"
                name="nickname"
                type="text"
                required
                autoComplete="username"
                placeholder="nickname"
                value={formData.nickname}
                onChange={handleChange}
                className="block w-full h-[46px] border border-[#BDBDBD] rounded-md bg-white pl-6 pr-3 py-2 outline-none focus:outline-none
                  placeholder:text-[#1A1A1A80] placeholder:text-[16px] placeholder:flex placeholder:items-center"
              />
            </div>
          </div>
          
          <div>
            <label htmlFor="email" className="block text-[#1A1A1A] text-[16px] font-tt-norms font-medium mb-1 md:mb-0">
              Email
            </label>
            <div className="">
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
                  placeholder:text-[#1A1A1A80] placeholder:text-[16px] placeholder:flex placeholder:items-center"
              />
            </div>
          </div>
        </div>

        {/* Пароль */}
        <div>
          <div className="flex items-center justify-between mb-2">
            <label htmlFor="password" className="block text-[#1A1A1A] text-[16px] font-tt-norms font-medium">
              Пароль
            </label>
            <div className="text-sm">
              <span className="text-[#1A1A1ACC] text-[12px] font-tt-norms font-regular">
                Минимальная длина 8 символов
              </span>
            </div>
          </div>
          <div className=" relative">
            <input
              id="password"
              name="password"
              type={showPassword ? "text" : "password"}
              required
              autoComplete="new-password"
              placeholder="введите свой пароль"
              value={formData.password}
              onChange={handleChange}
              className="block content-center justify-center w-full h-[46px] border border-[#BDBDBD] rounded-md bg-white px-3 text-base  
                outline-none focus:outline-none 
                placeholder:text-[#1A1A1A80] placeholder:text-[16px] pr-10"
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

        {/* Подтверждение пароля */}
        <div>
          <div className="flex items-center justify-between mb-2">
            <label htmlFor="confirmPassword" className="block text-[#1A1A1A] text-[16px] font-tt-norms font-medium">
              Повторите пароль
            </label>
          </div>
          <div className="relative">
            <input
              id="confirmPassword"
              name="confirmPassword"
              type={showConfirmPassword ? "text" : "password"}
              required
              autoComplete="new-password"
              placeholder="введите придуманный пароль"
              value={formData.confirmPassword}
              onChange={handleChange}
              className="block content-center justify-center w-full h-[46px] border border-[#BDBDBD] rounded-md bg-white px-3 text-base  
                outline-none focus:outline-none 
                placeholder:text-[#1A1A1A80] placeholder:text-[16px] pr-10"
            />
            <button
                  type="button"
                  onClick={() => setShowConfirmPassword(!showConfirmPassword)}
                  className="absolute inset-y-0 right-0 flex items-center pr-4 text-[#1A1A1A80] hover:text-[#FF6B35]"
                >
                  {showConfirmPassword ? (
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

        {/* Кнопка регистрации */}
        <div>
          <button
            type="submit"
            className="flex w-full justify-center rounded-md 
            bg-[#FF6B35] px-3 py-2 text-[18px] font-tt-norms 
            font-medium text-white shadow-xs hover:bg-[#FF6B35] 
            focus-visible:outline-2 focus-visible:outline-offset-2"
          >
            Зарегистрироваться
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
            Уже есть аккаунт?{' '}
            <a href="/log_in" className=" text-[#FF6B35] text-sm md:text-[18px] font-tt-norms font-bold">
               Войти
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
