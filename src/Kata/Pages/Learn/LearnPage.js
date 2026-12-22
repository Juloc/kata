// Lernen: only an improvement (PAGE-01). The page works with plain forms; this adds the keys and measures the time of the answer.
// Question: 1 to 4 choose a choice. Result: 1, 2, 3 rate Hard, Good, Easy (base RateButtons); Good has the focus, so Enter rates it without this script; this keeps Enter on Good after the speaker was used.
(function () {
  'use strict';
  var started = Date.now();
  var question = document.getElementById('learn-q');
  var result = document.getElementById('learn-r');

  document.querySelectorAll('[data-learn-keys]').forEach(function (e) { e.hidden = false; });

  if (question) {
    question.addEventListener('submit', function () {
      var ms = question.querySelector('input[name="ms"]');
      if (ms) ms.value = String(Math.max(0, Math.min(3600000, Date.now() - started)));
    });
  }

  document.addEventListener('keydown', function (e) {
    if (e.ctrlKey || e.metaKey || e.altKey) return;
    var t = e.target;
    // Enter on the result rates Good, unless the focus is on a link or a rating button (those act by themselves); after a click on the speaker it still rates Good
    if (e.key === 'Enter' && result && !(t && t.closest && t.closest('a, button[name="rating"]'))) {
      var g = result.querySelector('button[name="rating"][value="good"]');
      if (g) { e.preventDefault(); g.click(); }
      return;
    }
    if (t && t.matches && t.matches('input[type="text"], input:not([type]), textarea')) return;
    if (question && /^[1-4]$/.test(e.key)) {
      var b = question.querySelectorAll('[data-choice]')[Number(e.key) - 1];
      if (b) { e.preventDefault(); b.click(); }
    } else if (result && /^[1-3]$/.test(e.key)) {
      var v = ['hard', 'good', 'easy'][Number(e.key) - 1];
      var r = result.querySelector('button[name="rating"][value="' + v + '"]');
      if (r) { e.preventDefault(); r.click(); }
    }
  });
})();
