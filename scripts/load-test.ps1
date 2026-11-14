param(
    [string]$BaseUrl = "http://localhost:5088",
    [int]$Requests = 30
)

Write-Host "Load test against $BaseUrl ($Requests requests)"
$ok = 0
$fail = 0
$sw = [System.Diagnostics.Stopwatch]::StartNew()

1..$Requests | ForEach-Object -Parallel {
    try {
        $response = Invoke-WebRequest -Uri "$using:BaseUrl/api/deliveries" -Method GET -TimeoutSec 10
        if ($response.StatusCode -ge 200 -and $response.StatusCode -lt 300) {
            "OK"
        } else {
            "FAIL"
        }
    } catch {
        "FAIL"
    }
} | ForEach-Object {
    if ($_ -eq "OK") { $script:ok++ } else { $script:fail++ }
}

$sw.Stop()
Write-Host "OK=$ok FAIL=$fail ElapsedMs=$($sw.ElapsedMilliseconds)"
if ($fail -gt 0) { exit 1 }
