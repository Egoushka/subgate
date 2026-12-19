# Claims

Each claim names the command that produces it, the last run date, and the observed output. No numeric thresholds are set here; compare outputs across runs to see changes.

## Not measured in this session

No shell was available in this editing session (2026-12-19), so no command below was executed. Each entry records how to produce the measurement.

| Claim | Command | Last run | Output | Source |
| --- | --- | --- | --- | --- |
| Acceptance smoke checks pass against the example config (health, admit, signal, status, metrics, no-credentials, no-admin-api, consumer status) | `scripts/fetch-pace.sh && dotnet publish src/Subgate/Subgate.csproj -c Release -o out && SUBGATE_CONSUMER_TOKEN=example-consumer-token-0001 SUBGATE_SIGNAL_TOKEN=example-signal-token-0001 scripts/smoke.sh` | not run | not measured | `scripts/smoke.sh`, `acceptance/v0.1/*.hurl`, `examples/config.yaml` |
| Unit and integration test suite passes | `scripts/fetch-pace.sh && scripts/check.sh` | not run | not measured | `scripts/check.sh`, `tests/` |
| Status line wall time and serve RSS after 10,000 admits+reports (bench harness) | `scripts/fetch-pace.sh && dotnet publish src/Subgate/Subgate.csproj -c Release -o out && scripts/bench.sh` | not run | not measured | `scripts/bench.sh` (defines B1/B2 harness; budgets live in the script/spec, not as claims here) |
| Controller simulation self-checks pass | `python3 scripts/bench-controller.py --check` | not run | not measured | `scripts/bench-controller.py` |
| Example config token hashes match the placeholder tokens in the examples README | `scripts/example-hashes.sh` | not run | not measured | `scripts/example-hashes.sh`, `examples/config.yaml`, `examples/README.md` |

## How to update

Run a command, then replace its row's "Last run" with the date and "Output" with the relevant output (paste the summary line, not a full log). Keep the command and source unchanged unless the check itself changed.
