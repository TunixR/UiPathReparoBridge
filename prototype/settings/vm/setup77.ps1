# PROTOTYPE helper (ReparoHome#77), run as SYSTEM through the guest agent: build the probe package
# and make the Proto77Settings project from #46's SpendingApproval project.
. C:\Users\reparo\UiPath\reparo\proto48\vm\build-env.ps1  # online feeds: the offline cache lacks UiPath.Activities.Api
$d = 'C:\Users\reparo\UiPath\reparo\proto48'
$v = '0.0.1-proto.77.4'
$dotnet = 'C:\Program Files\dotnet\dotnet.exe'
Set-Location "$d\Bridge77"
& $dotnet pack -c Release -o "$d\feed" -v q 2>&1 | Where-Object { $_ -match 'error|Successfully|warn CS' } | Select-Object -First 25
Copy-Item "$d\feed\Reparo.UiPathBridge.Activities.$v.nupkg" "C:\Users\reparo\AppData\Local\Programs\UiPath\Studio\Packages\" -Force
Remove-Item -Recurse -Force "C:\Users\reparo\.nuget\packages\reparo.uipathbridge.activities\$v" -ErrorAction SilentlyContinue
$n = 'Proto77Settings'
robocopy 'C:\Users\reparo\UiPath\reparo\proto46\SpendingApproval' "$d\$n" /E /XD .local .settings /XF *.xaml SpendApp.* /NFL /NDL /NJH /NJS | Out-Null
Copy-Item "$d\Process77\*.xaml" "$d\$n\" -Force
$f = "$d\$n\project.uiproj"; (Get-Content $f -Raw) -replace 'Proto46SpendingApproval', "Proto77Settings" | Set-Content $f -Encoding UTF8
$j = Get-Content "$d\$n\project.json" -Raw | ConvertFrom-Json
$j.name = $n
$j.dependencies.'Reparo.UiPathBridge.Activities' = "[$v]"
$j.entryPoints[0].input = @()
$j | ConvertTo-Json -Depth 20 | Set-Content "$d\$n\project.json" -Encoding UTF8
"deps " + ($j.dependencies | ConvertTo-Json -Compress)
Get-ChildItem "$d\$n" | Select-Object Name, Length
