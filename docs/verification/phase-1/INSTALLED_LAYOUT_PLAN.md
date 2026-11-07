# Installed-layout feasibility implementation plan

> **For agentic workers:** Use superpowers:executing-plans for this bounded Phase 1 continuation. Scope does not include installer implementation or Phase 2.

**Goal:** Characterize stock self-contained folder deployment after the approved route-B decision.

**Architecture:** Existing role-dispatched App and referenced Service library, with loose managed/native runtime files. A separate non-elevated test launches only the synthetic runtime probe. No production privilege guard is removed.

**Tech Stack:** .NET SDK 10.0.403, runtime 10.0.14, WPF, SQLite, Windows PowerShell.

**Spec:** `docs/DEPLOYMENT_LAYOUT.md`, supplied V3 plus recorded amendments.

## Global constraints

Windows 11 x64; self-contained; WPF trimming off; no observed-domain egress; real elevation never simulated as evidence; only workspace artifacts written. Original single-file characterization is historical, not release-ready. Current feature branch/workspace remains in use.

## Review focus

- An elevated test runner must fail before any artifact launch.
- Old single-file output must not masquerade as the new installed layout.
- Inherited extraction/runtime-root variables must not alter observed app-local module paths.
- A successful process exit without actual rendered pixels/SQLite/native module evidence must fail validation.
- This probe cannot establish trusted filesystem ACLs, pre-runtime environment hardening or installer/service readiness.

## Task 1 — actual folder-publish characterization

Files: create `scripts/Test-InstalledLayout.ps1` and `src/NetWatch.App/Properties/PublishProfiles/InstalledLayoutFeasibility.pubxml`. Update deployment/architecture/decision/test/release/readme records, leaving master prompt and product/test source unchanged.

Consumes: `NetWatch.exe --probe-runtime` JSON with Role, Runtime, IsElevated, Is64Bit, WpfRenderedWidth, WpfPixelBgra, SqliteVersion, NativeModules{Name,Path}. Produces: bounded pass/fail JSON containing actual module observations and explicit privileged-security NOT VERIFIED status.

- [x] Write artifact assertions, including parent-token guard, required runtime sidecars, actual WPF/SQLite and native paths, unused unique extraction path.
- [x] Run `./scripts/Test-InstalledLayout.ps1`; observed expected failure because the required folder publish did not yet exist.
- [x] Add the separate profile: Release, win-x64, runtime 10.0.14, SelfContained=true, PublishSingleFile=false, PublishTrimmed=false, extraction flags false, embedded debug data; output `artifacts/publish/installed-layout-feasibility/`.
- [x] Publish App with `-p:PublishProfile=InstalledLayoutFeasibility`; exit 0. Artifact test passed actual WPF/SQLite/app-local runtime checks with no bundle extraction directory.
- [x] Run test with `-PublishDirectory artifacts/publish/feasibility`; observed required loose-file rejection before launch.
- [x] Run full native-MTP Release suite; 32/32, no privileged/capture/provider behavior asserted.
- [x] Review change/evidence and record limitations. Save authored project files in the local feature-branch commit; no push/publication. See INSTALLED_LAYOUT_RESULTS.md.

Self-review: interfaces match existing JSON; no collector/service implementation is implied; the old artifact is retained; no test data leaves the device. Full privileged route-B acceptance remains separate work in Phase 1.
