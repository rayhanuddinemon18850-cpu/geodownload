// GeoDownload floating "Download this video" button over HTML5 video.
// Original code, IDM-style blue panel: small rounded bar at the
// video's top-right, click expands a quality list. Shadow DOM so page
// CSS cannot restyle it. Follows the hovered video when there is one
// (Facebook feed / watch / reels have many), else the largest visible
// video. SPA-aware: a URL change brings back a closed panel.
(function () {
  "use strict";

  var MIN_W = 140, MIN_H = 80; // Facebook feed/reel videos can be small
  // Fallback ladder, used until/unless the app returns the real
  // yt-dlp format list for this video (see loadFormats).
  var QUALITIES = [
    { value: "Best",  label: "Best quality (highest)" },
    { value: "2160p", label: "2160p" },
    { value: "1440p", label: "1440p" },
    { value: "1080p", label: "1080p" },
    { value: "720p",  label: "720p" },
    { value: "480p",  label: "480p" },
    { value: "360p",  label: "360p" },
    { value: "240p",  label: "240p" },
    { value: "144p",  label: "144p" },
    { value: "Audio", label: "Audio only (MP3)", sep: true }
  ];
  var buttonEnabled = true;   // popup toggle: videoButton
  var hiddenSites = [];       // hostnames hidden via menu/popup
  var formatsCache = {};      // downloadUrl -> quality list from app
  var formatsLoading = false;
  try {
    chrome.storage.local.get({ videoButton: true, hiddenSites: [] },
      function (v) {
        buttonEnabled = v.videoButton !== false;
        hiddenSites = Array.isArray(v.hiddenSites) ? v.hiddenSites : [];
        place();
      });
    chrome.storage.onChanged.addListener(function (changes, area) {
      if (area !== "local") return;
      if (changes.videoButton)
        buttonEnabled = changes.videoButton.newValue !== false;
      if (changes.hiddenSites)
        hiddenSites = Array.isArray(changes.hiddenSites.newValue)
          ? changes.hiddenSites.newValue : [];
      if (changes.videoButton || changes.hiddenSites) place();
    });
  } catch (e) {}
  function siteHidden() {
    var h = location.hostname.toLowerCase();
    return hiddenSites.some(function (d) {
      d = String(d).toLowerCase();
      return h === d || h.endsWith("." + d);
    });
  }

  var host = null, shadow = null;
  var wrap = null, bar = null, mainBtn = null, menu = null;
  var miniBtn = null, statusEl = null;
  var state = "open"; // open | minimized | closed
  var expanded = false;
  var statusTimer = null;
  var lastUrl = location.href;
  var currentVideo = null;   // video the button is attached to
  var pointer = null;        // last {x, y} in client coords, or null
  var placeQueued = false;
  var scanTimer = null;
  var lastMove = Date.now(); // last activity; auto-hide after ~3s idle
  var hoveringPanel = false; // mouse is on the button itself: keep visible
  var shownVideo = null;     // video the panel last appeared for
  var shownAt = 0;           // when panel appeared: full opacity 8s, then dim
  var hookedVideos = (typeof WeakSet !== "undefined") ? new WeakSet() : null;

  // ---------- build (once; rebuilt if the page removes it) ----------
  function build() {
    if (host && host.isConnected) return;
    host = document.createElement("div");
    host.id = "geodownload-panel-host";
    host.style.cssText =
      "position:fixed;z-index:2147483647;display:none;left:0;top:0;" +
      "margin:0;padding:0;border:0;background:transparent;pointer-events:none;";
    shadow = host.attachShadow({ mode: "open" });
    shadow.innerHTML =
      "<style>" +
      ":host{all:initial}" +
      "*{box-sizing:border-box}" +
      ".wrap{position:relative;display:inline-block;pointer-events:auto;opacity:1;transition:opacity .3s ease;filter:drop-shadow(0 2px 6px rgba(0,0,0,.35));" +
      "font:10px Tahoma,'Segoe UI',Verdana,sans-serif;color:#111;" +
      "-webkit-user-select:none;user-select:none}" +
      ".bar{display:flex;align-items:center;gap:0;height:20px;padding:0 2px 0 4px;"+
      "background:linear-gradient(#5b9bd5,#2e75b6 48%,#1f5c9e);"+
      "border:1px solid #174a7c;border-radius:5px;"+
      "box-shadow:inset 0 1px 0 rgba(255,255,255,.55),0 2px 5px rgba(0,0,0,.4)}"+
      "button{font:10px Tahoma,'Segoe UI',Verdana,sans-serif;color:#fff;"+
      "background:transparent;border:0;border-radius:3px;cursor:pointer;padding:0}"+
      "button:hover{background:rgba(255,255,255,.18)}"+
      "button:active{background:rgba(0,0,0,.18)}"+
      ".main{display:flex;align-items:center;gap:4px;height:18px;"+
      "padding:0 5px 0 1px;white-space:nowrap;font-weight:bold;"+
      "text-shadow:0 1px 1px rgba(0,0,0,.45)}"+
      ".play{width:13px;height:13px;border-radius:50%;flex:0 0 13px;"+
      "background:radial-gradient(circle at 35% 30%,#b6e388,#57a639 60%,#357a1e);"+
      "border:1px solid #2c6419;box-shadow:inset 0 1px 0 rgba(255,255,255,.7);"+
      "display:flex;align-items:center;justify-content:center}"+
      ".play i{width:0;height:0;border-left:5px solid #fff;"+
      "border-top:4px solid transparent;border-bottom:4px solid transparent;"+
      "margin-left:2px;filter:drop-shadow(0 1px 1px rgba(0,0,0,.4))}"+
      ".caret{width:0;height:0;border-left:4px solid transparent;"+
      "border-right:4px solid transparent;border-top:5px solid #fff;"+
      "margin-left:1px}"+
      ".ctl{width:15px;height:16px;font-size:11px;font-weight:bold;line-height:1;"+
      "display:flex;align-items:center;justify-content:center;"+
      "text-shadow:0 1px 1px rgba(0,0,0,.45)}"+
      ".menu{position:absolute;right:0;top:22px;min-width:150px;" +
      "background:#f7f7f7;border:1px solid #7a7a7a;border-radius:2px;" +
      "box-shadow:3px 3px 6px rgba(0,0,0,.35),inset 1px 1px 0 #ffffff;" +
      "padding:2px;display:none}" +
      ".menu.open{display:block;max-height:70vh;overflow-y:auto}" +
      ".note{padding:4px 10px;color:#555;white-space:nowrap}" +
      ".hide{font-size:10px;color:#555}" +
      ".item{display:block;width:100%;text-align:left;background:transparent;" +
      "border:1px solid transparent;border-radius:0;box-shadow:none;" +
      "padding:4px 18px 4px 22px;white-space:nowrap}" +
      ".item:hover{background:#316ac5;color:#fff;border-color:#316ac5}" +
      ".item:active{background:#25579f;color:#fff;box-shadow:none}" +
      ".sep{height:0;border-top:1px solid #c8c8c8;" +
      "border-bottom:1px solid #ffffff;margin:2px 1px}" +
      ".status{position:absolute;right:0;top:22px;white-space:nowrap;" +
      "background:#ffffe1;border:1px solid #7a7a7a;border-radius:2px;" +
      "box-shadow:2px 2px 4px rgba(0,0,0,.3);padding:4px 8px;display:none}" +
      ".mini{height:20px;padding:0 6px;display:none;align-items:center;" +
      "gap:5px;white-space:nowrap;font-weight:bold;" +
      "background:linear-gradient(#5b9bd5,#2e75b6 48%,#1f5c9e);" +
      "border:1px solid #174a7c;border-radius:5px}" +
      "</style>" +
      "<div class='wrap' id='wrap'>" +
      "  <div class='bar' id='bar'>" +
      "    <button class='main' id='mainBtn' title='Download this video with GeoDownload'>" +
      "      <span class='play'><i></i></span><span>Download this video</span>" +
      "      </button>" +
      "    <button class='ctl' id='closeBtn' title='Hide button on this page'>&#215;</button>" +
      "  </div>" +
      "  <button class='mini' id='miniBtn' title='GeoDownload: download this video'>" +
      "    <span class='play'><i></i></span><span>GeoDownload</span></button>" +
      "  <div class='menu' id='menu'></div>" +
      "  <div class='status' id='status'></div>" +
      "</div>";
    (document.fullscreenElement || document.documentElement).appendChild(host);

    wrap = shadow.getElementById("wrap");
    bar = shadow.getElementById("bar");
    mainBtn = shadow.getElementById("mainBtn");
    menu = shadow.getElementById("menu");
    miniBtn = shadow.getElementById("miniBtn");
    statusEl = shadow.getElementById("status");

    renderMenu(QUALITIES, null);

    mainBtn.addEventListener("click", function (e) {
      e.preventDefault(); e.stopPropagation();
      expanded = !expanded;
      menu.className = expanded ? "menu open" : "menu";
      if (expanded) { hideStatus(); loadFormats(); }
    });
    shadow.getElementById("closeBtn").addEventListener("click", function (e) {
      e.preventDefault(); e.stopPropagation();
      state = "closed"; expanded = false; place();
    });
    miniBtn.addEventListener("click", function (e) {
      e.preventDefault(); e.stopPropagation();
      state = "open"; shownAt = Date.now(); place();
    });

    // Keep clicks on the panel from reaching the page (play/pause
    // toggles, Facebook overlay handlers). Bubble phase on the host:
    // the shadow buttons above have already handled the event by then.
    // (Capture-phase stopPropagation here would swallow our own clicks.)
    ["click", "mousedown", "mouseup", "dblclick", "contextmenu"].forEach(
      function (ev) {
        host.addEventListener(ev, function (e) { e.stopPropagation(); });
      });
    host.addEventListener("mouseenter", function () {
      hoveringPanel = true; lastMove = Date.now(); queuePlace();
    });
    host.addEventListener("mouseleave", function () {
      hoveringPanel = false; lastMove = Date.now(); queuePlace();
    });
  }

  // ---------- quality menu ----------
  function menuItem(label, cls, fn) {
    var item = document.createElement("button");
    item.className = "item" + (cls ? " " + cls : "");
    item.textContent = label;
    item.addEventListener("click", function (e) {
      e.preventDefault(); e.stopPropagation(); fn();
    });
    return item;
  }
  function menuSep() {
    var sep = document.createElement("div");
    sep.className = "sep";
    return sep;
  }
  function renderMenu(list, note) {
    if (!menu) return;
    menu.innerHTML = "";
    if (note) {
      var n = document.createElement("div");
      n.className = "note";
      n.textContent = note;
      menu.appendChild(n);
    }
    list.forEach(function (q) {
      if (q.sep) menu.appendChild(menuSep());
      menu.appendChild(menuItem(q.label, null, function () { send(q.value); }));
    });
    menu.appendChild(menuSep());
    menu.appendChild(menuItem(
      "Hide button on this site", "hide", function () {
        expanded = false; menu.className = "menu";
        var h = location.hostname.toLowerCase();
        if (hiddenSites.indexOf(h) === -1) hiddenSites.push(h);
        try { chrome.storage.local.set({ hiddenSites: hiddenSites }); } catch (e) {}
        place();
      }));
    menu.appendChild(menuItem(
      "Hide button everywhere", "hide", function () {
        expanded = false; menu.className = "menu";
        buttonEnabled = false;
        try { chrome.storage.local.set({ videoButton: false }); } catch (e) {}
        place();
      }));
  }
  // Ask the desktop app for this video's real yt-dlp formats; the
  // standard ladder stays if the app is off or the lookup fails.
  function loadFormats() {
    var url = downloadUrl();
    if (formatsCache[url]) { renderMenu(formatsCache[url], null); return; }
    if (formatsLoading) return;
    formatsLoading = true;
    renderMenu(QUALITIES, "Checking available qualities...");
    try {
      chrome.runtime.sendMessage({ type: "formats", url: url }, function (res) {
        formatsLoading = false;
        if (chrome.runtime.lastError || !res || !res.ok ||
            !Array.isArray(res.qualities) || !res.qualities.length) {
          if (expanded) renderMenu(QUALITIES, null);
          return;
        }
        var list = [{ value: "Best",
          label: "Best quality (" + res.qualities[0].label + ")" }];
        res.qualities.forEach(function (q) {
          list.push({ value: q.value, label: q.label });
        });
        list.push({ value: "Audio", label: "Audio only (MP3)", sep: true });
        formatsCache[url] = list;
        if (expanded) renderMenu(list, null);
      });
    } catch (e) {
      formatsLoading = false;
      if (expanded) renderMenu(QUALITIES, null);
    }
  }

  // ---------- sending ----------
  function downloadUrl() {
    var hostName = location.hostname.toLowerCase();
    var streaming = /(^|\.)(youtube\.com|youtu\.be|facebook\.com|fb\.watch|instagram\.com|tiktok\.com|twitter\.com|x\.com)$/
      .test(hostName);
    if (streaming) return location.href;
    var src = currentVideo && (currentVideo.currentSrc || currentVideo.src);
    if (src && /^https?:\/\//i.test(src) && src.indexOf(".m3u8") === -1) return src;
    return location.href;
  }

  function showStatus(text, ms) {
    statusEl.textContent = text;
    statusEl.style.display = "block";
    clearTimeout(statusTimer);
    statusTimer = setTimeout(hideStatus, ms || 2500);
  }
  function hideStatus() {
    if (statusEl) statusEl.style.display = "none";
    clearTimeout(statusTimer);
  }

  function send(quality) {
    expanded = false;
    menu.className = "menu";
    try { chrome.storage.local.set({ quality: quality }); } catch (e) {}
    showStatus("Sending to GeoDownload...", 6000);
    try {
      chrome.runtime.sendMessage(
        { type: "send", url: downloadUrl(), quality: quality },
        function (res) {
          if (chrome.runtime.lastError || !res || !res.ok) {
            showStatus("Failed - is GeoDownload running?", 3500);
          } else {
            showStatus("Added to GeoDownload", 2500);
          }
        });
    } catch (e) {
      showStatus("Failed - is GeoDownload running?", 3500);
    }
  }

  // ---------- picking the video ----------
  // Visible part of a rect inside the viewport.
  function visibleArea(r) {
    var w = Math.min(r.right, innerWidth) - Math.max(r.left, 0);
    var h = Math.min(r.bottom, innerHeight) - Math.max(r.top, 0);
    return w > 0 && h > 0 ? w * h : 0;
  }

  function pickVideo() {
    var videos = document.querySelectorAll("video");
    var hovered = null, hoveredArea = Infinity;
    var largest = null, largestRect = null, largestArea = 0;
    var locked = expanded || (statusEl && statusEl.style.display === "block");
    for (var i = 0; i < videos.length; i++) {
      var v = videos[i];
      var r = v.getBoundingClientRect();
      if (r.width < MIN_W || r.height < MIN_H) continue;
      var vis = visibleArea(r);
      if (!vis) continue;
      if (vis > largestArea) { largest = v; largestRect = r; largestArea = vis; }
      // Hovered = pointer inside the video's box. Coordinate test, not
      // event target: Facebook/YouTube put overlay divs over the video,
      // so the pointer is rarely "on" the <video> element itself.
      // Smallest containing video wins (most specific, e.g. a reel or
      // preview sitting over a larger background video).
      if (pointer && pointer.x >= r.left && pointer.x <= r.right &&
          pointer.y >= r.top && pointer.y <= r.bottom) {
        var area = r.width * r.height;
        if (area < hoveredArea) { hovered = v; hoveredArea = area; }
      }
    }
    // While the quality list / status is up, stay on the same video so
    // the list does not jump to another feed video under the pointer.
    if (locked && currentVideo && currentVideo.isConnected) {
      var cr = currentVideo.getBoundingClientRect();
      if (cr.width >= MIN_W && cr.height >= MIN_H && visibleArea(cr)) {
        return { video: currentVideo, rect: cr };
      }
    }
    var chosen = hovered || largest;
    if (!chosen) return null;
    return { video: chosen, rect: chosen.getBoundingClientRect() };
  }

  // Appear when a video loads or starts playing (Facebook/YouTube SPA
  // players swap <video> elements without a page load).
  function hookVideos() {
    var videos = document.querySelectorAll("video");
    for (var i = 0; i < videos.length; i++) {
      var v = videos[i];
      if (hookedVideos) {
        if (hookedVideos.has(v)) continue;
        hookedVideos.add(v);
      } else if (v.__geodownloadHooked) continue;
      else v.__geodownloadHooked = true;
      ["play", "playing", "loadeddata", "canplay"].forEach(function (ev) {
        v.addEventListener(ev, function () {
          if (state !== "closed") { lastMove = Date.now(); queuePlace(); }
        });
      });
    }
  }

  // ---------- placement ----------
  function place() {
    // SPA navigation (YouTube/Facebook): new URL -> panel comes back,
    // even if it was closed on the previous page/video.
    if (location.href !== lastUrl) {
      lastUrl = location.href;
      state = "open";
      expanded = false;
      currentVideo = null; lastMove = Date.now();
      if (menu) menu.className = "menu";
      hideStatus();
    }
    build();
    // Fullscreen: the host must live inside the fullscreen element or
    // the browser will not paint it over the video.
    var parent = document.fullscreenElement || document.documentElement;
    if (host.parentNode !== parent) parent.appendChild(host);

    if (!buttonEnabled || siteHidden() || state === "closed") {
      host.style.display = "none"; return;
    }
    hookVideos();
    var picked = pickVideo();
    if (!picked) { host.style.display = "none"; currentVideo = null; shownVideo = null; return; }
    // A video that just loaded / started playing (new pick) shows the
    // button even without a mouse move; it then auto-hides when idle.
    if (picked.video !== shownVideo) { shownVideo = picked.video; lastMove = Date.now(); shownAt = Date.now(); }
    currentVideo = picked.video;
    var statusShown = statusEl && statusEl.style.display === "block";
    // Full opacity for the first 8 seconds after appearing, then
    // 60% while the mouse is not over the button; hover (or an open
    // quality menu / status) brings it back to 100%.
    wrap.style.opacity =
      (hoveringPanel || expanded || statusShown ||
       Date.now() - shownAt < 8000) ? "1" : "0.6";
    var r = picked.rect;

    bar.style.display = state === "open" ? "flex" : "none";
    miniBtn.style.display = state === "minimized" ? "flex" : "none";
    if (state !== "open") { expanded = false; menu.className = "menu"; }
    host.style.display = "block";

    var w = wrap.offsetWidth || 190;
    var x = Math.min(Math.max(4, r.right - w - 8),
                     Math.max(4, innerWidth - w - 4));
    var y = Math.min(Math.max(4, r.top + 8),
                     Math.max(4, innerHeight - 30));
    host.style.left = Math.round(x) + "px";
    host.style.top = Math.round(y) + "px";
  }

  function queuePlace() {
    if (placeQueued) return;
    placeQueued = true;
    requestAnimationFrame(function () { placeQueued = false; place(); });
  }

  // ---------- triggers: frequent re-scan, Facebook lazy-loads videos ----------
  setInterval(place, 400);
  addEventListener("scroll", queuePlace, true); // capture: inner scrollers too
  addEventListener("resize", queuePlace);
  addEventListener("popstate", queuePlace);
  addEventListener("hashchange", queuePlace);
  document.addEventListener("yt-navigate-finish", queuePlace);
  document.addEventListener("fullscreenchange", queuePlace);
  document.addEventListener("mousemove", function (e) {
    pointer = { x: e.clientX, y: e.clientY };
    // Reappear on hover over the video or the button area only, not on
    // mouse movement elsewhere on the page.
    var over = hoveringPanel || (host && e.target === host);
    if (!over) {
      var videos = document.querySelectorAll("video");
      for (var i = 0; i < videos.length; i++) {
        var r = videos[i].getBoundingClientRect();
        if (r.width >= MIN_W && r.height >= MIN_H &&
            pointer.x >= r.left && pointer.x <= r.right &&
            pointer.y >= r.top && pointer.y <= r.bottom) { over = true; break; }
      }
    }
    if (over) lastMove = Date.now();
    queuePlace();
  }, { passive: true, capture: true });
  document.addEventListener("mouseout", function (e) {
    if (!e.relatedTarget) pointer = null; // pointer left the window
  }, true);
  // Clicking anywhere outside the panel closes the quality list.
  document.addEventListener("mousedown", function (e) {
    if (expanded && e.target !== host) {
      expanded = false;
      if (menu) menu.className = "menu";
    }
  }, true);
  document.addEventListener("keydown", function (e) {
    if (e.key === "Escape" && expanded) {
      expanded = false;
      if (menu) menu.className = "menu";
    }
  }, true);
  // New <video> elements appearing (feed scroll, reels, SPA swaps).
  try {
    new MutationObserver(function () {
      if (scanTimer) return;
      scanTimer = setTimeout(function () { scanTimer = null; place(); }, 250);
    }).observe(document.documentElement, { childList: true, subtree: true });
  } catch (e) {}

  // Hotkeys on links:
  //   Alt+click        skip GeoDownload capture (browser downloads it)
  //   Alt+Shift+click  force capture with GeoDownload (any file type)
  document.addEventListener("click", function (e) {
    if (!e.altKey) return;
    var a = e.target && e.target.closest ? e.target.closest("a[href]") : null;
    if (!a || !/^https?:\/\//i.test(a.href)) return;
    if (e.shiftKey) {
      e.preventDefault();
      e.stopPropagation();
      try {
        chrome.runtime.sendMessage({ type: "send", url: a.href });
      } catch (err) {}
    } else {
      // Let the browser handle this click; tell the background script
      // not to auto-catch the download it creates.
      try {
        chrome.runtime.sendMessage({ type: "skipNext", url: a.href });
      } catch (err) {}
    }
  }, true);

  place();
})();
