function Resolve-SkpUnityEditorRoot {
    param(
        [Parameter(Mandatory)][string]$ProjectRoot,
        [string]$EditorRoot,
        [switch]$Android
    )

    if (-not $EditorRoot) { $EditorRoot = $env:SKP_UNITY_EDITOR_ROOT }
    if ($EditorRoot) {
        if (-not (Test-Path -LiteralPath (Join-Path $EditorRoot 'Editor/Unity.exe') -PathType Leaf)) {
            throw "Unity.exe was not found under $EditorRoot."
        }
        if ($Android -and -not (Test-Path -LiteralPath (Join-Path $EditorRoot 'Editor/Data/PlaybackEngines/AndroidPlayer') -PathType Container)) {
            throw "Android Build Support was not found under $EditorRoot."
        }
        return (Resolve-Path -LiteralPath $EditorRoot).ProviderPath
    }

    $versionFile = Join-Path $ProjectRoot 'ProjectSettings/ProjectVersion.txt'
    if ((Get-Content -LiteralPath $versionFile -Raw) -notmatch '(?m)^m_EditorVersion:\s*((\d+\.\d+)\.\S+)') {
        throw "Could not read the Unity version from $versionFile."
    }
    $version = $Matches[1]
    $release = $Matches[2]
    $hubRoot = Join-Path $env:ProgramFiles 'Unity/Hub/Editor'
    $projectEditor = Join-Path $hubRoot $version
    if ((Test-Path -LiteralPath (Join-Path $projectEditor 'Editor/Unity.exe') -PathType Leaf) -and
        (-not $Android -or (Test-Path -LiteralPath (Join-Path $projectEditor 'Editor/Data/PlaybackEngines/AndroidPlayer') -PathType Container))) {
        return $projectEditor
    }

    if ($Android -and (Test-Path -LiteralPath $hubRoot -PathType Container)) {
        $releasePattern = '^' + [regex]::Escape($release) + '\.(\d+)f(\d+)$'
        $compatible = Get-ChildItem -LiteralPath $hubRoot -Directory | ForEach-Object {
            if ($_.Name -match $releasePattern -and (Test-Path -LiteralPath (Join-Path $_.FullName 'Editor/Unity.exe') -PathType Leaf) -and
                (Test-Path -LiteralPath (Join-Path $_.FullName 'Editor/Data/PlaybackEngines/AndroidPlayer') -PathType Container)) {
                [pscustomobject]@{ Root = $_.FullName; Version = [version]"$release.$($Matches[1]).$($Matches[2])" }
            }
        } | Sort-Object Version -Descending | Select-Object -First 1
        if ($compatible) { return $compatible.Root }
    }

    throw "Unity $version could not be found with the requested build support. Set SKP_UNITY_EDITOR_ROOT or pass -EditorRoot with your Unity installation folder."
}
