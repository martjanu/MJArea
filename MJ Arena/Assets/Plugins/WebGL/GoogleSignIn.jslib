// "Sign in with Google" for the WebGL build (GoogleSignIn.cs). Loads Google Identity Services, shows the official
// Google button in a small card over the game and sends the ID token (or an error) back to the C# receiver object.
mergeInto(LibraryManager.library, {
  MJGoogleSignIn: function (clientIdPtr, receiverPtr) {
    var clientId = UTF8ToString(clientIdPtr);
    var receiver = UTF8ToString(receiverPtr);
    function send(method, value) { SendMessage(receiver, method, value); }

    function show() {
      // the card lives on the page, so leave fullscreen first or it would be hidden behind the canvas
      if (document.fullscreenElement && document.exitFullscreen) document.exitFullscreen();
      var old = document.getElementById('mj-google');
      if (old) old.remove();
      var wrap = document.createElement('div');
      wrap.id = 'mj-google';
      wrap.style.cssText = 'position:fixed;left:0;top:0;right:0;bottom:0;display:flex;align-items:center;justify-content:center;'
        + 'background:rgba(4,4,12,0.78);z-index:99999';
      var card = document.createElement('div');
      card.style.cssText = 'background:#12121F;border:1px solid #22E5FF;border-radius:12px;padding:20px 28px;text-align:center;'
        + 'font-family:sans-serif;color:#E8E8F5;box-shadow:0 0 24px rgba(34,229,255,0.25)';
      card.innerHTML = '<div style="font-size:16px;margin-bottom:14px">Sign in to MJ Arena</div>'
        + '<div id="mj-google-btn" style="display:inline-block;min-height:44px"></div>'
        + '<div><button id="mj-google-cancel" style="margin-top:14px;background:none;border:none;color:#9A9AB8;'
        + 'cursor:pointer;font-size:14px">Cancel</button></div>';
      wrap.appendChild(card);
      document.body.appendChild(wrap);
      document.getElementById('mj-google-cancel').onclick = function () { wrap.remove(); send('OnGoogleError', 'cancelled'); };
      try {
        google.accounts.id.initialize({
          client_id: clientId,
          ux_mode: 'popup',
          callback: function (response) { wrap.remove(); send('OnGoogleToken', response.credential); }
        });
        google.accounts.id.renderButton(document.getElementById('mj-google-btn'),
          { theme: 'filled_black', size: 'large', text: 'signin_with', shape: 'pill' });
      } catch (e) {
        wrap.remove();
        send('OnGoogleError', 'gis: ' + e);
      }
    }

    if (window.google && google.accounts && google.accounts.id) { show(); return; }
    var script = document.createElement('script');
    script.src = 'https://accounts.google.com/gsi/client';
    script.async = true;
    script.onload = show;
    script.onerror = function () { send('OnGoogleError', 'Google sign-in could not load'); };
    document.head.appendChild(script);
  }
});
