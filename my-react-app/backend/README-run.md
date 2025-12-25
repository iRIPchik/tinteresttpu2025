# Запуск API и БД в Docker (dev/prod/образ)

Все команды запускать из `my-react-app/backend/TInterestAPI`.

## Требования
- Docker Desktop
- Свободные порты: `7031` (API) и `5433` (Postgres на хосте)

## Вариант 1: Dev (код + hot reload)
```
docker compose up --build
```
Swagger: `http://localhost:7031/swagger`

## Вариант 2: Prod сборка (без монтирования кода)
```
docker compose -f docker-compose.yml -f docker-compose.prod.yml up --build
```

## Миграции
- Dev: применяются автоматически при старте API.
- Prod: по умолчанию отключены. Для разового применения добавь `APPLY_MIGRATIONS=true` в окружение API.

## Посев данных (seed) и дамп БД
1) Убедись, что API и БД запущены.
2) Посей данные (например, 600 пользователей):
```
powershell -ExecutionPolicy Bypass -File .\seed-test-users.ps1 -Count 600 -StartIndex 1
```
3) дамп БД:
```
docker exec tinterest-db pg_dump -U postgres -d tinterest --no-owner --no-privileges > my-react-app/backend/tinterest.sql
```
4) Восстановление:
```
docker exec -i tinterest-db psql -U postgres -d tinterest -c "DROP SCHEMA public CASCADE; CREATE SCHEMA public;"
Get-Content my-react-app/backend/tinterest.sql | docker exec -i tinterest-db psql -U postgres -d tinterest


```

## Вариант 3: Запуск готового образа (без исходников)
```
docker load -i tinterest-api_<tag>.tar
set TAG=<tag>
docker compose -f docker-compose.run.yml up -d
```

## Подключение к БД (pgAdmin/psql)
- Host: `localhost`
- Port: `5433`
- Database: `tinterest`
- User: `postgres`
- Password: `postgres`

## Остановка и сброс данных
- Остановить: `docker compose down` (с теми же `-f`, что и при запуске)
- Удалить данные БД: `docker compose down -v`
