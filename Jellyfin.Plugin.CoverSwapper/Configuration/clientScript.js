/* Cover Swapper: redraws a library's cover in the web client as soon as the server swaps it, with no page reload.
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

  function refresh(ids) {
    var wanted = {};
    ids.forEach(function (id) { wanted[norm(id)] = true; });
    var stamp = Date.now();
    var nodes = document.querySelectorAll('img, [style*="background-image"]');
    for (var i = 0; i < nodes.length; i++) {
      var el = nodes[i];
      var src = el.tagName === 'IMG' ? (el.currentSrc || el.src) : el.style.backgroundImage;
      var m = src && PATH.exec(src);
      if (!m || !wanted[norm(m[1])]) { continue; }
      if (el.tagName === 'IMG') {
        el.src = bust(el.src, stamp);
      } else {
        el.style.backgroundImage = el.style.backgroundImage.replace(/url\((["']?)(.*?)\1\)/, function (_, q, u) { return 'url(' + q + bust(u, stamp) + q + ')'; });
      }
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
