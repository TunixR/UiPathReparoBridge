# PROTOTYPE helper (ReparoHome#83), run in reparo's console session: (re)open Studio on Proto83Authoring.
Get-Process UiPath.Studio -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep 2
$studio = "$env:LOCALAPPDATA\Programs\UiPath\Studio\UiPath.Studio.exe"
Start-Process $studio -ArgumentList '"C:\Users\reparo\UiPath\reparo\proto48\Proto83Authoring\project.json"'
"started"
