# SXL for PowerShell

[![CI](https://github.com/sxl-lang/sxl-powershell/actions/workflows/ci.yml/badge.svg)](https://github.com/sxl-lang/sxl-powershell/actions/workflows/ci.yml)

A compiled PowerShell module backed by [Sxl.Core 0.1.0](https://www.nuget.org/packages/Sxl.Core/0.1.0), implementing [SXL core 0.2](https://github.com/sxl-lang/sxl/blob/main/spec/core.md). This adds PowerShell conversion and cmdlets, not a second SXL parser.

**Development preview**: not yet published to PowerShell Gallery. Requires PowerShell 7.4+ and the .NET 8 SDK to build. Windows PowerShell 5.1 is not supported.

## Build and import

~~~powershell
./scripts/Build-Module.ps1
Import-Module ./artifacts/SXL/SXL.psd1 -Force
Get-Command -Module SXL
~~~

The built module contains SXL.PowerShell.dll, Sxl.Core.dll and a manifest. A consumer of the staged module does not install NuGet packages separately.

## Cmdlets

| Command | Behavior |
| --- | --- |
| ConvertTo-Sxl | Serializes pipeline input as one document. Multiple records become an array; use -AsArray for a singleton array or -NoTables to disable tables. |
| ConvertFrom-Sxl | Deserializes into PowerShell objects. Top-level arrays enumerate by default; use -NoEnumerate to retain the array and -AsHashtable for case-sensitive keys. |
| Test-Sxl | Returns Boolean syntax validity. |
| Format-Sxl | Normalizes compact SXL; not a specification-level canonical encoding. |
| Import-Sxl | Reads a UTF-8 file. Supports -AsHashtable and -NoEnumerate. |
| Export-Sxl | Writes a UTF-8 file; refuses overwrite without -Force, supports -WhatIf and -Confirm. |

~~~powershell
[pscustomobject]@{ name='Alice'; active=$true } | ConvertTo-Sxl
'{name:Alice,active:true}' | ConvertFrom-Sxl
@([pscustomobject]@{id=1;name='Alice'},[pscustomobject]@{id=2;name='Bob'}) | ConvertTo-Sxl
'{name:Alice}' | Test-Sxl
'{"name":"Alice"}' | Format-Sxl
Get-Service | Select-Object Name,Status | Export-Sxl -Path ./services.sxl
Import-Sxl -Path ./services.sxl
~~~

## Data model and security

SXL core 0.2 has finite binary64 numbers. Integers outside ±9,007,199,254,740,991, nonfinite floats, and decimals losing significant digits on binary64 conversion are rejected. Convert unsupported values to strings to retain precision. Dates, times, GUIDs and enums become strings. Dictionaries with string keys and PSCustomObject note properties become objects; enumerables become arrays. Arbitrary CLR getters and script properties are not evaluated; for services or processes, use Select-Object.

PSCustomObject properties are case-insensitive. To preserve keys differing only in case, deserialize with -AsHashtable; the resulting Hashtable uses case-sensitive comparisons. Cycles, nesting beyond 128 and more than 100,000 object nodes are rejected. No input-byte budget is yet enforced. Parsing SXL does not execute it, validate authorization, or establish authority.

## Conformance and CI

CI builds and tests on Windows, Ubuntu and macOS. It uses the pinned immutable [core 0.2 conformance fixtures](https://github.com/sxl-lang/sxl/tree/b02fdf9427463d3bdab18a4e2949e82ad5b361a6/conformance) for syntax acceptance/rejection and runs PowerShell conversion, pipeline, file, and error tests. Run locally:

~~~powershell
./scripts/Build-Module.ps1
./tests/Smoke.Tests.ps1
~~~

Module version 0.1.0, Sxl.Core version 0.1.0 and SXL specification version 0.2 are independent. ## Release process (not enabled yet)

A version tag matching `module/SXL.psd1` (such as `v0.1.0`) triggers `.github/workflows/publish.yml`. It verifies the tag commit belongs to main and runs tests on Windows, Ubuntu and macOS before uploading the Linux-built module for publication. The publish job uses the protected GitHub environment `release` and an Actions secret named `PSGALLERY_API_KEY`. The PowerShell Gallery uses an API key; do not commit it. Configure the environment to allow only protected version tags and require manual approval where possible. Confirm that the `SXL` Gallery package name is available and controlled by the intended publisher before tagging. Do not reuse a published version.

No tag is created and no Gallery publication is attempted by this PR. Gallery publication requires owner approval. Licensed under [Apache-2.0](LICENSE).
