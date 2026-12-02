# PROTOTYPE helper (ReparoHome#84), run as SYSTEM: make the Studio project Proto84Retrofit from the filled REFramework
# project, with the Bridge package, the untouched workflows (for the Studio command) and the CLI's results beside them.
$d = 'C:\Users\reparo\UiPath\reparo\proto48\p84'
$v = (Select-Xml -Path "$d\Bridge\Reparo.UiPathBridge.Activities.csproj" -XPath '//Version').Node.InnerText
$n = 'Proto84Retrofit'
Remove-Item -Recurse -Force "$d\$n" -ErrorAction SilentlyContinue
robocopy "$d\REF" "$d\$n" /E /NFL /NDL /NJH /NJS | Out-Null
# Untouched inputs for the Studio command: the REFramework Process.xaml is already there; add the plain SpendingApproval.
$native = Get-Content 'C:\Users\reparo\UiPath\reparo\proto46\Native\Main.xaml' -Raw
$native -replace 'x:Class="Main"', 'x:Class="Native"' | Set-Content "$d\$n\Native.xaml" -Encoding UTF8
# The CLI's results, renamed so their classes don't clash.
(Get-Content "$d\out\ref\Framework\Process.xaml" -Raw) -replace 'x:Class="Process"', 'x:Class="ProcessCli"' | Set-Content "$d\$n\Framework\ProcessCli.xaml" -Encoding UTF8
(Get-Content "$d\out\native\Main.xaml" -Raw) -replace 'x:Class="Main"', 'x:Class="NativeCli"' | Set-Content "$d\$n\NativeCli.xaml" -Encoding UTF8
$j = Get-Content "$d\$n\project.json" -Raw | ConvertFrom-Json
$j.name = $n
$j.dependencies | Add-Member -Force NoteProperty 'Reparo.UiPathBridge.Activities' "[$v]"
$j | ConvertTo-Json -Depth 20 | Set-Content "$d\$n\project.json" -Encoding UTF8
& icacls "$d\$n" /grant 'reparo:(OI)(CI)F' /T /Q | Out-Null
"deps " + ($j.dependencies | ConvertTo-Json -Compress)
Get-ChildItem -Recurse -Filter *.xaml "$d\$n" | % { $_.FullName.Substring($d.Length + $n.Length + 2) + "  " + $_.Length }
