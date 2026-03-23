# TInterest TPU 2025

Единая документация проекта (frontend + backend + deploy).

## 1. Состав проекта

- `frontend` - React-клиент
- `backend/TInterestAPI` - основной API
- `backend/MessengerService` - сервис сообщений
- `backend/NotificationService` - сервис уведомлений
- `docker-compose.yml` - локальный запуск всего стека
- `update-yc.ps1` - обновление образов и rollout в Yandex Cloud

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

## 3. Доступы и секреты (текущие)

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

Пример абсолютного пути (как в рабочем окружении команды):

```powershell
cd C:\Users\egor-\tinteresttpu2025
docker compose build
docker compose up -d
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

## 6. Как обновлять после изменений кода (Yandex Cloud)

Базовая команда:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File C:\Users\egor-\tinteresttpu2025\my-react-app\update-yc.ps1 -PrePullDockerHubBases
```

Если в кластере `ImagePullBackOff` или `unauthorized`:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File C:\Users\egor-\tinteresttpu2025\my-react-app\update-yc.ps1 -RefreshRegcred
```

Если `yc` не находится автоматически:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File C:\Users\egor-\tinteresttpu2025\my-react-app\update-yc.ps1 -YcPath "C:\Users\egor-\yandex-cloud\bin\yc.exe"
```

Примечание: параметры `-PrePullDockerHubBases`, `-RefreshRegcred`, `-YcPath` подтверждены в текущем `update-yc.ps1`.

## 7. Заполнение тестовых пользователей

Данные тестового пользователя:
- Email: `seed_1@test.ru`
- Пароль: `Qwerty123!`

```powershell
cd C:\Users\safron\Documents\GitHub\tinteresttpu2025\my-react-app\backend\TInterestAPI

$key = docker exec tinterest-api printenv InternalAuth__ApiKey

powershell -NoProfile -ExecutionPolicy Bypass -File .\seed-test-users.ps1 `
  -Count 300 -StartIndex 1 -BaseUrl "http://localhost:7031" `
  -InternalApiKey $key `
  -LikesMin 4 -LikesMax 20 -MutualLikesPercent 40 `
  -MaleAvatarRoot ".\wwwroot\avatars\male" -FemaleAvatarRoot ".\wwwroot\avatars\female" `
  -SecondaryAvatarRoot ".\wwwroot\avatars\secondary" -SecondaryMin 1 -SecondaryMax 10
```

## 8. Удаление пользователя по никнейму (prod)

```powershell
# 1) Забрать INTERNAL_API_KEY из секрета app-secrets в переменную окружения
$b64 = .\cloudru-kubectl.cmd -n tinterest get secret app-secrets -o jsonpath="{.data.INTERNAL_API_KEY}"
$env:INTERNAL_API_KEY = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($b64))

# 2) Удалить пользователя по никнейму
Invoke-RestMethod -Method Delete `
  -Uri "https://tinterest.ru/api/testusers/delete?nickname=@hesgorir" `
  -Headers @{ "X-Internal-Api-Key" = $env:INTERNAL_API_KEY }
```

## 9. Диагностика

- Проверить контейнеры: `docker compose ps`
- Логи: `docker compose logs -f`
- Если есть I/O/500 ошибки, перезапустить Docker Desktop

## 10. PowerShell и npm

Если в PowerShell ошибка `npm.ps1 cannot be loaded`:

```powershell
npm.cmd install
npm.cmd start
```

Или временно:

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
```
