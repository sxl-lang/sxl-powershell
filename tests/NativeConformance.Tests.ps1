param([Parameter(Mandatory=$true)][string]$CorpusPath)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = Split-Path -Parent $PSScriptRoot
Import-Module (Join-Path $root 'artifacts/SXL/SXL.psd1') -Force
function Assert([bool]$condition,[string]$message) { if (!$condition) { throw $message } }
$cases = Get-Content -LiteralPath $CorpusPath -Raw -Encoding utf8 | ConvertFrom-Json
Assert ($cases.format -ceq 'sxl-core-0.3-fixtures-1') 'unexpected fixture format'
$profile = 'sxl-core-0.3-canonical-1'
Assert ($cases.canonicalProfile -ceq $profile) 'unexpected fixture profile'
Assert (@($cases.valid).Count -eq 25 -and @($cases.invalid).Count -eq 36) 'unexpected pinned fixture counts'
$path = Join-Path ([IO.Path]::GetTempPath()) "sxl-native-fixtures-$PID.sxl"
try {
    foreach ($fixture in $cases.valid) {
        $name = $fixture.name
        Assert (Test-Sxl -InputObject $fixture.sxl) "valid: $name"
        Assert ((Format-Sxl -InputObject $fixture.sxl -CanonicalProfile $profile) -ceq $fixture.canonical) "format: $name"
        $value = ConvertFrom-Sxl -InputObject $fixture.sxl -AsHashtable -NoEnumerate
        Assert ((ConvertTo-Sxl -InputObject $value -CanonicalProfile $profile) -ceq $fixture.canonical) "adapter roundtrip: $name"
        $ordinary = ConvertTo-Sxl -InputObject $value
        Assert ((Format-Sxl -InputObject $ordinary -CanonicalProfile $profile) -ceq $fixture.canonical) "ordinary roundtrip: $name"
        Export-Sxl -Path $path -InputObject $value -CanonicalProfile $profile -Force -Confirm:$false
        Assert ([Convert]::ToHexString([IO.File]::ReadAllBytes($path)) -ceq [Convert]::ToHexString([Text.Encoding]::UTF8.GetBytes($fixture.canonical))) "file bytes: $name"
        $imported = Import-Sxl -Path $path -AsHashtable -NoEnumerate
        Assert ((ConvertTo-Sxl -InputObject $imported -CanonicalProfile $profile) -ceq $fixture.canonical) "file roundtrip: $name"
    }
    foreach ($fixture in $cases.invalid) {
        Assert (!(Test-Sxl -InputObject $fixture.sxl)) "invalid: $($fixture.name)"
        $rejected = $false
        try { $null = ConvertFrom-Sxl -InputObject $fixture.sxl -ErrorAction Stop } catch { $rejected = $true }
        Assert $rejected "invalid conversion: $($fixture.name)"
    }
} finally { Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }
Write-Host "Core 0.3 fixtures passed: $(@($cases.valid).Count) valid, $(@($cases.invalid).Count) invalid."
