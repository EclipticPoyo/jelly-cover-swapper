/* Cover Swapper: redraws a library's cover in the web client as soon as the server swaps it, crossfading to the new picture, with no page reload.
   Optional. Load it with JS Injector, File Transformation, or <script src="/CoverSwapper/client.js"></script>. */
(function () {
  if (window.__coverSwapperLive) { return; }
  window.__coverSwapperLive = true;

  var PATH = /\/Items\/([0-9a-f-]{32,36})\/Images\/Primary/i;
  function norm(id) { return String(id).replace(/-/g, '').toLowerCase(); }

  // Adds or replaces a cache-busting parameter so the browser fetches the new picture.
  function bust(url, stamp) {
    if (/[?&]cs=/.test(url)) { return url.replace(/([?&]cs=)[^&"')]*/, '$1' + stamp); }
    return url + (url.indexOf('?') === -1 ? '?' : '&') + 'cs=' + stamp;
  }

  var FADE_MS = 900;
  var BG_URL = /url\((["']?)(.*?)\1\)/;

  // Loads the new picture first, fades it in over the old one, then makes the swap permanent.
  function crossfade(el, isImg, newUrl) {
    if (el.__csFading) { return; }
    el.__csFading = true;
    var pre = new Image();
    var finish = function (o) {
      if (isImg) { el.src = newUrl; } else { el.style.backgroundImage = 'url("' + newUrl + '")'; }
      if (o && o.parentNode) { o.parentNode.removeChild(o); }
      el.__csFading = false;
    };
    pre.onerror = function () { finish(null); };
    pre.onload = function () {
      var cs = window.getComputedStyle(el);
      var host = isImg ? (el.offsetParent || el.parentElement) : el;
      if (!host) { finish(null); return; }
      if (window.getComputedStyle(host).position === 'static') { host.style.position = 'relative'; }
      var o = document.createElement('div');
      o.style.cssText = 'position:absolute;pointer-events:none;opacity:0;z-index:0;background-repeat:no-repeat;transition:opacity ' + FADE_MS + 'ms ease;';
      if (isImg) {
        o.style.left = el.offsetLeft + 'px'; o.style.top = el.offsetTop + 'px';
        o.style.width = el.offsetWidth + 'px'; o.style.height = el.offsetHeight + 'px';
        o.style.backgroundSize = cs.objectFit === 'contain' ? 'contain' : 'cover';
        o.style.backgroundPosition = 'center';
      } else {
        o.style.left = '0'; o.style.top = '0'; o.style.right = '0'; o.style.bottom = '0';
        o.style.backgroundSize = cs.backgroundSize; o.style.backgroundPosition = cs.backgroundPosition;
      }
      o.style.borderRadius = cs.borderRadius;
      o.style.backgroundImage = 'url("' + newUrl + '")';
      if (isImg) { host.appendChild(o); } else { host.insertBefore(o, host.firstChild); }
      void o.offsetWidth;
      o.style.opacity = '1';
      setTimeout(function () { finish(o); }, FADE_MS + 60);
    };
    pre.src = newUrl;
  }

  function refresh(ids) {
    var wanted = {};
    ids.forEach(function (id) { wanted[norm(id)] = true; });
    var stamp = Date.now();
    var nodes = document.querySelectorAll('img, [style*="background-image"]');
    for (var i = 0; i < nodes.length; i++) {
      var el = nodes[i];
      var isImg = el.tagName === 'IMG';
      var src = isImg ? (el.currentSrc || el.src) : el.style.backgroundImage;
      var m = src && PATH.exec(src);
      if (!m || !wanted[norm(m[1])]) { continue; }
      var url = isImg ? el.src : (BG_URL.exec(el.style.backgroundImage) || [])[2];
      if (url) { crossfade(el, isImg, bust(url, stamp)); }
    }
  }

  function onMessage(ev) {
    if (typeof ev.data !== 'string' || ev.data.indexOf('LibraryChanged') === -1) { return; }
    try {
      var msg = JSON.parse(ev.data);
      if (msg.MessageType !== 'LibraryChanged' || !msg.Data) { return; }
      var ids = (msg.Data.ItemsUpdated || []).concat(msg.Data.ItemsAdded || []);
      if (ids.length) { refresh(ids); }
    } catch (e) { /* not for us */ }
  }

  // The client opens its own socket; listening on every socket needs no access to its internals.
  var Native = window.WebSocket;
  function Wrapped(url, protocols) {
    var ws = protocols === undefined ? new Native(url) : new Native(url, protocols);
    ws.addEventListener('message', onMessage);
    return ws;
  }
  Wrapped.prototype = Native.prototype;
  ['CONNECTING', 'OPEN', 'CLOSING', 'CLOSED'].forEach(function (k) { Wrapped[k] = Native[k]; });
  window.WebSocket = Wrapped;
})();
