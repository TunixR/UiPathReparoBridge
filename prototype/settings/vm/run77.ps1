# PROTOTYPE helper (ReparoHome#77), run in reparo's console session via console.ps1.
# mode 'cred' runs Cred.xaml at log level <label>.
# proto48\current77.txt holds "<mode> <label>": mode 'xaml' runs Main.xaml with uip, 'pkg' runs proto48\feed77\<label>.nupkg with UiRobot.
$env:Path = [Environment]::GetEnvironmentVariable('Path','Machine') + ';' + [Environment]::GetEnvironmentVariable('Path','User')
$root = 'C:\Users\reparo\UiPath\reparo\proto48'
$mode, $label = (Get-Content "$root\current77.txt" -Raw).Trim() -split '\s+'
Remove-Item "$root\trace77.log", "$root\uip77.out" -ErrorAction SilentlyContinue
Set-Location "$root\Proto77Settings"
$t0 = Get-Date
if ($mode -eq 'pkg') {
  $robot = "$env:LOCALAPPDATA\Programs\UiPath\Studio\UiRobot.exe"
  $p = Start-Process cmd -ArgumentList "/c `"$robot`" execute --file $root\feed77\$label.nupkg $(if ($label -eq 'cred') { '--entry Cred.xaml --folder Shared' }) > $root\uip77.out 2>&1" -PassThru -WindowStyle Hidden
} elseif ($mode -eq 'cred') {
  $p = Start-Process cmd -ArgumentList "/c uip rpa run --file-path Cred.xaml --log-level $label --output json > $root\uip77.out 2>&1" -PassThru -WindowStyle Hidden
} else {
  $p = Start-Process cmd -ArgumentList "/c uip rpa run --file-path Main.xaml --log-level Information --output json > $root\uip77.out 2>&1" -PassThru -WindowStyle Hidden
}
for ($i = 0; $i -lt 180; $i++) {
  Start-Sleep 1
  if ($p.HasExited) { break }
  if ((Test-Path "$root\trace77.log") -and ((Select-String -Path "$root\trace77.log" -Pattern ' isolated: done| cred-missing: Get Credential' -Quiet))) { Start-Sleep 4; break }
}
if (-not $p.HasExited) { taskkill /T /F /PID $p.Id | Out-Null }
New-Item -ItemType Directory -Force "$root\runs77" | Out-Null
$log = "$root\runs77\$mode-$label.log"
& {
  "### $mode / $label  ($(Get-Date -Format s), $([int]((Get-Date) - $t0).TotalSeconds) s)"
  "--- trace"; Get-Content "$root\trace77.log" -ErrorAction SilentlyContinue
  "--- uip/robot (errors)"; Get-Content "$root\uip77.out" -ErrorAction SilentlyContinue | Select-String -Pattern 'rror|xception|Result|probe77' | Select-Object -First 12 | ForEach-Object { $_.Line.Substring(0, [Math]::Min(500, $_.Line.Length)) }
} | Set-Content $log
Get-Content $log
$ex = Get-ChildItem "$env:LOCALAPPDATA\UiPath\Logs\*_Execution.log" | Sort-Object LastWriteTime | Select-Object -Last 1
"--- Execution log $($ex.Name): lines since start mentioning the key, the hidden variables or Get Credential" | Add-Content $log
Get-Content $ex.FullName | Where-Object { $_ -match 'Proto77Settings' } | Select-Object -Last 400 | Select-String -Pattern 'probe-asset-key|reparoHidden|Credential|ReparoProbeKey' | ForEach-Object { $_.Line.Substring(0, [Math]::Min(700, $_.Line.Length)) } | Add-Content $log
"--- count of lines with the plain key: " + (Select-String -Path $ex.FullName -Pattern 'probe-asset-key-456' -SimpleMatch).Count | Add-Content $log
