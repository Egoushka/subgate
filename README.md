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

You run scheduled agents on your own Claude subscription: a nightly job, a triage bot, your own sessions. They all
draw on one weekly allowance, and the plan's meter shows the total, not who used it. subgate keeps the books: each
program asks before a job and reports after, and you read who is ahead of their pace. It is for one person on their
own login. Today it records and advises (**observe mode**); it refuses nothing on the plan's behalf.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset=".github/readme/demo-dark.svg">
  <img alt="Terminal recording: a meter reading in, then one program asks before a job" src=".github/readme/demo-light.svg">
</picture>

<sub>A real run against <code>subgate serve --config examples/config.yaml</code> with the placeholder tokens from
<a href="examples/README.md">examples/README.md</a>: the meter reads 42% with the whole week still ahead (the example's
reset is in 2100), so <code>example-job</code> is over pace and enforce mode would send it to the API key.</sub>

## What your jobs sharing a ledger gets you

- **Find the job that eats your week.** Each program has a share of the weekly meter and a pace line through the week.
  `GET /v1/status` shows use against that line for every one of them ([example below](#half-a-week-two-programs-and-you)).
- **Rehearse limits before anything enforces them.** Every answer carries `would`: `allow`, `hold`, `api` or `cheap`,
  by the action you set for that program. The metric `subgate_admit_total{would=...}` counts how often each job would
  have been turned away, so you can tune shares on real traffic first.
- **See your own room inside Claude Code.** `subgate statusline` as the status-line command prints
  `week 40% used | you 20% left`: what the automation has left you under your own pace.
- **Wrap a scheduled command in one line.** `subgate run --consumer nightly-job -- claude -p "..."
  --output-format stream-json --verbose` asks, runs, and reports cost and meter. If subgate is down, the job runs and
  the report is sent next time; with `--on-unavailable hold` it does not start.
- **Put anything that speaks HTTP on the same books.** A cron script, a CI step or an n8n flow calls
  [`/v1/admit` and `/v1/usage`](docs/guide/api.md) with its own token.
- **Alert on the week in Prometheus and Grafana.** `/metrics` has the meter, each program's use and pace line, open
  jobs and the age of the last meter reading, so a dead reporter shows up too.

## Half a week, two programs and you

Built as in the [quickstart](#quickstart), [examples/shared-week.sh](examples/shared-week.sh) plays this: the week is
half gone, two programs run one job each (stand-ins that print the result line Claude Code prints) and the meter moves
from 10% to 40%. It needs curl and Python 3, and no account.

```sh
sh examples/shared-week.sh
```

```text
weekly meter 40%, half the week gone
consumer              share   used  pace line  state
example-automation      10%     3%       5.0%  OK
example-job             45%    27%      22.5%  OVER_PACE
you                     40%     0%      20.0%  OK

may the next job start?
example-job          decision=allow would=api
example-automation   decision=allow would=allow

what your Claude Code status line would read:
claude | week 40% used | you 20% left
```

The meter rose by 30 points and subgate split the rise by what each job reported (4.50 and 0.50 USD), so
`example-job` is past its pace and enforce mode would send its next job to your API key.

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

Released images are `ghcr.io/egoushka/subgate:<version>`, for example `ghcr.io/egoushka/subgate:0.1.2`;
[the quickstart guide](docs/guide/quickstart.md) writes a config and mounts it.

To connect your own subscription you need Claude Code signed in on the same machine: `subgate sample` posts the plan's
meter and `subgate run` wraps your jobs. Make real tokens with `subgate token new <name>`; the
[CLI guide](docs/guide/cli.md) and [configuration](docs/guide/configuration.md) have the rest.
`subgate doctor` prints a redacted report for an issue and sends nothing.

## What it does

- **Reads the plan's own meter.** `subgate sample` and the status line take the weekly and five-hour readings from
  what Claude Code already receives, and post them to `/v1/signal`.
- **Gives each program a share.** The config sets a percentage per program (a consumer); what they leave unclaimed is
  the reserve. Each share is paced over the week, and unused allowance carries forward.
- **Answers before a job.** `POST /v1/admit` returns the decision, a lease (a reservation that lasts until the job
  reports) and the program's share, use and state.
- **Measures you, never gates you.** Your own interactive sessions count toward the meter and are never held.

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

## What it does not do

- It enforces nothing yet: every admit answer is `allow`, and `would` shows what enforce mode would answer.
- It is not a proxy and not in the request path. It holds no provider credential and refuses any request that carries
  one.
- It does not share a subscription across people. One owner, one login. Independent software, not affiliated with or
  endorsed by Anthropic; read [docs/legal.md](docs/legal.md).
- It does not read the provider meter by itself: `subgate sample`, `subgate statusline` or `subgate run` must post
  readings.
- It has no web console.
- No result on a real subscription is recorded: how accurately it splits use, and what it saves, are unmeasured
  ([docs/claims.md](docs/claims.md) gives the command behind each claim).

## Where it is going

| | What | Source |
|---|---|---|
| Works today | Observe mode: shares, pace, `would`, status, metrics, `run`, `statusline`, `sample` | [v0.1 spec](docs/specs/v0.1.md) |
| Planned | Enforce mode: `hold`, and a published plan that says what share of each program's work goes to the plan, to your API key or waits, under a daily dollar cap | [v0.2 spec](docs/specs/v0.2-weight-controller.md) |
| Planned | A held job asks you for approval through a webhook; a console on the API | [roadmap](docs/roadmap.md) |
| Planned | A second subscription (OpenAI or Codex) through the same engine | [roadmap](docs/roadmap.md) |
| Planned | A frozen `/v1` API and config format, once a second person runs it | [roadmap](docs/roadmap.md) |

## Help and feedback

- Guide: [docs/guide/index.md](docs/guide/index.md) (quickstart, configuration, commands, API, troubleshooting)
- Design: [features](docs/features.md), [architecture](docs/architecture.md), [decisions](docs/adr/)
- Changes: [CHANGELOG](CHANGELOG.md)
- Something broke or is unclear: [open an issue](https://github.com/Egoushka/subgate/issues/new/choose). Include
  `subgate doctor` output and remove tokens, hashes and real usage numbers.

## Licence

MIT. See [LICENSE](LICENSE).
