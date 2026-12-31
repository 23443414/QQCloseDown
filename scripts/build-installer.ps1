$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$env:Path = [System.Environment]::GetEnvironmentVariable('Path','Machine') + ';' + [System.Environment]::GetEnvironmentVariable('Path','User')

$rid = if ($args.Count -gt 0) { $args[0] } else { 'win-x64' }
$out = Join-Path $root "artifacts\installer\$rid"
$servicePayload = Join-Path $root "artifacts\service\$rid"
$desktopPayload = Join-Path $root "artifacts\desktop\$rid"
New-Item -ItemType Directory -Force -Path $out | Out-Null

Write-Host "Publishing $rid ..."
& "$root\scripts\publish.ps1"

$wix = Get-Command wix -ErrorAction SilentlyContinue
if (-not $wix) {
  Write-Host "WiX CLI missing. Installing WiX 5.0.2..."
  dotnet tool install --global wix --version 5.0.2
}

Write-Host "Building MSI with WiX..."
Push-Location (Join-Path $root 'installer')
try {
  wix extension add WixToolset.Util.wixext -s 2>$null
  wix build .\Package.wxs `
    -ext WixToolset.Util.wixext `
    -bindpath ServicePayload="$servicePayload" `
    -bindpath DesktopPayload="$desktopPayload" `
    -o "$out\ShutdownAssistant-$rid.msi"
}
finally {
  Pop-Location
}

Write-Host "MSI: $out\ShutdownAssistant-$rid.msi"
Write-Host "For developer install without MSI: scripts\install-local.ps1 (Admin)"
