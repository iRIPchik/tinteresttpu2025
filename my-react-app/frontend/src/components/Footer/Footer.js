import React from 'react';
import vk from './vk.png';
import tg from './tg.png';
import ok from './ok.png';

function Footer({ variant }) {
  const isAuth = variant === 'auth';

  const navLinks = [
    { href: '/', label: 'Главная' },
    { href: '/chats', label: 'Чаты' },
    { href: '/feed', label: 'Лента' },
    { href: '/search', label: 'Поиск' },
    { href: '/sympathies', label: 'Симпатии' },
  ];

  const phoneBlock = (
    <>
      <p className="footer__phone-title">
        8 (800) 555-35-35 <span className="footer__phone-title-lite">или</span> 555
      </p>
      <p className="footer__phone-note">Бесплатно для звонков по России</p>
    </>
  );

  const logoBlock = (
    <div className="footer__logo">
      <div className="brand-logo">
        <span className="brand-logo__accent">T</span>
        <span className="brand-logo__text">-Interest</span>
      </div>
    </div>
  );

  const navBlock = (extraClass) => (
    <nav className={`footer__nav${extraClass ? ` ${extraClass}` : ''}`}>
      {navLinks.map((link) => (
        <a key={link.href} href={link.href} className="site-link">
          {link.label}
        </a>
      ))}
    </nav>
  );

  const textBlock = (
    <div className="footer__text">
      <p className="footer__cookie">
        АНО «T-Interest» использует файлы «cookie», с целью персонализации сервисов и повышения удобства пользования веб-сайтом. «Cookie»
        <br />
        представляют собой небольшие файлы, содержащие информацию о предыдущих посещениях веб-сайта.
      </p>
      <p className="footer__contacts">
        По всем вопросам обращайся на{' '}
        <a href="mailto:tinterest@tbank.ru" className="footer__mail">
          tinterest@tbank.ru
        </a>
      </p>
    </div>
  );

  const bottomBlock = (
    <div className="footer__bottom">
      <div className="footer__mobile-row">
        <div className="footer__phone-mobile">
          {phoneBlock}
        </div>
        <div className="footer__socials">
          <a href="#" className="icon-link" aria-label="VK">
            <img src={vk} alt="VK" />
          </a>
          <a href="#" className="icon-link" aria-label="Telegram">
            <img src={tg} alt="TG" />
          </a>
          <a href="#" className="icon-link" aria-label="Одноклассники">
            <img src={ok} alt="OK" />
          </a>
        </div>
      </div>

      <div className="section-divider footer__mobile-divider" />

      <p className="footer__copyright">© 2026, АНО «T-Interest». Все права защищены</p>

      <div className="footer__socials footer__socials--desktop">
        <a href="#" className="icon-link" aria-label="VK">
          <img src={vk} alt="VK" />
        </a>
        <a href="#" className="icon-link" aria-label="Telegram">
          <img src={tg} alt="TG" />
        </a>
        <a href="#" className="icon-link" aria-label="Одноклассники">
          <img src={ok} alt="OK" />
        </a>
      </div>
    </div>
  );

  return (
    <footer className={`footer${isAuth ? ' footer--auth' : ''}`}>
      <div className="footer__inner layout-12">
        {isAuth ? (
          <div className="footer__auth-top">
            <div className="footer__auth-left">
              {logoBlock}
              {navBlock('footer__nav--auth')}
            </div>
            <div className="footer__phone-desktop footer__phone-desktop--auth">{phoneBlock}</div>
          </div>
        ) : (
          <>
            {logoBlock}
            <div className="footer__head">
              {navBlock()}
              <div className="footer__phone-desktop">{phoneBlock}</div>
            </div>
          </>
        )}

        {textBlock}

        <div className="section-divider" />

        {bottomBlock}
      </div>
    </footer>
  );
}

export default Footer;
