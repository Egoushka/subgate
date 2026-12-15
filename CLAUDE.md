# CLAUDE.md — subgate

A .NET 11 Native AOT ledger that paces each consumer's weekly share of one AI subscription: consumers ask before a job and report after; subgate is never in the request path. Public repository. Phase 0: docs only; code starts on the owner's OK of `docs/specs/v0.1.md`.

## Public vs private — the rule for every file

Never commit: hostnames, IP or tailnet addresses, gateway key names, token hashes from a real config, usage numbers or spend from a real account, session or message ids, absolute home paths, tokens. Real configs live in the deployment's private repo; `examples/` uses placeholders. Fixtures recorded from real runs are scrubbed of ids, prompts and numbers. Before a push: `gitleaks git --redact` and a grep against the gitignored `.private-terms` list.

## Rules

- Decisions: `docs/adr/NNNN-title.md` from `docs/adr/template.md`, with evidence or UNKNOWN.
- The engine is `Switchknife.Pace` in the switchknife repository; it does no I/O and takes a `TimeProvider` (ADR 0004).
- subgate never accepts, stores or logs a provider credential, and never proxies a request (ADR 0003, docs/legal.md).
- Every acceptance check in a spec names a command and an expected result, and can fail.
- Commits: Conventional Commits; squash-merge; `ws release subgate --yes` opens the release PR (CHANGELOG), then `ws release subgate --tag vX` cuts the tag (feat minor, fix/perf patch, breaking major; minor below 1.0; see bin/ws_release.py in the workspace).

Dev builds skip the Roslyn analyzers when `DOTNET_FAST_COMPILE=1` (the devbox `dotnet` shim sets it outside CI); `DOTNET_FAST_COMPILE=0 dotnet build` runs them locally. CI always runs them.
