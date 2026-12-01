# PROTOTYPE helper (ReparoHome#77): make Cred.xaml a second entry point of Proto77Settings, then pack it as feed77\cred.nupkg.
$d = 'C:\Users\reparo\UiPath\reparo\proto48\Proto77Settings'
$j = Get-Content "$d\project.json" -Raw | ConvertFrom-Json
if (-not ($j.entryPoints | Where-Object filePath -eq 'Cred.xaml')) {
  $j.entryPoints += [pscustomobject]@{ filePath = 'Cred.xaml'; uniqueId = [guid]::NewGuid().ToString(); input = @(); output = @() }
  $j | ConvertTo-Json -Depth 20 | Set-Content "$d\project.json" -Encoding UTF8
}
Set-Location $d; Remove-Item ..\feed77\*.nupkg -ErrorAction SilentlyContinue
uip rpa pack --output-path ..\feed77 2>&1 | Select-String 'PackagePath|rror'
Copy-Item ..\feed77\Proto77Settings.1.0.0.nupkg ..\feed77\cred.nupkg
