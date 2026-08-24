# TInterest: работа с Kubernetes на домашнем сервере

Актуальная схема:

- кластер: домашний `k3s`
- namespace приложения: `tinterest`
- сайт: `https://tinterest.safronspace.ru`
- frontend внутри сервера: `http://127.0.0.1:30080`
- публичный прокси: Caddy -> `127.0.0.1:30080`
- база: `postgres:16` внутри k3s
- сервисы приложения: `api`, `frontend`, `messenger`, `notificationservice`
- база `db` отдельно, обычными кнопками сайта не останавливается

## 1. Подключение к Kubernetes

Файл kubeconfig на Windows:

```text
C:\Users\safron\.kube\tinterest-k3s.yaml
```

Он настроен на локальный адрес:

```text
https://127.0.0.1:16443
```
11,835
Это сделано специально: прямой порт Kubernetes API `6443` наружу не открыт. Для работы нужен SSH-туннель.

### Открыть SSH-туннель

Открой отдельное окно PowerShell и оставь его открытым:

```powershell
ssh -i $env:USERPROFILE\.ssh\safron_server_ed25519 `
  -p 2222 `
  -L 16443:127.0.0.1:6443 `
  safron@90.188.3.104
```

Проверка во втором PowerShell:

```powershell
kubectl --kubeconfig $HOME\.kube\tinterest-k3s.yaml get ns
```

Должен быть namespace:

```text
tinterest
```

Чтобы не писать `--kubeconfig` каждый раз:

```powershell
$env:KUBECONFIG="$HOME\.kube\tinterest-k3s.yaml"
kubectl get pods -n tinterest
```

### Быстрый скрипт туннеля

Создать:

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

## 2. Lens

В Lens добавь kubeconfig:

```text
C:\Users\safron\.kube\tinterest-k3s.yaml
```

Lens видит кластер только пока открыт SSH-туннель.

Если в Lens видны только:

```text
default
kube-system
kube-public
kube-node-lease
```

а `tinterest` нет, значит:

- туннель не открыт;
- Lens смотрит не тот kubeconfig;
- текущий kubeconfig указывает не на тот кластер.

Проверка в терминале Lens:

```powershell
kubectl get ns
kubectl get pods -n tinterest
```

В Lens полезные разделы:

- `Workloads -> Pods`
- `Workloads -> Deployments`
- `Network -> Services`
- `Storage -> Persistent Volume Claims`
- `Config -> ConfigMaps`
- `Config -> Secrets`

## 3. Проверка состояния приложения

На Windows, после поднятия туннеля:

```powershell
$env:KUBECONFIG="$HOME\.kube\tinterest-k3s.yaml"

kubectl get pods -n tinterest
kubectl get deploy -n tinterest
kubectl get svc -n tinterest
kubectl get pvc -n tinterest
```

Нормально, когда pods имеют статус `Running`:

```text
api
db
frontend
messenger
notificationservice
```

Проверить сайт:

```powershell
curl.exe -I https://tinterest.safronspace.ru
```

На сервере:

```bash
curl -I http://127.0.0.1:30080
curl -I https://tinterest.safronspace.ru
```

## 4. Секреты

Файл реальных секретов:

```text
my-react-app/k8s/app-secret.yaml
```

Он не должен коммититься в git.

Если файла нет:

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

Применить секреты:

```powershell
kubectl apply -f .\my-react-app\k8s\app-secret.yaml
```

После изменения секретов перезапусти backend-сервисы:

```powershell
kubectl rollout restart -n tinterest deploy/api
kubectl rollout restart -n tinterest deploy/messenger
kubectl rollout restart -n tinterest deploy/notificationservice
```

## 5. ConfigMap и домен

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

Применить config:

```powershell
kubectl apply -f .\my-react-app\k8s\app-config.yaml
kubectl rollout restart -n tinterest deploy/api
kubectl rollout status -n tinterest deploy/api
```

Если домен меняется, обязательно менять:

- `CORS_ORIGINS`
- `App__BaseUrl`
- Caddyfile на сервере
- DNS-запись

## 6. Первый деплой манифестов

Из корня репозитория:

```powershell
cd C:\Users\safron\Documents\GitHub\tinteresttpu2025
$env:KUBECONFIG="$HOME\.kube\tinterest-k3s.yaml"

kubectl apply -f .\my-react-app\k8s\namespace.yaml
kubectl apply -f .\my-react-app\k8s\postgres-init-configmap.yaml
kubectl apply -f .\my-react-app\k8s\app-secret.yaml
kubectl apply -f .\my-react-app\k8s\app-config.yaml
kubectl apply -f .\my-react-app\k8s\postgres.yaml
kubectl apply -f .\my-react-app\k8s\backend.yaml
kubectl apply -f .\my-react-app\k8s\frontend.yaml
```

Проверить rollout:

```powershell
kubectl rollout status -n tinterest deploy/db
kubectl rollout status -n tinterest deploy/api
kubectl rollout status -n tinterest deploy/messenger
kubectl rollout status -n tinterest deploy/notificationservice
kubectl rollout status -n tinterest deploy/frontend
```

## 7. Сборка и публикация Docker-образов

В манифестах могут стоять временные имена вида:

```text
safron300/tinterest-api:latest
```

Задай registry и tag:

```powershell
cd C:\Users\safron\Documents\GitHub\tinteresttpu2025
$env:REGISTRY="safron300"
$env:TAG="2026-05-12"
```

Собрать образы:

```powershell
docker build -t "$env:REGISTRY/tinterest-api:$env:TAG" .\my-react-app\backend\TInterestAPI
docker build -t "$env:REGISTRY/tinterest-messenger:$env:TAG" .\my-react-app\backend\MessengerService
docker build -t "$env:REGISTRY/tinterest-notifications:$env:TAG" .\my-react-app\backend\NotificationService
docker build -t "$env:REGISTRY/tinterest-storage:$env:TAG" .\my-react-app\backend\StorageService
docker build -t "$env:REGISTRY/tinterest-frontend:$env:TAG" .\my-react-app\frontend
```

Если Docker Hub еще не залогинен:

```powershell
docker login
```

Запушить:

```powershell
docker push "$env:REGISTRY/tinterest-api:$env:TAG"
docker push "$env:REGISTRY/tinterest-messenger:$env:TAG"
docker push "$env:REGISTRY/tinterest-notifications:$env:TAG"
docker push "$env:REGISTRY/tinterest-storage:$env:TAG"
docker push "$env:REGISTRY/tinterest-frontend:$env:TAG"
```

Обновить images в кластере:

```powershell
kubectl -n tinterest set image deployment/api api="$env:REGISTRY/tinterest-api:$env:TAG"
kubectl -n tinterest set image deployment/api seed-avatars="$env:REGISTRY/tinterest-api:$env:TAG"
kubectl -n tinterest set image deployment/messenger messenger="$env:REGISTRY/tinterest-messenger:$env:TAG"
kubectl -n tinterest set image deployment/notificationservice notificationservice="$env:REGISTRY/tinterest-notifications:$env:TAG"
kubectl -n tinterest set image deployment/storageservice storageservice="$env:REGISTRY/tinterest-storage:$env:TAG"
kubectl -n tinterest set image deployment/frontend frontend="$env:REGISTRY/tinterest-frontend:$env:TAG"
```

Проверить:

```powershell
kubectl rollout status -n tinterest deploy/api
kubectl rollout status -n tinterest deploy/messenger
kubectl rollout status -n tinterest deploy/notificationservice
kubectl rollout status -n tinterest deploy/storageservice
kubectl rollout status -n tinterest deploy/frontend
```

## 8. Типовой сценарий обновления кода

Если изменился только frontend:

```powershell
cd C:\Users\safron\Documents\GitHub\tinteresttpu2025
$env:REGISTRY="safron300"
$env:TAG="2026-05-12-frontend"

docker build -t "$env:REGISTRY/tinterest-frontend:$env:TAG" .\my-react-app\frontend
docker push "$env:REGISTRY/tinterest-frontend:$env:TAG"
kubectl -n tinterest set image deployment/frontend frontend="$env:REGISTRY/tinterest-frontend:$env:TAG"
kubectl rollout status -n tinterest deploy/frontend
```

Если изменился только API:

```powershell
cd C:\Users\safron\Documents\GitHub\tinteresttpu2025
$env:REGISTRY="safron300"
$env:TAG="2026-05-12-api"

docker build -t "$env:REGISTRY/tinterest-api:$env:TAG" .\my-react-app\backend\TInterestAPI
docker push "$env:REGISTRY/tinterest-api:$env:TAG"
kubectl -n tinterest set image deployment/api api="$env:REGISTRY/tinterest-api:$env:TAG"
kubectl -n tinterest set image deployment/api seed-avatars="$env:REGISTRY/tinterest-api:$env:TAG"
kubectl rollout status -n tinterest deploy/api
```

Если изменились YAML-манифесты:

```powershell
kubectl apply -f .\my-react-app\k8s\app-config.yaml
kubectl apply -f .\my-react-app\k8s\backend.yaml
kubectl apply -f .\my-react-app\k8s\frontend.yaml
```

## 9. Включение и остановка сайта

Включить TInterest:

```powershell
kubectl scale -n tinterest deploy/api deploy/frontend deploy/messenger deploy/notificationservice --replicas=1
```

Остановить TInterest без остановки базы:

```powershell
kubectl scale -n tinterest deploy/api deploy/frontend deploy/messenger deploy/notificationservice --replicas=0
```

Базу `db` не останавливать без причины.

В VK-боте для сервера есть меню:

```text
Сайт -> Включить TInterest
Сайт -> Остановить TInterest
```

Обычные пользователи могут включать и останавливать сайт.

Админские функции в VK-боте:

```text
TInterest статус
Рестарт TInterest
Логи TInterest API
Логи TInterest Frontend
```

## 10. Caddy

На сервере Caddy проксирует домен на NodePort frontend:

```text
https://tinterest.safronspace.ru -> 127.0.0.1:30080
```

Файл:

```bash
/etc/caddy/Caddyfile
```

Блок:

```caddy
tinterest.safronspace.ru {
        reverse_proxy 127.0.0.1:30080

        header {
                Strict-Transport-Security "max-age=15552000; includeSubDomains"
        }
}
```

Проверить и перезагрузить:

```bash
sudo caddy validate --config /etc/caddy/Caddyfile
sudo systemctl reload caddy
```

Проверки:

```bash
curl -I http://127.0.0.1:30080
curl -I -H "Host: tinterest.safronspace.ru" http://127.0.0.1
curl -I https://tinterest.safronspace.ru
```

Если `https://tinterest.safronspace.ru` дает `502`, сначала проверить:

```bash
sudo systemctl status k3s --no-pager
sudo k3s kubectl get pods -n tinterest
curl -I http://127.0.0.1:30080
```

## 11. DNS

Для поддомена должна быть DNS-запись:

```text
A  tinterest  90.188.3.104
```

Проверить:

```powershell
nslookup tinterest.safronspace.ru 1.1.1.1
```

Ожидаемый адрес:

```text
90.188.3.104
```

## 12. Миграции базы

В `backend.yaml` включено:

```yaml
APPLY_MIGRATIONS: "true"
```

`api`, `messenger` и `notificationservice` применяют EF Core migrations при старте.

Проверить таблицы:

```powershell
kubectl exec -n tinterest deploy/db -- psql -U postgres -d tinterest -c "\dt"
```

Если регистрация падает с:

```text
relation "AspNetUsers" does not exist
```

перезапусти API:

```powershell
kubectl rollout restart -n tinterest deploy/api
kubectl rollout status -n tinterest deploy/api
kubectl logs -n tinterest deploy/api --tail=120
```

## 13. Заполнение базы тестовыми пользователями

Скрипт:

```text
my-react-app/backend/TInterestAPI/seed-test-users.ps1
```

Endpoint:

```text
POST /api/TestUsers/create
```

Защита:

```text
X-Internal-Api-Key
```

Создать 250 тестовых пользователей:

```powershell
$secretLine = Select-String -Path .\my-react-app\k8s\app-secret.yaml -Pattern '^\s*INTERNAL_API_KEY\s*:' | Select-Object -First 1
$internalKey = ($secretLine.Line -replace '^\s*INTERNAL_API_KEY\s*:\s*', '').Trim().Trim('"').Trim("'")

.\my-react-app\backend\TInterestAPI\seed-test-users.ps1 `
  -Count 250 `
  -StartIndex 1    `
  -BaseUrl "https://tinterest.safronspace.ru" `
  -InternalApiKey $internalKey `
  -Password "Qwerty123!"
```

Созданные пользователи:

```text
seed_10001@test.ru ... seed_10250@test.ru
```

Пароль:

```text
Qwerty123!
```

Проверить количество:

```powershell
'select count(*) from "AspNetUsers" where "Email" between ''seed_10001@test.ru'' and ''seed_10250@test.ru'';' |
  kubectl exec -i -n tinterest deploy/db -- psql -U postgres -d tinterest -t
```

Ожидаемо:

```text
250
```

## 14. Логи и диагностика

Логи API:

```powershell
kubectl logs -n tinterest deploy/api --tail=150
```

Логи frontend:

```powershell
kubectl logs -n tinterest deploy/frontend --tail=100
```

Логи messenger:

```powershell
kubectl logs -n tinterest deploy/messenger --tail=100
```

Логи notificationservice:

```powershell
kubectl logs -n tinterest deploy/notificationservice --tail=100
```

Описание pod:

```powershell
kubectl describe pod -n tinterest -l app=api
```

Проверить env без секретов:

```powershell
kubectl exec -n tinterest deploy/api -- printenv | Select-String "ASPNETCORE|App__BaseUrl|CORS_ORIGINS|SmtpSettings__Host|SmtpSettings__Port|APPLY_MIGRATIONS"
```

Проверить deployments:

```powershell
kubectl get deploy -n tinterest -o wide
```

Проверить events:

```powershell
kubectl get events -n tinterest --sort-by=.lastTimestamp
```

## 15. k3s на сервере

Зайти на сервер:

```powershell
ssh -i $env:USERPROFILE\.ssh\safron_server_ed25519 -p 2222 safron@90.188.3.104
```

Проверить k3s:

```bash
sudo systemctl status k3s --no-pager
```

Запустить:

```bash
sudo systemctl start k3s
```

Включить автозапуск:

```bash
sudo systemctl enable k3s
```

Проверить Kubernetes с сервера:

```bash
sudo k3s kubectl get pods -n tinterest
sudo k3s kubectl get svc -n tinterest
```

## 16. Tailscale и внешний SSH

Рабочий внешний SSH:

```powershell
ssh -i $env:USERPROFILE\.ssh\safron_server_ed25519 -p 2222 safron@90.188.3.104
```

Tailscale-адрес сервера:

```text
100.106.97.40
```

Если Tailscale снова появляется онлайн и отваливается, на сервере помогает:

```bash
sudo tailscale set --port=41641
sudo tailscale set --netfilter-mode=on
sudo systemctl restart tailscaled
sudo tailscale up --reset
```

В серверном VK-боте есть админская команда:

```text
/tailscale_fix
```

И проверка:

```text
/tailscale_status
```

Проверки на Windows:

```powershell
tailscale status
tailscale ping 100.106.97.40
Test-NetConnection 100.106.97.40 -Port 22
```

Для Lens и kubectl можно не использовать Tailscale, а держать туннель через внешний SSH `90.188.3.104:2222`.

## 17. Частые проблемы

### В Lens нет namespace `tinterest`

Проверить:

```powershell
kubectl --kubeconfig $HOME\.kube\tinterest-k3s.yaml get ns
```

Если ошибка подключения к `127.0.0.1:16443`, значит не открыт SSH-туннель.

### Сайт дает `502 Bad Gateway`

Проверить на сервере:

```bash
sudo systemctl status k3s --no-pager
sudo k3s kubectl get pods -n tinterest
curl -I http://127.0.0.1:30080
```

Если `k3s` выключен:

```bash
sudo systemctl start k3s
```

Если pods остановлены:

```bash
sudo k3s kubectl scale -n tinterest deploy/api deploy/frontend deploy/messenger deploy/notificationservice --replicas=1
```

### Регистрация возвращает 500

Смотреть логи:

```powershell
kubectl logs -n tinterest deploy/api --tail=200
```

Если ошибка про `AspNetUsers`, см. раздел миграций.

### Регистрация зависает или возвращает 504

Проверить SMTP-настройки в:

```text
app-config.yaml
app-secret.yaml
```

И логи:

```powershell
kubectl logs -n tinterest deploy/api --tail=200
```
