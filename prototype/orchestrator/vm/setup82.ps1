# PROTOTYPE helper (ReparoHome#82), run as SYSTEM through the guest agent: build the probe package,
# make the Proto82Orchestrator project from #77's, and pack it into proto48\feed82.
. C:\Users\reparo\UiPath\reparo\proto48\vm\build-env.ps1
$d = 'C:\Users\reparo\UiPath\reparo\proto48'
$v = '0.0.1-proto.82.2'
$dotnet = 'C:\Program Files\dotnet\dotnet.exe'
Set-Location "$d\Bridge82"
& $dotnet pack -c Release -o "$d\feed" -v q 2>&1 | Where-Object { $_ -match 'error|Successfully|warn CS' } | Select-Object -First 25
Copy-Item "$d\feed\Reparo.UiPathBridge.Activities.$v.nupkg" "C:\Users\reparo\AppData\Local\Programs\UiPath\Studio\Packages\" -Force
Remove-Item -Recurse -Force "C:\Users\reparo\.nuget\packages\reparo.uipathbridge.activities\$v" -ErrorAction SilentlyContinue
$n = 'Proto82Orchestrator'
if (-not (Test-Path "$d\$n")) {
  robocopy "$d\Proto77Settings" "$d\$n" /E /XD .local .settings .objects .tmh /XF *.xaml entry-points.json /NFL /NDL /NJH /NJS | Out-Null
}
Copy-Item "$d\Process82\*.xaml" "$d\$n\" -Force
$f = "$d\$n\project.uiproj"; (Get-Content $f -Raw) -replace 'Proto77Settings', $n | Set-Content $f -Encoding UTF8
$j = Get-Content "$d\$n\project.json" -Raw | ConvertFrom-Json
$j.name = $n
$j.projectId = '8f2b0c82-0000-4000-8000-000000000082'
$j.dependencies.PSObject.Properties.Remove('UiPath.UIAutomation.Activities')
$j.dependencies.'Reparo.UiPathBridge.Activities' = "[$v]"
$j.entryPoints = @($j.entryPoints | Where-Object filePath -eq 'Main.xaml')
$j | ConvertTo-Json -Depth 20 | Set-Content "$d\$n\project.json" -Encoding UTF8
"deps " + ($j.dependencies | ConvertTo-Json -Compress)
