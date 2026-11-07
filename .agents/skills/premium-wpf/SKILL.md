---
name: premium-wpf
description: Design and implement the approved NetWatch dark WPF MVVM dashboard, dedicated screens, XAML bindings, accessibility, and responsive high-volume desktop presentation.
---

# NetWatch premium WPF

Read AGENTS.md and the approved UI decisions before designing. For WPF/XAML/MVVM work read [the GitHub WPF instructions](references/dotnet-wpf.instructions.md). They are vendored unchanged with their source license; this skill adapts them to NetWatch's .NET 10 requirements. The original provenance is in docs/SKILLS.lock.json.

## Preserve the brief

Use the approved restrained dark direction inspired by Linear/Vercel/Raycast, compact sidebar and global search. The overview has exactly three KPI cards, one Network Activity chart, one System Health panel and one Recent Connections table. Move advanced tools into dedicated screens. Recover or agree the actual KPI measures and chart semantics before fixing them; do not silently promote placeholder labels into requirements.

Use the installed `frontend-design` skill for intentional typography, spacing, hierarchy, palette and critique when useful. Translate those principles into WPF resources/styles/templates. Web heroes, CSS/React examples and novelty-oriented guidance do not change the approved dashboard or UI stack. Choose final tokens as a reviewable proposal; no font download, webview, telemetry or external UI content is implied.

## WPF implementation

- Keep business logic in testable ViewModels/services with commands and change notification. Limit code-behind to view behavior where appropriate; do not copy sample password handling or generic login flows into the product.
- Keep network/storage/capture work off the UI thread. Batch changes onto the dispatcher, support cancellation and avoid a dispatcher operation per collected event.
- Virtualize and recycle the connection table, bound displayed history and aggregate chart points. Measure scrolling and updates with realistic synthetic volumes.
- Use consistent resource tokens and state templates for loading, empty, offline, degraded service and failures. Provide visible focus, keyboard navigation, readable contrast and DPI scaling. Status cannot rely on color alone.
- Keep DNS search, domain displays and filters local. Avoid UI analytics/error uploads containing observed records. Show uncertain attribution, stale reputation and capture loss honestly.

Review actual WPF output on Windows, with synthetic data and binding diagnostics. Test DPI, keyboard/focus, resizing, service unavailability, table responsiveness and the exact overview structure. A web mockup or a passing ViewModel test does not establish WPF rendering correctness.
