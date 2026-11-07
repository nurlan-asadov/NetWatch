# NetWatch project instructions

## Project state and authority

- Latest authorization (2026-11-07): user explicitly requested completing all remaining project work, then resolving the existing same-name GitHub repo and Actions builds. This authorizes implementation across the already presented phases and later scoped repository/CI work without repeated continuation questions. Preserve phase-by-phase evidence, security/privacy requirements and release acceptance; do not interpret implementation authorization as passing an unrun gate. Pure/library and non-elevated work may proceed while privileged startup remains disabled. Do not overwrite existing remote work or publish a signed/public release without its actual prerequisites. Repository identity/access must first be resolved.

- Historical approval: the user approved the submitted architecture and Phase 1 with "davam et" on 2026-11-07. The latest full-delivery authorization above subsequently covers the already presented remaining phases; it does not pass their acceptance gates.
- The subsequent "davam et hamsin" approved the Phase 1 native-startup investigation. The user then delegated the A/B packaging choice with "hansi daha uygundursa onunla"; recommended route B is selected: one native setup EXE installs stock self-contained .NET files. See `docs/DEPLOYMENT_LAYOUT.md`. No custom runtime fork or bypass of real elevated acceptance tests is approved.
- Before application coding, present architecture, contracts/schema, risks, implementation sequence and tests; wait for approval. V3 sections 0, 25 and 27 also require approval between phases. Setup and a generic request to begin do not approve an unseen implementation plan.
- The authoritative specification is the complete user-supplied **NETWATCH — MASTER DEVELOPMENT PROMPT V3** in `docs/MASTER_PROMPT_V3.md` (1,425 lines). Read it before implementation. Provenance is in `docs/SPEC_PROVENANCE.md`; the provisional consolidation is superseded, and old V2 recovery is no longer required.
- Preserve later approved user changes. Mark architecture defaults and unresolved feasibility routes as proposals rather than approved product changes.
- Older project-skill wording referring to the full V2 requirements means the active supplied V3 now; do not reopen V2 recovery or let older wording override V3.
- Read `docs/DECISIONS.md`, `docs/ARCHITECTURE.md`, `docs/DATA_MODEL.md`, `docs/IPC_PROTOCOL.md`, `docs/DEVELOPMENT_PLAN.md` and `docs/TEST_MATRIX.md` when planning implementation. Keep durable decisions in these files; do not rely on chat memory alone.

## Product constraints

- Windows 11 x64, C#, .NET 10 LTS, WPF MVVM/CommunityToolkit.Mvvm, xUnit. Approved packaging amendment: one native setup EXE installs a stock self-contained folder layout. Installed `NetWatch.exe`: service `--service`, ordinary desktop with no flag, user-session tray startup `--background`. Controlled admin commands remain `--install`, `--uninstall`, `--upgrade`, `--repair`, `--status`, with native setup/elevation coordination still to be proven. Service independent of UI; normal UI not elevated.
- TraceEvent ETW plus IPv4/IPv6 TCP/UDP snapshots; `ProcessKey = PID + ProcessCreationTime`; local DNS correlation with evidence/confidence. Service-owned SQLite WAL and secure local Named Pipes; ordinary users access history through the service, not database files.
- Dashboard: compact sidebar/global search; **exactly three KPI cards: Active Connections, Unique External IPs, Threat Alerts**, one Network Activity chart, one System Health panel, one Recent Connections table. Follow V3 palette, Geist Sans/Mono and restrained Linear/Vercel/Raycast inspiration; dedicated screens and 100/150/200% DPI checks.
- Keep observed DNS/domain history and all domain indicators on-device. Never send them to reputation providers, analytics, error reporting, remote logs, AI tools, or CI artifacts. Hashes of domain indicators are not an exception. Use synthetic examples for remote development and reviews.
- External reputation requests may contain a validated public IP only, with the required provider authentication and minimal protocol fields, after consent. Exclude process details, connection records, domain fields, and private/reserved IPs. The providers are VirusTotal, AbuseIPDB and AlienVault OTX; maintain separate quotas/cache/retries and current-consent checks.
- Offline recovery uses a bounded persistent queue of eligible public-IP lookups after consent. Define and test capacity, expiry, deduplication, backoff, quota handling, cancellation, and consent revocation before enabling dispatch.
- A verified provider badge requires a match against authoritative published address ranges, with source and freshness; ASN, WHOIS, reverse DNS, or reputation alone cannot establish it. Provider identity does not mean an address is safe.
- Firewall blocking is a deliberate manual user action. Reputation scores never authorize automatic blocking.
- Access is private to the installing user and authorized administrators. Authorize operations from real client tokens. DB/WAL/SHM, secret and backup files are service-owned and unavailable for direct ordinary-user access; a UI restriction alone is insufficient.
- History-read authorization must not grant write access to service binaries or privileged native dependencies. Define those write permissions separately.
- Development may be unsigned; Authenticode-sign public releases and provide SHA256 checksums. Publish stock self-contained win-x64 folder payload with WPF trimming off; native setup is one distribution EXE. Protect installer staging/extraction and the complete installed payload before privileged loading; inherited runtime/probing variables remain a pre-managed boundary. Unresolved safety blocks Phase 1 completion. Manual upgrade requires consistent backup of the DB plus compatible complete payload and automatic rollback attempts with honest failure reporting.
- DPAPI secrets must be service-readable and file-protected; UI can replace/test keys but never retrieve stored plaintext. Serilog excludes sensitive payloads. Firewall uses COM APIs, no unsafe netsh strings.
- CSV/JSON/PDF use real local data, redaction and CSV formula defenses. User-session notifications default to High/Critical with dedup/history.
- Preserve V3 non-goals: no telemetry/backend/local HTTP API, packet capture/decryption/custom drivers, auto-blocking/software update checker, Electron/Docker dependency or EDR replacement claims.
- Balance performance using measurements. Do not invent numeric budgets or assert lossless monitoring without evidence.

## Skills and host compatibility

Project skills are in `.agents/skills/`. Read the relevant `SKILL.md` before applying it:

| Work | Project skill | Upstream support |
| --- | --- | --- |
| Capture, correlation, service lifecycle, native interop | `windows-etw` | Microsoft .NET diagnostics and build skills |
| IPC, storage, outbound privacy, security review | `windows-security` | Trail of Bits differential review, spec compliance, Actions audit |
| Dashboard, XAML, bindings, accessibility | `premium-wpf` | GitHub WPF instructions and Frontend Design |
| Validation, packaging, upgrades, release evidence | `testing-release` | Microsoft test/build/diagnostic skills and Superpowers verification |

Upstream skills were installed in `C:/Users/asadov/.codex/skills`; exact source revisions and compatibility limits are in `docs/SKILLS.md` and `docs/SKILLS.lock.json`. Resolve `superpowers:NAME` to the installed `NAME` skill in this manual skill installation. Use available native delegation tools for subagents; Copilot custom-agent files, Claude slash commands, LSP declarations, and optional MCP servers are not installed merely by installing skills.

Follow user scope over a generic skill workflow: use the existing approved decisions, preserve the implementation gate, do not add dashboards/cards, change UI stack, upgrade to .NET 11, transmit observed data, publish a repository, send messages, or install system tooling solely because an upstream example suggests it. Full security audit remains a later explicit project phase; use security requirements during design and implementation without claiming an audit has occurred.

## Evidence

Older skill/design references to mandatory single-file application publishing are superseded only for packaging by `docs/DEPLOYMENT_LAYOUT.md`; their native-loading, ACL, privacy and real-test obligations still apply. The master prompt stays verbatim; approved amendments live in DECISIONS.md.

Record what ran, where, with which OS/build, architecture and elevation, and the result. GitHub Actions build/unit checks, simulated events, and real elevated Windows 11 integration tests are separate evidence. Do not call integration verified until it actually ran in the required environment. Do not run privileged service installation or firewall tests as part of skill setup.
