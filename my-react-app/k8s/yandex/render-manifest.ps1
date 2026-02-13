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
    [string]$TemplatePath = "tinterest.yc.template.yaml",
    [string]$OutputPath = "tinterest.yc.generated.yaml"
)

$ErrorActionPreference = "Stop"
$scriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Path

if ([string]::IsNullOrWhiteSpace($WwwHost)) {
    $WwwHost = "www.$PrimaryHost"
}

if ([string]::IsNullOrWhiteSpace($AlbSubnets)) {
    throw "AlbSubnets is required. Example: e2lg...,e9b7..."
}

if ([string]::IsNullOrWhiteSpace($AlbSecurityGroups)) {
    throw "AlbSecurityGroups is required. Example: enp8..."
}

if (-not [System.IO.Path]::IsPathRooted($TemplatePath)) {
    $TemplatePath = Join-Path $scriptRoot $TemplatePath
}

if (-not [System.IO.Path]::IsPathRooted($OutputPath)) {
    $OutputPath = Join-Path $scriptRoot $OutputPath
}

if (-not (Test-Path -LiteralPath $TemplatePath)) {
    throw "Template not found: $TemplatePath"
}

$manifest = Get-Content -Raw -LiteralPath $TemplatePath

$map = @{
    "__REGISTRY_ID__" = $RegistryId
    "__IMAGE_TAG__" = $ImageTag
    "__HOST__" = $PrimaryHost
    "__WWW_HOST__" = $WwwHost
    "__NAMESPACE__" = $Namespace
    "__ALB_GROUP__" = $AlbGroup
    "__ALB_EXTERNAL_IPV4__" = $AlbExternalIpv4
    "__ALB_SUBNETS__" = $AlbSubnets
    "__ALB_SECURITY_GROUPS__" = $AlbSecurityGroups
}

foreach ($key in $map.Keys) {
    $manifest = $manifest.Replace($key, $map[$key])
}

if ([string]::IsNullOrWhiteSpace($CertificateId)) {
    $manifest = $manifest.Replace("    __ALB_CERT_ANNOTATION__", "")
    $manifest = $manifest.Replace(
        "__ALB_LISTEN_PORTS_ANNOTATION__",
        "ingress.alb.yc.io/listen-ports: '[{""HTTP"":80}]'"
    )
    $manifest = $manifest.Replace("__ALB_TLS_BLOCK__", "")
}
else {
    $manifest = $manifest.Replace(
        "__ALB_CERT_ANNOTATION__",
        "ingress.alb.yc.io/certificate-id: `"$CertificateId`""
    )
    $manifest = $manifest.Replace(
        "__ALB_LISTEN_PORTS_ANNOTATION__",
        "ingress.alb.yc.io/listen-ports: '[{""HTTP"":80},{""HTTPS"":443}]'"
    )

    $tlsBlock = @"
tls:
    - hosts:
        - $PrimaryHost
        - $WwwHost
      secretName: yc-certmgr-cert-id-$CertificateId
"@
    $manifest = $manifest.Replace("__ALB_TLS_BLOCK__", $tlsBlock)
}

Set-Content -LiteralPath $OutputPath -Value $manifest -NoNewline
Write-Host "Generated manifest: $OutputPath"
