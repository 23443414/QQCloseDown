$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $env:TEMP ("sa-smoke-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $data | Out-Null
$env:SHUTDOWN_ASSISTANT_DATA = $data
$env:Path = [System.Environment]::GetEnvironmentVariable('Path','Machine') + ';' + [System.Environment]::GetEnvironmentVariable('Path','User')

Write-Host "Building..."
dotnet build "$root/ShutdownAssistant.slnx" -c Debug | Out-Host

$serviceProject = "$root/src/ShutdownAssistant.Service/ShutdownAssistant.Service.csproj"
$service = Start-Process -FilePath "dotnet" -ArgumentList @('run','--no-build','--project', $serviceProject) -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 3

try {
  Write-Host "Running unit tests..."
  dotnet test "$root/ShutdownAssistant.slnx" --no-build
  if ($LASTEXITCODE -ne 0) { throw "tests failed" }
  Write-Host "Smoke OK. Data dir: $data"
}
finally {
  if ($service -and -not $service.HasExited) {
    Stop-Process -Id $service.Id -Force
  }
}
