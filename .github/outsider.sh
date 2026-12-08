#!/usr/bin/env bash
# Clean-install check: acts as a stranger on a bare machine. Fresh HOME, an empty working directory, a bare PATH, nothing
# from this checkout. subgate is published as a container image; this takes that image from the registry without Docker
# (the layers are plain tarballs, checked against their digests), starts the service on a throwaway config, asks it once
# and runs `subgate doctor`. Exit 0 only when every step worked. No published release is a failure, not a skip.
# Optional: GH_TOKEN raises the GitHub API rate limit; it is never required.
set -euo pipefail

REPO=Egoushka/subgate
IMAGE=egoushka/subgate
REGISTRY=https://ghcr.io

fail() { echo "OUTSIDER-FAIL: $*" >&2; exit 1; }

work=$(mktemp -d)
server=
cleanup() {
  [ -z "$server" ] || kill "$server" 2>/dev/null || true
  chmod -R u+rwX "$work" 2>/dev/null || true
  rm -rf "$work"
}
trap cleanup EXIT

export HOME="$work/home"
mkdir -p "$HOME" "$work/empty" "$work/root"
cd "$work/empty"
export PATH=/usr/local/bin:/usr/bin:/bin
unset XDG_CONFIG_HOME XDG_DATA_HOME XDG_CACHE_HOME XDG_STATE_HOME

for tool in curl tar gzip sed; do
  command -v "$tool" >/dev/null || fail "$tool is required on the machine"
done
if command -v sha256sum >/dev/null; then
  sha256() { sha256sum "$1" | cut -d' ' -f1; }
elif command -v shasum >/dev/null; then
  sha256() { shasum -a 256 "$1" | cut -d' ' -f1; }
else
  fail "sha256sum or shasum is required on the machine"
fi

auth=()
[ -z "${GH_TOKEN:-}" ] || auth=(-H "Authorization: Bearer $GH_TOKEN")

echo "== latest release of $REPO"
code=$(curl -sS -o "$work/latest.json" -w '%{http_code}' ${auth[@]+"${auth[@]}"} \
  -H 'Accept: application/vnd.github+json' "https://api.github.com/repos/$REPO/releases/latest") \
  || fail "could not reach the GitHub API"
case "$code" in
  200) ;;
  404) fail "$REPO has no published release yet; there is nothing to install" ;;
  403 | 429) fail "GitHub API rate limit (HTTP $code); set GH_TOKEN and retry" ;;
  *) fail "GitHub API answered HTTP $code" ;;
esac
tag=$(sed -n 's/.*"tag_name": *"\([^"]*\)".*/\1/p' "$work/latest.json" | head -n 1)
[ -n "$tag" ] || fail "the latest release has no tag_name"
version=${tag#v}
echo "latest: $tag (image $IMAGE:$version)"

case "$(uname -m)" in
  x86_64 | amd64) arch=amd64 ;;
  aarch64 | arm64) arch=arm64 ;;
  *) fail "no image for the machine type $(uname -m)" ;;
esac
[ "$(uname -s)" = Linux ] || fail "the image holds a Linux binary; this machine is $(uname -s)"

echo "== pull $IMAGE:$version for linux/$arch from the registry"
registry_token=$(curl -fsS "$REGISTRY/token?service=ghcr.io&scope=repository:$IMAGE:pull" \
  | sed -n 's/.*"token": *"\([^"]*\)".*/\1/p') || fail "the registry gave no pull token"
[ -n "$registry_token" ] || fail "the registry gave no pull token"

manifest() { # <reference>: print the manifest the registry holds under a tag or digest
  curl -fsS -H "Authorization: Bearer $registry_token" \
    -H 'Accept: application/vnd.oci.image.index.v1+json, application/vnd.oci.image.manifest.v1+json, application/vnd.docker.distribution.manifest.list.v2+json, application/vnd.docker.distribution.manifest.v2+json' \
    "$REGISTRY/v2/$IMAGE/manifests/$1"
}

index=$(manifest "$version") || fail "the registry has no image $IMAGE:$version"
# An index lists one manifest per platform: the digest line comes before its platform lines.
digest=$(printf '%s\n' "$index" | tr -d '\n ' | sed 's/},{/}\n{/g' \
  | sed -n "s/.*\"digest\":\"\\(sha256:[0-9a-f]*\\)\".*\"architecture\":\"$arch\",\"os\":\"linux\".*/\\1/p" | head -n 1)
if [ -n "$digest" ]; then
  image_manifest=$(manifest "$digest") || fail "the registry has no manifest $digest"
else
  image_manifest=$index
fi

layers=$(printf '%s\n' "$image_manifest" | tr -d '\n ' | sed 's/.*"layers":\[//; s/\].*//' \
  | grep -o '"digest":"sha256:[0-9a-f]*"' | sed 's/"digest":"//; s/"$//')
[ -n "$layers" ] || fail "the image manifest lists no layers"
printf '%s\n' "$image_manifest" | grep -q 'tar+zstd' && fail "the image layers are zstd compressed; this check reads gzip layers"

for layer in $layers; do
  blob="$work/${layer#sha256:}.tar.gz"
  curl -fsSL -H "Authorization: Bearer $registry_token" -o "$blob" "$REGISTRY/v2/$IMAGE/blobs/$layer" \
    || fail "could not download layer $layer"
  [ "$(sha256 "$blob")" = "${layer#sha256:}" ] || fail "layer $layer does not match its digest; refusing to use it"
  tar -xzf "$blob" -C "$work/root" --no-same-owner --no-same-permissions 2>/dev/null \
    || tar -xzf "$blob" -C "$work/root" --no-same-owner \
    || fail "could not unpack layer $layer"
  rm -f "$blob"
done

bin="$work/root/app/subgate"
[ -f "$bin" ] || fail "the image has no /app/subgate"
chmod u+x "$bin"
export LD_LIBRARY_PATH="$work/root/app"

echo "== version"
"$bin" --version

echo "== first run: make two tokens, serve on loopback, ask once"
token_out=$("$bin" token new outsider 2>/dev/null)
consumer_token=$(printf '%s\n' "$token_out" | sed -n 's/^token: //p')
consumer_hash=$(printf '%s\n' "$token_out" | sed -n 's/^token_sha256: //p')
signal_out=$("$bin" token new signal 2>/dev/null)
signal_hash=$(printf '%s\n' "$signal_out" | sed -n 's/^token_sha256: //p')
[ -n "$consumer_token" ] && [ -n "$consumer_hash" ] && [ -n "$signal_hash" ] || fail "'subgate token new' printed no token"

# Any free local port: a connect that fails means nobody listens there.
port=
until [ -n "$port" ]; do
  p=$((20000 + RANDOM % 30000))
  if ! (exec 3<>"/dev/tcp/127.0.0.1/$p") 2>/dev/null; then port=$p; fi
done

mkdir -p "$work/state"
cat > "$work/subgate.yaml" <<YAML
listen: 127.0.0.1:$port
state: $work/state/subgate.db
owner: outsider
signal:
  token_sha256: "$signal_hash"
consumers:
  - name: outsider
    share: 50
    token_sha256: "$consumer_hash"
YAML

"$bin" serve --config "$work/subgate.yaml" > "$work/serve.log" 2>&1 &
server=$!
url="http://127.0.0.1:$port"
until curl -sf "$url/healthz" >/dev/null 2>&1; do
  kill -0 "$server" 2>/dev/null || { cat "$work/serve.log" >&2; fail "subgate serve stopped before it answered /healthz"; }
  sleep 1
done
answer=$(curl -sf -H "authorization: Bearer $consumer_token" -d '{"consumer":"outsider"}' "$url/v1/admit") \
  || fail "/v1/admit did not answer 200"
echo "admit: $answer"
case "$answer" in *allow*) ;; *) fail "/v1/admit did not say allow in observe mode" ;; esac

echo "== doctor"
set +e
SUBGATE_URL="$url" "$bin" doctor --config "$work/subgate.yaml"
status=$?
set -e
case "$status" in
  0) ;;
  64) fail "release $tag has no 'subgate doctor' command yet" ;;
  *) fail "subgate doctor reported a failed check (exit $status)" ;;
esac
echo "outsider: OK"
