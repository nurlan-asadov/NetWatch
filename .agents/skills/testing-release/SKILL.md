---
name: testing-release
description: Plan and verify NetWatch .NET 10 tests, Windows integration evidence, measured performance, protected single-file packaging, manual upgrade and rollback, signing, and release readiness.
---

# NetWatch verification and release engineering

Read AGENTS.md, docs/TEST_MATRIX.md and docs/RELEASE_CHECKLIST.md. Respect the implementation gate. Setup validation may check skill files and references; it does not authorize service installation, firewall changes, provider calls, signing or publication.

## Choose meaningful evidence

Use Microsoft `platform-detection` and `run-tests` when selecting test commands: determine the actual test platform and SDK instead of guessing flags. Use build and diagnostic skills for their narrow task. Use Superpowers `test-driven-development`, `systematic-debugging` and `verification-before-completion` where applicable, preserving user scope and project decisions.

Separate pure parsing/correlation/queue tests, SQLite/transport contract tests, CI build checks, WPF inspection and real elevated Windows 11 integration. Record code/artifact revision, OS/build, architecture, elevation, scenario, outcome and limitations. Mark unsupported/unavailable environments explicitly; never convert a skip into a pass.

Use synthetic data for external tools and CI. Test egress through constructed requests and controlled canaries, including retries, failures, redirects and restored queues. Do not upload real DNS/history, dumps or traces as routine artifacts.

## Performance and recovery

Baseline idle, typical, burst and soak conditions with UI open/closed. Record CPU, memory, event-loss counters, disk growth, queue occupancy and UI latency against the same workload/configuration. Establish numeric budgets with the user using the full V2 requirements and measurements. Passing unit tests does not establish balanced performance.

Verify manual upgrade with quiesced writers, a consistent SQLite backup, binary/schema compatibility, interrupted replacement, failed migration/start, rollback and ACL/secret preservation. A live DB main-file copy alone is not a demonstrated WAL-safe backup. Run destructive recovery scenarios in a disposable environment.

## Artifact and release

Exercise the actual single-file artifact on a fresh target Windows environment. Verify native extraction location/ownership/ACLs before loading, hostile pre-created paths/reparse points, concurrency and the real service identity. Do not assume single-file means zero extraction or compatibility with trimming/AOT.

Development can be unsigned. Public candidates require Authenticode signing and verification of signature/trust/timestamp and final hash after signing. Keep signing secrets out of untrusted PR jobs, command output and artifacts; use protected release infrastructure selected during design. Do not install a signing certificate or publish a release as a side effect of a test request.

Complete the required final audit and release checklist with evidence. Report failures and unrun Windows checks alongside passed checks; claim readiness only for the verified scope.
