# Caddy with the DuckDNS plugin, for HTTPS in front of the tracker (see Caddyfile). Built and published by
# .github/workflows/caddy-image.yml as ghcr.io/<owner>/media-renamer-caddy, and again each month for Caddy's updates.
# Go builds for the target (amd64 or arm64) from the build machine itself, so no emulation is needed: much faster.
FROM --platform=$BUILDPLATFORM caddy:2-builder AS build
ARG TARGETOS
ARG TARGETARCH
RUN GOOS=$TARGETOS GOARCH=$TARGETARCH xcaddy build --with github.com/caddy-dns/duckdns

FROM caddy:2
COPY --from=build /usr/bin/caddy /usr/bin/caddy
COPY Caddyfile /etc/caddy/Caddyfile

# Fails the build when the Caddyfile is wrong (with stand-in values; nothing is contacted).
RUN TRACKER_DOMAIN=example.duckdns.org DUCKDNS_TOKEN=stand-in HTTPS_PORT=8443 \
    caddy validate --config /etc/caddy/Caddyfile --adapter caddyfile
