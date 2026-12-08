---
title: "subgate"
description: "A self-hosted ledger that gives each of your programs a paced weekly share of your own AI subscription."
order: 1
section: "Get started"
---

subgate is a small server you run yourself. It tracks one weekly allowance, the one your AI subscription gives you, and splits it into shares. Each of your programs (a coding agent, a nightly job, an assistant) gets a share. Before a job, the program asks subgate "may I start, and how much is left?". After the job, it reports what it used.

> [!IMPORTANT]
> subgate is independent software, not affiliated with or endorsed by Anthropic. Run it for your own subscription, on your own login, for your own programs. Never host it for other people or share a subscription through it. Whether your use complies with Anthropic's terms is yours to check; see [the legal note](../legal.md).

## Who it is for

One person who runs several programs on one Claude plan. They share one weekly allowance and nothing tells any of them how much is left. One program can spend the week by Wednesday. subgate gives each program a line to stay under and shows where everyone stands.

## How it works, in one paragraph

subgate sits beside the subscription, never in front of it. Your programs still call Anthropic directly, on your login. subgate reads the plan's own meter from what your clients already receive, works out each program's share, and paces it over the week: the allowance grows in a straight line from the start of the week to its end, and unused allowance carries forward. [How it works](how-it-works.md) has the details.

## What it is not

- **Not a proxy.** It is never in the request path, so it cannot slow down or break a call.
- **Not a credential store.** It never holds a token or key for your provider. It refuses any request that carries one (a string starting with `sk-ant-`).
- **Not a way past a limit.** It does not rotate accounts or change how your client identifies itself.
- **Not multi-user.** It serves one owner.
- **Not an enforcer yet.** The current release (0.1.0) runs in observe mode: it always answers `allow`, and a `would` field shows what enforce mode would have said. Enforce mode is planned for v0.2 (see [the roadmap](../roadmap.md)).

## Where to go next

- [Quickstart](quickstart.md): run the server, ask once and read the answer.
- [How it works](how-it-works.md): the words subgate uses and how a share is paced.
- [Configuration](configuration.md): every key in the config file.
- [Commands](cli.md): `serve`, `run`, `statusline`, `sample`, `token` and their environment variables.
- [HTTP API](api.md): the routes your own program can call.
- [Troubleshooting](troubleshooting.md): error messages and what to do.

## Report a problem

Open an issue at [github.com/Egoushka/subgate/issues/new/choose](https://github.com/Egoushka/subgate/issues/new/choose). Include:

- the subgate version (`subgate --version`, or the image tag),
- your OS and how you run it (container or binary),
- the command or request that failed,
- the full output or response, with tokens removed.

Never paste a token, a provider key or a real usage number into an issue.
