# NETWATCH — MASTER DEVELOPMENT PROMPT V3
## Production-Grade Windows Network Intelligence & Threat Monitoring

### 0. Role and Operating Rules

Act as a senior Windows systems engineer, .NET architect, cybersecurity engineer, performance engineer, security auditor, and principal desktop product designer.

Build **NetWatch**, a professional Windows 11 x64 desktop application for continuous network monitoring, process investigation, local DNS analysis, IP ownership verification, and threat intelligence.

The application must be accurate, stable, secure, optimized, and suitable for continuous background operation.

**Priority:** Correctness → Security → Reliability → Performance → Maintainability → Visual Quality.

#### Mandatory engineering rules

- Work in clearly separated development phases.
- Present the architecture and implementation plan before coding.
- Obtain user approval before beginning implementation.
- At the end of each phase, run the available tests and provide actual results.
- Never claim code is compiled, tested, or functional without evidence.
- Never fabricate network events, threat intelligence results, IP attribution, or performance measurements.
- Use mock data only inside explicitly identified tests.
- Record architecture decisions and deviations in `docs/DECISIONS.md`.
- Do not silently remove or simplify requirements.
- Protect credentials and sensitive network history.
- Do not perform destructive operations without appropriate confirmation.
- Preserve existing functionality when modifying modules.

#### Development environment

The development workflow uses:

1. ChatGPT Work for architecture, implementation, documentation, and repository work.
2. GitHub Actions Windows runners for builds and compatible automated tests.
3. The user's Windows 11 computer for administrator-dependent ETW, Windows Service, Firewall, and deployment validation.

Development may proceed in a non-Windows environment, but Windows-specific behavior must not be considered verified until tested on real Windows.

If local Windows testing is unavailable, provide precise test instructions and mark affected features as unverified.

Do not claim a successful Windows integration test based only on a successful build.

---

# 1. Project Scope

Working product name: **NetWatch**.

Keep branding centralized so the application name, namespace root, service name, pipe name, and installation paths can be changed consistently.

### Core capabilities

- Real-time TCP/UDP connection monitoring.
- Remote IPv4 and IPv6 identification.
- Local DNS activity tracking.
- Process-to-connection correlation.
- Advanced process investigation.
- IP ownership identification and verification.
- Threat intelligence using three external providers.
- Risk classification and configurable security alerts.
- Manual IP blocking with Windows Firewall.
- Persistent network history.
- Offline monitoring and smart recovery.
- CSV, JSON, and PDF reports.
- Professional, premium Windows desktop UI.

### Explicit non-goals for V1

- No full packet capture.
- No third-party packet capture drivers.
- No custom kernel drivers.
- No TLS interception.
- No decryption of HTTPS traffic.
- No automatic blocking.
- No automatic software update checker or downloader.
- No developer telemetry.
- No cloud backend.
- No embedded local HTTP server.
- No listening TCP/UDP API port.
- No Docker or Electron dependency.
- No antivirus or EDR replacement claims.

Do not claim complete visibility into every network request or packet.

---

# 2. Technology Stack

| Component | Technology |
|---|---|
| Language | C# |
| Runtime | .NET 10 LTS |
| Desktop UI | WPF |
| Architecture | MVVM |
| MVVM toolkit | CommunityToolkit.Mvvm |
| Background execution | Windows Service |
| Service hosting | Microsoft.Extensions.Hosting.WindowsServices |
| Network telemetry | Windows ETW |
| ETW library | Microsoft.Diagnostics.Tracing.TraceEvent |
| Windows APIs | Native P/Invoke / CsWin32 |
| IPC | Named Pipes |
| Serialization | System.Text.Json |
| Database | SQLite |
| Database mode | WAL |
| Secret storage | Windows DPAPI |
| Firewall | INetFwPolicy2 / INetFwRule |
| Logging | Serilog |
| Testing | xUnit and suitable test libraries |
| UI testing | FlaUI or equivalent |
| Build system | GitHub Actions |
| Distribution | Self-contained single-file win-x64 EXE |

Pin compatible package versions.

Audit third-party package licenses, maintenance status, and security risks.

Do not use BinaryFormatter or insecure serialization.

Do not enable .NET trimming for WPF.

---

# 3. Single EXE Architecture

The product must be distributed as one main executable:

`NetWatch.exe`

The executable must support multiple roles.

### Service Mode

`NetWatch.exe --service`

Runs as a Windows Service.

Responsibilities:

- Collect network events.
- Track processes and DNS activity.
- Maintain the event processing pipeline.
- Store history.
- Perform permitted threat intelligence checks.
- Track system health.
- Manage authorized Windows Firewall operations.

The service must operate independently from the graphical interface.

### Desktop UI Mode

`NetWatch.exe`

Runs as a normal user process.

Responsibilities:

- Display the dashboard.
- Show connections and DNS activity.
- Display security results.
- Provide search and filters.
- Allow investigation and reporting.
- Communicate with the service through secure Named Pipes.

The UI must not require administrator privileges during normal use.

### Background Tray Mode

`NetWatch.exe --background`

Starts when the user signs in.

Responsibilities:

- Display the System Tray icon.
- Show Windows security notifications.
- Open the dashboard on demand.
- Receive security alerts from the service.

Closing the main window should normally hide it to the tray.

An explicit Exit action closes the UI/tray process, but the Windows Service continues monitoring.

Windows notifications must be generated from the user-session process, not directly from the Windows Service.

### Administrative Commands

Support controlled administrative actions:

- `--install`
- `--uninstall`
- `--upgrade`
- `--repair`
- `--status`

Use elevation only when needed.

---

# 4. Installation and Secure Deployment

Implement a one-time setup process.

On first launch:

1. Detect installation status.
2. Request administrator privileges when required.
3. Install the executable into a protected location under Program Files.
4. Create protected ProgramData storage.
5. Initialize the SQLite database.
6. Register the Windows Service.
7. Configure automatic service startup.
8. Configure service recovery behavior.
9. Register the user's background tray startup.
10. Verify the service and telemetry collection health.

Do not register a privileged service executable from a user-writable location.

The service executable must be protected against unauthorized modification.

### Single-file native dependencies

The application must remain a single-file distribution.

Necessary native components may be extracted at runtime only into appropriately protected directories.

Account for different privilege contexts:

- Windows Service running with elevated privileges.
- Desktop UI running as a standard user.

Prevent DLL planting and unsafe extraction.

Validate both execution modes on real Windows.

No additional installation of Python, Node.js, Docker, Sysmon, Npcap, or .NET Runtime may be required.

---

# 5. Real-Time Network Collection

Use a **Hybrid Collector**.

### Primary collector — Windows ETW

Monitor available Windows network events using appropriate ETW providers.

Track:

- TCP activity.
- UDP activity.
- Connection creation.
- Connection termination where observable.
- Process lifecycle.
- DNS Client activity.

Verify actual provider event IDs, payloads, timestamps, and PID attribution on Windows 11.

Do not invent ETW schemas.

### Secondary collector — Windows endpoint snapshots

Use native Windows APIs such as:

- GetExtendedTcpTable
- GetExtendedUdpTable
- GetAdaptersAddresses

Support IPv4 and IPv6.

Use snapshots to identify connections that ETW may not have observed.

Label data sources accurately:

- ETW Observed
- Snapshot Observed
- DNS Event
- Monitoring Gap

### Connection information

Collect where technically supported:

- Process name
- PID
- Unique process identity
- Local IP
- Local port
- Remote IP
- Remote port
- TCP/UDP
- Connection direction
- Connection state
- First observed time
- Last observed time
- Duration
- Network adapter
- Associated domain
- Approximate traffic volume when available

Aggregate connection activity efficiently.

Do not persist a separate database record for every network packet.

Do not label TCP connections as individual HTTP requests.

### Network coverage

Support the host's available network stack, including:

- Wi-Fi
- Ethernet
- VPN
- VMware adapters
- VirtualBox adapters
- Hyper-V adapters
- IPv4 and IPv6

Per-adapter attribution may be best effort.

Hide loopback activity by default.

Explain limitations for NAT, virtual machines, WSL2, encrypted DNS, and pre-existing connections.

---

# 6. Accurate Process Tracking

Avoid PID reuse errors.

Define process identity using:

`ProcessKey = PID + ProcessCreationTime`

Correlate network events against process lifecycle data.

Capture process information as early as possible.

The Process Investigation panel must support:

- Process name
- PID
- Full executable path
- Parent process
- Command line
- Start time
- SHA256
- Digital signature
- Publisher
- Associated connections
- Hosted Windows service names where relevant

Use WinVerifyTrust and appropriate catalog-signature checks.

A valid digital signature is not proof that a process is harmless.

Perform hashing and signature verification asynchronously.

Never block ETW callbacks for expensive process analysis.

If attribution is uncertain, show **Unknown Process** rather than guessing.

Treat command-line arguments as potentially sensitive information.

---

# 7. DNS Monitoring — Strict Local Privacy

This is a non-negotiable requirement.

**NetWatch must never transmit collected DNS history or domain names to external threat intelligence, analytics, or reputation services.**

All DNS monitoring, storage, and correlation must occur locally.

### Collect locally

- Queried domain
- Query type
- Query timestamp
- Resolution result
- Returned IP addresses
- Associated process where available
- Query errors

### DNS correlation

Use:

- Process identity
- DNS response addresses
- Destination IP
- Time proximity
- DNS cache context

Display confidence:

- Confirmed
- Probable
- Uncertain
- Unknown

Do not claim confirmed attribution based only on a timestamp.

Handle CDN, shared hosting, cached records, direct-IP connections, and DoH/DoT limitations conservatively.

### Privacy restrictions

- No DNS history upload.
- No external domain reputation requests.
- No domain submission to VirusTotal.
- No domain submission to AlienVault OTX.
- No domain submission to AbuseIPDB.
- No DNS-based developer analytics.
- No domain data in application telemetry.
- No accidental transmission through error reporting.
- No captured DNS history in outbound diagnostic payloads.

Manual domain reputation checks are disabled in V1.

The operating system may independently perform DNS resolution for its own networking functions. NetWatch must not export the user's captured DNS history or monitored domain indicators.

Create automated tests verifying that NetWatch's outbound intelligence requests contain public IP indicators only.

---

# 8. Threat Intelligence Engine

Integrate:

1. VirusTotal
2. AbuseIPDB
3. AlienVault OTX

**V1 threat intelligence checks must use public IP addresses only.**

### Automatic Analysis

When a new public IP appears:

1. Normalize the IP.
2. Check whether the indicator has already been analyzed.
3. Check cached results and expiry.
4. Queue it if a new lookup is needed.
5. Respect provider-specific limits and consent.
6. Update results asynchronously.

### Manual Analysis

Allow users to select a public IP and request an on-demand check.

Manual requests receive higher priority than ordinary automatic checks.

### Optimization

Implement:

- Unique-indicator deduplication.
- In-flight request deduplication.
- Separate queues per provider.
- Per-provider API budgets.
- Rate limiting.
- Caching.
- Cache expiry.
- Timeouts.
- Retry with exponential backoff.
- HTTP 429 handling.
- Retry-After support.
- Provider availability tracking.
- Graceful degradation.

Never assume all providers have identical quotas or response formats.

### Protected addresses

Do not send:

- Private IP addresses.
- Loopback addresses.
- Link-local addresses.
- Multicast addresses.
- Reserved or otherwise non-public addresses.

The application must keep collecting network data even when all external intelligence services fail.

### API Settings

Provide:

- Masked API key fields.
- Test Connection.
- Provider status.
- Rate-limit information.
- Consent controls.

Use Windows DPAPI with a service-readable, properly protected security scope.

The UI must not be able to retrieve stored plaintext keys.

Never log API keys.

---

# 9. Smart Offline Recovery

Network monitoring must continue even when internet access is unavailable.

When external API providers are unreachable:

- Continue collecting TCP/UDP events.
- Continue collecting DNS events locally.
- Preserve process metadata.
- Continue writing history.
- Continue local searches and investigation.
- Display the intelligence provider as unavailable.

Public IP indicators awaiting analysis should be stored in a persistent, bounded pending queue.

The queue must have:

- A maximum size.
- An expiration policy.
- Deduplication.
- Retry state.
- Provider-specific budgets.

When connectivity returns, automatically resume previously authorized public-IP intelligence checks within configured API limits.

Do not upload DNS queries or domain history during recovery.

Users must be able to inspect pending analysis status.

---

# 10. Verified IP Ownership

Implement a separate IP ownership attribution system.

The application should identify recognized network providers where reliable evidence is available.

Examples:

- Microsoft
- Google
- Cloudflare
- Amazon AWS

### Evidence tiers

**Verified**

The IP falls within an officially published operator IP range.

Display a small verified-provider icon.

**Registered**

RDAP information identifies the registered organization.

Display its name without the verified icon.

**Routing Evidence**

ASN information provides supporting evidence.

Do not use ASN information alone as definitive ownership verification.

**Unknown**

Insufficient evidence.

### Important distinction

Verified ownership does not mean a safe IP.

For example, an attacker-controlled server may operate inside a legitimate cloud provider's network.

Keep separate:

- Provider
- Verification state
- Evidence source
- Verification timestamp
- Threat intelligence result
- Overall risk

Official range datasets may be refreshed independently of application software updates.

Network lookups that transmit IP indicators to outside services require the appropriate privacy consent.

Cache aggressively and support offline reference data.

---

# 11. Risk Assessment and Security Alerts

Implement explainable risk classification:

- Low
- Medium
- High
- Critical

Display individual provider results rather than inventing a combined reputation percentage.

Provide understandable explanations for security findings.

Supported states:

- Pending
- Checked
- Suspicious
- Malicious Indicators Detected
- Unverified
- Provider Unavailable
- Error

No detections must not be interpreted as proof of safety.

### Windows Notifications

Provide configurable Windows notifications.

Default to High and Critical notifications.

Settings must allow:

- Enable/disable notifications.
- Severity selection.
- Duplicate suppression.
- Alert history.

Do not repeatedly notify the user about the same unchanged threat.

Alerts detected while the tray/UI process is unavailable must remain visible in history.

---

# 12. Manual Windows Firewall Blocking

Support manual IP blocking and unblocking.

Use Windows Firewall COM APIs.

Do not construct unsafe netsh command strings.

Features:

- Block IP.
- Unblock IP.
- View NetWatch-managed rules.
- Confirm rule scope.
- Track actual firewall rule state.
- Detect external modifications.
- Remove all NetWatch-managed rules.

Never automatically block addresses based on external reputation scores.

Use safeguards for:

- Default gateway.
- DNS servers.
- Private addresses.
- Link-local addresses.
- NetWatch's own provider endpoints.

Only authorized users may perform privileged firewall actions.

Never alter unrelated firewall rules.

Report cases where Group Policy or another security product prevents effective blocking.

---

# 13. Event Processing Architecture

Use a bounded asynchronous pipeline:

Windows ETW / Native APIs

→ Event Normalization

→ Bounded Channel

→ Process and DNS Correlation

→ Batched SQLite Writer

→ Internal Event Bus

→ Named Pipe UI Streaming

Threat intelligence must operate through independent queues.

Requirements:

- Minimum work inside ETW callbacks.
- No database access inside critical callbacks.
- No network/API waits inside callbacks.
- Bounded memory usage.
- Explicit overflow policies.
- Queue depth measurements.
- Event processing latency measurements.
- Dropped-event counters.
- Monitoring gap records.
- Cancellation-aware workers.
- Graceful shutdown.

UI consumers must never block collectors.

---

# 14. Database and History

Use SQLite in WAL mode.

The Windows Service must own the database.

Standard users access history through authorized service requests, not directly through the database files.

Store:

- Connection records.
- DNS events.
- Process metadata.
- IP ownership records.
- Threat intelligence results.
- Security alerts.
- System health.
- Collection gaps.
- Firewall rules.
- Pending IP-analysis queue.

Use normalized tables, indexes, efficient paging, and appropriate retention.

Store timestamps in UTC.

### Simple History Settings

Users should see only understandable options:

- Automatic Cleanup.
- Keep History.
- Maximum Storage.
- Clear History.

Do not expose low-level SQLite options in the primary interface.

### Database Reliability

Implement:

- WAL checkpoints.
- Integrity checks.
- Versioned migrations.
- Backups before migrations.
- Corruption quarantine.
- Safe recovery procedures.

Never silently delete corrupted data.

Store settings and historical data outside the executable.

---

# 15. Private Access and IPC Security

Use secure Windows Named Pipes.

The default privacy model is **Private Access**.

Only:

- The installing Windows user.
- Properly authorized administrators.

may access collected network history.

Other local Windows users must not receive read access by default.

Enforce user identity and operation authorization inside the service.

Privileged actions require separately verified authorization.

Named Pipe requirements:

- Explicit security descriptors.
- Local-only communication.
- Remote-client rejection.
- Length-prefixed messages.
- Maximum message size.
- Strict input validation.
- Protocol versioning.
- Request IDs.
- Timeouts.
- Client rate limits.
- Sequence numbers.
- Reconnection support.

On reconnection, the UI must retrieve missed data from the service.

Do not expose a localhost HTTP server.

---

# 16. Smart Self-Recovery

Monitor component health:

- Windows Service.
- ETW collector.
- DNS collection.
- Event queues.
- SQLite.
- Named Pipes.
- Threat intelligence providers.
- Firewall integration.

Implement controlled recovery.

Examples:

- Restart failed ETW sessions.
- Retry temporary database errors.
- Apply provider backoff.
- Restart the Windows Service after unexpected crashes.
- Prevent infinite restart loops.
- Record gaps in monitoring.

The UI must clearly show:

- Healthy
- Degraded
- Failed
- Disconnected

Never show Healthy when collection is not working.

---

# 17. Performance and Stability

Use a **Balanced & Measured Performance** approach.

Primary principle:

**Accurate network collection takes priority over expensive secondary analysis.**

Optimize:

- CPU usage.
- RAM usage.
- SQLite write throughput.
- Event processing latency.
- UI responsiveness.
- API concurrency.
- Event queue utilization.

Implement:

- Batched processing.
- Efficient database indexes.
- Virtualized tables.
- Paged history queries.
- Coalesced UI updates.
- Background hashing and signature checks.
- Cancellation and backpressure.

Define realistic performance budgets during early Windows tests.

Measure performance under:

- Idle usage.
- Normal desktop workload.
- Heavy network activity.
- Long-running operation.
- Sleep and resume.
- Service restart.

Perform extended stability tests, including 24-hour and longer tests where practical.

Do not invent CPU, RAM, or event-loss measurements.

---

# 18. PREMIUM MINIMALIST UI — APPROVED DESIGN

This section reflects the user's approved simplified dashboard.

## Design Philosophy

NetWatch must feel like an expensive, professionally designed enterprise intelligence platform.

Visual inspiration:

- **Linear:** Sidebar, navigation, typography, spacing.
- **Vercel:** Dark technical surfaces, subtle borders, compact tables.
- **Raycast:** Search experience, keyboard-first interactions, premium polish.

Use the references for inspiration, not direct cloning.

### Core principle

**Show essential information first. Reveal technical complexity only when requested.**

Avoid cluttered dashboards.

## Color Palette

Starting values:

- Background: `#0D0F12`
- Sidebar: `#14161B`
- Panel Surface: `#1B1E24`
- Border: `#292D35`
- Accent: `#8275E8`

Use subtle tonal layering rather than large gradients.

## Typography

- Geist Sans for the primary UI.
- Geist Mono for IPs, ports, hashes, and timestamps.

Use appropriate font licenses and WPF resource packaging.

## Dashboard Structure

The default Overview must be simple and visually balanced.

### Sidebar

Compact sidebar with primary navigation:

- Overview
- Connections
- Threats
- Analytics
- Processes

Settings should remain easily accessible.

Other modules may be placed under secondary navigation.

Use consistent monochrome Lucide-style icons.

### Top Bar

One compact top bar containing:

- Global Search.
- Keyboard shortcut indicator.
- Appropriate window controls.

### Overview Header

Title: **Overview**

Subtitle: *Real-time network activity and security posture.*

Small time-range filter.

### Exactly Three KPI Cards

1. Active Connections.
2. Unique External IPs.
3. Threat Alerts.

No additional KPI cards on the default Overview.

### Main Analytics Section

Two-column layout.

**Left:** One Network Activity chart.

Use a restrained violet line, subtle fill, minimal grid lines, and useful time labels.

**Right:** One compact System Health panel.

Include:

- Network Monitoring.
- Threat Intelligence.
- Process Tracking.
- Data Collection.

### Recent Connections

One wide table below the main analytics section.

Columns:

- Time
- Process
- Remote IP
- Domain
- Provider
- Risk

Keep the table readable and information-dense.

Clicking a row opens a refined details panel.

### Progressive Disclosure

Advanced technical details belong in dedicated pages.

Do not place every feature on the Overview.

Dedicated pages must include:

- Live Connections.
- DNS Activity.
- Threat Intelligence.
- Process Investigation.
- Security Alerts.
- History.
- Reports.
- Managed Firewall Rules.
- Settings.

## Visual Restrictions

Avoid:

- Neon cybersecurity themes.
- Excessive gradients.
- Glassmorphism.
- Glowing panels.
- Oversized headings.
- Too many charts.
- Donut charts on Overview.
- Redundant Quick Actions panels.
- Crowded right-side activity feeds.
- Unnecessary cards.
- Excessive rounded corners.
- Decorative clutter.
- Inconsistent spacing.

## WPF Quality

Implement:

- Reusable ResourceDictionary design tokens.
- MVVM.
- High-DPI support.
- Virtualized data tables.
- Keyboard navigation.
- Accessible contrast.
- Consistent focus states.
- Responsive window resizing.
- Subtle transitions.
- Polished empty, loading, error, and success states.

Review all application screens at 100%, 150%, and 200% scaling.

**The final result must closely follow the approved simplified NetWatch dashboard rather than an overcrowded cybersecurity dashboard.**

---

# 19. Reporting

Support:

- CSV.
- JSON.
- PDF.

Filters:

- Date range.
- Process.
- Remote IP.
- Domain.
- Risk level.

Reports must contain real stored data.

Include:

- Summary.
- Time range.
- Connection counts.
- Unique remote IPs.
- Relevant DNS activity.
- Threat findings.
- Process information.
- Provider ownership evidence.
- Collection gaps and limitations.

Prevent CSV formula injection.

Sanitize untrusted content and support redaction of sensitive fields.

Never include API keys.

---

# 20. Manual Upgrade and Automatic Rollback

Application updates must always be initiated manually.

No automatic version checking or downloading.

### Safe Upgrade

When a user supplies a new executable:

1. Validate the new executable and applicable release integrity information.
2. Prepare the upgrade.
3. Back up the previous executable and database.
4. Stop the Windows Service safely.
5. Replace the executable through an appropriate helper/update process.
6. Apply validated schema migrations.
7. Restart the Windows Service.
8. Verify service and collector health.
9. Confirm success.

### Failure Recovery

If verification fails:

- Attempt to restore the previous executable.
- Restore a compatible database state if needed.
- Preserve historical data.
- Report rollback success or failure.
- Provide manual recovery instructions when necessary.

Do not assume that database migration rollback is always automatic or safe.

Test failed upgrades deliberately.

---

# 21. Code Signing and Distribution

Development builds may be unsigned.

Public production releases should be Authenticode-signed with a trusted certificate.

Protect signing keys.

Provide SHA256 checksums.

A valid signature does not guarantee that SmartScreen will suppress all warnings.

Use self-contained, single-file win-x64 publishing.

Store all persistent data outside the EXE.

Keep installation and upgrade procedures documented and reversible.

---

# 22. Automated Testing

Implement comprehensive testing.

### Unit Tests

- Process identity.
- PID reuse.
- DNS correlation.
- Risk classification.
- IP provider verification.
- Cache logic.
- Input validation.
- CSV sanitization.

### Integration Tests

- ETW event processing.
- TCP/UDP snapshot reconciliation.
- SQLite WAL.
- Named Pipes.
- Service/UI synchronization.
- API provider failures.
- Offline recovery.
- Privilege enforcement.

### Security Tests

- Unauthorized Named Pipe access.
- Malformed messages.
- Remote pipe access attempts.
- Unsafe firewall requests.
- Secrets in logs.
- DNS/domain data escaping to external APIs.
- Path and installation ACLs.
- Dependency vulnerabilities.

### Reliability Tests

- Service crashes.
- Failed ETW sessions.
- Database corruption.
- High traffic.
- Sleep/resume.
- Internet disconnection.
- Invalid API responses.
- Upgrade failure.
- Rollback failure.

### Performance Tests

Measure actual:

- CPU utilization.
- Memory consumption.
- Queue depth.
- Event loss.
- Database performance.
- UI responsiveness.

Tests requiring administrator rights must run on a suitable Windows test environment.

Never mark unexecuted tests as passed.

---

# 23. GitHub Actions CI/CD

Configure a professional Windows CI pipeline.

Pipeline:

1. Restore locked dependencies.
2. Build the .NET solution.
3. Run unit tests.
4. Run compatible integration tests.
5. Run analyzers and formatting checks.
6. Scan dependencies.
7. Run appropriate security analysis.
8. Publish self-contained single-file EXE.
9. Verify expected artifacts.
10. Sign official release builds when a certificate is available.
11. Generate checksums.
12. Upload build artifacts.

Use separate Windows environments for elevated service, ETW, and firewall tests where required.

Do not expose secrets in logs or artifacts.

Keep local network history and packet/event captures out of the repository.

---

# 24. Required Repository Structure

Create a maintainable project structure.

Example:

NetWatch/

- `AGENTS.md`
- `docs/`
  - `MASTER_PROMPT_V3.md`
  - `ARCHITECTURE.md`
  - `DECISIONS.md`
  - `THREAT_MODEL.md`
  - `TEST_MATRIX.md`
  - `RELEASE_CHECKLIST.md`
- `src/`
  - `NetWatch.App/`
  - `NetWatch.Service/`
  - `NetWatch.Core/`
  - `NetWatch.Infrastructure/`
  - `NetWatch.Contracts/`
- `tests/`
  - `NetWatch.UnitTests/`
  - `NetWatch.IntegrationTests/`
  - `NetWatch.SecurityTests/`
- `.github/workflows/`
- `.agents/skills/`

The project layout may use multiple build assemblies or projects, but the final distribution must retain the approved single-executable deployment model.

### AGENTS.md

Create repository-wide rules covering:

- Architecture.
- Coding conventions.
- Security requirements.
- Testing discipline.
- Documentation.
- Phase gates.
- Deployment constraints.
- Forbidden shortcuts.

### Recommended Custom Skills

Create or adapt:

1. Windows ETW & Networking.
2. Secure .NET Windows Services.
3. Premium WPF Design System.
4. Testing, Reliability & Release Engineering.

Review existing open-source skill collections before adapting them.

Third-party skills must not override the master specification or security requirements.

---

# 25. Delivery Phases

Before implementation, provide:

- Architecture.
- Module responsibilities.
- Data contracts.
- Database schema.
- Threading model.
- Service lifecycle.
- IPC security design.
- Threat model.
- Known technical limitations.
- Implementation sequence.
- Testing plan.

Wait for approval before coding.

### Phase 1 — Architecture and Feasibility

Create the solution structure and validate risky technical assumptions.

Focus on ETW, DNS Client events, Windows Service behavior, IPC, and single-file deployment.

### Phase 2 — Core Collector

Implement real ETW collection, snapshots, ProcessKey, and local DNS monitoring.

### Phase 3 — Persistence and IPC

Implement SQLite, queues, secure Named Pipes, and live synchronization.

### Phase 4 — Threat Intelligence

Implement the three IP reputation providers, caching, quotas, privacy controls, offline queue, and provider verification.

### Phase 5 — Premium Desktop UI

Implement the approved simplified dashboard and all supporting pages.

### Phase 6 — Security Features and Reporting

Implement alerts, manual firewall rules, history settings, and reports.

### Phase 7 — Reliability and Security Validation

Run performance, recovery, permission, privacy, and security tests.

Complete a final security audit before public release.

### Phase 8 — Release Engineering

Configure CI/CD, single-file publishing, signing, manual upgrade, automatic rollback, and uninstall/repair workflows.

At each phase gate report:

- Actual build result.
- Actual tests executed.
- Test counts and failures.
- Performance measurements if applicable.
- Known limitations.
- Unresolved issues.

Do not advance to the next phase without user approval.

---

# 26. Final Acceptance Criteria

NetWatch is acceptable only when:

1. It collects real Windows network events.
2. It accurately displays observable remote IPs and ports.
3. Its process attribution handles PID reuse.
4. DNS history stays local.
5. It does not send captured domain indicators to external services.
6. Its three threat intelligence providers return genuine public-IP results.
7. API limits and provider consent are respected.
8. Offline monitoring continues.
9. Pending public-IP checks recover appropriately.
10. Provider verification relies on credible evidence.
11. Verification is not confused with safety.
12. Local history persists.
13. Private access controls work.
14. Named Pipe authorization is enforced.
15. Windows Service operates independently of UI.
16. The collector detects and reports failures.
17. Configurable alerts work correctly.
18. Firewall blocks are manual and reversible.
19. Reports contain genuine data.
20. The UI matches the approved minimalist design.
21. CPU/RAM usage and responsiveness have been measured.
22. The secure single-file executable works on Windows 11.
23. Manual upgrade and rollback are validated.
24. Appropriate security and privacy tests pass.
25. Known limitations are documented honestly.

---

# 27. Final Instructions

Do not build a superficial prototype.

Do not create a dashboard with fabricated network data.

Do not claim full packet or HTTPS visibility.

Do not compromise service security to simplify installation.

Do not send collected DNS history or domain names outside the user's machine.

Do not confuse provider ownership with safety.

Do not claim a feature works without executing appropriate tests.

Prefer stable Windows-native solutions and maintainable .NET architecture.

**The intended result is a secure, accurate, reliable, optimized, premium-quality Windows network intelligence application.**

Start by reviewing the architecture and preparing the repository development plan. Do not begin full implementation until the user approves the plan.
