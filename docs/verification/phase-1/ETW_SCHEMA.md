# Windows DNS provider metadata — initial observation

Date: 2026-11-07. Machine: Windows 11 Pro build 26300 x64. Current token: not elevated.

Read-only command: Get-WinEvent -ListProvider Microsoft-Windows-DNS-Client.

Observed provider: Microsoft-Windows-DNS-Client.
Observed GUID: 1c95126e-7eea-49a9-a3fe-a378b03ddb4d.
Manifest event/version entries reported by the OS: 147.

Examples actually present: 3006/v0, 3008/v0, 3010/v0, 3010/v1, 3011/v0, 3011/v1, 3011/v2, 3020/v0, 3020/v1, 3020/v2.

These are installed provider manifest identifiers, not captured event instances or verified live payloads. No event log/history was queried and no DNS ETW session or synthetic traffic capture was started. Event payloads, PID correlation, keywords/session privileges and real emitted coverage remain NOT VERIFIED until controlled elevated Windows testing. Do not infer a complete capture schema from this inventory.
