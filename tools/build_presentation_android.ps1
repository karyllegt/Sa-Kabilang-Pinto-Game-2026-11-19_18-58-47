param(
    [string]$EditorRoot,
    [string]$EditorVersion,
    [switch]$CompressBuildCache,
    [switch]$KeepFailedBuildCache,
    [string]$TemporaryRoot = [IO.Path]::GetTempPath()
)
$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
. "$PSScriptRoot/resolve_unity_editor.ps1"
$EditorRoot = Resolve-SkpUnityEditorRoot -ProjectRoot $projectRoot -EditorRoot $EditorRoot -Android
$editorPath = Join-Path $EditorRoot 'Editor/Unity.exe'
if (-not $EditorVersion) { $EditorVersion = ((Get-Item -LiteralPath $editorPath).VersionInfo.ProductVersion -split '_', 2)[0] }
$TemporaryRoot = (Resolve-Path -LiteralPath $TemporaryRoot).ProviderPath
$copyRoot = [IO.Path]::GetFullPath((Join-Path $TemporaryRoot ('skp-a-' + [guid]::NewGuid().ToString('N').Substring(0, 10))))
$androidTools = Join-Path $EditorRoot 'Editor/Data/PlaybackEngines/AndroidPlayer'
$resultsRoot = Join-Path $projectRoot 'tests/Results'
$logRoot = Join-Path $projectRoot 'Logs'
$deliveryRoot = Join-Path $projectRoot 'Builds/Presentation/Android'
$phaseFile = Join-Path $resultsRoot 'presentation_active_phase.txt'
$process = $null
$delivered = $false
try {
    New-Item -ItemType Directory -Path $copyRoot | Out-Null
    if ($CompressBuildCache) {
        & compact.exe /C /Q $copyRoot
        if ($LASTEXITCODE -ne 0) { throw 'Could not enable NTFS compression for the Android build copy.' }
    }
    New-Item -ItemType Directory -Force $resultsRoot,$logRoot | Out-Null
    Set-Content -LiteralPath $phaseFile 'Preparing isolated Android source copy.'
    foreach ($directory in @('Assets','Packages','ProjectSettings')) {
        & robocopy (Join-Path $projectRoot $directory) (Join-Path $copyRoot $directory) /E /R:1 /W:1 /NFL /NDL /NJH /NJS /XD _Recovery /XF 'InitTestScene*.unity' 'InitTestScene*.unity.meta' '_Recovery.meta'
        if ($LASTEXITCODE -gt 7) { throw "Source copy failed: $directory" }
    }
    # Only the disposable copy uses the Android-capable editor version.
    [IO.File]::WriteAllText((Join-Path $copyRoot 'ProjectSettings/ProjectVersion.txt'), "m_EditorVersion: $EditorVersion`n")
    $logPath = Join-Path $logRoot 'PresentationAndroid.log'
    $arguments = @('-batchmode','-nographics','-quit','-projectPath',('"' + $copyRoot + '"'),'-buildTarget','Android',
        '-executeMethod','SkpHandoffBuild.Android','-force-d3d11','--burst-disable-compilation',
        '-job-worker-count','2','-desiredWorkerCount','1','-logFile',('"' + $logPath + '"'))
    $buildEnvironment = @{
        SKP_ANDROID_SDK = Join-Path $androidTools 'SDK'
        SKP_ANDROID_NDK = Join-Path $androidTools 'NDK'
        SKP_ANDROID_JDK = Join-Path $androidTools 'OpenJDK'
    }
    $prior = @{}
    try {
        foreach ($name in $buildEnvironment.Keys) {
            $prior[$name] = [Environment]::GetEnvironmentVariable($name)
            [Environment]::SetEnvironmentVariable($name, $buildEnvironment[$name])
        }
        $process = Start-Process -FilePath $editorPath -ArgumentList $arguments -WindowStyle Hidden -PassThru
    } finally {
        foreach ($name in $prior.Keys) { [Environment]::SetEnvironmentVariable($name, $prior[$name]) }
    }
    Set-Content -LiteralPath $phaseFile "Android build PID $($process.Id)"
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) { throw "Android build editor exited $($process.ExitCode); inspect $logPath" }
    $builtApk = Join-Path $copyRoot 'Builds/Presentation/Android/SaKabilangPinto-playtest.apk'
    if (-not (Test-Path -LiteralPath $builtApk)) { throw 'Editor returned without producing the APK' }
    $licences = Join-Path $deliveryRoot 'Licences'
    New-Item -ItemType Directory -Force $licences | Out-Null
    Copy-Item -LiteralPath $builtApk -Destination (Join-Path $deliveryRoot 'SaKabilangPinto-playtest.apk') -Force
    Copy-Item -LiteralPath (Join-Path $copyRoot 'tests/Results/presentation_android_build.txt') -Destination $resultsRoot -Force
    foreach ($file in @('AUDIO_SOURCES.md','CREDITS.md','Assets/Audio/Licensed/Foley/LICENSE.txt',
        'Assets/Audio/Licensed/Foley/RECORDING_CREDITS.txt','Assets/Audio/Licensed/Music/ATTRIBUTION.txt',
        'Assets/Audio/Licensed/Foley/church_bell.wav','reference/audio-licenses/churchbell.flac')) {
        Copy-Item -LiteralPath (Join-Path $projectRoot $file) -Destination $licences -Force
    }
    $delivered = $true
} finally {
    if ($KeepFailedBuildCache -and -not $delivered) {
        Write-Warning "Android build files retained at $copyRoot"
    } elseif ((-not $process -or $process.HasExited) -and (Test-Path -LiteralPath $copyRoot)) {
        $resolved = (Resolve-Path -LiteralPath $copyRoot).ProviderPath
        if ($resolved -ne $copyRoot -or (Split-Path -Parent $resolved) -ne $TemporaryRoot.TrimEnd('\','/') -or
            (Get-Item -LiteralPath $resolved).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) {
            throw "Refusing to remove the Android build copy at $resolved"
        }
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
Write-Output "Android APK prepared with $EditorVersion from isolated source copy: $deliveryRoot"
