# PROTOTYPE helper (ReparoHome#77): give the Debug and Release profiles different Reparo values; optionally set REPARO_ROBOT_KEY for the user.
param([string]$EnvKey = '')
$s = 'C:\Users\reparo\UiPath\reparo\proto48\Proto77Settings\.settings'
'{"Reparo.Connection.BaseUrl":"http://debug.example","Reparo.Connection.ModelFormat":"bpmn","Reparo.Connection.SilenceTimeoutSeconds":"11","Reparo.Connection.RobotKey":"PROBE-DEBUG-NOT-A-SECRET"}' | Set-Content "$s\Debug\settings-4da0d141.json" -Encoding UTF8 -NoNewline
'{"Reparo.Connection.BaseUrl":"http://release.example","Reparo.Connection.ModelFormat":"compact","Reparo.Connection.SilenceTimeoutSeconds":"22","Reparo.Connection.RobotKey":"PROBE-RELEASE-NOT-A-SECRET"}' | Set-Content "$s\Release\settings-4da0d141.json" -Encoding UTF8 -NoNewline
[Environment]::SetEnvironmentVariable('REPARO_ROBOT_KEY', $(if ($EnvKey) { $EnvKey } else { $null }), 'User')
Get-Content "$s\Debug\settings-4da0d141.json", "$s\Release\settings-4da0d141.json"
