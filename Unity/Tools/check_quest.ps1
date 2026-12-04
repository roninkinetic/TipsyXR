[CmdletBinding()]
param(
    [string]$Adb,
    [string]$Serial,
    [switch]$Launch,
    [switch]$Restart,
    [ValidateRange(5, 300)][int]$CaptureSeconds = 45
)

$ErrorActionPreference = 'Stop'
$package = 'world.rke.tipsyxr'
$vrCategory = 'com.oculus.intent.category.VR'
if ($Restart -and -not $Launch) { throw 'Use -Restart together with -Launch.' }

if (-not $Adb) {
    $command = Get-Command adb -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($command) { $Adb = $command.Source }
    else {
        $sdkRoots = @($env:ANDROID_SDK_ROOT, $env:ANDROID_HOME)
        if ($env:LOCALAPPDATA) { $sdkRoots += Join-Path $env:LOCALAPPDATA 'Android/Sdk' }
        foreach ($sdkRoot in $sdkRoots) {
            if (-not $sdkRoot) { continue }
            $candidate = Join-Path $sdkRoot 'platform-tools/adb.exe'
            if (Test-Path -LiteralPath $candidate -PathType Leaf) { $Adb = $candidate; break }
        }
    }
}
if (-not $Adb) { throw 'ADB is unavailable. Pass -Adb with the path to adb.exe.' }

$deviceOutput = @(& $Adb devices -l 2>&1)
if ($LASTEXITCODE -ne 0) { throw "ADB could not list devices. $($deviceOutput -join ' ')" }
$devices = @($deviceOutput | ForEach-Object {
    if ([string]$_ -match '^(\S+)\s+(device|unauthorized|offline)(?:\s|$)') {
        [pscustomobject]@{ Serial = $Matches[1]; State = $Matches[2] }
    }
})
if ($Serial) {
    $quest = $devices | Where-Object { $_.Serial -ceq $Serial } | Select-Object -First 1
    if (-not $quest) { throw "ADB did not list $Serial. Check the headset's USB connection." }
} else {
    $authorized = @($devices | Where-Object State -eq 'device')
    if ($authorized.Count -gt 1) { throw 'More than one ADB device is ready. Select the Quest with -Serial.' }
    if ($authorized.Count -eq 1) { $quest = $authorized[0] }
    elseif ($devices.Count -eq 1) { $quest = $devices[0] }
    else { throw 'No authorized Quest is available through ADB. Connect it and approve USB debugging in the headset.' }
}
if ($quest.State -ne 'device') { throw "ADB reports $($quest.State). Unlock the headset and approve USB debugging." }
$adbSelection = @('-s', $quest.Serial)

function Invoke-QuestAdb {
    param([string[]]$AdbArguments, [switch]$AllowNoProcess)

    $result = @(& $Adb @adbSelection @AdbArguments 2>&1)
    $adbExitCode = $LASTEXITCODE
    if ($adbExitCode -eq 1 -and $AllowNoProcess -and $result.Count -eq 0) { return }
    if ($adbExitCode -ne 0) { throw "ADB failed running $($AdbArguments -join ' '). $($result -join ' ')" }
    $result | ForEach-Object { [string]$_ }
}

function Read-DeviceProperty {
    param([string]$Name)
    ((Invoke-QuestAdb -AdbArguments @('shell', 'getprop', $Name)) -join '').Trim()
}

$model = Read-DeviceProperty 'ro.product.model'
$sdkLevel = Read-DeviceProperty 'ro.build.version.sdk'
$deviceAbis = Read-DeviceProperty 'ro.product.cpu.abilist'
Write-Output "Device $model, Android API $sdkLevel, ABIs $deviceAbis"

$installed = Invoke-QuestAdb -AdbArguments @('shell', 'dumpsys', 'package', $package)
$packageFields = $installed | Select-String -Pattern 'primaryCpuAbi=|versionName=|versionCode=.*minSdk=' | ForEach-Object { $_.Line.Trim() }
if (-not $packageFields) { throw "TipsyXR is missing on $model. Install the development APK before running the check." }
$packageFields | Write-Output
$minimumSdk = [regex]::Match(($packageFields -join ' '), '\bminSdk=(\d+)')
if ($minimumSdk.Success -and $sdkLevel -match '^\d+$' -and [int]$sdkLevel -lt [int]$minimumSdk.Groups[1].Value) {
    throw "The headset is below the installed APK's minimum of Android API $($minimumSdk.Groups[1].Value)."
}
if ($deviceAbis -notmatch '(^|,)arm64-v8a(,|$)') { throw 'The device does not advertise ARM64 support.' }

$activityPattern = '^' + [regex]::Escape($package) + '/[\w.$]+$'
$activity = Invoke-QuestAdb -AdbArguments @('shell', 'cmd', 'package', 'resolve-activity', '--brief',
    '-a', 'android.intent.action.MAIN', '-c', $vrCategory, '-p', $package) |
    Where-Object { $_.Trim() -match $activityPattern } | Select-Object -Last 1
if (-not $activity) { throw 'The installed package has no resolvable VR launch activity.' }
$activity = $activity.Trim()
Write-Output "VR activity $activity"
if (-not $Launch) { return }

$existingProcess = Invoke-QuestAdb -AdbArguments @('shell', 'pidof', $package) -AllowNoProcess
if ($existingProcess -and -not $Restart) {
    throw 'TipsyXR is already running. Close it from the headset or use -Restart to start a fresh diagnostics run.'
}
if ($existingProcess -and $Restart) {
    Invoke-QuestAdb -AdbArguments @('shell', 'am', 'force-stop', $package) | Out-Null
}

$runId = 'qa-' + [Guid]::NewGuid().ToString('N').Substring(0, 12)
$logs = Join-Path $PSScriptRoot '../Logs'
New-Item -ItemType Directory -Path $logs -Force | Out-Null
$logPath = Join-Path $logs "Quest-$runId.log"
$streamOutput = Join-Path $logs "Quest-$runId.stdout.tmp"
$streamError = Join-Path $logs "Quest-$runId.stderr.tmp"
$logPattern = "TIPSYXR_QA $runId "
$captureProcess = $null
$captureEndedEarly = $false
$records = @()

try {
    $captureArguments = $adbSelection + @('logcat', '-T', '1', '-s', 'Unity')
    $captureProcess = Start-Process -FilePath $Adb -ArgumentList $captureArguments -PassThru -WindowStyle Hidden `
        -RedirectStandardOutput $streamOutput -RedirectStandardError $streamError
    Start-Sleep -Milliseconds 200
    if ($captureProcess.HasExited) { throw 'Live ADB log capture stopped before TipsyXR could launch.' }

    Invoke-QuestAdb -AdbArguments @('shell', 'am', 'start', '-W', '-n', $activity, '-a', 'android.intent.action.MAIN',
        '-c', $vrCategory, '--ez', 'tipsyxr_qa', 'true', '--es', 'tipsyxr_qa_run', $runId)
    Write-Host "Collecting diagnostics for $CaptureSeconds seconds. Check both modes and the pause/resume flow in the headset."
    $timer = [Diagnostics.Stopwatch]::StartNew()
    while (-not $captureProcess.HasExited -and $timer.Elapsed.TotalSeconds -lt $CaptureSeconds) {
        $remainingMs = [Math]::Max(1, [Math]::Ceiling(($CaptureSeconds - $timer.Elapsed.TotalSeconds) * 1000))
        Start-Sleep -Milliseconds ([Math]::Min(1000, $remainingMs))
    }
    $captureEndedEarly = $captureProcess.HasExited -and $timer.Elapsed.TotalSeconds -lt $CaptureSeconds
}
finally {
    try {
        if ($captureProcess) {
            if (-not $captureProcess.HasExited) {
                try { $captureProcess.Kill() }
                catch [System.InvalidOperationException] {
                    if (-not $captureProcess.HasExited) { throw }
                }
            }
            [void]$captureProcess.WaitForExit(3000)
            $captureProcess.Dispose()
        }

        if (Test-Path -LiteralPath $streamOutput) {
            $records = @(Get-Content -LiteralPath $streamOutput -Encoding utf8 |
                Where-Object { $_.Contains($logPattern) })
            if ($records.Count -gt 0) {
                Set-Content -LiteralPath $logPath -Value $records -Encoding utf8
                Write-Output "Diagnostics saved to $((Resolve-Path -LiteralPath $logPath).Path)"
            }
        }
        if (Test-Path -LiteralPath $streamError) {
            $captureError = (Get-Content -LiteralPath $streamError -Encoding utf8) -join ' '
            if ($captureError) { Write-Warning "Live ADB log capture: $captureError" }
        }
    }
    finally {
        Remove-Item -LiteralPath $streamOutput, $streamError -ErrorAction SilentlyContinue
    }
}

if ($captureEndedEarly) { Write-Warning 'Live ADB log capture ended before the requested duration.' }
$process = Invoke-QuestAdb -AdbArguments @('shell', 'pidof', $package) -AllowNoProcess
$foregroundPattern = '(?:topResumedActivity|mResumedActivity).*' + [regex]::Escape($package) + '/'
$foreground = Invoke-QuestAdb -AdbArguments @('shell', 'dumpsys', 'activity', 'activities') |
    Where-Object { $_ -match $foregroundPattern } |
    Select-Object -First 1
Write-Output "After capture, process running=$([bool]$process), resumed activity=$([bool]$foreground)"

if ($records.Count -eq 0) {
    throw 'No opt-in Unity diagnostics were recorded. Confirm this APK includes Quest diagnostics and stayed open in the headset.'
}
$records | Write-Output
