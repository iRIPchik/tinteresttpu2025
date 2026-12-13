param(
  [string]$BaseUrl = "http://127.0.0.1:17031",
  [string]$PersonaFile = (Join-Path $PSScriptRoot "..\..\..\docs\agent-personas.json"),
  [string]$ManifestPath = (Join-Path $PSScriptRoot "..\AgentSandbox\artifacts\agent-manifest.json"),
  [string]$PasswordEnv = "SANDBOX_AGENT_PASSWORD",
  [string]$InternalApiKeyEnv = "SANDBOX_INTERNAL_API_KEY",
  [int]$MaxAgents = 10,
  [string]$CohortId = "sandbox-cohort-v1"
)

$ErrorActionPreference = "Stop"
$uri = [Uri]$BaseUrl
if (-not $uri.IsLoopback -or $uri.Port -notin 17031,17131 -or $uri.Scheme -ne "http" -or $uri.AbsolutePath -ne "/" -or $uri.Query -or $uri.UserInfo) {
  throw "Refusing to seed outside the isolated loopback sandbox at port 17031 or 17131."
}
if ($MaxAgents -lt 1 -or $MaxAgents -gt 50 -or $CohortId -notmatch '^[a-z0-9-]{1,64}$') {
  throw "MaxAgents must be between 1 and 50 and CohortId must be a sandbox identifier."
}
if (-not (Test-Path -LiteralPath $PersonaFile)) {
  throw "Persona file not found: $PersonaFile"
}

$password = [Environment]::GetEnvironmentVariable($PasswordEnv)
$internalKey = [Environment]::GetEnvironmentVariable($InternalApiKeyEnv)
if ([string]::IsNullOrWhiteSpace($password) -or [string]::IsNullOrWhiteSpace($internalKey)) {
  throw "Set $PasswordEnv and $InternalApiKeyEnv in the current process environment."
}

$personaData = Get-Content -LiteralPath $PersonaFile -Raw | ConvertFrom-Json
if ($personaData.schemaVersion -ne 1 -or $personaData.agents.Count -lt $MaxAgents) {
  throw "Unsupported persona schema or not enough profiles."
}
$headers = @{ "X-Internal-Api-Key" = $internalKey }
$manifest = [ordered]@{
  schemaVersion = 1
  cohortId = $CohortId
  createdAt = [DateTime]::UtcNow.ToString("o")
  agents = @()
}
$created = 0
$reused = 0
$selected = @($personaData.agents | Select-Object -First $MaxAgents)
if (($selected.agentId | Sort-Object -Unique).Count -ne $MaxAgents -or
    @($selected | Where-Object { $_.agentId -notmatch '^[a-z0-9-]{1,64}$' }).Count -gt 0) {
  throw "Every synthetic account needs a unique sandbox agent ID."
}

foreach ($agent in $selected) {
  $profile = $agent.profile
  if ($null -eq $profile -or @($profile.answers.PSObject.Properties).Count -ne 7 -or
      [string]::IsNullOrWhiteSpace($profile.preferences.goal)) {
    throw "Agent $($agent.agentId) is missing a complete deterministic profile."
  }
  $email = "$($agent.agentId)@sandbox.invalid"
  $loginBody = @{ email = $email; password = $password } | ConvertTo-Json
  $auth = $null
  try {
    $auth = Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/Account/login" `
      -ContentType "application/json" -Body $loginBody
    $reused++
  } catch {
    $payload = @{
      Email = $email
      Password = $password
      FirstName = $profile.firstName
      LastName = $profile.lastName
      Nickname = "@$($profile.nickname)"
      Bio = $profile.bio
      City = $profile.city
      JobTitle = $profile.jobTitle
      BirthDate = $profile.birthDate
      Answers = $profile.answers
      IsOnboardingCompleted = $true
      RandomLikesCount = 0
      MutualLikesPercent = 0
    } | ConvertTo-Json -Depth 8

    try {
      $createdUser = Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/TestUsers/create" `
        -Headers $headers -ContentType "application/json" -Body $payload
      $created++
      $auth = Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/Account/login" `
        -ContentType "application/json" -Body $loginBody
      if ($createdUser.userId -ne $auth.userId) {
        throw "Created account identity did not match the subsequent login."
      }
    } catch {
      throw "Could not create or reuse $email. Check that the isolated sandbox is empty or that the configured password matches. $($_.Exception.Message)"
    }
  }

  if (-not $auth.isOnboardingCompleted -or [string]::IsNullOrWhiteSpace($auth.userId)) {
    throw "Account $email is not onboarded or login returned no user ID."
  }
  $profileJson = $profile | ConvertTo-Json -Depth 12 -Compress
  $profileHash = [Convert]::ToHexString(
    [System.Security.Cryptography.SHA256]::HashData(
      [System.Text.Encoding]::UTF8.GetBytes($profileJson)
    )
  ).ToLowerInvariant()
  $manifest.agents += [ordered]@{
    agentId = $agent.agentId
    userId = $auth.userId
    email = $email
    personaType = $agent.personality.type
    personaVersion = $personaData.schemaVersion
    profileSnapshotSha256 = $profileHash
  }
}

$manifestDirectory = Split-Path -Parent $ManifestPath
New-Item -ItemType Directory -Path $manifestDirectory -Force | Out-Null
$manifest | ConvertTo-Json -Depth 12 |
  Set-Content -LiteralPath $ManifestPath -Encoding utf8
Write-Host "Sandbox cohort ready: created=$created reused=$reused agents=$($manifest.agents.Count)"
Write-Host "Manifest: $ManifestPath"
