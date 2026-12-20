# Сборка для демонстрации

В папке находится production-сборка пяти Docker-образов:

- `tinterest/api:submission`;
- `tinterest/messenger:submission`;
- `tinterest/notifications:submission`;
- `tinterest/storage:submission`;
- `tinterest/frontend:submission`.

Файл `tinterest-images.tar` также содержит `postgres:16` и `mailhog:v1.0.1`,
поэтому стек можно загрузить одним `docker load`. Размер архива — около 620 МБ.
Контрольная SHA-256 сумма сохранена в `SHA256SUMS.txt`.

## Запуск из архива образов

1. Установите Docker Desktop с Docker Compose.
2. Загрузите образы:

```powershell
docker load -i tinterest-images.tar
```

3. Перейдите в папку `BUILD` и запустите стек:

```powershell
docker compose -f docker-compose.images.yml up -d
```

4. Откройте приложение: <http://localhost:3000>.

Swagger доступен внутри Docker-сети; для проверки пользовательского сценария достаточно открыть клиент. Почта для локальной регистрации отображается в MailHog: <http://localhost:8025>.

Остановка:

```powershell
docker compose -f docker-compose.images.yml down
```

Для повторного чистого запуска удалите тома:

```powershell
docker compose -f docker-compose.images.yml down -v
```

Файл `docker-compose.images.yml` использует локальные образы и автоматически применяет миграции к трём базам PostgreSQL при первом запуске. Секреты в архив не входят: compose использует демонстрационные значения по умолчанию, которые можно заменить через `.env`.
