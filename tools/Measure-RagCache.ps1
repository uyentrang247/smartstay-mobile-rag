# Requires PowerShell 7 and a fresh Development database with the demo seed data.
param(
    [string]$BaseUrl = 'http://127.0.0.1:5133',
    [ValidateRange(1, 20)][int]$Concurrency = 10,
    [ValidateRange(1, 200)][int]$Requests = 20
)

$ErrorActionPreference = 'Stop'
$login = Invoke-RestMethod "$BaseUrl/api/auth/login" -Method Post -ContentType 'application/json' -Body (
    @{ identifier = '0910000001'; password = '123456' } | ConvertTo-Json
)
$headers = @{ Authorization = "Bearer $($login.data.token)" }
$url = "$BaseUrl/api/rag/ask"
$body = @{ question = 'Mấy giờ đóng cổng?' } | ConvertTo-Json

function Measure-Question {
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $reply = (Invoke-RestMethod $url -Method Post -ContentType 'application/json' -Headers $headers -Body $body -TimeoutSec 180).data
    [pscustomobject]@{
        WallMs = $timer.Elapsed.TotalMilliseconds
        ServerMs = $reply.latencyMs
        Provider = $reply.provider
        Grounded = $reply.isGrounded
        CacheHit = $reply.cacheHit
    }
}

$cold = Measure-Question
$warm = Measure-Question
if ($cold.CacheHit -or !$cold.Grounded -or !$warm.CacheHit -or $warm.Provider -ne 'Redis') {
    throw "Expected a grounded cold miss followed by a Redis hit. Cold provider: $($cold.Provider), warm provider: $($warm.Provider). Use a fresh demo database and empty test Redis."
}

$timer = [Diagnostics.Stopwatch]::StartNew()
$samples = 1..$Requests | ForEach-Object -ThrottleLimit $Concurrency -Parallel {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $reply = (Invoke-RestMethod $using:url -Method Post -ContentType 'application/json' -Headers $using:headers -Body $using:body -TimeoutSec 30).data
    [pscustomobject]@{
        WallMs = $watch.Elapsed.TotalMilliseconds
        ServerMs = $reply.latencyMs
        RedisHit = $reply.cacheHit -and $reply.provider -eq 'Redis'
    }
}
$elapsed = $timer.Elapsed.TotalSeconds
$hits = @($samples | Where-Object RedisHit).Count
if ($hits -ne $Requests) { throw "Expected $Requests Redis hits, got $hits." }

function Get-Percentile($values, [double]$percentile) {
    $sorted = @($values | Sort-Object)
    [math]::Round($sorted[[math]::Ceiling($sorted.Count * $percentile) - 1], 2)
}

[pscustomobject]@{
    ColdProvider = $cold.Provider
    ColdServerMs = $cold.ServerMs
    WarmServerMs = $warm.ServerMs
    Requests = $Requests
    Concurrency = $Concurrency
    RedisHits = $hits
    ServerP50Ms = Get-Percentile $samples.ServerMs 0.5
    ServerP95Ms = Get-Percentile $samples.ServerMs 0.95
    WallP50Ms = Get-Percentile $samples.WallMs 0.5
    WallP95Ms = Get-Percentile $samples.WallMs 0.95
    RequestsPerSecond = [math]::Round($Requests / $elapsed, 2)
}
