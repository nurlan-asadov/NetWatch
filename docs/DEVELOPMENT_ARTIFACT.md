# Unsigned development feasibility payload — NOT a usable release

This artifact is not an installer or production-ready NetWatch. The real service,
ETW session, connected WPF dashboard/tray and safe upgrade are not implemented yet.
Privileged execution is intentionally refused because protected pre-managed
startup has not been verified. Do not run as administrator or install a service
from this payload. Standard-token `--probe-runtime` and `--status` are feasibility
checks only. Keep all companion files together; do not install a separate runtime.

This artifact is unsigned. SHA256SUMS identifies the exact downloaded development
files but is not an Authenticode signature or trust guarantee. Hosted Windows CI
checks synthetic component behavior, not real elevated Windows11 integration,
installation/ACL safety, performance budgets or public release readiness.
