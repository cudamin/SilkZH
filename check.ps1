param([ValidateSet(4,5)][int]$Players=5)
$ErrorActionPreference = 'Stop'
$dotnet = "$env:USERPROFILE\.dotnet\dotnet.exe"
$game = Join-Path $env:TEMP 'SilkZH-80da5b5-check'
$dll = Join-Path $PSScriptRoot "build\$Players\SSMP.dll"
$steam = 'C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight Silksong'
$output = & $dotnet build "$PSScriptRoot\src\SSMP\SSMP\LocalZH.csproj" -p:Players=$Players "-p:GameDir=$steam" -c Release -v:q --no-restore
$code = $LASTEXITCODE
$output | Set-Content -Encoding UTF8 "$PSScriptRoot\compile-$Players.log"
if ($code) { $output | Select-Object -Last 8; exit $code }
$exe = Join-Path $game 'Hollow Knight Silksong.exe'
if ((Get-Item -LiteralPath "$PSScriptRoot\run").Target[0] -ne $game -or !(Test-Path -LiteralPath "$game\BepInEx\plugins\Probe\Probe.dll") -or
    (Get-Item -LiteralPath $game).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) { throw 'Unexpected test location' }
if (Get-Process 'Hollow Knight Silksong' -ErrorAction Ignore | Where-Object { !$_.Path -or $_.Path -eq $exe }) { throw 'Test copy already running or unidentified' }
Copy-Item -LiteralPath $dll -Destination "$game\BepInEx\plugins\SSMP\SSMP.dll" -Force
$started = Get-Date
$proc = Start-Process -FilePath $exe -WorkingDirectory $game -ArgumentList "-batchmode -force-d3d11 -nosound -logFile runtime-$Players.log" -PassThru
if (!$proc.WaitForExit(90000)) {
    if ($proc.Path -eq $exe) { $proc.Kill(); $proc.WaitForExit() }
    throw 'Timeout in local game copy'
}
Copy-Item -LiteralPath "$game\BepInEx\LogOutput.log" -Destination "$PSScriptRoot\probe-$Players.log" -Force
$results = Get-Item -LiteralPath "$game\probe-results.txt"
if($results.LastWriteTime -lt $started) {throw 'Results are not from this run'}
Copy-Item -LiteralPath $results.FullName -Destination "$PSScriptRoot\results-$Players.log" -Force
$checks = [IO.File]::ReadAllText("$PSScriptRoot\results-$Players.log")
if (!$checks.Contains('ALL PROBES PASSED') -or !$checks.Contains("PASS room roster $Players")) { throw 'Incomplete test log' }
Write-Output "Test runtime exit $($proc.ExitCode)"
exit $proc.ExitCode
