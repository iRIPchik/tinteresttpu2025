param(
  [int]$Count = 100,
  [string]$BaseUrl = "http://localhost:7031",
  [string]$Password = "Qwerty123!",
  [string]$City = "Москва",
  [string]$Token = "",
  [switch]$VerboseJson
)

$Pools = @{
  "1" = [int[]]@(101,102,103,104,105,106,107,108)
  "2" = [int[]]@(201,202,203,204,205,206)
  "3" = [int[]]@(301,302,303,304,305,306,307)
  "4" = [int[]]@(401,402,403,404,405,406)
  "5" = [int[]]@(501,502,503,504,505,506)
  "6" = [int[]]@(601,602,603,604,605,606,607,608)
  "7" = [int[]]@(701,702,703,704,705,706,707)
}

function Pick-Many {
  param(
    [int[]]$Arr,
    [int]$Min = 1,
    [int]$Max = 3
  )

  $k = Get-Random -Minimum $Min -Maximum ($Max + 1)

  # Критично: @() вокруг Get-Random гарантирует массив даже при Count=1
  $pick = @($Arr | Get-Random -Count $k)

  return [int[]]$pick
}


$headers = @{}
if ($Token -ne "") {
  $headers["Authorization"] = "Bearer $Token"
}

for ($i = 1; $i -le $Count; $i++) {
  $nick  = "@seed_user_$i"
  $email = "seed_$i@test.ru"

  # Ключи СТРОКОВЫЕ — иначе ConvertTo-Json упадёт в PS 5.1
  $answers = @{
    "1" = (Pick-Many -Arr $Pools["1"] -Min 2 -Max 3)
    "2" = (Pick-Many -Arr $Pools["2"] -Min 2 -Max 3)
    "3" = (Pick-Many -Arr $Pools["3"] -Min 2 -Max 3)
    "4" = (Pick-Many -Arr $Pools["4"] -Min 2 -Max 2)
    "5" = (Pick-Many -Arr $Pools["5"] -Min 2 -Max 2)
    "6" = (Pick-Many -Arr $Pools["6"] -Min 2 -Max 2)
    "7" = (Pick-Many -Arr $Pools["7"] -Min 2 -Max 3)
  }

  $payload = @{
    Email = $email
    Password = $Password
    FirstName = "Seed"
    LastName = "User"
    Nickname = $nick
    Bio = "Generated seed user $ш"
    City = $City
    JobTitle = "Tester"
    BirthDate = $null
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

    Write-Host "OK: $email"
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
