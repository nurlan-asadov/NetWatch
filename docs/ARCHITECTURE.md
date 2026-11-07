# NetWatch architecture — approved V3 design, Phase 1 in progress

Latest packaging authority: approved route B in DEPLOYMENT_LAYOUT.md supersedes the strict single-installed-file clauses only. Native setup and trusted installed startup remain unverified; standard-token layout evidence is in verification/phase-1/INSTALLED_LAYOUT_RESULTS.md.

Status: architecture and Phase 1 initially approved with "davam et" on 2026-11-07; the subsequent explicit full-delivery request authorizes the already presented remaining implementation phases. Safe components may be implemented without repeated continuation questions. Protected native startup and actual elevated acceptance remain unresolved gates and are not waived. Product requirements are fixed by MASTER_PROMPT_V3.md; see DECISIONS.md, DELIVERY_PROGRESS.md and phase evidence. Most contracts below describe the target architecture, not completed product behavior.

## Intent and chosen approach

Build a continuous Windows 11 x64 network intelligence application with accurate, provenance-aware observations, strict local DNS privacy, independently running capture and a restrained WPF UI. Correctness, security and reliability take priority over secondary analysis and appearance.

Use a modular service architecture with one installed win-x64 NetWatch.exe entry and stock self-contained managed/native companion files. A non-elevated WPF/tray process communicates with the service through authorized local Named Pipes. The approved route-B amendment in DEPLOYMENT_LAYOUT.md replaces strict single-installed-file packaging with one native setup download. Service remains a referenced assembly; a UI-only collector cannot meet independent background operation.

No packet capture/decryption, custom drivers, developer telemetry, cloud backend, local HTTP listener, automatic blocking or automatic software updater. Only explicitly identified tests may use synthetic data; production pages display actual observations or honest empty/unavailable states.

## Roles and module ownership

| Module / planned project | Responsibility | Boundary |
| --- | --- | --- |
| NetWatch.App | Main entry point, role dispatch, WPF MVVM, tray/notifications, search, local exports | Installed application entry with protected companion files; no direct database or stored-key reads |
| NetWatch.Service | Host/workers, lifecycle, service composition and health | Referenced assembly in protected payload, not a separate service executable |
| NetWatch.Core | ProcessKey, observations, correlation, public-IP policy, risk/ownership semantics | No UI, transport credentials or OS privilege assumptions |
| NetWatch.Contracts | Versioned pipe requests/results and local display DTOs | Not reused as provider HTTP payloads |
| NetWatch.Infrastructure | ETW/native adapters, SQLite, pipe security, provider HTTP, DPAPI, trust and firewall adapters | Narrow capability interfaces; no generic remote execution |
| UnitTests / IntegrationTests / SecurityTests | Pure behavior, storage/transport, native privilege/privacy cases | Synthetic data in CI; explicit Windows/elevation requirements |

Keep subsystem folders inside projects (Capture, Processes, Dns, History, Intelligence, Ownership, Ipc, Firewall, Deployment), rather than a global class per technical pattern. Central branding configuration supplies product/namespace identifiers, service/pipe names and paths; changes require migration rather than silently orphaning existing data/rules.

The App entry point selects roles before creating WPF Application. `--service` starts only Generic Host/Windows Service workers; no tray, WPF dispatcher or Windows toast. No flag launches the desktop; `--background` starts the same user-session UI/tray host without showing the main window. Main-window close normally hides to tray; explicit Exit terminates only that user process. A per-user/session single-instance mechanism must not allow another user to control it.

Administrative commands are `--install`, `--uninstall`, `--upgrade`, `--repair`, `--status`. Status is read-only when possible. Mutating deployment operations use a separate verified elevation path. A signed production artifact and unsigned development artifact have distinct validation policies.

## Data flow and threading

```text
ETW callbacks / endpoint snapshots / process lifecycle
       -> normalize minimal immutable observations
       -> bounded capture Channel
       -> ordered process/DNS/connection correlation
       -> batched single SQLite writer + durable changes/outbox
       -> bounded pipe subscriptions -> user-session ViewModels

Canonical eligible public IP
       -> consent gate -> persistent per-provider jobs
       -> provider budget/cache/backoff -> minimal result
       -> SQLite transaction -> change stream / risk / alerts

Manual elevated authorized request -> typed firewall adapter -> actual rule readback
```

ETW callbacks copy required fields and attempt enqueue; no SQLite, HTTP, hashing or signature work. Propose an initial 32,768-item capture capacity with non-blocking reject-newest on overflow, explicit counters and a monitoring-gap signal independent of the dropped item. Measure and adjust in Phase 1/2; this is an implementation proposal, not an observed capacity guarantee. Snapshot polling is cancellation-aware and configurable; begin with a 2-second reconciliation target, then measure coverage/overhead.

Correlation has one ordered logical owner initially; expensive process metadata, SHA256 and WinVerifyTrust/catalog work use bounded workers. A missing process creation time means unknown attribution, never a guessed ProcessKey. Preserve event time, received time, monotonic ordering and source; bound late-event correlation windows. Snapshots provide endpoints/state, not a remote UDP peer or traffic bytes when those fields do not exist.

The SQLite writer batches transactions (initial proposal: up to 500 mutations or 100 ms, whichever first), publishes only committed changes, and does not let slow readers block collection. IPC sessions have bounded send queues; an overdue client is disconnected and can resync. WPF updates are coalesced (initial target 250 ms), history paged, tables virtualized, charts aggregated. These intervals are tunable hypotheses; no CPU/RAM/UI performance result is claimed.

## Local data contracts

These are design contracts, not implemented types. See DATA_MODEL.md and IPC_PROTOCOL.md for field/authorization details.

| Contract | Key fields / invariant |
| --- | --- |
| ProcessKey | PID + UTC process creation FILETIME; unavailable creation identity means null/Unknown Process |
| CaptureObservation | Source/session, event/received UTC, monotonic position, event version, family/protocol, endpoints, optional ProcessKey/adapter, validity flags |
| ConnectionRecord | Stable ID, ProcessKey nullable, normalized local/remote endpoints, state/direction with provenance, first/last/duration, optional observed bytes |
| LocalDnsObservation | ProcessKey nullable, domain/query type, times, status, response IPs, source and confidence; local-only type |
| DnsAssociation | DNS event/connection references, Confirmed/Probable/Uncertain/Unknown, evidence and time window |
| PublicIpIndicator | Canonical validated IPv4/IPv6 value only; no string/domain fallback or object serialization |
| ProviderLookup | PublicIpIndicator + provider enum; worker reads current consent and service-held key separately |
| ProviderResult | Provider-specific result, checked/expiry/status, evidence, no invented combined percentage |
| OwnershipEvidence | Operator, Verified/Registered/RoutingEvidence/Unknown, official range/RDAP/ASN provenance and freshness |
| HealthSnapshot | Component states, queue depths, event loss, latency, gaps, provider availability; Healthy requires working collection |
| StreamCursor | Database epoch + committed change sequence; cannot confuse IPC frame sequence with durable history |

Normalize IPv4-mapped IPv6 consistently. Base IP eligibility on maintained authoritative special-purpose/routing classifications and explicit unicast policy; a simple private-prefix check is insufficient. Provider identities and risk results stay separate from ownership. Treat provider-returned strings as untrusted local display content, never requests to follow a link or submit an observed domain.

## Database and local history

The service exclusively owns SQLite/WAL and any read connections. The installing user's ordinary token reads history only through authorized service requests, not database file ACLs. Store normalized binary addresses, UTC timestamps, versioned migrations and indexed paging. Schema outline, retention and outbox semantics are in DATA_MODEL.md.

Keep DB/WAL/SHM, queue, keys and local diagnostic files outside the EXE in protected ProgramData. Binary installation belongs under Program Files. Service data write access is distinct from user history-read authorization; UI/tray code must not replace service/native files. A service-consistent online backup or quiesced checkpointed copy precedes migration; never copy just a live main WAL database.

Corruption marks storage degraded/failed, preserves/quarantines affected files, records a gap when possible, and requires a documented recovery choice. Do not silently delete history. Storage pressure triggers defined retention within the configured limit, then visible degradation if required writes remain impossible.

## IPC, user access and privileged actions

Propose separate data and administrative pipe endpoints sharing the same framed protocol. Data operations allow the installing SID and locally authenticated elevated administrators; unrelated users get no access. Firewall changes, credential/authorization changes and lifecycle operations require a verified elevated administrator token on the admin path. Normal owner UI monitoring remains non-elevated; UAC is requested for these actions. This privilege split is a design proposal for approval.

Create explicit DACLs, reject remote/network clients, restrict pipe-instance creation, authenticate actual tokens and fail closed if identity capture fails. Client-supplied administrator/user claims have no authority. UI verifies server PID/service identity and installed executable to resist pipe squatting before sending keys or displaying history. Do not reuse CurrentUserOnly as the entire authorization model across service/user identities.

Microsoft documents that default pipe DACLs can be broad and generic write can include pipe-instance creation; explicit rights are required. See [Named Pipe security](https://learn.microsoft.com/en-us/windows/win32/ipc/named-pipe-security-and-access-rights). Identity validation must fail closed if impersonation fails; see [ImpersonateNamedPipeClient](https://learn.microsoft.com/en-us/windows/win32/api/namedpipeapi/nf-namedpipeapi-impersonatenamedpipeclient). This design uses those facts, with exact native behavior to be verified in Phase 1.

## Secrets and outbound privacy

Keys are write/replace/test operations, never readable back through the UI protocol. The UI holds newly typed input only transiently, sends it over the verified local pipe, clears it, and receives configured/status information. Serilog excludes key payloads and captured domain/process command-line values by default.

Propose DPAPI LocalMachine ciphertext in a service-only protected secret store, with service-side decrypt and no ordinary UI file access. Machine scope alone does not provide per-user isolation; it depends on the ciphertext ACL. This follows [Microsoft's DPAPI scope documentation](https://learn.microsoft.com/en-us/windows/win32/api/dpapi/nf-dpapi-cryptprotectdata). Validate backup/restore and service-account access. Fully privileged hostile administrators are outside the confidentiality guarantee.

Only dedicated provider adapters construct public-IP HTTP requests to VirusTotal, AbuseIPDB and AlienVault OTX. No connection/DNS/display DTO crosses that boundary. Disable automatic redirects; use fixed HTTPS destinations, bounded replies and cancellation. Public-IP-only consent also covers external RDAP/ASN queries; authoritative range-file downloads are separate allowlisted metadata traffic with no observed indicator payload.

Observed domains and DNS history, including hashes, never go to providers, diagnostics uploads, AI tools, GitHub or CI artifacts. API hostnames resolved for NetWatch's own network transport are not copied from captured observations. No reverse-DNS or manual domain-reputation feature is added.

Each provider has separate persistent jobs, cache, in-flight deduplication, quota and backoff. Proposed defaults for review: 10,000 pending IPs per provider, 7-day expiry, 8 transient retries, exponential backoff starting 5 seconds with jitter/cap 30 minutes, honoring stricter provider Retry-After/quota requirements. Manual jobs get bounded priority without starving background jobs. Provider-specific quotas and cache TTLs are fixed only after checking current contracts, not guessed here.

Consent is versioned per provider/purpose. Check at enqueue and immediately before sending. Revocation cancels in-flight attempts best effort, prevents subsequent sends/retries, and deletes that provider's queued jobs. Requests already transmitted cannot be recalled. Recording this limit is part of the consent UI, not a claim that revocation erases provider records.

## Ownership, alerts, firewall and reports

Verified ownership requires a current match against an operator's authoritative published ranges, recording source, retrieved/version time and match. RDAP gives Registered evidence; ASN only supporting routing evidence. Stale/unavailable datasets must not silently present fresh verification. No ownership tier establishes safety.

Risk rules produce explainable Low/Medium/High/Critical and individual provider states; no numeric aggregate reputation percentage. Unknown/unavailable/no-detections are not proof of safety. Rules and evidence mapping will be reviewed against real provider schemas in Phase 4. Default High/Critical notifications originate in the UI/tray; alerts persist with deduplication even when that process is absent.

Manual firewall operations use INetFwPolicy2/INetFwRule and typed scopes, actual rule readback and ownership IDs. Protect gateway/DNS/private/link-local/provider endpoint cases, detect external changes and GPO/third-party interference, and never touch unrelated rules. No unsafe netsh command construction.

CSV/JSON/PDF are generated by the user-session process from authorized, consistent service queries. All report data is actual stored data; include gaps and redaction. Export only to user-selected local files, reject network destinations and avoid automatic upload/sync features. Warn about known sync-managed paths; NetWatch cannot control an independent application later copying a user-created file. Escape CSV formula-leading/control characters as well as quoting. API keys are not exportable.

## Service lifecycle and packaging feasibility

Propose a dedicated service SID and evaluate virtual-account/minimum-rights operation first in the Phase 1 harness; retain a documented LocalSystem candidate only if required capture/firewall operations cannot be supported under narrower rights. Lock the production identity and exact privilege list at the Phase 1 review, before Phase 2. Identity changes require ACL/DPAPI/extraction migration. No production identity is claimed verified today.

Startup order: validate installed paths/config/authorization; open/migrate DB with backup; initialize pipe status and bounded workers; start ETW/snapshots; mark capture healthy only after real success. Use bounded SCM failure recovery plus component restart backoff and circuit breakers. Shutdown cancels capture, stops only owned ETW sessions, drains bounded work with a deadline, commits state, disconnects subscribers and exits without deleting evidence.

Publish a stock self-contained win-x64 folder payload (`PublishSingleFile=false`), no WPF trimming. Distribute one native setup EXE that stages and installs the complete protected payload. Service remains a referenced loose assembly. No installed .NET/Python/Node/Docker/Npcap/Sysmon requirement. The old single-file profile remains a non-deployable historical feasibility comparison, not the production route.

**Critical Phase 1 gate:** .NET extraction occurs before managed entry, and its base can depend on process environment. Setting a directory inside Main is too late. [Microsoft single-file deployment](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview) documents this order and the need to protect extraction directories. A pre-managed mechanism must cover service start, first elevation, admin commands, upgrade helper and normal UI, including hostile inherited extraction variables.

Route B was selected after the single-file native-host investigation. Installed payloads must not perform automatic bundle extraction. Native setup, installed-path integrity and runtime environment/probing controls must cover direct elevation and all service/helper entries. Do not treat an installer-created directory or an unused extraction variable as proof that startup hooks/profilers are safe. No custom runtime fork is selected. See DEPLOYMENT_LAYOUT.md for the scoped standard-token probe and remaining gate.

Manual upgrades stage/validate the complete candidate payload, capture a consistent DB backup, quiesce/stop UI/service handles, execute a protected one-shot native setup/helper path, replace the complete application directory, migrate, restart and verify capture health. Record a crash-safe upgrade journal and time-bounded automatic rollback attempt to a compatible whole-directory/schema snapshot. The exact helper invocation is internal and not a public arbitrary-execution command. Failed rollback preserves data and reports manual recovery; it is never called success.

## UI contract

Palette: background #0D0F12, sidebar #14161B, panels #1B1E24, border #292D35, accent #8275E8. Bundle appropriately licensed Geist Sans/Mono resources. Use monochrome Lucide-style icons with retained licenses. No web fonts or web UI runtime.

Overview contains exactly Active Connections, Unique External IPs, Threat Alerts; one Network Activity chart, one System Health panel (Network Monitoring, Threat Intelligence, Process Tracking, Data Collection), and one Recent Connections table (Time, Process, Remote IP, Domain, Provider, Risk). Compact sidebar: Overview, Connections, Threats, Analytics, Processes, with Settings accessible. Search and small range filter stay compact.

Propose charting observed connection activity counts per interval initially, clearly labeled; traffic throughput is shown only when actually observable, with units/coverage. Propose windowed Unique External IPs and Threat Alerts metrics; the selected time range is displayed beside them. Active Connections means the current observable connection state, with gaps/UDP limitations indicated. Freeze precise KPI counting semantics before Phase 5.

Dedicated Live Connections, DNS Activity, Threat Intelligence, Process Investigation, Security Alerts, History, Reports, Managed Firewall Rules and Settings screens retain advanced details. No extra cards/charts/quick-actions feeds on Overview. Test keyboard/focus, binding diagnostics, resize and 100/150/200% DPI against actual WPF.

## Limits and unresolved feasibility

No per-packet/HTTP request/TLS plaintext visibility. DoH/DoT and cache may hide domains; timestamp alone never means confirmed attribution. PID/metadata may be inaccessible. NAT/VM/WSL2 and per-adapter attribution can be incomplete. Bytes/direction/termination may be unknown. Provider terms, quotas and range freshness change. Signing does not guarantee no SmartScreen warning.

Phase 1 must resolve route-B trusted installation and pre-managed loading/environment, target service privileges, actual ETW/DNS schemas and pipe identity behavior. Local SDK 10.0.403 is installed; current non-elevation blocks real privileged testing. No GitHub remote is selected. These are disclosed conditions, not reasons to label a feature verified.

Review DEVELOPMENT_PLAN.md, DATA_MODEL.md, IPC_PROTOCOL.md, THREAT_MODEL.md and TEST_MATRIX.md alongside this design. No phase proceeds without the user approval required by V3.
