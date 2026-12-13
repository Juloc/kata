// Stopgap until base has a speech part (C-14): speaks the text of a [data-speak] button with the browser's speech synthesis.
// The buttons are written hidden; they are shown only where the browser can speak (a page works without script, PAGE-01).
(function () {
  'use strict';
  var synth = window.speechSynthesis;
  if (!synth || typeof SpeechSynthesisUtterance === 'undefined') return;

  function show() {
    document.querySelectorAll('button[data-speak][hidden]').forEach(function (b) { b.hidden = false; });
  }
  function voiceFor(lang) {
    var base = lang.slice(0, 2).toLowerCase();
    var list = synth.getVoices();
    var exact = null, close = null;
    for (var i = 0; i < list.length; i++) {
      var l = (list[i].lang || '').replace('_', '-').toLowerCase();
      if (l === lang.toLowerCase()) { exact = list[i]; break; }
      if (!close && (l.slice(0, 2) === base || (base === 'id' && l.slice(0, 3) === 'in-'))) close = list[i];     // some systems name Indonesian "in"
    }
    return exact || close;
  }
  function hint(on) {
    document.querySelectorAll('[data-speak-hint]').forEach(function (p) { p.hidden = !on; });
  }
  function speak(button) {
    var lang = button.getAttribute('data-lang') || 'id-ID';
    var voice = voiceFor(lang);
    if (!voice) { hint(true); return; }
    hint(false);
    synth.cancel();
    var u = new SpeechSynthesisUtterance(button.getAttribute('data-speak') || '');
    u.lang = lang; u.voice = voice; u.rate = 0.9;
    button.classList.add('speaking');
    u.onend = u.onerror = function () { button.classList.remove('speaking'); };
    synth.speak(u);
  }

  document.addEventListener('click', function (e) {
    var b = e.target.closest && e.target.closest('button[data-speak]');
    if (!b) return;
    e.preventDefault(); e.stopPropagation();       // a click on the speaker must not open the row's panel
    speak(b);
  }, true);

  show();
  // the voices of some browsers arrive late; ask once so the first press already finds them
  synth.getVoices();
  if (synth.addEventListener) synth.addEventListener('voiceschanged', function () { synth.getVoices(); });
  // a panel fetched later brings new buttons
  new MutationObserver(show).observe(document.body, { childList: true, subtree: true });
})();
