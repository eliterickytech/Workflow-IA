(() => {
  const input = document.querySelector('#doc-search');
  const results = document.querySelector('#search-results');
  const normalize = text => text.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase();
  function search() {
    const terms = normalize(input.value.trim()).split(/\s+/).filter(Boolean);
    results.replaceChildren(); results.hidden = !terms.length;
    if (!terms.length) return;
    const matches = (window.WORKFLOW_DOCS_INDEX || []).map(item => {
      const title = normalize(item.title), text = normalize(item.text);
      return { item, score: terms.every(t => title.includes(t) || text.includes(t)) ? terms.reduce((s,t) => s + (title===t ? 100 : title.includes(t) ? 10 : 1), 0) : 0 };
    }).filter(x => x.score).sort((a,b) => b.score-a.score);
    const count = document.createElement('p'); count.textContent = `${matches.length} resultados. Exibindo ate 40.`; results.append(count);
    for (const { item } of matches.slice(0,40)) {
      const a = document.createElement('a'); a.href = document.body.dataset.searchRoot + item.url; a.textContent = item.title;
      const meta = document.createElement('small'); meta.textContent = item.kind; a.append(meta); results.append(a);
    }
  }
  document.querySelector('.search-form')?.addEventListener('submit', e => { e.preventDefault(); search(); });
  let timer; input?.addEventListener('input', () => { clearTimeout(timer); timer=setTimeout(search,180); });
  const query = new URLSearchParams(location.search).get('q'); if(query && input) { input.value=query; search(); }
  try { if(localStorage.getItem('workflow-docs-theme')==='dark') document.body.classList.add('dark'); } catch {}
  document.querySelector('[data-theme]')?.addEventListener('click', () => { const dark=document.body.classList.toggle('dark'); try { localStorage.setItem('workflow-docs-theme',dark?'dark':'light'); } catch {} });
  document.querySelector('[data-print]')?.addEventListener('click', () => { document.querySelectorAll('details').forEach(d=>d.open=true); window.print(); });
  const dialog=document.querySelector('#image-dialog');
  document.querySelectorAll('[data-image]').forEach(a=>a.addEventListener('click',event=>{ if(!dialog?.showModal)return; event.preventDefault(); const image=a.querySelector('img'), enlarged=dialog.querySelector('img'); enlarged.src=image.src; enlarged.alt=image.alt; dialog.querySelector('p').textContent=a.parentElement.querySelector('figcaption')?.textContent || image.alt; dialog.showModal(); }));
  document.querySelector('[data-close-image]')?.addEventListener('click',()=>dialog.close());
  dialog?.addEventListener('click',e=>{if(e.target===dialog)dialog.close();});
})();
