# PROTOTYPE helper (ReparoHome#82), run in reparo's console session via console.ps1:
# start the Orchestrator process Proto82Orchestrator in Shared as an attended job, and return at once.
# proto48\mode82.txt holds the run's mode ("stopEnds=0 wait=600"); trace82.log is cleared first.
$root = 'C:\Users\reparo\UiPath\reparo\proto48'
Remove-Item "$root\trace82.log", "$root\done82.txt", "$root\robot82.out" -ErrorAction SilentlyContinue
$robot = "$env:LOCALAPPDATA\Programs\UiPath\Studio\UiRobot.exe"
Start-Process cmd -ArgumentList "/c `"$robot`" execute --process-name Proto82Orchestrator --folder Shared > $root\robot82.out 2>&1" -WindowStyle Hidden
"started $(Get-Date -Format s)"
