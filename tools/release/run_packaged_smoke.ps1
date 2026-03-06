param(
    [switch]$SkipPublish,
    [int]$LaunchSeconds = 5
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$script:RepoRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot "..\.."))
$script:PublishScript = Join-Path $script:RepoRoot "gui\publish.bat"
$script:DistDir = Join-Path $script:RepoRoot "dist\PixivGetterGui"
$script:ExePath = Join-Path $script:DistDir "PixivGetterGui.exe"
$script:ArtifactsDir = Join-Path $script:RepoRoot "artifacts\smoke\packaged"
$script:SummaryPath = Join-Path $script:ArtifactsDir "summary.txt"
$script:DetailPath = Join-Path $script:ArtifactsDir "detail.log"
$script:RunStartedAt = Get-Date
$script:Checks = [System.Collections.Generic.List[object]]::new()

function New-CheckResult {
    param(
        [string]$Name,
        [bool]$Passed,
        [string]$Detail
    )

    $result = [pscustomobject]@{
        Name = $Name
        Passed = $Passed
        Detail = $Detail
    }

    [void]$script:Checks.Add($result)
}

function Write-Detail {
    param([string]$Message)

    $line = "[{0}] {1}" -f (Get-Date).ToString("O"), $Message
    Write-Host $line
    Add-Content -Path $script:DetailPath -Value $line -Encoding UTF8
}

function Assert-PathExists {
    param(
        [string]$Name,
        [string]$Path
    )

    if (-not (Test-Path $Path)) {
        throw ("{0} missing: {1}" -f $Name, $Path)
    }

    New-CheckResult -Name $Name -Passed $true -Detail $Path
    Write-Detail ("PASS {0}: {1}" -f $Name, $Path)
}

function Get-OptionalFileHash {
    param([string]$Path)

    if (-not (Test-Path $Path)) {
        return $null
    }

    return (Get-FileHash -Path $Path -Algorithm SHA256).Hash
}

function Find-LatestFile {
    param(
        [string]$Directory,
        [string]$Filter,
        [datetime]$Since,
        [string[]]$ExcludePaths = @()
    )

    if (-not (Test-Path $Directory)) {
        return $null
    }

    return Get-ChildItem -Path $Directory -Filter $Filter -File |
        Where-Object { $_.LastWriteTime -ge $Since -and ($ExcludePaths -notcontains $_.FullName) } |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
}

function Restore-SmokeConfig {
    param(
        [string]$ConfigPath,
        [string]$BackupPath,
        [bool]$CreatedDirectory
    )

    if (Test-Path $BackupPath) {
        Move-Item -Path $BackupPath -Destination $ConfigPath -Force
        return
    }

    if (Test-Path $ConfigPath) {
        Remove-Item -Path $ConfigPath -Force
    }

    $dataDir = Split-Path -Path $ConfigPath -Parent
    if ($CreatedDirectory -and (Test-Path $dataDir) -and -not (Get-ChildItem -Path $dataDir -Force | Select-Object -First 1)) {
        Remove-Item -Path $dataDir -Force
    }
}

function Stop-SmokeProcess {
    param([System.Diagnostics.Process]$Process)

    if ($Process.HasExited) {
        return
    }

    try {
        if ($Process.CloseMainWindow()) {
            if ($Process.WaitForExit(5000)) {
                return
            }
        }
    }
    catch {
        Write-Detail ("WARN Unable to close packaged process gracefully: {0}" -f $_.Exception.Message)
    }

    Stop-Process -Id $Process.Id -Force -ErrorAction SilentlyContinue
    $Process.WaitForExit()
}

function Invoke-DegradedPythonMissingCheck {
    param([int]$TimeoutSeconds)

    $isolationRoot = Join-Path ([System.IO.Path]::GetTempPath()) "PixivGetterGuiPackagedSmoke\isolated_runtime"
    $artifactLogCopyDir = Join-Path $script:ArtifactsDir "isolated_runtime_logs"

    if (Test-Path $isolationRoot) {
        Remove-Item -Path $isolationRoot -Recurse -Force
    }

    if (Test-Path $artifactLogCopyDir) {
        Remove-Item -Path $artifactLogCopyDir -Recurse -Force
    }

    New-Item -ItemType Directory -Force -Path $isolationRoot | Out-Null
    Copy-Item -Path (Join-Path $script:DistDir "*") -Destination $isolationRoot -Recurse -Force

    $isolatedExePath = Join-Path $isolationRoot "PixivGetterGui.exe"
    $isolatedConfigPath = Join-Path $isolationRoot "data\config.json"
    if (Test-Path $isolatedConfigPath) {
        Remove-Item -Path $isolatedConfigPath -Force
    }

    $isolatedLogsDir = Join-Path $isolationRoot "logs"
    if (Test-Path $isolatedLogsDir) {
        Remove-Item -Path $isolatedLogsDir -Recurse -Force
    }

    $runStarted = Get-Date
    Write-Detail ("Launching isolated packaged GUI with autorun: {0}" -f $isolatedExePath)
    $isolatedProcess = Start-Process -FilePath $isolatedExePath -WorkingDirectory $isolationRoot -ArgumentList "--autorun-bookmarks-dry-run" -PassThru

    try {
        if (-not $isolatedProcess.WaitForExit($TimeoutSeconds * 1000)) {
            Stop-SmokeProcess -Process $isolatedProcess
            throw "Isolated autorun did not exit within $TimeoutSeconds seconds."
        }

        if ($isolatedProcess.ExitCode -ne 2) {
            throw "Isolated autorun exit code was $($isolatedProcess.ExitCode), expected 2 when Python runtime is unavailable."
        }

        New-CheckResult -Name "degraded autorun exit" -Passed $true -Detail ("ExitCode={0}" -f $isolatedProcess.ExitCode)
        Write-Detail ("PASS degraded autorun exit: ExitCode={0}" -f $isolatedProcess.ExitCode)

        $sessionLog = Find-LatestFile -Directory $isolatedLogsDir -Filter "gui_*.log" -Since $runStarted
        if (-not $sessionLog) {
            throw "Isolated packaged run did not create gui_*.log in $isolatedLogsDir."
        }

        New-CheckResult -Name "degraded session log" -Passed $true -Detail $sessionLog.FullName
        Write-Detail ("PASS degraded session log: {0}" -f $sessionLog.FullName)

        $diagnosticsLog = Find-LatestFile -Directory $isolatedLogsDir -Filter "gui_diagnostics_*.log" -Since $runStarted
        if (-not $diagnosticsLog) {
            throw "Isolated packaged run did not create gui_diagnostics_*.log in $isolatedLogsDir."
        }

        $diagnosticsContent = Get-Content -Path $diagnosticsLog.FullName -Raw
        if ($diagnosticsContent -notmatch "Main\.SettingsLoadPython|Main\.BuildRequest") {
            throw "Isolated diagnostics log did not contain Python-missing markers: $($diagnosticsLog.FullName)"
        }

        New-CheckResult -Name "degraded python-not-found diagnostics" -Passed $true -Detail $diagnosticsLog.FullName
        Write-Detail ("PASS degraded python-not-found diagnostics: {0}" -f $diagnosticsLog.FullName)

        Copy-Item -Path $isolatedLogsDir -Destination $artifactLogCopyDir -Recurse -Force
    }
    finally {
        if (-not $isolatedProcess.HasExited) {
            Stop-SmokeProcess -Process $isolatedProcess
        }

        if (Test-Path $isolationRoot) {
            Remove-Item -Path $isolationRoot -Recurse -Force
        }
    }
}

New-Item -ItemType Directory -Force -Path $script:ArtifactsDir | Out-Null
Set-Content -Path $script:DetailPath -Value ("Packaged smoke started at {0}" -f $script:RunStartedAt.ToString("O")) -Encoding UTF8

$repoConfigPath = Join-Path $script:RepoRoot "data\config.json"
$repoConfigHashBefore = Get-OptionalFileHash -Path $repoConfigPath
$distConfigPath = Join-Path $script:DistDir "data\config.json"
$distConfigBackupPath = Join-Path $script:ArtifactsDir "dist_config_backup.json"
$distConfigDirCreated = $false
$process = $null
$smokeSucceeded = $false

try {
    Write-Detail ("Repo root: {0}" -f $script:RepoRoot)

    if (-not $SkipPublish) {
        Write-Detail ("Running publish script: {0}" -f $script:PublishScript)
        & $script:PublishScript
        if ($LASTEXITCODE -ne 0) {
            throw "publish.bat failed with exit code $LASTEXITCODE"
        }

        New-CheckResult -Name "publish.bat" -Passed $true -Detail "publish.bat completed successfully."
        Write-Detail "PASS publish.bat"
    }
    else {
        New-CheckResult -Name "publish.bat" -Passed $true -Detail "Skipped by -SkipPublish."
        Write-Detail "PASS publish.bat (skipped)"
    }

    Assert-PathExists -Name "packaged exe" -Path $script:ExePath
    Assert-PathExists -Name "help ja" -Path (Join-Path $script:DistDir "Resources\help\ja\index.html")
    Assert-PathExists -Name "help en" -Path (Join-Path $script:DistDir "Resources\help\en\index.html")
    Assert-PathExists -Name "help shared style" -Path (Join-Path $script:DistDir "Resources\help\shared\style.css")

    if (Test-Path $distConfigBackupPath) {
        Remove-Item -Path $distConfigBackupPath -Force
    }

    $distDataDir = Split-Path -Path $distConfigPath -Parent
    if (-not (Test-Path $distDataDir)) {
        New-Item -ItemType Directory -Path $distDataDir -Force | Out-Null
        $distConfigDirCreated = $true
    }

    if (Test-Path $distConfigPath) {
        Copy-Item -Path $distConfigPath -Destination $distConfigBackupPath -Force
        Write-Detail ("Backed up packaged config to {0}" -f $distConfigBackupPath)
    }

    Set-Content -Path $distConfigPath -Value "{ invalid json for smoke" -Encoding UTF8
    Write-Detail ("Injected invalid packaged config: {0}" -f $distConfigPath)

    $primaryLogDir = Join-Path $script:DistDir "logs"
    if (Test-Path $primaryLogDir) {
        Remove-Item -Path $primaryLogDir -Recurse -Force
    }

    $fallbackLogDir = Join-Path $env:LOCALAPPDATA "PixivGetterGui\logs"
    $fallbackLogBefore = @()
    if (Test-Path $fallbackLogDir) {
        $fallbackLogBefore = @(Get-ChildItem -Path $fallbackLogDir -Filter "gui_diagnostics_*.log" -File)
    }

    Write-Detail ("Launching packaged GUI for {0} seconds." -f $LaunchSeconds)
    $process = Start-Process -FilePath $script:ExePath -WorkingDirectory $script:DistDir -PassThru
    Start-Sleep -Seconds $LaunchSeconds

    if ($process.HasExited) {
        if ($process.ExitCode -ne 0) {
            throw "Packaged GUI exited early with code $($process.ExitCode)."
        }

        New-CheckResult -Name "launch smoke" -Passed $true -Detail ("Process exited cleanly before timeout. ExitCode={0}" -f $process.ExitCode)
        Write-Detail ("PASS launch smoke: exited cleanly (ExitCode={0})" -f $process.ExitCode)
    }
    else {
        New-CheckResult -Name "launch smoke" -Passed $true -Detail ("Process remained responsive for {0} seconds. PID={1}" -f $LaunchSeconds, $process.Id)
        Write-Detail ("PASS launch smoke: process alive after timeout (PID={0})" -f $process.Id)
    }

    Stop-SmokeProcess -Process $process
    $process = $null

    $primaryLogs = @()
    if (Test-Path $primaryLogDir) {
        $primaryLogs = @(Get-ChildItem -Path $primaryLogDir -Filter "gui_diagnostics_*.log" -File | Where-Object { $_.LastWriteTime -ge $script:RunStartedAt.AddSeconds(-2) })
    }

    $fallbackLogs = @()
    if (Test-Path $fallbackLogDir) {
        $fallbackLogs = @(Get-ChildItem -Path $fallbackLogDir -Filter "gui_diagnostics_*.log" -File | Where-Object { $_.LastWriteTime -ge $script:RunStartedAt.AddSeconds(-2) -and ($fallbackLogBefore.FullName -notcontains $_.FullName) })
    }

    $effectiveLog = $primaryLogs | Select-Object -First 1
    if (-not $effectiveLog) {
        $effectiveLog = $fallbackLogs | Select-Object -First 1
    }

    if (-not $effectiveLog) {
        throw "No packaged diagnostics log was created in $primaryLogDir or $fallbackLogDir."
    }

    $logContent = Get-Content -Path $effectiveLog.FullName -Raw
    if ($logContent -notmatch "App\.ThemePreload") {
        throw "Diagnostics log did not contain App.ThemePreload marker: $($effectiveLog.FullName)"
    }

    New-CheckResult -Name "diagnostics log" -Passed $true -Detail $effectiveLog.FullName
    Write-Detail ("PASS diagnostics log: {0}" -f $effectiveLog.FullName)

    $repoConfigHashAfter = Get-OptionalFileHash -Path $repoConfigPath
    if ($repoConfigHashBefore -ne $repoConfigHashAfter) {
        throw "Repository data/config.json changed during packaged smoke."
    }

    New-CheckResult -Name "repo config untouched" -Passed $true -Detail ($repoConfigPath)
    Write-Detail ("PASS repo config untouched: {0}" -f $repoConfigPath)

    Invoke-DegradedPythonMissingCheck -TimeoutSeconds ([Math]::Max($LaunchSeconds + 12, 15))

    $smokeSucceeded = $true
}
catch {
    $message = $_.Exception.Message
    New-CheckResult -Name "smoke result" -Passed $false -Detail $message
    Write-Detail ("FAIL smoke result: {0}" -f $message)
    throw
}
finally {
    if ($process) {
        Stop-SmokeProcess -Process $process
    }

    Restore-SmokeConfig -ConfigPath $distConfigPath -BackupPath $distConfigBackupPath -CreatedDirectory:$distConfigDirCreated

    $status = if ($smokeSucceeded) { "PASS" } else { "FAIL" }
    $summary = New-Object System.Collections.Generic.List[string]
    $summary.Add(("Packaged smoke: {0}" -f $status))
    $summary.Add(("Started: {0}" -f $script:RunStartedAt.ToString("O")))
    $summary.Add(("Repo root: {0}" -f $script:RepoRoot))
    foreach ($check in $script:Checks) {
        $summary.Add(("- {0}: {1} ({2})" -f $check.Name, ($(if ($check.Passed) { "PASS" } else { "FAIL" })), $check.Detail))
    }
    Set-Content -Path $script:SummaryPath -Value $summary -Encoding UTF8
    Write-Detail ("Summary written to {0}" -f $script:SummaryPath)
}
