param([Parameter(Mandatory=$true)][string]$Requests)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path (Split-Path -Parent $PSScriptRoot) 'artifacts/SXL/SXL.psd1') -Force
$profile = 'sxl-core-0.3-canonical-1'
foreach ($line in [IO.File]::ReadLines($Requests)) {
    $q = ConvertFrom-Json -InputObject $line
    $accepted = Test-Sxl -InputObject $q.sxl
    if (!$accepted) {
        $result = @{id=$q.id;status='invalid'}
    } else {
        $node = [Sxl.SxlCodec]::Parse($q.sxl, $null)
        $direct = [Sxl.SxlCodec]::Canonicalize($node, $profile, $null, 16777216)
        $value = ConvertFrom-Sxl -InputObject $q.sxl -AsHashtable -NoEnumerate
        $result = @{
            id=$q.id;status='ok';dotnet=$direct
            canonical=(ConvertTo-Sxl -InputObject $value -CanonicalProfile $profile)
            formatted=(Format-Sxl -InputObject $q.sxl -CanonicalProfile $profile)
            wires=@((ConvertTo-Sxl -InputObject $value), (ConvertTo-Sxl -InputObject $value -NoTables))
        }
    }
    [Console]::WriteLine((ConvertTo-Json -InputObject $result -Compress -Depth 10))
}
