# NetWatch threat model — design draft

This is an initial design record, not a completed security audit. The complete supplied V3 is now authoritative; review this draft with ARCHITECTURE.md, DATA_MODEL.md, IPC_PROTOCOL.md and future implementation evidence.

Approved packaging amendment: DEPLOYMENT_LAYOUT.md selects one native setup EXE plus a protected stock self-contained folder payload. Existing extraction controls now cover native setup staging; installed startup must additionally reject unsafe runtime hooks/profilers/probing and protect every payload/parent path before privileged loading. Protecting only NetWatch.exe is insufficient. Upgrade/rollback must preserve the complete compatible directory and consistent DB pair. Standard-token folder loading is evidence of layout behavior only, not ACL or elevated trust.

## Assets and trust boundaries

Protect observed DNS/domain history, connection/process history, provider keys, private queue/cache data, privileged service commands, firewall rules, installed/extracted binaries and backup integrity. Boundaries include OS event payloads into capture, client processes into the service pipe, storage and native-loading paths, remote provider responses, installers/upgrades, and CI/release credentials.

Consider an unauthorized local standard user, an authorized client supplying malformed input, a malicious or unavailable provider response, compromised dependencies/actions, and a user-writable path presented to privileged code. Define the authorized administrator policy explicitly. Administrators with OS-level control cannot be meaningfully excluded by a UI/pipe ACL alone; do not promise protection from a fully compromised administrator or kernel.

## Required controls and review questions

- Enforce installing-user/authorized-administrator access on pipe operations and all sensitive files. Test real tokens, multiple logon sessions, denied identities, backup/WAL ACLs and upgrade behavior.
- Reject malformed, oversized, stale or unauthorized IPC commands. Keep privileged operations narrow; do not offer arbitrary executable paths, command strings, file writes or raw SQL over IPC.
- Dispatch only validated eligible public IPs after consent. Keep captured domains, process data and connection history out of provider requests, exception reports, remote logging, tool prompts and CI artifacts. Bound and validate provider responses and retries; prevent redirects from widening disclosure.
- Protect native extraction before dependency loading. Evaluate path ownership, inherited ACLs, reparse points, DLL search order, pre-created files, concurrent launch and version transitions with the actual publish artifact.
- Store secrets using a mechanism compatible with the chosen service identity and access policy; decide the mechanism during design. Redact authentication data and keep diagnostic artifacts local unless specifically authorized and scrubbed.
- Create firewall rules only for deliberate authenticated requests, with clear direction/protocol/IP scope and tracked ownership. Remove only NetWatch-owned rules when requested; provide an undo path.
- Use a consistent backup/migration protocol with a compatible rollback binary/schema pair. Validate integrity and interrupted transitions. Treat unsigned development builds distinctly from signed public artifacts.
- Audit CI permissions, action revisions, untrusted PR content, release credentials and artifact provenance. Do not claim `agentic-actions-auditor` replaces a general GitHub Actions audit; it focuses on AI-agent integrations.

## Evidence still required

No service, IPC, ETW, firewall, installation, signing, extraction, upgrade or security integration test was run during this setup. See `TEST_MATRIX.md` for planned checks. Formal final audit remains a later project phase.

## V3 design review additions

- The service alone opens the DB, including readers. Installing-user history permission is a pipe operation, not a DB/WAL/SHM filesystem read grant. API credential ciphertext is service-only and not part of user history/report responses.
- Standard-token UI access and elevated administrative commands are separate proposed policies. Provision the installing SID from the trusted initiating-user flow even when UAC uses another administrator's credentials.
- Authenticate the pipe server before a key-bearing request; challenge pipe squatting, broad create-instance rights, PID races and impersonation failure. Bind checks to real connected peers.
- Machine-scope DPAPI requires restricted ciphertext ACLs; UI cannot retrieve plaintext. Test secret replacement, service restart, backup/restore and log/report exclusions.
- Native extraction precedes managed entry. Validate inherited bundle/TEMP environment, first elevation, SCM launches and upgrade helpers. Do not mark a managed path check as pre-runtime protection. Phase 1 blocks if the required route is unsafe.
- A bounded persistent queue contains public IP/provider/job metadata only. Check versioned consent at enqueue/send, bound retries/leases/expiry and prevent new dispatch after accepted revocation. Already transmitted requests cannot be recalled.
- Persist change cursors atomically and reset after pruning/restore; a forged or stale cursor cannot bypass authorization or select arbitrary history/SQL.
- Export reports as local user files with formula/markup sanitization and redaction. No automatic upload or domain checks; warn about sync-managed destinations without promising control of other software.
- Upgrade ordering quiesces writers and uses a consistent backup; protected helpers cannot accept arbitrary executable/path/SQL commands. A failed rollback remains a reported failure with preserved recovery files.
- Current environment is Windows 11 x64 but not elevated; no SDK reported. No application build, provider lookup or privileged test has run. Final audit remains Phase 7.
