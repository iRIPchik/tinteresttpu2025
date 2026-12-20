param(
    [string]$BaseUrl = "http://localhost:7031",
    [string]$Password = "Qwerty123!"
)

# Use a unique high number to ensure it's fresh
$i = 999
$email = "seed_$i@test.ru"
$username = "User_$i"
$firstName = "User"
$lastName = "$i"

$body = @{
    email = $email
    password = $Password
    userName = $username
    nickname = $username
    firstName = $firstName
    lastName = $lastName
    confirmPassword = $Password
} | ConvertTo-Json

Write-Host "Registering $email with password $Password..."

try {
    $response = Invoke-RestMethod -Uri "$BaseUrl/api/Account/register" -Method Post -Body $body -ContentType "application/json" -ErrorAction Stop
    Write-Host "Success! Created $email" -ForegroundColor Green
    Write-Host "Try logging in with:"
    Write-Host "Email: $email"
    Write-Host "Pass:  $Password"
}
catch {
    $msg = $_.Exception.Message
    $stream = $_.Exception.Response.GetResponseStream()
    if ($stream) {
        $reader = New-Object System.IO.StreamReader($stream)
        $bodyErr = $reader.ReadToEnd()
        Write-Host "Error Response: $bodyErr" -ForegroundColor Red
    }
    
    if ($msg -match "400") {
         Write-Host "User $email might already exist or invalid data." -ForegroundColor Yellow
    } else {
         Write-Host "Failed to create $email : $msg" -ForegroundColor Red
    }
}
