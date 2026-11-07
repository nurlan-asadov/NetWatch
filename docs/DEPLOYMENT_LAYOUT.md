# Deployment layout — approved route B

2026-11-07: the user delegated the A/B choice with "hansi daha uygundursa onunla". Builder selects the recommended B: one downloaded native setup EXE, stock self-contained .NET application files installed into protected Program Files. This supersedes only V3's strict single-installed-EXE/bundled-library packaging provisions; the original master file remains verbatim. All privacy, access, manual update, signing and phase-gate requirements remain.

## Design and tradeoff

- Deliver one setup executable (working name `NetWatchSetup.exe`); the installed application entry remains `NetWatch.exe`. Setup must not require an installed .NET runtime. Installer technology is not yet selected or installed.
- Preserve existing service/default/background role commands on the installed NetWatch.exe; Service remains a referenced assembly, not a separate service executable. Installed managed/native dependency files are explicitly allowed.
- Publish win-x64 self-contained, `PublishSingleFile=false`, `PublishTrimmed=false`, using Microsoft-produced runtime binaries. No custom runtime host fork or arbitrary binary patching.
- Use a native setup boundary before any privileged managed payload. Validate package integrity, bounded extraction/staging, path ownership/DACLs, reparse points, DLL search and inherited runtime variables. First-UAC, direct elevated command, service recovery and upgrade/rollback paths remain separate acceptance cases. A protected folder alone is not proof that runtime startup hooks/profilers are safe.
- The entire installed version directory, all parent paths, configuration affecting runtime loading and any elevated helper must be protected against standard-token writes and ACL changes. History access through pipes grants no code-file write permission.
- Manual upgrade backs up a consistent database and the complete compatible application directory, not just NetWatch.exe. Validate every payload, preserve ACLs/secrets, journal transitions and attempt compatible rollback; failed recovery is an explicit failure. Self-contained runtime security fixes require a new manually installed product release.
- Public setup and installed executable/helper candidates require Authenticode/trust/timestamp checks and final hashes; preserve Microsoft signatures where provided and inventory all payload hashes/licenses. Unsigned development is explicit. No runtime bypass flag disables release checks.

Approach A, a source-built single-file native runtime host, was considered and not selected because it adds runtime-native build/servicing obligations. Stock single-file extraction with a managed Main fix was rejected because it is too late. Route B preserves one user download but deliberately permits multiple installed files.

## Bounded Phase 1 step now

Add a separate `InstalledLayoutFeasibility` publish profile and a non-elevated artifact test. Use the existing real 1x1 WPF render and in-memory SQLite probe. Assert the sidecars and app-local runtime exist, reported runtime is 10.0.14/x64, opaque black pixel is 000000FF, required native modules resolve under the publish directory, a synthetic caller-supplied bundle extraction root is unused, and deliberately invalid DOTNET_ROOT values do not cause global runtime fallback. This is a developer-writable test artifact, **not** an installed/trusted release.

Do not change managed privileged refusal guards, install a service, launch UAC or certify privileged startup in this step. Keep the old single-file probe as historical comparison, never the production profile. The Phase 1 gate now means trusted installation and pre-managed loading/environment proof under route B, not mandatory single-file extraction.

## Planned tests and remaining risks

First observe the artifact test fail with no installed-layout output; create/publish the profile and require actual WPF/SQLite/app-local module evidence. Run a negative check against the original single-file output: it must fail before launching because required loose runtime files are absent. Re-run the full solution suite. No actual history, provider requests or DNS capture is needed.

Native setup tooling selection, package tampering, staging races, ACL/reparse attacks, inherited startup hooks/profilers, trusted direct elevation, complete-directory rollback, real SCM identities, fresh-machine prerequisites and signed release remain unimplemented/unverified. Real elevated Windows evidence is still mandatory. Phase 2 does not start on the strength of this standard-token probe.
