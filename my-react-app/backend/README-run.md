# Запуск backend (кратко)

Рабочая папка: `my-react-app/backend/TInterestAPI`

## Dev (Docker)
```
docker compose up --build
```

Порты (host):
- API: `http://localhost:7031/swagger`
- MessengerService: `http://localhost:7032/swagger`
- NotificationService: `http://localhost:7033/swagger`
- Postgres: `localhost:5433`

## БД в контейнере Postgres
Создаются при первом старте volume из `db-init/`:
- `tinterest`
- `tinterest_messenger`
- `tinterest_notifications`

Если volume уже есть:
- пересоздать: `docker compose down -v` → `docker compose up -d`
- или вручную:
```
docker exec -it tinterest-db psql -U postgres -c "CREATE DATABASE tinterest_messenger;"
docker exec -it tinterest-db psql -U postgres -c "CREATE DATABASE tinterest_notifications;"
```

## Миграции
В dev применяются при запуске сервисов (или при `APPLY_MIGRATIONS=true`).
Нужны только при изменении схемы: `dotnet ef migrations add <Name>` в папке сервиса.

## Проверка сервисов
Открой Swagger:
- `http://localhost:7031/swagger`
- `http://localhost:7032/swagger`
- `http://localhost:7033/swagger`

## Seed тестовых пользователей (опционально)
```
powershell -ExecutionPolicy Bypass -File .\seed-test-users.ps1 -Count 600 -StartIndex 1
```
