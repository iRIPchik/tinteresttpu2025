[CmdletBinding()]
param(
  # Yandex Container Registry ID (cr.yandex/<RegistryId>/...)
  [string]$RegistryId = "crp3ppdf2oi01k4vrvkq",

  # Managed Kubernetes cluster id or name (used only if kubectl is not connected).
  [string]$ClusterIdOrName = "catm7tmp62iutooaft27",

  [string]$Namespace = "tinterest",

  # Image tag; default is timestamp.
  [string]$ImageTag = "",

  # Optional explicit path to yc.exe (helps when yc isn't in PATH).
  [string]$YcPath = "",

  # Frontend build args (React). Leave empty for same-origin (/api, /messenger, /notifications via ingress).
  [string]$FrontendApiUrl = "",
  [string]$FrontendMessengerApiUrl = "/messenger",
  [string]$FrontendNotificationApiUrl = "/notifications",

  # If Docker Hub occasionally fails, try pulling base images first.
  [switch]$PrePullDockerHubBases,

  # Refresh regcred with IAM token (use if you see ImagePullBackOff / unauthorized).
  [switch]$RefreshRegcred
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path

function Require-Binary {
  param([Parameter(Mandatory = $true)][string]$Name)
  if (-not (Get-Command $Name -ErrorAction SilentlyContinue)) {
    throw "Required binary not found in PATH: $Name"
  }
}

function Invoke-Step {
  param([Parameter(Mandatory = $true)][string[]]$Command)

  Write-Host ("`n> " + ($Command -join " "))
  & $Command[0] $Command[1..($Command.Length - 1)]
  if ($LASTEXITCODE -ne 0) {
    throw "Command failed with exit code $LASTEXITCODE"
  }
}

if ([string]::IsNullOrWhiteSpace($ImageTag)) {
  $ImageTag = Get-Date -Format "yyyyMMdd-HHmm"
}

Require-Binary -Name "kubectl"
Require-Binary -Name "docker"

if (-not $env:YC_CLI_INITIALIZATION_SILENCE) {
  $env:YC_CLI_INITIALIZATION_SILENCE = "true"
}

# Resolve yc path (either from PATH or default installation dir).
$ycCmd = $null
if (-not [string]::IsNullOrWhiteSpace($YcPath)) {
  if (-not (Test-Path -LiteralPath $YcPath)) {
    throw "yc not found at YcPath: $YcPath"
  }
  $ycCmd = $YcPath
}
else {
  $ycFromPath = Get-Command "yc" -ErrorAction SilentlyContinue
  if ($ycFromPath) {
    $ycCmd = $ycFromPath.Source
  }
  else {
    $defaultYc = Join-Path $env:USERPROFILE "yandex-cloud\\bin\\yc.exe"
    if (Test-Path -LiteralPath $defaultYc) {
      $ycCmd = $defaultYc
    }
  }
}

if (-not $ycCmd) {
  throw "yc not found. Add it to PATH or pass -YcPath 'C:\\Users\\<you>\\yandex-cloud\\bin\\yc.exe'"
}

# Ensure kubectl can reach cluster; if not, fetch credentials via yc.
$canTalkToCluster = $false
try {
  $null = kubectl get ns --request-timeout=10s 2>$null
  if ($LASTEXITCODE -eq 0) { $canTalkToCluster = $true }
} catch { }

if (-not $canTalkToCluster) {
  Invoke-Step -Command @(
    $ycCmd, "managed-kubernetes", "cluster", "get-credentials",
    $ClusterIdOrName, "--external", "--force"
  )
}
else {
  Write-Host "`n> kubectl already connected (skipping get-credentials)"
}

# Configure docker auth for YCR pushes.
Invoke-Step -Command @($ycCmd, "container", "registry", "configure-docker")

if ($PrePullDockerHubBases) {
  # Best-effort: improves reliability when hub is flaky.
  Write-Host "`n> Pre-pulling Docker Hub base images (best-effort)"
  try { docker pull node:20-alpine | Out-Null } catch { }
  try { docker pull nginx:alpine | Out-Null } catch { }
}

$buildPush = Join-Path $root "k8s\\yandex\\build-and-push-images.ps1"
if (-not (Test-Path -LiteralPath $buildPush)) {
  throw "Build/push script not found: $buildPush"
}

Invoke-Step -Command @(
  "powershell", "-NoProfile", "-ExecutionPolicy", "Bypass",
  "-File", $buildPush,
  "-RegistryId", $RegistryId,
  "-ImageTag", $ImageTag,
  "-FrontendApiUrl", $FrontendApiUrl,
  "-FrontendMessengerApiUrl", $FrontendMessengerApiUrl,
  "-FrontendNotificationApiUrl", $FrontendNotificationApiUrl
)

if ($RefreshRegcred) {
  $iam = (& $ycCmd iam create-token)
  if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($iam)) {
    throw "Failed to create IAM token for regcred"
  }

  # Do not print $iam. Apply secret via pipeline.
  $secretYaml = kubectl -n $Namespace create secret docker-registry regcred `
    --docker-server=cr.yandex `
    --docker-username=iam `
    --docker-password=$iam `
    --dry-run=client -o yaml
  if ($LASTEXITCODE -ne 0) { throw "Failed to build regcred secret manifest" }

  $secretYaml | kubectl apply -f -
  if ($LASTEXITCODE -ne 0) { throw "Failed to apply regcred secret" }
}

$reg = "cr.yandex/$RegistryId"

Invoke-Step -Command @("kubectl", "-n", $Namespace, "set", "image", "deployment/api", "api=$reg/tinterest-api:$ImageTag")
Invoke-Step -Command @("kubectl", "-n", $Namespace, "set", "image", "deployment/messenger", "messenger=$reg/tinterest-messenger:$ImageTag")
Invoke-Step -Command @("kubectl", "-n", $Namespace, "set", "image", "deployment/notificationservice", "notificationservice=$reg/tinterest-notification:$ImageTag")
Invoke-Step -Command @("kubectl", "-n", $Namespace, "set", "image", "deployment/frontend", "frontend=$reg/tinterest-frontend:$ImageTag")

Invoke-Step -Command @("kubectl", "-n", $Namespace, "rollout", "status", "deployment/api")
Invoke-Step -Command @("kubectl", "-n", $Namespace, "rollout", "status", "deployment/messenger")
Invoke-Step -Command @("kubectl", "-n", $Namespace, "rollout", "status", "deployment/notificationservice")
Invoke-Step -Command @("kubectl", "-n", $Namespace, "rollout", "status", "deployment/frontend")

Write-Host ""
Write-Host "Done."
Write-Host "Namespace: $Namespace"
Write-Host "Tag: $ImageTag"
