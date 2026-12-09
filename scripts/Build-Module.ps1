param([ValidateSet('Release','Debug')][string]$Configuration='Release')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
dotnet build (Join-Path $root 'src/SXL.PowerShell/SXL.PowerShell.csproj') --configuration $Configuration
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
$bin = Join-Path $root "src/SXL.PowerShell/bin/$Configuration/net8.0"
$out = Join-Path $root 'artifacts/SXL'
New-Item -ItemType Directory -Path $out -Force | Out-Null
foreach($name in @('SXL.PowerShell.dll','Sxl.Core.dll')) {
  $file = Join-Path $bin $name
  if (-not (Test-Path $file)) { throw "Missing $name" }
  Copy-Item -LiteralPath $file -Destination $out -Force
}
Copy-Item -LiteralPath (Join-Path $root 'module/SXL.psd1') -Destination $out -Force
Write-Host "Module staged: $out"
