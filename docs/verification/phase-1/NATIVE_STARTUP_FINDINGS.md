# Native startup investigation — architecture choice required

Date: 2026-11-07. Scope: approved Phase 1 feasibility investigation, not a completed implementation or security audit.

Subsequent decision: user delegated the choice and builder selected route B. This report retains the historical investigation; its pending A/B question is superseded by `../../DEPLOYMENT_LAYOUT.md` and DECISIONS.md. Do not reopen the same choice.

## Result

The examined native-first integration is materially larger than adding a small launcher to the existing publish profile. For the pinned .NET 10.0.14 Windows single-file implementation, `singlefilehost` statically links runtime components including `coreclr_static`. Modifying its entry path means producing and servicing a custom native runtime-host build. We have not built it, established Microsoft support for that customization, or demonstrated its compatibility/security.

The approved proposal explicitly required returning with alternatives if integration introduced this maintenance expansion. No runtime fork, SDK binary patch, replacement host, system tool installation, product-layout change or privilege elevation was performed. Phase 1 remains incomplete.

This is a finding about the inspected source-integration route, not a proof that every possible custom packaging design is impossible.

## Evidence inspected

- Runtime release tag `v10.0.14` resolves through the official GitHub API to commit `6aa72daa24f66c01c3d7b6a32519e9d21396deec`.
- Local SDK `10.0.403`, `Microsoft.NET.Publish.targets`, lines 755 onward: `_CreateSingleFileHost` uses `SingleFileHostSourcePath` with `CreateAppHost`. The stock host template exists in the local 10.0.14 host pack. The SDK is not compiling application C++ into that template.
- Official pinned [static-host CMake definition](https://github.com/dotnet/runtime/blob/6aa72daa24f66c01c3d7b6a32519e9d21396deec/src/native/corehost/apphost/static/CMakeLists.txt), lines 20–27, 95–96, 116–138 and 286–294: host sources, static-host definitions, CoreCLR/native library inputs and linking. A stand-alone `apphost` build is not an equivalent drop-in implementation of this single-file host.
- Official pinned [entry point](https://github.com/dotnet/runtime/blob/6aa72daa24f66c01c3d7b6a32519e9d21396deec/src/native/corehost/corehost.cpp), lines 280–301: trace setup precedes host execution. An early security hook must also precede untrusted environment-controlled tracing, not just managed `Main`.
- Official pinned [static host resolver](https://github.com/dotnet/runtime/blob/6aa72daa24f66c01c3d7b6a32519e9d21396deec/src/native/corehost/apphost/static/hostfxr_resolver.cpp): host entry points are internally resolved; the shipping EXE is not a general-purpose link library for an external bootstrap.
- Official pinned [bundle extractor](https://github.com/dotnet/runtime/blob/6aa72daa24f66c01c3d7b6a32519e9d21396deec/src/native/corehost/bundle/extractor.cpp), lines 24–60: extraction base is obtained from inherited environment or the platform default. The published probe already demonstrated this behavior under a real standard token.
- Microsoft's [single-file deployment documentation](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview) documents extraction before application startup and pre-bundle build extension points. Those build hooks do not themselves provide a native runtime-startup security hook. An internal SDK property being visible is not a promise of supported host replacement.

## Current local build environment

Read-only discovery found no `cl`, `clang`, `clang-cl`, `link` or `cmake` command on PATH. The standard Visual Studio 18 directory exists but contains zero child entries; no executables were found under the inspected Visual Studio tree. The standard Windows Kits directory and standard VS installer `vswhere.exe` path are absent. This is bounded discovery, not an exhaustive assertion about every disk or tool location.

The actual current token is not elevated. Local .NET SDK/managed compilation works; a usable native Windows compiler/SDK environment has not been located. Adding developer tooling alone would not resolve the custom-host servicing decision or provide elevated test evidence.

## Concrete alternatives — neither approved

| Route | Preserves | Changes/costs | Required proof |
| --- | --- | --- | --- |
| A: pinned source-built native-first single-file host | Strict one installed EXE and existing role commands; C# application logic | Custom host/runtime-native build provenance, compiler/SDK prerequisites for developers, dependency/license inventory, security servicing and recurring compatibility tests after runtime updates. Support status must be established rather than assumed. | Reproducible baseline before patching; early fail-before-runtime test; hardened token/environment/path policy; hostile paths/races; real standard/elevated/SCM runs; unchanged WPF/SQLite behavior. |
| B: one distributed setup EXE, protected installed application files using stock self-contained .NET | One user download, Windows Service + WPF, no installed .NET prerequisite, Microsoft-produced runtime binaries | Relaxes the strict one installed executable/layout. A native-first setup boundary still needs design and verification; separate installed payloads are not silently covered by native-DLL extraction permission. | Native setup and direct-elevation policy; protected complete installed layout; no automatic bundle extraction for the installed app; runtime environment/probing hardening; ACL/upgrade/rollback and real service tests. |

For long-term product maintenance, B is the proposed preference **only if the user accepts the changed installed layout**. It is not implemented or claimed to remove all bootstrap/security work. If strict same-EXE roles are non-negotiable, investigate A with an explicit custom-host maintenance budget and no promise of successful feasibility.

Rejected shortcuts: setting extraction permissions in managed Main; protecting only a shortcut/SCM environment while direct elevation stays unsafe; arbitrary binary-offset/TLS-entry patching; disabling production checks with a runtime flag; claiming uncompiled source is a verified bootstrap.

## Verification in this continuation

Re-ran `.\.dotnet\dotnet.exe test --solution NetWatch.slnx --configuration Release` on the actual non-elevated Windows host: 32 succeeded, 0 failed, 0 skipped, exit 0. No test source or product source changed in this investigation. These tests cover only the previously recorded foundation and non-elevated smoke behavior, not the proposed bootstrap.

No ETW/DNS history read, outbound reputation call, service install, firewall mutation, privileged startup, GitHub push/Actions execution or public signing occurred. No observed DNS/domain data was sent off-device. Public source/documentation reads used only public framework identifiers.

## Next decision

Choose A (strict same-EXE roles with a custom native runtime-host feasibility track) or B (one setup download with a revised protected installed layout). Record that choice in DECISIONS.md, update the architecture and tests, then continue the relevant bounded work. Do not mark the extraction gate passed merely on receiving approval.
