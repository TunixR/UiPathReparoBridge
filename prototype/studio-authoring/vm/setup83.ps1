# PROTOTYPE helper (ReparoHome#83), run as SYSTEM: make the Proto83Authoring project from #46's SpendingApproval project.
$d = 'C:\Users\reparo\UiPath\reparo\proto48'
$v = (Select-Xml -Path "$d\Bridge83\Reparo.UiPathBridge.Activities.csproj" -XPath '//Version').Node.InnerText
$n = 'Proto83Authoring'
if (-not (Test-Path "$d\$n\project.json")) {
  robocopy "$d\SpendingApproval" "$d\$n" /E /XD .local .settings /XF *.xaml SpendApp.* /NFL /NDL /NJH /NJS | Out-Null
  $f = "$d\$n\project.uiproj"; (Get-Content $f -Raw) -replace 'Proto\d+\w*', $n | Set-Content $f -Encoding UTF8
}
Copy-Item "$d\Process83\*.xaml" "$d\$n\" -Force
$j = Get-Content "$d\$n\project.json" -Raw | ConvertFrom-Json
$j.name = $n
$j.dependencies.'Reparo.UiPathBridge.Activities' = "[$v]"
$j | ConvertTo-Json -Depth 20 | Set-Content "$d\$n\project.json" -Encoding UTF8
& icacls "$d\$n" /grant 'reparo:(OI)(CI)F' /T /Q | Out-Null
"deps " + ($j.dependencies | ConvertTo-Json -Compress)
Get-ChildItem "$d\$n" | Select-Object Name, Length | Format-Table -AutoSize | Out-String
