param(
    [string]$BaseUrl = "http://localhost:7031",
    [string]$Password = "Qwerty123!"
)

$count = 100
Write-Host "Seeding $count users to $BaseUrl..."

for ($i = 1; $i -le $count; $i++) {
    $email = "seed_$i@test.ru"
    $username = "User_$i"
    $firstName = "User"
    $lastName = "$i"
    
    $body = @{
        email = $email
        password = $Password
        userName = $username
        firstName = $firstName
        lastName = $lastName
        confirmPassword = $Password
    } | ConvertTo-Json

    try {
        $response = Invoke-RestMethod -Uri "$BaseUrl/api/Account/register" -Method Post -Body $body -ContentType "application/json" -ErrorAction Stop
        Write-Host "Created $email" -ForegroundColor Green
    }
    catch {
        $msg = $_.Exception.Message
        # If user already exists, it might fail, which is fine
        if ($msg -match "400") {
             Write-Host "Skipped $email (maybe exists)" -ForegroundColor Yellow
        } else {
             Write-Host "Failed to create $email : $msg" -ForegroundColor Red
        }
    }
}

Write-Host "Done."
