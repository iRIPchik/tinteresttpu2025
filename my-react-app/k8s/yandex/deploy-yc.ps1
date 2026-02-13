[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$RegistryId,

    [Parameter(Mandatory = $true)]
    [string]$ImageTag,

    [Parameter(Mandatory = $true)]
    [string]$PrimaryHost,

    [string]$WwwHost = "",
    [string]$Namespace = "tinterest",
    [string]$AlbGroup = "tinterest",
    [string]$AlbExternalIpv4 = "auto",
    [string]$AlbSubnets = "",
    [string]$AlbSecurityGroups = "",
    [string]$CertificateId = "",
    [string]$SecretsEnvFile = "app-secrets.env",
    [string]$DbCaFile = "root.crt",
    [string]$RegistryOauthToken = "",
    [string]$ManifestOutput = "tinterest.yc.generated.yaml"
)

$ErrorActionPreference = "Stop"
$scriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Path

function Require-Binary {
    param([string]$Name)
    if (-not (Get-Command $Name -ErrorAction SilentlyContinue)) {
        throw "Required binary not found: $Name"
    }
}

function Parse-EnvFile {
    param([Parameter(Mandatory = $true)][string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) {
        throw "Env file not found: $Path"
    }

    $result = @{}
    foreach ($line in Get-Content -LiteralPath $Path) {
        $trimmed = $line.Trim()
        if ([string]::IsNullOrWhiteSpace($trimmed)) { continue }
        if ($trimmed.StartsWith("#")) { continue }

        $parts = $trimmed.Split("=", 2)
        if ($parts.Count -ne 2) {
            throw "Invalid env line: $line"
        }
        $result[$parts[0].Trim()] = $parts[1]
    }
    return $result
}

Require-Binary -Name "kubectl"

if ([string]::IsNullOrWhiteSpace($WwwHost)) {
    $WwwHost = "www.$PrimaryHost"
}

$renderScript = Join-Path $scriptRoot "render-manifest.ps1"
if (-not (Test-Path -LiteralPath $renderScript)) {
    throw "Render script not found: $renderScript"
}

if (-not [System.IO.Path]::IsPathRooted($SecretsEnvFile)) {
    $SecretsEnvFile = Join-Path $scriptRoot $SecretsEnvFile
}

if (-not [System.IO.Path]::IsPathRooted($DbCaFile)) {
    $DbCaFile = Join-Path $scriptRoot $DbCaFile
}

if (-not [System.IO.Path]::IsPathRooted($ManifestOutput)) {
    $ManifestOutput = Join-Path $scriptRoot $ManifestOutput
}

& $renderScript `
    -RegistryId $RegistryId `
    -ImageTag $ImageTag `
    -PrimaryHost $PrimaryHost `
    -WwwHost $WwwHost `
    -Namespace $Namespace `
    -AlbGroup $AlbGroup `
    -AlbExternalIpv4 $AlbExternalIpv4 `
    -AlbSubnets $AlbSubnets `
    -AlbSecurityGroups $AlbSecurityGroups `
    -CertificateId $CertificateId `
    -OutputPath $ManifestOutput

if ($LASTEXITCODE -ne 0) {
    throw "Failed to render manifest"
}

kubectl create namespace $Namespace --dry-run=client -o yaml | kubectl apply -f -
if ($LASTEXITCODE -ne 0) {
    throw "Failed to create/apply namespace $Namespace"
}

if (-not [string]::IsNullOrWhiteSpace($RegistryOauthToken)) {
    kubectl create secret docker-registry regcred `
        --namespace $Namespace `
        --docker-server=cr.yandex `
        --docker-username=oauth `
        --docker-password=$RegistryOauthToken `
        --dry-run=client -o yaml | kubectl apply -f -

    if ($LASTEXITCODE -ne 0) {
        throw "Failed to create/update regcred secret"
    }
}
else {
    Write-Host "RegistryOauthToken is not set. regcred secret creation skipped."
    Write-Host "Create regcred manually before deploy if images are in private registry."
}

$secretMap = Parse-EnvFile -Path $SecretsEnvFile

$createSecretArgs = @(
    "create", "secret", "generic", "app-secrets",
    "--namespace", $Namespace
)

foreach ($entry in $secretMap.GetEnumerator()) {
    $createSecretArgs += "--from-literal=$($entry.Key)=$($entry.Value)"
}

$createSecretArgs += @("--dry-run=client", "-o", "yaml")

$secretYaml = & kubectl @createSecretArgs
if ($LASTEXITCODE -ne 0) {
    throw "Failed to build app-secrets manifest"
}

$secretYaml | kubectl apply -f -
if ($LASTEXITCODE -ne 0) {
    throw "Failed to apply app-secrets"
}

if (Test-Path -LiteralPath $DbCaFile) {
    kubectl create secret generic db-ca `
        --namespace $Namespace `
        --from-file=ca.pem=$DbCaFile `
        --dry-run=client -o yaml | kubectl apply -f -

    if ($LASTEXITCODE -ne 0) {
        throw "Failed to create/update db-ca secret"
    }
}
else {
    Write-Host "DB CA file not found at $DbCaFile. db-ca secret step skipped."
}

kubectl apply -f $ManifestOutput
if ($LASTEXITCODE -ne 0) {
    throw "Failed to apply manifest $ManifestOutput"
}

Write-Host ""
Write-Host "Deployment resources applied."
Write-Host "Manifest: $ManifestOutput"
Write-Host "Namespace: $Namespace"
