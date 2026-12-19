// eShop API docs: builds the header, left menu and right outline around Swagger UI from the OpenAPI document.
(function () {
  const $ = (selector, root) => (root || document).querySelector(selector);
  const el = (tag, attrs, html) => Object.assign(document.createElement(tag), attrs || {}, html === undefined ? {} : { innerHTML: html });
  const esc = (text) => String(text ?? '').replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));

  const saved = localStorage.getItem('docs-theme');
  document.documentElement.dataset.theme = saved || (matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light');

  const wait = setInterval(() => {
    if (window.ui && $('.swagger-ui .topbar-wrapper')) { clearInterval(wait); init(); }
  }, 100);

  function init() {
    buildHeader();
    const left = el('nav', { className: 'docs-left' });
    const right = el('aside', { className: 'docs-right' });
    document.body.append(left, right);
    load(left, right);
    const select = $('.download-url-wrapper select');
    if (select) select.addEventListener('change', () => setTimeout(() => load(left, right), 600));
  }

  function buildHeader() {
    const bar = $('.swagger-ui .topbar-wrapper');
    const select = $('.download-url-wrapper', bar);
    const brand = el('a', { className: 'docs-brand', href: '#' }, '<span class="docs-logo">e</span><span>eShop</span>');
    const pill = el('span', { className: 'docs-pill', id: 'docs-version' }, 'v1.0');
    const search = el('div', { className: 'docs-search' }, '<input type="search" placeholder="Search endpoints..." aria-label="Search endpoints">');
    const links = el('div', { className: 'docs-links' }, '<a class="active" href="#">Reference</a>');
    const toggle = el('button', { title: 'Light / dark', type: 'button' }, '&#9788;');
    toggle.onclick = () => {
      const next = document.documentElement.dataset.theme === 'dark' ? 'light' : 'dark';
      document.documentElement.dataset.theme = next; localStorage.setItem('docs-theme', next);
    };
    links.append(toggle);
    bar.prepend(brand, pill, search);
    if (select) bar.append(select);
    bar.append(links);
    $('input', search).addEventListener('input', (e) => {
      const q = e.target.value.trim().toLowerCase();
      document.querySelectorAll('.docs-item').forEach((item) => { item.style.display = item.dataset.text.includes(q) ? '' : 'none'; });
    });
  }

  async function load(left, right) {
    const url = new URL(window.ui.specSelectors.url(), location.href).href;
    let spec;
    try { spec = await (await fetch(url)).json(); } catch { return; }
    $('#docs-version').textContent = 'v' + (spec.info && spec.info.version || '');

    const groups = {};
    Object.entries(spec.paths || {}).forEach(([path, methods]) => Object.entries(methods).forEach(([method, op]) => {
      const tag = (op.tags && op.tags[0]) || 'Default';
      (groups[tag] = groups[tag] || []).push({ tag, method, path, id: op.operationId, summary: op.summary || path });
    }));

    left.innerHTML = '<h2>Overview</h2>';
    right.innerHTML = '<h3>On This Page</h3><a href="#" data-go="top" class="active">Overview</a>';
    Object.entries(groups).forEach(([tag, ops]) => {
      const group = el('div', { className: 'docs-group' }, '<button type="button"><span>' + esc(tag) + '</span><span>&#8964;</span></button>');
      const items = el('div', { className: 'docs-items' });
      group.firstChild.onclick = () => group.classList.toggle('closed');
      right.append(el('div', { className: 'docs-section' }, esc(tag)));
      ops.forEach((op) => {
        const text = (op.summary + ' ' + op.method + ' ' + op.path).toLowerCase();
        const item = el('button', { className: 'docs-item', type: 'button' }, '<span class="docs-method ' + op.method + '">' + op.method.toUpperCase() + '</span><span>' + esc(op.summary) + '</span>');
        item.dataset.text = text; item.dataset.id = 'operations-' + op.tag + '-' + op.id;
        item.onclick = () => go(item.dataset.id);
        items.append(item);
        const link = el('a', { href: '#' }, esc(op.summary));
        link.dataset.id = item.dataset.id; link.onclick = (e) => { e.preventDefault(); go(link.dataset.id); };
        right.append(link);
      });
      group.append(items); left.append(group);
    });
    right.append(el('div', { className: 'docs-help' }, '<strong>Need a token?</strong>Click <b>Authorize</b>, keep client id <code>eshop-dev-cli</code>, then sign in as <code>customer1</code>, <code>manager1</code> or <code>admin1</code>. Try it out then calls the backend through the gateway.'));
    right.querySelector('[data-go="top"]').onclick = (e) => { e.preventDefault(); scrollTo({ top: 0, behavior: 'smooth' }); };
    spy();
  }

  function go(id) {
    const target = document.getElementById(id);
    if (!target) return;
    if (!target.classList.contains('is-open')) { const summary = $('.opblock-summary-control', target); if (summary) summary.click(); }
    target.scrollIntoView({ behavior: 'smooth', block: 'start' });
    mark(id);
  }

  function mark(id) {
    document.querySelectorAll('.docs-item, .docs-right a[data-id]').forEach((n) => n.classList.toggle('active', n.dataset.id === id));
  }

  function spy() {
    const seen = new IntersectionObserver((entries) => {
      const hit = entries.filter((e) => e.isIntersecting).sort((a, b) => a.boundingClientRect.top - b.boundingClientRect.top)[0];
      if (hit) mark(hit.target.id);
    }, { rootMargin: '-80px 0px -65% 0px' });
    document.querySelectorAll('.opblock').forEach((n) => seen.observe(n));
  }
})();
