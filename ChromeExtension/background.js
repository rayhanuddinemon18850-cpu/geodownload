// GeoDownload Helper v4.0 - original IDM-like browser integration
// Works in Chrome and Microsoft Edge (same extension, load unpacked).
const ENDPOINT = "http://127.0.0.1:8765/add";
const ADDMANY_ENDPOINT = "http://127.0.0.1:8765/addmany";
const SETTINGS_ENDPOINT = "http://127.0.0.1:8765/settings";
const FORMATS_ENDPOINT = "http://127.0.0.1:8765/formats";
const DEFAULT_EXTS = [".zip", ".rar", ".7z", ".tar", ".gz", ".exe", ".msi", ".mp4", ".mkv", ".avi", ".mov", ".webm", ".mp3", ".wav", ".flac", ".pdf", ".iso", ".apk", ".dmg", ".epub"];
let settingsCache = null;
let settingsAt = 0;

async function fetchTimeout(url, opts, ms) {
  const ctl = new AbortController();
  const t = setTimeout(() => ctl.abort(), ms || 3000);
  try { return await fetch(url, Object.assign({}, opts || {}, { signal: ctl.signal })); }
  finally { clearTimeout(t); }
}

async function getSettings() {
  if (settingsCache && Date.now() - settingsAt < 60000) return settingsCache;
  try {
    const res = await fetchTimeout(SETTINGS_ENDPOINT, null, 2500);
    const data = await res.json();
    if (data && data.ok) {
      settingsCache = {
        version: data.version || "",
        autoCatchExtensions: Array.isArray(data.autoCatchExtensions) && data.autoCatchExtensions.length
          ? data.autoCatchExtensions.map((e) => String(e).toLowerCase()) : DEFAULT_EXTS,
        siteExceptions: Array.isArray(data.siteExceptions) ? data.siteExceptions : []
      };
      settingsAt = Date.now();
      return settingsCache;
    }
  } catch (e) {}
  return { version: "", autoCatchExtensions: DEFAULT_EXTS, siteExceptions: [] };
}

async function pingApp() {
  try {
    const res = await fetchTimeout(SETTINGS_ENDPOINT, null, 2000);
    const data = await res.json();
    return { ok: !!(data && data.ok), version: (data && data.version) || "" };
  } catch (e) { return { ok: false, version: "" }; }
}

function isExcepted(url, exceptions) {
  try {
    const host = new URL(url).hostname.toLowerCase();
    return (exceptions || []).some((d) => {
      const dom = String(d).trim().toLowerCase().replace(/^\*\./, "");
      return dom && (host === dom || host.endsWith("." + dom));
    });
  } catch (e) { return false; }
}

function extOf(urlOrName) {
  try {
    const path = /^https?:\/\//i.test(urlOrName)
      ? new URL(urlOrName).pathname.toLowerCase()
      : String(urlOrName).toLowerCase();
    const i = path.lastIndexOf(".");
    return i >= 0 ? path.slice(i) : "";
  } catch (e) { return ""; }
}

function notify(title, message) {
  chrome.notifications.create({
    type: "basic",
    iconUrl: "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8Xw8AAwMCAO+ip1sAAAAASUVORK5CYII=",
    title, message
  });
}

async function bumpBadge(n) {
  const v = await chrome.storage.local.get({ sentCount: 0 });
  const count = (v.sentCount || 0) + (n || 1);
  await chrome.storage.local.set({ sentCount: count });
  chrome.action.setBadgeBackgroundColor({ color: "#1a73e8" });
  chrome.action.setBadgeText({ text: count > 999 ? "999+" : String(count) });
  return count;
}

async function restoreBadge() {
  const v = await chrome.storage.local.get({ sentCount: 0 });
  if (v.sentCount) {
    chrome.action.setBadgeBackgroundColor({ color: "#1a73e8" });
    chrome.action.setBadgeText({ text: v.sentCount > 999 ? "999+" : String(v.sentCount) });
  }
}

async function sendToApp(url, quality, quiet, extra) {
  extra = extra || {};
  try {
    const payload = { url };
    if (quality) payload.quality = quality;
    if (extra.referrer) payload.referrer = extra.referrer;
    if (extra.filename) payload.filename = extra.filename;
    if (extra.size && extra.size > 0) payload.size = String(extra.size);
    const res = await fetchTimeout(ENDPOINT, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(payload)
    }, 5000);
    const data = await res.json().catch(() => ({}));
    if (res.ok && data.ok) {
      await bumpBadge(1);
      if (!quiet) notify("GeoDownload", "Download added to GeoDownload.");
      return true;
    }
    if (!quiet) notify("GeoDownload", "App rejected the link.");
    return false;
  } catch (e) {
    // Auto-capture must never cancel the browser download on a guess:
    // only a real HTTP accept from the app counts as success there.
    if (extra.noProtocol) {
      if (!quiet) notify("GeoDownload", "GeoDownload app khula nai, tai browser diyei download hocche.");
      return false;
    }
    // App not open: launch it via geodownload:// protocol (registered by app)
    try {
      const proto = "geodownload://add?url=" + encodeURIComponent(url) + (quality ? "&quality=" + encodeURIComponent(quality) : "");
      const tabs = await chrome.tabs.query({ active: true, currentWindow: true });
      if (tabs[0] && tabs[0].id) {
        await chrome.scripting.executeScript({ target: { tabId: tabs[0].id }, func: (u) => { location.href = u; }, args: [proto] });
        if (!quiet) notify("GeoDownload", "GeoDownload khulche, download add hobe.");
        await bumpBadge(1);
        return true;
      }
    } catch (e2) {}
    if (!quiet) notify("GeoDownload", "GeoDownload app khula jayni. Ekbar GeoDownload.exe chalao.");
    return false;
  }
}


async function sendManyToApp(urls, quality) {
  const list = (urls || []).filter((u) => /^https?:\/\//i.test(u)).slice(0, 100);
  if (!list.length) return 0;
  try {
    const res = await fetchTimeout(ADDMANY_ENDPOINT, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ urls: list, quality: quality || undefined })
    }, 8000);
    const data = await res.json().catch(() => ({}));
    if (res.ok && data.ok) { await bumpBadge(data.count || list.length); return data.count || list.length; }
  } catch (e) {}
  // Older app without /addmany: fall back to one-by-one.
  let ok = 0;
  for (const url of list) if (await sendToApp(url, quality, true)) ok++;
  return ok;
}

async function scanTabLinks(tabId) {
  const settings = await getSettings();
  const results = await chrome.scripting.executeScript({
    target: { tabId },
    args: [settings.autoCatchExtensions],
    func: (exts) => {
      const found = new Set();
      document.querySelectorAll("a[href], video[src], audio[src], source[src]").forEach((el) => {
        const href = el.href || el.src;
        if (!href || !/^https?:\/\//i.test(href)) return;
        const lower = href.toLowerCase().split("?")[0].split("#")[0];
        if (exts.some((e) => lower.endsWith(e))) found.add(href);
      });
      return Array.from(found).slice(0, 100);
    }
  }).catch(() => []);
  return (results && results[0] && results[0].result) || [];
}

chrome.runtime.onInstalled.addListener(async () => {
  const v = await chrome.storage.local.get(["autoCatch", "quality", "videoButton", "hiddenSites"]);
  const defaults = {};
  if (v.autoCatch === undefined) defaults.autoCatch = true;
  if (v.quality === undefined) defaults.quality = "Best";
  if (v.videoButton === undefined) defaults.videoButton = true;
  if (v.hiddenSites === undefined) defaults.hiddenSites = [];
  if (Object.keys(defaults).length) await chrome.storage.local.set(defaults);
  chrome.contextMenus.removeAll(() => {
    chrome.contextMenus.create({ id: "geo-link", title: "Download link with GeoDownload", contexts: ["link"] });
    chrome.contextMenus.create({ id: "geo-video", title: "Download video with GeoDownload", contexts: ["video"] });
    chrome.contextMenus.create({ id: "geo-audio", title: "Download audio with GeoDownload", contexts: ["audio"] });
    chrome.contextMenus.create({ id: "geo-image", title: "Download image with GeoDownload", contexts: ["image"] });
    chrome.contextMenus.create({ id: "geo-page", title: "Download this page with GeoDownload", contexts: ["page"] });
    chrome.contextMenus.create({ id: "geo-all", title: "Download ALL links with GeoDownload", contexts: ["page"] });
  });
  restoreBadge();
});
chrome.runtime.onStartup.addListener(restoreBadge);

chrome.contextMenus.onClicked.addListener(async (info, tab) => {
  const { quality } = await chrome.storage.local.get({ quality: "Best" });
  if (info.menuItemId === "geo-all" && tab && tab.id) {
    const links = await scanTabLinks(tab.id);
    if (!links.length) { notify("GeoDownload", "No download links found on this page."); return; }
    const ok = await sendManyToApp(links, quality || undefined);
    notify("GeoDownload", ok + " download(s) added to GeoDownload.");
    return;
  }
  let url = info.linkUrl || info.srcUrl || info.pageUrl || (tab && tab.url);
  if ((info.menuItemId === "geo-video" || info.menuItemId === "geo-audio") &&
      url && (url.startsWith("blob:") || url.includes(".m3u8"))) {
    url = info.pageUrl || (tab && tab.url);
  }
  if (url) sendToApp(url, quality || undefined);
});

chrome.runtime.onMessage.addListener((msg, sender, sendResponse) => {
  if (!msg) return;
  if (msg.type === "send" && msg.url) {
    sendToApp(msg.url, msg.quality).then((ok) => sendResponse({ ok }));
    return true;
  }
  if (msg.type === "sendAll" && Array.isArray(msg.urls)) {
    (async () => {
      const okCount = await sendManyToApp(msg.urls, msg.quality);
      notify("GeoDownload", okCount + " download(s) added to GeoDownload.");
      sendResponse({ ok: okCount > 0, count: okCount });
    })();
    return true;
  }
  if (msg.type === "getSettings") {
    getSettings().then((s) => sendResponse({ ok: true, settings: s }));
    return true;
  }
  if (msg.type === "skipNext" && msg.url) {
    // Alt+click: remember briefly so auto-catch leaves it to the browser.
    (async () => {
      const v = await chrome.storage.local.get({ skipNext: [] });
      const now = Date.now();
      const list = (v.skipNext || []).filter((x) => now - x.at < 60000);
      list.push({ url: msg.url, at: now });
      await chrome.storage.local.set({ skipNext: list.slice(-20) });
      sendResponse({ ok: true });
    })();
    return true;
  }
  if (msg.type === "formats" && msg.url) {
    // Real yt-dlp quality list from the desktop app (can take a while
    // on slow sites; content script keeps its fallback ladder).
    (async () => {
      try {
        const res = await fetchTimeout(FORMATS_ENDPOINT, {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ url: msg.url })
        }, 30000);
        const data = await res.json().catch(() => ({}));
        sendResponse(data && data.ok ? data : { ok: false });
      } catch (e) { sendResponse({ ok: false }); }
    })();
    return true;
  }
  if (msg.type === "ping") {
    pingApp().then((r) => sendResponse(r));
    return true;
  }
  if (msg.type === "resetBadge") {
    chrome.storage.local.set({ sentCount: 0 }).then(() => {
      chrome.action.setBadgeText({ text: "" });
      sendResponse({ ok: true });
    });
    return true;
  }
});

// Auto-catch (IDM style): ON by default, popup toggle to disable.
// Clicking a download link/button on ANY site: Chrome starts the
// download, we pause it at once, hand the URL (+referrer+filename)
// to the app, and cancel Chrome's copy only after the app accepts.
// If the app is closed / rejects, Chrome's download is resumed, so
// the file is never lost. Alt+click skips capture for one download;
// site exceptions from app /settings are left to the browser.
chrome.downloads.onCreated.addListener(async (item) => {
  let paused = false;
  const resume = async () => {
    if (!paused) return;
    paused = false;
    try { await chrome.downloads.resume(item.id); } catch (e) {}
  };
  try {
    const url = item.finalUrl || item.url;
    if (!url || !/^https?:\/\//i.test(url)) return;
    if (item.state === "complete") return; // tiny file already done
    // Chrome Web Store / extension installs stay with Chrome.
    if ((item.mime || "").includes("x-chrome-extension")) return;
    try {
      const host = new URL(url).hostname.toLowerCase();
      if (host === "chrome.google.com" || host === "chromewebstore.google.com") return;
    } catch (e) {}
    // Pause first so a fast download cannot finish (duplicate) while
    // we check settings / ask the app.
    try { await chrome.downloads.pause(item.id); paused = true; } catch (e) {}
    const { autoCatch, quality } = await chrome.storage.local.get({ autoCatch: true, quality: "Best" });
    if (!autoCatch) { await resume(); return; }
    // Alt+click skip: leave this one to the browser.
    const skip = await chrome.storage.local.get({ skipNext: [] });
    const now = Date.now();
    const skipList = (skip.skipNext || []).filter((x) => now - x.at < 60000);
    const skipIdx = skipList.findIndex((x) => x.url === url || x.url === item.url);
    if (skipIdx >= 0) {
      skipList.splice(skipIdx, 1);
      await chrome.storage.local.set({ skipNext: skipList });
      await resume();
      return;
    }
    const settings = await getSettings();
    if (isExcepted(url, settings.siteExceptions)) { await resume(); return; }
    const filename = item.filename ? item.filename.split(/[\\/]/).pop() : "";
    const ok = await sendToApp(url, quality || undefined, false, {
      noProtocol: true,
      referrer: item.referrer || "",
      filename,
      size: item.totalBytes || 0
    });
    if (ok) {
      paused = false; // cancelling, not resuming
      try { await chrome.downloads.cancel(item.id); } catch (e) {}
      try { await chrome.downloads.erase({ id: item.id }); } catch (e) {}
    } else {
      await resume();
    }
  } catch (e) { await resume(); }
});
