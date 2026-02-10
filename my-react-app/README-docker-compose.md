# Docker Compose Setup

To run the entire application (Frontend + Backend + Database), use Docker Compose at the root of the project (`my-react-app`).

## Prerequisites
- Docker Desktop installed and running.
- **IMPORTANT**: If you see errors like `input/output error` or `500 Internal Server Error`, please **restart Docker Desktop**.

## Running the App

1. Open a terminal in `my-react-app`.
2. Run:
   ```bash
   docker compose up --build
   ```
   (Add `-d` to run in background: `docker compose up --build -d`)

## Access Parameters

- **Frontend**: http://localhost:3000
- **Main API**: http://localhost:7031
- **Messenger API**: http://localhost:7032
- **Notification API**: http://localhost:7033
- **Database**: Port 5433 (User: `postgres`, Pass: `postgres`, DB: `tinterest`)

## Troubleshooting

- If the frontend fails to connect to backend, ensure all containers are running (`docker ps`).
- Check logs: `docker compose logs -f`
