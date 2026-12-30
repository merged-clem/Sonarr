# This fork on a UGREEN NAS (Intel, linux/amd64)

A Docker image of this fork, moved to the NAS as one `.tar` file. Nothing is published to a registry.

## Build it (on the Mac)

With Docker Desktop running:

```bash
distribution/docker-fork/build.sh
```

The result is `_artifacts/docker/sonarr-fork-<version>-<commit>-linux-amd64.tar`, about 120 MB.
The image inside is tagged `sonarr-fork:latest` and `sonarr-fork:<version>-<commit>`.

## Before you start

Open your v4 container's settings in the NAS Docker app and write down:

- `PUID`, `PGID`, `UMASK` and `TZ`
- every folder mapping (NAS folder → container folder)
- the network it is on, if you picked one (needed if Sonarr reaches qBittorrent by container name)

## Import the image

The UGREEN menu names below have **not been checked on a NAS**. They come from a third-party
guide, so look for something close.

1. Copy the `.tar` to a shared folder on the NAS.
2. Open the **Docker** app → **Image** → **Local image** → **Import**, and pick the `.tar`.
3. `sonarr-fork` should appear in the image list.

If there is no import button and you have SSH turned on, this is the standard Docker way:

```bash
sudo docker load -i /path/to/the.tar
```

## Move from Sonarr v4

Sonarr v5 is still in beta, and its database cannot be opened by v4 again. Your v4 folder is your
way back, so never point this container at it.

1. In v4: **System → Backup → Backup Now**, then click the new backup to download the zip.
2. **Stop the v4 container** and turn off its automatic restart. Do not delete it or its folder.
   Two Sonarrs working on the same downloads and library will fight each other.
3. Make a **new, empty** config folder, for example `docker/sonarr-fork/config`.
4. Create a container from `sonarr-fork:latest`:
   - port: NAS `8990` → container `8989`
   - `/config`: the new folder
   - media and download folders: **exactly** the same mappings as v4
   - `PUID`, `PGID`, `UMASK`, `TZ`: the same as v4
   - the same network as v4, and restart policy "unless stopped"

   [`compose.yaml`](compose.yaml) says the same thing, if you prefer to create it as a compose
   project (that screen has not been checked either).
5. Open the container's log and find the line `created 'sonarr' with the password: …`.
6. Open `http://<NAS address>:8990` and sign in as `sonarr` with that password.
7. **System → Backup → Restore Backup**, choose the zip, restore, and let Sonarr restart.
8. Sign in again with your **v4** username and password.

As soon as it restarts, this Sonarr starts working with your v4 settings: it searches, grabs and
imports. Then check **System → Status** (version `5.0.9000.x`), test your download client under
**Settings → Download Clients**, and open a series to see that its files are there.

### What changes after the restore

- **Other apps** (Prowlarr, Overseerr/Jellyseerr, dashboards) need the new port. The API key is
  the same as in v4. If you had a URL base, it still applies.
- **Removed in v5:** Kometa metadata files and IMDb lists. Those settings are dropped.
- The port inside the container is fixed at 8989. Change the NAS side of the mapping instead.
- Custom scripts run in an Ubuntu-based image with `bash` and `curl`, but no Python.
  linuxserver.io "Docker mods" do not work.

## Paths and hardlinks

Sonarr stores full paths, so keep the container paths the same as in v4. If v4 saw your shows at
`/data/tv`, this container must too.

Hardlinks only work when downloads and library are inside **one** mapping, such as
`/volume1/data` → `/data` holding both `/data/torrents` and `/data/tv`. Two separate mappings
make Sonarr copy instead, even when both folders are on the same disk. If that is how v4 is set
up, move over first and reorganise the folders later. qBittorrent must see downloads at the same
path as Sonarr, or you need the remote path mapping you had in v4.

## Go back to v4

1. Stop the fork's container and turn off its automatic restart.
2. Start the old v4 container. Its config is as you left it.
3. Change Prowlarr and friends back to the old port.

v4 knows nothing about what happened in the meantime. Check **Activity → Queue** before it imports
anything, and run **Series → Update All** so it sees files that were added, renamed or removed.

## Update the fork

Back up first (**System → Backup**), build a new `.tar`, import it, then delete the container and
create it again with the same settings and the same config folder. Restarting the old container
is not enough: it keeps using the old image.

Sonarr's own updater is off and cannot replace the fork with an official release.

## What is set for you

Analytics are off and the updater is set to Docker, whatever a restored backup says. Sonarr still
contacts its online services for show information, update checks and notices. An error that
happens during startup, before settings are read, could still send a crash report.
