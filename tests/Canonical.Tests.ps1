$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Import-Module (Join-Path $root 'artifacts/SXL/SXL.psd1') -Force
$core = [Sxl.SxlCodec].Assembly.GetName().Version
if ($core.ToString() -ne '0.3.0.0') { throw "Expected bundled Sxl.Core 0.3.0, got $core" }
if ((Get-Module SXL).Version.ToString() -ne '0.2.0') { throw 'Unexpected module version' }
function Assert([bool]$condition,[string]$message) { if (!$condition) { throw $message } }
Assert ((Format-Sxl '{z:1,a:2}' -Canonical) -ceq '{a:2,z:1}') 'canonical format'
Assert ((Format-Sxl "@table(z,a)[1|2`n3|4]" -Canonical) -ceq '[{a:2,z:1},{a:4,z:3}]') 'table expansion'
$value = [ordered]@{z=1;a=2}
Assert ((ConvertTo-Sxl -InputObject $value -Canonical) -ceq '{a:2,z:1}') 'canonical conversion'
Assert ((ConvertTo-Sxl -InputObject $value) -ceq '{z:1,a:2}') 'ordinary conversion unchanged'
$path = Join-Path ([IO.Path]::GetTempPath()) "sxl-canonical-$PID.sxl"
try {
    Export-Sxl -Path $path -InputObject $value -Canonical -Confirm:$false
    $actual = [Convert]::ToHexString([IO.File]::ReadAllBytes($path))
    $expected = [Convert]::ToHexString([Text.Encoding]::UTF8.GetBytes('{a:2,z:1}'))
    Assert ($actual -ceq $expected) 'canonical export bytes without BOM or newline'
} finally { Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }
$profile = 'sxl-core-0.3-canonical-1'
$nativeText = '{z:@int(9007199254740993),a:@decimal(1.25)}'
$expectedNative = '{a:@decimal(1.25),z:@int(9007199254740993)}'
Assert ((Format-Sxl $nativeText -CanonicalProfile $profile) -ceq $expectedNative) 'native canonical format'
$nativeValue = ConvertFrom-Sxl $nativeText -AsHashtable
Assert ((ConvertTo-Sxl -InputObject $nativeValue -CanonicalProfile $profile) -ceq $expectedNative) 'native canonical conversion'
$rejected = $false
try { $null = Format-Sxl $nativeText -Canonical -ErrorAction Stop } catch { $rejected = $true }
Assert $rejected 'historical canonical rejects native'
try {
    Export-Sxl -Path $path -InputObject $nativeValue -CanonicalProfile $profile -Confirm:$false
    Assert ([Convert]::ToHexString([IO.File]::ReadAllBytes($path)) -ceq [Convert]::ToHexString([Text.Encoding]::UTF8.GetBytes($expectedNative))) 'native canonical export bytes'
} finally { Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }
Write-Host 'Canonical cmdlet tests passed.'
