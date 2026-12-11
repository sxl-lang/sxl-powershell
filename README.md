# SXL for PowerShell

[![CI](https://github.com/sxl-lang/sxl-powershell/actions/workflows/ci.yml/badge.svg)](https://github.com/sxl-lang/sxl-powershell/actions/workflows/ci.yml)

[![Gallery version](https://img.shields.io/powershellgallery/v/SXL)](https://www.powershellgallery.com/packages/SXL) [![Gallery downloads](https://img.shields.io/powershellgallery/dt/SXL)](https://www.powershellgallery.com/packages/SXL)

The published module is a compiled PowerShell module backed by [Sxl.Core 0.3.0](https://www.nuget.org/packages/Sxl.Core/0.3.0), implementing [SXL core 0.3](https://github.com/sxl-lang/sxl/blob/9d9ffb9158f37a75793d0b58e81ef356cbae946d/spec/core-0.3.md). This adds PowerShell conversion and cmdlets, not a second SXL parser.

**Published:** [SXL 0.3.0](https://www.powershellgallery.com/packages/SXL/0.3.0). Requires PowerShell 7.4+ and the .NET 8 SDK to build. Windows PowerShell 5.1 is not supported.

For other implementations, the language roadmap and research, see the [central SXL repository](https://github.com/sxl-lang/sxl). This repository maintains the PowerShell adapter and Gallery package; its bundled .NET dependency does not require a separate installation.

## Core 0.3 support

The published 0.3.0 module bundles Sxl.Core 0.3.0. Native values deserialize to immutable `SxlNativeScalar` wrappers and serialize without loss; existing CLR input mappings remain unchanged. `-Canonical` retains the historical profile. `-CanonicalProfile sxl-core-0.3-canonical-1` explicitly selects native canonical encoding on Format-Sxl, ConvertTo-Sxl and Export-Sxl. File imports are limited to 16 MiB including any UTF-8 BOM; text parsing uses the SDK input limit. Serialization buffers at most 99,999 pipeline records and retains the existing conversion node limit. These behaviors are available in the published 0.3.0 module.

## Install

~~~powershell
Install-PSResource -Name SXL -Version 0.3.0 -Repository PSGallery
Import-Module SXL
~~~

See [practical examples](docs/examples.md). No SDK is required for installation.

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
| ConvertTo-Sxl | Serializes pipeline input as one document. Multiple records become an array; use -AsArray for a singleton array or -NoTables to disable tables; -Canonical selects Profile 1. |
| ConvertFrom-Sxl | Deserializes into PowerShell objects. Top-level arrays enumerate by default; use -NoEnumerate to retain the array and -AsHashtable for case-sensitive keys. |
| Test-Sxl | Returns Boolean syntax validity within configured SDK resource limits; not schema validation or authorization. |
| Format-Sxl | Normalizes compact SXL by default; -Canonical selects Profile 1. |
| Import-Sxl | Reads a UTF-8 file. Supports -AsHashtable and -NoEnumerate. |
| Export-Sxl | Writes a UTF-8 file; refuses overwrite without -Force, supports -WhatIf and -Confirm; -Canonical writes canonical bytes. |

~~~powershell
[pscustomobject]@{ name='Alice'; active=$true } | ConvertTo-Sxl
'{name:Alice,active:true}' | ConvertFrom-Sxl
@([pscustomobject]@{id=1;name='Alice'},[pscustomobject]@{id=2;name='Bob'}) | ConvertTo-Sxl
'{name:Alice}' | Test-Sxl
'{"name":"Alice"}' | Format-Sxl
# Windows service inventory example
Get-Service | Select-Object Name,Status | Export-Sxl -Path ./services.sxl
Import-Sxl -Path ./services.sxl
~~~

## Data model and security

Ordinary SXL numbers use finite binary64; Core 0.3 additionally supports exact native integers and decimals. Ordinary CLR integral inputs (including BigInteger) outside ±9,007,199,254,740,991, nonfinite floats, and CLR decimals that fail the binary64 round-trip precision check are rejected. DateTime, DateTimeOffset, TimeSpan, GUIDs and enums become strings. These inputs are not automatically promoted to native values. To preserve exact native identity, parse explicit SXL tags into SxlNativeScalar wrappers; converting to strings preserves text only. See [native examples](docs/examples.md#native-values-030). Dictionaries with string keys and PSCustomObject note properties become objects; enumerables become arrays. Arbitrary CLR getters and script properties are not evaluated; for services or processes, use Select-Object.

PSCustomObject properties are case-insensitive. To preserve keys differing only in case, deserialize with -AsHashtable; the resulting Hashtable uses case-sensitive comparisons. Cycles, nesting beyond 128 and more than 100,000 object nodes are rejected. Core 0.3 enforces a 16 MiB input-byte budget. Parsing SXL does not execute it, validate authorization, or establish authority.

## Conformance and CI

Core 0.3 CI additionally runs `tests/NativeConformance.Tests.ps1` against the [pinned Core 0.3 fixtures](https://github.com/sxl-lang/sxl/blob/9d9ffb9158f37a75793d0b58e81ef356cbae946d/conformance/core-0.3.json) (25 valid, 36 invalid). It checks syntax, canonical text, adapter roundtrips, ordinary encoding, file bytes and import roundtrips. Both CI and release verification retain the historical suite and all three OS runners.

CI builds and tests on Windows, Ubuntu and macOS. It uses the pinned immutable [core 0.2 conformance fixtures](https://github.com/sxl-lang/sxl/tree/b02fdf9427463d3bdab18a4e2949e82ad5b361a6/conformance) for syntax acceptance/rejection and runs PowerShell conversion, pipeline, file, and error tests. Run locally:

~~~powershell
./scripts/Build-Module.ps1
./tests/Smoke.Tests.ps1
~~~

Module version 0.3.0, bundled Sxl.Core version 0.3.0 and specification version 0.3 are independently versioned.

## Release process

After explicit owner authorization, a version tag matching `module/SXL.psd1` (such as `vNEXT` (replace with the approved unpublished version)) triggers `.github/workflows/publish.yml`. It verifies the tag commit belongs to main and runs tests on Windows, Ubuntu and macOS before uploading the Linux-built module for publication. The publish job uses the protected GitHub environment `release` and an Actions secret named `PSGALLERY_API_KEY`. The PowerShell Gallery uses an API key; do not commit it. Configure the environment to allow only protected version tags and require manual approval where possible. Confirm that the `SXL` Gallery package name is available and controlled by the intended publisher before tagging. Do not reuse a published version.

Version 0.3.0 was published by the [release workflow](https://github.com/sxl-lang/sxl-powershell/actions/runs/48668883857) and verified by [public installation smoke tests](https://github.com/sxl-lang/sxl-powershell/actions/runs/48669412206) on Windows, Linux and macOS. [Main CI](https://github.com/sxl-lang/sxl-powershell/actions/runs/48668298238) also passed. Version 0.2.0 was published by the [release workflow](https://github.com/sxl-lang/sxl-powershell/actions/runs/48542487871). Version 0.1.0 was published by the [release workflow](https://github.com/sxl-lang/sxl-powershell/actions/runs/48372155585). Future releases require owner approval. The public installation smoke workflow tests the released package independently of source builds. For a new version, run it after owner-authorized publication; it installs the exact version and verifies bundled Core, native identity and canonical bytes. Licensed under [Apache-2.0](LICENSE).

## Canonical encoding

`Format-Sxl`, `ConvertTo-Sxl` and `Export-Sxl` accept `-Canonical` to select [Canonical Encoding Profile 1](https://github.com/sxl-lang/sxl/blob/f0fe1a8d3b02c7f3c71e6a8e2a00e351c31cea99/spec/canonical-1.md) (`sxl-core-0.2-canonical-1`).

~~~powershell
Format-Sxl '{z:1,a:2}' -Canonical
ConvertTo-Sxl -InputObject ([ordered]@{z=1;a=2}) -Canonical
Export-Sxl -InputObject ([ordered]@{z=1;a=2}) -Path ./canonical.sxl -Canonical
~~~

For native values, explicitly select `-CanonicalProfile sxl-core-0.3-canonical-1` (available in 0.3.0). Historical `-Canonical` rejects native values. See [Core 0.3 canonical profile](https://github.com/sxl-lang/sxl/blob/9d9ffb9158f37a75793d0b58e81ef356cbae946d/spec/canonical-0.3-1.md).

Canonical output sorts keys, expands tables and preserves array order. `-Canonical` takes precedence over `-NoTables`; `-AsArray` retains its existing meaning. Export writes UTF-8 without BOM or trailing newline. Ordinary serialization is unchanged. Use Format-Sxl directly on source text to avoid PowerShell host conversion restrictions. The module is an adapter over .NET, not an independent parser. Core 0.3 conversion and input budgets apply. Finite interoperability tests do not prove universal conformance.

### Adapter resource boundaries (Core 0.3)

Serialization converts pipeline records on arrival, retaining immutable values rather than original object graphs. A shared budget caps conversion at 100,000 nodes and 16 MiB of UTF-8 string/key/native scalar payload; individual strings are capped at 1,048,576 UTF-16 code units and objects at 10,000 members. The SDK separately enforces encoded output and structural limits. Conversion failures terminate the pipeline before export opens a file. This differs from earlier nonterminating conversion errors. UTF-16 imports previously accepted through automatic BOM detection are no longer supported. Import accepts strict UTF-8 with an optional UTF-8 BOM. Export without `-Force` uses exclusive creation; forced writes are not atomic. These limits are not a process memory or execution-time sandbox: custom CLR enumerators can execute code, and callers must isolate untrusted execution.
