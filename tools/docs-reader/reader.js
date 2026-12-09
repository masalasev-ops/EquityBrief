/* Reader layer. Rearranges the page's own content into pages with a contents
   sidebar, search across the whole document, and long tables read one row at a
   time. Nothing is rewritten: every node is the page's own, moved into place, and
   "Whole page" shows everything in its written order. */
(function(){
  var doc = document, root = doc.documentElement, main = doc.querySelector('main');
  if(!main || !main.querySelector('h2')) return;
  root.classList.add('rd');

  var isArch = /architecture/i.test(doc.title);
  var cfg = isArch
    ? { short:'Architecture', tag:'The specification', other:'HOW_IT_WORKS.html', otherName:'How it works', key:'eb-arch' }
    : { short:'How it works', tag:'The guide', other:'ARCHITECTURE.html', otherName:'Architecture', key:'eb-guide' };
  var SPLIT = 40000, EXPLORE_ROWS = 30, EXPLORE_CELL = 110, FILTER_ROWS = 15;

  function el(tag, cls, html){ var e = doc.createElement(tag); if(cls) e.className = cls; if(html != null) e.innerHTML = html; return e; }
  function txt(n){ return (n.textContent || '').replace(/\s+/g,' ').trim(); }
  function esc(s){ return s.replace(/[&<>"]/g, function(c){ return {'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]; }); }
  function store(k, v){ try{ if(v === undefined) return localStorage.getItem(cfg.key + k); localStorage.setItem(cfg.key + k, v); }catch(e){ return null; } }

  /* 1. Cut the page into sections at each h2, and long sections into parts at each h3. */
  var nodes = Array.prototype.slice.call(main.childNodes), intro = [], sections = [], cur = null;
  nodes.forEach(function(n){
    if(n.nodeType === 1 && n.tagName === 'H2'){ cur = { h:n, nodes:[n] }; sections.push(cur); }
    else if(cur) cur.nodes.push(n); else intro.push(n);
  });
  sections = sections.filter(function(s){
    if(/^contents$/i.test(txt(s.h))){ s.nodes.forEach(function(n){ intro.push(n); }); return false; }
    return true;
  });
  intro.forEach(function(n){ if(n.nodeType === 1 && (n.matches('nav.toc') || n.matches('ol.toc') || /^contents$/i.test(txt(n)))) n.setAttribute('data-rd-skip',''); });

  var pages = [], byKey = {};
  function numOf(t, fallback){ var m = t.match(/^(\d+(?:\.\d+)*)\.?\s+/); return m ? m[1] : fallback; }
  function stripNum(t){ return t.replace(/^\d+(?:\.\d+)*\.?\s+/, ''); }
  function size(ns){ var c = 0; ns.forEach(function(n){ c += (n.outerHTML || n.textContent || '').length; }); return c; }
  function words(ns){ var c = 0; ns.forEach(function(n){ c += (n.textContent || '').split(/\s+/).length; }); return c; }

  sections.forEach(function(s, i){
    var title = txt(s.h), num = numOf(title, String(i + 1));
    var sec = { key:num, num:num, title:stripNum(title), nodes:s.nodes, parts:[], level:2, h:s.h };
    var h3s = s.nodes.filter(function(n){ return n.nodeType === 1 && n.tagName === 'H3'; });
    if(size(s.nodes) > SPLIT && h3s.length >= 3){
      var head = [], part = null;
      s.nodes.forEach(function(n){
        if(n.nodeType === 1 && n.tagName === 'H3'){
          var t = txt(n), pn = numOf(t, null);
          part = { key: pn || (num + '.' + (sec.parts.length + 1)), num: pn || '', title: stripNum(t), nodes:[n], level:3, parent:sec, h:n };
          sec.parts.push(part);
        } else if(part) part.nodes.push(n); else head.push(n);
      });
      sec.nodes = head;
    }
    pages.push(sec); byKey[sec.key] = sec;
    sec.parts.forEach(function(p){ pages.push(p); byKey[p.key] = p; });
  });

  /* 2. Build the frame: bar, sidebar, page area. */
  var bar = el('header','rd-bar'), shell = el('div','rd-shell'), side = el('nav','rd-side'), area = el('div','rd-main'), holder = el('div'), rail = el('aside','rd-rail');
  side.setAttribute('aria-label','Contents');
  bar.innerHTML =
    '<button class="rd-btn rd-menu" type="button" aria-label="Contents">&#9776;</button>' +
    '<a class="rd-brand" href="#!/"><b>EquityBrief</b><span>' + cfg.short + ' &middot; ' + cfg.tag + '</span></a>' +
    '<a class="rd-swap" href="' + cfg.other + '">' + cfg.otherName + ' &rarr;</a>' +
    '<div class="rd-search"><svg class="ico" viewBox="0 0 20 20" fill="none" stroke="currentColor" stroke-width="2"><circle cx="8.5" cy="8.5" r="6"/><path d="M13 13l5 5"/></svg>' +
    '<input type="search" placeholder="Search the whole document" aria-label="Search the whole document" autocomplete="off"><kbd>/</kbd><div class="rd-results" role="listbox"></div></div>' +
    '<div class="rd-tools"><button class="rd-btn" id="rdAll" type="button" aria-pressed="false" title="Show every section in its written order">Whole page</button></div>';
  var tog = doc.getElementById('themeToggle'); if(tog){ tog.classList.add('rd-btn'); bar.querySelector('.rd-tools').appendChild(tog); }
  holder.style.minWidth = '0';
  area.appendChild(holder); area.appendChild(rail);
  shell.appendChild(side); shell.appendChild(area);
  doc.body.insertBefore(shell, main); doc.body.insertBefore(bar, shell);

  /* Home page: the document's own title block, then a card for each section. */
  var home = { key:'', title:'Contents', nodes:intro, level:1 };
  pages.unshift(home); byKey[''] = home;

  pages.forEach(function(p){
    var box = el('article','rd-page'); p.box = box; box.dataset.key = p.key;
    if(p.level > 1){
      var crumbs = el('div','rd-crumbs');
      crumbs.innerHTML = '<a href="#!/">Contents</a>' + (p.parent ? '<span>&rsaquo;</span><a href="#!/' + p.parent.key + '">' + esc(p.parent.num + '  ' + p.parent.title) + '</a>' : '');
      box.appendChild(crumbs);
    } else box.classList.add('rd-hero');
    p.nodes.forEach(function(n){ box.appendChild(n); });
    if(p.h){ p.h.classList.add('rd-title'); }
    if(p.level > 1){
      var w = words(p.nodes.concat((p.parts || []).reduce(function(a, q){ return a.concat(q.nodes); }, []))), mins = Math.max(1, Math.round(w / 230));
      var bits = []; if(mins <= 45) bits.push(mins + ' min read'); else bits.push('Reference: use the filter or search rather than reading straight through'); if(p.parts && p.parts.length) bits.push(p.parts.length + ' parts');
      var meta = el('div','rd-meta', bits.join(' &middot; '));
      p.h.insertAdjacentElement('afterend', meta);
    }
    holder.appendChild(box);
  });
  main.setAttribute('hidden','');

  function firstLine(p){
    var ask = p.box.querySelector('.asks'); if(ask) return txt(ask);
    var para = Array.prototype.find.call(p.box.querySelectorAll('p'), function(x){ return !x.closest('.rd-meta,.rd-crumbs,.key,figure,.fig,table') && txt(x).length > 40; });
    if(!para) para = p.box.querySelector('.key p, .key, figcaption, .fig .title, td');
    var t = para ? txt(para).replace(/^(How to read it|What to take from it)\.\s*/,'') : ''; return t.length > 190 ? t.slice(0, 187).replace(/\s\S*$/, '') + '...' : t;
  }
  function card(p, n){
    var f = [], tabs = p.box.querySelectorAll('table').length, figs = p.box.querySelectorAll('figure,.fig,.svgfig').length;
    (p.parts || []).forEach(function(q){ tabs += q.box.querySelectorAll('table').length; figs += q.box.querySelectorAll('figure,.fig,.svgfig').length; });
    if(p.parts && p.parts.length) f.push(p.parts.length + ' parts');
    if(figs) f.push(figs + (figs === 1 ? ' figure' : ' figures'));
    if(tabs) f.push(tabs + (tabs === 1 ? ' table' : ' tables'));
    var a = el('a','rd-card'); a.href = '#!/' + p.key;
    a.innerHTML = '<span class="n">' + esc(n) + '</span><span class="t">' + esc(p.title) + '</span><span class="d">' + esc(firstLine(p)) + '</span>' + (f.length ? '<span class="f">' + f.map(function(x){ return '<span>' + x + '</span>'; }).join('') + '</span>' : '');
    return a;
  }
  var grid = el('div','rd-grid');
  pages.filter(function(p){ return p.level === 2; }).forEach(function(p){ grid.appendChild(card(p, 'Section ' + p.num)); });
  home.box.appendChild(grid);
  pages.filter(function(p){ return p.parts && p.parts.length; }).forEach(function(p){
    var list = el('div','rd-sublist'); p.parts.forEach(function(q){ list.appendChild(card(q, q.num || 'Part')); }); p.box.appendChild(list);
  });

  /* Sidebar */
  var nav = '<a class="home" href="#!/">Contents</a><ul class="rd-nav">';
  pages.filter(function(p){ return p.level === 2; }).forEach(function(p){
    nav += '<li data-key="' + p.key + '"><a href="#!/' + p.key + '"><span class="num">' + esc(p.num) + '</span><span>' + esc(p.title) + '</span></a>';
    if(p.parts.length){ nav += '<ul>' + p.parts.map(function(q){ return '<li><a href="#!/' + q.key + '">' + esc((q.num ? q.num + '  ' : '') + q.title) + '</a></li>'; }).join('') + '</ul>'; }
    nav += '</li>';
  });
  side.innerHTML = nav + '</ul>';

  /* Prev and next, in reading order. */
  var order = pages.filter(function(p){ return p.level > 1; });
  order.forEach(function(p, i){
    var pn = el('div','rd-pn'), a = order[i - 1], b = order[i + 1];
    if(a) pn.innerHTML += '<a class="prev" href="#!/' + a.key + '"><small>&larr; Previous</small>' + esc((a.num ? a.num + '  ' : '') + a.title) + '</a>';
    if(b) pn.innerHTML += '<a class="next" href="#!/' + b.key + '"><small>Next &rarr;</small>' + esc((b.num ? b.num + '  ' : '') + b.title) + '</a>';
    p.box.appendChild(pn);
  });

  /* 3. Tables: long tables with long cells read one row at a time; others get a filter. */
  var explorers = [];
  Array.prototype.forEach.call(holder.querySelectorAll('table'), function(t){
    var rows = Array.prototype.filter.call(t.rows, function(r){ return r.querySelector('td'); });
    var headRow = Array.prototype.find.call(t.rows, function(r){ return r.querySelector('th') && !r.querySelector('td'); });
    if(rows.length < FILTER_ROWS) return;
    var cellLen = 0; rows.forEach(function(r){ cellLen += txt(r).length; }); cellLen = cellLen / rows.length / Math.max(1, rows[0].cells.length);
    var heads = headRow ? Array.prototype.map.call(headRow.cells, txt) : [];
    if(rows.length >= EXPLORE_ROWS && cellLen >= EXPLORE_CELL && !t.classList.contains('rw')) explore(t, rows, heads);
    else filterable(t, rows);
  });

  function filterable(t, rows){
    var tools = el('div','rd-tt'), wrap = el('div','rd-tw');
    tools.innerHTML = '<input type="search" placeholder="Filter these ' + rows.length + ' rows" aria-label="Filter rows"><span class="cnt">' + rows.length + ' rows</span>';
    t.parentNode.insertBefore(tools, t); t.parentNode.insertBefore(wrap, t); wrap.appendChild(t);
    var inp = tools.querySelector('input'), cnt = tools.querySelector('.cnt');
    inp.addEventListener('input', function(){
      var q = inp.value.toLowerCase().trim(), shown = 0;
      rows.forEach(function(r){ var hit = !q || r.textContent.toLowerCase().indexOf(q) >= 0; r.classList.toggle('rd-hide', !hit); if(hit) shown++; });
      cnt.textContent = q ? shown + ' of ' + rows.length + ' rows' : rows.length + ' rows';
    });
  }

  function explore(t, rows, heads){
    var x = { t:t, rows:rows, heads:heads, i:0 }, tools = el('div','rd-tt'), box = el('div','rd-x'), list = el('div','rd-x-list'), det = el('div','rd-x-det');
    var sub = rows[0].cells.length > 1 && rows.every(function(r){ return !r.cells[1] || txt(r.cells[1]).length <= 40; }) ? 1 : -1;
    tools.innerHTML = '<input type="search" placeholder="Filter these ' + rows.length + ' ' + (heads[0] ? esc(heads[0].toLowerCase()) + ' rows' : 'rows') + '" aria-label="Filter rows"><span class="cnt">' + rows.length + ' rows, read one at a time</span><button class="rd-btn" type="button">Show as a table</button>';
    rows.forEach(function(r, i){
      var b = el('button'); b.type = 'button';
      b.innerHTML = esc(txt(r.cells[0]).slice(0, 120)) + (sub > 0 && r.cells[sub] ? '<small>' + esc(txt(r.cells[sub])) + '</small>' : '');
      b.addEventListener('click', function(){ show(i, true); });
      list.appendChild(b);
    });
    box.appendChild(list); box.appendChild(det);
    t.parentNode.insertBefore(tools, t); t.parentNode.insertBefore(box, t);
    t.classList.add('rd-xsrc'); t.style.display = 'none';
    var btns = list.children, inp = tools.querySelector('input'), cnt = tools.querySelector('.cnt'), asTable = tools.querySelector('button');
    function show(i, focus){
      x.i = i; Array.prototype.forEach.call(btns, function(b, j){ b.classList.toggle('on', j === i); });
      var r = rows[i], html = '<h4>' + esc(txt(r.cells[0])) + '</h4><div class="pos">' + (i + 1) + ' of ' + rows.length + '</div><dl>';
      for(var c = 1; c < r.cells.length; c++) html += '<dt>' + esc(heads[c] || '') + '</dt><dd>' + r.cells[c].innerHTML + '</dd>';
      det.innerHTML = html + '</dl><div class="rd-x-steps"><button class="rd-btn" type="button" data-d="-1">&larr; Previous row</button><button class="rd-btn" type="button" data-d="1">Next row &rarr;</button></div>';
      det.querySelectorAll('[data-d]').forEach(function(b){ b.addEventListener('click', function(){ step(+b.dataset.d); }); });
      det.scrollTop = 0;
      if(focus){ btns[i].scrollIntoView({ block:'nearest' }); if(window.innerWidth <= 900) det.scrollIntoView({ block:'start', behavior:'smooth' }); }
    }
    function step(d){ var i = x.i; do{ i += d; } while(i >= 0 && i < rows.length && btns[i].classList.contains('rd-hide')); if(i >= 0 && i < rows.length) show(i, true); }
    inp.addEventListener('input', function(){
      var q = inp.value.toLowerCase().trim(), shown = 0, first = -1;
      rows.forEach(function(r, i){ var hit = !q || r.textContent.toLowerCase().indexOf(q) >= 0; btns[i].classList.toggle('rd-hide', !hit); if(hit){ shown++; if(first < 0) first = i; } });
      cnt.textContent = q ? shown + ' of ' + rows.length + ' rows' : rows.length + ' rows, read one at a time';
      if(first >= 0 && btns[x.i].classList.contains('rd-hide')) show(first, false);
      if(shown === 0) det.innerHTML = '<div class="rd-x-empty">No row holds "' + esc(inp.value) + '".</div>';
    });
    asTable.addEventListener('click', function(){
      var on = t.style.display === 'none';
      t.style.display = on ? '' : 'none'; box.style.display = on ? 'none' : ''; inp.style.display = on ? 'none' : '';
      asTable.textContent = on ? 'Read one row at a time' : 'Show as a table';
    });
    x.show = show; x.rowOf = function(tr){ return rows.indexOf(tr); };
    show(0, false); explorers.push(x);
  }

  /* 4. Routing. "#!/15.7" opens a page; a plain "#id" opens the page holding that id. */
  var current = null;
  function pageOf(node){ var a = node.closest && node.closest('.rd-page'); return a ? byKey[a.dataset.key] : null; }
  function open(p, target, smooth){
    if(!p) p = home;
    if(current !== p){
      if(current) current.box.classList.remove('cur');
      p.box.classList.add('cur'); current = p;
      var prose = p.box.querySelectorAll('table,.fig,.svgfig,.rd-x').length === 0;
      p.box.classList.toggle('prose', prose && p.level > 1);
      buildRail(p); markNav(p);
      store('-last', p.key);
      doc.title = (p.level > 1 ? (p.num ? p.num + ' ' : '') + p.title + ' - ' : '') + 'EquityBrief ' + cfg.short;
    }
    root.classList.remove('rd-open');
    if(target){
      var x = explorers.find(function(e){ return e.t.contains(target); });
      if(x){ var tr = target.closest('tr'); var i = x.rowOf(tr); if(i >= 0){ x.show(i, true); target = x.t.previousElementSibling; } }
      setTimeout(function(){ target.scrollIntoView({ block:'start', behavior: smooth ? 'smooth' : 'auto' }); window.scrollBy(0, -70); flash(target); }, 30);
    } else window.scrollTo(0, 0);
  }
  function flash(n){ n.classList.remove('rd-flash'); void n.offsetWidth; n.classList.add('rd-flash'); }
  function markNav(p){
    side.querySelectorAll('a.on').forEach(function(a){ a.classList.remove('on'); });
    side.querySelectorAll('li.open').forEach(function(l){ l.classList.remove('open'); });
    var a = side.querySelector('a[href="#!/' + p.key + '"]'); if(a){ a.classList.add('on'); }
    var top = p.parent || p, li = side.querySelector('li[data-key="' + top.key + '"]'); if(li){ li.classList.add('open'); if(a) a.scrollIntoView({ block:'nearest' }); }
    if(p === home) side.querySelector('.home').classList.add('on');
  }
  var railLinks = [];
  function buildRail(p){
    rail.innerHTML = ''; railLinks = [];
    var hs = Array.prototype.filter.call(p.box.querySelectorAll('h3,h4'), function(h){ return !h.classList.contains('rd-title') && !h.closest('.rd-x,table'); });
    area.classList.toggle('wide', hs.length < 2);
    if(hs.length < 2) return;
    rail.appendChild(el('b', null, 'On this page'));
    hs.forEach(function(h, i){
      if(!h.id) h.id = 'rd-' + p.key.replace(/\W/g,'-') + '-' + i;
      var a = el('a', h.tagName === 'H4' ? 'h4' : '', esc(txt(h))); a.href = '#' + h.id;
      rail.appendChild(a); railLinks.push([a, h]);
    });
  }
  window.addEventListener('scroll', function(){
    if(!railLinks.length) return; var y = 120, on = railLinks[0];
    railLinks.forEach(function(l){ if(l[1].getBoundingClientRect().top < y) on = l; });
    railLinks.forEach(function(l){ l[0].classList.toggle('on', l === on); });
  }, { passive:true });

  function route(smooth){
    var h = decodeURIComponent(location.hash || '');
    if(h.indexOf('#!/') === 0){ open(byKey[h.slice(3)] || home); return; }
    if(h.length > 1){ var t = doc.getElementById(h.slice(1)); if(t){ open(pageOf(t), t, smooth); return; } }
    open(home);
  }
  window.addEventListener('hashchange', function(){ route(true); });
  doc.addEventListener('click', function(e){
    var a = e.target.closest && e.target.closest('a[href^="#"]'); if(!a) return;
    var h = a.getAttribute('href'); if(h.indexOf('#!/') === 0 || h === '#') return;
    var t = doc.getElementById(h.slice(1)); if(!t) return;
    e.preventDefault(); history.pushState(null, '', h); open(pageOf(t), t, true);
  });

  /* 5. Search over every paragraph, item, row, heading and key, across all pages. */
  var index = null, input = bar.querySelector('.rd-search input'), res = bar.querySelector('.rd-results'), hits = [], sel = -1;
  function build(){
    index = [];
    pages.forEach(function(p){
      Array.prototype.forEach.call(p.box.querySelectorAll('p,li,tr,h2,h3,h4,dt,dd,figcaption,.box,.title'), function(n){
        if(n.closest('.rd-crumbs,.rd-meta,.rd-pn,.rd-sublist,.rd-grid,.rd-x,.rd-tt,[data-rd-skip]')) return;
        if(n.tagName === 'LI' && n.querySelector('p,li')) return;
        if(n.tagName !== 'TR' && n.closest('tr')) return;
        if(n.classList.contains('box') && n.closest('figure,.fig') && n.querySelector('.box')) return;
        var t = n.tagName === 'TR' ? Array.prototype.map.call(n.cells, txt).filter(Boolean).join(' · ') : txt(n); if(t.length < 3) return;
        index.push({ n:n, p:p, t:t, l:t.toLowerCase() });
      });
    });
  }
  var STOP = { the:1, a:1, an:1, of:1, and:1, to:1, in:1, at:1, is:1, on:1, it:1, by:1, or:1, for:1, as:1, be:1 };
  function termsOf(q){ var all = q.toLowerCase().split(/\s+/).filter(function(w){ return w.length > 1; }), keep = all.filter(function(w){ return !STOP[w]; }); return keep.length ? keep : all; }
  function reOf(w, flags){ return new RegExp('(^|[^a-z0-9])(' + w.replace(/[.*+?^${}()|[\]\\]/g, '\\$&') + ')', flags || 'i'); }
  function snippet(t, terms){
    var l = t.toLowerCase(), at = l.indexOf(terms[0]), from = Math.max(0, at - 70), s = (from ? '...' : '') + t.slice(from, from + 230) + (t.length > from + 230 ? '...' : '');
    s = esc(s); terms.forEach(function(w){ s = s.replace(reOf(w, 'ig'), '$1<mark class="rd-m">$2</mark>'); });
    return s;
  }
  function search(q){
    if(!index) build();
    var terms = termsOf(q);
    if(!terms.length){ res.classList.remove('show'); return; }
    var phrase = q.toLowerCase().trim(), res_ = terms.map(function(w){ return reOf(w); });
    hits = index.filter(function(e){ return res_.every(function(r){ return r.test(e.l); }); });
    hits.forEach(function(e){ e.s = (e.l.indexOf(phrase) >= 0 ? 10 : 0) + (/^H/.test(e.n.tagName) || e.n.tagName === 'DT' ? 6 : 0) + (e.n.tagName === 'TR' && e.n.cells[0] && e.n.cells[0].textContent.toLowerCase().indexOf(phrase) >= 0 ? 8 : 0) - e.t.length / 4000; });
    hits.sort(function(a, b){ return b.s - a.s; });
    var total = hits.length; hits = hits.slice(0, 80); sel = -1;
    res.innerHTML = '<div class="hd">' + (total ? total + ' place' + (total === 1 ? '' : 's') + (total > 80 ? ', the best 80 shown' : '') + '  &middot;  arrows and Enter to open' : 'Nothing in this document holds all of those words') + '</div>' +
      hits.map(function(e, i){ var p = e.p; return '<a href="#" data-i="' + i + '"><small>' + esc(p.level > 1 ? ((p.parent ? p.parent.num + '  ' + p.parent.title + '  ›  ' : '') + (p.num ? p.num + '  ' : '') + p.title) : 'Opening') + '</small><span>' + snippet(e.t, terms) + '</span></a>'; }).join('');
    res.classList.add('show');
    res.querySelectorAll('a').forEach(function(a){ a.addEventListener('mousedown', function(ev){ ev.preventDefault(); go(+a.dataset.i); }); });
  }
  function go(i){
    var e = hits[i]; if(!e) return; res.classList.remove('show');
    var terms = termsOf(input.value);
    history.pushState(null, '', '#!/' + e.p.key); open(e.p, e.n, false); mark(e.n, terms);
  }
  var marked = [];
  function mark(n, terms){
    marked.forEach(function(m){ var p = m.parentNode; if(p){ p.replaceChild(doc.createTextNode(m.textContent), m); p.normalize(); } }); marked = [];
    var x = explorers.find(function(e){ return e.t.contains(n); }); if(x) n = x.t.previousElementSibling.querySelector('.rd-x-det') || n;
    var re = new RegExp('(?:^|(?<=[^A-Za-z0-9]))(?:' + terms.map(function(w){ return w.replace(/[.*+?^${}()|[\]\\]/g, '\\$&'); }).join('|') + ')', 'ig');
    var walk = doc.createTreeWalker(n, NodeFilter.SHOW_TEXT), list = [], t;
    while((t = walk.nextNode())){ if(!t.parentNode.closest('svg,script,style')) list.push(t); }
    list.forEach(function(t){
      var s = t.nodeValue, out = doc.createDocumentFragment(), last = 0, m; re.lastIndex = 0;
      while((m = re.exec(s))){ out.appendChild(doc.createTextNode(s.slice(last, m.index))); var k = el('mark','rd-m'); k.textContent = m[0]; out.appendChild(k); marked.push(k); last = m.index + m[0].length; }
      if(last){ out.appendChild(doc.createTextNode(s.slice(last))); t.parentNode.replaceChild(out, t); }
    });
  }
  var timer;
  input.addEventListener('input', function(){ clearTimeout(timer); timer = setTimeout(function(){ search(input.value); }, 140); });
  input.addEventListener('focus', function(){ if(input.value.trim()) search(input.value); });
  input.addEventListener('blur', function(){ setTimeout(function(){ res.classList.remove('show'); }, 120); });
  input.addEventListener('keydown', function(e){
    var as = res.querySelectorAll('a');
    if(e.key === 'ArrowDown' || e.key === 'ArrowUp'){ e.preventDefault(); sel = Math.max(0, Math.min(as.length - 1, sel + (e.key === 'ArrowDown' ? 1 : -1))); as.forEach(function(a, i){ a.classList.toggle('on', i === sel); }); if(as[sel]) as[sel].scrollIntoView({ block:'nearest' }); }
    else if(e.key === 'Enter'){ e.preventDefault(); go(sel < 0 ? 0 : sel); input.blur(); }
    else if(e.key === 'Escape'){ input.value = ''; res.classList.remove('show'); input.blur(); }
  });

  /* 6. Keys, the menu and whole-page mode. */
  doc.addEventListener('keydown', function(e){
    if(e.target.closest('input,textarea,select')) return;
    if(e.key === '/' ){ e.preventDefault(); input.focus(); input.select(); }
    else if((e.key === 'ArrowRight' || e.key === 'ArrowLeft') && current && !root.classList.contains('rd-all')){
      var i = order.indexOf(current), n = e.key === 'ArrowRight' ? order[i + 1] : (i > 0 ? order[i - 1] : home);
      if(current === home && e.key === 'ArrowRight') n = order[0];
      if(n){ location.hash = '#!/' + n.key; }
    }
  });
  bar.querySelector('.rd-menu').addEventListener('click', function(){ root.classList.toggle('rd-open'); });
  var allBtn = doc.getElementById('rdAll');
  function setAll(on){ root.classList.toggle('rd-all', on); allBtn.setAttribute('aria-pressed', on ? 'true' : 'false'); allBtn.textContent = on ? 'One section at a time' : 'Whole page'; store('-all', on ? '1' : '0'); if(!on && current) current.box.scrollIntoView(); }
  allBtn.addEventListener('click', function(){ setAll(!root.classList.contains('rd-all')); });

  if(!location.hash){ var last = store('-last'); if(last && byKey[last]) history.replaceState(null, '', '#!/' + last); }
  route(false);
  if(store('-all') === '1') setAll(true);
})();
