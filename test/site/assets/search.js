// The search of the reference site: shows the entries whose words contain every word of ?q=.
// It runs from a file as well as from a server, so the tests need nothing but the files.
'use strict';

(function () {
  var query = (new URLSearchParams(window.location.search).get('q') || '').trim();
  var box = document.getElementById('q');
  var summary = document.getElementById('summary');
  var empty = document.getElementById('empty');
  var words = query.toLocaleLowerCase().split(/\s+/).filter(Boolean);
  var found = 0;

  if (box) box.value = query;

  document.querySelectorAll('#results > li').forEach(function (item) {
    var text = ((item.getAttribute('data-terms') || '') + ' ' + item.textContent).toLocaleLowerCase();
    var match = words.every(function (word) { return text.indexOf(word) >= 0; });

    item.hidden = !match;
    if (match) found += 1;
  });

  if (summary && words.length > 0) {
    summary.textContent = summary.getAttribute('data-found')
      .replace('{query}', query)
      .replace('{count}', String(found));
  }

  if (empty) empty.hidden = found > 0;
})();
