# GeoDownload

A lightweight Windows download manager with multi-connection downloads,
pause/resume, queues, a scheduler, Site Grabber, batch downloads, and a
Chrome extension that sends links and videos to the app.

## Download

Get the latest Windows app and Chrome extension from the
[Releases](../../releases) page:

- `GeoDownload.exe` — the Windows app (no installer, just run it)
- `GeoDownload-ChromeExtension.zip` — the Chrome extension

## Chrome extension

1. Run `GeoDownload.exe` first (the extension talks to the app on
   `http://127.0.0.1:8765`, your own PC only).
2. Unzip `GeoDownload-ChromeExtension.zip`.
3. Open `chrome://extensions`, turn on **Developer mode**, click
   **Load unpacked**, and select the unzipped folder.
4. Right-click any link or video → **Download with GeoDownload**, use
   **Download ALL links with GeoDownload** for every download link on
   the page, or use the floating button on videos and the toolbar popup.

The same extension also works in **Microsoft Edge**: open
`edge://extensions`, turn on **Developer mode**, click **Load unpacked**,
and select the same unzipped folder. No separate Edge build is needed.

On videos (YouTube, Facebook and other HTML5 players) a floating
**Download this video** button appears at the top-right corner of the
video when it loads or starts playing. It auto-hides after about
3 seconds idle and reappears when you hover the video. Click it to see
the qualities actually available for that video — the extension asks
the app, which lists them with yt-dlp (144p up to the highest, plus
**Audio only (MP3)**); if the app is not running it shows a standard
144p–2160p ladder instead. Picking one sends the page URL and quality
to GeoDownload, which downloads with yt-dlp and merges the separate
video+audio streams with FFmpeg (yt-dlp and FFmpeg are bundled in GeoDownload-Windows.zip, or auto-downloaded on first video download). Only the button itself takes clicks —
player controls underneath stay usable.

When a download is captured from the browser (auto-catch, right-click,
floating video button or popup), GeoDownload first shows a
**Download File Info** dialog — file name, category, save folder and
size when known — with **Start Download**, **Download Later** (added
paused to the queue) and **Cancel**. Nothing starts until you choose.

Hide the button any time: the **×** hides it on that page, the quality
menu has **Hide button on this site** / **Hide button everywhere**, and
the toolbar popup has **Show Download button on videos** plus a
per-site hide checkbox to bring it back.

Link hotkeys in the browser:

- **Alt+click** a link — skip GeoDownload capture, the browser downloads it.
- **Alt+Shift+click** a link — force capture with GeoDownload, any file type.

## Features

- Multi-connection downloads with dynamic work-stealing segmentation,
  8 segments by default, up to **32** (Settings; falls back to a single
  connection when needed)
- Mirror URLs in the Add Download dialog (comma separated): if the main
  link fails, the next mirror is tried automatically
- If the target file already exists, the Add dialog asks first — save as
  `name (1).ext` (default), overwrite, or cancel. Nothing is overwritten
  silently from that dialog
- Automatic retry on error (Settings, default 3 times), plus manual
  Retry Failed; search box and click a column header to sort
- View → Columns to show/hide list columns (remembered between runs)
- Pause/resume, cancel, queues, speed limit, scheduler, tray icon
- Category folders, history, search, checksum (SHA256/MD5) verification
- Site Grabber and batch (pattern) downloads
- YouTube/Facebook video downloads via yt-dlp (quality selection)
- FTP downloads, proxy settings, dark theme, English/Bangla UI
- Auto-catch browser downloads from the extension
- Download ALL links on a page from the extension popup or right-click menu
- Clipboard link watching (optional, in Settings) with an add prompt
- Drag and drop links or a .txt/.json/.csv list onto the app window;
  drag a finished file out of the list to another folder
- Import/export the download list as JSON, TXT, or CSV
  (Downloads menu)
- Optional Windows Defender antivirus scan after each download
  (Settings, off by default)
- Optional shutdown/log off when the queue finishes, with a
  30-second countdown you can cancel (Settings or Downloads menu)
- Downloads → **Preview ZIP Contents** lists the files inside a
  downloaded .zip without extracting it
- Downloads → **Data Usage Graph** shows per-day (14 days) and per-month
  (6 months) bars from `GeoDownload-usage.log` beside the exe; a daily
  data limit (Settings, MB) pauses downloads when today's usage reaches it
- Settings: temp folder for part files, keep the server's file date
  (Last-Modified), and a Windows VPN connection name that is dialled
  (`rasdial`) before the scheduler starts the queue
- Downloads → **Site Logins** saves a host username/password in Windows
  Credential Manager (target `GeoDownload:<host>`, never in the settings
  file); it is sent as HTTP Basic auth for that host automatically
- `mms://` links are tried over `http://` on the same address, with a
  clear error if the server does not answer HTTP (direct MMS is not
  supported)
- Update check (Help → Check for Updates) uses the GitHub releases API
  by default and compares the latest release tag with your version

## YouTube / Facebook videos

Video downloads use yt-dlp + FFmpeg. Nothing to install manually:
GeoDownload-Windows.zip bundles both, and the plain exe auto-downloads
them from the official GitHub releases on the first video download
(with a progress bar) into %AppData%\GeoDownload\tools. For best
quality and MP3 conversion use the bundled/auto-downloaded ffmpeg.
Only download videos you own or have permission to download.

## Build from source

The app is a single C# WinForms file. On Windows, run
`GeoDownload/Build-Exe.bat`, or let GitHub Actions build it
(see `.github/workflows/build.yml`).

## Notes

- Proxy passwords are stored in plain text in `GeoDownload.ini` on your
  own PC — do not share that file.
- Some sites require login/cookies and cannot be downloaded from a
  direct link.

## Command line

```
GeoDownload.exe                              Open the app
GeoDownload.exe <url>                        Add a download
GeoDownload.exe --add <url> --folder <dir>   Add a download to a folder
GeoDownload.exe --portable                   Portable mode (see below)
GeoDownload.exe --native-host                Native Messaging host mode
GeoDownload.exe --help                       Show this help
```

## Portable mode

GeoDownload is portable by default: `GeoDownload.ini`, the history file
and `GeoDownload-usage.log` are always kept **beside `GeoDownload.exe`**,
never in AppData. Put the exe (plus `yt-dlp.exe`/`ffmpeg.exe` if you use
them) in any folder or on a USB drive and run it from there; `--portable`
is accepted for scripts/shortcuts and documents this behaviour.

## Send links from your phone (optional, off by default)

In Settings, turn on **Allow phone to send links** and set a pairing
code. Then, on the same Wi-Fi/LAN, open on the phone:

```
http://<PC-IP>:8765/phone?code=<CODE>&url=<LINK>
```

The link is added only when the feature is on and the code matches;
other LAN requests are refused. Windows may ask to allow GeoDownload
through the firewall the first time. Turn it off when you do not need it.

## Native Messaging (optional)

GeoDownload can act as a Chrome/Edge Native Messaging host
(`GeoDownload.exe --native-host`): it reads length-prefixed JSON
`{"url": "..."}` on stdin and forwards the link to the running app.

1. In the app: Help → **Generate Native Messaging Host Manifest...** and
   save `com.geodownload.host.json`.
2. Open `chrome://extensions` (or `edge://extensions`), copy the
   GeoDownload extension ID, and replace `REPLACE_WITH_EXTENSION_ID`
   in the manifest file with it.
3. In `regedit`, create the key
   `HKCU\Software\Google\Chrome\NativeMessagingHosts\com.geodownload.host`
   (Edge: `HKCU\Software\Microsoft\Edge\NativeMessagingHosts\com.geodownload.host`)
   and set its `(Default)` value to the manifest file's full path.
4. Restart the browser.

## Account sync (Gmail login)

**Account → Log in / Register** lets you create an account or log in with a
Gmail address only (temp mail is rejected; `googlemail.com`, dots and `+tags`
count as the same mailbox). The same Firebase project as Multi Account
Manager is used. When logged in, your download list and a few settings
(speed limit, segments, theme, scheduler, auto-catch extensions, hidden
columns) sync to your own Firestore document
(`users/{your-uid}/geodownload/state`), so another PC logged in with the
same Gmail gets the same list. Sync runs on start, about 10 seconds after
the list changes, and any time via **Account → Sync Now**.

Passwords, cookies, proxy/site logins and browser sessions are **never**
synced. Your Firebase password is never stored; only a refresh token is
kept, encrypted with Windows DPAPI in
`%AppData%\GeoDownload\firebase-auth.bin`. Registering sends a verification
email — check the Spam folder if it does not arrive. **Forgot password?**
in the login dialog sends a reset email. Log out any time from the Account
menu; the app then works local-only again.
