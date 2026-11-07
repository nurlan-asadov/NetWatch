# Route-B installed-layout feasibility — actual results

2026-11-07, Windows 11 build 26300 (`10.0.26300.0`), x64, real non-elevated token. Baseline commit 522f2ed plus the route-B profile/script/documentation change. Product C# and xUnit source unchanged. User delegated the preferred packaging choice; B selected in DEPLOYMENT_LAYOUT.md.

## Executed checks

| Check | Actual result |
| --- | --- |
| Test-InstalledLayout before adding/publishing profile | Expected RED, exit 1, missing NetWatch.exe; proves missing output is not a false pass |
| App publish, Release, InstalledLayoutFeasibility | Exit 0, stock self-contained win-x64 folder payload, trimming off |
| Test-InstalledLayout against actual new output | Exit 0; runtime 10.0.14/x64; WPF rendered BGRA 000000FF; SQLite 3.53.3 |
| App-local runtime/native paths | Actual coreclr.dll, e_sqlite3.DLL, wpfgfx_cor3.dll and reported companion modules under the new publish directory |
| Synthetic bundle/root overrides | Child given unique unused bundle extraction path and nonexistent DOTNET_ROOT/DOTNET_ROOT_X64; native modules remain app-local, extraction path not created |
| Test-InstalledLayout against old single-file output | Expected rejection, exit 1, missing NetWatch.dll, before Process.Start |
| Full Release native-MTP solution suite | 32 succeeded, 0 failed, 0 skipped, exit 0 |
| Full Release build --no-restore | Exit 0, 0 warnings, 0 errors |

Commands: `./scripts/Test-InstalledLayout.ps1`; `./.dotnet/dotnet.exe publish src/NetWatch.App/NetWatch.App.csproj --configuration Release -p:PublishProfile=InstalledLayoutFeasibility`; `./scripts/Test-InstalledLayout.ps1 -PublishDirectory artifacts/publish/feasibility`; `./.dotnet/dotnet.exe test --solution NetWatch.slnx --configuration Release`; `./.dotnet/dotnet.exe build NetWatch.slnx --configuration Release --no-restore`.

The artifact script is a separate real-process characterization, not 32 new tests. Its checks require specific native e_sqlite3/coreclr/wpfgfx modules, actual pixels and SQLite output; a zero exit alone is insufficient.

## Artifact identity

- Directory: `artifacts/publish/installed-layout-feasibility/` (developer-owned, not trusted installed location).
- Recursive payload files: 450; combined file bytes: 164,305,456.
- App entry NetWatch.exe: 162,304 bytes; SHA256 `a7751ebebd17643e4202dc5934c8a45d40bcdc91bc6e473fffa15932e81fc904`.
- This EXE hash identifies the entry, **not the entire companion payload**. Release needs a complete authenticated payload inventory/signing process.
- No setup executable produced. This output is not deployable as a privileged service or release.

## Not verified / scope limits

Native installer selection/implementation, protected staging/extraction, actual installed ACLs/parents/reparse resistance, startup hooks/profilers/runtime policy, direct elevated commands, real service/SCM identity, ETW capture, IPC authorization, DPAPI, WAL recovery, whole-payload upgrades/rollback, fresh-machine dependencies and public signing are NOT VERIFIED. The existing privileged refusal guard remains enabled. No UAC/service/firewall mutation, provider request, real DNS capture, GitHub push or Actions execution was performed. No observed domains/history left the device.

This evidence advances P1.2's layout investigation only; Phase 1 is incomplete and Phase 2 has not started. Next safe work is native setup/trusted launch design and bounded preparation; privileged acceptance needs the required real environment. Do not reopen A/B or adopt a custom runtime fork.

## Independent review

A fresh read-only reviewer found no Critical or Important issue in the scoped amendment/profile/script; existing privileged guards are unchanged. It noted the then-missing results file and historical pending-choice wording while these planned documentation updates were still being prepared. This file and the superseded-status note complete that planned evidence work; no additional product code was changed. The reviewer did not independently rerun the supplied commands.

Reviewer-set-aside behavior remains unverified: native installer/staging; hooks/profilers/probing/direct elevation; actual ACLs/reparse/tampering/races; SCM/fresh machine; whole-payload rollback/signing/release; independent re-validation of the historical custom-host alternative. These boundaries stand because this task only characterizes the stock folder artifact; the cost of treating them as passed would be an unsafe privileged release. No release/Phase 1 completion claim is made.
