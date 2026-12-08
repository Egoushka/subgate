# syntax=docker/dockerfile:1
# Publishes the Native AOT binary (ADR 0002) on the SDK image, then runs it on a
# minimal runtime-deps base. The push to ghcr.io/egoushka/subgate belongs to #6.

ARG DOTNET_SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:11.0-resolute-aot
ARG DOTNET_RUNTIME_DEPS_IMAGE=mcr.microsoft.com/dotnet/runtime-deps:11.0-resolute-chiseled

FROM ${DOTNET_SDK_IMAGE} AS build
ARG TARGETARCH
WORKDIR /src

COPY Directory.Build.props subgate.slnx ./
# The engine's source until pace/v0.1.0 is on nuget.org (ADR 0004): pinned in external/pace.ref.
COPY external/pace.ref external/pace.ref
COPY scripts/fetch-pace.sh scripts/fetch-pace.sh
RUN scripts/fetch-pace.sh
COPY src/Subgate/Subgate.csproj src/Subgate/
COPY src/Subgate.Providers.Anthropic/Subgate.Providers.Anthropic.csproj src/Subgate.Providers.Anthropic/
RUN case "$TARGETARCH" in \
      amd64) echo linux-x64 ;; \
      arm64) echo linux-arm64 ;; \
      *) echo "unsupported TARGETARCH: $TARGETARCH" >&2; exit 1 ;; \
    esac > /tmp/rid
RUN dotnet restore src/Subgate/Subgate.csproj -r "$(cat /tmp/rid)"

RUN mkdir /data

COPY src/Subgate/ src/Subgate/
COPY src/Subgate.Providers.Anthropic/ src/Subgate.Providers.Anthropic/
RUN dotnet publish src/Subgate/Subgate.csproj \
      -c Release \
      -r "$(cat /tmp/rid)" \
      --no-restore \
      -o /app/publish

FROM ${DOTNET_RUNTIME_DEPS_IMAGE} AS runtime
WORKDIR /app
COPY --from=build /app/publish/Subgate ./subgate
# Microsoft.Data.Sqlite loads its native library from beside the binary.
COPY --from=build /app/publish/libe_sqlite3.so ./
# The state directory: the config's `state:` points inside it (e.g. /data/subgate.db) and a volume mounts over it.
# The image has no shell, so the directory is made in the build stage and handed to the runtime user (uid 1654).
COPY --from=build --chown=1654:1654 /data /data
EXPOSE 8070
ENTRYPOINT ["/app/subgate"]
