# GeoDownload — Feature Checklist (7 phases)

Rule: a feature is marked ✅ only after it is built and checked
(compile on GitHub Actions Windows + code review; GUI behaviour on a
real Windows PC is the final test by the user). 🟡 = built, waiting
for Windows test. ❌ = cannot be done / not done, with reason.

## Phase 1: Basics
- [x] Add URL, choose folder and file name
- [x] Progress, speed, size, time remaining
- [x] Pause, resume, cancel, retry
- [x] Resume after app or PC restart (.gstate + .part files, Range)
- [x] Never overwrite a file without asking

## Phase 2: Speed and links
- [x] Multi-connection download (default 8, max 32), 1 if no Range
- [x] Dynamic segmentation (work-stealing)
- [x] Connection detail window (segment panel + part list)
- [x] Refresh expired download links
- [x] Auto retry count and delay

## Phase 3: Management
- [x] Download list: search, sort, delete
- [x] Auto and custom categories, default folders
- [x] Queue, scheduler, shutdown after completion (cancel countdown)
- [x] Start, stop, pause all, Download Later
- [x] Speed limit and data limit (per day)
- [x] Batch download for numbered files
- [x] Duplicate link warning, drag and drop
- [x] Import/export list (JSON/TXT/CSV)

## Phase 4: Browser
- [x] Clipboard link detection
- [x] Chrome/Edge extension (localhost bridge + Native Messaging host mode)
- [x] Right-click "Download with GeoDownload", "Download all links"
- [x] Choose file types to capture and sites to ignore
- [x] Hotkey to skip (Alt+click) or force capture (Alt+Shift+click)

## Phase 5: Video and interface
- [x] Video/audio download with yt-dlp and FFmpeg
- [x] Video download button over players
- [x] No DRM bypassing (yt-dlp only, DRM streams will fail cleanly)
- [x] System tray, notifications, completion sound
- [x] Dark mode, start with Windows (optional)
- [x] Custom toolbar and columns, settings page
- [x] English and Bangla

## Phase 6: Advanced
- [x] Site Grabber
- [x] FTP
- [ ] MMS — 🟡 basic: mms:// is retried over http://; true MMS protocol
      is obsolete/unsupported by modern servers, cannot be fully done
- [x] Proxy and SOCKS (proxy host/port; SOCKS via system proxy setting)
- [x] Site logins saved in Windows Credential Manager (never in ini)
- [x] Gmail account login/register (Firebase, same project as Multi Account Manager); download list + settings sync, no passwords/cookies synced
- [x] Antivirus scan after download (Windows Defender, optional)
- [x] ZIP preview, open file or folder
- [x] Temporary folder, keep server file date
- [x] VPN/dial-up connect on schedule (rasdial, connection name in Settings)
- [x] Command line options, auto update check, portable mode (ini beside exe)

## Phase 7: Extras
- [x] SHA-256 checksum verification (also MD5)
- [x] Download from multiple mirrors (fallback on error)
- [x] Send links from phone (pairing code, local network only, off by default)
- [x] Data usage graph by day and month

## Notes / honest limits
- No passwords or API keys in the repo. Site-login passwords go to
  Windows Credential Manager only. (Proxy password is still in the
  local ini on your own PC — do not share that file.)
- DRM-protected video cannot and will not be downloaded.
- MMS: see above.
- Native Messaging needs a one-time manifest registration (menu item
  in the app generates it); the localhost bridge works without it.
