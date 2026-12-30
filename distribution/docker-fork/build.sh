#!/usr/bin/env bash
# Builds the fork's linux/amd64 image and writes it to one .tar. Only Docker and git are needed.
# usage: distribution/docker-fork/build.sh      output: _artifacts/docker/
# The publish workflow also runs this: IMAGE renames the image and SAVE_TAR=0 skips the .tar.
set -euo pipefail
cd "$(dirname "$0")/../.."

sha=$(git rev-parse --short=10 HEAD)
[ -z "$(git status --porcelain)" ] || sha="$sha-dirty"
# 5.0.9000.<days from 2026-01-01 to the commit>. Stays in the range Sonarr accepts as a release build.
version="5.0.9000.$(( ($(git log -1 --format=%ct) - 1767225600) / 86400 ))"
image=${IMAGE:-sonarr-fork}
out=_artifacts/docker
tar="$out/sonarr-fork-$version-$sha-linux-amd64.tar"

DOCKER_BUILDKIT=1 docker build --platform linux/amd64 --provenance=false \
  -f distribution/docker-fork/Dockerfile \
  --build-arg VERSION="$version" --build-arg PACKAGE_VERSION="$version-$sha" \
  -t "$image:$version-$sha" -t "$image:latest" .

[ "${SAVE_TAR:-1}" = 1 ] || exit 0

mkdir -p "$out"
docker save -o "$tar" "$image:$version-$sha" "$image:latest"
echo "Wrote $tar ($(du -h "$tar" | cut -f1))"
