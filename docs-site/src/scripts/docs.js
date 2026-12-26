// The pages in the browser: theme, phone menu, page menu, copying, contents, stage and search.
const $ = (selector, root = document) => root.querySelector(selector);
const $$ = (selector, root = document) => [...root.querySelectorAll(selector)];

let index; // of the search, loaded once

// Astro's router replaces the page without loading it again, so everything is attached anew to each page.
// What listens to the whole window stops when the next page comes.
function setup(signal) {
  for (const button of $$('[data-theme]')) button.addEventListener('click', () => {
    const dark = document.documentElement.classList.toggle('dark');
    try { localStorage.setItem('studio-docs-theme', dark ? 'dark' : 'light'); } catch { /* private window */ }
  });

  const header = $('.docs-header');
  const onScroll = () => header.toggleAttribute('data-scrolled', scrollY > 4);
  addEventListener('scroll', onScroll, { passive: true, signal });
  onScroll();

  // The phone menu holds the focus while it is open
  const menu = $('#menu'), opener = $('#menu-open'), frame = $('.docs-frame');
  function showMenu(open) {
    if (menu.hidden === !open) return;
    menu.hidden = !open;
    frame.inert = open;
    document.body.style.overflow = open ? 'hidden' : '';
    opener.setAttribute('aria-expanded', String(open));
    (open ? $('button', menu) : opener).focus();
  }
  opener.addEventListener('click', () => showMenu(menu.hidden));
  $('#menu-close').addEventListener('click', () => showMenu(false));
  menu.addEventListener('click', (event) => { if (event.target.closest('a')) showMenu(false); });
  matchMedia('(min-width: 64rem)').addEventListener('change', () => showMenu(false), { signal });
  for (const chip of $$('[data-tree]')) chip.addEventListener('click', () => {
    for (const other of $$('[data-tree]')) {
      other.setAttribute('aria-pressed', String(other === chip));
      $('#tree-' + other.dataset.tree).hidden = other !== chip;
    }
  });

  // The menu beside Copy page
  const more = $('[data-menu]');
  if (more) {
    const list = more.closest('.docs-menu-anchor').querySelector('.docs-menu');
    const show = (open) => { list.hidden = !open; more.setAttribute('aria-expanded', String(open)); more.dataset.state = open ? 'open' : 'closed'; };
    more.addEventListener('click', () => { show(list.hidden); if (!list.hidden) $('a', list).focus({ focusVisible: false }); });
    document.addEventListener('click', (event) => { if (!event.target.closest('.docs-menu-anchor')) show(false); }, { signal });
    list.addEventListener('keydown', (event) => {
      const links = $$('a', list), at = links.indexOf(document.activeElement);
      if (event.key === 'ArrowDown' || event.key === 'ArrowUp') { event.preventDefault(); links.at((at + (event.key === 'ArrowDown' ? 1 : -1)) % links.length).focus(); }
    });
    document.addEventListener('keydown', (event) => { if (event.key === 'Escape' && !list.hidden) { show(false); more.focus(); } }, { signal });
  }

  async function copy(text, done) {
    try { await navigator.clipboard.writeText(text); done('Copied'); } catch { done('Not copied'); }
  }
  const copyPage = $('[data-copy-page]');
  copyPage?.addEventListener('click', async () => {
    const label = $('span', copyPage);
    const say = (text) => { label.textContent = text; setTimeout(() => { label.textContent = 'Copy page'; }, 1600); };
    const answer = await fetch(copyPage.dataset.copyPage).catch(() => null);
    if (answer?.ok) copy(await answer.text(), say); else say('Not copied');
  });
  for (const button of $$('[data-copy-code]')) button.addEventListener('click', () =>
    copy($('code', button.closest('figure')).textContent, (text) => { button.setAttribute('aria-label', text); button.title = text; setTimeout(() => { button.setAttribute('aria-label', 'Copy code'); button.title = ''; }, 1600); }));

  // The link of the last heading that has reached the top of the window
  function follow(links, show) {
    if (!links.length) return;
    const heads = links.map((link) => document.getElementById(decodeURIComponent(link.hash.slice(1))));
    let shown = -1;
    const mark = () => {
      const end = innerHeight + scrollY >= document.documentElement.scrollHeight - 2;
      const at = end ? heads.length - 1 : Math.max(0, heads.findLastIndex((head) => head.getBoundingClientRect().top < 160));
      if (at !== shown) show(links, shown = at);
    };
    addEventListener('scroll', mark, { passive: true, signal });
    addEventListener('resize', mark, { signal });
    mark();
  }
  // On this page
  follow($$('.docs-toc-link'), (links, at) => links.forEach((link, i) => { link.dataset.active = String(i === at); }));
  // The versions of the Changelog. Their own list scrolls when the version is out of sight, the page never does.
  for (const list of $$('[data-versions]')) follow($$('a', list), (links, at) => {
    links.forEach((link, i) => { if (i === at) link.setAttribute('aria-current', 'true'); else link.removeAttribute('aria-current'); });
    const box = list.parentElement, seen = box.getBoundingClientRect(), row = links[at].getBoundingClientRect();
    if (row.top < seen.top || row.bottom > seen.bottom) box.scrollTop += row.top - seen.top - (seen.height - row.height) / 2;
    if (row.left < seen.left || row.right > seen.right) box.scrollLeft += row.left - seen.left - (seen.width - row.width) / 2;
  });

  // The Changelog appears as you scroll, as the pages of the main site do
  const hidden = $$('.docs-reveal');
  if (hidden.length) {
    const observer = new IntersectionObserver((entries) => {
      for (const { isIntersecting, target } of entries) if (isIntersecting) { target.classList.add('is-visible'); observer.unobserve(target); }
    }, { threshold: 0.18, rootMargin: '0px 0px -4% 0px' });
    for (const item of hidden) observer.observe(item);
    signal.addEventListener('abort', () => observer.disconnect());
  }

  // Design, Logic and Try on the first page
  const stage = $$('.docs-stage-tab');
  function pick(tab) {
    for (const other of stage) {
      const on = other === tab;
      other.setAttribute('aria-selected', String(on));
      other.tabIndex = on ? 0 : -1;
      document.getElementById(other.getAttribute('aria-controls')).hidden = !on;
    }
  }
  stage.forEach((tab, i) => {
    tab.addEventListener('click', () => pick(tab));
    tab.addEventListener('keydown', (event) => {
      const step = { ArrowRight: 1, ArrowLeft: -1 }[event.key];
      if (!step) return;
      const next = stage.at((i + step) % stage.length);
      pick(next);
      next.focus();
    });
  });

  // Search: every word has to be in the section. A match in a title counts most.
  const dialog = $('#search'), input = $('input', dialog), results = $('#search-results');
  let active = -1;
  const fold = (text) => text.toLowerCase();
  const words = () => fold(input.value).split(/\s+/).filter(Boolean);
  // From the start of a word: "id" finds "IDs", not "slider"
  const pattern = (found) => new RegExp('(?<![\\p{L}\\p{N}])(' + found.map((word) => word.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')).join('|') + ')', 'giu');

  function marked(text, found) {
    const part = document.createDocumentFragment();
    text.split(pattern(found)).forEach((piece, i) => {
      if (i % 2) { const mark = document.createElement('mark'); mark.textContent = piece; part.append(mark); } else part.append(piece);
    });
    return part;
  }
  function excerpt(text, found) {
    const at = Math.max(0, text.search(pattern(found)));
    const from = at < 60 ? 0 : text.indexOf(' ', at - 50) + 1;
    const to = text.length - from <= 150 ? text.length : text.lastIndexOf(' ', from + 150);
    return (from ? '… ' : '') + text.slice(from, to) + (to < text.length ? ' …' : '');
  }
  function hit(href, part) {
    const row = document.createElement('a');
    row.className = 'docs-hit';
    row.href = href;
    row.setAttribute('role', 'option');
    row.id = 'hit-' + results.childElementCount;
    row.tabIndex = -1;
    if (part) row.dataset.part = '';
    results.append(row);
    return row;
  }
  function choose(next, scroll = true) {
    const rows = $$('.docs-hit', results);
    if (!rows.length) { active = -1; input.removeAttribute('aria-activedescendant'); return; }
    active = (next + rows.length) % rows.length;
    rows.forEach((row, i) => { row.toggleAttribute('data-active', i === active); row.setAttribute('aria-selected', String(i === active)); });
    input.setAttribute('aria-activedescendant', rows[active].id);
    if (scroll) rows[active].scrollIntoView({ block: 'nearest' });
  }
  function search() {
    results.replaceChildren();
    const found = words();
    if (!found.length || !index) { choose(0); return; }
    const has = (text) => found.every((word) => text.search(pattern([word])) >= 0);
    const pages = index.map((page) => {
      const sections = page.sections.map((section) => ({ ...section, score: section.title && has(section.title) ? 6 : has((section.title ?? '') + ' ' + section.text) ? 1 : 0 })).filter(({ score }) => score);
      return { ...page, sections, score: (has(page.title) ? 20 : 0) + sections.reduce((sum, { score }) => sum + score, 0) };
    }).filter(({ score }) => score).sort((a, b) => b.score - a.score).slice(0, 8);
    for (const page of pages) {
      const head = hit(page.href), small = document.createElement('small'), strong = document.createElement('strong');
      small.textContent = page.path.join(' › ');
      strong.append(marked(page.title, found));
      head.append(small, strong);
      for (const { id, title, text } of page.sections.sort((a, b) => b.score - a.score).slice(0, 4)) {
        const row = hit(page.href + (id ? '#' + id : ''), true);
        if (title) { const name = document.createElement('strong'); name.append('# ', marked(title, found)); row.append(name); }
        if (text.search(pattern(found)) >= 0) { const line = document.createElement('div'); line.append(marked(excerpt(text, found), found)); row.append(line); }
      }
    }
    if (!pages.length) {
      const none = document.createElement('p');
      none.className = 'docs-search-empty';
      none.textContent = 'Nothing found for “' + input.value.trim() + '”';
      results.append(none);
    }
    choose(0, false);
    results.scrollTop = 0;
  }
  async function openSearch() {
    if (dialog.open) return;
    showMenu(false);
    dialog.showModal();
    input.select();
    if (index) return;
    try {
      const answer = await fetch(dialog.dataset.index);
      if (!answer.ok) throw new Error(String(answer.status));
      index = await answer.json();
      search();
    } catch {
      const failed = document.createElement('p');
      failed.className = 'docs-search-empty';
      failed.textContent = 'The search did not load. Close it and try again.';
      results.replaceChildren(failed);
    }
  }
  $('#search-open').addEventListener('click', openSearch);
  $('#search-close').addEventListener('click', () => dialog.close());
  dialog.addEventListener('click', (event) => { if (event.target === dialog || event.target.closest('a')) dialog.close(); });
  results.addEventListener('mousemove', (event) => { const at = $$('.docs-hit', results).indexOf(event.target.closest('.docs-hit')); if (at >= 0 && at !== active) choose(at, false); });
  input.addEventListener('input', search);
  input.addEventListener('keydown', (event) => {
    if (event.key === 'ArrowDown') { event.preventDefault(); choose(active + 1); }
    if (event.key === 'ArrowUp') { event.preventDefault(); choose(active - 1); }
    if (event.key === 'Enter') { event.preventDefault(); $$('.docs-hit', results)[active]?.click(); }
  });
  document.addEventListener('keydown', (event) => {
    if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k') { event.preventDefault(); openSearch(); return; }
    if (menu.hidden || dialog.open) return;
    if (event.key === 'Escape') showMenu(false);
    if (event.key !== 'Tab') return;
    const stops = $$('a, button', menu).filter((item) => item.offsetParent);
    const first = stops[0], last = stops.at(-1);
    if (event.shiftKey ? document.activeElement === first : document.activeElement === last) { event.preventDefault(); (event.shiftKey ? last : first).focus(); }
  }, { signal });
}

let page = new AbortController(), sideScroll = 0;
setup(page.signal);
document.addEventListener('astro:before-swap', () => { sideScroll = $('.docs-sidebar-scroll').scrollTop; });
// Before the new page is painted. The theme itself is set by the script in the head.
document.addEventListener('astro:after-swap', () => {
  page.abort();
  page = new AbortController();
  $('.docs-sidebar-scroll').scrollTop = sideScroll;
  setup(page.signal);
});
