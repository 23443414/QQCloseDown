$ErrorActionPreference = 'Stop'
$svcName = 'ShutdownAssistant'
$installRoot = Join-Path ${env:ProgramFiles} 'ShutdownAssistant'
$dataRoot = Join-Path $env:ProgramData 'ShutdownAssistant'

$existing = Get-Service -Name $svcName -ErrorAction SilentlyContinue
if ($existing) {
  Stop-Service $svcName -Force -ErrorAction SilentlyContinue
  sc.exe delete $svcName | Out-Null
}

$lnk = Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\Windows 关机助手.lnk'
if (Test-Path $lnk) { Remove-Item $lnk -Force }

if (Test-Path $installRoot) { Remove-Item $installRoot -Recurse -Force }
[Environment]::SetEnvironmentVariable('SHUTDOWN_ASSISTANT_DATA', $null, 'Machine')

Write-Host "Uninstalled service and Program Files payload."
Write-Host "Data left at $dataRoot (delete manually if desired)."
