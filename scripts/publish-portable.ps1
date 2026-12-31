$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$env:Path = [System.Environment]::GetEnvironmentVariable('Path', 'Machine') + ';' +
            [System.Environment]::GetEnvironmentVariable('Path', 'User')

$rid = if ($args.Count -ge 1) { $args[0] } else { 'win-x64' }
$base = Join-Path $root "artifacts/portable/$rid"

Write-Host "Publishing self-contained apps to $base ..."
dotnet publish "$root/src/ShutdownAssistant.Service/ShutdownAssistant.Service.csproj" `
  -c Release -r $rid --self-contained true `
  -p:PublishSingleFile=false `
  -o "$base/service"

dotnet publish "$root/src/ShutdownAssistant.Desktop/ShutdownAssistant.Desktop.csproj" `
  -c Release -r $rid --self-contained true `
  -p:PublishSingleFile=false `
  -o "$base/desktop"

Write-Host "Done. Double-click 启动关机助手.bat to run."
