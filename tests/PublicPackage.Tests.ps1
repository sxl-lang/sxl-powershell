$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$version = '0.2.0'
Install-PSResource -Name SXL -Version $version -Repository PSGallery -Scope CurrentUser -TrustRepository
Import-Module SXL -RequiredVersion $version -ErrorAction Stop
if ((Get-Module SXL).Version.ToString() -ne $version) { throw 'Wrong module version' }
if (@(Get-Command -Module SXL).Count -ne 6) { throw 'Missing cmdlets' }
$records = @([pscustomobject]@{id=1;name='Alice'},[pscustomobject]@{id=2;name='Bob'})
$text = ConvertTo-Sxl -InputObject $records
if (-not $text.StartsWith('@table(')) { throw 'Expected table' }
$result = ConvertFrom-Sxl -InputObject $text -NoEnumerate
if ($result.Count -ne 2 -or $result[1].name -ne 'Bob') { throw 'Roundtrip failed' }
if (-not (Test-Sxl $text) -or (Test-Sxl '{id:1,id:2}')) { throw 'Validation failed' }
$path = Join-Path ([IO.Path]::GetTempPath()) "sxl-public-$PID.sxl"
try {
    Export-Sxl -Path $path -InputObject $records -Confirm:$false
    $restored = Import-Sxl -Path $path -NoEnumerate
    if ($restored.Count -ne 2) { throw 'File roundtrip failed' }
} finally { Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }
if ((Format-Sxl '{ name : "Alice" }') -ne '{name:Alice}') { throw 'Format failed' }
if ((Format-Sxl "@table(z,a)[`n1|2`n]" -Canonical) -cne '[{a:2,z:1}]') { throw 'Canonical table failed' }
if ((Format-Sxl '-0' -Canonical) -cne '-0') { throw 'Signed zero failed' }
if ((ConvertTo-Sxl -InputObject ([ordered]@{z=1;a=2}) -Canonical) -cne '{a:2,z:1}') { throw 'Canonical conversion failed' }
try {
    Export-Sxl -Path $path -InputObject ([ordered]@{z=1;a=2}) -Canonical -Confirm:$false
    if ([Convert]::ToHexString([IO.File]::ReadAllBytes($path)) -cne '7B613A322C7A3A317D') { throw 'Canonical export bytes failed' }
} finally { Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }
Write-Host "Public SXL $version installation passed."
