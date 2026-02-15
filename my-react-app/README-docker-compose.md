# Docker Compose Setup

To run the entire application (Frontend + Backend + Database), use Docker Compose at the root of the project (`my-react-app`).

## Prerequisites
- Docker Desktop installed and running.
- **IMPORTANT**: If you see errors like `input/output error` or `500 Internal Server Error`, please **restart Docker Desktop**.

## Running the App

1. Open a terminal in `my-react-app`.
2. Optional: create `.env` file (recommended for real deployments). For local dev, `docker-compose.yml` has safe dev defaults so you can run without `.env`.
   ```env
   JWT_KEY=your-long-random-jwt-key
   NOTIFICATION_INTERNAL_API_KEY=your-internal-api-key
   CORS_ORIGINS=https://your-domain.ru,https://www.your-domain.ru
   REACT_APP_API_URL=
   REACT_APP_MESSENGER_API_URL=/messenger
   REACT_APP_NOTIFICATION_API_URL=/notifications
   ```
   `REACT_APP_API_URL=` (empty) is intentional: frontend calls main API via same domain and nginx proxy.
3. Run:
   ```bash
   docker compose up --build
   ```
   (Add `-d` to run in background: `docker compose up --build -d`)

## Access Parameters

- **Frontend**: http://localhost:3000
- **Main API (direct)**: http://localhost:7031
- **Messenger API (direct)**: http://localhost:7032
- **Notification API (direct)**: http://localhost:7033
- **MailHog (dev mailbox)**: http://localhost:8025
- **Database**: Port 5433 (User: `postgres`, Pass: `postgres`, DB: `tinterest`)

On server, frontend container proxies internal requests:
- `/api/*` -> `api:7031`
- `/messenger/api/*` and `/uploads/*` -> `messenger:7032`
- `/notifications/api/*` -> `notificationservice:7033`

## Troubleshooting

- If the frontend fails to connect to backend, ensure all containers are running (`docker ps`).
- Check logs: `docker compose logs -f`
