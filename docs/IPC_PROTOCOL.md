# NetWatch Named Pipe protocol — design v1

Status: target contracts and limits. Implemented foundations are bounded frame reads, strict envelope validation, local-only pipe factory and actual impersonated-token authorization. No running request dispatcher, subscription server or trusted SCM-backed client verification exists yet; most contracts below remain planned. Component results are in DELIVERY_PROGRESS.md.

## Transport and peer identity

Use two product-branded local endpoints, data and admin, with explicit protected DACLs, a single trusted first server instance, remote/network rejection and minimal client rights. Authenticate actual client tokens. Data policy: installing SID or a locally authenticated elevated administrator; administrative policy: an elevated administrator token, with no client-provided role bypass. Non-elevated installing-user UI remains able to monitor/search.

The client must verify the server against the SCM-registered running process, protected installed image and expected service identity before secret-bearing requests. A PID/image-name string alone is insufficient, and PID races/pipe squatting are Phase 1 tests. Bind the verification to the connected peer and fail closed on identity changes/errors. Do not trust a user-writable configuration file for service/owner identity.

Capture and revert impersonation in a tight synchronous scope; never await while impersonating. Evaluate identities using the real token, including UAC filtered-token behavior. Do not grant client pipe-instance creation by using overly broad generic rights. Rate limits apply even to authorized clients.

## Framing and bounds (proposed initial values)

Each frame is unsigned 32-bit little-endian payload length followed by UTF-8 System.Text.Json. Validate length before allocation, then JSON depth/field sizes and known command enum. Proposed maximum is 1 MiB/frame, depth 32, 5-second handshake timeout, 15-second ordinary request deadline, 20 requests/second/client, 4 concurrent requests/client, at most 8 data sessions and 2 admin sessions. Large queries/reports use bounded pages/chunks. Long-running local operations have explicit status/cancellation rather than unlimited frame/time allowance.

Envelope fields: protocol major/minor, message kind, request UUID, per-session frame sequence, optional database epoch/change cursor, and typed payload. Responses correlate by request UUID. Unknown major versions fail with a typed compatibility error; never enable arbitrary type names or BinaryFormatter.

The first handshake negotiates version/capabilities and returns service/database identity, health, limits and current cursor, after authorization. Sensitive histories and key material are never returned before peer validation. No client may request raw SQL or arbitrary command execution.

## Operation contracts

| Request | Input shape | Result | Authorization |
| --- | --- | --- | --- |
| GetStatus / GetHealth | No captured data | Component states, counters, versions | Data reader |
| GetOverview | TimeRangeUtc, supported metric interval | Three KPI values with definitions/coverage, chart buckets, health, recent rows, snapshot cursor | Data reader |
| QueryConnections / Dns / Processes / Alerts / History | Typed filters, seek cursor, bounded page size | Local display records + next cursor, evidence/gaps | Data reader |
| SubscribeChanges | epoch + afterSequence | Ordered committed changes or ResetRequired | Data reader |
| RequestIpAnalysis | Validated public IP, provider selection | Pending/shared job status; no automatic consent grant | Data reader with matching current consent |
| GetProviderSettings | Provider enum | Configured bool, consent/status/quota metadata, never a key | Data reader |
| SetProviderKey / RemoveProviderKey | Provider enum and new key only on replacement | Configured/status metadata | Elevated admin; payload excluded from logging |
| SetProviderConsent | Provider/purpose + desired state + expected revision | New revision; revoke/cancel summary | Elevated admin proposal |
| TestProviderConnection | Provider enum; explicit authorized test indicator only if needed | Status, bounded safe error code | Appropriate consent, no domain or stored-key result |
| ChangeHistorySettings / ClearHistory | Typed settings or confirmed scope + revision | Operation status / new database cursor | Elevated admin proposal; clear requires deliberate confirmation |
| BlockIp / UnblockIp / RemoveOwnedRules | IP, explicit direction/protocol/scope, confirmation/request UUID | Actual rule readback/state or policy-interference result | Elevated admin |
| QueryOwnedRules | Bounded filter | Tracked actual/local rule differences | Data reader |
| PrepareReport | Local typed filters and redaction options | Consistent bounded data batches + gaps/watermark | Data reader; UI writes its local file |
| AcknowledgeAlert / RegisterNotificationDelivery | Alert ID + version/fingerprint | Ack/delivery state | Authorized installing-user session |
| Deployment lifecycle commands | Parsed trusted CLI role / operation state | Typed progress/result | Verified elevated deployment path, not arbitrary pipe subprocess input |

This split is a proposed builder decision, not a V3 requirement that normal browsing becomes elevated. Freeze the privileged settings/consent policy at the architecture approval. The installing user can explicitly request elevated changes through UAC. Owner identity is provisioned by the trusted installer flow, distinguishing initiating user from an administrator credential supplied by a different user.

The user can type a new API key; the protocol never offers a GetPlaintextKey operation. Error messages never echo key values, domain history, command-line arguments or whole request bodies.

## Streaming, retries and errors

Database cursor and frame sequence have distinct purposes. Persist changes atomically, replay after the snapshot watermark, and request reset on pruned/old epochs. Slow clients are disconnected without blocking capture.

Mutating requests carry operation UUIDs and expected configuration revisions; idempotent dedup prevents reconnect from creating duplicate firewall rules or repeated destructive operations. A transport timeout does not imply a mutation failed; query its recorded status before retrying.

Typed errors include Unauthorized, ElevationRequired, InvalidInput, UnsupportedVersion, RateLimited, StaleRevision, ResetRequired, StorageUnavailable and ComponentDegraded. Errors are bounded with safe reason codes; detailed local diagnostics use sanitized context.

Nothing is exposed through localhost HTTP or a listening TCP/UDP port. Both named endpoints remain local-only.
