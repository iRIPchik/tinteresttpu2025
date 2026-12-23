#requires -Version 7.0
[CmdletBinding()]
param(
  [int]$OfflineCount = 50,
  [int]$AgentCount = 150,
  [string]$BaseUrl = "http://127.0.0.1:17031",
  [string]$InternalApiKey = "",
  [string]$OutputDirectory = ""
)

$ErrorActionPreference = "Stop"
if ([string]::IsNullOrWhiteSpace($InternalApiKey)) {
  throw "Передайте -InternalApiKey только через защищённую переменную или интерактивный ввод."
}
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
  $OutputDirectory = Join-Path $env:LOCALAPPDATA "TInterest\tinterest-test-seed"
}
[IO.Directory]::CreateDirectory($OutputDirectory) | Out-Null

$headers = @{ "X-Internal-Api-Key" = $InternalApiKey }
$offlineFile = Join-Path $OutputDirectory "offline-credentials.json"
$agentFile = Join-Path $OutputDirectory "credentials.json"
$manifestFile = Join-Path $OutputDirectory "agents.json"

$maleFirst = @("Егор","Максим","Дмитрий","Артём","Илья","Сергей","Алексей","Павел","Роман","Никита","Иван","Михаил","Кирилл","Антон","Влад")
$femaleFirst = @("Анна","Ольга","Мария","Елена","Наталья","Дарья","Ксения","Виктория","Алина","София","Полина","Лера","Лида","Мила","Ирина")
$maleLast = @("Иванов","Сидоров","Орлов","Фролов","Волков","Зайцев","Соколов","Фёдоров","Крючков","Морозов","Белов","Кузьмин")
$femaleLast = @("Петрова","Кузнецова","Лебедева","Смирнова","Морозова","Новикова","Попова","Михайлова","Егорова","Васильева","Баранова","Быкова")
$cities = @("Томск","Томск","Томск","Томск","Томск","Томск","Томск","Томск","Томск","Томск","Новосибирск","Кемерово","Барнаул","Бийск","Омск")
$jobs = @("Разработчик","Аналитик","Редактор","Дизайнер","Преподаватель","Инженер","Маркетолог","Фотограф","QA-инженер","Архитектор","Музыкант","Специалист поддержки")
$topics = @("кино","музыка","книги","велопрогулки","настольные игры","фотография","технологии","наука","кулинария","путешествия","рисование","локальная история","подкасты","гейминг","спорт","театр","психология","садоводство")
$questionPools = @{
  "1" = [int[]]@(101,102,103,104,105,106,107)
  "2" = [int[]]@(201,202,203,204,205)
  "3" = [int[]]@(301,302,303,304,305,306)
  "4" = [int[]]@(401,402,403,404,405,406)
  "5" = [int[]]@(501,502,503,504,505,506)
  "6" = [int[]]@(601,602,603,604,605,606,607)
  "7" = [int[]]@(701,702,703,704,705,706)
}

function Pick([object[]]$values) { return @($values | Get-Random -Count 1)[0] }
function Password() {
  $bytes = [Security.Cryptography.RandomNumberGenerator]::GetBytes(24)
  return ([Convert]::ToBase64String($bytes) + "a7!Q").Replace("/","_").Replace("+","-")
}
function Latin([string]$text) {
  $map = @{
    "а"="a";"б"="b";"в"="v";"г"="g";"д"="d";"е"="e";"ё"="yo";"ж"="zh";"з"="z";"и"="i";"й"="y";"к"="k";"л"="l";"м"="m";"н"="n";"о"="o";"п"="p";"р"="r";"с"="s";"т"="t";"у"="u";"ф"="f";"х"="h";"ц"="ts";"ч"="ch";"ш"="sh";"щ"="shch";"ы"="y";"э"="e";"ю"="yu";"я"="ya"
  }
  $out = ""
  foreach($c in $text.ToLowerInvariant().ToCharArray()) {
    if($map.ContainsKey([string]$c)) { $out += $map[[string]$c] }
    elseif($c -match "[a-z0-9]") { $out += $c }
  }
  if(!$out) { $out = "user" }
  return $out
}
function Answers() {
  $result = @{}
  foreach($id in 1..7) {
    $pool = $questionPools["$id"]
    $take = if($id -eq 1) { 2 } else { 1 }
    $result["$id"] = @($pool | Get-Random -Count $take)
  }
  return $result
}
function BirthDate([int]$minAge = 18, [int]$maxAge = 48) {
  $age = Get-Random -Minimum $minAge -Maximum ($maxAge + 1)
  return (Get-Date).AddYears(-$age).AddDays(-(Get-Random -Minimum 0 -Maximum 365)).ToString("yyyy-MM-dd")
}
function NewProfile([int]$index, [bool]$agent) {
  $female = (Get-Random -Minimum 0 -Maximum 2) -eq 1
  $first = if($female){ Pick $femaleFirst } else { Pick $maleFirst }
  $last = if($female){ Pick $femaleLast } else { Pick $maleLast }
  $city = if($agent -and $index % 3 -ne 0){ "Томск" } else { Pick $cities }
  $one = Pick $topics
  $two = Pick ($topics | Where-Object { $_ -ne $one })
  $three = Pick ($topics | Where-Object { $_ -ne $one -and $_ -ne $two })
  $bio = "Интересуюсь $one и $two. В свободное время занимаюсь темой «$three»."
  $nick = "$(Latin $first)_$(Latin $last)_$index"
  $emailPrefix = if($agent) { "tinterest_test_agent_{0:d3}" -f $index } else { "tinterest_test_offline_{0:d3}" -f $index }
  $email = "$emailPrefix@test.local"
  $answers = Answers
  [pscustomobject]@{
    Email = $email
    Password = Password
    FirstName = $first
    LastName = $last
    Nickname = "@$nick"
    Bio = $bio
    City = $city
    JobTitle = Pick $jobs
    BirthDate = BirthDate
    Answers = $answers
    IsOnboardingCompleted = $true
  }
}
function Request([string]$method, [string]$path, [object]$body = $null, [hashtable]$requestHeaders = $headers) {
  $params = @{ Method = $method; Uri = "$BaseUrl$path"; Headers = $requestHeaders; TimeoutSec = 45 }
  if($null -ne $body) {
    $params.ContentType = "application/json; charset=utf-8"
    $params.Body = $body | ConvertTo-Json -Depth 10 -Compress
  }
  return Invoke-RestMethod @params
}
function EnsureUser($profile) {
  try {
    $created = Request "POST" "/api/TestUsers/create" $profile
    return [pscustomobject]@{ UserId = "$($created.userId)"; Existing = $false }
  } catch {
    if(!$_.Exception.Response -or [int]$_.Exception.Response.StatusCode -notin @(400,409)) { throw }
    $login = Request "POST" "/api/Account/login" @{ email = $profile.Email; password = $profile.Password }
    return [pscustomobject]@{ UserId = "$($login.userId)"; Existing = $true }
  }
}

$offline = @()
if(Test-Path $offlineFile) { $offline = @(Get-Content -Raw $offlineFile | ConvertFrom-Json) }
$agents = @()
if(Test-Path $agentFile) { $agents = @(Get-Content -Raw $agentFile | ConvertFrom-Json) }
$agentByEmail = @{}
foreach($item in $agents) { $agentByEmail[$item.email] = $item }

for($i=1; $i -le $OfflineCount; $i++) {
  $email = "tinterest_test_offline_{0:d3}@test.local" -f $i
  $saved = @($offline | Where-Object { $_.email -eq $email })[0]
  if($null -eq $saved) {
    $profile = NewProfile $i $false
    $result = EnsureUser $profile
    $saved = [pscustomobject]@{ email=$profile.Email; password=$profile.Password; user_id=$result.UserId; kind="offline" }
    $offline += $saved
  }
  if($i % 10 -eq 0) { Write-Host "Offline profiles: $i/$OfflineCount" }
}

for($i=1; $i -le $AgentCount; $i++) {
  $ref = "SIM_AGENT_{0:d3}" -f $i
  $email = "tinterest_test_agent_{0:d3}@test.local" -f $i
  $saved = $agentByEmail[$email]
  if($null -eq $saved) {
    $profile = NewProfile $i $true
    $result = EnsureUser $profile
    $saved = [pscustomobject]@{
      email=$profile.Email; password=$profile.Password; user_id=$result.UserId
      secret_ref=$ref; name=$profile.FirstName; last_name=$profile.LastName
      city=$profile.City; job_title=$profile.JobTitle; bio=$profile.Bio
      answers=$profile.Answers
    }
    $agents += $saved
    $agentByEmail[$email] = $saved
  }
  if($i % 10 -eq 0) { Write-Host "Agents: $i/$AgentCount" }
}

$agentManifest = @(
  foreach($item in $agents | Sort-Object email) {
    [pscustomobject]@{
      site_user_id = $item.user_id
      secret_ref = $item.secret_ref
      biography = @{
        name = $item.name
        lastName = $item.last_name
        city = $item.city
        jobTitle = $item.job_title
        bio = $item.bio
        interests = @($topics | Get-Random -Count 3)
        voice = "Пиши естественно, меняй длину реплик и не повторяй один шаблон."
        boundaries = "Оставайся в онлайн-переписке и уважай отказ."
        platform = "Оценивай платформу по накопленному опыту, а не по одному событию."
      }
      goal = "Познакомиться с новыми людьми, получать удовольствие от взаимного онлайн-общения и поддерживать интересный контакт столько, сколько это остаётся естественным."
      initial = @{
        "personal.initiative" = [Math]::Round((Get-Random -Minimum 35 -Maximum 90) / 100, 2)
        "personal.energy" = [Math]::Round((Get-Random -Minimum 30 -Maximum 90) / 100, 2)
        "personal.openness" = [Math]::Round((Get-Random -Minimum 25 -Maximum 90) / 100, 2)
        "platform.trust" = [Math]::Round((Get-Random -Minimum 45 -Maximum 80) / 100, 2)
        "platform.fatigue" = [Math]::Round((Get-Random -Minimum 5 -Maximum 40) / 100, 2)
        "user_sensitivity" = [Math]::Round((Get-Random -Minimum 45 -Maximum 95) / 100, 2)
        "event.match" = [Math]::Round((Get-Random -Minimum 45 -Maximum 80) / 100, 2)
        "event.message_observed" = [Math]::Round((Get-Random -Minimum 55 -Maximum 95) / 100, 2)
      }
      behavior = "active"
      start_after_seconds = ($item.user_id.GetHashCode() % 900 + 900) % 900
    }
  }
)

$offline | ConvertTo-Json -Depth 10 | Set-Content -Encoding utf8 -LiteralPath $offlineFile
$agents | ConvertTo-Json -Depth 10 | Set-Content -Encoding utf8 -LiteralPath $agentFile
$agentManifest | ConvertTo-Json -Depth 12 | Set-Content -Encoding utf8 -LiteralPath $manifestFile
[pscustomobject]@{
  offline = $offline.Count
  agents = $agentManifest.Count
  output_directory = $OutputDirectory
  agents_manifest = $manifestFile
  agent_credentials = $agentFile
} | ConvertTo-Json | Write-Output
