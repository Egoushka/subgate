---
title: "Troubleshooting"
description: "Error messages and symptoms from the server, the client commands and the build, with the cause and the fix for each."
order: 7
section: "Guides"
---

Messages from the command line start with `subgate:`. Messages from the API are JSON, `{"error": "..."}`. Find yours below, or [report a problem](#report-a-problem).

## The server exits with status 78 and lists problems

Cause: the config file failed a check. `serve` prints every problem on its own line, for example:

```text
subgate: shares sum to 120%, past 100%
subgate: owner 'you' is not in consumers: its status line needs a token
subgate: mode 'enforce' is not available: v0.1 only has observe
subgate: consumers: list at least one
subgate: example-job: token_sha256 must be 64 hex characters, the SHA-256 of the token
```

Fix: change the file as each line says and start again. An unknown key is reported as `... is not a known setting`, which usually means a typo. Every key and rule is in [configuration](configuration.md).

## subgate: cannot read the config file

Cause: the path after `--config` does not exist or is not readable. The message is `subgate: cannot read <path>: <reason>`. In a container the file must be mounted into it, and the path is the one inside the container.

Fix: check the path, and with Docker add `-v "$PWD/config.yaml:/etc/subgate/config.yaml:ro"` and pass `--config /etc/subgate/config.yaml`.

## quiet_hours: timezone is not known here

Cause: the config names an IANA zone such as `Europe/Berlin`, and the host has no time zone data. This is common in minimal container images.

Fix: use `UTC` or a fixed offset such as `UTC+02:00`, which always work, or install the host's time zone data.

## subgate: the state file cannot be used

Cause: subgate could not open the SQLite file named by `state`. It starts anyway, so your jobs are not blocked, but counters live in memory and reset on restart. `/v1/status` shows `store.ok` as `false` with a note. The usual cause in a container is a `state` path outside a writable volume.

Fix: point `state` inside a volume you mount, for example `/data/subgate.db` with `-v subgate-data:/data`. In the image the `/data` directory belongs to user id 1654, so a host directory mounted there must be writable by that user. Restart after the fix. A rising `subgate_store_errors_total` means writes fail while running.

## The client cannot connect to a container

Cause: with the default `listen: 127.0.0.1:8070`, subgate accepts connections only from inside the container, so a published port does not reach it.

Fix: set `listen: 0.0.0.0:8070` in the config and publish the port on an interface you trust, such as `-p 127.0.0.1:8070:8070`. Then run `curl localhost:8070/healthz`.

## 401 a valid bearer token is required

Cause: the request has no `Authorization: Bearer <token>` header, the header is malformed, the token is longer than 256 characters, or its SHA-256 is not in the config.

Fix: send the header exactly as `Authorization: Bearer <token>`. To check the match, hash the token and compare it with the `token_sha256` in the config. Use `printf %s`, not `echo`, which adds a newline and changes the hash:

```bash
printf %s "$SUBGATE_TOKEN" | sha256sum
```

If the hash is not in the config, make a new token with `subgate token new <name>` and put its hash there.

## 403 the token belongs to another consumer

Cause: `consumer` in the request body is not the name the token was made for.

Fix: send the consumer name of the token's owner, or use that consumer's token.

## 403 a signal token posts signals only

Cause: the signal reporter's token was used on `/v1/admit` or `/v1/usage`.

Fix: use a consumer token there. The signal token is only for `/v1/signal`, and for `subgate sample`.

## 404 unknown consumer

Cause: the consumer name is not in the config's `consumers` list.

Fix: add the consumer to the config and restart, or fix the spelling.

## 400 request carries a provider credential

Cause: the request contains the text `sk-ant-` in a header, the query string or the body, in any letter case. subgate refuses it before reading anything else and never stores or logs it. A model name or an id that happens to contain the text is refused too.

Fix: remove the credential from the request. subgate never needs a provider key.

## 400 each window needs kind, utilization from 0 to 1 and resets_at

Cause: a reading in `windows` is malformed. `kind` must be `5h`, `7d` or `7d_scoped`, `utilization` is a fraction from 0 to 1 (not a percent), `resets_at` is a positive Unix time in seconds, and a `7d_scoped` reading must have a `scope` while the others must not.

Fix: correct the reading. [The API page](api.md#post-v1signal) shows a valid one.

## The decision is always allow, even when a consumer is over its share

Cause: this release runs in observe mode only. It measures and paces but never refuses. The `would` field of the answer holds what enforce mode would say.

Fix: nothing to fix. Read `would`, and watch `subgate_admit_total{would="hold"}` in `/metrics`. Enforce mode is planned for v0.2 (see [the roadmap](../roadmap.md)).

## State is STALE, or the shares never move

Cause: no meter reading has arrived within `stale_after` (default 6 hours), or none has arrived at all. subgate cannot read the plan's meter itself: a reporter has to post it.

Fix: run `subgate sample` on the machine where Claude Code is signed in, or use `subgate statusline` or `subgate run`, which report what they see. Check `subgate_signal_age_seconds` in `/metrics`.

## subgate run exits 75 and prints "not admitted now"

Cause: subgate answered `hold`. The command was not started. The message says `try again in N s` when subgate gave a time. This happens only when the server is in enforce mode, or when you set `--on-unavailable hold` and subgate could not be reached.

Fix: try again after the wait. If subgate is unreachable, see the next entry.

## subgate: cannot reach subgate; the report is queued

Cause: `subgate run` could not call the server, so the job ran without a decision and its report was written to `queue-<consumer>.jsonl` in `SUBGATE_QUEUE_DIR`. The next `subgate run` of the same consumer sends it. If the message says "it is lost", the queue file could not be written either, and that report is gone. The job's result is not affected in either case.

Fix: check that `SUBGATE_URL` points at the server and that it is running (`subgate --healthcheck`). Make sure the queue directory is writable. To refuse jobs instead of running them blind, use `--on-unavailable hold`.

## subgate: set SUBGATE_TOKEN to the consumer's token

Cause: `run`, `sample` or `statusline` has no token in its environment, or `SUBGATE_URL` is not an `http` or `https` address. `run` exits 78. A missing consumer prints `subgate: name the consumer with --consumer or SUBGATE_CONSUMER`.

Fix: set `SUBGATE_TOKEN` (and `SUBGATE_CONSUMER`) in the environment of the command. They are never read from the command line.

## The status line shows only the model and the week

Cause: `subgate statusline` could not get the owner's figure. It prints the plain line when `SUBGATE_TOKEN` or `SUBGATE_CONSUMER` is unset in the environment Claude Code started in, when subgate does not answer within 300 ms, or before any weekly reading exists. It always exits 0, and prints the reason on standard error.

Fix: start Claude Code with the owner's `SUBGATE_TOKEN` and `SUBGATE_CONSUMER`, and check the server with `curl localhost:8070/healthz`.

## subgate: sample failed

Cause: `subgate sample` runs `claude -p /usage` and posts the result. The text after `sample failed:` says why:

- `cannot start claude: ...`: the executable was not found. Set `SUBGATE_CLAUDE` to its path.
- `claude did not answer within 120 s`: Claude Code did not finish.
- `no usage_report in what claude printed`, `the usage_report is not what was expected`, `the usage_report has no weekly or five-hour reading`: the output was not the usage report subgate reads. Check that Claude Code is signed in and that `claude -p /usage --output-format stream-json --verbose` prints a usage report.
- `cannot reach subgate` or a `401`/`403` message: the server or the token is wrong; see above.

Fix: act on the line that matches. `subgate sample --once` exits 1 when it fails.

## scripts/fetch-pace.sh fails with a tar error

Cause: building from a clone, the script downloads the pace engine's source with `curl` and unpacks it with `tar`. Without `curl` on the machine, the output ends in `tar: Child returned status 1`.

Fix: install `curl`, then run `scripts/fetch-pace.sh` again. It is safe to repeat.

## Report a problem

Open an issue at [github.com/Egoushka/subgate/issues/new/choose](https://github.com/Egoushka/subgate/issues/new/choose) and include:

- the version (`subgate --version`, or the image tag),
- your OS and whether you run the container or a built binary,
- the output of `subgate doctor`,
- the exact command or request,
- the full output or response.

Remove tokens, hashes from a real config and real usage numbers first.
