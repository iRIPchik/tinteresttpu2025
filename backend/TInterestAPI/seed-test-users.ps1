param(
  [int]$Count = 100,
  [int]$StartIndex = 1,
  [string]$EmailPrefix = "seed",
  [string]$EmailDomain = "test.ru",
  [string]$BaseUrl = "http://localhost:7031",
  [string]$Password = "Qwerty123!",
  [int]$MalePercent = 50,
  [int]$AvatarMin = 1,
  [int]$AvatarMax = 3,
  [string]$AvatarRoot = "",
  [string[]]$AvatarPool = @(),
  [string]$MaleAvatarRoot = "",
  [string]$FemaleAvatarRoot = "",
  [string]$SecondaryAvatarRoot = "",
  [string[]]$MaleAvatarPool = @(),
  [string[]]$FemaleAvatarPool = @(),
  [string[]]$SecondaryAvatarPool = @(),
  [int]$SecondaryMin = 2,
  [int]$SecondaryMax = 8,
  [int]$LikesMin = 0,
  [int]$LikesMax = 6,
  [int]$MutualLikesPercent = 30,
  [string]$Token = "",
  [string]$InternalApiKey = "",
  [switch]$VerboseJson
)


# -------------------------
# 1) "Библиотеки" данных
# -------------------------
$MaleFirstNames = @(
  "Егор","Максим","Дмитрий","Артём","Илья","Сергей","Алексей","Павел","Роман","Никита"
)

$FemaleFirstNames = @(
  "Анна","Ольга","Мария","Елена","Наталья","Дарья","Ксения","Виктория","Алина","София"
)

$MaleLastNames = @(
  "Иванов","Сидоров","Орлов","Фролов","Волков","Ковалёв","Зайцев","Соколов","Фёдоров","Крючков"
)

$FemaleLastNames = @(
  "Петрова","Кузнецова","Лебедева","Смирнова","Морозова","Новикова","Попова","Михайлова","Егорова","Васильева"
)

$Cities = @(
  "Москва","Санкт-Петербург","Казань","Екатеринбург","Новосибирск","Нижний Новгород",
  "Самара","Ростов-на-Дону","Уфа","Краснодар","Воронеж","Пермь"
)

$JobTitles = @(
  "Backend Developer","Frontend Developer","Fullstack Developer","QA Engineer","Product Manager","Project Manager",
  "UX Designer","UI Designer","Data Analyst","Data Scientist","DevOps Engineer","Mobile Developer",
  "Маркетолог","SMM-менеджер","Event Manager","HR Specialist"
)

$BioTemplates = @(
  "Люблю {0} и {1}. В свободное время — {2}.",
  "Часто выбираюсь на {0}, интересуюсь {1}, ценю {2}.",
  "Мой топ: {0}, {1}, {2}. Ищу людей на одной волне.",
  "Я за {0} и {1}. Иногда — {2}."
)

$BioTopics = @(
  "путешествия","кино","музыку","книги","спорт","технологии","психологию","искусство","гейминг","кулинарию",
  "выставки","концерты","походы","велопрогулки","саморазвитие","науку"
)

# Уникальные суффиксы для ников (чтобы не повторялись)
$NickSuffixes = @("neo","sky","fox","wolf","lime","nova","zen","byte","spark","pulse","route","echo","terra","code","flow")

# -------------------------
# 2) Пулы ответов анкеты
# -------------------------
$Pools = @{
  "1" = [int[]]@(101,102,103,104,105,106,107,108)
  "2" = [int[]]@(201,202,203,204,205,206)
  "3" = [int[]]@(301,302,303,304,305,306,307)
  "4" = [int[]]@(401,402,403,404,405,406)
  "5" = [int[]]@(501,502,503,504,505,506)
  "6" = [int[]]@(601,602,603,604,605,606,607,608)
  "7" = [int[]]@(701,702,703,704,705,706,707)
}

# Чтобы реже выпадало "Другое" (можно вообще исключить на клиенте)
$OtherIds = [int[]]@(108,206,307,406,506,608,707)

$ScriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$wwwroot = [System.IO.Path]::GetFullPath((Join-Path $ScriptRoot "wwwroot"))

function Resolve-AvatarPool {
  param([string]$Root)

  $pool = @()
  if ([string]::IsNullOrWhiteSpace($Root)) {
    return $pool
  }

  if (Test-Path $Root) {
    $avatarFiles = Get-ChildItem -Path $Root -Recurse -File -Include *.jpg,*.jpeg,*.png,*.gif,*.webp
    foreach ($file in $avatarFiles) {
      if ($file.Name -ieq "desktop.ini") { continue }

      if ($file.FullName.StartsWith($wwwroot, [System.StringComparison]::OrdinalIgnoreCase)) {
        $rel = $file.FullName.Substring($wwwroot.Length).TrimStart("\","/")
        $pool += "/" + ($rel -replace "\\","/")
      }
    }
  }

  return $pool
}

if ($AvatarPool.Count -eq 0) {
  $root = $AvatarRoot
  if ([string]::IsNullOrWhiteSpace($root)) {
    $root = Join-Path $wwwroot "avatars"
  }

  $AvatarPool = Resolve-AvatarPool $root
}

if ($MaleAvatarPool.Count -eq 0) {
  $mRoot = if ([string]::IsNullOrWhiteSpace($MaleAvatarRoot)) { Join-Path $wwwroot "avatars\male" } else { $MaleAvatarRoot }
  $MaleAvatarPool = Resolve-AvatarPool $mRoot
}

if ($FemaleAvatarPool.Count -eq 0) {
  $fRoot = if ([string]::IsNullOrWhiteSpace($FemaleAvatarRoot)) { Join-Path $wwwroot "avatars\female" } else { $FemaleAvatarRoot }
  $FemaleAvatarPool = Resolve-AvatarPool $fRoot
}

if ($SecondaryAvatarPool.Count -eq 0) {
  $sRoot = if ([string]::IsNullOrWhiteSpace($SecondaryAvatarRoot)) { Join-Path $wwwroot "avatars\secondary" } else { $SecondaryAvatarRoot }
  $SecondaryAvatarPool = Resolve-AvatarPool $sRoot
}

if ($AvatarPool.Count -eq 0) {
  $AvatarPool = @("/avatars/default-avatar.jpg")
}

if ($MaleAvatarPool.Count -eq 0) {
  $MaleAvatarPool = $AvatarPool
}

if ($FemaleAvatarPool.Count -eq 0) {
  $FemaleAvatarPool = $AvatarPool
}

if ($MaleAvatarPool.Count -gt 100) {
  $MaleAvatarPool = @($MaleAvatarPool | Get-Random -Count 100)
}

if ($FemaleAvatarPool.Count -gt 100) {
  $FemaleAvatarPool = @($FemaleAvatarPool | Get-Random -Count 100)
}

if ($SecondaryAvatarPool.Count -gt 200) {
  $SecondaryAvatarPool = @($SecondaryAvatarPool | Get-Random -Count 200)
}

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

  $k = Get-Random -Minimum $Min -Maximum ($Max + 1)
  $pick = @($src | Get-Random -Count $k)
  return ,([int[]]$pick)
}

function Pick-RandomAvatars {
  param(
    [string[]]$Pool,
    [int]$Min = 1,
    [int]$Max = 3
  )

  if ($Pool.Count -eq 0 -or $Max -le 0) {
    return @()
  }

  $minClamped = [Math]::Max(0, $Min)
  $maxClamped = [Math]::Max($minClamped, $Max)
  $k = Get-Random -Minimum $minClamped -Maximum ($maxClamped + 1)

  if ($k -le 0) {
    return @()
  }

  if ($k -gt $Pool.Count) {
    $k = $Pool.Count
  }

  return @($Pool | Get-Random -Count $k)
}

function Dedupe-StringsOrdinal {
  param([string[]]$Arr)

  $set = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
  $out = New-Object 'System.Collections.Generic.List[string]'

  foreach ($s in $Arr) {
    if ([string]::IsNullOrWhiteSpace($s)) { continue }
    if ($set.Add($s)) { [void]$out.Add($s) }
  }

  return $out.ToArray()
}

function New-RandomBirthDate {
  param(
    [int]$MinAge = 18,
    [int]$MaxAge = 34
  )
  # Даты "сегодня" в локальном времени (без timezone проблем)
  $today = Get-Date
  $age = Get-Random -Minimum $MinAge -Maximum ($MaxAge + 1)

  # Случайный день в пределах года
  $offsetDays = Get-Random -Minimum 0 -Maximum 365
  $dob = $today.AddYears(-$age).AddDays(-$offsetDays)

  # DateOnly в JSON в вашем DTO ожидает "yyyy-MM-dd"
  return $dob.ToString("yyyy-MM-dd")
}

function New-RandomBio {
  $t1 = Pick-One $BioTopics
  $t2 = Pick-One ($BioTopics | Where-Object { $_ -ne $t1 })
  $t3 = Pick-One ($BioTopics | Where-Object { $_ -ne $t1 -and $_ -ne $t2 })
  $tpl = Pick-One $BioTemplates
  return ([string]::Format($tpl, $t1, $t2, $t3))
}

function Convert-ToLatin {
  param([string]$Text)

  if ([string]::IsNullOrWhiteSpace($Text)) { return "" }

  $map = @{
    ([char]0x0430)="a";([char]0x0431)="b";([char]0x0432)="v";([char]0x0433)="g";([char]0x0434)="d";([char]0x0435)="e";([char]0x0451)="yo";([char]0x0436)="zh";([char]0x0437)="z";([char]0x0438)="i";([char]0x0439)="y";
    ([char]0x043A)="k";([char]0x043B)="l";([char]0x043C)="m";([char]0x043D)="n";([char]0x043E)="o";([char]0x043F)="p";([char]0x0440)="r";([char]0x0441)="s";([char]0x0442)="t";([char]0x0443)="u";
    ([char]0x0444)="f";([char]0x0445)="h";([char]0x0446)="ts";([char]0x0447)="ch";([char]0x0448)="sh";([char]0x0449)="shch";([char]0x044A)="";([char]0x044B)="y";([char]0x044C)="";([char]0x044D)="e";([char]0x044E)="yu";([char]0x044F)="ya"
  }

  $sb = New-Object System.Text.StringBuilder
  foreach ($ch in $Text.ToLowerInvariant().ToCharArray()) {
    if ($map.ContainsKey($ch)) {
      [void]$sb.Append($map[$ch])
    } elseif ($ch -match "[a-z]") {
      [void]$sb.Append($ch)
    }
  }

  $res = $sb.ToString()
  if ([string]::IsNullOrWhiteSpace($res)) { return "user" }
  return $res
}


function Convert-IndexToLetters {
  param([int]$Index)

  if ($Index -le 0) { return "a" }

  $n = $Index
  $letters = ""
  while ($n -gt 0) {
    $n = $n - 1
    $letters = [char](97 + ($n % 26)) + $letters
    $n = [int][Math]::Floor($n / 26)
  }

  return $letters
}

function New-Nickname {
  param(
    [string]$FirstName,
    [string]$LastName,
    [int]$Index
  )

  $suffix = Pick-One $NickSuffixes
  $firstLat = Convert-ToLatin $FirstName
  $lastLat = Convert-ToLatin $LastName
  $idxLat = Convert-IndexToLetters $Index
  $n = "{0}{1}{2}{3}" -f `
        $firstLat, `
        $lastLat, `
        $suffix, `
        $idxLat

  # ??? ? "@"
  return "@$n"
}

$headers = @{}
if ($Token -ne "") {
  $headers["Authorization"] = "Bearer $Token"
}
if ($InternalApiKey -ne "") {
  $headers["X-Internal-Api-Key"] = $InternalApiKey
}

$maleCount = [int][Math]::Round($Count * ($MalePercent / 100.0))
if ($maleCount -lt 0) { $maleCount = 0 }
if ($maleCount -gt $Count) { $maleCount = $Count }
$femaleCount = $Count - $maleCount

$genderList = @()
for ($i = 0; $i -lt $maleCount; $i++) { $genderList += "M" }
for ($i = 0; $i -lt $femaleCount; $i++) { $genderList += "F" }
if ($genderList.Count -gt 1) {
  $genderList = $genderList | Get-Random -Count $genderList.Count
}
$genderIndex = 0

for ($i = $StartIndex; $i -lt ($StartIndex + $Count); $i++) {

  $gender = $genderList[$genderIndex]
  $genderIndex++

  if ($gender -eq "M") {
    $first = Pick-One $MaleFirstNames
    $last  = Pick-One $MaleLastNames
  } else {
    $first = Pick-One $FemaleFirstNames
    $last  = Pick-One $FemaleLastNames
  }

  $city  = Pick-One $Cities
  $job   = Pick-One $JobTitles

  $nick  = New-Nickname -FirstName $first -LastName $last -Index $i
  $email = "$EmailPrefix`_$i@$EmailDomain"

  $bio = New-RandomBio
  $birthDate = New-RandomBirthDate -MinAge 18 -MaxAge 34

  $avatarSourcePool = if ($gender -eq "M") { $MaleAvatarPool } else { $FemaleAvatarPool }

  # Primary avatars from gender pool; optionally add extra "secondary" avatars from another pool.
  $primaryAvatarUrls = @(
    Pick-RandomAvatars -Pool $avatarSourcePool -Min $AvatarMin -Max $AvatarMax
  )
  $secondaryAvatarUrls = @(
    Pick-RandomAvatars -Pool $SecondaryAvatarPool -Min $SecondaryMin -Max $SecondaryMax
  )

  $avatarUrls = Dedupe-StringsOrdinal @($primaryAvatarUrls + $secondaryAvatarUrls)
  if ($avatarUrls.Count -gt 10) {
    $avatarUrls = @($avatarUrls[0..9])
  }

  $primaryAvatarUrl = $null
  if ($primaryAvatarUrls.Count -gt 0) {
    $primaryAvatarUrl = Pick-One $primaryAvatarUrls
  } elseif ($avatarUrls.Count -gt 0) {
    $primaryAvatarUrl = Pick-One $avatarUrls
  }

  $randomLikesCount = 0
  if ($LikesMax -gt 0) {
    $minLikes = [Math]::Max(0, $LikesMin)
    $maxLikes = [Math]::Max($minLikes, $LikesMax)
    $randomLikesCount = Get-Random -Minimum $minLikes -Maximum ($maxLikes + 1)
  }

  # Answers: ключи СТРОКОВЫЕ — ConvertTo-Json в PS 5.1
  # Min/Max можно настроить под вашу модель (например, Q1 2-5 и т.д.)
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
    BirthDate = $birthDate     # строка "yyyy-MM-dd"
    IsOnboardingCompleted = $null
    Answers = $answers
    AvatarUrls = @($avatarUrls)
    PrimaryAvatarUrl = $primaryAvatarUrl
    RandomLikesCount = $(if ($randomLikesCount -gt 0) { $randomLikesCount } else { $null })
    MutualLikesPercent = $(if ($MutualLikesPercent -gt 0) { $MutualLikesPercent } else { $null })
  }

  $json = $payload | ConvertTo-Json -Depth 10

  if ($VerboseJson) {
    Write-Host "---- JSON for $email ----"
    Write-Host $json
    Write-Host "-------------------------"
  }

  try {
    $resp = Invoke-WebRequest `
      -Method Post `
      -Uri "$BaseUrl/api/TestUsers/create" `
      -Headers $headers `
      -ContentType "application/json; charset=utf-8" `
      -Body $json `
      -UseBasicParsing

    Write-Host "OK: $email ($first $last, $city, $job)"
  }
  catch {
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

