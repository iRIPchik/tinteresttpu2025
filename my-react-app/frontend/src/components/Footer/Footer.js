import React from 'react';
import vk from './vk.png';
import tg from './tg.png';
import ok from './ok.png';

function Footer() {
  const navLinks = [
    { href: '/', label: 'Главная' },
    { href: '/chats', label: 'Чаты' },
    { href: '/feed', label: 'Лента' },
    { href: '/search', label: 'Поиск' },
    { href: '/sympathies', label: 'Симпатии' },
  ];

  return (
    <footer className="footer">
      <div className="footer__inner layout-12">
        <div className="footer__logo">
          <div className="brand-logo">
            <span className="brand-logo__accent">T</span>
            <span className="brand-logo__text">-Interest</span>
          </div>
        </div>

        <div className="footer__head">
          <div className="footer__nav">
            {navLinks.map((link) => (
              <a key={link.href} href={link.href} className="site-link">
                {link.label}
              </a>
            ))}
          </div>

          <div className="footer__phone-desktop">
            <p className="footer__phone-title">
              8 (800) 555-35-35 <span className="footer__phone-title-lite">или</span> 555
            </p>
            <p className="footer__phone-note">Бесплатно для звонков по России</p>
          </div>
        </div>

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

        <div className="section-divider" />

        <div className="footer__bottom">
          <div className="footer__mobile-row">
            <div className="footer__phone-mobile">
              <p className="footer__phone-title">
                8 (800) 555-35-35 <span className="footer__phone-title-lite">или</span> 555
              </p>
              <p className="footer__phone-note">Бесплатно для звонков по России</p>
            </div>
            <div className="footer__socials">
              <a href="#" className="icon-link" aria-label="VK">
                <img src={vk} alt="VK" width={40} height={40} />
              </a>
              <a href="#" className="icon-link" aria-label="Telegram">
                <img src={tg} alt="TG" width={40} height={40} />
              </a>
              <a href="#" className="icon-link" aria-label="Одноклассники">
                <img src={ok} alt="OK" width={40} height={40} />
              </a>
            </div>
          </div>

          <div className="section-divider footer__mobile-divider" />

          <p className="footer__copyright">© 2026, АНО «T-Interest». Все права защищены</p>

          <div className="footer__socials footer__socials--desktop">
            <a href="#" className="icon-link" aria-label="VK">
              <img src={vk} alt="VK" width={40} height={40} />
            </a>
            <a href="#" className="icon-link" aria-label="Telegram">
              <img src={tg} alt="TG" width={40} height={40} />
            </a>
            <a href="#" className="icon-link" aria-label="Одноклассники">
              <img src={ok} alt="OK" width={40} height={40} />
            </a>
          </div>
        </div>
      </div>
    </footer>
  );
}

export default Footer;
