param(
    [int]$Port = 8765
)

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
Write-Host "Fixture host: http://127.0.0.1:$Port/tests/ScheduledOrderHelper.Tests/Fixtures/product.html"
python -m http.server $Port --bind 127.0.0.1 --directory $repositoryRoot
