# PROTOTYPE helper (ReparoHome#82), run in reparo's console session via console.ps1: pack Proto82Orchestrator.
$Version = '1.0.0'; $vf = 'C:\Users\reparo\UiPath\reparo\proto48\ver82.txt'; if (Test-Path $vf) { $Version = (Get-Content $vf -Raw).Trim() }
$env:Path = [Environment]::GetEnvironmentVariable('Path','Machine') + ';' + [Environment]::GetEnvironmentVariable('Path','User')
$d = 'C:\Users\reparo\UiPath\reparo\proto48\Proto82Orchestrator'
$j = Get-Content "$d\project.json" -Raw | ConvertFrom-Json; $j.projectVersion = $Version
$j | ConvertTo-Json -Depth 20 | Set-Content "$d\project.json" -Encoding UTF8
New-Item -ItemType Directory -Force "$d\..\feed82" | Out-Null
Set-Location $d
uip rpa pack --output-path ..\feed82 2>&1 | Select-String 'PackagePath|rror|arn'
Get-ChildItem ..\feed82 | Select-Object Name, Length
