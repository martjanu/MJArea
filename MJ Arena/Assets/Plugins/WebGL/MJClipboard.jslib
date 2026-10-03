mergeInto(LibraryManager.library, {
  MJCopyToClipboard: function (ptr) {
    var text = UTF8ToString(ptr);
    try {
      if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(text).catch(function () { MJFallbackCopy(text); });
      } else { MJFallbackCopy(text); }
    } catch (e) { MJFallbackCopy(text); }

    function MJFallbackCopy(t) {
      var ta = document.createElement('textarea');
      ta.value = t; ta.style.position = 'fixed'; ta.style.opacity = '0';
      document.body.appendChild(ta); ta.focus(); ta.select();
      try { document.execCommand('copy'); } catch (e2) {}
      document.body.removeChild(ta);
    }
  }
});
