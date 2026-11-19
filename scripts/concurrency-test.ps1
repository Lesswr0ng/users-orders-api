# PowerShell 7+ (pwsh). Run after: docker compose up --build
#   pwsh ./scripts/concurrency-test.ps1
$base = "http://localhost:5000/api"

# 1) Load balancing: the same request should be answered by api1/api2/api3 in turn
Write-Host "`n--- Load balancing ---"
1..6 | ForEach-Object {
    $r = Invoke-WebRequest "$base/users?pageSize=1"
    Write-Host "request $_ -> $($r.Headers['X-Instance'])"
}

# 2) Concurrency: 20 parallel PUTs on the same user with the same version.
#    Expected: exactly 1 x 200, the rest 409 (optimistic concurrency).
Write-Host "`n--- 20 parallel updates on one user ---"
$user = (Invoke-RestMethod "$base/users?pageSize=1").items[0]
Write-Host "user $($user.id), version $($user.version)"

$results = 1..20 | ForEach-Object -ThrottleLimit 20 -Parallel {
    $u = $using:user
    $b = $using:base
    $body = @{
        name    = "Parallel $_"
        email   = $u.email
        city    = $u.city
        version = $u.version
    } | ConvertTo-Json

    $r = Invoke-WebRequest "$b/users/$($u.id)" -Method Put `
        -Body $body -ContentType "application/json" -SkipHttpErrorCheck
    "$($r.StatusCode) from $($r.Headers['X-Instance'])"
}

$results | Group-Object { $_.Split(' ')[0] } | ForEach-Object { Write-Host "$($_.Name): $($_.Count)" }
$results | ForEach-Object { Write-Host "  $_" }

# 3) Concurrency without conflicts: 50 parallel reads
Write-Host "`n--- 50 parallel reads ---"
$sw = [Diagnostics.Stopwatch]::StartNew()
$codes = 1..50 | ForEach-Object -ThrottleLimit 50 -Parallel {
    (Invoke-WebRequest "$using:base/orders?pageSize=5" -SkipHttpErrorCheck).StatusCode
}
$sw.Stop()
$codes | Group-Object | ForEach-Object { Write-Host "$($_.Name): $($_.Count)" }
Write-Host "took $($sw.ElapsedMilliseconds) ms"
