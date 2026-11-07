# NetWatch skill installation

Installed on 2026-11-07 (Asia/Baku). Installation is file-based using the bundled skill-installer, with upstream repositories pinned to exact commits. No marketplace plugin, host configuration, SDK, certificate, LSP, MCP server, Windows service or firewall rule was installed by this setup.

## Locations and discovery

- Upstream skills: `C:/Users/asadov/.codex/skills/<skill-name>/SKILL.md` (76 new skills; existing `security-audit` was preserved).
- Project-specific skills: `.agents/skills/windows-etw`, `windows-security`, `premium-wpf`, `testing-release` (4 new skills).
- Instructions and durable decisions: `AGENTS.md` and `docs/`.
- Exact sources, installed entrypoint hashes and supporting-file counts: [SKILLS.lock.json](SKILLS.lock.json).
- Root upstream licenses omitted by per-skill packaging are retained in `C:/Users/asadov/.codex/skills/.netwatch-licenses/`; Frontend Design includes its own LICENSE.txt. The unchanged GitHub WPF instruction and its MIT license are inside the premium-wpf references folder.

Installed skills become available to discovery on the next turn. If the interface has not refreshed its skill list, reload the chat/app; the files are already present. The project AGENTS.md also gives explicit routing and paths for local skills.

## Installed upstream collections

### dotnet/skills — 57 skills

Source: https://github.com/dotnet/skills/tree/96c3d68dad2855e3ab5178aa1a262789d86a1466

- `dotnet-diag` (7): `analyzing-dotnet-performance`, `android-tombstone-symbolication`, `apple-crash-symbolication`, `clr-activation-debugging`, `dotnet-trace-collect`, `dump-collect`, `microbenchmarking`.
- `dotnet-msbuild` (21): `binlog-failure-analysis`, `binlog-generation`, `build-parallelism`, `build-perf-baseline`, `build-perf-diagnostics`, `check-bin-obj-clash`, `copy-to-output-directory`, `directory-build-organization`, `eliminate-redundant-restores`, `eval-performance`, `extension-points`, `find-repeated-work-within-one-build`, `including-generated-files`, `incremental-build`, `item-management`, `msbuild-antipatterns`, `msbuild-modernization`, `property-patterns`, `resolve-project-references`, `target-authoring`, `troubleshoot-binlog-mcp`.
- `dotnet-test` (24): `assertion-quality`, `code-testing-agent`, `code-testing-extensions`, `code-testing`, `coverage-analysis`, `crap-score`, `detect-static-dependencies`, `filter-syntax`, `find-untested-sources`, `generate-testability-wrappers`, `grade-tests`, `migrate-static-to-wrapper`, `mtp-hot-reload`, `platform-detection`, `run-tests`, `scaffold-dotnet-test-project`, `test-analysis-extensions`, `test-anti-patterns`, `test-gap-analysis`, `test-smell-detection`, `test-tagging`, `test-value-evidence`, `testability-obstacle`, `writing-mstest-tests`.
- `dotnet` (5): `csharp-expert`, `csharp-refactoring`, `dotnet-breaking-changes`, `msbuild`, `setup-local-sdk`.

### obra/superpowers — 15 skills

Source: https://github.com/obra/superpowers/tree/22f0b463e7a5e579904dd6211a520321035526f7

`brainstorming`, `diagnosing-superpowers`, `dispatching-parallel-agents`, `executing-plans`, `finishing-a-development-branch`, `receiving-code-review`, `requesting-code-review`, `subagent-driven-development`, `systematic-debugging`, `test-driven-development`, `using-git-worktrees`, `using-superpowers`, `verification-before-completion`, `writing-plans`, `writing-skills`.

### trailofbits/skills — 3 skills

Source: https://github.com/trailofbits/skills/tree/e4dd0bb5b15535f7c5a0834187dffba6ac37e4ff

`agentic-actions-auditor`, `differential-review`, `spec-to-code-compliance`.

### anthropics/skills — 1 skills

Source: https://github.com/anthropics/skills/tree/2c5958ecac7cee2b583967a2c4981d0f4a75c579

`frontend-design`.

## Project adaptations

| Skill | Purpose | Source/use |
| --- | --- | --- |
| windows-etw | ETW/snapshot coverage, lifetime/process/DNS correlation, native interop and service lifecycle | NetWatch requirements and Microsoft API references; real Windows verification |
| windows-security | IPC identity, private files, IP-only egress, extraction, manual firewall and security review | NetWatch requirements, selected Trail of Bits workflows adapted to available native tools |
| premium-wpf | Approved dark WPF MVVM UI, exact dashboard structure, virtualization, accessibility | GitHub WPF instructions vendored at commit 797337f33f73e35d08d82f840e21c4b8c4932d88; Frontend Design principles translated to WPF |
| testing-release | Appropriate tests, truthful evidence, performance, extraction, rollback and signing | Microsoft test/build/diagnostic skills, Superpowers verification, project requirements |

These custom skills preserve the user's approval gate and privacy constraints. They are project instructions, not changes to the app. They do not constitute application tests or a formal security audit.

## Compatibility and scope

- The four Microsoft names are **collections**, not four single skill folders. All 57 skills in those collections were installed. Mobile diagnostic skills shipped in dotnet-diag remain available but are not relevant to NetWatch. Use only the applicable narrow skill for a task.
- Microsoft Copilot custom-agent files, their static handoffs and host-specific LSP declarations are not native Codex agents. A skill referring to such an agent requires an equivalent available native delegation step or an explicitly reported limitation. Optional diagnostic MCP integrations require separate installation/configuration when actually needed.
- Superpowers is installed as its 15 portable skills, not as a marketplace plugin. Names such as `superpowers:writing-plans` map to the installed `writing-plans` skill. Hook injection, marketplace UI status and optional visual companion runtime are not part of this installation. No automatic updater or telemetry companion was launched. Use actual available tools over examples in its host references; no model/config changes are authorized by a skill example.
- Trail of Bits `spec-to-code-compliance` currently routes through a plugin slash command/workflow and named agents. Those plugin runtime commands are not supplied by copying SKILL.md. The project's `windows-security` skill supplies an explicitly labeled native Work review adaptation, including requirement-level evidence, independent challenge and unchecked/unverified reporting. Do not claim the upstream scripted workflow ran. `differential-review` can likewise require native delegation rather than Claude-specific named-agent dispatch. `agentic-actions-auditor` focuses on AI-agent Actions integrations, not every class of CI defect.
- GitHub's WPF file is an instruction reference, not an upstream Agent Skill. `premium-wpf` is the local skill wrapper; the original file is retained unchanged with provenance and license.
- Frontend Design supplies visual principles. NetWatch stays WPF/.NET 10 and preserves its chosen restrained dark dashboard, even if a generic upstream design example suggests another aesthetic or web stack.
- No skill grants permission to upload actual DNS/domain history, publish a repository, send messages, install privileged components or start application coding before the active V3 gate. V3 is now supplied in MASTER_PROMPT_V3.md; older skill references to V2 refer to this active specification and do not require recovering V2.

## Validation

The four custom skills passed the bundled skill-creator `quick_validate.py` checks during setup. The 76 upstream entrypoints and bundled support-file presence were inventoried, with SHA-256 hashes in the lockfile. A targeted independent read-only forward-test of the Windows security/ETW instructions identified unauthorized pipe commands, domain-bearing reputation payloads, hashed-domain error disclosure, unsafe native loading, public history files, PID reuse and unsupported integration claims in a synthetic design. It found no direct contradiction; its feedback clarified that history-read access must not imply service-binary write access and that observed-domain restrictions cover all egress paths. Other unresolved design policies remain in the decision register. This validation concerns the skill setup only. There is no application integration evidence yet.
