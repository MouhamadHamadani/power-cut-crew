# Deletes the bootstrap scenes the Unity Test Framework leaves behind when a test run is interrupted (sleep, kill, low memory):
# Assets/InitTestScene<guid>.unity and its .meta. Only files that match that pattern AND are untracked by git are deleted.
# Run it after an interrupted run, before the next one:  powershell -File tools/clean-test-leftovers.ps1
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    $untracked = git ls-files --others --exclude-standard --ignored -- 'Assets/InitTestScene*' 2>$null
    $untracked += git ls-files --others --exclude-standard -- 'Assets/InitTestScene*' 2>$null
    $files = $untracked | Where-Object { $_ -match '^Assets/InitTestScene[^/]*\.unity(\.meta)?$' } | Sort-Object -Unique
    foreach ($f in $files) { Remove-Item -LiteralPath (Join-Path $root $f) -Force; "deleted $f" }
    if (-not $files) { 'no test leftovers' }
}
finally { Pop-Location }
