# PROTOTYPE helper (ReparoHome#83), run as SYSTEM through the guest agent: pack the Bridge into proto48\feed and Studio's local feed.
. C:\Users\reparo\UiPath\reparo\proto48\vm\build-env.ps1
$d = 'C:\Users\reparo\UiPath\reparo\proto48'
$v = (Select-Xml -Path "$d\Bridge83\Reparo.UiPathBridge.Activities.csproj" -XPath '//Version').Node.InnerText
$dotnet = 'C:\Program Files\dotnet\dotnet.exe'
Set-Location "$d\Bridge83"
& $dotnet pack -c Release -o "$d\feed" -v q 2>&1 | Where-Object { $_ -match 'error|Successfully|warn CS' } | Select-Object -First 40
if (Test-Path "$d\feed\Reparo.UiPathBridge.Activities.$v.nupkg") {
  Copy-Item "$d\feed\Reparo.UiPathBridge.Activities.$v.nupkg" "C:\Users\reparo\AppData\Local\Programs\UiPath\Studio\Packages\" -Force
  Remove-Item -Recurse -Force "C:\Users\reparo\.nuget\packages\reparo.uipathbridge.activities\$v" -ErrorAction SilentlyContinue
  "packed $v"
}
