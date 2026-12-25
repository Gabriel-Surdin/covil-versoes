// Muda na tela só o que mudou, em vez de refazer tudo: não pisca, não perde clique, foco, rolagem nem o que está sendo escrito.
// Itens de lista levam data-k (nome único entre os irmãos) para serem reconhecidos quando mudam de lugar.
'use strict';
// Botão desligado que termina em "…" está trabalhando: ganha a rodinha, em qualquer tela
const vivo = (html) => html.includes('…') ? html.replace(/<button ([^>]*?)\bdisabled\b([^>]*)>((?:(?!<\/button>)[^])*?…)<\/button>/g, '<button $1disabled data-vai$2>$3</button>') : html;
function trocar(alvo, html) { const t = document.createElement('template'); t.innerHTML = vivo(html); igualar(alvo, t.content); }
function igualar(a, b) {
  const comNome = new Map(); for (const v of a.children) if (v.dataset.k) comNome.set(v.dataset.k, v);
  let aqui = a.firstChild;
  for (const n of [...b.childNodes]) {
    const k = n.dataset && n.dataset.k; let v = null;
    if (k) { v = comNome.get(k); comNome.delete(k); if (v && v.nodeName !== n.nodeName) v = null; }
    else if (aqui && aqui.nodeName === n.nodeName && !(aqui.dataset && aqui.dataset.k)) v = aqui;
    if (!v) { a.insertBefore(n, aqui); continue; }
    if (v === aqui) aqui = aqui.nextSibling; else a.insertBefore(v, aqui);
    if (v.nodeType !== 1) { if (v.nodeValue !== n.nodeValue) v.nodeValue = n.nodeValue; continue; }
    if (v.nodeName === 'IMG') { if (v.getAttribute('src') !== n.getAttribute('src')) v.replaceWith(n); continue; }
    for (const { name, value } of n.attributes) if (v.getAttribute(name) !== value) v.setAttribute(name, value);
    for (const { name } of [...v.attributes]) if (!n.hasAttribute(name)) v.removeAttribute(name);
    if (v.nodeName === 'VIDEO') continue; // quem cuida dele é o ficha.js
    if (v.nodeName === 'INPUT') { if (v !== document.activeElement && v.value !== (n.getAttribute('value') || '')) v.value = n.getAttribute('value') || ''; continue; }
    igualar(v, n);
  }
  while (aqui) { const x = aqui.nextSibling; aqui.remove(); aqui = x; }
}
// Imagens: surgem quando estão prontas; as já vistas aparecem na hora; a que falha some e fica o nome do jogo
const Vistas = new Set(), Quebradas = new Set();
const img = (src, preguica) => !src || Quebradas.has(src) ? '' : `<img src="${esc(src)}" alt="" ${Vistas.has(src) ? 'class="ok" decoding="sync"' : preguica ? 'loading="lazy"' : ''}>`;
document.addEventListener('load', (e) => { const i = e.target; if (i.nodeName === 'IMG') { Vistas.add(i.getAttribute('src')); i.classList.add('ok'); } }, true);
document.addEventListener('error', (e) => { const i = e.target; if (i.nodeName === 'IMG') { Quebradas.add(i.getAttribute('src')); i.remove(); desenhar(); } }, true);
