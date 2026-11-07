---
name: windows-etw
description: Design, implement, or diagnose NetWatch Windows ETW capture, TCP/UDP snapshots, process and DNS correlation, native interop, and Windows Service lifecycle with real Windows evidence.
---

# Windows ETW and Service Engineering

Read the project's AGENTS.md and architecture/test matrix for requirements and the implementation gate. Keep this skill focused on collection and lifecycle rather than UI or reputation logic.

## Establish the environment and coverage

Record the target Windows 11 build/architecture, .NET 10 SDK, process elevation and proposed service identity. Discover provider GUIDs, keywords, event versions and payloads from the target machine or authoritative Microsoft documentation. Distinguish verified schema from assumptions; do not invent event IDs or assume an installed SDK implies ETW privileges.

For each required observation, specify its source, timestamps, identity key, availability and failure behavior. Combine ETW with IPv4/IPv6 TCP/UDP snapshots without claiming snapshots provide every short connection, a remote peer for every UDP endpoint, or byte counters they do not contain. Expose lost events and degraded capture in System Health.

## Correlation and collection

- Use process lifetime identity (PID with observed start identity/time) and handle PID reuse, exit/start races and inaccessible process metadata. Record when ownership is unknown.
- Treat DNS-to-connection matching as evidence with time/provenance and confidence. Shared IPs, caching, aliases and missing/encrypted observations can be ambiguous. Never imply full domain visibility or exact attribution from an IP match alone.
- Keep observed DNS/domain data local. Use synthetic event fixtures for CI and external tools. Do not trigger reverse-DNS enrichment or upload traces/history as a debugging shortcut.
- Bound buffers and queues, batch persistence, propagate cancellation and measure overhead/loss. Define overflow behavior and counters; avoid unbounded per-event tasks or UI dispatches.
- Validate native layouts for each target architecture; handle buffer-size races, return codes, ownership and lifetimes explicitly. Prefer safe handles and document unavoidable unsafe sections.

## Service lifecycle and proof

Plan install/start/stop/restart, ETW session naming/ownership, crash cleanup, sleep/resume and snapshot reconciliation. Avoid stopping someone else's ETW session. Validate privileges before choosing a service identity rather than assuming LocalSystem is required or a lower-privilege account will work.

Use deterministic synthetic tests for parsing, correlation and ordering. Run ETW/session/service behavior in a real elevated Windows 11 environment after implementation is authorized. Record OS/build, identity/elevation, provider configuration, test traffic, loss counters and outcomes. A CI build or simulated replay is not evidence that capture worked on Windows.

Useful authoritative starting points, to consult for the actual API/provider in use:

- https://learn.microsoft.com/windows/win32/etw/event-tracing-portal
- https://learn.microsoft.com/windows/win32/api/iphlpapi/nf-iphlpapi-getextendedtcptable
- https://learn.microsoft.com/windows/win32/api/iphlpapi/nf-iphlpapi-getextendedudptable
- https://learn.microsoft.com/dotnet/core/extensions/windows-service

Use installed Microsoft `csharp-expert`, `msbuild`, `dotnet-trace-collect`, and performance skills when their narrower task applies. Do not collect a trace from the user's actual machine solely to validate skill installation.
