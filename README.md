# T-Interest

T-Interest — корпоративное приложение для знакомств и профессиональных связей сотрудников Т-Банка. Пользователь создаёт профиль, проходит анкету, получает персональную ленту подходящих коллег, ставит симпатии и продолжает общение в чате.

**Проект на сервере** — [Открыть демоверсию](https://tinterest.safronspace.ru/)

## Команда

| ФИО | Группа | Роль |
| --- | --- | --- |
| Владимир Закревский | 8К23 | Менеджер проекта |
| Елизавета Хорошко | 8И33 | Системный аналитик, UX/UI-дизайнер |
| Егор Белоусов | 8И32 | Frontend и Backend разработчик |

## Инструкция по запуску

**Готовая демоверсия.** Достаточно Docker Desktop с Linux-контейнерами и Docker Compose. Скачайте [архив образов из CodeLab](https://codelab.tpu.ru/epb4/tinteresttpu2025/-/raw/main/BUILD/tinterest-images.tar) в папку `BUILD`, если его там ещё нет. Сохраните рядом файл Compose и папку `db-init`. Из корня репозитория выполните:

```powershell
docker load -i BUILD/tinterest-images.tar
docker compose -f BUILD/docker-compose.images.yml up -d
```

Откройте [приложение](http://localhost:3000) и [локальную почту для подтверждения регистрации](http://localhost:8025). Для проверки взаимной симпатии и чата создайте две учётные записи в разных браузерах и заполните обе анкеты. [Проверка архива и остановка демоверсии](BUILD/README.md).

**Запуск из исходников.** Вместо готовой сборки можно запустить стек для разработки. Из корня репозитория выполните:

```powershell
docker compose build
docker compose up -d
```

Сервисы будут доступны по адресам:

- клиент: http://localhost:3000
- основной API и Swagger: http://localhost:7031/swagger
- MessengerService и Swagger: http://localhost:7032/swagger
- NotificationService и Swagger: http://localhost:7033/swagger
- StorageService и Swagger: http://localhost:7034/swagger
- MailHog: http://localhost:8025

**Признак успешного запуска** — открывается стартовая страница T-Interest, а Swagger отвечает у каждого backend-сервиса.

Для запуска отдельно: `frontend` использует `npm.cmd install` и `npm.cmd start`; backend-проекты находятся в `backend/TInterestAPI`, `backend/MessengerService`, `backend/NotificationService` и `backend/StorageService`. Секреты и рабочие `.env` в репозиторий не добавляются.

Отдельный сервис симуляции пользователей запускается вручную: [настройка и проверка SimulationService](backend/SimulationService/README.md). Для тестов используются временные базы и локальный имитатор LLM.

## Критический путь пользователя

**Цель** — пройти регистрацию и анкету, открыть персональную ленту, отметить симпатию и перейти к переписке после взаимного интереса.

**Перед началом** — откройте клиент, создайте демонстрационную учётную запись с тестовым адресом и подтвердите регистрацию через локальный MailHog. Для повторного прогона используйте отдельный адрес.

| Шаг | Действие пользователя | Ожидаемый результат |
| --- | --- | --- |
| 1 | Откройте «Регистрация», заполните email, пароль и имя, затем сохраните форму. | Создаётся учётная запись и открывается следующий экран приложения. |
| 2 | На экране анкеты ответьте на обязательные вопросы и сохраните ответы. | Анкета отмечена завершённой, пользователь переходит к профилю или ленте. |
| 3 | Откройте «Лента» и нажмите карточку пользователя. | Загружается профиль коллеги с аватаром и интересами. |
| 4 | Нажмите «Нравится». | Симпатия сохраняется; при взаимной симпатии появляется совпадение. |
| 5 | Откройте «Чаты» и выберите совпадение. | Открывается диалог, можно отправить текстовое сообщение. |

[Результаты автоматизированного тестирования](TESTS/TESTS.md) содержат команды, сценарии и общий результат. Дополнительное подтверждение CI приведено в `TESTS/github-actions-success.png`.

## Структура репозитория

| Файл или папка | Содержимое |
| --- | --- |
| [README.md](README.md) | Описание, команда, запуск и критический пользовательский путь |
| [BUILD/](BUILD/) | Инструкция запуска, Docker Compose и контрольная сумма. Архив образов хранится в CodeLab через Git LFS |
| [TESTS/](TESTS/) | Отчёт автотестов критического пути и подтверждение CI |
| [API.md](API.md) | Индекс HTTP API, правила авторизации и ссылки на Swagger |
| [PRESENTATION.pptx](PRESENTATION.pptx) | Готовая презентация проекта |
| [frontend/](frontend/) | React-клиент; каталог получил понятное имя вместо `my-react-app` |
| [backend/](backend/) | TInterestAPI, MessengerService, NotificationService, StorageService, SimulationService и тесты |
| [k8s/](k8s/) | Kubernetes-манифесты |
| [docker-compose.yml](docker-compose.yml) | Локальный стек PostgreSQL, API-сервисов, MailHog и клиента |
| [AI_AGENTS/](AI_AGENTS/) | Документация по инструкциям ИИ-агента |

CI и CD запускаются GitHub Actions. Workflow `connectivity-check.yml` запускается вручную и проверяет семь секретов Environment `production`, вход в Docker Hub, SSH-доступ под `cd-agent` и `tinterest-deploy status`. Workflow `cd.yml` запускается после push в `main`: он выполняет тесты, собирает и публикует пять образов с полным lowercase `GITHUB_SHA`, обновляет Kubernetes namespace `tinterest`, ждёт rollout и выполняет HTTP smoke test. Значения секретов в репозитории и логах не выводятся.

Для production Environment используются секреты `DEPLOY_HOST`, `DEPLOY_PORT`, `DEPLOY_USER`, `DEPLOY_SSH_KEY`, `DEPLOY_KNOWN_HOSTS`, `DOCKERHUB_USERNAME` и `DOCKERHUB_TOKEN`. Workflow использует только их имена и значения GitHub Secrets; вручную добавлять ключи или токены в репозиторий не нужно. Перед первым деплоем запустите `Production connectivity check` через GitHub Actions. При ошибке rollout CD останавливается до HTTP smoke test, поэтому неисправность Kubernetes не маскируется успешной публикацией образов.
