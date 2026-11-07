# NetWatch decisions and approval register

Updated 2026-11-07 (Asia/Baku). Established requirements come from the supplied V3 and earlier explicit user decisions. Architecture proposals remain distinct from approved requirements.

## Source and gate

The complete 1,425-line V3 in MASTER_PROMPT_V3.md is authoritative; provenance/hash are in SPEC_PROVENANCE.md. The earlier provisional consolidation is superseded; old V2 recovery is no longer a prerequisite.

V3 sections 0, 25 and 27 require architecture, contracts/schema, risks, sequence and tests before coding, and phase approval. **Latest state: the explicit full-delivery request authorizes implementation across the already presented phases; component foundations/probes are implemented, not a usable application. Protected native startup and actual elevated acceptance remain unresolved.** Formal final security audit belongs to Phase 7 before public release.

## Established requirements

| ID | Requirement |
| --- | --- |
| R01 | Windows 11 x64; C#/.NET 10 LTS; WPF MVVM/CommunityToolkit; TraceEvent/native APIs; xUnit. |
| R02 | Amended route B: one native setup EXE; protected installed stock self-contained win-x64 files. NetWatch.exe retains --service, desktop default, --background and controlled install/uninstall/upgrade/repair/status. Service independent of user UI. |
| R03 | Hybrid ETW plus IPv4/IPv6 TCP/UDP snapshots; real schemas verified on Windows; accurate provenance and gaps. |
| R04 | ProcessKey = PID + ProcessCreationTime; path/parent/command line/SHA256/signature/publisher/hosted services; Unknown Process when uncertain. |
| R05 | DNS history/correlation local-only; no observed domain/hash indicator egress, diagnostics leak or manual domain reputation in V1. |
| R06 | VirusTotal, AbuseIPDB, AlienVault OTX; public IPs only, consent, independent budgets/retry/cache/dedup and manual priority. |
| R07 | Bounded persistent pending IP jobs, expiry/retry state and consent-aware recovery; capture continues with providers offline. |
| R08 | Verified official ranges; Registered RDAP; supporting ASN; Unknown where unsupported. Ownership is separate from safety. |
| R09 | Explainable Low/Medium/High/Critical, individual results; High/Critical notifications default; suppression/history; user-session toasts. |
| R10 | Manual COM firewall rules, guarded infrastructure addresses, actual state/GPO reporting, external-change detection and unrelated-rule preservation. |
| R11 | Service-owned SQLite WAL, normalized/indexed/paged history, UTC, migrations/checkpoints/consistent backups; preserve corruption. Ordinary users have no direct DB access. |
| R12 | Private owner/authorized-admin local Named Pipes; token authorization, remote rejection, bounded framed/versioned requests and missed-data recovery. |
| R13 | DPAPI protected service-readable keys; UI never retrieves stored plaintext; no keys in logs/reports. |
| R14 | Bounded asynchronous pipeline, batched writer, loss/queue/latency metrics, UI isolation and controlled recovery. |
| R15 | Measured performance, budgets from early Windows tests; idle/normal/high traffic/restart/sleep and 24-hour+ tests where practical. |
| R16 | Exactly Active Connections, Unique External IPs, Threat Alerts; one Network Activity chart, one System Health panel and one Recent Connections table. |
| R17 | V3 palette; Geist Sans/Mono; monochrome Lucide-style icons; compact sidebar/search, all dedicated pages and 100/150/200% DPI. |
| R18 | CSV/JSON/PDF from genuine records; local filtering/redaction and CSV formula defense; no API keys. |
| R19 | Protected complete Program Files payload/ProgramData; native setup staging and pre-managed installed loading/environment verified before privilege use; no installed runtime prerequisite; WPF trimming off. Stock runtime binaries, no custom-host fork. |
| R20 | Manual-only upgrades, consistent backup, protected helper, health verification, automatic compatible rollback attempts and honest failed-recovery reporting. |
| R21 | Unsigned development allowed; Authenticode public release, protected signing keys and SHA256; no guarantee of suppressed SmartScreen warnings. |
| R22 | Windows CI locked restore/build/test/analyzers/dependency/security/publish/artifact checks; elevated validation separate; no actual history/captures uploaded. |
| R23 | No packet capture/drivers/TLS interception/decryption, auto-block/update checking, telemetry/backend/local HTTP/listening API, Electron/Docker or EDR claims. |
| R24 | Exact eight V3 delivery phases; evidence and explicit user approval at each gate. |

## Proposed builder decisions for this review

- Modular projects: NetWatch.App alone publishes; NetWatch.Service is a referenced assembly.
- Standard-token owner monitoring; verified elevated administrators for admin operations (firewall, keys, sensitive settings/consent). UAC for these operations, not ordinary browsing.
- Service-owned DB/ciphertext, explicit pipe DACL/peer validation, bounded protocol.
- Atomic epoch/sequence ChangeLog and snapshot watermark for reconnect, with explicit reset after retention/restore.
- Finite initial limits/intervals/retention in the design are review defaults, not measured budgets or provider quotas.
- Chart initially uses labeled observed connection counts; throughput only where actually observable. KPI counting/window proposals are in ARCHITECTURE.md.
- Phase 1 tests pre-managed extraction, ETW/DNS coverage, minimum service privileges and IPC access before broader implementation; unresolved unsafe packaging blocks progress.

## Practical work still to resolve

| Item | When/how |
| --- | --- |
| Trusted setup/payload/runtime environment across initial UAC/SCM/helpers | Phase 1 route-B feasibility gate; Main cannot retroactively protect native loading |
| Actual ETW/DNS schemas and production service identity/privileges | Phase 1 elevated Windows evidence |
| Exact SDK/dependency versions, license/security state, provider contracts | Verify and pin during the approved relevant phase |
| SDK availability | Local SDK 10.0.403 installed and verified; no system SDK change |
| Elevated tests | Current process is not elevated; arrange controlled real Windows test execution and report missing evidence |
| GitHub remote | User selected nurlan-asadov/NetWatch; normal Git/API credentials verify private empty writable repo; connector app lacks scope. Recheck refs before initial push. |
| Signing certificate | Protected release infrastructure/user selection before public release |
| Final performance budgets/quotas/TTLs/retention | Measured baselines and current provider contracts |

## Approval record

Latest full-delivery authorization, 2026-11-07: user asked "qalan ne varsa proyekti tamamla sonra github meselesin hell et" and specified an existing same-name repository and build Actions. Proceed through the already presented remaining implementation phases without asking to continue each task. Keep per-phase verification records; unverified native/elevated behavior remains blocked from product use and release. No unrelated repository changes, forced overwrite, invented integration pass, or waiver of DNS privacy/signing/security acceptance is authorized. GitHub connector currently lists only sentinel and Cybersecurity-Notes; request the exact existing NetWatch URL/access while continuing local work. No new repository will be created by assumption.

Latest, 2026-11-07: the user delegated the choice with "hansi daha uygundursa onunla". Builder selects recommended **B**: one native setup download, stock self-contained .NET folder payload installed under protected Program Files. Strict one-installed-file packaging is superseded; C#/.NET 10/WPF, existing installed entry/roles, all DNS privacy and privileged-loading rules remain. Amendment: DEPLOYMENT_LAYOUT.md. Proceed with bounded Phase 1 folder-publish characterization; no Phase 2, service installation, firewall mutation, system tooling or public publication is implied. Native installer technology and pre-managed environment policy still need evidence. Historical approval entries below describe the state at their time, not the latest packaging choice.

2026-11-07: the user replied "davam et" to the explicit architecture/Phase 1 approval request. Architecture and the proposed Phase 1 work package are approved. Work proceeds in the existing local workspace. Phase 2, remote repository publication, release signing and firewall mutations are not authorized by this approval. Privileged feasibility tests require the suitable Windows/elevation environment described in the plan.

2026-11-07: the user replied "davam et hamsin" to the native-startup extension request. The bounded Phase 1 investigation is approved. Inspection of the pinned SDK and runtime source shows the examined same-EXE source-integration route includes the statically linked runtime host, not merely a stand-alone launcher. Per the extension's explicit stop condition, adoption of this maintenance surface versus a changed installed layout requires a new concrete architecture choice. Neither alternative is adopted. Details and sources: `verification/phase-1/NATIVE_STARTUP_FINDINGS.md`.
