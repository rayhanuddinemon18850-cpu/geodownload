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

## Features

- 8-segment multi-connection downloads with dynamic work-stealing
  segmentation (falls back to a single connection when needed)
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

## YouTube / Facebook videos

Video downloads use [yt-dlp](https://github.com/yt-dlp/yt-dlp/releases).
Download `yt-dlp.exe` and put it next to `GeoDownload.exe`. For best
quality / MP3, also put `ffmpeg.exe` next to it.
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
