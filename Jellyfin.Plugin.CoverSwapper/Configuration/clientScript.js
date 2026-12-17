/* Cover Swapper: when the server swaps a library's cover, the web client crossfades from the old picture to the new one, with no page reload.
   Optional. Load it with JS Injector (Script URL: /CoverSwapper/client.js), File Transformation, or <script src="/CoverSwapper/client.js"></script>.
   Debugging: run localStorage.csDebug = 1 in the browser console and reload to see what it does. */
(function () {
  if (window.__coverSwapperLive) { return; }
  window.__coverSwapperLive = true;

  var FADE_MS = 1000;
  var PATH = /\/Items\/([0-9a-f-]{32,36})\/Images\/Primary/i;
  var BG_URL = /url\((["']?)(.*?)\1\)/;
  function log() { if (localStorage.getItem('csDebug')) { console.log.apply(console, ['[CoverSwapper]'].concat([].slice.call(arguments))); } }
  function norm(id) { return String(id).replace(/-/g, '').toLowerCase(); }
  function strip(u) { return u.replace(/([?&])cs=[^&"')]*&?/, '$1').replace(/[?&]$/, ''); }
  function bust(u, stamp) { return strip(u) + (strip(u).indexOf('?') === -1 ? '?' : '&') + 'cs=' + stamp; }

  function urlOf(el) {
    var src = el.tagName === 'IMG' ? (el.currentSrc || el.src) : (BG_URL.exec(el.style.backgroundImage) || [])[2];
    return src && PATH.test(src) ? src : null;
  }
  function idOf(url) { return norm(PATH.exec(url)[1]); }
  function tiles() {
    var out = [], nodes = document.querySelectorAll('img, [style*="background-image"]');
    for (var i = 0; i < nodes.length; i++) { var u = urlOf(nodes[i]); if (u) { out.push({ el: nodes[i], url: u, id: idOf(u) }); } }
    return out;
  }

  // What each library's cover looked like at the last look, so the old picture is still known once the client has swapped it.
  var seen = {}, prev = {};
  function scan() {
    tiles().forEach(function (t) {
      if (seen[t.id] && strip(seen[t.id]) !== strip(t.url)) { prev[t.id] = { url: seen[t.id], at: Date.now() }; }
      seen[t.id] = t.url;
    });
  }
  scan();
  setInterval(function () { if (!document.hidden) { scan(); } }, 1000);

  // The old cover, laid over a tile exactly, so it stays visible while the new one loads and then fades away to show it.
  function overlayFor(el, oldUrl) {
    var rect = el.getBoundingClientRect();
    if (!rect.width || !rect.height) { return null; }
    var isImg = el.tagName === 'IMG', cs = window.getComputedStyle(el);
    var o = document.createElement('div');
    o.style.cssText = 'position:fixed;pointer-events:none;z-index:1000;opacity:1;background-repeat:no-repeat;background-position:center;transition:opacity ' + FADE_MS + 'ms ease;';
    o.style.left = rect.left + 'px'; o.style.top = rect.top + 'px';
    o.style.width = rect.width + 'px'; o.style.height = rect.height + 'px';
    o.style.backgroundSize = isImg ? (cs.objectFit === 'contain' ? 'contain' : 'cover') : (cs.backgroundSize || 'cover');
    // The overlay sits outside the card, so it needs the card's rounded corners itself.
    var radius = cs.borderRadius, up = el.parentElement;
    for (var n = 0; n < 4 && up && (!radius || radius === '0px'); n++, up = up.parentElement) { radius = window.getComputedStyle(up).borderRadius; }
    o.style.borderRadius = radius;
    o.style.backgroundImage = 'url("' + oldUrl + '")';
    document.body.appendChild(o);
    return o;
  }

  function fade(id, oldUrl, target) {
    var overlays = tiles().filter(function (t) { return t.id === id; })
      .map(function (t) { return overlayFor(t.el, oldUrl); }).filter(Boolean);
    if (!overlays.length) { return; }
    var done = function () { overlays.forEach(function (o) { if (o.parentNode) { o.parentNode.removeChild(o); } }); };
    var giveUp = setTimeout(done, 20000);
    var pre = new Image();
    pre.onerror = function () { log('new cover failed to load', target); clearTimeout(giveUp); done(); };
    pre.onload = function () {
      // The client may have redrawn its tiles while the picture loaded, so look them up again.
      tiles().forEach(function (t) {
        if (t.id !== id || strip(t.url) === strip(target)) { return; }
        if (t.el.tagName === 'IMG') { t.el.src = target; } else { t.el.style.backgroundImage = 'url("' + target + '")'; }
      });
      requestAnimationFrame(function () { requestAnimationFrame(function () { overlays.forEach(function (o) { o.style.opacity = '0'; }); }); });
      setTimeout(function () { clearTimeout(giveUp); done(); }, FADE_MS + 150);
      log('fading', oldUrl, '->', target);
    };
    pre.src = target;
  }

  function changed(ids) {
    var wanted = {}, before = {}, now = {};
    ids.forEach(function (id) { wanted[norm(id)] = true; });
    // If the client already redrew before we heard about it, the cover it replaced is the one to fade out.
    Object.keys(wanted).forEach(function (id) { before[id] = prev[id] && Date.now() - prev[id].at < 8000 ? prev[id].url : seen[id]; });
    log('LibraryChanged for', Object.keys(wanted), 'known covers:', before);
    var stamp = Date.now();
    // Give the client a moment to redraw on its own; whatever it shows after that is what we fade to.
    setTimeout(function () {
      tiles().forEach(function (t) {
        if (!wanted[t.id] || now[t.id]) { return; }
        var old = before[t.id];
        if (!old) { log('no earlier cover known for', t.id); return; }
        now[t.id] = true;
        fade(t.id, old, strip(t.url) === strip(old) ? bust(t.url, stamp) : t.url);
      });
    }, 400);
  }

  // Fallback for a script that loaded after the client opened its connection: ask the server what changed. Skipped while the live message is working.
  var lastLive = 0, since = null;
  function poll() {
    if (document.hidden || !window.ApiClient || !window.ApiClient.accessToken || !window.ApiClient.accessToken()) { return; }
    fetch(window.ApiClient.getUrl('CoverSwapper/Changes', { since: since || 0 }), { headers: { 'Authorization': 'MediaBrowser Token="' + window.ApiClient.accessToken() + '"' } })
      .then(function (r) { return r.ok ? r.json() : null; })
      .then(function (j) {
        if (!j) { return; }
        var first = since === null;
        since = j.now;
        if (!first && j.ids.length && Date.now() - lastLive > 8000) { log('found by polling', j.ids); changed(j.ids); }
      })
      .catch(function () { /* try again next time */ });
  }
  setInterval(poll, 4000);
  poll();

  function onMessage(ev) {
    if (typeof ev.data !== 'string' || ev.data.indexOf('LibraryChanged') === -1) { return; }
    try {
      var msg = JSON.parse(ev.data);
      if (msg.MessageType !== 'LibraryChanged' || !msg.Data) { return; }
      var ids = (msg.Data.ItemsUpdated || []).concat(msg.Data.ItemsAdded || []);
      if (ids.length) { lastLive = Date.now(); changed(ids); }
    } catch (e) { /* not for us */ }
  }

  // The client opens its own socket. Listen on sockets opened after this script, and on one opened before it as soon as it sends anything.
  var Native = window.WebSocket;
  function attach(ws) { if (!ws.__csListening) { ws.__csListening = true; ws.addEventListener('message', onMessage); log('listening on', ws.url); } }
  function Wrapped(url, protocols) {
    var ws = protocols === undefined ? new Native(url) : new Native(url, protocols);
    attach(ws);
    return ws;
  }
  Wrapped.prototype = Native.prototype;
  ['CONNECTING', 'OPEN', 'CLOSING', 'CLOSED'].forEach(function (k) { Wrapped[k] = Native[k]; });
  var nativeSend = Native.prototype.send;
  Native.prototype.send = function () { attach(this); return nativeSend.apply(this, arguments); };
  window.WebSocket = Wrapped;
  log('loaded');
})();
