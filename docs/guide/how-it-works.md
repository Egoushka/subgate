---
title: "How it works"
description: "The words subgate uses, how a share is paced over the week, and what happens when the meter is stale or the plan says no."
order: 3
section: "Concepts"
---

This page explains the model behind the answers. The words in bold are the ones the config, the API and the metrics use. The repository's [glossary](../../GLOSSARY.md) lists them all.

## The parts

- The **owner** is the one person whose subscription and login subgate serves. The owner's own interactive use is measured and never asked.
- A **consumer** is a program of the owner's. It asks subgate before a job and reports after. Each consumer has its own token.
- The **meter** is the plan's own usage reading for a **window**: a 5-hour window or a 7-day window. It is account-wide, so it counts everything on the login, and its resolution is one point.
- A **signal** is a meter reading posted to subgate. A **reporter** sends it: `subgate sample`, `subgate statusline`, or `subgate run` after a job.
- The **ledger** is subgate's shape. It sits beside the subscription, not in the request path. Clients ask and report, and call Anthropic directly. See [ADR 0003](../adr/0003-where-it-sits.md).

## Shares and the pace line

Each consumer has a **share**, a percent of the week's allowance. The shares must add up to 100 or less. What no consumer claims is the reserve.

The **pace line** grows in a straight line across the week:

```text
allowance(t) = share x time elapsed in the week / 7 days
```

So a consumer with a 25% share has used its pace at the half-way point if it has used 12.5% of the week's allowance. Allowance it does not use carries forward; it is not lost at the end of the day. The week starts and ends where the plan's own meter says (the window's `resets_at`), not on a calendar weekday.

A consumer is **OVER_PACE** when its attributed use plus its open leases is above its pace line. Any consumer is also OVER_PACE while the whole account is above the total pace line.

## Ask, run, report

1. **Admit.** Before a job the consumer calls `POST /v1/admit`. The answer is a **decision** and, when allowed, a **lease**: a reservation of the job's estimated use. The lease lasts until the job reports or `lease_ttl` passes.
2. **Run.** The job runs on your login, straight to the provider. subgate sees none of it.
3. **Report.** The consumer posts its use to `POST /v1/usage`. That closes the lease and counts the use against its share.

The decisions are `allow`, `hold` (do not start; try again after `retry_after_s`), `api` (run on your own API key instead of the plan, under a daily dollar cap) and `cheap` (like `api`, with a cheaper model). Which one a consumer gets when it is over pace is its `action` in the [config](configuration.md).

> [!NOTE]
> Release 0.1.0 runs in **observe** mode only. The decision is always `allow`, and the `would` field shows what **enforce** mode would have answered. The configuration key `mode` accepts only `observe`.

## Account states

`GET /v1/status` and `GET /v1/status/{consumer}` report one of four states:

| State | Meaning |
|---|---|
| `OK` | Within pace and a fresh meter. |
| `OVER_PACE` | Use plus open leases is above the pace line. |
| `LIMITED` | The plan refused (a 429 or `status: rejected`) until the reported reset. |
| `STALE` | No meter reading newer than `stale_after`. |

When the state is `STALE`, the answer follows the consumer's `on_stale` setting. With no meter reading since start, `admit` allows; the first signal fixes that.

## Attribution: whose use moved the meter

The meter is account-wide, so subgate has to split a rise among consumers ([ADR 0005](../adr/0005-attribution.md)). It keeps two estimates and exports both:

- **Apportion** splits each rise by the consumers' reported use since the last rise. It is exact when every use is reported.
- **Calibrated** multiplies reported use by a factor `k`, the meter rise per unit of reported use. It is fitted only in **quiet hours**, when the owner is idle, so the rises come from consumers that report.

subgate apportions while no unreported use is visible, and uses the calibrated estimate otherwise. Use that no consumer reported shows up as `untracked` in the status.

## When subgate is away

subgate is not in the request path, so it cannot stop a call, and it cannot break one either ([ADR 0008](../adr/0008-failure-modes.md)).

- The owner is unaffected. `subgate statusline` waits at most 300 ms and prints a plain line.
- `subgate run` still runs the job in observe mode. Its report is queued in a file and sent by the next run. With `--on-unavailable hold` the job does not start and the exit code is 75.
- If the state file cannot be used, subgate starts with empty counters and says so in `/v1/status`.
- If a report never arrives, the lease expires and releases its reservation.
