param(
  [int]$Count = 100,
  [int]$StartIndex = 1,
  [string]$EmailPrefix = "seed",
  [string]$EmailDomain = "test.ru",
  [string]$BaseUrl = "http://localhost:7031",
  [string]$Password = "Qwerty123!",
  [string]$Token = "",
  [switch]$VerboseJson
)


# -------------------------
# 1) "Библиотеки" данных
# -------------------------
$FirstNames = @(
  "Егор","Анна","Максим","Ольга","Дмитрий","Мария","Артём","Елена","Илья","Наталья",
  "Сергей","Дарья","Алексей","Ксения","Павел","Виктория","Роман","Алина","Никита","София"
)

$LastNames = @(
  "Иванов","Петрова","Сидоров","Кузнецова","Орлов","Лебедева","Фролов","Смирнова","Волков","Морозова",
  "Ковалёв","Новикова","Зайцев","Попова","Соколов","Михайлова","Фёдоров","Егорова","Крючков","Васильева"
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

function New-Nickname {
  param(
    [string]$FirstName,
    [string]$LastName,
    [int]$Index
  )

  $suffix = Pick-One $NickSuffixes
  $n = "{0}_{1}_{2}_{3}" -f `
        ($FirstName.ToLower()), `
        ($LastName.ToLower()), `
        $suffix, `
        $Index

  # Если не хотите "@", уберите его
  return "@$n"
}

$headers = @{}
if ($Token -ne "") {
  $headers["Authorization"] = "Bearer $Token"
}

for ($i = $StartIndex; $i -lt ($StartIndex + $Count); $i++) {

  $first = Pick-One $FirstNames
  $last  = Pick-One $LastNames
  $city  = Pick-One $Cities
  $job   = Pick-One $JobTitles

  $nick  = New-Nickname -FirstName $first -LastName $last -Index $i
  $email = "$EmailPrefix`_$i@$EmailDomain"

  $bio = New-RandomBio
  $birthDate = New-RandomBirthDate -MinAge 18 -MaxAge 34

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
