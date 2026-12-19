<picture>
  <source media="(prefers-color-scheme: dark)" srcset=".github/readme/banner-dark.svg">
  <img alt="subgate: A self-hosted ledger that gives each of your programs a paced weekly share of your own AI subscription." src=".github/readme/banner-light.svg" width="100%">
</picture>

<p>
  <a href="https://github.com/Egoushka/subgate/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/Egoushka/subgate/actions/workflows/ci.yml/badge.svg"></a>
  <a href="https://github.com/Egoushka/subgate/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/Egoushka/subgate?label=release&color=9a5b00"></a>
  <a href="LICENSE"><img alt="Licence: MIT" src="https://img.shields.io/badge/licence-MIT-5f5a51"></a>
</p>

A self-hosted ledger that gives each of your programs a paced weekly share of your own AI subscription.

<!-- readme:status:start -->
**Active**. I work on it this month.
<!-- readme:status:end -->

<picture>
  <source media="(prefers-color-scheme: dark)" srcset=".github/readme/demo-dark.svg">
  <img alt="Terminal recording: a meter reading in, then one program asks before a job" src=".github/readme/demo-light.svg">
</picture>

<sub>A real run against <code>subgate serve --config examples/config.yaml</code> with the placeholder tokens from
<a href="examples/README.md">examples/README.md</a>: the meter reads 42% with the whole week still ahead (the example's
reset is in 2100), so <code>example-job</code> is over pace and enforce mode would send it to the API key.</sub>

## Who uses it

| Person | Job | Command |
| --- | --- | --- |
| Someone running several automated programs on one subscription | Check whether a job fits the program's paced share before it starts | `subgate run --consumer nightly-job -- claude -p "..." --output-format stream-json --verbose` |
| The subscription owner | See the plan's weekly meter and the owner's remaining share in Claude Code | Configure `subgate statusline` as the Claude Code status-line command |
| The person operating the ledger | Post the plan's meter reading on a timer | `subgate sample --once` |

## Quickstart

You need the .NET 11 SDK, git and curl. This builds subgate from a clone, starts it on the example config and asks it
once; it needs no account and no subscription. The tokens are the public placeholders from
[examples/README.md](examples/README.md): use them only for this trial.

```sh
git clone --depth 1 https://github.com/Egoushka/subgate && cd subgate
scripts/fetch-pace.sh
dotnet build src/Subgate -c Release -o out
out/Subgate serve --config examples/config.yaml &
for i in $(seq 60); do curl -sf localhost:8070/healthz && break; sleep 1; done
SIGNAL=example-signal-token-0001 JOB=example-consumer-token-0001  # gitleaks:allow (public placeholders)
curl -sf -H "authorization: Bearer $SIGNAL" -d @examples/signal-7d.json localhost:8070/v1/signal
curl -sf -H "authorization: Bearer $JOB" -d '{"consumer":"example-job"}' localhost:8070/v1/admit
kill %1
```

`scripts/fetch-pace.sh` downloads the pace engine (`Switchknife.Pace`) at the commit pinned in `external/pace.ref`,
until that engine is on nuget.org.

### Run the released image

This needs Docker and a config of your own; [the quickstart guide](docs/guide/quickstart.md) writes one and mounts
it:

```text
docker run --rm ghcr.io/egoushka/subgate:0.1.0 --version
```

`subgate doctor` prints a redacted report for an issue and sends nothing; with the image, run
`docker run --rm ghcr.io/egoushka/subgate doctor`.

### Connect your own subscription

This needs Claude Code signed in on the same machine: `subgate sample` posts the plan's meter, and `subgate run`
wraps a job so it asks first and reports after. Make real tokens with `subgate token new <name>`; the
[CLI guide](docs/guide/cli.md) and [configuration](docs/guide/configuration.md) have the rest.
## What it does

- **Reads the plan's own meter.** `subgate sample` and the status line take the weekly and five-hour readings from
  what Claude Code already receives, and post them to `/v1/signal`.
- **Gives each program a share.** The config sets a percentage per program (a consumer); what they leave unclaimed is
  the reserve. Each share is paced over the week, and unused allowance carries forward.
- **Answers before a job.** `POST /v1/admit` returns the decision, a lease and the program's share, use and state;
  `subgate run -- <command>` does the asking and the reporting around any command.
- **Shows where the week went.** `GET /v1/status`, `GET /v1/status/{consumer}` and Prometheus metrics on `/metrics`.
- **Measures you, never asks you.** Your own interactive sessions count toward the meter and are never held.

## Measured

Not measured in this editing session (2026-12-19, no shell available). The commands that produce each check are recorded so they can be run and the results filled in.

| Claim | Command / source | Last run | Result |
| --- | --- | --- | --- |
| Acceptance smoke checks pass (health, admit, signal, status, metrics, no-credentials, no-admin-api, consumer status) against `examples/config.yaml` | `SUBGATE_CONSUMER_TOKEN=example-consumer-token-0001 SUBGATE_SIGNAL_TOKEN=example-signal-token-0001 scripts/smoke.sh` (runs `acceptance/v0.1/*.hurl`) | not run | not measured |
| Unit and integration test suite passes | `scripts/check.sh` (prints pass/fail per test name) | not run | not measured |
| Status-line wall time and serve RSS after 10,000 admit+report pairs (bench harness, B1/B2) | `scripts/bench.sh` (budgets defined in script/spec; record observed values) | not run | not measured |
| Controller simulation self-checks pass | `python3 scripts/bench-controller.py --check` | not run | not measured |
| Example config token hashes match placeholder tokens | `scripts/example-hashes.sh` | not run | not measured |

Details and update instructions: [docs/claims.md](docs/claims.md). CI runs build, format, tests, smoke, bench, container, and hygiene checks on pull requests (`.github/workflows/ci.yml`).

What is not measured: end-to-end accuracy of attribution against a real Anthropic subscription meter; real-world API spend saved; latency/overhead in production workloads; behavior under multi-day real usage. The attribution design and simulation are described in [docs/adr/0005-attribution.md](docs/adr/0005-attribution.md) and `scripts/bench-controller.py` (a model, not a production measurement).

## What it does not do

- It is not a proxy and not in the request path. It does not hold provider tokens/keys, does not rotate accounts, and does not change how a client identifies itself.
- It does not share a subscription across people. It is designed for one owner on one login. Independent software, not affiliated with or endorsed by Anthropic; see [docs/legal.md](docs/legal.md).
- Release 0.1.0 does not enforce decisions: every admit answer is `allow`. The response includes a `would` field showing what enforce mode would answer. Enforce actions (`hold`, `api`, `cheap`) are specified for v0.2 ([spec](docs/specs/v0.2-weight-controller.md)).
- It does not read the provider meter by itself; a reporter (`subgate sample`, `subgate statusline`, or `subgate run`) must post readings to `/v1/signal`.
- It does not provide a web console in v0.1.

## How it works

```mermaid
flowchart LR
  jobs[Automation / subgate run] -->|admit, then report| sg[subgate]
  sampler[subgate sample or status line] -->|meter signal| sg
  jobs -->|owner login, direct| provider[Provider API]
  sampler -->|owner login, direct| provider
  sg --> out[Status API and Prometheus metrics]
```

The config defines consumers (named programs), a percentage share for each, and hashed tokens. The ledger records meter signals and reported usage in a local SQLite state file (`state` in config). Admit decisions are paced against the weekly meter window; unused allowance carries forward within the window. See [architecture](docs/architecture.md), [how it works](docs/guide/how-it-works.md), and [ADRs](docs/adr/).

## Status

v0.1.2 source (2026-12-14, see [CHANGELOG](CHANGELOG.md)); latest GitHub release tag: v0.1.0 (2026-11-15). Mode: observe (decisions are recorded; enforcement is planned for v0.2). .NET 11 / Native AOT. License: MIT.

## Help and feedback

- Guide: [docs/guide/index.md](docs/guide/index.md) (quickstart, configuration, commands, API, troubleshooting)
- Design: [docs/features.md](docs/features.md), [docs/architecture.md](docs/architecture.md), [docs/roadmap.md](docs/roadmap.md), [docs/specs/v0.1.md](docs/specs/v0.1.md)
- Claims/measurements: [docs/claims.md](docs/claims.md)
- Legal/terms note: [docs/legal.md](docs/legal.md)
- Issues: [github.com/Egoushka/subgate/issues/new/choose](https://github.com/Egoushka/subgate/issues/new/choose). Include `subgate doctor` output and remove tokens/hashes/real usage numbers.

## Licence

MIT. See [LICENSE](LICENSE).
