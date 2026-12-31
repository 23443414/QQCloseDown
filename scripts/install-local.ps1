# Local developer install: publish self-contained x64 and register Windows Service.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$env:Path = [System.Environment]::GetEnvironmentVariable('Path','Machine') + ';' + [System.Environment]::GetEnvironmentVariable('Path','User')

$installRoot = Join-Path ${env:ProgramFiles} 'ShutdownAssistant'
$dataRoot = Join-Path $env:ProgramData 'ShutdownAssistant'
$rid = 'win-x64'

Write-Host "Publishing $rid ..."
dotnet publish "$root/src/ShutdownAssistant.Service/ShutdownAssistant.Service.csproj" -c Release -r $rid --self-contained true -o "$installRoot\service"
dotnet publish "$root/src/ShutdownAssistant.Desktop/ShutdownAssistant.Desktop.csproj" -c Release -r $rid --self-contained true -o "$installRoot\desktop"

New-Item -ItemType Directory -Force -Path $dataRoot | Out-Null
[Environment]::SetEnvironmentVariable('SHUTDOWN_ASSISTANT_DATA', $dataRoot, 'Machine')

$svcName = 'ShutdownAssistant'
$existing = Get-Service -Name $svcName -ErrorAction SilentlyContinue
if ($existing) {
  Stop-Service $svcName -Force -ErrorAction SilentlyContinue
  sc.exe delete $svcName | Out-Null
  Start-Sleep -Seconds 2
}

$bin = Join-Path $installRoot 'service\ShutdownAssistant.Service.exe'
New-Service -Name $svcName -BinaryPathName "`"$bin`"" -DisplayName 'Windows Shutdown Assistant' -StartupType Automatic | Out-Null
Start-Service $svcName

$shortcutDir = Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs'
$ws = New-Object -ComObject WScript.Shell
$lnk = $ws.CreateShortcut((Join-Path $shortcutDir 'Windows 关机助手.lnk'))
$lnk.TargetPath = Join-Path $installRoot 'desktop\ShutdownAssistant.Desktop.exe'
$lnk.WorkingDirectory = Join-Path $installRoot 'desktop'
$lnk.Save()

Write-Host "Installed to $installRoot"
Write-Host "Data: $dataRoot"
Write-Host "Service $svcName started. Launch Desktop from Start Menu."
