# Media Renamer

A Windows app that renames TV show, anime, movie and music files into Jellyfin-friendly names
(`Show - S01E01 - Episode Title.mkv`) and can move them into your Jellyfin library. A small tracker service for the
home server keeps track of watched and upcoming episodes, with web pages for the phone.

## Install

Download **`MediaRenamer-win-Setup.exe`** from [Releases](../../releases) and run it. It installs for your user only
(no admin), adds a Start menu entry and an uninstall entry, and installs the .NET 10 Desktop Runtime first when it's
missing. It runs on Windows 10 (1809 or later) and 11. The installer isn't code-signed, so Windows SmartScreen may warn
the first time: **More info → Run anyway**.

The installed app updates itself: it looks for a new release at start and once a day, downloads it in the background,
and Settings → About offers **Restart to update** (it never restarts by itself, and not while files are being renamed).
Settings, History and the watch list live in `%AppData%\MediaRenamer`, outside the install folder, so updates and
uninstalling leave them alone; uninstalling removes the Explorer menu and Start with Windows.

To run it without installing, download `MediaRenamer.exe` instead (needs the
[.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) x64); that copy doesn't update itself.

**Jellyfin:** the app itself only names files and folders the way Jellyfin reads them (`[tmdbid-…]` folder tags), so
it doesn't depend on Jellyfin's version. The optional tracker server talks to Jellyfin and needs **Jellyfin 10.9 or
newer** (tested up to 12.4); it refuses to connect to an older one, and Settings → Tracker server shows the version it
found. The range is kept in `src/MediaRenamer.Core/Tracking/JellyfinSupport.cs`.

## Requirements to build

- Windows 10 or 11
- .NET 10 SDK

## Making a release

Tag a version and push the tag: the Release workflow (`.github/workflows/release.yml`) checks the format, runs every
test, publishes `MediaRenamer.exe` with that version, packs it with [Velopack](https://velopack.io) (`vpk`, the same
version as the Velopack package), and makes a GitHub Release with the installer, the update packages (with a delta
from the last release) and the exe on its own, with notes made from the commits. A tag with a dash
(`v1.1.0-beta.1`) makes a pre-release; installed betas update to newer betas and releases, others only to releases
unless Settings → About → "Include beta versions" is on.

```
git tag v1.0.0
git push origin v1.0.0
```

## Build and run

In VS Code (with the C# Dev Kit extension), press **F5** to build and start the app under the debugger.
**Ctrl+Shift+B** builds, and *Terminal → Run Task* has `test`, `publish` and `watch` (rebuilds and restarts the app when code changes).

From a terminal:

```
dotnet build MediaRenamer.slnx
dotnet run --project src/MediaRenamer.App
```

Files or folders passed on the command line are added to the rename list:
`dotnet run --project src/MediaRenamer.App -- "D:\Downloads\Show"`. Settings → Windows integration can also add
"Rename with Media Renamer" to Explorer's right-click menu for folders and video files (per user, no administrator; on
Windows 11 under "Show more options"). The entry points at the exe that turned it on, so a debug build writes its own
path; the published exe writes its path again at each start.

The app keeps its settings, cache and history in `%AppData%\MediaRenamer`. To try it with a clean slate
(for example to see the first-run setup again) without touching that folder, point it somewhere else:

```
$env:MEDIARENAMER_DATA_DIR = "$env:TEMP\mr-test"; dotnet run --project src/MediaRenamer.App; Remove-Item Env:MEDIARENAMER_DATA_DIR
```

## Tests

```
dotnet test MediaRenamer.slnx
```

Tests that talk to the real TMDB are skipped unless a key is set (PowerShell):

```
$env:TMDB_API_KEY = "<your key>"; dotnet test MediaRenamer.slnx; Remove-Item Env:TMDB_API_KEY
```

## Tracker server (phase 2)

`src/MediaRenamer.Tracker` is an ASP.NET Core service that runs in Docker on the NAS and keeps track of the library. It is
configured with environment variables (`Tracker__AccessKey` is required; see `TrackerOptions.cs`).

Run it on the PC without Docker:

```
$env:Tracker__AccessKey = "dev-key"; dotnet run --project src/MediaRenamer.Tracker
```

Build and run the image locally (Docker Desktop):

```
docker build -f src/MediaRenamer.Tracker/Dockerfile -t media-renamer-tracker:dev .
docker run --rm -p 18085:8080 -e Tracker__AccessKey=dev-key media-renamer-tracker:dev
```

Then in the app: Settings → Tracker server, address `localhost:18085`, key `dev-key`, Test and save.

Pushing to `main` builds the image for amd64 and arm64 and publishes it to `ghcr.io/johnnyarza/media-renamer-tracker`
(`.github/workflows/tracker-image.yml`). To deploy on OMV, copy `deploy/docker-compose.yml` and `deploy/.env.example` (as
`.env`, with your own keys; never commit it), set the media paths, then `docker compose up -d`.

Updating the tracker: in the folder with `docker-compose.yml`, run `docker compose pull`, then `docker compose up -d`
(or let Watchtower do it). The tracker reports an API level (`TrackerApiLevel` in Core); when the desktop app needs a
newer tracker than the one running, the line at the bottom of its menu says "Tracker needs updating", and the tracker's
Settings page shows its version and the commit it was built from.

Web pages (Blazor Server, `Components/`): open the tracker's address in a browser (`http://<server>:8085`) and sign in with the
Jellyfin user the tracker is connected to (connect it first in the app: Settings → Tracker server → Jellyfin). Library shows
the shows and movies with posters and filters; a show's page lists its seasons and episodes, with watched ticks (written to
Jellyfin), monitored seasons and "Refresh from TMDB". Upcoming lists the next episodes by day (and recently aired ones that aren't in
the library); Missing lists aired episodes without a file by show, with Unmonitor. "Add show or movie" on the Library page
searches TMDB and tracks something that isn't in the library (watched elsewhere, or wanted later): its ticks stay on the tracker,
it is never missing, and when its files arrive the scan joins them to it and sends the ticks to Jellyfin; the app's Move
dialog says so beforehand. Settings shows the tracker's status and
sets how often it scans and syncs. On a phone the pages have tabs at the bottom; in the desktop app they open on the
Tracker screen (WebView2), with tabs on top. The sign-in cookie lasts 30 days and ends when Jellyfin is disconnected.
Upcoming has a List and a Calendar view (a month, Monday first; dots per day on a phone).

Notifications: when a monitored episode airs and isn't in the library (or a show added by hand airs), the tracker makes one
notification per show and day (checked every 15 minutes; only today's and yesterday's episodes, so nothing old floods in).
They go to the phone through ntfy and to the desktop app, which shows them as Windows notifications while it runs in the
tray (app: Settings → Windows integration; "Start with Windows" starts it in the tray).

### Phone: notifications and access away from home

1. **ntfy** (phone notifications). `deploy/docker-compose.yml` has an `ntfy` service on port 8090; set `NTFY_BASE_URL` to
   `http://<server-lan-ip>:8090`, then `docker compose up -d`. On the phone, install the ntfy app (F-Droid or Google Play),
   tap +, choose a topic name that is hard to guess (anyone who can reach the server and knows the topic can read it), tick
   "Use another server" and enter `http://<server-lan-ip>:8090`. Turn on "Instant delivery" in the app's settings, so
   messages arrive without Google's push service. In the tracker: Settings → Notifications, tick "Phone, through ntfy",
   server `http://<server-lan-ip>:8090`, the same topic, Save, then "Send test notification".
2. **Away from home**: use a VPN into the home network instead of opening router ports. With WireGuard (on the router or
   the server) the phone reaches the server at its LAN address, so the tracker (`http://<server-lan-ip>:8085`, or the
   HTTPS address below) and the ntfy subscription work the same at home and away; nothing else to change. Note that ntfy's instant
   delivery needs the VPN to be on to receive messages away from home (messages wait 12 hours on the server, so they
   arrive when it reconnects).
3. Without a VPN of your own, Tailscale works too: on the OMV server, over SSH,
   `curl -fsSL https://tailscale.com/install.sh | sh`, then `sudo tailscale up`; install the Tailscale app on the phone with
   the same account, and use the server's Tailscale address (`tailscale ip -4`) instead of the LAN address in all the
   places above. Links in notifications open the address the tracker's Notifications card was last saved from.

### HTTPS for the tracker (home-screen app)

A phone adds the tracker to its home screen as a full-screen app only over HTTPS. The `caddy` service in
`deploy/docker-compose.yml` provides it with a free DuckDNS name that points at the server's LAN address, and a Let's
Encrypt certificate obtained through DuckDNS (a DNS challenge). Nothing is opened to the internet: the pages are still
only reachable at home or over the VPN.

1. On [duckdns.org](https://www.duckdns.org), sign in, add a sub domain (for example `my-tracker`), type the server's LAN
   address (for example `192.168.1.50`) in "current ip" and press "update ip". Copy the token shown at the top.
   Already use DuckDNS for your public address (an updater service)? Add a second sub domain for the tracker with the
   same account and token, and leave it out of the updater's list, or the updater would point it at your public address.
2. On the server, in `.env`: `TRACKER_DOMAIN=my-tracker.duckdns.org` and `DUCKDNS_TOKEN=<token>`. Take the new
   `docker-compose.yml` (it adds the `caddy` service on port 8443), then `docker compose pull` and `docker compose up -d`.
   The first certificate takes a minute or two (`docker logs media-renamer-caddy` shows it); it renews by itself.
   The image is `ghcr.io/johnnyarza/media-renamer-caddy`, next to the tracker's: whatever lets the server pull the
   tracker image (a `docker login ghcr.io`, or the package made public) is needed for this one too.
3. On the phone open `https://my-tracker.duckdns.org:8443` and sign in. Android (Chrome): menu → "Add to Home screen" →
   Install. iPhone (Safari): Share → "Add to Home Screen". The icon opens the tracker full screen.
4. In the tracker, Settings → Notifications: press Save once from the HTTPS address, so links in notifications open it.

If the name doesn't open over WireGuard: some routers refuse to answer for public names that point at a home address
("DNS rebind protection"). Allow the name in the router, or set the WireGuard profile's DNS to `1.1.1.1`. The desktop
app keeps using `http://<server-lan-ip>:8085`.

API (all under `/api`, with the header `X-Access-Key`): `status`, `series`, `series/{id}`, `missing`, `upcoming?days=30`,
`movies`, `attention` (folders and files that couldn't be placed), `notifications?after=<id>`, `scan` (GET: last scan; POST: rescan now), `jellyfin` (GET status,
POST sign in, DELETE sign out), `episodes/{id}/watched` and `movies/{id}/watched` (POST `{"watched": true}`), `library/changed`
(POST, sent by the app after renames: Jellyfin rescans, then the tracker updates and restores watched state). From PowerShell:

```
$h = @{ 'X-Access-Key' = '<key>' }; Invoke-RestMethod http://<server>:8085/api/missing -Headers $h | Format-Table
```

Database changes: `dotnet tool restore`, then
`dotnet ef migrations add <Name> --project src/MediaRenamer.Tracker --output-dir Data/Migrations`.

## Publish (single .exe)

```
dotnet publish src/MediaRenamer.App -p:PublishProfile=win-x64
```

The result is `artifacts/publish/win-x64/MediaRenamer.exe`, one file that needs the .NET 10 Desktop Runtime: the same
build a release attaches.

## Project layout

| Folder | What's in it |
|---|---|
| `src/MediaRenamer.App/Features/` | One folder per screen (Rename, History, Settings, Setup): page + view model. Cards shared by Settings and Setup are in `Settings/Sections/`; the Rename dialogs are in `Rename/FindShow/`, `Rename/EditEpisode/` and `Rename/Move/` |
| `src/MediaRenamer.App/Shell/` | Main window: title bar, navigation, snackbars, dialogs |
| `src/MediaRenamer.App/Services/` | App-wide UI services: layout breakpoints, theming, navigation, tray and one running copy (`Tray/`), the Explorer menu entry (`Explorer/`) |
| `src/MediaRenamer.App/Hosting/` | Dependency injection setup |
| `src/MediaRenamer.Core` | No UI: settings, file collection, file name parsing, naming templates, show matching and remembered matches (`Matching/`), rename planning and conflict checks (`Planning/`), the rename engine with its journal and sidecar files (`Renaming/`), where files go in the Jellyfin library (`Library/`), what the tracker server sends (`Tracking/`), the Explorer menu's registry keys (`Integration/`) |
| `src/MediaRenamer.Providers` | Metadata sources: TMDB client, response cache (7 days, in `%AppData%\MediaRenamer\cache`); the tracker client (`Tracker/`) |
| `src/MediaRenamer.Tracker` | Tracker server (Docker): minimal API (`Api/`), web pages (`Components/`, helpers in `Web/`, `wwwroot/`), SQLite through EF Core with migrations (`Data/`), library scan (`Library/`), Jellyfin sync (`Jellyfin/`), Dockerfile |
| `deploy/` | Example `docker-compose.yml` and `.env.example` for the NAS; `caddy/` builds Caddy with DuckDNS for HTTPS |
| `src/MediaRenamer.App/Assets/` | App icon: `AppIcon.xaml` (vector, the source) and `AppIcon.ico` (built from it) |
| `tests/MediaRenamer.Core.Tests` | xUnit tests for Core |
| `tests/MediaRenamer.Providers.Tests` | xUnit tests for Providers (fake HTTP; live TMDB tests optional) |
| `tests/MediaRenamer.Tracker.Tests` | Tracker API, client, library and web page tests, run in memory |
| `tools/` | Helper scripts, e.g. `build-icon.ps1` |

## App icon

The icon is drawn once, as vectors, in `src/MediaRenamer.App/Assets/AppIcon.xaml`. The title bar uses it directly.
After changing it, rebuild the `.ico` used for the exe and taskbar and the tracker's web icons
(`src/MediaRenamer.Tracker/wwwroot/icons/`), then commit them all:

```
powershell -File tools/build-icon.ps1
```

## Conventions

Shared build settings are in `Directory.Build.props`, NuGet versions in `Directory.Packages.props`,
code style in `.editorconfig`.

Settings are stored in `%AppData%\MediaRenamer\settings.json`. Each rename batch writes a journal to `%AppData%\MediaRenamer\history` before any file is touched (kept 90 days); a batch interrupted by a crash is put back at the next start. When a move into the library replaces a file, the old one is kept in a hidden `.mediarenamer-replaced` folder next to it (Jellyfin skips it) and deleted with the batch's history.

This product uses the TMDB API but is not endorsed or certified by TMDB.
