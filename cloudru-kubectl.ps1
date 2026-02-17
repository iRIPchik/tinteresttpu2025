<#
Usage (PowerShell):
  .\cloudru-kubectl.ps1 get nodes
  .\cloudru-kubectl.ps1 -Cmd "-n tinterest get svc -o wide"

If you want kubectl flags like -n/-o without quoting, use the cmd wrapper:
  cloudru-kubectl.cmd -n tinterest get svc -o wide
#>

[CmdletBinding()]
param(
  # Kubeconfig that uses the cloudlogin exec plugin (from cloud.ru console download).
  [string]$Kubeconfig = "C:\Users\egor-\Downloads\tinterest-k8s_kubeconfig",
  # Optional: force cloudlogin location if it's not on PATH.
  [string]$CloudloginDir = "C:\Tools\cloudlogin",
  # Back-compat: raw kubectl argument string. Prefer using cloudru-kubectl.cmd now.
  [string]$Cmd,
  # Positional args for simple invocations, or for cloudru-kubectl.cmd (via PowerShell stop-parsing).
  [Parameter(Position = 0, ValueFromRemainingArguments = $true)]
  [string[]]$CmdParts
)

$ErrorActionPreference = "Stop"

if (-not (Get-Command kubectl -ErrorAction SilentlyContinue)) {
  throw "kubectl not found on PATH"
}

if (-not (Test-Path -LiteralPath $Kubeconfig)) {
  throw "Kubeconfig not found: $Kubeconfig"
}

# Make sure cloudlogin is discoverable for kubectl exec-plugin.
if (-not (Get-Command cloudlogin -ErrorAction SilentlyContinue)) {
  if (Test-Path -LiteralPath (Join-Path $CloudloginDir "cloudlogin.exe")) {
    $env:Path = "$CloudloginDir;$env:Path"
  }
}
if (-not (Get-Command cloudlogin -ErrorAction SilentlyContinue)) {
  throw "cloudlogin not found. Install it and/or set -CloudloginDir."
}

# The downloaded kubeconfig template expects these environment variables.
if ([string]::IsNullOrWhiteSpace($env:CLOUDRU_KEY_ID)) {
  $env:CLOUDRU_KEY_ID = Read-Host "Enter CLOUDRU_KEY_ID"
}
if ([string]::IsNullOrWhiteSpace($env:CLOUDRU_SECRET_ID)) {
  $sec = Read-Host "Enter CLOUDRU_SECRET_ID" -AsSecureString
  $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($sec)
  try { $env:CLOUDRU_SECRET_ID = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr) }
  finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr) }
}

# The downloaded kubeconfig typically contains an exec.env section with empty values:
#   - name: CLOUDRU_KEY_ID
#     value: ""
# This overrides process env vars and breaks authentication. We patch a temp copy to remove env overrides
# so cloudlogin inherits CLOUDRU_KEY_ID/CLOUDRU_SECRET_ID from the current process.
$patchedKubeconfig = Join-Path $env:TEMP ("cloudru-kubeconfig.patched.{0}.yaml" -f [Guid]::NewGuid().ToString("N"))
$lines = Get-Content -LiteralPath $Kubeconfig
for ($i = 0; $i -lt $lines.Count; $i++) {
  if ($lines[$i] -match '^(\s*)env:\s*$') {
    $indent = $Matches[1]
    # Replace with env: [] and remove the following env list items (more-indented than env: line).
    $lines[$i] = "${indent}env: []"
    $j = $i + 1
    while ($j -lt $lines.Count) {
      $line = $lines[$j]
      if ($null -eq $line) { $j++; continue }

      # Determine indentation of the current line.
      if ($line -match '^(\s*)') { $curIndentLen = $Matches[1].Length } else { $curIndentLen = 0 }

      # YAML allows env list items either indented under "env:" OR aligned with it:
      #   env:
      #   - name: FOO
      #     value: bar
      # We remove all list items following env: until the next sibling key.
      if ($curIndentLen -lt $indent.Length) { break }
      if ($curIndentLen -eq $indent.Length -and -not ($line.TrimStart().StartsWith('-'))) { break }

      $lines[$j] = $null
      $j++
    }
  }
}
$lines = $lines | Where-Object { $_ -ne $null }
Set-Content -LiteralPath $patchedKubeconfig -Value $lines -Encoding utf8

# Validate credentials early and print a useful error (kubectl often hides exec-plugin stderr).
# Important: do not capture stdout (token) to disk.
$errFile = Join-Path $env:TEMP ("cloudlogin-error.{0}.txt" -f [Guid]::NewGuid().ToString("N"))
try {
  & cloudlogin get-token --iam-url "https://id.cloud.ru/auth/system/openid/token" 1>$null 2>$errFile
  if ($LASTEXITCODE -ne 0) {
    $msg = @()
    if (Test-Path -LiteralPath $errFile) {
      $msg = Get-Content -LiteralPath $errFile -ErrorAction SilentlyContinue | Select-Object -First 80
    }
    if (-not $msg -or $msg.Count -eq 0) { $msg = @("cloudlogin failed with exit code $LASTEXITCODE") }
    $msg | ForEach-Object { Write-Host $_ }
    exit $LASTEXITCODE
  }

  $kubectlPath = (Get-Command kubectl).Source

  if ($CmdParts -and $CmdParts.Count -gt 0) {
    # Fast path: already-tokenized args (safe, no extra parsing).
    & $kubectlPath --kubeconfig $patchedKubeconfig @CmdParts
    exit $LASTEXITCODE
  }

  if ([string]::IsNullOrWhiteSpace($Cmd)) {
    throw "No kubectl args supplied. Example: .\\cloudru-kubectl.ps1 get nodes"
  }

  function Split-WindowsCommandLine([string]$s) {
    # Best-effort implementation of Windows-style argument splitting (handles quotes and backslashes).
    # We want argv to pass to kubectl directly without cmd.exe interpreting pipes/redirections.
    $args = New-Object System.Collections.Generic.List[string]
    $len = $s.Length
    $i = 0

    while ($i -lt $len) {
      while ($i -lt $len -and [char]::IsWhiteSpace($s[$i])) { $i++ }
      if ($i -ge $len) { break }

      $inQuotes = $false
      $sb = New-Object System.Text.StringBuilder
      $bsCount = 0

      while ($i -lt $len) {
        $c = $s[$i]

        if ($c -eq '\') {
          $bsCount++
          $i++
          continue
        }

        if ($c -eq '"') {
          if (($bsCount % 2) -eq 0) {
            # Even number of backslashes before quote: they are literal (half count), quote toggles.
            if ($bsCount -gt 0) {
              [void]$sb.Append('\', [int]($bsCount / 2))
              $bsCount = 0
            }

            # Inside quotes, a doubled quote "" becomes a literal quote.
            if ($inQuotes -and ($i + 1) -lt $len -and $s[$i + 1] -eq '"') {
              [void]$sb.Append('"')
              $i += 2
              continue
            }

            $inQuotes = -not $inQuotes
            $i++
            continue
          }

          # Odd backslashes: escape the quote.
          [void]$sb.Append('\', [int](($bsCount - 1) / 2))
          [void]$sb.Append('"')
          $bsCount = 0
          $i++
          continue
        }

        if ($bsCount -gt 0) {
          [void]$sb.Append('\', $bsCount)
          $bsCount = 0
        }

        if (-not $inQuotes -and [char]::IsWhiteSpace($c)) {
          break
        }

        [void]$sb.Append($c)
        $i++
      }

      if ($bsCount -gt 0) {
        [void]$sb.Append('\', $bsCount)
      }

      $args.Add($sb.ToString())
      while ($i -lt $len -and [char]::IsWhiteSpace($s[$i])) { $i++ }
    }

    return ,$args.ToArray()
  }

  $kubectlArgs = Split-WindowsCommandLine $Cmd
  & $kubectlPath --kubeconfig $patchedKubeconfig @kubectlArgs
  exit $LASTEXITCODE
}
finally {
  Remove-Item -LiteralPath $patchedKubeconfig -ErrorAction SilentlyContinue
  Remove-Item -LiteralPath $errFile -ErrorAction SilentlyContinue
}
