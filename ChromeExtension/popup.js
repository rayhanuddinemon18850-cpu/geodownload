const statusEl = document.getElementById("status");
const qualityEl = document.getElementById("quality");
const autoCatchEl = document.getElementById("autoCatch");
const linksBox = document.getElementById("links");
let scannedLinks = [];

// ---- app status (ping localhost) ----
function checkApp() {
  chrome.runtime.sendMessage({ type: "ping" }, (res) => {
    const dot = document.getElementById("appDot");
    const text = document.getElementById("appText");
    if (!chrome.runtime.lastError && res && res.ok) {
      dot.className = "dot on";
      text.textContent = "App running" + (res.version ? " (v" + res.version + ")" : "");
    } else {
      dot.className = "dot off";
      text.textContent = "App not running";
    }
  });
}
checkApp();

// ---- quality (shared with video panel + context menus) ----
chrome.storage.local.get({ quality: "Best" }, (v) => { qualityEl.value = v.quality || ""; });
qualityEl.addEventListener("change", () => {
  chrome.storage.local.set({ quality: qualityEl.value });
  statusEl.textContent = qualityEl.value
    ? "Video quality: " + qualityEl.value
    : "Video quality app-e jiggesh korbe.";
});

// ---- auto-catch toggle (default ON) ----
chrome.storage.local.get({ autoCatch: true }, (v) => { autoCatchEl.checked = v.autoCatch !== false; });
autoCatchEl.addEventListener("change", () => {
  chrome.storage.local.set({ autoCatch: autoCatchEl.checked });
  statusEl.textContent = autoCatchEl.checked
    ? "Auto-catch ON: browser download GeoDownload-e jabe."
    : "Auto-catch OFF: browser nije download korbe.";
});

// ---- floating video button: global + per-site hide ----
const videoButtonEl = document.getElementById("videoButton");
const hideSiteEl = document.getElementById("hideSite");
chrome.storage.local.get({ videoButton: true }, (v) => {
  videoButtonEl.checked = v.videoButton !== false;
});
videoButtonEl.addEventListener("change", () => {
  chrome.storage.local.set({ videoButton: videoButtonEl.checked });
  statusEl.textContent = videoButtonEl.checked
    ? "Video Download button ON."
    : "Video Download button hidden everywhere.";
});
(async () => {
  const [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
  let host = "";
  try { host = new URL(tab && tab.url).hostname.toLowerCase(); } catch (e) {}
  if (!host) { hideSiteEl.disabled = true; return; }
  document.getElementById("hideSiteLabel").textContent =
    "Hide button on " + host;
  const v = await chrome.storage.local.get({ hiddenSites: [] });
  hideSiteEl.checked = (v.hiddenSites || []).includes(host);
  hideSiteEl.addEventListener("change", async () => {
    const cur = await chrome.storage.local.get({ hiddenSites: [] });
    let list = (cur.hiddenSites || []).filter((d) => d !== host);
    if (hideSiteEl.checked) list.push(host);
    await chrome.storage.local.set({ hiddenSites: list });
    statusEl.textContent = hideSiteEl.checked
      ? "Button hidden on " + host + "."
      : "Button shown on " + host + ".";
  });
})();

// ---- sent count / badge ----
function refreshCount() {
  chrome.storage.local.get({ sentCount: 0 }, (v) => {
    document.getElementById("sentCount").textContent = v.sentCount || 0;
  });
}
refreshCount();
document.getElementById("resetCount").addEventListener("click", () => {
  chrome.runtime.sendMessage({ type: "resetBadge" }, () => refreshCount());
});

function send(url) {
  statusEl.textContent = "Sending...";
  chrome.runtime.sendMessage({ type: "send", url, quality: qualityEl.value || undefined }, (res) => {
    statusEl.textContent = res && res.ok
      ? "Added to GeoDownload."
      : "Failed. Is GeoDownload.exe running?";
    refreshCount(); checkApp();
  });
}

function sendMany(urls) {
  if (!urls.length) { statusEl.textContent = "Nothing selected."; return; }
  statusEl.textContent = "Sending " + urls.length + " link(s)...";
  chrome.runtime.sendMessage(
    { type: "sendAll", urls, quality: qualityEl.value || undefined }, (res) => {
      statusEl.textContent = res && res.ok
        ? res.count + " download added."
        : "Failed. Is GeoDownload.exe running?";
      refreshCount(); checkApp();
    });
}

document.getElementById("tabBtn").addEventListener("click", async () => {
  const [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
  if (tab && tab.url) send(tab.url);
});

// ---- scan page links with checkboxes ----
async function scanLinks() {
  const [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
  if (!tab || !tab.id) return [];
  const appSettings = await new Promise((resolve) =>
    chrome.runtime.sendMessage({ type: "getSettings" }, (res) => resolve(res && res.settings)));
  const extList = (appSettings && appSettings.autoCatchExtensions) ||
    [".zip", ".rar", ".7z", ".exe", ".msi", ".mp4", ".mkv", ".mp3", ".pdf", ".iso", ".apk", ".dmg"];
  const results = await chrome.scripting.executeScript({
    target: { tabId: tab.id },
    args: [extList],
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

function renderLinks(links) {
  scannedLinks = links;
  linksBox.innerHTML = "";
  const show = links.length > 0;
  document.getElementById("selRow").style.display = show ? "flex" : "none";
  document.getElementById("dlRow").style.display = show ? "flex" : "none";
  links.forEach((url, i) => {
    const label = document.createElement("label");
    const cb = document.createElement("input");
    cb.type = "checkbox";
    cb.checked = true;
    cb.dataset.index = i;
    const span = document.createElement("span");
    span.textContent = url;
    label.appendChild(cb);
    label.appendChild(span);
    linksBox.appendChild(label);
  });
}

document.getElementById("scanBtn").addEventListener("click", async () => {
  statusEl.textContent = "Scanning page...";
  const links = await scanLinks();
  renderLinks(links);
  statusEl.textContent = links.length
    ? links.length + " link(s) found. Tick kore Download selected dao."
    : "No download links found on this page.";
});

document.getElementById("selAllBtn").addEventListener("click", () => {
  linksBox.querySelectorAll("input[type=checkbox]").forEach((cb) => { cb.checked = true; });
});
document.getElementById("selNoneBtn").addEventListener("click", () => {
  linksBox.querySelectorAll("input[type=checkbox]").forEach((cb) => { cb.checked = false; });
});
document.getElementById("selBtn").addEventListener("click", () => {
  const urls = [];
  linksBox.querySelectorAll("input[type=checkbox]:checked").forEach((cb) => {
    urls.push(scannedLinks[Number(cb.dataset.index)]);
  });
  sendMany(urls);
});
document.getElementById("allBtn").addEventListener("click", async () => {
  if (scannedLinks.length) { sendMany(scannedLinks); return; }
  statusEl.textContent = "Scanning page...";
  const links = await scanLinks();
  renderLinks(links);
  if (!links.length) { statusEl.textContent = "No download links found."; return; }
  sendMany(links);
});
