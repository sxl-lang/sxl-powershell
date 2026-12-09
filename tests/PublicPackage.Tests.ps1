$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$version = '0.1.0'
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
Write-Host "Public SXL $version installation passed."
