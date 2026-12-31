$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$env:Path = [System.Environment]::GetEnvironmentVariable('Path','Machine') + ';' + [System.Environment]::GetEnvironmentVariable('Path','User')

$rids = @('win-x64', 'win-arm64')
foreach ($rid in $rids) {
  dotnet publish "$root/src/ShutdownAssistant.Service/ShutdownAssistant.Service.csproj" -c Release -r $rid --self-contained true -o "$root/artifacts/service/$rid"
  dotnet publish "$root/src/ShutdownAssistant.Desktop/ShutdownAssistant.Desktop.csproj" -c Release -r $rid --self-contained true -o "$root/artifacts/desktop/$rid"
}

Write-Host "Published to artifacts/. WiX packaging can consume these folders."
