param(
    [ValidateSet('Setup', 'Test', 'Build', 'Preview')][string]$Action = 'Test',
    [string]$Editor = 'C:\Program Files\Unity\Hub\Editor\6000.5.10f1\Editor\Unity.exe'
)
$ErrorActionPreference = 'Stop'
$taskProject = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$taskLogs = Join-Path $taskProject 'Logs'
New-Item -ItemType Directory -Path $taskLogs -Force | Out-Null
$taskArgs = @('-batchmode', '-projectPath', ('"' + $taskProject + '"'), '-logFile', ('"' + (Join-Path $taskLogs ($Action + '.log')) + '"'))
switch ($Action) {
    'Setup' { $taskArgs += @('-nographics', '-executeMethod', 'TipsyXR.Editor.ProjectSetup.Configure', '-quit') }
    'Test' { $taskArgs += @('-nographics', '-runTests', '-testPlatform', 'EditMode', '-testResults', ('"' + (Join-Path $taskProject 'TestResults.xml') + '"')) }
    'Build' { $taskArgs += @('-nographics', '-buildTarget', 'Android', '-executeMethod', 'TipsyXR.Editor.ProjectSetup.BuildQuest', '-quit') }
    'Preview' { $taskArgs += @('-executeMethod', 'TipsyXR.Editor.PreviewCapture.Start') }
}
$taskProcess = Start-Process -FilePath $Editor -ArgumentList $taskArgs -PassThru -WindowStyle Hidden -WorkingDirectory $taskProject
$taskProcess.WaitForExit()
Write-Output ("Unity " + $Action + " exit code: " + $taskProcess.ExitCode)
Write-Output ("Log: " + (Join-Path $taskLogs ($Action + '.log')))
exit $taskProcess.ExitCode
