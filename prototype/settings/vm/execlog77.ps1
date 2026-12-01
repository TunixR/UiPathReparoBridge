# PROTOTYPE helper (ReparoHome#77): what the Robot's Execution log holds for one Proto77Settings run (time prefix as argument).
param([string]$At)
$ex = Get-ChildItem "$env:LOCALAPPDATA\UiPath\Logs\*_Execution.log" | Sort-Object LastWriteTime | Select-Object -Last 1
$l = Get-Content $ex.FullName | Where-Object { $_ -match 'Proto77Settings' -and $_ -match $At }
"lines: $($l.Count)"
$l | ForEach-Object { $j = $_.Substring($_.IndexOf('{')) | ConvertFrom-Json; "$($j.level) | $($j.message.Substring(0, [Math]::Min(150, $j.message.Length)))" + $(if ($j.activityInfo) { ' | activityInfo: ' + ($j.activityInfo | ConvertTo-Json -Compress -Depth 5).Substring(0, [Math]::Min(400, ($j.activityInfo | ConvertTo-Json -Compress -Depth 5).Length)) } else { '' }) } | Select-Object -First 40
"--- plain key anywhere in the file: " + (Select-String -Path $ex.FullName -Pattern 'probe-asset-key-456' -SimpleMatch).Count
"--- hidden variable names anywhere in the file: " + (Select-String -Path $ex.FullName -Pattern 'reparoHidden' -SimpleMatch).Count
