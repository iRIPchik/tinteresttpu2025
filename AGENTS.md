# Правила работы ИИ-агента с T-Interest

## Назначение

Этот файл описывает рабочие правила для ИИ-агента, который изменяет репозиторий T-Interest. Все описания и комментарии пишутся на русском языке, если это не имя команды, метода, класса, переменной или другой обязательный технический идентификатор.

## Структура репозитория

- `frontend/` — React-клиент.
- `backend/` — ASP.NET Core 9 API и вспомогательные сервисы.
- `k8s/` — Kubernetes-манифесты.
- `BUILD/` — инструкция локальной сборки.
- `API.md` — индекс API и ссылки на Swagger.
- `AI_AGENTS/` — материалы, относящиеся к работе ИИ-агентов.
- `.github/workflows/` — CI, connectivity-check и production CD.
- `_unclassified/` — сохранённые локальные, учебные и сгенерированные материалы, которые не нужны для основной сборки.

Каталог `my-react-app` не используется как корень приложения. Рабочие части проекта находятся непосредственно в `frontend/`, `backend/` и `k8s/`.

## Безопасность

- Не выводить значения GitHub Secrets, токены, пароли, приватные SSH-ключи и содержимое `.env`.
- Не добавлять секреты в Git, Markdown-файлы, Dockerfile или workflow.
- Перед production-деплоем проверять connectivity-check.
- Не выполнять необратительные действия на сервере без явного задания.
- При диагностике Kubernetes использовать read-only команды, если изменение не требуется для поставленной задачи.

## Проверки перед сдачей

```powershell
cd frontend
$env:CI = "true"
npm.cmd test -- --watchAll=false --runInBand
npm.cmd run build

cd ..\backend\TInterestAPI
dotnet build .\TInterestAPI.sln --configuration Release --no-restore
dotnet test .\TInterestAPI.sln --no-build --configuration Release `
  --filter "FullyQualifiedName~ImageProcessingLicenseDecisionTests|FullyQualifiedName~OnboardingAnswerValidatorTests|FullyQualifiedName~RateLimitingConfigurationTests"
```

Для Docker проверять:

```powershell
cd ..
docker compose config --quiet
```

## CI/CD

- CI запускается для `main` и pull request.
- `connectivity-check.yml` запускается вручную и проверяет GitHub Environment `production`, Docker Hub, SSH и `tinterest-deploy status`.
- `cd.yml` запускается после push в `main`.
- Образы публикуются с полным lowercase `GITHUB_SHA`; тег `latest` не используется.
- Production CD обновляет namespace `tinterest`, ожидает rollout и выполняет HTTP smoke test.
- Если rollout неуспешен, workflow должен завершиться ошибкой до HTTP smoke test.

## Документация изменений

После изменения API обновлять `API.md`. После изменения запуска, структуры или CD обновлять `README.md` и соответствующий файл в `BUILD/` или `k8s/`. Отчёты о прохождении тестов в виде отдельных локальных файлов не создавать: подтверждением служит GitHub Actions и скриншот его запуска.
