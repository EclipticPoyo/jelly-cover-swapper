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
  var seen = {};
  function scan() { tiles().forEach(function (t) { seen[t.id] = t.url; }); }
  scan();
  setInterval(function () { if (!document.hidden) { scan(); } }, 1000);

  function fade(el, oldUrl, target) {
    var pre = new Image();
    pre.onload = function () {
      var rect = el.getBoundingClientRect();
      if (!rect.width || !rect.height) { return; }
      var isImg = el.tagName === 'IMG', cs = window.getComputedStyle(el);
      if (isImg) { if (el.src !== target) { el.src = target; } }
      else if (urlOf(el) !== target) { el.style.backgroundImage = 'url("' + target + '")'; }
      var o = document.createElement('div');
      o.style.cssText = 'position:fixed;pointer-events:none;z-index:1000;opacity:1;background-repeat:no-repeat;background-position:center;transition:opacity ' + FADE_MS + 'ms ease;';
      o.style.left = rect.left + 'px'; o.style.top = rect.top + 'px';
      o.style.width = rect.width + 'px'; o.style.height = rect.height + 'px';
      o.style.backgroundSize = isImg ? (cs.objectFit === 'contain' ? 'contain' : 'cover') : (cs.backgroundSize || 'cover');
      o.style.borderRadius = cs.borderRadius;
      o.style.backgroundImage = 'url("' + oldUrl + '")';
      document.body.appendChild(o);
      void o.offsetWidth;
      o.style.opacity = '0';
      setTimeout(function () { if (o.parentNode) { o.parentNode.removeChild(o); } }, FADE_MS + 150);
      log('fading', oldUrl, '->', target);
    };
    pre.src = target;
  }

  function changed(ids) {
    var wanted = {}, before = {};
    ids.forEach(function (id) { wanted[norm(id)] = true; });
    Object.keys(wanted).forEach(function (id) { before[id] = seen[id]; });
    log('LibraryChanged for', Object.keys(wanted), 'known covers:', before);
    var stamp = Date.now();
    // Give the client a moment to redraw on its own; whatever is on screen after that is faded in over the old picture.
    setTimeout(function () {
      tiles().forEach(function (t) {
        var old = before[t.id];
        if (!wanted[t.id] || !old) { return; }
        var target = strip(t.url) === strip(old) ? bust(t.url, stamp) : t.url;
        fade(t.el, old, target);
      });
    }, 400);
  }

  function onMessage(ev) {
    if (typeof ev.data !== 'string' || ev.data.indexOf('LibraryChanged') === -1) { return; }
    try {
      var msg = JSON.parse(ev.data);
      if (msg.MessageType !== 'LibraryChanged' || !msg.Data) { return; }
      var ids = (msg.Data.ItemsUpdated || []).concat(msg.Data.ItemsAdded || []);
      if (ids.length) { changed(ids); }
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
