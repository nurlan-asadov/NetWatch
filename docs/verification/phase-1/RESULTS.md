# Phase 1 results — partial, feasibility gate open

Latest continuation: user-delegated packaging choice selected route B (one native setup download, stock self-contained folder payload). See ../../DEPLOYMENT_LAYOUT.md and INSTALLED_LAYOUT_RESULTS.md for the new profile/script and actual standard-token loading result. The single-file artifact/proposal below remain historical evidence, not the chosen release layout. Phase 1's trusted installation/pre-managed startup gate remains open.

Date: 2026-11-07 (Asia/Baku). User approved architecture/Phase 1 with "davam et". This report does not approve Phase 2 or certify a usable application.

## Environment and reproducibility

Windows 11 Pro build 26300, x64. Current process is not elevated. SDK 10.0.403 was downloaded from official .NET metadata, SHA512-verified and installed under .dotnet. Both the explicit local executable and the existing system host via global.json report 10.0.403. System-wide SDK/runtime installation was not changed.

Eight projects are registered in NetWatch.slnx. Direct packages are pinned centrally; all eight packages.lock.json files are present. Native Microsoft.Testing.Platform is explicitly selected for current xUnit v3/MTP v2 packages.

## Actual checks

| Check | Command / observation | Result |
| --- | --- | --- |
| Solution registration | .dotnet/dotnet.exe sln NetWatch.slnx list | All 5 source and 3 test projects listed |
| Release build | .dotnet/dotnet.exe build NetWatch.slnx --configuration Release | Exit 0, 0 warnings, 0 errors |
| Locked restore | .dotnet/dotnet.exe restore NetWatch.slnx --locked-mode | Exit 0 for all eight projects |
| Final solution test run | .dotnet/dotnet.exe test --solution NetWatch.slnx --configuration Release | Exit 0: total 32, succeeded 32, failed 0, skipped 0 |
| Whitespace formatting | .dotnet/dotnet.exe format whitespace NetWatch.slnx --no-restore | Exit 0 |
| Known vulnerability query | .dotnet/dotnet.exe list NetWatch.slnx package --vulnerable --include-transitive --format json | Exit 0; no known vulnerable package entries returned by the configured NuGet feed |
| Single-file publish | .dotnet/dotnet.exe publish src/NetWatch.App/NetWatch.App.csproj --configuration Release -p:PublishProfile=Feasibility | Exit 0, exactly one NetWatch.exe file |
| Actual bundled-runtime characterization | scripts/Test-SingleFile.ps1, non-elevated | Exit 0; WPF opaque-black pixel and in-memory SQLite actually exercised |
| Installed DNS manifest metadata | Get-WinEvent -ListProvider Microsoft-Windows-DNS-Client | Provider GUID and 147 event/version metadata entries found; no event history/capture read |

The vulnerability query is a feed snapshot, not a completed dependency/security audit. WPF smoke testing is not a reviewed dashboard, DPI/accessibility test, or evidence of service operation.

## Test behavior evidence

23 unit cases, 2 non-elevated child-process runtime/status cases, 6 feasibility-role refusal cases and 1 pre-launch guard regression (simulated elevated context). These labels describe actual test scope; the SecurityTests project name does not mean a final security audit passed. No child was actually elevated.

| Requirement | Evidence |
| --- | --- |
| Default desktop and exact role flags | RoleParserTests.NoArguments_StartDesktop; KnownFlag_SelectsOnlyItsRole |
| Invalid, combined and null role inputs rejected | CombinedRoles_AreRejected; UnsupportedFlag_IsRejected; NullArguments_AreRejected |
| PID reuse and distinct processes stay distinct | ProcessKeyTests.ReusedPid_IsNotTheSameProcess; DifferentPids_AreDifferentProcesses |
| Same lifetime equality, exact native fields, absence and invalid IDs | SamePidAndCreationTime_IsSameLifetime; NativeIdentityValues_ArePreserved; MissingIdentity_IsNullRatherThanAFakeZeroPidLifetime; MissingOrInvalidIdentity_IsRejected |
| Actual WPF/SQLite process behavior | RuntimeEntryPointTests.RuntimeProbe_RendersWpfAndOpensSqlite: checks BGRA 000000FF, width, SQLite version and real native module names |
| No false monitoring/healthy claim | RuntimeEntryPointTests.Status_DoesNotClaimWorkingCollector |
| Unverified privileged commands refused, invalid input not echoed | PrivilegedEntryPointTests.UnverifiedPrivilegedRole_IsRefused; UnsupportedRole_IsRejectedWithoutEchoingInput |
| Elevated test context refused before starting the unverified EXE | PrivilegedEntryPointTests.Launcher_RejectsElevatedContextBeforeStartingArtifact (simulated context, additive to the actual-token check) |

## Published feasibility artifact

- Location: artifacts/publish/feasibility/NetWatch.exe (ignored build output).
- Files: 1.
- Bytes: 157763167.
- SHA256: `a03611cf9751ef599ea6103f7ca09858214f43fcd2d6718ea25e55d0a69ac60c`.
- Actual process runtime: 10.0.14; x64; elevated: false.
- SQLite version returned by actual query: 3.53.3.
- WPF rendered pixel: BGRA 000000FF.
- Loaded native evidence: e_sqlite3.DLL, PresentationNative_cor3.dll, wpfgfx_cor3.dll.
- Native paths used the explicitly supplied ordinary-user artifacts/extraction-characterization cache. A separate default launch used the ordinary user's TEMP/.net/NetWatch cache.
- coreclr was not separately enumerated as a DLL; no claim about its module location is made.

**Do not install or elevate this artifact.** It is a packaging probe, not a network monitoring release. A managed command guard cannot protect extraction before managed entry.

## Failures observed and resolved

1. Initial VSTest command failed before discovery because current xUnit/MTP v2 .NET 10 targets reject that mode. Restored nuspec/assets and official xUnit guidance established the cause. Selected native MTP in global.json; then tests executed.
2. Initial 21 pure-behavior tests failed against explicit NotImplementedException scaffolds; minimal implementations made all 21 pass.
3. A default ProcessKey value-type bypassed constructor validation and represented PID 0. The new absence regression failed (1 failed/22 passed); an immutable sealed record class made absence null. An initial test form was rejected by xUnit2002 before execution, then corrected without disabling the analyzer.
4. Native characterization initially required a separately enumerated coreclr.dll. Actual module evidence showed WPF/SQLite succeeded without it being reported; the test now requires actual WPF/SQLite modules and records CoreCLR enumeration as optional. The security gate remains open.
5. Rendering was strengthened from bitmap dimensions alone to actual opaque-black pixel output. The new assertion first failed because the probe did not report pixels, then passed after actual CopyPixels evidence was added.
6. DNS manifest serialization initially exceeded the chosen JSON depth for rich descriptor objects. Retried only scalar provider GUID/Id/Version metadata; no history was read and this was not an ETW capture test.
7. Fresh review found the test launcher lacked its own elevation preflight. The new regression first failed (1 failed/6 passed), then passed after actual-token/additive simulated-context rejection was placed before Process.Start. Final full suite: 32/32.

## Unexecuted requirements and the stop condition

- Secure privileged **pre-managed** native startup: NOT VERIFIED. Standard caller-controlled extraction is characterized; no elevated exploit or secure elevated run is claimed.
- First UAC elevation, real service install/start/recovery, production service identity/rights: NOT RUN.
- Real ETW/DNS capture, process-correlation live traffic and TCP/UDP snapshot reconciliation: NOT RUN.
- Named Pipe identities/remote rejection, DPAPI key lifecycle/ACLs: NOT RUN.
- Persistent SQLite WAL/concurrency/backup/recovery and bounded collection workers: NOT RUN (the probe uses an in-memory DB only).
- Provider HTTP/consent/quotas, risk/ownership, firewall changes, reporting, actual WPF dashboard/tray/notifications: NOT IMPLEMENTED.
- GitHub remote selection, push and Actions run: NOT DONE; plugin is connected but no destination is selected.
- CPU/RAM/loss/UI performance baselines and 24-hour stability: NOT MEASURED.
- Public signing, protected install/upgrade/rollback, final security audit: NOT RUN.

P1.1 foundation is implemented and locally verified. P1.2 is partially characterized and stops at its planned privileged extraction gate. P1.3 only has read-only manifest metadata; P1.4/P1.5/P1.6 remain incomplete. Phase 1 is **not complete**; Phase 2 has not started.

Review NATIVE_BOOTSTRAP_PROPOSAL.md for the concrete bounded Phase 1 extension. It introduces a pre-managed native startup component while keeping C# application modules and one distributed EXE. Current discovery found no cl.exe/cmake.exe on PATH and no vswhere.exe at the standard installer path; this is not proof that no native compiler exists elsewhere. No new native build tooling was installed.

## Decisions and scope costs

- Existing new workspace/feature branch retained rather than another worktree: keeps the user's requested location; there was no existing branch or product code to protect.
- Local pinned SDK with verified archive instead of a system SDK change: isolates tooling; a mismatch fails SDK resolution rather than selecting .NET 11.
- Native MTP replaces the provisional VSTest runner: required by the actual package graph; future commands/CI must use native --project/--solution syntax.
- Runtime characterization avoids assuming a separately enumerated coreclr.dll: proves only observed WPF/SQLite paths; privileged startup remains unresolved.

A fresh independent code review is recorded in REVIEW.md. Its Important launcher finding was fixed with observed RED-to-GREEN evidence; one Minor assertion-regression issue remains deferred. The current publish tree was also checked recursively in final manual verification; that does not claim the script's future-regression gap is fixed.
