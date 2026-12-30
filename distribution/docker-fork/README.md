# This fork on a UGREEN NAS (Intel, linux/amd64)

A Docker image of this fork. Every push to `develop` publishes it to Docker Hub, and the NAS can
update itself from there.

| Tag | What it is |
| --- | --- |
| `<user>/sonarr:latest` | the newest commit on `develop` that passed the checks |
| `<user>/sonarr:<commit>` | one build, named after the first 10 characters of its commit |

The Docker Hub repository holds only the built app. Your settings, API key and database stay in
`/config` on the NAS.

## Publishing (set up once)

The workflow is [`.github/workflows/docker-fork.yml`](../../.github/workflows/docker-fork.yml). It
runs the backend unit tests and the frontend lint and type checks, then builds and pushes. It does
not run the integration, Postgres, Windows or macOS tests. A failed check publishes nothing, so
`latest` stays where it was.

1. On Docker Hub, create a **public** repository named `sonarr`, then a personal access token with
   **Read & Write** access.
2. On the GitHub fork, open the **Actions** tab. If it asks, enable workflows.
3. Upstream's **Build** workflow would also run on every push, for all platforms. Turn it off:

   ```bash
   gh workflow disable build_v5.yml -R merged-clem/Sonarr
   ```

   If it says there is no such workflow, GitHub has not listed it yet: push first, then run the
   command and cancel the Build run that started.

4. Add the two secrets. Each command asks for the value:

   ```bash
   gh secret set DOCKERHUB_USERNAME -R merged-clem/Sonarr
   ```

   ```bash
   gh secret set DOCKERHUB_TOKEN -R merged-clem/Sonarr
   ```

5. Push `develop`. To publish again without a new commit:

   ```bash
   gh workflow run docker-fork.yml -R merged-clem/Sonarr --ref develop
   ```

## Before you start

Open your v4 container's settings in the NAS Docker app and write down:

- `PUID`, `PGID`, `UMASK` and `TZ`
- every folder mapping (NAS folder → container folder)
- the network it is on, if you picked one (needed if Sonarr reaches qBittorrent by container name)

## Move from Sonarr v4

Sonarr v5 is still in beta, and its database cannot be opened by v4 again. Your v4 folder is your
way back, so never point this container at it.

1. In v4: **System → Backup → Backup Now**, then click the new backup to download the zip.
2. **Stop the v4 container** and turn off its automatic restart. Do not delete it or its folder.
   Two Sonarrs working on the same downloads and library will fight each other.
3. Make a **new, empty** config folder, for example `docker/sonarr-fork/config`.
4. In the NAS **Docker** app, create a project from [`compose.yaml`](compose.yaml). Replace
   `DOCKERHUB_USERNAME` and every value marked "match v4":
   - port: NAS `8990` → container `8989`
   - `/config`: the new folder
   - media and download folders: **exactly** the same mappings as v4
   - `PUID`, `PGID`, `UMASK`, `TZ`: the same as v4
   - the same network as v4, if it had one

   The UGREEN screens have **not been checked on a NAS**, so the names there may differ.
5. Open the `sonarr-fork` log and find the line `created 'sonarr' with the password: …`.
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

## Updates

### Back up first

A new image can upgrade the database when it starts, and an older image may then fail to use it.
**Nothing takes a backup before a Docker update.** Sonarr's own scheduled backup runs only every
7 days unless you change it:

- **Settings → General → Backups** (turn on **Show Advanced** if you do not see it): set the
  interval to `1` day.
- Backups are written inside `/config`, so also copy them off that disk now and then, or include
  the config folder in the NAS's own backup.

### Automatic

The `sonarr-fork-updater` service in [`compose.yaml`](compose.yaml) is
[Watchtower, the maintained fork](https://github.com/nicholas-fedor/watchtower). Every day at
04:30 it looks for a newer `latest`, and if there is one it pulls it and recreates the container
with the same settings. Its log shows what it did. It does not undo an update that fails to start.

- It is limited to `sonarr-fork` by the `command` line. **Do not remove that line**, or it updates
  every container on the NAS.
- It has the Docker socket, which is full control of Docker on the NAS.
- Whatever reaches `latest` runs on the NAS within a day. Protect your GitHub and Docker Hub
  accounts and the token accordingly.

### By hand instead

Delete the `sonarr-fork-updater` service. UGREEN's Docker app can check for new images itself:
turn on **Image update detection** under the Docker app's **Management** page (UGREEN documents it
for [detection and notices](https://support.ugnas.com/detail/article/en-US/236)). When the project
shows an update, take a backup, then use the update option there. This has not been tried on a NAS.

Restarting a container is never enough: it keeps using the old image.

Sonarr's own updater is off and cannot replace the fork with an official release.

## Stay on one build, or go back to one

Set the image in the compose project to a commit tag and redeploy it:

```yaml
    image: DOCKERHUB_USERNAME/sonarr:1a2b3c4d5e
```

The tags are listed on Docker Hub. The updater leaves a commit tag alone unless that same tag is
published again. Set `:latest` again to resume updates.

Going **back** to an older build may also need the database from before the update. If the older
build does not start, or its log shows database errors:

1. Stop the container. Move the config folder aside (do not delete it) and make a new, empty one.
2. Start the older build, sign in as `sonarr` with the password from its log, then use
   **System → Backup → Restore Backup** with a zip made **before** the update.

The zips are in `Backups` inside the old config folder. Anything that happened after the backup is
not in it: check **Activity → Queue**, and run **Series → Update All**.

## Go back to v4

1. Stop the `sonarr-fork` project (both containers) and turn off its automatic restart.
2. Start the old v4 container. Its config is as you left it.
3. Change Prowlarr and friends back to the old port.

v4 knows nothing about what happened in the meantime. Check **Activity → Queue** before it imports
anything, and run **Series → Update All** so it sees files that were added, renamed or removed.

## Build a .tar by hand (without Docker Hub)

With Docker Desktop running on the Mac:

```bash
distribution/docker-fork/build.sh
```

The result is `_artifacts/docker/sonarr-fork-<version>-<commit>-linux-amd64.tar`, about 120 MB.
Import it in the NAS Docker app (**Image → Local image → Import**, not checked on a NAS), or with
SSH: `sudo docker load -i /path/to/the.tar`. Then use `sonarr-fork:latest` as the image, add
`pull_policy: never`, and leave the updater service out.

## What is set for you

Analytics are off and the updater is set to Docker, whatever a restored backup says. Sonarr still
contacts its online services for show information, update checks and notices. An error that
happens during startup, before settings are read, could still send a crash report.
