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
# 1) "����������" ������
# -------------------------
$FirstNames = @(
  "����","����","������","�����","�������","�����","����","�����","����","�������",
  "������","�����","�������","������","�����","��������","�����","�����","������","�����"
)

$LastNames = @(
  "������","�������","�������","���������","�����","��������","������","��������","������","��������",
  "������","��������","������","������","�������","���������","Ը�����","�������","�������","���������"
)

$Cities = @(
  "������","�����-���������","������","������������","�����������","������ ��������",
  "������","������-��-����","���","���������","�������","�����"
)

$JobTitles = @(
  "Backend Developer","Frontend Developer","Fullstack Developer","QA Engineer","Product Manager","Project Manager",
  "UX Designer","UI Designer","Data Analyst","Data Scientist","DevOps Engineer","Mobile Developer",
  "����������","SMM-��������","Event Manager","HR Specialist"
)

$BioTemplates = @(
  "����� {0} � {1}. � ��������� ����� � {2}.",
  "����� ��������� �� {0}, ����������� {1}, ���� {2}.",
  "��� ���: {0}, {1}, {2}. ��� ����� �� ����� �����.",
  "� �� {0} � {1}. ������ � {2}."
)

$BioTopics = @(
  "�����������","����","������","�����","�����","����������","����������","���������","�������","���������",
  "��������","��������","������","������������","������������","�����"
)

# ���������� �������� ��� ����� (����� �� �����������)
$NickSuffixes = @("neo","sky","fox","wolf","lime","nova","zen","byte","spark","pulse","route","echo","terra","code","flow")

# -------------------------
# 2) ���� ������� ������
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

# ����� ���� �������� "������" (����� ������ ��������� �� �������)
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
  # ���� "�������" � ��������� ������� (��� timezone �������)
  $today = Get-Date
  $age = Get-Random -Minimum $MinAge -Maximum ($MaxAge + 1)

  # ��������� ���� � �������� ����
  $offsetDays = Get-Random -Minimum 0 -Maximum 365
  $dob = $today.AddYears(-$age).AddDays(-$offsetDays)

  # DateOnly � JSON � ����� DTO ������� "yyyy-MM-dd"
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

  # Transliteration map
  $map = @{
    'а'='a';'б'='b';'в'='v';'г'='g';'д'='d';'е'='e';'ё'='yo';'ж'='zh';
    'з'='z';'и'='i';'й'='y';'к'='k';'л'='l';'м'='m';'н'='n';'о'='o';
    'п'='p';'р'='r';'с'='s';'т'='t';'у'='u';'ф'='f';'х'='kh';'ц'='ts';
    'ч'='ch';'ш'='sh';'щ'='shch';'ъ'='';'ы'='y';'ь'='';'э'='e';'ю'='yu';
    'я'='ya'
  }

  $fnEng = ""
  foreach($c in $FirstName.ToLower().ToCharArray()) {
     $s = [string]$c
     if($map.ContainsKey($s)) { $fnEng += $map[$s] } else { $fnEng += $s }
  }
  # Remove non-english chars just in case
  $fnEng = $fnEng -replace "[^a-z0-9]", ""

  $lnEng = ""
  foreach($c in $LastName.ToLower().ToCharArray()) {
     $s = [string]$c
     if($map.ContainsKey($s)) { $lnEng += $map[$s] } else { $lnEng += $s }
  }
  $lnEng = $lnEng -replace "[^a-z0-9]", ""

  $suffix = Pick-One $NickSuffixes
  $n = "{0}_{1}_{2}_{3}" -f $fnEng, $lnEng, $suffix, $Index

  # ���� �� ������ "@", ������� ���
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

  # Answers: ����� ��������� � ConvertTo-Json � PS 5.1
  # Min/Max ����� ��������� ��� ���� ������ (��������, Q1 2-5 � �.�.)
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
    BirthDate = $birthDate     # ������ "yyyy-MM-dd"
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
