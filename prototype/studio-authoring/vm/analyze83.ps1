# PROTOTYPE helper (ReparoHome#83), run in reparo's console session: Studio's command-line analyzer on a copy of
# Proto83Authoring (the open project is locked by Studio). Prints the messages Studio's validation gives.
$cli = "$env:LOCALAPPDATA\Programs\UiPath\Studio\UiPath.Studio.CommandLine.exe"
$d = 'C:\Users\reparo\UiPath\reparo\proto48'
robocopy "$d\Proto83Authoring" "$d\Proto83Analyze" /MIR /XD .local /NFL /NDL /NJH /NJS | Out-Null
$j = Get-Content "$d\Proto83Analyze\project.json" -Raw | ConvertFrom-Json; $j.name = 'Proto83Analyze'; $j.projectId = [guid]::NewGuid().ToString()
$j | ConvertTo-Json -Depth 20 | Set-Content "$d\Proto83Analyze\project.json" -Encoding UTF8
$p = Start-Process $cli -ArgumentList "analyze -p `"$d\Proto83Analyze\project.json`"" -RedirectStandardOutput "$d\analyze83.out" -RedirectStandardError "$d\analyze83.err" -PassThru -Wait -WindowStyle Hidden
"exit $($p.ExitCode)"
