# Image of this fork for a linux/amd64 NAS. Build it with ./build.sh.
# The build stages run on the build machine and cross-publish to linux-x64.

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0.405-noble AS backend
ARG VERSION=5.0.9000.0
WORKDIR /src
COPY .editorconfig global.json LICENSE.md ./
COPY Logo Logo
COPY src src
# Keep VERSION below major 10 and revision 10000, otherwise RuntimeInfo treats the build
# as unofficial and sends Sentry reports whatever the analytics setting says.
RUN dotnet msbuild -restore src/Sonarr.sln -p:SelfContained=true -p:Configuration=Release -p:Platform=Posix \
      -p:RuntimeIdentifiers=linux-x64 -p:EnableWindowsTargeting=true -p:RunAnalyzers=false -p:EnforceCodeStyleInBuild=false \
      -p:AssemblyVersion=$VERSION -p:AssemblyConfiguration=fork -t:PublishAllRids -v:minimal -nologo \
 && mkdir /app \
 && cp -r _output/net10.0/linux-x64/publish/. /app/ \
 && cp LICENSE.md /app/ \
 && rm -f /app/ServiceInstall* /app/ServiceUninstall* /app/Sonarr.Windows.* \
 && chmod +x /app/Sonarr /app/ffprobe

FROM --platform=$BUILDPLATFORM node:24.19.0-bookworm-slim AS frontend
WORKDIR /src
COPY .yarnrc package.json yarn.lock ./
RUN yarn install --frozen-lockfile --network-timeout 600000
COPY index.html tsconfig.json vite.config.ts ./
COPY frontend frontend
RUN yarn build

FROM mcr.microsoft.com/dotnet/runtime-deps:10.0-noble
ARG PACKAGE_VERSION=unknown
RUN apt-get update \
 && apt-get install -y --no-install-recommends curl tini tzdata \
 && rm -rf /var/lib/apt/lists/*

# Sonarr.Update is deliberately left out, so nothing in the image can replace the app.
COPY --from=backend /app /app/sonarr/bin
COPY --from=frontend /src/_output/UI /app/sonarr/bin/UI
RUN printf '%s\n' \
      "PackageVersion=$PACKAGE_VERSION" \
      "PackageAuthor=personal fork" \
      "UpdateMethod=docker" \
      "UpdateMethodMessage=This is a personal fork. To update it, pull the new Docker image and recreate the container." \
      "Branch=develop" \
      > /app/sonarr/package_info
COPY --chmod=755 distribution/docker-fork/entrypoint.sh /entrypoint.sh

# These environment values win over config.xml, including one restored from a backup.
# "Docker" is case-sensitive here.
ENV PUID=911 PGID=911 UMASK=022 TZ=Etc/UTC \
    Sonarr__App__InstanceName="Sonarr Fork" \
    Sonarr__App__LaunchBrowser=false \
    Sonarr__Log__AnalyticsEnabled=false \
    Sonarr__Server__Port=8989 \
    Sonarr__Update__Mechanism=Docker \
    Sonarr__Update__Automatically=false \
    COMPlus_EnableDiagnostics=0

LABEL org.opencontainers.image.title="Sonarr (personal fork)" \
      org.opencontainers.image.version="$PACKAGE_VERSION" \
      org.opencontainers.image.licenses="GPL-3.0" \
      org.opencontainers.image.source="https://github.com/merged-clem/Sonarr"

EXPOSE 8989
VOLUME /config
# -L follows the redirect Sonarr sends when a URL base is configured
HEALTHCHECK --interval=30s --timeout=10s --start-period=120s --retries=3 \
  CMD curl -fsSL -o /dev/null --max-time 8 http://127.0.0.1:8989/ping || exit 1
ENTRYPOINT ["/usr/bin/tini", "--", "/entrypoint.sh"]
