# Деплой TInterest в домашний k3s

Эта папка содержит актуальные Kubernetes-манифесты для домашнего сервера:

- `postgres:16`
- `api` на порту `7031`
- `messenger` на порту `7032`
- `notificationservice` на порту `7033`
- `frontend` через nginx на порту `80`
- `frontend` наружу отдается через `NodePort 30080`

Публичный домен сейчас:

```text
https://tinterest.safronspace.ru
```

## 1. Подключение к кластеру

Kubeconfig `tinterest-k3s.yaml` настроен на локальный адрес:

```powershell
https://127.0.0.1:16443
```

Это нормально: доступ к Kubernetes API идет через SSH-туннель. Прямой порт `6443` наружу не открыт.

Перед работой с `kubectl` или Lens открой отдельное окно PowerShell и запусти туннель:

```powershell
ssh -i $env:USERPROFILE\.ssh\safron_server_ed25519 `
  -p 2222 `
  -L 16443:127.0.0.1:6443 `
  safron@90.188.3.104
```

Окно с SSH нужно оставить открытым на все время работы.

Во втором PowerShell проверь подключение:

```powershell
kubectl --kubeconfig $HOME\.kube\tinterest-k3s.yaml get ns
```

В списке должен быть namespace:

```text
tinterest
```

Чтобы не указывать kubeconfig в каждой команде:

```powershell
$env:KUBECONFIG="$HOME\.kube\tinterest-k3s.yaml"
kubectl get ns
kubectl get pods -n tinterest
```

Можно сделать файл для быстрого запуска туннеля:

```powershell
notepad $HOME\start-k3s-tunnel.ps1
```

Содержимое:

```powershell
ssh -i $env:USERPROFILE\.ssh\safron_server_ed25519 `
  -p 2222 `
  -L 16443:127.0.0.1:6443 `
  safron@90.188.3.104
```

Запуск:

```powershell
powershell -ExecutionPolicy Bypass -File $HOME\start-k3s-tunnel.ps1
```

### Lens

В Lens добавь kubeconfig:

```text
C:\Users\safron\.kube\tinterest-k3s.yaml
```

Lens будет показывать кластер только пока открыт SSH-туннель. Если в Lens видны только namespaces `default`, `kube-system`, `kube-public`, `kube-node-lease`, а `tinterest` нет, значит туннель не поднят или Lens смотрит не тот kubeconfig.

Проверка в терминале Lens:

```powershell
kubectl get ns
```

Быстрая проверка приложения:

```powershell
kubectl get pods -n tinterest
kubectl get svc -n tinterest
```

## 2. Секреты

Секреты не коммитятся в git. Если файла еще нет, создай его из шаблона:

```powershell
Copy-Item .\my-react-app\k8s\app-secret.sample.yaml .\my-react-app\k8s\app-secret.yaml
```

В `app-secret.yaml` должны быть реальные значения:

- `POSTGRES_USER`
- `POSTGRES_PASSWORD`
- `JWT_KEY`
- `INTERNAL_API_KEY`
- `SmtpSettings__Username`
- `SmtpSettings__Password`

Для Gmail нужен App Password, а не обычный пароль от аккаунта.

## 3. Конфигурация домена

Файл:

```text
my-react-app/k8s/app-config.yaml
```

Текущие важные значения:

```yaml
CORS_ORIGINS: https://tinterest.safronspace.ru
App__BaseUrl: https://tinterest.safronspace.ru
SmtpSettings__Host: smtp.gmail.com
SmtpSettings__Port: "465"
```

Если домен поменяется, обнови `CORS_ORIGINS` и `App__BaseUrl`, затем примени config и перезапусти backend:

```powershell
kubectl apply -f .\my-react-app\k8s\app-config.yaml
kubectl rollout restart -n tinterest deploy/api
kubectl rollout status -n tinterest deploy/api
```

## 4. Docker-образы

В манифестах могут стоять временные имена вида:

```text
ghcr.io/YOUR_LOGIN/tinterest-api:latest
```

После сборки укажи реальные images через `kubectl set image`.

Пример для GHCR:

```powershell
$env:REGISTRY="ghcr.io/YOUR_LOGIN"
$env:TAG="2026-05-04"

docker build -t "$env:REGISTRY/tinterest-api:$env:TAG" .\my-react-app\backend\TInterestAPI
docker build -t "$env:REGISTRY/tinterest-messenger:$env:TAG" .\my-react-app\backend\MessengerService
docker build -t "$env:REGISTRY/tinterest-notifications:$env:TAG" .\my-react-app\backend\NotificationService
docker build -t "$env:REGISTRY/tinterest-frontend:$env:TAG" .\my-react-app\frontend

docker push "$env:REGISTRY/tinterest-api:$env:TAG"
docker push "$env:REGISTRY/tinterest-messenger:$env:TAG"
docker push "$env:REGISTRY/tinterest-notifications:$env:TAG"
docker push "$env:REGISTRY/tinterest-frontend:$env:TAG"
```

Обновить images в кластере:

```powershell
kubectl -n tinterest set image deployment/api api="$env:REGISTRY/tinterest-api:$env:TAG"
kubectl -n tinterest set image deployment/api seed-avatars="$env:REGISTRY/tinterest-api:$env:TAG"
kubectl -n tinterest set image deployment/messenger messenger="$env:REGISTRY/tinterest-messenger:$env:TAG"
kubectl -n tinterest set image deployment/notificationservice notificationservice="$env:REGISTRY/tinterest-notifications:$env:TAG"
kubectl -n tinterest set image deployment/frontend frontend="$env:REGISTRY/tinterest-frontend:$env:TAG"
```

## 5. Первый деплой

Из корня репозитория:

```powershell
$env:KUBECONFIG="$HOME\.kube\tinterest-k3s.yaml"

kubectl apply -f .\my-react-app\k8s\namespace.yaml
kubectl apply -f .\my-react-app\k8s\postgres-init-configmap.yaml
kubectl apply -f .\my-react-app\k8s\app-secret.yaml
kubectl apply -f .\my-react-app\k8s\app-config.yaml
kubectl apply -f .\my-react-app\k8s\postgres.yaml
kubectl apply -f .\my-react-app\k8s\backend.yaml
kubectl apply -f .\my-react-app\k8s\frontend.yaml
```

Проверка rollout:

```powershell
kubectl rollout status -n tinterest deploy/db
kubectl rollout status -n tinterest deploy/api
kubectl rollout status -n tinterest deploy/messenger
kubectl rollout status -n tinterest deploy/notificationservice
kubectl rollout status -n tinterest deploy/frontend
```

Проверка pods:

```powershell
kubectl get pods -n tinterest
```

## 6. Caddy на сервере

Frontend доступен внутри сервера на:

```text
http://127.0.0.1:30080
```

В `/etc/caddy/Caddyfile` должен быть блок:

```caddy
tinterest.safronspace.ru {
        reverse_proxy 127.0.0.1:30080

        header {
                Strict-Transport-Security "max-age=15552000; includeSubDomains"
        }
}
```

После изменения Caddy:

```bash
sudo caddy validate --config /etc/caddy/Caddyfile
sudo systemctl reload caddy
```

Проверки на сервере:

```bash
curl -I http://127.0.0.1:30080
curl -I -H "Host: tinterest.safronspace.ru" http://127.0.0.1
curl -I https://tinterest.safronspace.ru
```

## 7. Миграции базы

В `backend.yaml` для сервисов стоит:

```yaml
APPLY_MIGRATIONS: "true"
```

При старте `api`, `messenger` и `notificationservice` сами применяют EF Core migrations.

Проверить таблицы основной базы:

```powershell
kubectl exec -n tinterest deploy/db -- psql -U postgres -d tinterest -c "\dt"
```

Если регистрация падает с ошибкой `relation "AspNetUsers" does not exist`, перезапусти `api`:

```powershell
kubectl rollout restart -n tinterest deploy/api
kubectl rollout status -n tinterest deploy/api
kubectl logs -n tinterest deploy/api --tail=120
```

## 8. Заполнение базы тестовыми пользователями

Для тестовых пользователей используется endpoint:

```text
POST /api/TestUsers/create
```

Он защищен заголовком:

```text
X-Internal-Api-Key
```

Скрипт:

```text
my-react-app/backend/TInterestAPI/seed-test-users.ps1
```

Создать 250 тестовых пользователей через публичный домен:

```powershell
$env:KUBECONFIG="$HOME\.kube\tinterest-k3s.yaml"

$secretLine = Select-String -Path .\my-react-app\k8s\app-secret.yaml -Pattern '^\s*INTERNAL_API_KEY\s*:' | Select-Object -First 1
$internalKey = ($secretLine.Line -replace '^\s*INTERNAL_API_KEY\s*:\s*', '').Trim().Trim('"').Trim("'")

.\my-react-app\backend\TInterestAPI\seed-test-users.ps1 `
  -Count 250 `
  -StartIndex 10001 `
  -BaseUrl "https://tinterest.safronspace.ru" `
  -InternalApiKey $internalKey `
  -Password "Qwerty123!"
```

Пользователи будут иметь email:

```text
seed_10001@test.ru ... seed_10250@test.ru
```

Пароль у всех:

```text
Qwerty123!
```

Проверить количество созданных пользователей:

```powershell
'select count(*) from "AspNetUsers" where "Email" between ''seed_10001@test.ru'' and ''seed_10250@test.ru'';' |
  kubectl exec -i -n tinterest deploy/db -- psql -U postgres -d tinterest -t
```

Ожидаемый результат:

```text
250
```

## 9. Полезные команды диагностики

Логи backend:

```powershell
kubectl logs -n tinterest deploy/api --tail=150
```

Логи frontend:

```powershell
kubectl logs -n tinterest deploy/frontend --tail=100
```

Проверить сервисы:

```powershell
kubectl get svc -n tinterest
```

Проверить переменные окружения `api` без вывода секретов:

```powershell
kubectl exec -n tinterest deploy/api -- printenv | Select-String "ASPNETCORE|App__BaseUrl|CORS_ORIGINS|SmtpSettings__Host|SmtpSettings__Port"
```

Проверить сайт:

```powershell
curl.exe -I https://tinterest.safronspace.ru
```
