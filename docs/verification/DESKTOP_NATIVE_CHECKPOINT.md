# Desktop and native-boundary checkpoint — 2026-11-07

This is implementation evidence, not a release-readiness claim.

## Verified before this checkpoint

- Commit `0fdbebb95f30ef740e8f316560395d2d363861a4`: GitHub Actions run `42358347472` succeeded: 185 synthetic tests, stock self-contained publish, static-CRT native bootstrap build/import allowlist, actual standard-token WPF/SQLite probe with hostile synthetic runtime variables.
- Artifact `13568507276`, archive SHA256 `c537d51d3a7ddd19f2b055857af46d055072688e2996cbb804e25b323fcb7ad7`, was downloaded and verified locally. Its native bootstrap also passed the same standard-token probe on Windows11 x64 build26300. This does not prove service/ETW integration.
- New offline desktop shell: 191/191 full Release tests passed locally, zero failures/skips. Rendering constructs a real WPF window offscreen; screenshots at 96/144/192 raster DPI were inspected. They are not evidence of actual monitor-DPI transitions or keyboard/tray acceptance. A failing test exposed collapsed empty-table columns, then passed after minimum widths were enforced.
- User explicitly authorized local temporary service/install tests with UAC. First protected native positive test actually ran elevated on this Windows11 host: expected0, actual78. This is intentional RED against the previous always-refusing native bootstrap, not successful privileged startup. Only the test-created `Program Files\NetWatch` directory was removed; no service/firewall rule was created.

## Review and fixes in progress

Independent read-only review of native/RPC/offline UI/client found no Critical issues and four Important issues. Native access-denial normalization and malformed overview validation were reproduced RED, then 14 focused client/VM tests passed. Successful synthetic handshake/query and caller cancellation are now directly tested. A ten-second silent-peer deadline test and complete companion-file ACL checking were added; final full-suite and elevated positive evidence are still pending.

Native protected-startup implementation now checks exact Program Files location, owners/DACLs of ancestors and every bounded payload file/directory, rejects reparse points/hard-linked files, and retains checked object handles through runtime execution. An export attests to the native checks; managed code cannot substitute an environment flag. This implementation must pass the actual compiled hostile-ACL/elevated tests before service startup is enabled. Do not interpret its source as proof.

New service collection composition is tested against synthetic endpoint input and real temporary SQLite: successful snapshots supply current established-TCP/public-peer metrics, preserve Unknown risk/domain/identity where evidence is absent, and persist history; failed collection clears live KPI values. ETW remains explicitly degraded/absent. Dedicated screens, full normalized history, credentials/cache/quota workers, native setup, service lifecycle, firewall, full exports/rollback, performance and signing are not completed by this checkpoint.

## Bundled font provenance

Unmodified fonts from `vercel/geist-font` v1.9.2, commit `ef2597cfc42f4797676df105517ccc0a1cfa6569`; SIL Open Font License1.1 is bundled at `src/NetWatch.App/Assets/Fonts/OFL.txt` and copied into publish output.

| File | SHA256 |
| --- | --- |
| Geist-Regular.ttf | 85a1c6b18a6b0a06dfe9fd4f6d6a5d4979f74ec861eaef4bc7868b5492b8a117 |
| Geist-Medium.ttf | 3a3b36f0d0b981f4857f7f00eeef4a5ee123605575d362ab31ee7c19e3d11f2f |
| Geist-SemiBold.ttf | b9f52322d6d20a7ff1e7fe1310ff12ec851aebbb83d24f8b4f1d4149298f489b2 |
| GeistMono-Regular.ttf | 5a0de4b3d54ab272f76a1d8c84b7fb24c67bbec6591d5300e61c7bc10094b6c8 |
| OFL.txt | 021caa749f89fecd7c2e40a50499de29e84d2bc19251659b47d499c2fbfffc17 |

Only source and synthetic fixtures belong in Git/CI; screenshots show the empty offline UI. No observed DNS, history, traces or keys were transmitted.
