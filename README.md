# NetWatch

Windows 11 x64 network intelligence application under development from [the supplied V3 specification](docs/MASTER_PROMPT_V3.md).

Current status: **tested component foundations, offline WPF/tray shell and packaging feasibility; not a deployable release.** Read-only authenticated pipe dispatch and a peer-verifying desktop client exist; installed service composition, live ETW, complete dedicated screens, firewall control and native installer are unfinished. Privileged application roles remain disabled. The isolated native bootstrap test is not a supported installation procedure. See the [desktop/native checkpoint](docs/verification/DESKTOP_NATIVE_CHECKPOINT.md).

Implemented components include IPv4/IPv6 TCP/UDP snapshot parsing/native reads, conservative process lifetime evidence, bounded local DNS correlation, SQLite WAL history/seek paging/incremental backup, local pipe framing/token policy, public-IP-only provider adapters and a durable consent-aware pending queue. Provider tests use fake HTTP responses; no live compatibility or real provider lookup is claimed. See the [delivery ledger](docs/DELIVERY_PROGRESS.md) for limitations and review fixes.

The [Windows development workflow](https://github.com/nurlan-asadov/NetWatch/actions/workflows/windows-ci.yml) restores locked dependencies, builds, checks formatting, runs synthetic tests under a genuine standard token, and publishes an **unsigned feasibility payload**, not a ready-to-install app. Hosted Windows Server evidence does not replace elevated local Windows11 tests. No signing secrets or observed DNS/history are uploaded.

## Local development

Run from this repository in PowerShell:

```powershell
./scripts/Install-DotNet.ps1
./.dotnet/dotnet.exe restore NetWatch.slnx --locked-mode
./.dotnet/dotnet.exe build NetWatch.slnx --configuration Release
./.dotnet/dotnet.exe test --solution NetWatch.slnx --configuration Release
./.dotnet/dotnet.exe publish src/NetWatch.App/NetWatch.App.csproj --configuration Release -p:PublishProfile=InstalledLayoutFeasibility
./scripts/Test-InstalledLayout.ps1
```

The pinned SDK is installed under .dotnet without changing the system installation. Native Microsoft.Testing.Platform is selected explicitly in global.json. Test-InstalledLayout must run without elevation and characterizes actual WPF/SQLite app-local native loading; it does **not** certify protected installation or privileged startup.

Run build/test and publish sequentially, as shown: the current project output directories are shared between framework-dependent build and self-contained publish variants. Do not launch them concurrently in one checkout. The hosted-account helper is CI-only and refuses to provision accounts on a local/self-hosted machine.

Approved packaging: one native setup download, stock self-contained companion files installed in a protected folder. See [the deployment amendment](docs/DEPLOYMENT_LAYOUT.md). The installer is not implemented yet. The Feasibility profile and Test-SingleFile script remain historical non-deployable extraction comparisons, not the selected release route.

Build outputs, native probe caches and local test artifacts are ignored. Never add real DNS/network history, ETL/dumps, API keys or signing keys to this repository.

Architecture and scope: [design](docs/ARCHITECTURE.md), [development plan](docs/DEVELOPMENT_PLAN.md), [Phase 1 evidence](docs/verification/phase-1/RESULTS.md), [protected startup proposal](docs/verification/phase-1/NATIVE_BOOTSTRAP_PROPOSAL.md). The user authorized the presented remaining implementation phases; security, real-test and public-release gates remain mandatory.
