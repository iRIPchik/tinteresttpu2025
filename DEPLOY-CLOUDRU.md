# Deploy To Cloud.ru (MK8s) From This Repo

This repo includes a single script that builds, pushes and rolls out a new version of:

- `api` (`tinterest-api`)
- `messenger` (`tinterest-messenger`)
- `notificationservice` (`tinterest-notification`)
- `frontend` (`tinterest-frontend`)

## Prerequisites

1. Docker Desktop (or any Docker daemon) running.
2. Registry login (only if your registry is private):
   - `docker login tinterest.cr.cloud.ru`
3. `kubectl` installed and on `PATH`.
4. `cloudlogin.exe` installed (used by `cloudru-kubectl.ps1`).
5. Kubeconfig downloaded from Cloud.ru console:
   - default path in scripts: `C:\Users\egor-\Downloads\tinterest-k8s_kubeconfig`

## One-Command Deploy (build + push + rollout)

From repo root:

```powershell
.\deploy-cloudru.ps1
```

It will create a timestamp tag like `YYYYMMDD-HHMMSS` and apply it to all selected services.

## Deploy Only Backend

```powershell
.\deploy-cloudru.ps1 -Services api,messenger,notificationservice
```

## Re-Deploy An Existing Tag (no build/push)

```powershell
.\deploy-cloudru.ps1 -Tag 20260218-074922 -DeployOnly
```

## Frontend Build Args (usually not needed)

By default, frontend uses same-origin routing and nginx proxies `/api`, `/messenger`, `/notifications`.
If you need to override:

```powershell
.\deploy-cloudru.ps1 `
  -Services frontend `
  -FrontendApiUrl "https://tinterest.ru" `
  -FrontendMessengerUrl "/messenger" `
  -FrontendNotificationUrl "/notifications"
```

## Troubleshooting

- `docker push failed ... unauthorized`: run `docker login tinterest.cr.cloud.ru` and retry.
- `cloudlogin failed`: check `CLOUDRU_KEY_ID` / `CLOUDRU_SECRET_ID` env vars, or let `cloudru-kubectl.ps1` prompt you.
- Rollout stuck: inspect pods:
  - `.\cloudru-kubectl.cmd -n tinterest get pods -o wide`

