import React, { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { primeFeedData } from '../../utils/feedPrefetch';
import Footer from '../../components/Footer';
import PasswordVisibilityIcon from '../../components/PasswordVisibilityIcon';
import { API_BASE } from '../../config';
import './Log_in.css';

const SHOW_AUTH_HEADER = true;
const SHOW_AUTH_FOOTER = true;

function Log_in() {
  const navigate = useNavigate();
  const [formData, setFormData] = useState({
    email: '',
    password: ''
  });
  const [error, setError] = useState('');
  const [showPassword, setShowPassword] = useState(false);

  const handleChange = (event) => {
    const { name, value } = event.target;
    setFormData((prev) => ({
      ...prev,
      [name]: value
    }));
  };

  const handleLogin = async (event) => {
    event.preventDefault();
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
        if (response.status === 400 && errorText.includes('Email не подтверждён')) {
          throw new Error('Ваш email не подтвержден. Пожалуйста, проверьте почту.');
        } else if (response.status === 401) {
          throw new Error('Неверный email или пароль');
        } else {
          throw new Error(errorText || 'Ошибка входа');
        }
      }

      const data = await response.json();
      localStorage.setItem('token', data.token);
      localStorage.setItem('user', JSON.stringify(data));

      primeFeedData();
      
      if (!data.isOnboardingCompleted) {
        navigate('/new-questionnaire', { replace: true });
      } else {
        navigate('/profile', { replace: true });
      }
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
    <div className={`log_in min-h-screen flex flex-col${!SHOW_AUTH_HEADER && !SHOW_AUTH_FOOTER ? ' log_in--body-only' : ''}`}>
      <main className="log_in__main">
        <h1 className="log_in__title">Вход</h1>

        <div className="log_in__form-wrap">
          <form onSubmit={handleLogin} className="log_in__form" noValidate>
            <div>
              <label htmlFor="email" className="log_in__label">Email</label>
              <input
                id="email"
                name="email"
                type="email"
                required
                autoComplete="email"
                placeholder="admin@gmail.com"
                value={formData.email}
                onChange={handleChange}
                className="log_in__input"
              />
            </div>

            <div>
              <div className="log_in__password-head">
                <label htmlFor="password" className="log_in__label">Пароль</label>
                <a href="/reset-password" className="log_in__link">Забыли пароль?</a>
              </div>

              <div className="log_in__field">
                <input
                  id="password"
                  name="password"
                  type={showPassword ? 'text' : 'password'}
                  required
                  autoComplete="current-password"
                  placeholder="введите свой пароль"
                  value={formData.password}
                  onChange={handleChange}
                  className="log_in__input log_in__input--password"
                />
                <button
                  type="button"
                  onClick={() => setShowPassword(!showPassword)}
                  className="log_in__toggle-pass"
                  aria-label={showPassword ? 'Скрыть пароль' : 'Показать пароль'}
                >
                  <PasswordVisibilityIcon visible={showPassword} />
                </button>
              </div>
            </div>

            {error && <p className="log_in__error">{error}</p>}

            <div className="log_in__submit-wrap">
              <button type="submit" className="log_in__submit">Войти</button>
            </div>
          </form>

          <p className="log_in__register">
            Ещё нет аккаунта? <Link to="/registrations">Зарегистрироваться</Link>
          </p>
        </div>
      </main>

      {SHOW_AUTH_FOOTER && <Footer variant="auth" />}
    </div>
  );
}

export default Log_in;
