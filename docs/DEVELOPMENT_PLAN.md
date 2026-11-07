# NetWatch repository development plan — Phase 1 approved

Goal: implement the complete supplied V3 plus approved amendments through its eight phase gates. Phase 1 is approved and underway. User-delegated packaging choice selects route B in DEPLOYMENT_LAYOUT.md: one native setup download, protected stock self-contained folder payload. The bounded continuation is verification/phase-1/INSTALLED_LAYOUT_PLAN.md. Phase 2 remains unapproved.

Spec: MASTER_PROMPT_V3.md. Architecture: ARCHITECTURE.md. Contracts: DATA_MODEL.md and IPC_PROTOCOL.md. Each phase requires explicit user approval to begin and must report actual build/tests/counts, measurements where applicable, limitations and issues at its end.

## Phase mapping

| V3 phase | Deliverable | Proof required before requesting the next phase |
| --- | --- | --- |
| 1 — Architecture and Feasibility | Solution skeleton plus controlled ETW/DNS, service, pipe and packaging probes | Real schemas/identity/extraction observations; required conditions resolved or openly blocked |
| 2 — Core Collector | ETW/snapshot hybrid, ProcessKey, local DNS correlation, loss/gap visibility | Real Windows IPv4/IPv6/TCP/UDP/process cases; no fabricated events |
| 3 — Persistence and IPC | Service-owned WAL schema, bounded workers/jobs, secure pipes, consistent resync | WAL/restart/retention/authorization/reconnect evidence |
| 4 — Threat Intelligence | VirusTotal, AbuseIPDB, AlienVault OTX, provider quotas/cache, IP-only consent/recovery, ownership tiers | Genuine consented IP-only provider results; contract failures and privacy boundaries verified |
| 5 — Premium Desktop UI | Exact approved Overview, tray and dedicated screens | Real WPF bindings, 100/150/200% DPI, keyboard/focus and response measurements |
| 6 — Security Features and Reporting | Alerts, manual COM firewall management, history controls, CSV/JSON/PDF | Actual rules/undo/GPO cases, notification dedup, genuine/redacted/formula-safe reports |
| 7 — Reliability and Security Validation | Recovery/performance/permission/privacy suite and final audit | Relevant real Windows evidence, 24-hour+ soak where practical, resolved/accepted findings |
| 8 — Release Engineering | Complete Windows CI, native setup/stock self-contained payload/signing, manual upgrade/rollback, repair/uninstall | Fresh-machine and failed-upgrade/complete-payload rollback evidence, signature/hash, final acceptance mapping |

A minimal CI/build/publish smoke path is proposed in Phase 1 for feasibility; Phase 8 completes release/signing workflows. This staging does not remove the V3 release phase. Upgrade recovery and privileged deployment boundaries are designed now and proven before release, even though full lifecycle commands arrive in Phase 8.

## Phase 1 work package (execute only after approval)

### P1.1 — Reproducible foundation and contracts

Planned files: NetWatch.slnx; global.json; Directory.Build.props; Directory.Packages.props; NuGet.config if needed; package lock files; .gitignore; src/NetWatch.App, NetWatch.Service, NetWatch.Core, NetWatch.Infrastructure, NetWatch.Contracts projects; tests/NetWatch.UnitTests, NetWatch.IntegrationTests, NetWatch.SecurityTests projects. No fake application dashboard or seeded production database.

Install a project/user-local .NET 10 SDK and pin the verified compatible servicing version; do not alter the system runtime or migrate to .NET 11. Pin CommunityToolkit.Mvvm, hosting/WindowsServices, TraceEvent, SQLite provider/native bundle, Serilog, System.Text.Json support where needed, Windows interop tooling and xUnit dependencies only after current official compatibility/license/security checks. The exact dependency versions and PDF/UI-test library are selections to record with evidence, not numbers to invent in this design.

NetWatch.App is the installed application entry. NetWatch.Service is a library referenced by the host. Route B allows managed/native companion files behind one native setup download. Separate role dispatch from WPF initialization. Test the dispatch parser and conflicting/unknown flags without installing a service.

Use xUnit as required. Establish and record the selected runner/test platform before writing runnable CI/test commands. Proposed initial baseline is an SDK-style xUnit project using the compatible VSTest adapter unless current package evidence warrants a documented change. Passing builds must not hide missing/discovered-zero test projects.

### P1.2 — Trusted native startup/installed-layout feasibility FIRST

Planned files: deployment-role design/probe under src/NetWatch.App/Hosting and src/NetWatch.Infrastructure/Deployment; isolated fixtures/cases under IntegrationTests/Deployment and SecurityTests/Deployment; evidence under docs/verification/phase-1.

The original single-file characterization established the extraction gate. Continue under approved route B: produce the stock self-contained folder payload, inspect app-local native loading with synthetic inherited extraction/runtime roots, then prove native setup staging and trusted installed startup. Exercise service, first UAC elevation, install/repair/upgrade helper and non-elevated UI/tray, including runtime hooks/profilers, probing overrides and pre-created/reparse cases. No setting performed after Main counts as pre-managed protection.

Acceptance: privileged code never loads native dependencies from a path writable by the installing user's standard token or other unauthorized principals; normal UI uses its own separate context; one setup download and no installed runtime prerequisite. Complete installed payload protection replaces the strict single-installed-file requirement. Retain ACL/path evidence with synthetic test data.

No custom runtime fork is selected. If native setup/trusted launch cannot meet every privileged entry case, stop with evidence and a concrete alternative. Do not continue broad implementation on a known unsafe loading assumption. A folder-publish pass does not close the full privileged gate.

### P1.3 — Target ETW/DNS and snapshot observations

Planned files: narrow probe adapters under Infrastructure/Capture; test fixtures under IntegrationTests/Capture and UnitTests/Correlation; docs/verification/phase-1/ETW_SCHEMA.md.

On a disposable or explicitly user-approved elevated Windows 11 test environment, discover actual provider GUIDs/event IDs/versions/keywords/payloads, timestamps, process attribution and privilege requirements. Generate controlled test traffic and short-lived test processes; keep real machine DNS history/captures local and out of repository/tool output. Retain synthetic schema examples and sanitized aggregate counts only.

Validate IPv4/IPv6 TCP/UDP endpoint APIs and process creation FILETIME. Cover cached/missing/encrypted DNS observations, PID reuse and ambiguous associations; no guessed provider IDs or fabricated fixtures described as real capture.

Acceptance: document observable versus missing fields, loss counters, collector identity requirements, and the difference between ETW events and snapshots. Chart/byte semantics must follow actual capabilities.

### P1.4 — Service and IPC access proof

Planned files: service composition/lifecycle probes; Infrastructure/Ipc peer/security code; Contracts/Protocol envelopes; IntegrationTests/Ipc and SecurityTests/Ipc cases.

Test minimum service rights/virtual account versus documented elevated fallback in the controlled environment. Record the final identity/privilege list before Phase 2. Prove real token enforcement for owner, elevated admin, unrelated user, filtered admin and remote clients; deny forged claims and pipe squatting. Prove ordinary owner monitoring does not need elevation. Never log or return test secret content.

Exercise startup/stop/restart, malformed/oversized frames and failing impersonation. Acceptance includes server peer verification, local-only behavior and fail-closed authorization. Tests that cannot run in this session are explicitly blocked/not run.

### P1.5 — Minimal SQLite and bounded-worker proof

Planned files: Infrastructure/History feasibility adapter; unit/integration queue and backup cases. Do not implement the complete schema or intelligence UI prematurely.

Prove the chosen SQLite/native library works inside the protected installed-payload/service architecture, WAL write/read concurrency, a consistent backup, bounded channel overflow/gap signaling, graceful cancellation and durable snapshot/cursor recovery mechanics. Build a small synthetic test database in the test directory, never populate production with mocks.

Acceptance: test-defined finite bounds, no callback database/network waits, no UI dependency for capture, no native extraction regression. Record measured baseline observations without treating them as final performance budgets.

### P1.6 — CI smoke path and phase evidence

Planned file: .github/workflows/ci.yml after a remote is selected, or a local draft in the phase pending remote selection. Build/restore locked dependencies on Windows, discover/run unit and compatible tests, run analyzers/dependency checks and publish an unsigned development artifact. Pin workflow actions to verified immutable revisions with least-privilege job tokens. Never upload network history, keys, dumps or raw capture files.

A hosted Windows build/test pass is separate from administrator-dependent Windows validation. Do not silently skip required privileged scenarios; report them as missing evidence.

Record exact executed commands/environment, test discovery/counts/failures, artifact hashes, measurements, blocked checks and resolved/unresolved feasibility assumptions in docs/verification/phase-1/RESULTS.md when those runs exist. No RESULTS success file is created in advance.

## Git and remote workflow

The local Git repository is initialized on phase-1/feasibility. Preserve existing user changes. The GitHub plugin is connected, but its NetWatch search returned no accessible match. Ask for/select an exact remote before the first push; do not guess an account/repository or publish public source.

A missing remote does not block local design or approved local implementation. No repository creation, push, issue/PR message, Actions dispatch or release is authorized by the plugin's mere availability. Later PRs use the GitHub plugin and are attached to this chat after creation.

## Proposed defaults requiring review

The architecture supplies initial finite queue/IPC limits, intervals, retention targets, privilege split and chart/KPI counting semantics. They are builder proposals, not retroactive user decisions. Exact API quotas, provider evidence mapping and final performance budgets require current contracts and measured tests. No new source data is needed to approve the requirements; only the concrete proposed design/Phase 1 scope needs approval.

## Current verification status

The original pre-implementation design review performed documentation/environment checks only. Subsequent approved Phase 1 build/test/publish results and remaining unverified scenarios are recorded in verification/phase-1/RESULTS.md; do not read the historical design-stage zero-test snapshot as current status.
