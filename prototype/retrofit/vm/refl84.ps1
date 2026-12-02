# PROTOTYPE helper (ReparoHome#84): what Studio's activity API offers a package for a command (wizards, menus, the open workflow).
$a = [Reflection.Assembly]::LoadFrom('C:\Users\reparo\UiPath\reparo\proto48\nuget\uipath.activities.api\24.10.1\lib\net461\UiPath.Studio.Activities.Api.dll')
try { $types = $a.GetTypes() } catch [Reflection.ReflectionTypeLoadException] { $types = $_.Exception.Types | ? { $_ } }
$api = $types | ? Name -eq 'IWorkflowDesignApi'
"== IWorkflowDesignApi"; $api.GetProperties() | % { "  $($_.PropertyType.Name) $($_.Name)" }
"== types matching Wizard|Command|Menu|Workflow|Designer|Ribbon|Widget"
$types | ? { $_.Name -match 'Wizard|Command|Menu|Ribbon|Widget|ActiveDocument|Document|Editor' } | % {
  "-- $($_.FullName)"
  $_.GetProperties() | % { "   P $($_.PropertyType.Name) $($_.Name)" }
  $_.GetMethods() | ? { -not $_.IsSpecialName -and $_.DeclaringType -eq $_.DeclaringType } | % { "   M $($_.ReturnType.Name) $($_.Name)($(($_.GetParameters() | % { $_.ParameterType.Name + ' ' + $_.Name }) -join ', '))" }
}
