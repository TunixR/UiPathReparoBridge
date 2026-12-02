# PROTOTYPE helper (ReparoHome#84), run as SYSTEM through the guest agent: build the retrofit CLI; with -Bridge, also pack the Bridge.
param([switch]$Bridge)
. C:\Users\reparo\UiPath\reparo\proto48\vm\build-env.ps1
$d = 'C:\Users\reparo\UiPath\reparo\proto48'
$dotnet = 'C:\Program Files\dotnet\dotnet.exe'
Set-Location "$d\p84\Retrofit\Cli"
& $dotnet build -c Release -o "$d\p84\Retrofit\bin" -v q 2>&1 | Where-Object { $_ -match 'error|Build succeeded|warn CS' } | Select-Object -First 40
if ($Bridge) {
  $v = (Select-Xml -Path "$d\p84\Bridge\Reparo.UiPathBridge.Activities.csproj" -XPath '//Version').Node.InnerText
  Set-Location "$d\p84\Bridge"
  & $dotnet pack -c Release -o "$d\feed" -v q 2>&1 | Where-Object { $_ -match 'error|Successfully|warn CS' } | Select-Object -First 40
  if (Test-Path "$d\feed\Reparo.UiPathBridge.Activities.$v.nupkg") {
    Copy-Item "$d\feed\Reparo.UiPathBridge.Activities.$v.nupkg" "C:\Users\reparo\AppData\Local\Programs\UiPath\Studio\Packages\" -Force
    Remove-Item -Recurse -Force "C:\Users\reparo\.nuget\packages\reparo.uipathbridge.activities\$v" -ErrorAction SilentlyContinue
    "packed $v"
  }
}
