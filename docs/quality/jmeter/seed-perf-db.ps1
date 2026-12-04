# Seeds an EMPTY EventOrganizer test database through the public API (Lab 9, JMeter).
# Fixed data set: 3 users, 2 events, 200 expenses for event #1 and 50 for event #2.
#
# Usage (server must already run on a fresh database):
#   dotnet run --project src/EventOrganizer.Api --launch-profile http -- --ConnectionStrings:DefaultConnection="Data Source=C:\temp\perf-test.db"
#   powershell -ExecutionPolicy Bypass -File docs\quality\jmeter\seed-perf-db.ps1

param([string]$BaseUrl = "http://localhost:5076")
$ErrorActionPreference = "Stop"

function Invoke-Post($path, $body) {
    $json = $body | ConvertTo-Json -Depth 5
    Invoke-RestMethod -Method Post -Uri "$BaseUrl$path" -ContentType "application/json; charset=utf-8" `
        -Body ([Text.Encoding]::UTF8.GetBytes($json))
}

# 3 users
$users = @(1..3 | ForEach-Object {
    Invoke-Post "/api/users/register" @{ email = "perf$_@test.local"; password = "Perf12345!"; name = "Perf User $_" }
})
$org = $users[0].id

# 2 events without budget limit (avoids 409 budget_exceeded)
$events = @(1..2 | ForEach-Object {
    Invoke-Post "/api/events" @{
        organizerUserId = $org; title = "Perf Event $_"; date = "2026-12-20T18:00:00Z"
        place = "Kyiv"; description = "JMeter test data"
    }
})

# the other two users join both events
foreach ($ev in $events) {
    foreach ($u in $users[1..2]) {
        Invoke-Post "/api/events/join" @{ userId = $u.id; inviteCode = $ev.inviteCode } | Out-Null
    }
}

# expenses: 200 for event 1, 50 for event 2 (organizer pays)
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
# Windows PowerShell 5.1 emits a JSON array as ONE pipeline object, so assign first, then count
$expenses = Invoke-RestMethod "$BaseUrl/api/events/$($events[0].id)/expenses"
Write-Host "Expenses in event $($events[0].id): $($expenses.Count)"
