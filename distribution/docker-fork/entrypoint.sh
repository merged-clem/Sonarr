#!/bin/bash
# Runs Sonarr as PUID:PGID, like the linuxserver.io image, and keeps it as tini's direct child.
set -e

PUID=${PUID:-911}
PGID=${PGID:-911}
umask "${UMASK:-022}"
export HOME=/config

run=(/app/sonarr/bin/Sonarr -nobrowser -data=/config)

# Started with "user:" or --user: there is nothing to switch or chown
if [ "$(id -u)" != 0 ]; then
    exec "${run[@]}"
fi

if ! [[ "$PUID" =~ ^[0-9]+$ && "$PGID" =~ ^[0-9]+$ ]]; then
    echo "PUID and PGID must be numbers, got PUID=$PUID PGID=$PGID" >&2
    exit 1
fi

# Only /config is touched; media and download folders are never chowned
find /config -xdev \( ! -user "$PUID" -o ! -group "$PGID" \) -exec chown -h "$PUID:$PGID" {} +

# Group 100 (users) matches the linuxserver.io user; anything from group_add is kept
groups=$( (id -G | tr ' ' '\n'; echo 100) | grep -vx 0 | sort -un | paste -sd, -)

echo "Starting Sonarr fork as $PUID:$PGID (umask $(umask), TZ ${TZ:-unset})"
exec setpriv --reuid="$PUID" --regid="$PGID" --groups="$groups" "${run[@]}"
