# Спецификация T-Interest

## Назначение продукта

T-Interest — корпоративное приложение для знакомств и профессиональных связей сотрудников Т-Банка. Пользователь создаёт профиль, проходит анкету, получает персональную ленту коллег, ставит симпатии и общается в чате после взаимного интереса.

## Основной пользовательский сценарий

1. Пользователь регистрируется.
2. Заполняет обязательную анкету.
3. Открывает персональную ленту.
4. Открывает профиль коллеги.
5. Ставит симпатию.
6. При взаимной симпатии открывает чат и отправляет сообщение.

## Архитектура

- React frontend обслуживается через Nginx.
- `TInterestAPI` отвечает за регистрацию, профиль, анкету, ленту, симпатии и медиа.
- `MessengerService` отвечает за диалоги, сообщения и SignalR hub чата.
- `NotificationService` отвечает за уведомления и SignalR hub уведомлений.
- `StorageService` отвечает за загрузку и очистку файлов.
- PostgreSQL используется для данных приложения.
- Redis используется в production для распределённого состояния и SignalR.
- Kubernetes namespace: `tinterest`.

## Требования к production

- Все production-сервисы запускаются с `ASPNETCORE_ENVIRONMENT=Production`.
- API, MessengerService и NotificationService получают `Redis__Configuration`.
- StorageService запускается с включёнными `Security__RequireInternalStorageAuth` и `Security__RequireStorageOwnerAuthorization`.
- Внутренние ключи берутся из Kubernetes Secret и не публикуются в репозитории.
- Docker-образы получают immutable-тег полного lowercase `GITHUB_SHA`.

## Критерии готовности

- Frontend tests проходят.
- Backend smoke-тесты проходят.
- Production frontend bundle собирается при `CI=true`.
- Все пять Docker-образов публикуются в Docker Hub.
- Kubernetes rollout для `api`, `frontend`, `messenger`, `notificationservice` и `storageservice` завершается успешно.
- `https://tinterest.safronspace.ru/` отвечает успешно после rollout.
- Документация запуска и API соответствует текущей структуре репозитория.
