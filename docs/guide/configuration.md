---
title: "Configuration"
description: "Every key of the subgate YAML config file, its default, what it checks, and the checks that stop the server from starting."
order: 4
section: "Reference"
---

`subgate serve --config <file>` reads one YAML file. The file must hold one mapping. An unknown key is an error, so a typo is caught at start. [examples/config.yaml](../../examples/config.yaml) is a complete working file with placeholder tokens.

If anything in the file is wrong, `serve` prints every problem on its own `subgate: ...` line on standard error and exits 78. It never starts half-configured.

## Top-level keys

| Key | Default | Meaning |
|---|---|---|
| `listen` | `127.0.0.1:8070` | Where the control API listens, as `host:port`. In a container use `0.0.0.0:8070` and publish the port only on an interface you trust. |
| `state` | `subgate.db` | The SQLite file that keeps counters and leases across restarts. In a container point it inside the mounted `/data` directory. |
| `mode` | `observe` | Only `observe` is accepted in release 0.1.0. Any other value is refused. |
| `owner` | `owner` | The consumer that is measured and never gated. It must be listed under `consumers`, because its status line needs a token. |
| `stale_after` | `6h` | A meter reading older than this makes the state `STALE`. |
| `lease_ttl` | `2h` | How long an admitted job's reservation lasts without a report. |
| `quiet_hours` | see below | The daily window in which the owner is idle. |
| `model_weights` | none | A multiplier on a model's reported cost, by model name. Unlisted models weigh 1. |
| `signal` | none | The token of the meter reporter. |
| `consumers` | required | The programs that share the week. List at least one. |

Durations are a positive number with a unit, such as `30m`, `6h` or `2d`.

## quiet_hours

Hours in which only reporting consumers use the plan. subgate fits its calibration factor `k` from them (see [how it works](how-it-works.md)).

| Key | Default | Meaning |
|---|---|---|
| `start` | `00:00` | When the window starts, as `HH:MM`. |
| `end` | `08:00` | When it ends. An end before the start means the window crosses midnight. |
| `timezone` | the host's time zone | `UTC`, a fixed offset such as `UTC+02:00`, or an IANA name such as `Europe/Berlin`. An IANA name needs time zone data on the host. A minimal container image may not have it; `UTC` and offsets always work. |

`start` and `end` must differ.

## consumers

One entry per program. The owner is an entry too.

| Key | Required | Meaning |
|---|---|---|
| `name` | yes | Letters, digits, `.`, `_` or `-`, up to 64 characters. Unique. |
| `share` | yes | A percent of the week, from 0 to 100. All shares together must not pass 100. What is left is the reserve. |
| `token_sha256` | yes | The SHA-256 of the consumer's token, as 64 hex characters. Make one with `subgate token new <name>`. |
| `action` | no | What enforce mode answers when the consumer is over pace: `hold`, `api` or `cheap`. Default `hold`. |
| `on_stale` | no | What enforce mode answers when the meter is stale: `hold`, `api` or `cheap`. Default `hold`. |

The owner takes no `action` and no `on_stale`: it is never gated. Two entries may not share a `token_sha256`, because a token must name one consumer.

> [!NOTE]
> In observe mode `action` and `on_stale` change only the `would` field of an answer. The `decision` is always `allow`.

## signal

```yaml
signal:
  token_sha256: "<64 hex characters>"
```

A signal token may post to `POST /v1/signal` and nothing else. Use it for `subgate sample`. If the `signal` block is present, `token_sha256` is required. The signal token's hash must differ from every consumer's.

## Tokens

A token is a secret you give to one program. The config holds only its hash.

```bash
subgate token new my-agent
```

The command prints `consumer:`, `token:` and `token_sha256:` lines. Keep the token, put the hash in the config, and keep the config in a private repository. The placeholder tokens in the examples are public: never use them for anything real. Tokens are compared in fixed time, are at most 256 characters, and travel in an `Authorization: Bearer <token>` header.

## A short config

```yaml
listen: 127.0.0.1:8070
state: subgate.db
owner: me
quiet_hours:
  start: "00:00"
  end: "07:00"
  timezone: UTC
signal:
  token_sha256: "<hash from subgate token new sampler>"
consumers:
  - name: me
    share: 50
    token_sha256: "<hash>"
  - name: nightly-job
    share: 40
    action: hold
    on_stale: hold
    token_sha256: "<hash>"
model_weights:
  some-cheap-model: 0.2
```

The 10 percent that no consumer claims is the reserve. `some-cheap-model` stands for a model name your program reports; the number is yours to choose, the example value is not a recommendation.

## Environment variables

The server reads only the file. The client commands read environment variables; they are listed in [commands](cli.md#environment-variables).
