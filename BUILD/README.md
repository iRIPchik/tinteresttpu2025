# Сборка для демонстрации

Демоверсия включает пять Docker-образов приложения:

- `tinterest/api:submission`;
- `tinterest/messenger:submission`;
- `tinterest/notifications:submission`;
- `tinterest/storage:submission`;
- `tinterest/frontend:submission`.

Файл `tinterest-images.tar` также содержит `postgres:16` и `mailhog:v1.0.1`,
поэтому стек можно загрузить одним `docker load`. Контрольная сумма SHA-256 сохранена в `SHA256SUMS.txt`.

## Запуск из архива образов

1. Установите Docker Desktop с Docker Compose и включите Linux-контейнеры. Перейдите в папку `BUILD` репозитория. Для запуска нужны `docker-compose.images.yml`, `db-init/` и архив.
2. Если архива нет или вместо него скачался текстовый указатель Git LFS, [скачайте полный архив из CodeLab](https://codelab.tpu.ru/epb4/tinteresttpu2025/-/raw/main/BUILD/tinterest-images.tar) в эту папку. В PowerShell проверьте контрольную сумму и загрузите образы:

```powershell
(Get-FileHash .\tinterest-images.tar -Algorithm SHA256).Hash
Get-Content .\SHA256SUMS.txt
```

Если хеши совпадают, выполните:

```powershell
docker load -i tinterest-images.tar
```

3. Из этой же папки запустите стек:

```powershell
docker compose -f docker-compose.images.yml up -d
```

4. Откройте приложение: <http://localhost:3000>.

Локальная база при первом запуске пустая. Зарегистрируйтесь и подтвердите адрес через MailHog: <http://localhost:8025>. Чтобы проверить переписку, создайте второй профиль в другом браузере, заполните анкеты и поставьте взаимные симпатии. Серверные аккаунты, история переписки и запущенная симуляция в локальную сборку не входят.

Остановка:

```powershell
docker compose -f docker-compose.images.yml down
```

Для повторного чистого запуска удалите тома:

```powershell
docker compose -f docker-compose.images.yml down -v
```

Файл `docker-compose.images.yml` использует локальные образы и автоматически применяет миграции к трём базам PostgreSQL при первом запуске. Секреты в архив не входят: compose использует демонстрационные значения по умолчанию, которые можно заменить через `.env`.
