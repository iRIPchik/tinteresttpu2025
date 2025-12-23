import React, { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import './Registrations.css';
import Header from '../../components/Header';
import Footer from '../../components/Footer';
import Google from './google.png'
import Tg from './tg.png'
import Vk from './vk.png'
import Yandex from './yandex.png'
import Header_Reg from '../../components/Header_Reg';

function Log_in() {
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

  const handleChange = (e) => {
    const { name, value } = e.target;
    // Для nickname добавляем @, если его нет
    if (name === 'nickname') {
      let newValue = value;
      if (newValue.length > 0 && !newValue.startsWith('@')) {
        newValue = '@' + newValue.replace(/^@+/, '');
      }
      setFormData(prev => ({
        ...prev,
        [name]: newValue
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
      let nickname = formData.nickname;
      if (nickname.length > 0 && !nickname.startsWith('@')) {
        nickname = '@' + nickname.replace(/^@+/, '');
      }
      const response = await fetch('http://127.0.0.1:7031/api/Account/register', {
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
          nickname: nickname
        })
      });

      if (!response.ok) {
        const errorData = await response.text();
        throw new Error(errorData || 'Ошибка регистрации');
      }

      alert('Регистрация успешна! Проверьте email для подтверждения.');
      // Сохраняем данные в localStorage для отображения в личном кабинете
      try {
        localStorage.setItem('firstName', formData.firstName || '');
        localStorage.setItem('lastName', formData.lastName || '');
        // username в профиле ожидается без @
        const uname = formData.nickname ? formData.nickname.replace(/^@+/, '') : '';
        localStorage.setItem('username', uname);
        localStorage.setItem('email', formData.email || '');
      } catch (e) {
        console.warn('Failed to write registration data to localStorage', e);
      }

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
    <div className="log_in">
      <Header_Reg/>
      <main className="main-content">
  <div class="flex items-center justify-center pt-16">
    <div class='flex items-center justify-center h-[48px] w-[20%]'>
      <p className='content-center text-[#2A2422] text-[50px] font-tt-norms font-bold'>
        Регистрация
      </p>
    </div>
  </div>

  <div className="flex min-h-full flex-col justify-center px-6 py-10 lg:px-8">
    <div className="mt-4 sm:mx-auto sm:w-full sm:max-w-sm">
      <form onSubmit={handleSubmit} className="space-y-6">
        
        {/* Первая строка: Имя и Фамилия */}
        <div className="grid grid-cols-2 gap-4">
          <div>
            <label htmlFor="firstName" className="block text-[#1A1A1A] text-[18px] font-highway font-highway-medium">
              Имя
            </label>
            <div className="mt-2">
              <input
                id="firstName"
                name="firstName"
                type="text"
                required
                autoComplete="given-name"
                placeholder="введите имя"
                value={formData.firstName}
                onChange={handleChange}
                className="block w-full h-[50px] border border-[#BDBDBD] rounded-md bg-white px-3 py-2 text-base outline-1 -outline-offset-1 outline-gray-300 
                  placeholder:text-[#1A1A1A80] placeholder:text-[16px] placeholder:flex placeholder:items-center"
              />
            </div>
          </div>
          
          <div>
            <label htmlFor="lastName" className="block text-[#1A1A1A] text-[18px] font-highway font-highway-medium">
              Фамилия
            </label>
            <div className="mt-2">
              <input
                id="lastName"
                name="lastName"
                type="text"
                required
                autoComplete="family-name"
                placeholder="введите фамилию"
                value={formData.lastName}
                onChange={handleChange}
                className="block w-full h-[50px] border border-[#BDBDBD] rounded-md bg-white px-3 py-2 text-base outline-1 -outline-offset-1 outline-gray-300 
                  placeholder:text-[#1A1A1A80] placeholder:text-[16px] placeholder:flex placeholder:items-center"
              />
            </div>
          </div>
        </div>

        {/* Вторая строка: Никнейм и Email */}
        <div className="grid grid-cols-2 gap-4">
          <div>
            <label htmlFor="nickname" className="block text-[#1A1A1A] text-[18px] font-highway font-highway-medium">
              Никнейм
            </label>
            <div className="mt-2">
              <input
                id="nickname"
                name="nickname"
                type="text"
                required
                autoComplete="username"
                placeholder="введите никнейм"
                value={formData.nickname}
                onChange={handleChange}
                className="block w-full h-[50px] border border-[#BDBDBD] rounded-md bg-white px-3 py-2 text-base outline-1 -outline-offset-1 outline-gray-300 
                  placeholder:text-[#1A1A1A80] placeholder:text-[16px] placeholder:flex placeholder:items-center"
              />
            </div>
          </div>
          
          <div>
            <label htmlFor="email" className="block text-[#1A1A1A] text-[18px] font-highway font-highway-medium">
              Email
            </label>
            <div className="mt-2">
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
                  placeholder:text-[#1A1A1A80] placeholder:text-[16px] placeholder:flex placeholder:items-center"
              />
            </div>
          </div>
        </div>

        {/* Пароль */}
        <div>
          <div className="flex items-center justify-between">
            <label htmlFor="password" className="block text-[#1A1A1A] text-[18px] font-highway font-highway-medium">
              Пароль
            </label>
            <div className="text-sm">
              <a href="#" className="text-[#1A1A1ACC] text-[12px] font-highway font-highway-regular">
                Минимальная длина 8 символов
              </a>
            </div>
          </div>
          <div className="mt-2">
            <input
              id="password"
              name="password"
              type="password"
              required
              autoComplete="new-password"
              placeholder="введите свой пароль"
              value={formData.password}
              onChange={handleChange}
              className="block content-center justify-center w-full border border-[#BDBDBD] rounded-md bg-white px-3 py-3 text-base  
                outline-1 -outline-offset-1 outline-gray-300 
                placeholder:text-[#1A1A1A80] placeholder:text-[16px]"
            />
          </div>
        </div>

        {/* Подтверждение пароля */}
        <div>
          <div className="flex items-center justify-between">
            <label htmlFor="confirmPassword" className="block text-[#1A1A1A] text-[18px] font-highway font-highway-medium">
              Повторите пароль
            </label>
          </div>
          <div className="mt-2">
            <input
              id="confirmPassword"
              name="confirmPassword"
              type="password"
              required
              autoComplete="new-password"
              placeholder="повторите пароль"
              value={formData.confirmPassword}
              onChange={handleChange}
              className="block content-center justify-center w-full border border-[#BDBDBD] rounded-md bg-white px-3 py-3 text-base  
                outline-1 -outline-offset-1 outline-gray-300 
                placeholder:text-[#1A1A1A80] placeholder:text-[16px]"
            />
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
            className="flex w-full justify-center rounded-md bg-[#FF6B35] px-3 py-1.5 text-[24px] font-highway font-highway-medium text-white shadow-xs hover:bg-[#FF6B35] focus-visible:outline-2 focus-visible:outline-offset-2"
          >
            Зарегистрироваться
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
            Уже есть аккаунт?{' '}
            <a href="/log_in" className=" text-[#FF6B35] text-[20px] font-highway font-highway-bold">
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