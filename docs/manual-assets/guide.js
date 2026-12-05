// Progressive enhancements: the complete guide remains readable from file:// without JS.
(() => {
  document.documentElement.classList.add('js');
  const menu = document.querySelector('.menu-button');
  const contentsDialog = document.querySelector('.contents-dialog');
  const contents = document.querySelector('.contents');
  const search = document.querySelector('#guide-search');
  const contentsScrollKey = 'startrail-guide:contents-scroll:' + new URL('.', document.querySelector('.guide-home-link').href).pathname;
  const normalize = text => text.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLocaleLowerCase();
  let contentsOpener;
  // Mobile keyboards can resize the visual viewport without changing 100dvh.
  function updateDialogViewport() {
    const viewport = window.visualViewport;
    if (!viewport) return;
    document.documentElement.classList.toggle('compact-guide-viewport', viewport.scale === 1 && viewport.height <= 500);
    const style = document.documentElement.style;
    if (viewport.scale !== 1) {
      style.removeProperty('--guide-viewport-height');
      style.removeProperty('--guide-viewport-top');
      return;
    }
    style.setProperty('--guide-viewport-height', viewport.height + 'px');
    style.setProperty('--guide-viewport-top', viewport.offsetTop + 'px');
  }
  window.visualViewport?.addEventListener('resize', updateDialogViewport);
  window.visualViewport?.addEventListener('scroll', updateDialogViewport);
  updateDialogViewport();
  function saveContentsScroll() {
    if (!contents?.clientHeight) return;
    try { sessionStorage.setItem(contentsScrollKey, String(contents.scrollTop)); } catch { /* Optional offline storage. */ }
  }
  function restoreContentsScroll() {
    try {
      const saved = sessionStorage.getItem(contentsScrollKey);
      if (saved !== null && Number.isFinite(Number(saved))) contents.scrollTop = Number(saved);
    } catch { /* Keep navigation working when storage is disabled. */ }
    contents.querySelector('[aria-current="page"]')?.scrollIntoView({ block:'nearest' });
  }
  document.querySelectorAll('.open-contents').forEach(button => button.addEventListener('click', () => {
    contentsOpener = button;
    contentsDialog.showModal();
    menu.setAttribute('aria-expanded', 'true');
    restoreContentsScroll();
    search.focus({ preventScroll:true });
  }));
  document.querySelector('.close-contents').addEventListener('click', () => contentsDialog.close());
  contentsDialog.addEventListener('close', () => {
    saveContentsScroll();
    menu.setAttribute('aria-expanded', 'false');
    contentsOpener?.focus({ preventScroll:true });
  });
  contentsDialog.querySelectorAll('a').forEach(link => link.addEventListener('click', () => { saveContentsScroll(); contentsDialog.close(); }));
  document.querySelector('.print-button').addEventListener('click', () => { contentsDialog.close(); window.print(); });
  window.addEventListener('pagehide', saveContentsScroll);
  function wordsMatch(text, query) {
    return normalize(query).trim().split(/\s+/).filter(Boolean).every(word => normalize(text).includes(word));
  }
  const links = [...contents.querySelectorAll('a[data-chapter]')];
  search.addEventListener('input', () => {
    let count = 0;
    links.forEach(link => { link.hidden = !wordsMatch(link.textContent, search.value); if (!link.hidden) count++; });
    document.querySelector('#search-empty').hidden = count !== 0;
    contents.querySelectorAll('.nav-group').forEach(group => {
      let item = group.nextElementSibling, visible = false;
      while (item && !item.classList.contains('nav-group')) { if (!item.hidden) visible = true; item = item.nextElementSibling; }
      group.hidden = !visible;
    });
  });
  const topicSearch = document.querySelector('#topic-search');
  let group = 'all';
  function filterTopics() {
    if (!topicSearch) return;
    let count = 0;
    document.querySelectorAll('#topic-list [data-topic]').forEach(link => {
      link.hidden = !wordsMatch(link.textContent, topicSearch.value) || (group !== 'all' && link.dataset.group !== group);
      if (!link.hidden) count++;
    });
    document.querySelector('#topic-empty').hidden = count !== 0;
  }
  topicSearch?.addEventListener('input', filterTopics);
  document.querySelectorAll('[data-filter]').forEach(button => button.addEventListener('click', () => {
    group = button.dataset.filter;
    document.querySelectorAll('[data-filter]').forEach(item => item.setAttribute('aria-pressed', String(item === button)));
    filterTopics();
  }));
  // Reuse the translated column headings when a simple table becomes a mobile field list.
  document.querySelectorAll('.table-wrap table').forEach(table => {
    const headings = [...(table.tHead?.rows[0]?.cells || [])];
    const rows = [...table.tBodies].flatMap(body => [...body.rows]);
    if (!headings.length || !rows.length || [...headings, ...rows.flatMap(row => [...row.cells])]
      .some(cell => cell.colSpan !== 1 || cell.rowSpan !== 1) || rows.some(row => row.cells.length !== headings.length)) return;
    table.classList.add('mobile-table');
    table.setAttribute('role', 'table');
    headings.forEach(heading => heading.scope = 'col');
    rows.forEach(row => [...row.cells].forEach((cell, index) => cell.dataset.label = headings[index].textContent.trim()));
  });
  const languageLink = document.querySelector('[data-other-language]');
  // URL fragments are visitor input; incomplete percent escapes must not stop the guide.
  function anchorTarget() {
    try { return document.getElementById(decodeURIComponent(location.hash.slice(1))); }
    catch { return null; }
  }
  const progress = document.querySelector('.reading-progress');
  const steps = [...document.querySelectorAll('.step')];
  function markStep() {
    if (!steps.length) return;
    let current = steps[0];
    for (const step of steps) if (step.getBoundingClientRect().top < innerHeight * .45) current = step;
    document.querySelectorAll('.step-nav a').forEach(link => {
      if (link.hash === '#' + current.id) {
        const changed = link.getAttribute('aria-current') !== 'step';
        link.setAttribute('aria-current', 'step');
        if (changed && innerWidth <= 760) {
          const rail = link.closest('ol');
          const item = link.getBoundingClientRect(), bounds = rail.getBoundingClientRect();
          if (item.left < bounds.left) rail.scrollLeft += item.left - bounds.left;
          else if (item.right > bounds.right) rail.scrollLeft += item.right - bounds.right;
        }
      }
      else link.removeAttribute('aria-current');
    });
  }
  function update() {
    if (languageLink) {
      const hash = location.hash && anchorTarget() ? location.hash : '';
      languageLink.href = languageLink.dataset.otherLanguage + hash;
    }
    const range = document.documentElement.scrollHeight - innerHeight;
    progress.style.width = (range > 0 ? Math.min(100, scrollY / range * 100) : 0) + '%';
    markStep();
  }
  let pending = false;
  addEventListener('scroll', () => { if (!pending) { pending = true; requestAnimationFrame(() => { update(); pending = false; }); } }, { passive:true });
  addEventListener('resize', update);
  function revealAnchor() {
    if (!location.hash) return;
    const target = anchorTarget();
    if (!target) return;
    const details = target.closest('details');
    if (details) details.open = true;
  }
  document.querySelectorAll('.step-nav a,.step-actions a[href^="#"]').forEach(link => link.addEventListener('click', event => {
    const target = document.getElementById(link.hash.slice(1));
    if (!target) return;
    event.preventDefault();
    history.pushState(null, '', link.hash);
    target.focus({ preventScroll:true });
    const headerHeight = document.querySelector('.site-header').getBoundingClientRect().height;
    const railHeight = innerWidth <= 760 ? document.querySelector('.step-nav').getBoundingClientRect().height : 0;
    scrollTo({ top:Math.max(0,target.getBoundingClientRect().top + scrollY - headerHeight - railHeight - 24), behavior:'instant' });
    update();
  }));
  addEventListener('hashchange', () => { revealAnchor(); update(); });
  addEventListener('popstate', () => { revealAnchor(); update(); });
  const dialog = document.querySelector('.image-dialog');
  const dialogImage = dialog.querySelector('img');
  const imageScroll = dialog.querySelector('.image-scroll');
  let previousFocus;
  function setImageZoom(actual, point) {
    imageScroll.classList.toggle('actual', actual);
    dialog.querySelectorAll('[data-zoom]').forEach(button =>
      button.setAttribute('aria-pressed', String((button.dataset.zoom === 'actual') === actual)));
    if (actual && point) {
      imageScroll.scrollLeft = dialogImage.clientWidth * point.x - imageScroll.clientWidth / 2;
      imageScroll.scrollTop = dialogImage.clientHeight * point.y - imageScroll.clientHeight / 2;
    } else {
      imageScroll.scrollTo(0, 0);
    }
  }
  document.querySelectorAll('.zoom-image').forEach(link => link.addEventListener('click', event => {
    if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey || typeof dialog.showModal !== 'function') return;
    event.preventDefault();
    previousFocus = link;
    dialogImage.src = link.href;
    dialogImage.alt = link.querySelector('img').alt;
    dialog.querySelector('p').textContent = link.closest('figure').querySelector('figcaption').textContent;
    setImageZoom(false);
    dialog.showModal();
    dialog.querySelector('.close-image').focus();
  }));
  dialog.querySelector('.close-image').addEventListener('click', () => dialog.close());
  dialog.querySelectorAll('[data-zoom]').forEach(button => button.addEventListener('click', () => {
    setImageZoom(button.dataset.zoom === 'actual');
    imageScroll.focus();
  }));
  dialogImage.addEventListener('dblclick', event => {
    const bounds = dialogImage.getBoundingClientRect();
    setImageZoom(!imageScroll.classList.contains('actual'), {
      x:(event.clientX - bounds.left) / bounds.width,
      y:(event.clientY - bounds.top) / bounds.height,
    });
  });
  dialog.addEventListener('close', () => previousFocus?.focus({ preventScroll:true }));
  [dialog,contentsDialog].forEach(modal => modal.addEventListener('click', event => {
    if (event.target !== modal) return;
    const rect = modal.getBoundingClientRect();
    if (event.clientX < rect.left || event.clientX > rect.right || event.clientY < rect.top || event.clientY > rect.bottom) modal.close();
  }));
  // Keep former long-manual and module-page bookmarks working.
  const wanted = location.hash;
  if (wanted && !document.getElementById(wanted.slice(1))) {
    const destination = links.find(link => link.dataset.chapter === wanted.slice(1));
    if (destination) location.replace(destination.href + wanted);
  }
  revealAnchor();
  update();
})();
