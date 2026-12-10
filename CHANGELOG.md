# Changelog

## 0.3.0 (2026-12-10)

- Bundle Sxl.Core 0.3.0 and migrate to immutable SxlValue.
- Preserve native date, timestamp, integer and decimal values as SxlNativeScalar wrappers; support typed arrays and tables.
- Add explicit -CanonicalProfile selection; -Canonical retains the historical profile and rejects native values.
- Bound cumulative conversion payload, nodes, collections and file input; convert pipeline records incrementally.
- Require strict UTF-8 file input (optional UTF-8 BOM); UTF-16 imports are no longer accepted.
- Conversion failures terminate serialization pipelines; no-force export uses exclusive creation. Forced writes remain non-atomic.
- Preserve historical CLR input mappings and array enumeration behavior.
- Add shared Core 0.3 fixtures, hardening regressions and deterministic TypeScript/.NET/PowerShell differential tests.

Publication and public installation verified on Windows, Linux and macOS.

## 0.2.0

- Bundle published Sxl.Core 0.2.0.
- Add `-Canonical` to Format-Sxl, ConvertTo-Sxl and Export-Sxl for Canonical Encoding Profile 1.
- Preserve existing ordinary serialization and file overwrite protections.
- Verify canonical cmdlets and UTF-8 export on Windows, Linux and macOS in CI and release verification.

## 0.1.0

Initial PowerShell adapter for SXL Core 0.2.
