$ErrorActionPreference = 'Stop'
Import-Module (Join-Path (Split-Path -Parent $PSScriptRoot) 'artifacts/SXL/SXL.psd1') -Force
function Reject([scriptblock]$action,[string]$message) {
    $rejected = $false
    try { $null = & $action } catch { $rejected = $true }
    if (!$rejected) { throw "Expected rejection: $message" }
}
Reject { ConvertTo-Sxl -InputObject ('x' * 1048577) } 'string length'
Reject { 1..17 | ForEach-Object { 'x' * 1048576 } | ConvertTo-Sxl } 'cumulative text budget'
$wide = [ordered]@{}
for ($i=0; $i -lt 10001; $i++) { $wide["k$i"] = $null }
Reject { ConvertTo-Sxl -InputObject $wide } 'object member limit'
$cycle = [System.Collections.ArrayList]::new()
$null = $cycle.Add($cycle)
Reject { ConvertTo-Sxl -InputObject $cycle } 'cycle'
$path = Join-Path ([IO.Path]::GetTempPath()) "sxl-hardening-$PID.sxl"
try {
    [IO.File]::WriteAllBytes($path,[byte[]]@(0xff,0xfe,0x31,0))
    Reject { Import-Sxl -Path $path } 'UTF-16 input'
    [IO.File]::WriteAllBytes($path,[byte[]]@(0x22,0xc0,0xaf,0x22))
    Reject { Import-Sxl -Path $path } 'invalid UTF-8'
    [IO.File]::WriteAllText($path,'original')
    Reject { Export-Sxl -Path $path -InputObject 1 -Confirm:$false } 'no clobber'
    if ([IO.File]::ReadAllText($path) -cne 'original') { throw 'existing file changed' }
    Reject { 1..17 | ForEach-Object { 'x' * 1048576 } | Export-Sxl -Path $path -Force -Confirm:$false } 'export budget'
    if ([IO.File]::ReadAllText($path) -cne 'original') { throw 'failed conversion changed file' }
} finally { Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }
Write-Host 'Adapter hardening tests passed.'
