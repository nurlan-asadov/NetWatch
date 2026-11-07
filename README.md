# NetWatch

Windows 11 x64 network intelligence application under development from [the supplied V3 specification](docs/MASTER_PROMPT_V3.md).

Current status: **Phase 1 foundation and packaging feasibility; not a usable network monitor or deployable release.** Capture, live service/IPC, provider calls, firewall control and the desktop/tray experience are not implemented. The feasibility executable refuses privileged roles; do not install or elevate it.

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

Approved packaging: one native setup download, stock self-contained companion files installed in a protected folder. See [the deployment amendment](docs/DEPLOYMENT_LAYOUT.md). The installer is not implemented yet. The Feasibility profile and Test-SingleFile script remain historical non-deployable extraction comparisons, not the selected release route.

Build outputs, native probe caches and local test artifacts are ignored. Never add real DNS/network history, ETL/dumps, API keys or signing keys to this repository.

Architecture and scope: [design](docs/ARCHITECTURE.md), [development plan](docs/DEVELOPMENT_PLAN.md), [Phase 1 evidence](docs/verification/phase-1/RESULTS.md), [protected startup proposal](docs/verification/phase-1/NATIVE_BOOTSTRAP_PROPOSAL.md). Each phase advance requires the user's approval.
