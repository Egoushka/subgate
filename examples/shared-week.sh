#!/bin/sh
# Half a week gone, two programs and you on one subscription: who used what, and what enforce mode would answer now.
# The jobs are stand-ins that print the result line Claude Code prints, so this needs no account.
# Run from the repository root after `dotnet build src/Subgate -c Release -o out`. Port 8070 must be free.
set -eu
repo=$PWD bin=$PWD/out/Subgate
work=$(mktemp -d)
cd "$work" # the state file lands here, so every run starts clean
"$bin" serve --config "$repo/examples/config.yaml" > serve.log 2>&1 &
server=$!
trap 'kill "$server" 2>/dev/null || true' EXIT
until curl -sf -o /dev/null localhost:8070/healthz; do
  kill -0 "$server" 2>/dev/null || { cat serve.log >&2; exit 1; }
  sleep 0.2
done

reset=$(($(date +%s) + 302400)) # the plan's week resets in 3.5 days
signal='authorization: Bearer example-signal-token-0001' # gitleaks:allow (a public placeholder, see README.md here)
meter() { # the weekly meter, 0 to 1, as `subgate sample` would post it
  curl -sf -H "$signal" localhost:8070/v1/signal \
    -d "{\"source\":\"example\",\"windows\":[{\"kind\":\"7d\",\"utilization\":$1,\"resets_at\":$reset}]}"
}
job() { # consumer, token, cost in USD
  SUBGATE_TOKEN=$2 "$bin" run --consumer "$1" -- echo \
    "{\"type\":\"result\",\"session_id\":\"$1\",\"total_cost_usd\":$3,\"modelUsage\":{\"model-a\":{\"costUSD\":$3}}}" > /dev/null
}

meter 0.10
job example-job example-consumer-token-0001 4.50
job example-automation example-automation-token-0001 0.50
meter 0.40

echo "weekly meter 40%, half the week gone"
printf '%-20s %6s %6s %10s  %s\n' consumer share used "pace line" state
curl -sf localhost:8070/v1/status | python3 -c '
import json, sys
for name, c in json.load(sys.stdin)["consumers"].items():
    row = (name, 100 * c["share"], 100 * c["used"], 100 * c["allowance"], c["state"])
    print("%-20s %5.0f%% %5.0f%% %9.1f%%  %s" % row)'

echo
echo "may the next job start?"
for pair in example-job:example-consumer-token-0001 example-automation:example-automation-token-0001; do
  name=${pair%:*}
  curl -sf -H "authorization: Bearer ${pair#*:}" -d "{\"consumer\":\"$name\"}" localhost:8070/v1/admit |
    python3 -c 'import json, sys
a = json.load(sys.stdin)
print("%-20s decision=%s would=%s" % (sys.argv[1], a["decision"], a["would"]))' "$name"
done

echo
echo "what your Claude Code status line would read:"
echo "{\"rate_limits\":{\"seven_day\":{\"used_percentage\":40,\"resets_at\":$reset}}}" |
  SUBGATE_TOKEN=example-owner-token-0001 "$bin" statusline --consumer you
