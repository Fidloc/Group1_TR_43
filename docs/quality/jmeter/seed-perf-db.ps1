param([string]$BaseUrl = "http://localhost:5076")
$ErrorActionPreference = "Stop"

function Invoke-Post($path, $body) {
    $json = $body | ConvertTo-Json -Depth 5
    Invoke-RestMethod -Method Post -Uri "$BaseUrl$path" -ContentType "application/json; charset=utf-8" `
        -Body ([Text.Encoding]::UTF8.GetBytes($json))
}

$users = @(1..3 | ForEach-Object {
    Invoke-Post "/api/users/register" @{ email = "perf$_@test.local"; password = "Perf12345!"; name = "Perf User $_" }
})
$org = $users[0].id

$events = @(1..2 | ForEach-Object {
    Invoke-Post "/api/events" @{
        organizerUserId = $org; title = "Perf Event $_"; date = "2026-12-20T18:00:00Z"
        place = "Kyiv"; description = "JMeter test data"
    }
})

foreach ($ev in $events) {
    foreach ($u in $users[1..2]) {
        Invoke-Post "/api/events/join" @{ userId = $u.id; inviteCode = $ev.inviteCode } | Out-Null
    }
}

$plan = @(@{ ev = $events[0]; n = 200 }, @{ ev = $events[1]; n = 50 })
foreach ($p in $plan) {
    $payer = $p.ev.participants | Where-Object { $_.userId -eq $org } | Select-Object -First 1
    for ($i = 1; $i -le $p.n; $i++) {
        Invoke-Post "/api/events/$($p.ev.id)/expenses" @{
            userId = $org; payerParticipationId = $payer.participationId
            amount = [decimal](10 + $i); description = "Expense $i"
        } | Out-Null
    }
}

Write-Host "Done: events $($events[0].id) / $($events[1].id)"
$expenses = Invoke-RestMethod "$BaseUrl/api/events/$($events[0].id)/expenses"
Write-Host "Expenses in event $($events[0].id): $($expenses.Count)"
