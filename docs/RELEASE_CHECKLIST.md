# NetWatch release checklist — future acceptance work

All items begin pending. Setup completion does not mark release work complete.

- [ ] Complete supplied V3 mapped to implementation and acceptance evidence; later approved changes recorded.
- [ ] Architecture/contracts/schema/risk/test/plan approval recorded before implementation, with each V3 phase advance approved.
- [ ] Target Windows 11 builds and CPU architectures documented; .NET 10 SDK/dependencies reproducible.
- [ ] GitHub Actions checks pass for the exact candidate; untrusted workflows cannot access signing/release secrets.
- [ ] Real local elevated Windows 11 evidence covers capture, service, IPC, storage permissions, firewall, extraction, install and recovery.
- [ ] Exact approved dashboard structure, bindings, accessibility, DPI and performance verified.
- [ ] Three provider integrations, consent, public-IP filtering, cache/quotas and bounded persistent recovery verified.
- [ ] Synthetic domain canaries never appear in outgoing indicator submissions, diagnostics uploads or CI artifacts; observed history stays local.
- [ ] Provider badge uses authoritative published ranges with provenance and freshness, without implying safety.
- [ ] Manual firewall operation and undo verified; unrelated rules preserved.
- [ ] Installing-user/authorized-administrator ACLs verified on IPC and all sensitive runtime/backup files.
- [ ] Approved route B: one native setup EXE and complete stock self-contained installed payload tested using the actual candidates; no runtime prerequisite or installed automatic bundle extraction.
- [ ] Manual upgrade produces a consistent backup and survives interrupted update; rollback restores compatible binaries/schema and ACLs.
- [ ] Performance measurements meet agreed budgets; known capture/DNS limitations are visible and documented.
- [ ] Final spec compliance, differential/security and relevant Actions reviews complete; findings resolved or explicitly accepted by the user.
- [ ] Public release Authenticode signature/trust/timestamp and final artifact hash verified after signing. Unsigned development artifacts are identified separately.
- [ ] Packaging notices/licenses, release notes, known limitations and recovery instructions ready.
- [ ] Release/publication authorization obtained for the actual destination and artifact; no credentials included in logs or packages.

- [ ] Phase 1 native setup staging and pre-managed installed loading/environment proven for service, first elevation and helpers, including hostile hooks/profilers, probing and reparse paths.
- [ ] Manual upgrade/rollback covers the complete compatible application directory as well as a consistent DB backup; payload hashes/licenses and runtime servicing tracked.
- [ ] Normal users query service-owned DB through authorized IPC; no direct DB/WAL/SHM/secret read access; server peer validation before key submission.
- [ ] All user-session desktop/tray/notification behaviors and controlled administrative commands verified.
- [ ] Complete V3 report/investigation/navigation requirements covered; no fabricated production data.
