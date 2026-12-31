$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$logDir = Join-Path $root "artifacts"
$log = Join-Path $logDir "launcher-last-error.txt"
New-Item -ItemType Directory -Force -Path $logDir | Out-Null

function Write-LaunchError([string]$msg) {
    Set-Content -Path $log -Value (("" + (Get-Date -Format o) + " ") + $msg) -Encoding UTF8
    try {
        Add-Type -AssemblyName System.Windows.Forms -ErrorAction Stop
        [System.Windows.Forms.MessageBox]::Show($msg, "Windows 关机助手") | Out-Null
    } catch { }
}

try {
    $rid = "win-x64"
    $base = Join-Path $root ("artifacts\portable\" + $rid)
    $serviceExe = [System.IO.Path]::GetFullPath((Join-Path $base "service\ShutdownAssistant.Service.exe"))
    $desktopExe = [System.IO.Path]::GetFullPath((Join-Path $base "desktop\ShutdownAssistant.Desktop.exe"))

    if (-not (Test-Path -LiteralPath $serviceExe) -or -not (Test-Path -LiteralPath $desktopExe)) {
        $publish = Join-Path $PSScriptRoot "publish-portable.ps1"
        Start-Process -FilePath "powershell.exe" -ArgumentList @(
            "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $publish, $rid
        ) -Wait -WorkingDirectory $root
    }

    if (-not (Test-Path -LiteralPath $serviceExe)) { throw ("找不到服务程序: " + $serviceExe) }
    if (-not (Test-Path -LiteralPath $desktopExe)) { throw ("找不到桌面程序: " + $desktopExe) }

    if (-not (Get-Process -Name "ShutdownAssistant.Service" -ErrorAction SilentlyContinue)) {
        Start-Process -FilePath $serviceExe -WorkingDirectory ([System.IO.Path]::GetDirectoryName($serviceExe)) -WindowStyle Hidden | Out-Null
        Start-Sleep -Seconds 2
        if (-not (Get-Process -Name "ShutdownAssistant.Service" -ErrorAction SilentlyContinue)) {
            throw "后台服务启动失败。"
        }
    }

    # Always start Desktop.exe: if already running, the second instance asks the first to show UI and exits.
    Start-Process -FilePath $desktopExe -WorkingDirectory ([System.IO.Path]::GetDirectoryName($desktopExe)) | Out-Null
    Start-Sleep -Milliseconds 800
    if (-not (Get-Process -Name "ShutdownAssistant.Desktop" -ErrorAction SilentlyContinue)) {
        throw "桌面程序启动失败。"
    }

    if (Test-Path -LiteralPath $log) {
        Remove-Item -LiteralPath $log -Force -ErrorAction SilentlyContinue
    }
}
catch {
    Write-LaunchError $_.Exception.Message
    exit 1
}
