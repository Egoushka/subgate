---
title: "HTTP API"
description: "The control API routes, request and response fields, authentication, error codes and the Prometheus metrics."
order: 6
section: "Reference"
---

The control API is plain HTTP and JSON on the `listen` address. Field names are `snake_case`. A field with no value is left out of a response. Times are Unix seconds.

subgate does not encrypt or rate-limit. Keep the port on a trusted interface or behind a reverse proxy you run.

## Routes

| Route | Token | Purpose |
|---|---|---|
| `GET /healthz` | none | Answers `ok`. |
| `GET /v1/status` | none | The whole ledger: mode, store health, meter windows, the account and every consumer. |
| `GET /v1/status/{consumer}` | none | One consumer's state, what a client checks before it asks to start a job. `404` for an unknown name. |
| `GET /metrics` | none | Prometheus text format. |
| `POST /v1/admit` | consumer | Ask whether a job may start. |
| `POST /v1/usage` | consumer | Report what a job used. |
| `POST /v1/signal` | any | Post a meter reading. |

Send the token as `Authorization: Bearer <token>`. A missing or unknown token gets `401`. The status, health and metrics routes show counters and shares but no tokens; do not publish the port to the internet.

## Provider credentials are refused

A request that carries a provider key anywhere (a header name or value, the query string or the body, matched on the text `sk-ant-` in any letter case) gets `400` with `request carries a provider credential; subgate never accepts one`, before any handler runs. The body is capped at 64 KiB; a larger one gets `413`.

## POST /v1/admit

```bash
curl -s -H "authorization: Bearer $SUBGATE_TOKEN" \
  -d '{"consumer":"my-agent","estimate_usd":0.5}' localhost:8070/v1/admit
```

| Field | Required | Meaning |
|---|---|---|
| `consumer` | yes | Your consumer's name. It must be the one the token belongs to, or the answer is `403`. |
| `model` | no | A short plain name, up to 128 printable characters with no spaces. |
| `estimate_usd` | no | Your estimate of the job's cost, 0 or more. |

The answer:

| Field | Meaning |
|---|---|
| `decision` | `allow`, `hold`, `api` or `cheap`. Always `allow` in observe mode. |
| `would` | What enforce mode would answer. |
| `lease_id` | The reservation for this job. Send it back with the usage report. |
| `lease_ttl_s` | Seconds until the lease expires without a report. |
| `share`, `used`, `allowance`, `remaining` | The consumer's share and where it stands, as fractions of the week's meter. |
| `state` | `OK`, `OVER_PACE`, `LIMITED` or `STALE`. |
| `reset_at` | When the weekly meter resets. |
| `retry_after_s` | When to ask again, present for a `hold`. |

## POST /v1/usage

```bash
curl -s -H "authorization: Bearer $SUBGATE_TOKEN" \
  -d '{"consumer":"my-agent","lease_id":"<from admit>","cost_usd":0.31}' localhost:8070/v1/usage
```

| Field | Required | Meaning |
|---|---|---|
| `consumer` | yes | As for admit. |
| `lease_id`, `session_id` | no | Short plain ids. The lease closes the reservation. |
| `route` | no | `plan` (default) or `api`: whether the use came from the plan or from your own API key. |
| `models` | one of the two | A map from model name to `{ "cost_usd": n, ... }`. Each needs a `cost_usd` of 0 or more. `input`, `output`, `cache_read` and `cache_write` token counts are accepted. |
| `cost_usd` | one of the two | A single total, 0 or more, when you have no per-model figures. |
| `cumulative` | no | `true` when the figures are running totals for the session. |

The answer is `{"counted_usd": n, "lease_closed": true|false}`.

## POST /v1/signal

```bash
curl -s -H "authorization: Bearer $SUBGATE_SIGNAL_TOKEN" \
  -d '{"source":"my-sampler","sent_at":1798761600,"windows":[{"kind":"7d","utilization":0.42,"resets_at":4102444800}]}' \
  localhost:8070/v1/signal
```

| Field | Required | Meaning |
|---|---|---|
| `source` | yes | A short plain name for the reporter. |
| `sent_at` | no | When the reporter sent it. Used for the clock-offset gauge. |
| `windows` | yes | 1 to 8 readings. |

Each reading has `kind` (`5h`, `7d` or `7d_scoped`), `utilization` (0 to 1), `resets_at` and optionally `status` (`rejected` when the plan refused a request). A `7d_scoped` reading must carry a `scope`; the other kinds must not. A good answer is `204 No Content`.

## Errors

Every error is `{"error": "<message>"}`.

| Status | Message |
|---|---|
| 400 | `body must be a JSON object`, `consumer is required`, `model is not valid`, `estimate_usd must be 0 or more`, `lease_id and session_id must be short plain ids`, `route must be plan or api`, `each model needs a plain name and a cost_usd of 0 or more`, `send models, or cost_usd of 0 or more`, `source is required`, `windows must list 1 to 8 readings` and the signal window message. |
| 401 | `a valid bearer token is required` |
| 403 | `the token belongs to another consumer`, `a signal token posts signals only` |
| 404 | `unknown consumer` |
| 413 | `request body is too large` |

## Metrics

`GET /metrics` serves these series:

| Series | Type | Meaning |
|---|---|---|
| `subgate_utilization` | gauge | The plan's meter, 0 to 1, by `window`. |
| `subgate_reset_seconds` | gauge | Seconds until the weekly meter resets. |
| `subgate_signal_age_seconds` | gauge | Age of the newest meter reading. |
| `subgate_k` | gauge | Meter rise per dollar of reported use, fitted in quiet hours. |
| `subgate_share_used` | gauge | A consumer's attributed use this week. |
| `subgate_share_allowance` | gauge | A consumer's pace line this week. |
| `subgate_leases_open` | gauge | Admitted jobs not yet reported or expired. |
| `subgate_admit_total` | counter | Admit answers by `consumer`, `decision` and `would`. |
| `subgate_signal_source_total` | counter | Signals received, by `source`. |
| `subgate_clock_offset_seconds` | gauge | Receipt time minus the reporter's own send time, by `source`. |
| `subgate_store_errors_total` | counter | Writes to the state file that failed since start. |
