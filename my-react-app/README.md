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
