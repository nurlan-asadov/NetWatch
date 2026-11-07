# Phase 1 execution ledger — docs/DEVELOPMENT_PLAN.md

2026-11-07: user approved architecture and Phase 1 with "davam et". No Phase 2 approval.

Pre-flight: P1.1 role contracts feed the packaging probe; App alone publishes and Service is a library. P1.2 extraction feasibility gates P1.3-P1.6 broad implementation. No pre-existing product code/tests/Git repository.

Ruling: work in the user's existing new workspace, with a local feature branch once Git is initialized; do not create an additional worktree for this empty project. This preserves the user's requested location; no existing branch changes are at risk.

Ruling: use the explicit local .dotnet executable during bootstrap because the current machine has a .NET 10 host but no SDK. Download the pinned stable SDK archive from official release metadata and verify its SHA512; no system-wide SDK or runtime change. If incorrect, local build resolution fails rather than silently choosing .NET 11.

Status: P1.1 in progress. P1.2 not yet verified. P1.3-P1.6 not complete. No service installation, firewall changes, provider requests or DNS capture has run.

SDK 10.0.403: downloaded from official release metadata, SHA512 verified, installed into .dotnet; local executable reports 10.0.403. Eight projects registered in NetWatch.slnx.

First test attempt failed before discovery: current xunit.v3 4.0.2 defaults to MTP v2 (2.5.1), whose .NET 10 targets reject VSTest command mode. Confirmed via restored nuspec/assets and official xUnit 4.0 release guidance.

Ruling: select native Microsoft.Testing.Platform in global.json rather than downgrade packages or mask the error. Use native --project/--solution syntax. This changes the provisional VSTest runner choice, not the required xUnit framework; tooling scripts must use MTP syntax.

P1.1: 21 tests observed RED against NotImplementedException scaffolds, then GREEN after role parsing and lifetime-identity implementation. Eight-project Release build succeeded with 0 warnings/0 errors. Locked restore succeeded. Vulnerability query reported no known vulnerable direct/transitive packages in the selected NuGet feed (not a full security audit).

Test-quality check identified a default value-type ProcessKey could represent PID=0 without constructor validation. New MissingIdentity_IsNullRatherThanAFakeZeroPidLifetime test observed RED (1 failed/22 passed), then a sealed immutable record class made absence null. Explicit field-value assertions also protect native identity mapping. An initial Assert.Null(value-type) form was rejected by xUnit's analyzer before test execution; corrected test retained the actual failing behavior without disabling the analyzer.

Latest executed solution suite: 31 passed, 0 failed, 0 skipped (23 unit, 2 non-elevated process/WPF/SQLite smoke cases, 6 feasibility-role refusal cases). This is not ETW/service/firewall/native IPC authorization integration evidence.

P1.2: sole self-contained EXE published and ran WPF plus in-memory SQLite on real non-elevated Windows. Native module paths honor the child extraction environment; default was the ordinary user's TEMP cache. Protected privileged startup is NOT VERIFIED, so no service/install/elevated execution was attempted.

Ruling: the characterization checks actual WPF/SQLite native loads and treats coreclr as optional in module enumeration; the first script assertion incorrectly assumed a separately enumerated coreclr.dll and failed despite successful WPF/SQLite execution. Corrected using actual module evidence; this does not prove privileged startup and leaves that gate unresolved.

P1.3: read installed DNS provider manifest metadata only (147 event/version entries); no event history or ETW capture was read. P1.4/P1.5 privileged access/WAL recovery and P1.6 remote CI are incomplete. Broader implementation pauses at the planned extraction gate pending the concrete native-startup extension decision. Keep the ledger/evidence because Phase 1 is not complete.

Final: fixed fresh review's Important elevated-test-launch finding — Launcher_RejectsElevatedContextBeforeStartingArtifact observed RED, then actual-token/additive simulation guard before Process.Start made the full suite GREEN, 32/32. Actual elevated invocation remains unrun. Final Release build: 0 warnings, 0 errors. Whitespace verification passed. Recursive current publish-tree check: exactly one EXE; SHA256 matches RESULTS.md.

Final: minor (deferred): the reusable single-file script's top-level count does not catch nested future companion files. Current artifact was separately checked recursively; keep this regression gap visible for packaging hardening.

Final: all reviewer-set-aside behavior remains explicitly incomplete as listed in REVIEW.md; no Phase 1 completion, Phase 2 advance, privileged integration, CI or release claim. No merge/push/publication occurred. Keep this partial-phase ledger rather than deleting it under a completed-plan cleanup rule.
