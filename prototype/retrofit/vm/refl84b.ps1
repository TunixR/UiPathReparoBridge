# PROTOTYPE helper (ReparoHome#84): members of the Studio services a retrofit command could use.
$a = [Reflection.Assembly]::LoadFrom('C:\Users\reparo\UiPath\reparo\proto48\nuget\uipath.activities.api\24.10.1\lib\net461\UiPath.Studio.Activities.Api.dll')
try { $types = $a.GetTypes() } catch [Reflection.ReflectionTypeLoadException] { $types = $_.Exception.Types | ? { $_ } }
foreach ($n in 'IWorkflowOperationsService','IWizardExecutionContext','WizardBase','IDialogService','IProjectPropertiesService','IWindowOperationsService','IStudioBusyService') {
  $t = $types | ? Name -eq $n
  "-- $($t.FullName)"
  $t.GetProperties() | % { "   P $($_.PropertyType.ToString()) $($_.Name)" }
  $t.GetMethods() | ? { -not $_.IsSpecialName } | % { "   M $($_.ReturnType.ToString()) $($_.Name)($(($_.GetParameters() | % { $_.ParameterType.ToString() + ' ' + $_.Name }) -join ', '))" }
}
