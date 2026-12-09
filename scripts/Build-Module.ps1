param([ValidateSet('Release','Debug')][string]$Configuration='Release')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src/SXL.PowerShell/SXL.PowerShell.csproj'
$bin = Join-Path $root 'artifacts/publish'
dotnet publish $project --configuration $Configuration --output $bin
if ($LASTEXITCODE -ne 0) { throw 'Publish build failed.' }
$out = Join-Path $root 'artifacts/SXL'
New-Item -ItemType Directory -Path $out -Force | Out-Null
foreach($name in @('SXL.PowerShell.dll','Sxl.Core.dll')) {
  $file = Join-Path $bin $name
  if (-not (Test-Path $file)) { throw "Missing $name" }
  Copy-Item -LiteralPath $file -Destination $out -Force
}
Copy-Item -LiteralPath (Join-Path $root 'module/SXL.psd1') -Destination $out -Force
foreach($document in @('README.md','LICENSE')) {
  Copy-Item -LiteralPath (Join-Path $root $document) -Destination $out -Force
}
Write-Host "Module staged: $out"
