# Protected native startup — proposed Phase 1 extension

Status: bounded investigation approved by the user's "davam et hamsin" on 2026-11-07; bootstrap not implemented. Investigation results and the newly identified architecture choice are in NATIVE_STARTUP_FINDINGS.md. This remains Phase 1, not advancement to Phase 2.

Subsequently superseded for implementation by approved route B in `../../DEPLOYMENT_LAYOUT.md`: one native setup download and a protected stock self-contained installed payload. The same-single-file-host proposal below is historical; its security objectives still apply to the setup and installed launch boundary.

## Evidence and current limit

The actual self-contained Windows x64 artifact contains one NetWatch.exe and runs WPF rendering plus SQLite in-memory queries under an ordinary Windows token. The standard host loads WPF/SQLite native modules from a caller-supplied DOTNET_BUNDLE_EXTRACT_BASE_DIR; the default launch used the user's TEMP/.net/NetWatch cache. The characterization script checks the real module paths, not a mock.

This is **not** evidence of successful exploitation or successful elevated security. The current process is not elevated, so SCM/first-UAC/administrator cases have not run. It establishes why the default publish profile and a managed Main guard do not constitute the required protected startup design. Microsoft documents extraction preceding managed startup; path initialization only inside Main is too late.

The managed feasibility artifact refuses service/install/uninstall/upgrade/repair and any elevated token. This limits accidental feature use after managed entry but cannot secure native extraction that already happened. Do not install or elevate this artifact.

## Recommended extension: pre-managed bootstrap inside the same EXE

Add a small native Windows startup component before the .NET host's bundle-extraction/runtime initialization. All monitoring, service logic, storage, IPC and WPF remain C#/.NET 10. Keep one final NetWatch.exe; no separately installed launcher or runtime prerequisite.

Prototype the integration with the exact pinned .NET apphost/HostModel publishing pipeline, retain Microsoft source/license notices, and verify that the resulting artifact remains compatible with supported servicing. Do not patch arbitrary offsets in an already signed binary or assume a private SDK hook is a stable supported extension.

Required native-startup responsibilities:

1. Classify actual Windows token/elevation first; never derive privilege from arguments. Even an accidentally elevated desktop invocation takes the privileged-safe path before the managed guard rejects it.
2. For a normal user, use a separately owned per-user cache. For a privileged process, use a protected machine/service cache with a trusted owner and explicit DACL; the installing user's ordinary token must not be able to write it or change its permissions.
3. Validate/create privileged parent directories before runtime extraction, checking ownership, inherited ACLs and every path component. Refuse reparse points and hostile pre-created paths; use handle-based checks/creation to avoid check/use races. Failure exits before .NET loads.
4. Establish the trusted extraction root in the process environment before the host starts. Privileged startup must ignore unsafe inherited bundle/runtime loader overrides, startup hooks/profilers and user-writable dependency probing; document the exact allowed environment.
5. Restrict native dependency search and verify executable/package integrity for public releases. Separate explicit unsigned development builds from release policy; no runtime argument may disable production checks.
6. Cover first elevation from the user session, service startup/recovery, repair/uninstall, upgrade helper and rollback. No service registration points to a user-writable executable.
7. Keep diagnostics bounded and local, without keys or captured DNS/process history. No network or domain lookup is part of the bootstrap.

The choice adds a small native build/maintenance surface. Native Windows compiler/SDK tooling may be needed in development/CI, never on the end user's machine. Before installing any new system build tools, inspect what's already available and prefer the existing Windows build environment. If the apphost integration requires an unsupported fork or materially expands maintenance risk, return with the measured alternative rather than silently adopting it.

## Alternatives and tradeoffs

- A tightly controlled trusted OS launch mechanism could establish the protected environment before starting the unchanged standard apphost. It must cover direct elevated invocations and all helpers, not merely one shortcut or SCM path. It remains an alternative to test, not a verified workaround.
- A separate distributed launcher/service EXE changes the user's single-executable requirement and is not approved.
- Default extraction with a managed ACL fix after Main does not meet the requirement.

## Acceptance before continuing

- Actual native-first startup ordering demonstrated, including a deliberate failure that exits before managed entry/native payload loading.
- Hostile inherited variables, pre-created paths, junction/reparse cases, standard user and elevated/admin/service identities exercised on real Windows.
- Per-user and privileged caches remain separate; ordinary users cannot replace privileged code.
- Single-file self-contained WPF/SQLite behavior survives the protected route; final production signature/hash verified in the later release phase.
- No false claim that 32 foundation tests prove service/ETW/privileged integration.

Approval received: extend the current Phase 1 with this native-startup feasibility work and its tests. If it cannot satisfy these checks safely, stop Phase 1 with the evidence and options. Approval is not evidence that the acceptance checks passed.
