---
title: "Commands"
description: "The subgate command line: serve, run, statusline, sample, token, doctor, the health check, exit codes and environment variables."
order: 5
section: "Reference"
---

One binary does everything. Run it with no arguments to print the usage text and exit 64.

```text
subgate --version
subgate --healthcheck
subgate serve --config <file>
subgate run [--consumer <name>] [--on-unavailable run|hold] -- <command...>
subgate statusline [--consumer <name>]
subgate sample [--once] [--interval <n>s|m|h]
subgate token new <name>
subgate doctor [--config <file>]
```

In the container image the binary is `/app/subgate`; in a build from a clone it is `out/Subgate`.

## Environment variables

The client commands (`run`, `statusline`, `sample`, `--healthcheck`) read their settings from the environment, so a token never appears in a command line. `serve` reads none of them.

| Variable | Meaning | Default |
|---|---|---|
| `SUBGATE_URL` | Where `subgate serve` listens. Must be an `http` or `https` address. | `http://127.0.0.1:8070` |
| `SUBGATE_TOKEN` | The caller's token: the consumer's for `run`, the owner's for `statusline`, the signal reporter's for `sample`. | none; the command says so and stops |
| `SUBGATE_CONSUMER` | The consumer's name when `--consumer` is not given. | none |
| `SUBGATE_QUEUE_DIR` | Where reports wait while subgate is away: a file `queue-<consumer>.jsonl` with numbers and ids only. | `$XDG_STATE_HOME/subgate`, else `~/.local/state/subgate` |
| `SUBGATE_CLAUDE` | The Claude Code executable that `sample` runs. | `claude` |

## serve

```bash
subgate serve --config config.yaml
```

Runs the ledger and its HTTP API until stopped. The [configuration](configuration.md) page lists the file's keys. It exits 78 and prints each problem when the config is invalid, and 64 when `--config <file>` is missing. If the state file cannot be opened it still starts, keeps counters in memory and prints `subgate: the state file cannot be used`; `/v1/status` repeats the note.

## run

```bash
SUBGATE_CONSUMER=my-agent SUBGATE_TOKEN=... \
  subgate run -- claude -p "summarise the changelog" --output-format stream-json --verbose
```

Asks subgate whether the job may start, runs the command with its output passed through, then reports the meter and the use it saw. The report is read from Claude Code's `stream-json` output, so run Claude Code with `--output-format stream-json --verbose`.

- If subgate answers `hold`, the command is not started and `run` exits 75.
- If subgate is away, the job still runs and the report is queued and sent by the next run. With `--on-unavailable hold` it exits 75 instead (78 if subgate refused the token). The default is `--on-unavailable run`.
- Otherwise the exit code is the command's own.

| Exit code | Meaning |
|---|---|
| command's own | The job ran. |
| 64 | Wrong usage. |
| 75 | Held, or subgate away with `--on-unavailable hold`. |
| 78 | Missing settings (consumer or token), or subgate refused the token with `--on-unavailable hold`. |
| 127 | The command was not found. |

## statusline

A Claude Code status-line command for the owner. Add it to Claude Code's settings (`~/.claude/settings.json`):

```json
{
  "statusLine": { "type": "command", "command": "subgate statusline" }
}
```

Start Claude Code with `SUBGATE_TOKEN` and `SUBGATE_CONSUMER` set to the owner's. The command reports the session's meter, then prints a line like this:

```text
<model> | week 42% used | you 23% left
```

"Left" is what is under the owner's pace line at this moment. The command waits at most 300 ms. When subgate is away or the variables are unset it prints the plain `<model> | week 42% used` line, and it always exits 0.

## sample

```bash
SUBGATE_TOKEN=... subgate sample --once
```

Runs `claude -p /usage` on the owner's login and posts the meter to subgate with the signal token. Without `--once` it repeats every `--interval` (default `30m`; units `s`, `m` and `h`, whole numbers). It prints `subgate: meter sampled` each time. With `--once` it exits 0 when the meter was posted and 1 when not.

## token

```bash
subgate token new my-agent
```

Prints a new token and the `token_sha256` for the config. Keep the token and give it to the program; put only the hash in the config.

## --healthcheck

Calls `GET /healthz` on `SUBGATE_URL` and exits 0 when it answers 200, and 1 otherwise. The container image has no shell or `curl`, so use this for a container health check:

```bash
docker exec <container> /app/subgate --healthcheck
```

## doctor

```bash
subgate doctor
subgate doctor --config subgate.yaml
docker run --rm ghcr.io/egoushka/subgate doctor
```

Prints one markdown report to paste into an issue: the version, the platform, which settings are set (never their values) and a list of checks, each `ok` or `FAIL`. Tokens, hashes and your home directory are redacted before anything is printed. It sends nothing anywhere. With `--config` it also checks the config file. It exits 0 when every check passes and 1 when one fails.
