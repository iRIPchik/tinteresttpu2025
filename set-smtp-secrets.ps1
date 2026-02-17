<#
Updates Kubernetes secret tinterest/smtp-secrets without putting the SMTP password on the command line.

Usage:
  .\set-smtp-secrets.ps1

This script uses .\cloudru-kubectl.cmd which will prompt for CLOUDRU_KEY_ID/CLOUDRU_SECRET_ID.
#>

[CmdletBinding()]
param(
  [string]$Namespace = "tinterest",
  [string]$SecretName = "smtp-secrets",
  [string]$DefaultHost = "smtp.gmail.com",
  [int]$DefaultPort = 465
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path -LiteralPath ".\\cloudru-kubectl.cmd")) {
  throw "cloudru-kubectl.cmd not found in current directory"
}

$smtpHost = Read-Host "SMTP host" -Default $DefaultHost
$smtpPort = Read-Host "SMTP port" -Default $DefaultPort
$smtpUser = Read-Host "SMTP username (full email)"
$smtpPassSecure = Read-Host "SMTP password (app password)" -AsSecureString
$bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($smtpPassSecure)
try { $smtpPass = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr) }
finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr) }

if ([string]::IsNullOrWhiteSpace($smtpUser) -or [string]::IsNullOrWhiteSpace($smtpPass)) {
  throw "SMTP username/password cannot be empty"
}

$tmp = Join-Path $env:TEMP ("smtp-secrets.{0}.yaml" -f [Guid]::NewGuid().ToString("N"))
try {
  @"
apiVersion: v1
kind: Secret
metadata:
  name: $SecretName
  namespace: $Namespace
type: Opaque
stringData:
  SMTP_HOST: "$smtpHost"
  SMTP_PORT: "$smtpPort"
  SMTP_USERNAME: "$smtpUser"
  SMTP_PASSWORD: "$smtpPass"
"@ | Set-Content -LiteralPath $tmp -Encoding ascii

  & .\\cloudru-kubectl.cmd apply -f "$tmp"
  & .\\cloudru-kubectl.cmd -n $Namespace rollout restart deployment/api
  & .\\cloudru-kubectl.cmd -n $Namespace rollout status deployment/api
}
finally {
  Remove-Item -LiteralPath $tmp -ErrorAction SilentlyContinue
}

