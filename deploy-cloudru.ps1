<#
Build + push Docker images and roll out updates to Cloud.ru MK8s.

Usage:
  # All services (default): api, messenger, notificationservice, frontend
  .\deploy-cloudru.ps1

  # Only backend services
  .\deploy-cloudru.ps1 -Services api,messenger,notificationservice

  # Only deploy already-built tag
  .\deploy-cloudru.ps1 -Tag 20260218-074922 -DeployOnly

Notes:
  - Requires Docker Desktop (or other Docker daemon) running.
  - Requires docker to be logged in to the registry (tinterest.cr.cloud.ru) if it's private.
  - Uses .\cloudru-kubectl.ps1 for kubectl auth (cloudlogin exec plugin).
#>

[CmdletBinding()]
param(
  [string]$Tag = (Get-Date -Format "yyyyMMdd-HHmmss"),
  [string]$Registry = "tinterest.cr.cloud.ru",
  [string]$Namespace = "tinterest",
  [string]$Kubeconfig = "C:\Users\egor-\Downloads\tinterest-k8s_kubeconfig",
  [string[]]$Services = @("api", "messenger", "notificationservice", "frontend"),
  [switch]$BuildOnly,
  [switch]$PushOnly,
  [switch]$DeployOnly,
  [switch]$SkipDockerStart,
  [switch]$SkipRolloutWait,
  [int]$RolloutTimeoutSec = 300,

  # Optional frontend build-time overrides (usually leave empty to use nginx same-origin routing).
  [string]$FrontendApiUrl = "",
  [string]$FrontendMessengerUrl = "",
  [string]$FrontendNotificationUrl = ""
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Write-Step([string]$msg) {
  $ts = Get-Date -Format "HH:mm:ss"
  Write-Host "[$ts] $msg"
}

function Ensure-DockerRunning {
  param([switch]$NoStart)

  try {
    docker version 1>$null 2>$null
    if ($LASTEXITCODE -eq 0) { return }
  } catch { }

  if ($NoStart) {
    throw "Docker daemon is not running. Start Docker Desktop and re-run."
  }

  $dockerDesktop = "C:\Program Files\Docker\Docker\Docker Desktop.exe"
  if (Test-Path -LiteralPath $dockerDesktop) {
    Write-Step "Starting Docker Desktop..."
    Start-Process $dockerDesktop | Out-Null
  } else {
    throw "Docker Desktop not found at: $dockerDesktop"
  }

  $deadline = (Get-Date).AddMinutes(3)
  while ((Get-Date) -lt $deadline) {
    Start-Sleep -Seconds 2
    try {
      docker version 1>$null 2>$null
      if ($LASTEXITCODE -eq 0) { return }
    } catch { }
  }

  throw "Docker daemon did not become ready in time."
}

function Require-Tool([string]$name) {
  if (-not (Get-Command $name -ErrorAction SilentlyContinue)) {
    throw "$name not found on PATH"
  }
}

function Invoke-Kubectl([string]$cmd) {
  $scriptPath = Join-Path $PSScriptRoot "cloudru-kubectl.ps1"
  if (-not (Test-Path -LiteralPath $scriptPath)) {
    throw "cloudru-kubectl.ps1 not found next to deploy script: $scriptPath"
  }

  & $scriptPath -Kubeconfig $Kubeconfig -Cmd $cmd
  if ($LASTEXITCODE -ne 0) {
    throw "kubectl failed: $cmd"
  }
}

$modeCount = ([int]$BuildOnly.IsPresent) + ([int]$PushOnly.IsPresent) + ([int]$DeployOnly.IsPresent)
if ($modeCount -gt 1) {
  throw "Use at most one of: -BuildOnly, -PushOnly, -DeployOnly"
}

$doBuild = -not $PushOnly -and -not $DeployOnly
$doPush = -not $BuildOnly -and -not $DeployOnly
$doDeploy = -not $BuildOnly -and -not $PushOnly

Require-Tool "docker"
Ensure-DockerRunning -NoStart:$SkipDockerStart

$all = @(
  @{
    Name = "api"
    Repo = "tinterest-api"
    Dockerfile = "my-react-app/backend/TInterestAPI/Dockerfile"
    Context = "my-react-app/backend/TInterestAPI"
    Deployment = "api"
    Container = "api"
    BuildArgs = @{}
  },
  @{
    Name = "messenger"
    Repo = "tinterest-messenger"
    Dockerfile = "my-react-app/backend/MessengerService/Dockerfile"
    Context = "my-react-app/backend/MessengerService"
    Deployment = "messenger"
    Container = "messenger"
    BuildArgs = @{}
  },
  @{
    Name = "notificationservice"
    Repo = "tinterest-notification"
    Dockerfile = "my-react-app/backend/NotificationService/Dockerfile"
    Context = "my-react-app/backend/NotificationService"
    Deployment = "notificationservice"
    Container = "notificationservice"
    BuildArgs = @{}
  },
  @{
    Name = "frontend"
    Repo = "tinterest-frontend"
    Dockerfile = "my-react-app/frontend/Dockerfile"
    Context = "my-react-app/frontend"
    Deployment = "frontend"
    Container = "frontend"
    BuildArgs = @{
      REACT_APP_API_URL = $FrontendApiUrl
      REACT_APP_MESSENGER_API_URL = $FrontendMessengerUrl
      REACT_APP_NOTIFICATION_API_URL = $FrontendNotificationUrl
    }
  }
)

$selected = @{}
foreach ($s in $Services) { $selected[$s.ToLowerInvariant()] = $true }
$items = $all | Where-Object { $selected.ContainsKey($_.Name) }

if (-not $items -or $items.Count -eq 0) {
  throw "No matching services selected. Available: api, messenger, notificationservice, frontend"
}

Write-Step "Tag: $Tag"
Write-Step ("Services: " + ($items.Name -join ", "))

foreach ($it in $items) {
  $image = "$Registry/$($it.Repo):$Tag"

  if ($doBuild) {
    Write-Step "Build $($it.Name) -> $image"
    $args = @("build", "-f", $it.Dockerfile, "-t", $image)

    foreach ($kv in $it.BuildArgs.GetEnumerator()) {
      # Passing empty build-args is OK; React config falls back to defaults.
      $args += @("--build-arg", "$($kv.Key)=$($kv.Value)")
    }

    $args += $it.Context

    & docker @args
    if ($LASTEXITCODE -ne 0) { throw "docker build failed for $($it.Name)" }
  }

  if ($doPush) {
    Write-Step "Push $image"
    & docker push $image
    if ($LASTEXITCODE -ne 0) {
      throw "docker push failed for $($it.Name). If unauthorized: run 'docker login $Registry' and retry."
    }
  }

  if ($doDeploy) {
    Write-Step "Deploy $($it.Name) -> deployment/$($it.Deployment)"
    Invoke-Kubectl "-n $Namespace set image deployment/$($it.Deployment) $($it.Container)=$image"

    if (-not $SkipRolloutWait) {
      Invoke-Kubectl "-n $Namespace rollout status deployment/$($it.Deployment) --timeout=${RolloutTimeoutSec}s"
    }
  }
}

Write-Step "Done."
