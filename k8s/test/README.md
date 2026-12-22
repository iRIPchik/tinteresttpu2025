# Изолированный тестовый стенд TInterest

Стенд живёт в namespace `tinterest-test` и использует отдельные PostgreSQL,
PVC, ConfigMap и Secret. Никакой ресурс из namespace `tinterest` сюда не
подключается. Production namespace и его `postgres-data` не переиспользуются.

Манифесты используют тот же опубликованный тег образов, который сейчас
работает в production. Перед обновлением теста тег можно заменить на новый
собранный релиз.

## Секреты

Не добавляйте `app-secret.yaml` или `simulation-secret.yaml` в Git. Создайте
их из переменных окружения:

```powershell
$env:KUBECONFIG="$HOME\.kube\tinterest-k3s.yaml"
kubectl apply -f ./k8s/test/namespace.yaml
kubectl -n tinterest-test create secret generic app-secret `
  --from-literal=POSTGRES_USER=postgres `
  --from-literal=POSTGRES_PASSWORD="$testDbPassword" `
  --from-literal=JWT_KEY="$testJwtKey" `
  --from-literal=INTERNAL_API_KEY="$testInternalKey" `
  --from-literal=MESSENGER_STORAGE_API_KEY="$testStorageKey" `
  --dry-run=client -o yaml | kubectl apply -f -

kubectl -n tinterest-test create secret generic simulation-secret `
  --from-literal=SIMULATION_DB_PASSWORD="$simulationDbPassword" `
  --dry-run=client -o yaml | kubectl apply -f -
```

Для LLM-ключа используйте отдельный Secret только после подготовки запуска
SimulationService. В GitHub Actions ключи можно хранить в repository/environment
Secrets, но workflow должен явно передать их в Kubernetes Secret или в pod.
Само наличие GitHub Secret не делает его доступным серверному процессу.

## Запуск

```powershell
kubectl apply -k ./k8s/test
kubectl rollout status -n tinterest-test deploy/db
kubectl rollout status -n tinterest-test deploy/api
kubectl rollout status -n tinterest-test deploy/messenger
kubectl rollout status -n tinterest-test deploy/notificationservice
kubectl rollout status -n tinterest-test deploy/storageservice
kubectl rollout status -n tinterest-test deploy/frontend
kubectl rollout status -n tinterest-test deploy/simulation-db
```

Для локального доступа без публикации отдельного домена:

```powershell
kubectl -n tinterest-test port-forward svc/api 17031:7031
kubectl -n tinterest-test port-forward svc/messenger 17032:7032
kubectl -n tinterest-test port-forward svc/notificationservice 17033:7033
kubectl -n tinterest-test port-forward svc/frontend 30081:80
```

## Наполнение

`backend/TInterestAPI/seed-simulation-test.ps1` создаёт 50 обычных
профилей и 150 аккаунтов агентов, проверяет повторный запуск по email и
сохраняет:

- `agents.json` без паролей для SimulationService;
- `credentials.json` с паролями агентов;
- `seed-summary.json` с количеством созданных и уже существовавших записей.

Пароли остаются в закрытом каталоге пользователя. Перед запуском симуляции
их нужно перенести в Kubernetes Secret с ключами `SIM_AGENT_001` … `SIM_AGENT_150`.
