param(
    [string]$BaseUrl = "http://localhost:7031",
    [int]$Count = 20
)

$FirstNames = @("James", "Mary", "John", "Patricia", "Robert", "Jennifer", "Michael", "Linda", "William", "Elizabeth")
$LastNames = @("Smith", "Johnson", "Williams", "Jones", "Brown", "Davis", "Miller", "Wilson", "Moore", "Taylor")

for ($i = 1; $i -le $Count; $i++) {
    $email = "seed_user_$i@test.com"
    $fn = $FirstNames[$i % $FirstNames.Count]
    $ln = $LastNames[$i % $LastNames.Count]
    $nick = "user_$i" + "_" + (Get-Random -Minimum 1000 -Maximum 9999)
    
    $body = @{
        email = $email
        password = "Qwerty123!"
        confirmPassword = "Qwerty123!"
        firstName = $fn
        lastName = $ln
        nickname = $nick
    } | ConvertTo-Json

    try {
        $response = Invoke-RestMethod -Uri "$BaseUrl/api/Account/register" -Method Post -Body $body -ContentType "application/json" -ErrorAction Stop
        Write-Host "Created user $email"
    } catch {
        Write-Host "Failed to create $email : $_"
    }
}
