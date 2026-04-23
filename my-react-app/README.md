# TInterest TPU 2025

Единая документация проекта для локальной разработки (без деплоя).

## 1. Состав проекта

- `frontend` - React-клиент
- `backend/TInterestAPI` - основной API
- `backend/MessengerService` - сервис сообщений
- `backend/NotificationService` - сервис уведомлений
- `docker-compose.yml` - локальный запуск всего стека

## 2. Возможности

### 2.1 Клиент

- Регистрация и вход
- Онбординг профиля
- Лента профилей
- Лайки и мэтчи
- Чаты
- Профиль и аватар

### 2.2 Сервер

- JWT-аутентификация
- API профиля, лайков, мэтчей и медиа
- Отдельный MessengerService (conversations/messages)
- Отдельный NotificationService
- Swagger для всех backend-сервисов
- PostgreSQL + EF Core migrations

## 3. Доступы и секреты (локально)

Хранить приватно. Не публиковать в открытых репозиториях.

### 3.1 База данных

- Admin: `CksngU6Avcvb`

### 3.2 Почта

- Логин: `TinterestOfficial@gmail.com`
- Пароль: `49T-J5N-WEs-Bxi`
- App password: `wzlz rhah mxor ilni`

## 4. Быстрый локальный запуск (Docker)

Из корня `my-react-app`:

```powershell
cd my-react-app
docker compose build
docker compose up -d
```

Полный сброс БД volume и пересоздание:

```powershell
docker compose -f .\docker-compose.yml down -v
docker compose -f .\docker-compose.yml up -d
```

## 5. Адреса сервисов

- Frontend: `http://localhost:3000`
- Main API: `http://localhost:7031`
- Main API Swagger: `http://localhost:7031/swagger`
- Messenger API: `http://localhost:7032`
- Messenger Swagger: `http://localhost:7032/swagger`
- Notification API: `http://localhost:7033`
- Notification Swagger: `http://localhost:7033/swagger`
- MailHog: `http://localhost:8025`
- Postgres: `localhost:5433` (`postgres/postgres`)

## 6. Локальная разработка без Docker

### 6.1 Frontend

```powershell
cd my-react-app\frontend
npm.cmd install
npm.cmd start
```

### 6.2 Backend

```powershell
cd my-react-app\backend\TInterestAPI
dotnet restore
dotnet run
```

```powershell
cd my-react-app\backend\MessengerService
dotnet restore
dotnet run
```

```powershell
cd my-react-app\backend\NotificationService
dotnet restore
dotnet run
```

## 7. Заполнение тестовых пользователей

Данные тестового пользователя:
- Email: `seed_1@test.ru`
- Пароль: `Qwerty123!`

```powershell
cd my-react-app\backend\TInterestAPI

$key = docker exec tinterest-api printenv InternalAuth__ApiKey

powershell -NoProfile -ExecutionPolicy Bypass -File .\seed-test-users.ps1 `
  -Count 300 -StartIndex 1 -BaseUrl "http://localhost:7031" `
  -InternalApiKey $key `
  -LikesMin 4 -LikesMax 20 -MutualLikesPercent 40 `
  -MaleAvatarRoot ".\wwwroot\avatars\male" -FemaleAvatarRoot ".\wwwroot\avatars\female" `
  -SecondaryAvatarRoot ".\wwwroot\avatars\secondary" -SecondaryMin 1 -SecondaryMax 10
```

## 8. Диагностика

- Проверить контейнеры: `docker compose ps`
- Логи: `docker compose logs -f`
- Если есть I/O/500 ошибки, перезапустить Docker Desktop

## 9. PowerShell и npm

Если в PowerShell ошибка `npm.ps1 cannot be loaded`:

```powershell
npm.cmd install
npm.cmd start
```

Или временно:

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
```

## 10. Стандарт адаптива UI (обязательный)

Этот метод считаем эталонным для всех новых/обновляемых страниц.

- Базовый макет: `1920px`.
- Плавный масштаб: от мобильных до `2560px`.
- После `2560px`: фикс размеров (дальше UI не растет).

### 10.1 Базовый принцип

Используем единую переменную ширины:

```css
--page-scale-width: min(100vw, 2560px);
```

И все размеры от макета считаем через нее:

```css
/* было в макете 466px при 1920 */
width: calc(var(--page-scale-width) * 466 / 1920);
```

Для безопасных границ используем `clamp(...)`:

```css
font-size: clamp(16px, calc(var(--page-scale-width) * 24 / 1920), 32px);
```

### 10.2 Важное правило по `calc`

Разрешено только:

- `length * number`
- `length / number`

Нельзя делать `length * length` (например `466px * 100vw`) — такое значение браузер отбрасывает.

### 10.3 Мобильная версия

Для мобильной версии используем отдельный эталон `360px`.

Внутри `@media (max-width: 47.99rem)` задаем мобильную переменную масштаба:

```css
--page-mobile-scale-width: 100vw;
```

Все мобильные размеры считаем от макета `360px`:

```css
/* было в мобильном макете 328px при 360 */
width: calc(var(--page-mobile-scale-width) * 328 / 360);

/* было в мобильном макете 16px при 360 */
padding-inline: calc(var(--page-mobile-scale-width) * 16 / 360);
```

Если в макете при `360px` форма имеет ширину `328px`, боковые отступы должны быть `16px`.
На более широких мобильных экранах форма и отступы масштабируются вместе пропорционально `360px`.

Не фиксируем мобильную ширину через `max-width: 20.5rem`, `min(100vw, 360px)` или похожий потолок, если нужен пропорциональный рост. Такие ограничения создают непропорциональные боковые пустоты.

Header, footer и тело страницы на мобильной версии должны использовать одну и ту же базу `360px`, чтобы их рабочая ширина и боковые отступы совпадали.

### 10.4 Чек-лист перед сдачей

- Проверить Desktop `1920px` против макета (отступы/размеры/типографика).
- Проверить плавное уменьшение до мобильного.
- Проверить Mobile `360px` против макета: ширина контента, боковые отступы, высоты, шрифты.
- Проверить, что на мобильных ширинах больше `360px` контент и боковые отступы растут пропорционально, без лишних пустот.
- Проверить плавный рост до `2560px`.
- Проверить, что после `2560px` размеры не меняются.
- Проверить, что `header/footer` (если включены) используют тот же принцип масштабирования.
