# NetWatch planned test matrix

Status: foundation and standard-token smoke tests have run; detailed actual results are in verification/phase-1/RESULTS.md and INSTALLED_LAYOUT_RESULTS.md. Most rows below remain planned. Unit checks and simulated events cannot establish privileged Windows integration. Use synthetic data in CI and remote reviews. Packaging uses the approved route-B amendment in DEPLOYMENT_LAYOUT.md.

| Area | Planned scenarios | Environment/evidence |
| --- | --- | --- |
| Process correlation | PID reuse, exit/start races, inaccessible processes, out-of-order events | Deterministic fixtures plus real elevated Windows 11 |
| ETW and endpoints | IPv4/IPv6, short TCP, UDP endpoint limits, event loss, provider unavailability, reconnect, sleep/resume | Real elevated Windows 11; record provider/session config and loss counters |
| DNS attribution | Cache/shared IPs, changing answers, process lifetime, unavailable/encrypted observations, ambiguous timing | Synthetic replay and controlled local Windows traffic; uncertain cases stay uncertain |
| DNS/domain privacy | Put synthetic canary domains in every local record/error path; assert no observed domain data in any egress or remote artifact | Fake transports/serialization checks plus isolated capture at egress; include error, redirect, retry and recovery paths |
| Public IP eligibility | IPv4/IPv6, mapped forms, loopback/private/link-local/multicast/reserved ranges, canonicalization | Unit/property cases using current authoritative range policy |
| Reputation | All three adapters, malformed/large replies, authentication failure, 429/Retry-After, timeout, cache expiry, partial results | Fake provider contract tests; live provider calls only with consent and synthetic chosen public IPs |
| Pending queue | Capacity, dedup, expiry, persistent restart, offline flapping, bounded retries, quota fairness, consent revoke during dispatch | Fake time/transport plus Windows restart/offline checks |
| IPC and identity | Installing user, authorized admins, unrelated user, non-elevated/elevated token variants, remote client rejection, malformed/oversized frames, reconnect | Multi-account real Windows 11, explicit authorization outcomes |
| Storage | WAL concurrency, shutdown/restart, retention, disk full, schema upgrade, consistency backup, ACLs for DB/WAL/SHM/queue/backups | SQLite integration plus Windows filesystem/security checks |
| Firewall | Manual confirmation/request, IPv4/IPv6 scope, failure, idempotency, undo, foreign-rule preservation | Disposable elevated Windows 11 environment with recovery available |
| WPF | Exactly three KPI cards and required single panels/table/chart; local search; binding errors; keyboard/focus; DPI; table virtualization; unavailable service | ViewModel tests plus real WPF UI inspection and screenshots with synthetic data |
| Performance | Idle, typical load, burst, long soak, UI open/closed, offline queue stress | Record OS/build/CPU/RAM/config; CPU, working set, event loss, disk growth, queue size, UI latency; targets require baseline and agreement |
| Setup/installed payload | One native setup download, fresh machine, protected complete payload/staging, permission failure, hostile environment/reparse paths, concurrent starts, service identity | Actual setup and folder-publish output on target Windows; standard-token app-local smoke is not elevated trust evidence |
| Upgrade/rollback | Stop timeout, live WAL, interrupted replacement, failed migration/startup, restore old compatible pair, settings/key/ACL preservation | Disposable Windows 11 snapshots with recovery; record each outcome |
| Signing/release | Development unsigned label, final Authenticode signature and trust/timestamp verification, altered artifact rejection, final hash | Protected release pipeline plus Windows verifier on final artifact |
| CI/security | Pinned actions and least privilege, untrusted PR boundaries, secret/artifact handling, AI prompt-injection paths when applicable | Workflow review and targeted checks; no observed machine history uploaded |

Every actual run must record date, code/artifact revision or hash, OS/build, architecture, elevation, scenario, result, and limitations. Use passed, failed, blocked, not run, or not applicable with reasons. Do not report an aggregate pass while required Windows rows remain unrun.

## Phase 1 feasibility acceptance (consult result files for partial evidence)

| ID | Scenario | Acceptance/evidence |
| --- | --- | --- |
| F01 | Stock self-contained folder payload, Service as referenced assembly, one native setup download; --service/default/--background dispatch | Actual win-x64 payload/setup; service never constructs WPF/tray, UI normal token, no runtime installation required |
| F02 | Trusted setup staging and pre-managed loading/environment across privileged roles, hostile variables and pre-created/reparse paths | Actual native load paths/ACLs before managed entry; no ordinary-user-writable privileged code, no installed bundle extraction or unsafe startup hooks |
| F03 | ETW/DNS actual schemas and capture privileges | OS/build, provider/event IDs+version/payload coverage, safe test-generated traffic and loss metrics; raw history stays local |
| F04 | ProcessKey creation FILETIME, PID reuse, snapshot IPv4/IPv6/TCP/UDP | Unknown attribution where evidence missing; no remote UDP/byte claims from absent fields |
| F05 | Actual data/admin pipe clients, remote rejection, squatting/server check, failing impersonation | Owner/admin/filtered/unrelated identity outcomes recorded; secret not sent before peer verification |
| F06 | DPAPI scope and service-only DB/WAL/SHM/key ACLs | Ordinary users denied direct files; owner UI can query authorized history but cannot read stored plaintext keys |
| F07 | SQLite native dependency in actual installed payload, WAL concurrency, consistent backup and bounded workers | Correct native load context, no main-file-only backup, overflow counted/gap visible, finite shutdown |
| F08 | Service identity, install/start/stop/crash cleanup and component recovery | Measured minimum privilege choice; only owned ETW sessions affected; bounded retries/no false Healthy |
| F09 | Test project discovery/build/Windows smoke CI | SDK/dependency versions pinned, actual nonzero discovered tests and explicit skip/block results; hosted CI not substituted for F02-F08 |

The earlier design-stage zero-test snapshot is superseded by actual phase evidence. Foundation suite has 32 cases; the separate installed-layout script characterizes a real artifact without adding xUnit cases. Neither closes F02-F08 privileged/service acceptance.

## Additional V3 acceptance coverage

- Reports: CSV/JSON/PDF contain actual stored filtered data, time range, source evidence and gaps; redaction and formula-leading/whitespace/control-character cases; keys excluded; local destinations and sync warning.
- Notifications: user-session-only delivery, High/Critical defaults, severity/enable settings, unchanged-alert suppression, persistence while UI/tray is absent.
- Investigations: parent/process creation identity, hosted service names, asynchronous hash/signature/catalog checks, denied metadata and sensitive command-line handling.
- Overview: fixed KPI names, table columns, four System Health items, navigation and approved palette/fonts; all screens at 100%, 150%, 200% scaling.
- Upgrade: candidate validation plus WAL-consistent backup, helper/service/UI handle coordination, binary/schema restore, disk-space shortage, interrupted journal and failed rollback/manual recovery.
- Phase 7: final security/spec/differential review plus dependency/workflow review; AI Actions-specific audit only where such integrations exist.
