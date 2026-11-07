# Phase 1 dependency pins

Source checked 2026-11-07: official .NET 10 release metadata and NuGet flat-container version lists/nuspec files. Exact direct versions are centralized in Directory.Packages.props; restore generates checked-in per-project packages.lock.json files. Runtime target remains .NET 10 / Windows x64.

| Dependency | Version | Declared license | Intended use |
| --- | --- | --- | --- |
| .NET SDK | 10.0.403 | Microsoft distribution notices | Project-local toolchain; official archive SHA512 verified |
| Microsoft.Extensions.Hosting.WindowsServices | 10.0.14 | MIT | Windows Service hosting foundation |
| Microsoft.Diagnostics.Tracing.TraceEvent | 4.0.0 | MIT | Future real ETW probes; no capture currently enabled |
| Microsoft.Data.Sqlite | 10.0.14 | MIT | Native dependency/SQLite feasibility, then service-owned WAL |
| CommunityToolkit.Mvvm | 8.4.2 | MIT | Future WPF ViewModels |
| Serilog | 4.4.0 | Apache-2.0 | Future local structured logging |
| xunit.v3 | 4.0.2 | Apache-2.0 | Tests; defaults to Microsoft Testing Platform v2 |
| xunit.runner.visualstudio | 4.0.1 | Apache-2.0 | Compatibility adapter; .NET 10 CLI uses native MTP |
| Microsoft.NET.Test.Sdk | 18.11.0 | MIT | Test discovery tooling compatibility |

These are verified package metadata/license declarations, not a completed dependency security audit. Restore audit is enabled for direct/transitive packages; the actual vulnerability scan result is recorded in phase evidence after execution. Native/transitive redistribution notices and servicing policy require review before public release. No PDF/UI automation dependency has been selected prematurely.

The initial provisional VSTest mode failed before discovery with the current MTP v2 targets on SDK 10. The solution now explicitly selects native Microsoft.Testing.Platform in global.json; commands use --project / --solution. This follows the restored package graph and [official xUnit MTP guidance](https://xunit.net/docs/getting-started/v3/microsoft-testing-platform).
