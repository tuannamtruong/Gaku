# syntax=docker/dockerfile:1
#
# Create environment to run osm-regionctl.sh.
# Build context: this folder.

# bookworm ships osm2pgsql, which has the flex output and object:as_linestring() that hiking-path.lua uses.
FROM debian:bookworm-slim

ARG GIT_COMMIT=unknown
ARG BUILD_NUMBER=local
ARG BUILD_TIMESTAMP=unknown
LABEL org.opencontainers.image.revision="${GIT_COMMIT}" \
      org.opencontainers.image.version="${BUILD_NUMBER}" \
      org.opencontainers.image.created="${BUILD_TIMESTAMP}"

# Install dependencies for osm-regionctl.sh.
RUN apt-get update \
 && apt-get install -y --no-install-recommends ca-certificates curl osmium-tool osm2pgsql postgresql-client \
 && rm -rf /var/lib/apt/lists/*

RUN useradd --uid 1000 --create-home importer \
 && mkdir /work && chown importer /work

WORKDIR /app
COPY osm-regionctl.sh hiking-path.lua swap.sql purge.sql ./
RUN chmod 0555 osm-regionctl.sh

USER importer
ENV WORK_DIR=/work
ENTRYPOINT ["/app/osm-regionctl.sh"]
CMD ["import"]
