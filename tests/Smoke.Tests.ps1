param([string]$CorpusPath)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = Split-Path -Parent $PSScriptRoot
$manifestPath = Join-Path $root 'artifacts/SXL/SXL.psd1'
Test-ModuleManifest -Path $manifestPath -ErrorAction Stop | Out-Null
Import-Module $manifestPath -Force -ErrorAction Stop

function Assert([bool]$Condition,[string]$Message) { if (-not $Condition) { throw "Assertion failed: $Message" } }
Assert (@(Get-Command -Module SXL).Count -eq 6) 'six exported cmdlets'
$value = [pscustomobject]@{ name='Alice'; active=$true }
$encoded = $value | ConvertTo-Sxl -ErrorAction Stop
Write-Host "Serialized object: $encoded"
Assert ($encoded -match 'name:Alice') 'serialized object'
$decoded = $encoded | ConvertFrom-Sxl -ErrorAction Stop
Assert ($decoded.name -eq 'Alice' -and $decoded.active) 'deserialized object'

$records = @([pscustomobject]@{id=1;name='Alice'},[pscustomobject]@{id=2;name='Bob'})
$table = $records | ConvertTo-Sxl -ErrorAction Stop
Assert ($table.StartsWith('@table(')) 'pipeline becomes table'
$roundTrip = @($table | ConvertFrom-Sxl -ErrorAction Stop)
Assert ($roundTrip.Count -eq 2 -and $roundTrip[1].name -eq 'Bob') 'table roundtrip'
$single = [pscustomobject]@{id=1;name='Alice'}
Assert (($single | ConvertTo-Sxl -AsArray) -match '^@table\(') 'singleton array'
Assert (-not ($records | ConvertTo-Sxl -NoTables).Contains('@table')) 'table suppression'

Assert (('null' | Test-Sxl) -eq $true) 'valid null'
Assert (('NaN' | Test-Sxl) -eq $false) 'invalid NaN'
Assert ((Test-Sxl -InputObject (('[' * 129) + 'null' + (']' * 129))) -eq $false) 'depth limit returns false'
Assert ((Test-Sxl -InputObject ('@int(' + ('9' * 4097) + ')')) -eq $false) 'exact digit limit returns false'
Assert (('{id:1,id:2}' | Test-Sxl) -eq $false) 'duplicate key'
Assert (('{"name":"Alice"}' | Format-Sxl) -eq '{name:Alice}') 'format'
Assert (@('[1,2]' | ConvertFrom-Sxl).Count -eq 2) 'default array enumeration'
Assert (@('[1,2]' | ConvertFrom-Sxl -NoEnumerate).Count -eq 1) 'NoEnumerate'
Assert (@('[]' | ConvertFrom-Sxl -NoEnumerate).Count -eq 1) 'empty array'

$caseSensitive = [hashtable]::new([StringComparer]::Ordinal)
$caseSensitive.Add('a',1)
$caseSensitive.Add('A',2)
$caseText = ConvertTo-Sxl -InputObject $caseSensitive -ErrorAction Stop
$caseOutput = ConvertFrom-Sxl -InputObject $caseText -AsHashtable -ErrorAction Stop
Assert ($caseOutput['a'] -eq 1 -and $caseOutput['A'] -eq 2) 'case-sensitive keys'
$collisionFailed = $false
try { $null = ConvertFrom-Sxl -InputObject $caseText -ErrorAction Stop } catch { $collisionFailed = $true }
Assert $collisionFailed 'default case collision rejects'

$cycle = @{}
$cycle['self'] = $cycle
$cycleFailed = $false
try { $null = ConvertTo-Sxl -InputObject $cycle -ErrorAction Stop } catch { $cycleFailed = $true }
Assert $cycleFailed 'cycle rejection'
$integerFailed = $false
try { $null = ConvertTo-Sxl -InputObject ([long]::MaxValue) -ErrorAction Stop } catch { $integerFailed = $true }
Assert $integerFailed 'unsafe integer rejection'
$nanFailed = $false
try { $null = ConvertTo-Sxl -InputObject ([double]::NaN) -ErrorAction Stop } catch { $nanFailed = $true }
Assert $nanFailed 'nonfinite rejection'

$path = Join-Path ([IO.Path]::GetTempPath()) "sxl-smoke-$PID.sxl"
try {
    Export-Sxl -Path $path -InputObject $value -ErrorAction Stop -Confirm:$false
    Assert ((Import-Sxl -Path $path -ErrorAction Stop).name -eq 'Alice') 'file roundtrip'
    $overwriteFailed = $false
    try { Export-Sxl -Path $path -InputObject $value -ErrorAction Stop -Confirm:$false } catch { $overwriteFailed = $true }
    Assert $overwriteFailed 'overwrite protection'
    Export-Sxl -Path $path -InputObject $value -Force -ErrorAction Stop -Confirm:$false
} finally { Remove-Item -LiteralPath $path -ErrorAction SilentlyContinue }

if ($CorpusPath) {
    $cases = Get-Content -LiteralPath $CorpusPath -Raw | ConvertFrom-Json
    foreach($fixture in $cases.valid) { Assert ((Test-Sxl -InputObject $fixture.sxl) -eq $true) "valid $($fixture.id)" }
    foreach($fixture in $cases.invalid) { Assert ((Test-Sxl -InputObject $fixture.sxl) -eq $false) "invalid $($fixture.id)" }
    Write-Host "Conformance cases: $(@($cases.valid).Count) valid, $(@($cases.invalid).Count) invalid."
}
# Native scalar wrappers preserve identity without changing historical CLR input mappings.
foreach ($source in @('@int(9007199254740993)', '@decimal(123.45)', '@date("2026-12-10")', '@timestamp("2026-12-10T12:00:00.123456789Z")')) {
    $native = ConvertFrom-Sxl -InputObject $source -ErrorAction Stop
    Assert ($native -is [Sxl.SxlNativeScalar]) "native wrapper $source"
    Assert ((ConvertTo-Sxl -InputObject $native -ErrorAction Stop) -ceq $source) "native roundtrip $source"
}
$oversized = Join-Path ([IO.Path]::GetTempPath()) "sxl-limit-$PID.sxl"
try {
    $stream = [IO.File]::Create($oversized)
    try { $stream.SetLength(16777217) } finally { $stream.Dispose() }
    $rejected = $false
    try { $null = Import-Sxl -Path $oversized -ErrorAction Stop } catch { $rejected = $_.Exception.Message -match 'MaxInputBytes' }
    Assert $rejected 'oversized file rejected'
} finally { Remove-Item -LiteralPath $oversized -ErrorAction SilentlyContinue }
$rejected = $false
try { $null = 1..100000 | ConvertTo-Sxl -ErrorAction Stop } catch { $rejected = $_.Exception.Message -match 'MaxPipelineRecords' }
Assert $rejected 'pipeline record limit'
# Documented native object and CLR mapping examples.
$profile = 'sxl-core-0.3-canonical-1'
$source = '{id:@int(9007199254740993),cost:@decimal(12.50),date:@date("2024-02-29")}'
$nativeObject = ConvertFrom-Sxl $source -AsHashtable
$expected = '{cost:@decimal(12.5),date:@date("2024-02-29"),id:@int(9007199254740993)}'
Assert ((ConvertTo-Sxl -InputObject $nativeObject -CanonicalProfile $profile) -ceq $expected) 'documented native canonical object'
Assert ((ConvertTo-Sxl -InputObject ([decimal]12.5)) -ceq '12.5') 'ordinary CLR decimal'
$exact = ConvertFrom-Sxl '@decimal(12.50)'
Assert ($exact.Kind -ceq 'decimal' -and $exact.Payload -ceq '12.5') 'documented native wrapper'
Assert ((ConvertTo-Sxl -InputObject $exact) -ceq '@decimal(12.5)') 'documented native decimal'
$nativePath = Join-Path ([IO.Path]::GetTempPath()) ("sxl-doc-" + [guid]::NewGuid() + ".sxl")
try {
    Export-Sxl -InputObject $nativeObject -Path $nativePath -CanonicalProfile $profile -Confirm:$false
    Assert ([Convert]::ToHexString([IO.File]::ReadAllBytes($nativePath)) -ceq [Convert]::ToHexString([Text.Encoding]::UTF8.GetBytes($expected))) 'documented canonical export bytes'
} finally { Remove-Item -LiteralPath $nativePath -ErrorAction SilentlyContinue }
Write-Host 'PowerShell module smoke tests passed.'
