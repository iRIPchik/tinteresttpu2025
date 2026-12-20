# Локальная наблюдаемость backend

Конфигурация в этой папке предназначена для отдельного локального Prometheus/Grafana профиля. Она не меняет текущие demo-контейнеры.

- `prometheus.yml` опрашивает `/metrics` на портах `7031–7034`.
- Grafana автоматически получает Prometheus datasource и dashboard.
- В labels используются только имена сервисов; user ID, conversation ID и другие персональные значения в labels не добавляются.
- Сервисы публикуют HTTP RED, matching/outbox, upload/SignalR, EF Core DB command и runtime/process metrics.
- `alerts.yml` содержит правила для недоступности сервисов, устойчивых 5xx, старения/dead-letter outbox, ошибок DB-команд и memory pressure.

Перед production нужно заменить `host.docker.internal` на service discovery/Kubernetes targets и подключить доставку уведомлений через Alertmanager. DB pool exhaustion требует отдельного PostgreSQL exporter или метрик пула конкретного драйвера; текущие DB command metrics показывают ошибки и latency, но не число занятых соединений.
