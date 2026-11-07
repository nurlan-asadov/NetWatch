# NetWatch local data model — proposed V3 schema

Status: target normalized product design, not a completed service schema. HistoryStore currently implements only observation facts/change cursor/WAL/paging/incremental backup; PendingLookupQueue uses a separate service-private database for versioned consent/jobs/leases/cooldowns/credential generations. Synthetic temporary SQLite integration tests ran, but no production service database/ACL exists. The full schema below remains planned. Both databases must eventually participate in coordinated upgrade backup/restore. Domain-bearing tables and their joins are local-only and never provider request models.

## Types and invariants

- ProcessKey = (Pid: int32, CreationTimeFileTimeUtc: int64), unique for an observed lifetime. Missing creation time is unknown; do not substitute observation time or zero.
- Addresses are canonical binary plus address-family discriminator. Ports use 0..65535; unavailable remote endpoints remain null.
- Persist UTC times as integer microseconds since Unix epoch, except the explicit native FILETIME ProcessKey field. Use monotonic elapsed time for same-session durations; record time discontinuities instead of deriving negative durations from wall-clock changes.
- Use stable IDs for observations/connections and a separately monotonic committed change sequence. Null values are unknown, not zero/false evidence.
- Enforce foreign keys, unique job/cache keys, bounded strings/payloads and prepared SQL parameters. Do not deserialize executable/object-polymorphic content from stored data.
- Persist minimal provider facts and source references; avoid unbounded raw replies. Stored external text remains untrusted.

## Logical schema

| Table | Important columns / keys | Index / retention intent |
| --- | --- | --- |
| SchemaMigrations | Version PK, applied_utc, checksum | Versioned forward migrations and compatible backup metadata |
| DatabaseIdentity | Singleton PK, epoch UUID, created_utc | Epoch changes after restore/reset that invalidates cursors |
| ProcessInstances | Id PK, pid, creation_filetime_utc, name, image_path, parent_process_id nullable, command_line nullable, sha256 nullable, signature_status, publisher | UNIQUE(pid, creation_filetime_utc); time/name lookups |
| ProcessServices | ProcessId FK, service_name | Composite unique pair; tied to observed process lifetime |
| Connections | Id PK, process_id nullable FK, observed_pid nullable, local/remote family+bytes+ports, protocol, state, direction, adapter_id nullable, first/last_utc, duration/confidence, rx/tx nullable | (last_utc,Id), (process_id,last_utc,Id), (remote_family,remote_bytes,last_utc,Id); seek paging |
| ConnectionEvidence | Id PK, connection_id FK, source, session_id, event_version, event_utc, received_utc, observation_kind | Provenance/quality; aggregate events rather than persist packets |
| DnsEvents | Id PK, process_id nullable FK, observed_pid, query_name, query_type, queried_utc, result/status, source | (queried_utc,Id), (process_id,queried_utc); local normalized-name search |
| DnsAnswers | DnsEventId FK, ordinal, family, address_bytes, ttl nullable | Composite key; only local DNS correlation |
| DnsAssociations | ConnectionId FK, DnsEventId FK, confidence, reason, correlated_utc | Explicit many-to-many evidence; no timestamp-only Confirmed |
| ProviderConsent | Provider/purpose PK, enabled, revision, updated_utc | Dispatch authorization, separate IP ownership lookup consent |
| ProviderCredentials | Provider PK, protected_blob, updated_utc, scope/version | No plaintext; service-only store; no UI export/read contract |
| PendingLookups | Provider + canonical IP UNIQUE, priority, state, consent_revision, created_utc, expires_utc, next_attempt_utc, attempt_count, lease_until_utc | (provider,state,next_attempt_utc,priority); finite queue, expiring crash leases |
| ReputationResults | Provider + canonical IP PK, status, checked_utc, expires_utc, source-specific findings/evidence version | Cache expiry index; no combined reputation percentage |
| OwnershipDatasets | Id PK, operator/source URI, published_version, fetched_utc, expires_utc, content_hash, validity | Authoritative metadata provenance, validation and bounded local ranges |
| OwnershipRanges | DatasetId FK, family, network_bytes, prefix_length | Canonical CIDR lookup; handle overlaps deterministically |
| OwnershipEvidence | Canonical IP + evidence-source key, operator, evidence_tier, matched_range_id nullable, verified_utc, expires_utc | Keep tier/freshness separate from threat status |
| SecurityAlerts | Id PK, connection/IP/process refs nullable, severity, state, rule_id/version, evidence, first/last_utc, dedup_key, acknowledged | Dedup key/time index; history survives UI exit |
| NotificationDeliveries | AlertId FK, target_user_sid, delivery state/time, fingerprint | Reconnect doesn't repeatedly toast unchanged alerts; no toast from service |
| ComponentHealth | Component PK, state, last_success_utc, counts, reason_code | Bounded current state; no domain-bearing exception dump |
| MonitoringGaps | Id PK, component/source, start/end_utc, cause, lost_count nullable, confidence | Time index; unknown loss count remains unknown |
| ManagedFirewallRules | Id PK, owned rule GUID/name, IP/scope/direction, requested/enforced states, requester SID, changed_utc | Track external modification; no deletion of unrelated rules |
| Settings | Name PK, typed value, revision | Retention, UI preferences, notification policy; no credentials |
| ChangeLog | Sequence INTEGER PK, epoch, entity_type/id, operation, committed_utc, bounded local payload/ref | Atomic with data changes; bounded replay; never HTTP DTOs |
| UpgradeJournal | OperationId PK, stage, binary/schema versions, verified backup references, result, timestamps | Crash recovery; paths constrained to installer-owned staging |
| PrivilegedAudit | Id PK, actor SID, operation code, target IP/rule ID, outcome, UTC | Local bounded audit; exclude keys/domain/command-line payloads |

This is the schema shape for review. Exact SQL types, constraints and migration IDs are implemented and tested within Phase 3, with the minimum feasibility schema confined to Phase 1 tests. Avoid storing duplicate massive materialized history merely to drive the UI.

## Transaction and stream semantics

A writer transaction updates entities and ChangeLog together; notifications publish after commit. A data snapshot reports a consistent high-water cursor. Subsequent subscription returns committed changes after that cursor. For a race between snapshot creation and subscription, the durable ChangeLog bridges the interval.

If the requested sequence was retained, replay it before live delivery without reordering. If it was pruned, the epoch changed, or a client overflows, return ResetRequired and a fresh snapshot. Frame numbers alone cannot recover missed history. Change replay is bounded; propose a 24-hour or 100,000-entry maximum, whichever reaches its limit first. Retention and current-state recovery must not depend on keeping the complete event stream.

The queue leases one IP/provider job at a time, shares in-flight work, and persists retry state. Service crash expires the lease; TTL/capacity still apply. In the worker, current consent is checked again before transport. Revocation removes pending jobs for that purpose. IP jobs contain no domains, connection objects, process paths or command lines.

## Retention, history controls and recovery

Proposed review defaults: Automatic Cleanup enabled, Keep History 30 days, Maximum Storage target 1 GiB for history DB/WAL/SHM, with separate finite log/backup limits and total usage visible. Validate physical headroom and WAL/checkpoint behavior before freezing these defaults; the V3 does not prescribe numeric values. Pending jobs retain their independently bounded 7-day maximum and cannot grow history without limit.

Cleanup uses bounded transactions with checkpoints and vacuum/compaction only when appropriate. Under low disk space, prioritize retention/health reporting and preserve recoverable files; record monitoring gaps if storage cannot continue. A numeric storage setting cannot promise uninterrupted capture on a full disk.

Clear History is an authorized explicit destructive operation: explain its scope, stop/cancel affected pending analysis, remove relevant local history/search/alert data, and reset cursor state. Keep configured credentials and managed firewall rules unless their separate explicit removal is requested. Distinguish logical cleanup from forensic secure erasure; WAL/backups and storage media behavior prevent an unconditional erasure guarantee.

Use SQLite-consistent backup rather than a live main-file copy. Before migration/upgrade check space for the candidate, backup, temporary WAL and rollback pair. Validate backup manifest and integrity; compatible binary/schema pairs move together. Corrupt files are preserved under protected quarantine, never silently discarded.

Reports run from a consistent service-side read snapshot with a watermark and bounded result batches. The UI formats local files using its own user token; the service is not an arbitrary export-path writer.
