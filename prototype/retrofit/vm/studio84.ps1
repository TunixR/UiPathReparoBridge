# PROTOTYPE helper (ReparoHome#84), run in reparo's console session: (re)open Studio on Proto84Retrofit.
Get-Process UiPath.Studio -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep 2
Start-Process "$env:LOCALAPPDATA\Programs\UiPath\Studio\UiPath.Studio.exe" -ArgumentList '"C:\Users\reparo\UiPath\reparo\proto48\p84\Proto84Retrofit\project.json"'
"started"
