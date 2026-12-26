# The tracker service image. Build from the repository root:
#   docker build -f src/MediaRenamer.Tracker/Dockerfile -t media-renamer-tracker .
# The build stage runs on the build machine and cross-compiles for the target (amd64 or arm64), so no emulation is needed.

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src

# Project files first, so the package restore is cached until a project file changes.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/MediaRenamer.Core/MediaRenamer.Core.csproj src/MediaRenamer.Core/
COPY src/MediaRenamer.Providers/MediaRenamer.Providers.csproj src/MediaRenamer.Providers/
COPY src/MediaRenamer.Tracker/MediaRenamer.Tracker.csproj src/MediaRenamer.Tracker/
RUN dotnet restore src/MediaRenamer.Tracker/MediaRenamer.Tracker.csproj -a $TARGETARCH

COPY src/MediaRenamer.Core/ src/MediaRenamer.Core/
COPY src/MediaRenamer.Providers/ src/MediaRenamer.Providers/
COPY src/MediaRenamer.Tracker/ src/MediaRenamer.Tracker/
# The commit the image is built from (the workflow passes it), shown with the version on the Settings page.
ARG SOURCE_REVISION=""
RUN dotnet publish src/MediaRenamer.Tracker/MediaRenamer.Tracker.csproj -c Release -a $TARGETARCH --no-restore -o /app \
    -p:SourceRevisionId=$SOURCE_REVISION

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .

# The database lives on a volume; the service runs as the image's non-root "app" user.
RUN mkdir /data && chown app /data
VOLUME /data
ENV ASPNETCORE_HTTP_PORTS=8080 \
    Tracker__DatabasePath=/data/tracker.db
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "MediaRenamer.Tracker.dll"]
