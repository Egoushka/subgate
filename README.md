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

**Status: v0.1.0 released (2026-11-15), observe mode.** It keeps the ledger and answers every question with
`allow`, plus what enforce mode `would` answer; enforcing that answer comes with v0.2 ([roadmap](docs/roadmap.md)).
Release 0.1.0 is a [GitHub release](https://github.com/Egoushka/subgate/releases/tag/v0.1.0) and the container image
`ghcr.io/egoushka/subgate:0.1.0` (linux/amd64 and linux/arm64).

> [!IMPORTANT]
> subgate is independent software, not affiliated with or endorsed by Anthropic. Run it yourself, for your own subscription, on your own login, for your own programs. Never host it for other people or share a subscription through it. Whether your use complies with Anthropic's Consumer Terms and Usage Policy is yours to check; see [docs/legal.md](docs/legal.md).

One Claude Max plan has one weekly allowance, shared by you and every program you run on your login: coding agents,
background jobs, an assistant. Nothing stops one of them from spending the week by Wednesday, and none of them knows
how much is left. Before a job, your program asks subgate "may I start, and how much is left?", runs Claude Code or
the Agent SDK on your login as usual, straight to Anthropic, and reports what it used.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset=".github/readme/demo-dark.svg">
  <img alt="Terminal recording: a meter reading in, then one program asks before a job" src=".github/readme/demo-light.svg">
</picture>

<sub>A real run against <code>subgate serve --config examples/config.yaml</code> with the placeholder tokens from
<a href="examples/README.md">examples/README.md</a>: the meter reads 42% with the whole week still ahead (the example's
reset is in 2100), so <code>example-job</code> is over pace and enforce mode would send it to the API key.</sub>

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

## What it does not do

- It never sits in the request path, never holds a token or key, never changes how your client identifies itself,
  never rotates accounts, and never helps get past a limit.
- It serves one owner. It is not a way to share a subscription with other people.
- In v0.1 it does not enforce: every answer is `allow`. The `hold`, `api` (under a daily dollar cap) and `cheap`
  answers are the [v0.2 spec](docs/specs/v0.2-weight-controller.md).

## How it works

```mermaid
flowchart LR
  jobs[Your automation] -->|ask, then report| sg[subgate]
  you[Your status line] -->|meter| sg
  jobs -->|your login, direct| plan[Anthropic]
  you -->|your login, direct| plan
  sg --> dash[Gauges, status API]
```

The design is in [docs/](docs/): [features](docs/features.md), [architecture](docs/architecture.md) and its
[ADRs](docs/adr/), the [v0.1 spec](docs/specs/v0.1.md) and the [roadmap](docs/roadmap.md).

## Docs

Install, configure and fix problems: [docs/guide](docs/guide/index.md) ([quickstart](docs/guide/quickstart.md),
[configuration](docs/guide/configuration.md), [CLI](docs/guide/cli.md), [API](docs/guide/api.md),
[how it works](docs/guide/how-it-works.md), [troubleshooting](docs/guide/troubleshooting.md)).

## Help and feedback

Found a bug or want something: [open an issue](https://github.com/Egoushka/subgate/issues/new/choose).

## Licence

MIT. See [LICENSE](LICENSE).
