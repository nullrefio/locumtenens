/* LocumTenens technical documentation — progressive enhancement only.
   Hand-authored source (build.py never touches it). No build step, no
   dependencies, no browser storage: every page reads correctly with scripting
   off; this only adds the on-page TOC, heading permalinks, the active-section
   highlight, the mobile menu and click-to-enlarge on figures. */
(function () {
  'use strict';

  /* ---- Mobile sidebar toggle ---------------------------------------- */
  var toggle = document.querySelector('.nav-toggle');
  var sidebar = document.querySelector('.sidebar');
  if (toggle && sidebar) {
    toggle.addEventListener('click', function () {
      var open = sidebar.classList.toggle('open');
      toggle.setAttribute('aria-expanded', open ? 'true' : 'false');
    });
  }

  var toc = document.querySelector('.toc');
  var article = document.querySelector('article');
  var heads = article ? article.querySelectorAll('h2[id], h3[id]') : [];

  /* ---- On-page table of contents from h2/h3 with ids ---------------- */
  if (toc && heads.length > 1) {
    var list = document.createElement('ul');
    Array.prototype.forEach.call(heads, function (h) {
      var li = document.createElement('li');
      if (h.tagName === 'H3') li.className = 'lvl3';
      var a = document.createElement('a');
      a.href = '#' + h.id;
      a.textContent = h.textContent.trim();
      li.appendChild(a);
      list.appendChild(li);
    });
    toc.appendChild(list);
  } else if (toc) {
    toc.style.display = 'none';
  }

  /* ---- Permalink markers on headings -------------------------------- */
  Array.prototype.forEach.call(heads, function (h) {
    var a = document.createElement('a');
    a.className = 'anchor';
    a.href = '#' + h.id;
    a.textContent = '#';
    a.setAttribute('aria-label', 'Permalink to this section');
    h.appendChild(a);
  });

  /* ---- Highlight the TOC entry for the section in view -------------- */
  var tocLinks = toc ? toc.querySelectorAll('a') : [];
  if (tocLinks.length && 'IntersectionObserver' in window) {
    var byId = {};
    var order = [];
    Array.prototype.forEach.call(tocLinks, function (a) {
      var id = a.getAttribute('href').slice(1);
      byId[id] = a;
      order.push(id);
    });
    var visible = [];
    var obs = new IntersectionObserver(function (entries) {
      entries.forEach(function (e) {
        var i = visible.indexOf(e.target.id);
        if (e.isIntersecting && i === -1) visible.push(e.target.id);
        if (!e.isIntersecting && i !== -1) visible.splice(i, 1);
      });
      Array.prototype.forEach.call(tocLinks, function (a) { a.classList.remove('active'); });
      if (visible.length) {
        visible.sort(function (a, b) { return order.indexOf(a) - order.indexOf(b); });
        if (byId[visible[0]]) byId[visible[0]].classList.add('active');
      }
    }, { rootMargin: '-70px 0px -75% 0px' });
    Array.prototype.forEach.call(heads, function (h) { obs.observe(h); });
  }

  /* ---- Click a figure image to open it full size -------------------- */
  Array.prototype.forEach.call(document.querySelectorAll('figure > img'), function (img) {
    img.style.cursor = 'zoom-in';
    img.title = img.title || 'Open full size';
    img.addEventListener('click', function () { window.open(img.src, '_blank', 'noopener'); });
  });
})();
