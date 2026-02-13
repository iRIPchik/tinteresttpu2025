[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$RegistryId,

    [string]$ImageTag = "",
    [string]$FrontendApiUrl = "",
    [string]$FrontendMessengerApiUrl = "/messenger",
    [string]$FrontendNotificationApiUrl = "/notifications"
)

$ErrorActionPreference = "Stop"
$scriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$projectRoot = (Resolve-Path (Join-Path $scriptRoot "..\..")).Path

if ([string]::IsNullOrWhiteSpace($ImageTag)) {
    $ImageTag = Get-Date -Format "yyyyMMdd-HHmmss"
}

$registryPrefix = "cr.yandex/$RegistryId"

function Invoke-Step {
    param(
        [Parameter(Mandatory = $true)]
        [string[]]$Command
    )

    Write-Host ("`n> " + ($Command -join " "))
    & $Command[0] $Command[1..($Command.Length - 1)]
    if ($LASTEXITCODE -ne 0) {
        throw "Command failed with exit code $LASTEXITCODE"
    }
}

Invoke-Step -Command @(
    "docker", "build",
    "-t", "$registryPrefix/tinterest-api:$ImageTag",
    "-f", (Join-Path $projectRoot "backend/TInterestAPI/Dockerfile"),
    (Join-Path $projectRoot "backend/TInterestAPI")
)

Invoke-Step -Command @(
    "docker", "build",
    "-t", "$registryPrefix/tinterest-messenger:$ImageTag",
    "-f", (Join-Path $projectRoot "backend/MessengerService/Dockerfile"),
    (Join-Path $projectRoot "backend/MessengerService")
)

Invoke-Step -Command @(
    "docker", "build",
    "-t", "$registryPrefix/tinterest-notification:$ImageTag",
    "-f", (Join-Path $projectRoot "backend/NotificationService/Dockerfile"),
    (Join-Path $projectRoot "backend/NotificationService")
)

Invoke-Step -Command @(
    "docker", "build",
    "-t", "$registryPrefix/tinterest-frontend:$ImageTag",
    "--build-arg", "REACT_APP_API_URL=$FrontendApiUrl",
    "--build-arg", "REACT_APP_MESSENGER_API_URL=$FrontendMessengerApiUrl",
    "--build-arg", "REACT_APP_NOTIFICATION_API_URL=$FrontendNotificationApiUrl",
    "-f", (Join-Path $projectRoot "frontend/Dockerfile"),
    (Join-Path $projectRoot "frontend")
)

Invoke-Step -Command @("docker", "push", "$registryPrefix/tinterest-api:$ImageTag")
Invoke-Step -Command @("docker", "push", "$registryPrefix/tinterest-messenger:$ImageTag")
Invoke-Step -Command @("docker", "push", "$registryPrefix/tinterest-notification:$ImageTag")
Invoke-Step -Command @("docker", "push", "$registryPrefix/tinterest-frontend:$ImageTag")

Write-Host ""
Write-Host "Done. Image tag: $ImageTag"
