---
title: "Quickstart"
description: "Run subgate from the container image or a clone, ask it once, post a meter reading and see the answer change."
order: 2
section: "Get started"
---

This page takes you from nothing to a running server that has answered one question. It uses the placeholder tokens from [examples/README.md](../../examples/README.md). They are public: use them only for this trial, and make your own with `subgate token new` (the last section).

## What you need

- A way to run it: Docker (for the published image), or the .NET 11 SDK and a clone (to build it yourself).
- `curl` to call the API.
- Claude Code on the same machine only if you later want `subgate run`, `subgate sample` or `subgate statusline`. The server itself does not need it.

## Install

### Option 1: the container image

Release 0.1.0 is published as `ghcr.io/egoushka/subgate` for `linux/amd64` and `linux/arm64`. The tags are `0.1.0`, `0.1` and `latest`.

```bash
docker pull ghcr.io/egoushka/subgate:0.1.0
docker run --rm ghcr.io/egoushka/subgate:0.1.0 --version
```

The image has no shell and no config. The binary is `/app/subgate`, it listens on port 8070, and `/data` is the directory for the state file.

### Option 2: build from a clone

subgate is built with .NET 11 and Native AOT. Until its pace engine is on nuget.org, a script downloads the engine's source at a pinned commit (`external/pace.ref`) before the build. The script needs `curl` and `tar`.

```bash
git clone https://github.com/Egoushka/subgate.git
cd subgate
scripts/fetch-pace.sh
dotnet publish src/Subgate/Subgate.csproj -c Release -o out
out/Subgate --version
```

Native AOT needs the platform's native build tools. The repository's Dockerfile builds on the `mcr.microsoft.com/dotnet/sdk:11.0-resolute-aot` image, which has them. If the publish fails on a missing native tool, build the image instead: `docker build -t subgate .`.

## Start the server

### With the container

Write a config that listens on all interfaces inside the container and keeps its state in `/data`. The three hashes are the placeholders from the examples.

```yaml
listen: 0.0.0.0:8070
state: /data/subgate.db
mode: observe
owner: you
signal:
  token_sha256: "9675365e1d2f82000357d924fd38e2c4355609b903fd478f618f3d62ce947efa"
consumers:
  - name: you
    share: 40
    token_sha256: "0e4b55e312f8fe4fc1fed47fe076a96f93fb784a80023683b7d8ad6d6a50cf1e"
  - name: example-job
    share: 45
    action: api
    on_stale: hold
    token_sha256: "6f5e9ff8f4d81eb750d1219baa2b6c9bd73b618b0e5760bf1d90b784fc9013ac"
```

Save it as `config.yaml`, then publish the port on the loopback address only. subgate does not encrypt or rate-limit, so publish it only on an interface you trust.

```bash
docker run --rm -p 127.0.0.1:8070:8070 \
  -v subgate-data:/data \
  -v "$PWD/config.yaml:/etc/subgate/config.yaml:ro" \
  ghcr.io/egoushka/subgate:0.1.0 serve --config /etc/subgate/config.yaml
```

### With the binary

The repository's example config listens on `127.0.0.1:8070` and writes `subgate.db` in the current directory.

```bash
out/Subgate serve --config examples/config.yaml
```

## Ask once

Leave the server running and open a second terminal. First ask whether `example-job` may start. The token is a placeholder for this trial.

```bash
curl -s -H "authorization: Bearer example-consumer-token-0001" \
  -d '{"consumer":"example-job"}' localhost:8070/v1/admit
```

The answer is a JSON object. Its `decision` is `allow`, because the server runs in observe mode. Its `would` field is what enforce mode would answer, and `lease_id` is the reservation for this job. See [the HTTP API](api.md) for every field.

Now post a meter reading, the way a reporter would. The example file says the week is 42% used and resets far in the future.

```bash
curl -s -H "authorization: Bearer example-signal-token-0001" \
  -d '{"source":"example-sampler","windows":[{"kind":"7d","utilization":0.42,"resets_at":4102444800}]}' \
  localhost:8070/v1/signal
```

A good answer is an empty `204 No Content`.

## How you know it worked

Read the status. It needs no token.

```bash
curl -s localhost:8070/healthz
curl -s localhost:8070/v1/status
```

`/healthz` prints `ok`. In `/v1/status`, `mode` is `observe`, `windows` holds a `7d` entry with `utilization` 0.42, and `consumers` lists `you` and `example-job` with their `share`, `allowance` and `remaining`. If `store.ok` is `false`, the state file could not be used; see [troubleshooting](troubleshooting.md).

## Make it yours

1. Make a token for each program and for the meter reporter. The command prints the token once and the hash for the config.

   ```bash
   subgate token new my-agent
   ```

2. Give the token to the program. Put only `token_sha256` in the config. Keep the config out of public repositories.
3. Edit `consumers` in the config (see [configuration](configuration.md)) and restart `subgate serve`.
4. Feed it the meter and wrap a job: `subgate sample` posts the plan's meter, and `subgate run` asks, runs a command and reports. See [commands](cli.md).
