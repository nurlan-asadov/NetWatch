---
name: windows-security
description: Design or review NetWatch local service authorization, Named Pipes, private storage, public-IP-only egress, native extraction, firewall commands, and Windows release trust boundaries.
---

# NetWatch Windows security boundaries

Read AGENTS.md, docs/DECISIONS.md and docs/THREAT_MODEL.md. Preserve the user's approval gate and later formal-audit phase. Use this skill for the boundary under discussion rather than launching a full audit for every edit.

## Trace the operation and identity

For the requested change, follow input through validation, caller identity, authorization, privileged action, storage, error handling and logs. Identify the actual service/client tokens and installer-user SID; treat an identity supplied in a request as untrusted. Verify installing-user and authorized-administrator policy in pipe access and per-operation authorization, including local-only restrictions.

Include DB/WAL/SHM, persistent queue, configuration, logs, secrets and backups in the storage boundary. Consider inherited permissions and access after install/update/restore. Keep history-reading authorization separate from write access to service executables and extracted native dependencies; permission to view history must not imply permission to replace privileged code. Do not claim secrecy against a fully privileged hostile administrator.

## Egress privacy

Build outbound requests from a separate canonical public-IP-only type. Do not pass domain-bearing connection/history records to a serializer, provider adapter, remote error collector or agent tool. Observed domains, URLs containing them and domain hashes must never leave the device through any application or development egress path. Exclude process metadata and raw traces from external reputation submissions. Validate destination allowlists, redirects, response sizes and error/retry paths. Use synthetic canaries and fake transports for tests. Keep actual history out of remote prompts, issues and CI artifacts.

The persistent pending queue needs a finite capacity and lifetime, deduplication, retry limits/backoff, quota handling and dispatch checks for current consent. Define revocation and in-flight behavior before implementing it. Reputation alone never initiates a firewall block.

## Privileged file and command paths

Evaluate extraction ACLs/ownership, parent directories, reparse points, pre-created files and dependency search paths before privileged native loading. A secure directory created after runtime extraction may be too late. Verify the actual artifact startup order rather than relying on a configured path.

Constrain firewall commands to authenticated deliberate user actions and track rule ownership/scope for undo. Manual upgrades require a consistent SQLite backup and compatible rollback pair; validate candidate integrity and public-release signatures separately from unsigned development behavior.

## Upstream review compatibility

Installed Trail of Bits skills are referenceable by name: `differential-review`, `spec-to-code-compliance`, `agentic-actions-auditor`. Read the relevant skill and required references when an audit is requested. The last focuses on AI integrations in GitHub Actions; combine a general workflow review when the task is broader.

Some upstream skills expect Claude plugin slash commands or named agents absent in a manual Codex skill installation. See docs/SKILLS.md. Do not claim such a command ran. For a requested spec-compliance review in Work, use available native delegation to assign independently checkable requirements, trace enforcement/callees/callers with file-line evidence, independently challenge potential divergences, and report implemented/partial/contradicted/stronger-than-spec/absent/undecidable. Read the upstream resources for verdict/rubric semantics. Preserve search evidence for absences and list unchecked/unverified requirements. Label this a native adaptation, not an execution of the upstream plugin workflow. Without independent review, report that limitation rather than inventing it.

Finish with findings tied to the affected boundary, observed evidence, practical consequence and a scoped verification step. Mark Windows checks unrun until exercised in the required environment.
