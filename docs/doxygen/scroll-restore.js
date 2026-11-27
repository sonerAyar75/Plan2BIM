/*
 * Keeps the scroll position of the page content when going back and forward.
 *
 * With the tree view the content scrolls in its own box (#doc-content), not in the window, so the
 * browser does not restore it: Back lands at the top of the page instead of at the link. This
 * script stores the box's position in the history entry (history.state) while scrolling and puts
 * it back when the entry is shown again. A link to an anchor (page.html#section) still opens at
 * the anchor.
 */
(function () {
  'use strict';

  var KEY = 'dxfToRevitScrollTop';

  function content() {
    return document.getElementById('doc-content');
  }

  function save() {
    var box = content();
    if (!box) return;
    try {
      var state = Object.assign({}, history.state || {});
      state[KEY] = box.scrollTop;
      history.replaceState(state, '');
    } catch (e) { /* history not writable (some file:// setups): nothing to keep */ }
  }

  function saved() {
    var state = history.state;
    return state && typeof state[KEY] === 'number' ? state[KEY] : null;
  }

  function restore() {
    var top = saved();
    var box = content();
    if (top === null || !box) return;
    box.scrollTop = top;
  }

  function isBackForward() {
    var nav = performance.getEntriesByType && performance.getEntriesByType('navigation')[0];
    return nav ? nav.type === 'back_forward' : performance.navigation && performance.navigation.type === 2;
  }

  var timer = null;
  function onScroll() {
    clearTimeout(timer);
    timer = setTimeout(save, 150);
  }

  window.addEventListener('load', function () {
    var box = content();
    if (!box) return;
    box.addEventListener('scroll', onScroll, { passive: true });
    // Save right before leaving through a link, so the last position is kept even without a pause.
    document.addEventListener('click', function (e) {
      if (e.target.closest && e.target.closest('a[href]')) save();
    }, true);

    if (isBackForward()) {
      // The tree view sets the content height and scroll after load; restore once it has settled.
      restore();
      setTimeout(restore, 50);
      setTimeout(restore, 300);
    }
  });

  // A page kept in the back-forward cache comes back without a new load.
  window.addEventListener('pageshow', function (e) {
    if (e.persisted) restore();
  });

  // Back and forward within the same page (between anchors).
  window.addEventListener('popstate', function () {
    setTimeout(restore, 0);
  });
})();
