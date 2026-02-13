param(
  [int]$Count = 100,
  [int]$StartIndex = 1,
  [string]$EmailPrefix = "seed",
  [string]$EmailDomain = "test.ru",
  [string]$BaseUrl = "http://localhost:7031",
  [string]$Password = "Qwerty123!",
  [string]$Token = "",
  [string]$InternalApiKey = "",
  [int]$LikesMin = 0,
  [int]$LikesMax = 0,
  [int]$MutualLikesPercent = 0,
  [string]$MaleAvatarRoot = "",
  [string]$FemaleAvatarRoot = "",
  [string]$SecondaryAvatarRoot = "",
  [int]$SecondaryMin = 0,
  [int]$SecondaryMax = 0,
  [switch]$VerboseJson
)

$ErrorActionPreference = "Stop"
$BaseUrl = $BaseUrl.TrimEnd('/')

$FirstNames = @(
  "Ivan","Petr","Sergey","Alexey","Mikhail","Dmitry","Nikolay","Andrey","Pavel","Artem",
  "Anna","Maria","Elena","Olga","Irina","Natalia","Ekaterina","Svetlana","Tatiana","Yulia"
)

$LastNames = @(
  "Ivanov","Petrov","Sidorov","Smirnov","Kuznetsov","Popov","Sokolov","Lebedev","Kozlov","Morozov",
  "Volkov","Solovyov","Vasilyev","Zaitsev","Pavlov","Semenov","Golubev","Vinogradov","Bogdanov","Vorobiev"
)

$Cities = @(
  "Moscow","Saint Petersburg","Kazan","Novosibirsk","Yekaterinburg","Nizhny Novgorod",
  "Krasnodar","Rostov-on-Don","Perm","Samara","Ufa","Chelyabinsk"
)

$JobTitles = @(
  "Backend Developer","Frontend Developer","Fullstack Developer","QA Engineer","Product Manager","Project Manager",
  "UX Designer","UI Designer","Data Analyst","Data Scientist","DevOps Engineer","Mobile Developer",
  "Marketing Manager","SMM Specialist","Event Manager","HR Specialist"
)

$BioTemplates = @(
  "Interested in {0}, {1}, and {2}.",
  "I love {0}, enjoy {1}, and also follow {2}.",
  "My topics are: {0}, {1}, {2}.",
  "Into {0} and {1}. Learning more about {2}."
)

$BioTopics = @(
  "sports","music","travel","books","cinema","technology","photography","hiking",
  "cooking","art","science","education","fitness","gaming","business","psychology"
)

$NickSuffixes = @("neo","sky","fox","wolf","lime","nova","zen","byte","spark","pulse","route","echo","terra","code","flow")

$Pools = @{
  "1" = [int[]]@(101,102,103,104,105,106,107,108)
  "2" = [int[]]@(201,202,203,204,205,206)
  "3" = [int[]]@(301,302,303,304,305,306,307)
  "4" = [int[]]@(401,402,403,404,405,406)
  "5" = [int[]]@(501,502,503,504,505,506)
  "6" = [int[]]@(601,602,603,604,605,606,607,608)
  "7" = [int[]]@(701,702,703,704,705,706,707)
}

$OtherIds = [int[]]@(108,206,307,406,506,608,707)

function Pick-One {
  param([object[]]$Arr)
  return $Arr | Get-Random -Count 1
}

function Pick-Many {
  param(
    [int[]]$Arr,
    [int]$Min = 1,
    [int]$Max = 3,
    [int[]]$Exclude = @()
  )

  $src = $Arr
  if ($Exclude.Count -gt 0) {
    $src = $Arr | Where-Object { $Exclude -notcontains $_ }
  }

  if ($src.Count -eq 0) {
    return ,([int[]]@())
  }

  $minNorm = [Math]::Max(0, [Math]::Min($Min, $Max))
  $maxNorm = [Math]::Max($minNorm, $Max)
  $maxNorm = [Math]::Min($maxNorm, $src.Count)
  $minNorm = [Math]::Min($minNorm, $maxNorm)

  if ($maxNorm -le 0) {
    return ,([int[]]@())
  }

  $k = if ($minNorm -eq $maxNorm) { $maxNorm } else { Get-Random -Minimum $minNorm -Maximum ($maxNorm + 1) }
  $pick = @($src | Get-Random -Count $k)
  return ,([int[]]$pick)
}

function New-RandomBirthDate {
  param(
    [int]$MinAge = 18,
    [int]$MaxAge = 34
  )

  $today = Get-Date
  $age = Get-Random -Minimum $MinAge -Maximum ($MaxAge + 1)
  $offsetDays = Get-Random -Minimum 0 -Maximum 365
  $dob = $today.AddYears(-$age).AddDays(-$offsetDays)
  return $dob.ToString("yyyy-MM-dd")
}

function New-RandomBio {
  $t1 = Pick-One $BioTopics
  $t2 = Pick-One ($BioTopics | Where-Object { $_ -ne $t1 })
  $t3 = Pick-One ($BioTopics | Where-Object { $_ -ne $t1 -and $_ -ne $t2 })
  $tpl = Pick-One $BioTemplates
  return ([string]::Format($tpl, $t1, $t2, $t3))
}

function New-Nickname {
  param([int]$Index)
  $suffix = Pick-One $NickSuffixes
  $n = "{0}_{1}_{2}" -f $EmailPrefix.ToLower(), $suffix, $Index
  return "@$n"
}

function Resolve-PathOrNull {
  param([string]$PathValue)

  if ([string]::IsNullOrWhiteSpace($PathValue)) {
    return $null
  }

  $candidate = $PathValue
  if (-not [System.IO.Path]::IsPathRooted($candidate)) {
    $candidate = Join-Path -Path $PSScriptRoot -ChildPath $candidate
  }

  if (Test-Path -LiteralPath $candidate) {
    return (Resolve-Path -LiteralPath $candidate).Path
  }

  return $null
}

function Get-AvatarUrlsFromRoot {
  param([string]$RootPath)

  $resolvedRoot = Resolve-PathOrNull -PathValue $RootPath
  if ($null -eq $resolvedRoot) {
    return @()
  }

  $extensions = @(".jpg", ".jpeg", ".png", ".webp", ".gif")
  $files = Get-ChildItem -LiteralPath $resolvedRoot -Recurse -File | Where-Object {
    $extensions -contains $_.Extension.ToLowerInvariant()
  }

  $urls = New-Object System.Collections.Generic.List[string]

  foreach ($file in $files) {
    $full = $file.FullName
    $normalized = $full.Replace("\", "/")
    $marker = "/wwwroot/"
    $idx = $normalized.ToLowerInvariant().IndexOf($marker)

    if ($idx -ge 0) {
      $webPath = $normalized.Substring($idx + $marker.Length)
      $urls.Add("/" + $webPath)
      continue
    }

    $rootNormalized = $resolvedRoot.Replace("\", "/").TrimEnd("/")
    if ($normalized.ToLowerInvariant().StartsWith(($rootNormalized.ToLowerInvariant() + "/"))) {
      $relative = $normalized.Substring($rootNormalized.Length + 1)
      $urls.Add("/" + $relative)
    }
    else {
      $urls.Add("/" + $file.Name)
    }
  }

  return @($urls | Sort-Object -Unique)
}

function Pick-AvatarSet {
  param(
    [string[]]$PrimaryPool,
    [string[]]$SecondaryPool,
    [int]$SecondaryMinValue,
    [int]$SecondaryMaxValue
  )

  $items = New-Object System.Collections.Generic.List[string]

  if ($PrimaryPool.Count -gt 0) {
    $items.Add((Pick-One $PrimaryPool))
  }

  if ($SecondaryPool.Count -gt 0 -and $SecondaryMaxValue -gt 0) {
    $min = [Math]::Max(0, [Math]::Min($SecondaryMinValue, $SecondaryMaxValue))
    $max = [Math]::Max($min, $SecondaryMaxValue)
    $availableMax = [Math]::Min($max, $SecondaryPool.Count)

    if ($availableMax -gt 0) {
      $availableMin = [Math]::Min($min, $availableMax)
      $take = if ($availableMax -eq $availableMin) { $availableMax } else { Get-Random -Minimum $availableMin -Maximum ($availableMax + 1) }

      if ($take -gt 0) {
        $picked = @($SecondaryPool | Get-Random -Count $take)
        foreach ($url in $picked) {
          if (-not $items.Contains($url)) {
            $items.Add($url)
          }
        }
      }
    }
  }

  return @($items | Select-Object -First 10)
}

$maleAvatarUrls = Get-AvatarUrlsFromRoot -RootPath $MaleAvatarRoot
$femaleAvatarUrls = Get-AvatarUrlsFromRoot -RootPath $FemaleAvatarRoot
$secondaryAvatarUrls = Get-AvatarUrlsFromRoot -RootPath $SecondaryAvatarRoot

Write-Host "Avatar pools: male=$($maleAvatarUrls.Count), female=$($femaleAvatarUrls.Count), secondary=$($secondaryAvatarUrls.Count)"

$headers = @{}
if ($Token -ne "") {
  $headers["Authorization"] = "Bearer $Token"
}
if ($InternalApiKey -ne "") {
  $headers["X-Internal-Api-Key"] = $InternalApiKey
}

$okCount = 0
$failCount = 0
$startTs = Get-Date

for ($i = $StartIndex; $i -lt ($StartIndex + $Count); $i++) {

  $first = Pick-One $FirstNames
  $last  = Pick-One $LastNames
  $city  = Pick-One $Cities
  $job   = Pick-One $JobTitles

  $nick  = New-Nickname -Index $i
  $email = "$EmailPrefix`_$i@$EmailDomain"

  $bio = New-RandomBio
  $birthDate = New-RandomBirthDate -MinAge 18 -MaxAge 34

  $likesCount = $null
  if ($LikesMax -gt 0) {
    $likesMinNormalized = [Math]::Max(0, [Math]::Min($LikesMin, $LikesMax))
    $likesMaxNormalized = [Math]::Max($likesMinNormalized, $LikesMax)
    $likesCount = if ($likesMinNormalized -eq $likesMaxNormalized) { $likesMaxNormalized } else { Get-Random -Minimum $likesMinNormalized -Maximum ($likesMaxNormalized + 1) }
  }

  $isMale = (Get-Random -Minimum 0 -Maximum 2) -eq 0
  $primaryPool = if ($isMale) { $maleAvatarUrls } else { $femaleAvatarUrls }
  if ($primaryPool.Count -eq 0) {
    $primaryPool = @($maleAvatarUrls + $femaleAvatarUrls | Sort-Object -Unique)
  }

  $avatarUrls = Pick-AvatarSet -PrimaryPool $primaryPool -SecondaryPool $secondaryAvatarUrls -SecondaryMinValue $SecondaryMin -SecondaryMaxValue $SecondaryMax
  $primaryAvatarUrl = if ($avatarUrls.Count -gt 0) { $avatarUrls[0] } else { $null }

  $answers = @{
    "1" = (Pick-Many -Arr $Pools["1"] -Min 2 -Max 3 -Exclude $OtherIds)
    "2" = (Pick-Many -Arr $Pools["2"] -Min 1 -Max 2 -Exclude $OtherIds)
    "3" = (Pick-Many -Arr $Pools["3"] -Min 1 -Max 2 -Exclude $OtherIds)
    "4" = (Pick-Many -Arr $Pools["4"] -Min 1 -Max 2 -Exclude $OtherIds)
    "5" = (Pick-Many -Arr $Pools["5"] -Min 1 -Max 2 -Exclude $OtherIds)
    "6" = (Pick-Many -Arr $Pools["6"] -Min 1 -Max 2 -Exclude $OtherIds)
    "7" = (Pick-Many -Arr $Pools["7"] -Min 1 -Max 2 -Exclude $OtherIds)
  }

  $payload = @{
    Email = $email
    Password = $Password
    FirstName = $first
    LastName = $last
    Nickname = $nick
    Bio = $bio
    City = $city
    JobTitle = $job
    BirthDate = $birthDate
    IsOnboardingCompleted = $null
    Answers = $answers
    AvatarUrls = $avatarUrls
    PrimaryAvatarUrl = $primaryAvatarUrl
    RandomLikesCount = $likesCount
    MutualLikesPercent = [Math]::Max(0, [Math]::Min(100, $MutualLikesPercent))
  }

  $json = $payload | ConvertTo-Json -Depth 10

  if ($VerboseJson) {
    Write-Host "---- JSON for $email ----"
    Write-Host $json
    Write-Host "-------------------------"
  }

  try {
    Invoke-WebRequest `
      -Method Post `
      -Uri "$BaseUrl/api/TestUsers/create" `
      -Headers $headers `
      -ContentType "application/json; charset=utf-8" `
      -Body $json `
      -UseBasicParsing | Out-Null

    $okCount++
    if (($okCount % 100) -eq 0) {
      Write-Host "OK: $okCount created, failed: $failCount"
    }
  }
  catch {
    $failCount++
    $status = $null
    $bodyText = $null

    if ($_.Exception.Response) {
      $status = [int]$_.Exception.Response.StatusCode
      $reader = New-Object System.IO.StreamReader($_.Exception.Response.GetResponseStream())
      $bodyText = $reader.ReadToEnd()
      $reader.Close()
    }

    Write-Host "FAIL: $email -> HTTP $status"
    if ($bodyText) { Write-Host $bodyText } else { Write-Host $_.Exception.Message }
  }
}

$elapsed = (Get-Date) - $startTs
Write-Host "Done. Created: $okCount, Failed: $failCount, Duration: $([int]$elapsed.TotalMinutes)m $($elapsed.Seconds)s"
