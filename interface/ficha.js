// O miolo da página de um jogo, igual na Loja e na Biblioteca: galeria com vídeo, sobre, DLCs, requisitos comparados ao
// PC, análises e conquistas. Os dados chegam na mensagem "ficha", pelo número do jogo na Steam.
'use strict';
const Fi = { fichas: {}, dlcs: {}, analises: {}, aba: {}, midia: {}, aberto: {}, lidas: new Set(), idioma: 'br', tocando: false, limpo: {} };
const appDaTela = () => E.tela === 'produto' ? Bib.produto.app : E.tela === 'jogo' ? (Bib.sobre[Bib.jogo] || {}).app : 0;
const pedirFicha = (app) => { if (app && !Fi.fichas[app]) mandar('jogo', { acao: 'ficha', id: String(app) }); };

// O texto da Steam vem com HTML: passa só o que é texto e imagem dela, sem nenhum atributo a mais
function limpar(html) {
  const doc = new DOMParser().parseFromString('<div>' + String(html || '') + '</div>', 'text/html'), pode = new Set(['P', 'BR', 'UL', 'OL', 'LI', 'B', 'STRONG', 'I', 'EM', 'H1', 'H2', 'H3', 'IMG']), some = new Set(['SCRIPT', 'STYLE', 'IFRAME', 'OBJECT', 'EMBED', 'FORM', 'INPUT', 'BUTTON', 'TEXTAREA', 'SELECT', 'LINK', 'META', 'SVG', 'MATH', 'TEMPLATE', 'VIDEO', 'AUDIO', 'NOSCRIPT']);
  const andar = (n) => { for (const c of [...n.children]) { if (some.has(c.nodeName.toUpperCase())) { c.remove(); continue; } andar(c); if (!pode.has(c.nodeName)) { c.replaceWith(...c.childNodes); continue; } const src = c.nodeName === 'IMG' ? c.getAttribute('src') || '' : ''; for (const a of [...c.attributes]) c.removeAttribute(a.name); if (c.nodeName === 'IMG') { if (!/^https:\/\/[a-z0-9.-]+\.steamstatic\.com\//.test(src)) c.remove(); else { c.setAttribute('src', src); c.setAttribute('loading', 'lazy'); c.setAttribute('alt', ''); } } } };
  const r = doc.body.firstChild; andar(r); return r.innerHTML.replace(/(<br>\s*){3,}/g, '<br><br>');
}

// ---------- galeria ----------
const midias = (F) => !F ? [] : [...F.videos.map((v, i) => ({ ...v, video: true, capa: (F.fotos[i] || {}).g || v.foto })), ...F.fotos];
function galeria(app, reserva) {
  const D = Fi.fichas[app], l = D && D.ficha ? midias(D.ficha) : [], i = Math.min(Fi.midia[app] || 0, Math.max(0, l.length - 1)), m = l[i];
  if (!m) return D || !app ? (reserva ? `<div class="galeria"><div class="palco">${img(reserva)}</div></div>` : '') : `<div class="galeria"><div class="palco">${img(reserva)}</div><div class="tiras"></div></div>`;
  const centro = !m.video ? `<button class="cheio" data-k="f${i}" data-tela="${i - D.ficha.videos.length}" aria-label="Ampliar imagem">${img(m.g)}</button>` : Fi.tocando ? `<video class="cheio" data-k="v${i}" id="video" controls playsinline poster="${esc(m.capa)}" data-hls="${esc(m.hls)}" data-mp4="${esc(m.mp4)}"></video>` : `<button class="cheio" data-k="c${i}" data-acao="tocar" aria-label="Ver o vídeo ${esc(m.nome)}">${img(m.capa)}<span class="play">${ic('play!', 30)}</span></button>`;
  return `<div class="galeria"><div class="palco">${centro}${l.length > 1 && !(m.video && Fi.tocando) ? `<button class="bt q esq" data-midia="${(i + l.length - 1) % l.length}" aria-label="Anterior">${ic('arrow-left', 18)}</button><button class="bt q dir" data-midia="${(i + 1) % l.length}" aria-label="Próxima">${ic('arrow-right', 18)}</button>` : ''}</div>
    ${l.length > 1 ? `<div class="tiras" data-fila="tiras">${l.map((x, k) => `<button data-k="${k}" data-midia="${k}" class="${k === i ? 'on' : ''}" aria-label="${x.video ? 'Vídeo' : 'Imagem'} ${k + 1}" aria-pressed="${k === i}">${img(x.video ? x.foto : x.p, true)}${x.video ? `<span class="play">${ic('play!', 14)}</span>` : ''}</button>`).join('')}</div>` : ''}</div>`;
}
function irMidia(i) {
  const a = appDaTela(); Fi.midia[a] = i; Fi.tocando = false; desenhar();
  const t = $('.tiras'), on = t && t.querySelector('.on'); if (on) { const e = on.offsetLeft - t.offsetLeft, d = e + on.offsetWidth; if (e < t.scrollLeft) t.scrollTo({ left: e - 60, behavior: 'smooth' }); else if (d > t.scrollLeft + t.clientWidth) t.scrollTo({ left: d - t.clientWidth + 60, behavior: 'smooth' }); }
}
// Vídeo: só carrega quando a pessoa clica. A Steam entrega em HLS; se este navegador não souber, o hls.js toca
let hls = null, hlsVem = null;
function pararVideo() { if (hls) { hls.destroy(); hls = null; } Fi.tocando = false; }
function ligarVideo() {
  const v = $('#video'); if (!v) { if (hls) { hls.destroy(); hls = null; } return; } if (v.ligado) return; v.ligado = true;
  const toca = () => v.play().catch(() => {}), falhou = () => { if (!v.isConnected) return; pararVideo(); desenhar(); aviso('Não consegui tocar este vídeo'); };
  if (v.dataset.mp4) { v.src = v.dataset.mp4; v.onerror = falhou; return toca(); }
  const nativo = () => { v.src = v.dataset.hls; v.onerror = falhou; toca(); };
  hlsVem = hlsVem || new Promise((ok, erro) => { const s = document.createElement('script'); s.src = 'terceiros/hls.min.js'; s.onload = ok; s.onerror = erro; document.head.append(s); });
  hlsVem.then(() => { if (!v.isConnected) return; if (!window.Hls || !Hls.isSupported()) return nativo(); hls = new Hls({ capLevelToPlayerSize: true }); hls.on(Hls.Events.ERROR, (e, d) => { if (d.fatal) falhou(); }); hls.loadSource(v.dataset.hls); hls.attachMedia(v); toca(); }, falhou);
}

// ---------- abas ----------
function abasDaFicha(app, extras = []) {
  const D = Fi.fichas[app], F = D && D.ficha, l = [['geral', 'Visão geral']]; if (F) { if (F.dlcs.length) l.push(['dlcs', 'DLCs', F.dlcs.length]); if (F.min || F.rec) l.push(['requisitos', 'Requisitos']); } if (D && D.votos >= 10) l.push(['analises', 'Análises']); if (F && !F.base) l.push(['novidades', 'Novidades']); if (D && D.conquistas) l.push(['conquistas', 'Conquistas', D.conquistas.feitas + '/' + D.conquistas.total]);
  return l;
}
const abaAtual = (app) => { const a = Fi.aba[app] || 'geral'; return abasDaFicha(app).some((x) => x[0] === a) ? a : 'geral'; };
function corpoDaFicha(app, reserva, curta) {
  const D = Fi.fichas[app], a = abaAtual(app), l = abasDaFicha(app);
  return `${l.length > 1 ? `<div class="chips abinhas">${l.map(([k, n, ct]) => `<button class="pil ${k === a ? 'ativa' : ''}" data-ficha="${k}" ${k === a ? 'aria-current="page"' : ''}>${n}${ct ? `<span class="ct">${ct}</span>` : ''}</button>`).join('')}</div>` : ''}
    <div class="col g16" data-k="aba-${a}">${a === 'geral' ? galeria(app, reserva) + textoDaFicha(app, D, curta) : a === 'dlcs' ? abaDlcs(app) : a === 'requisitos' ? abaRequisitos(D) : a === 'analises' ? abaAnalises(app, D) : a === 'novidades' ? abaNovidades(app) : abaConquistas(D)}</div>`;
}
function textoDaFicha(app, D, curta) {
  const F = D && D.ficha; if (!F) return curta ? `<section class="card a"><h2>Sobre</h2><p data-dado>${esc(curta)}</p></section>` : '';
  const t = Fi.limpo[app] || (Fi.limpo[app] = limpar(F.sobre) || esc(F.curta)), longo = t.length > 900, ab = Fi.aberto[app];
  return t ? `<section class="card a"><h2>Sobre</h2><div class="prosa ${longo && !ab ? 'curta' : ''}" data-dado>${t}</div>${longo ? `<div><button class="bt" data-acao="ler-tudo">${ab ? 'Mostrar menos' : 'Ler tudo'}</button></div>` : ''}</section>` : '';
}
function abaDlcs(app) {
  const l = Fi.dlcs[app]; if (!l) return '<span class="ap espera">Buscando as DLCs…</span>'; if (!l.length) return '<div class="vazio" style="padding-top:40px"><h2>Nenhuma DLC à venda no Brasil</h2></div>';
  return `<div class="lista">${l.map(({ item: o, meu }) => `<button class="desejo" data-k="${esc(o.id)}" data-produto="${esc(o.id)}"><span class="foto"><span class="semcapa">${img(o.imagem) ? '' : esc(o.nome)}</span>${img(o.imagem, true)}</span><span class="col cresce"><b class="nome corta" data-dado>${esc(o.nome)}</b>${meu || o.semPreco ? '' : `<small>Na ${esc(o.loja)}</small>`}</span>${meu ? '<small>Já é sua</small>' : precoDe(o)}</button>`).join('')}</div>`;
}
function abaRequisitos(D) {
  const F = D.ficha, e = REQ.estimar(F.min, F.rec, D.pc), N = REQ.NIVEIS, c = (eu, min) => eu && min ? (eu >= min * .85 ? 'sim' : 'nao') : '';
  const l = [['Placa de vídeo', 'gpu', D.pc.gpu], ['Processador', 'cpu', D.pc.cpu], ['Memória', 'ram', D.pc.ram ? D.pc.ram + ' GB' : '']];
  return `<section class="card a"><h2>${seuPc(D).titulo || 'Requisitos e o seu PC'}</h2>${e && e.nivel >= 0 ? `<div class="niveis">${N.map((n, i) => `<span class="${i <= e.nivel ? 'on' : ''}">${n}</span>`).join('')}</div><span class="ap">Estimativa em 1080p.${e.gargalo ? ' O que mais limita é ' + (e.gargalo === 'processador' ? 'o ' : 'a ') + e.gargalo + '.' : ''}</span>` : ''}
    <div class="tabela" data-dado><span></span><b>Mínimo</b><b>Recomendado</b><b>Seu PC</b>${l.map(([n, k, eu]) => `<b>${n}</b><span>${esc(e.partes.min[k] || '')}</span><span>${esc(e.partes.rec[k] || '')}</span><span class="${c(e[k].eu, e[k].min)}">${esc(eu || '')}</span>`).join('')}</div></section>
    <section class="card a"><h2>Lista completa</h2><div class="duas-iguais prosa" data-dado><div>${limpar(F.min)}</div><div>${limpar(F.rec)}</div></div></section>`;
}
const seuPc = (D) => { const F = D && D.ficha; if (!F || !(F.min || F.rec)) return {}; const e = REQ.estimar(F.min, F.rec, D.pc); return !e ? {} : e.roda === false ? { titulo: 'Seu PC está abaixo do mínimo', curto: 'Abaixo do mínimo' } : e.nivel >= 0 ? { titulo: 'Deve rodar no ' + REQ.NIVEIS[e.nivel], curto: 'Roda no ' + REQ.NIVEIS[e.nivel] } : {}; };
const semBb = (t) => esc(t).replace(/\[\/?[a-z0-9*]+(=[^\]]*)?\]/gi, '').replace(/\n{3,}/g, '\n\n');
function abaAnalises(app, D) {
  const A = Fi.analises[app + Fi.idioma], idiomas = `<span class="segs">${[['br', 'Em português'], ['todas', 'Todos os idiomas']].map(([k, n]) => `<button class="${Fi.idioma === k ? 'ativa' : ''}" aria-pressed="${Fi.idioma === k}" data-idioma="${k}">${n}</button>`).join('')}</span>`, g = A && A.geral && A.geral.total ? A.geral : null, p = g ? Math.round(g.boas / g.total * 100) : D.nota, n = g ? g.total : D.votos;
  return `<section class="card a"><div class="lin" style="justify-content:space-between"><span class="lin g16"><span class="num">${p}%</span><span class="col"><b>${esc(g && g.rotulo ? g.rotulo : 'Gostaram')}</b><span class="ap">${n.toLocaleString('pt-BR')} análises na Steam</span></span></span>${idiomas}</div><span class="barra g"><i style="width:${p}%"></i></span></section>
    ${!A ? '<span class="ap espera">Buscando as análises…</span>' : A.falhou && !A.lista ? '<div class="vazio" style="padding-top:40px"><h2>Sem internet agora</h2><button class="bt" data-acao="de-novo-analises" style="margin-top:8px">Tentar de novo</button></div>' : !A.lista.length ? '<div class="vazio" style="padding-top:40px"><h2>Nenhuma análise neste idioma</h2></div>' : A.lista.map((x) => { const longa = x.texto.length > 420, ab = Fi.lidas.has(x.id); return `<section class="card a analise" data-k="${esc(x.id)}"><div class="lin"><b class="${x.sim ? 'sim' : 'nao'}">${x.sim ? 'Recomenda' : 'Não recomenda'}</b><span class="ap">${[x.horas ? x.horas.toLocaleString('pt-BR') + ' h jogadas' : '', dia(x.quando).toLowerCase(), x.cedo ? 'em acesso antecipado' : '', x.gratis ? 'ganhou o jogo' : '', x.uteis > 1 ? x.uteis.toLocaleString('pt-BR') + ' acharam útil' : ''].filter(Boolean).join(', ')}</span></div><p class="${longa && !ab ? 'seis' : ''}" data-dado>${semBb(x.texto)}</p>${longa ? `<div><button class="bt mini" data-ler="${esc(x.id)}">${ab ? 'Mostrar menos' : 'Ler tudo'}</button></div>` : ''}</section>`; }).join('') + (A.cursor ? `<div class="lin" style="justify-content:center"><button class="bt" data-acao="mais-analises" ${A.pedindo ? 'disabled' : ''}>${A.pedindo ? 'Buscando…' : 'Mostrar mais'}</button></div>` : '')}`;
}
function abaConquistas(D) {
  const C = D.conquistas;
  return `<section class="card a"><span class="lin g16"><span class="num">${C.feitas}</span><span class="col"><b>de ${C.total} conquistas</b><span class="ap">Até a última vez que a Steam abriu este jogo</span></span></span><span class="barra g"><i style="width:${C.feitas / C.total * 100}%"></i></span></section>
    ${C.lista.length ? `<div class="conquistas">${C.lista.map((x) => `<div class="li ${x.feita ? '' : 'falta'}" data-k="${esc(x.id)}">${img(x.foto, true) || `<span class="vaga">${ic('star', 18)}</span>`}<span class="cresce"><b data-dado>${esc(x.nome)}</b><span class="ap" style="display:block" data-dado>${esc(x.texto)}</span></span><span class="ap" style="flex:none">${x.feita ? dia(x.quando) : x.raro ? x.raro.toLocaleString('pt-BR') + '% têm' : ''}</span></div>`).join('')}</div>` : ''}`;
}
function abrirAba(k) {
  const a = appDaTela(); Fi.aba[a] = k; pararVideo();
  if (k === 'dlcs' && !Fi.dlcs[a]) mandar('jogo', { acao: 'dlcs', id: String(a) }); if (k === 'analises') pedirAnalises(a); if (k === 'novidades') pedirNovidades(a);
  const r = $('.rola'), b = $('.abinhas'); desenhar(); if (r && b && b.offsetTop < r.scrollTop) r.scrollTop = b.offsetTop - 8;
}
function pedirAnalises(a, mais) { const A = Fi.analises[a + Fi.idioma]; if (A && !mais && !A.falhou) return; if (mais) A.pedindo = true; else delete Fi.analises[a + Fi.idioma]; mandar('jogo', { acao: 'analises', id: String(a), todas: Fi.idioma === 'todas', cursor: mais ? A.cursor : '' }); }

// ---------- detalhes ao lado ----------
const RECURSOS = [[2, 'Um jogador'], [1, 'Multijogador'], [36, 'Contra outros, on-line'], [38, 'Cooperativo on-line'], [39, 'Cooperativo na mesma tela'], [37, 'Contra outros, na mesma tela'], [22, 'Conquistas'], [23, 'Save na nuvem da Steam'], [44, 'Remote Play Together']];
function detalhes(app, D, o = {}) {
  const F = D && D.ficha; if (!F) return ''; const pc = seuPc(D), l = [['Lançamento', F.lanc.replace(/\./g, '')], ['Português', { audio: 'Com dublagem', texto: 'Menus e legendas' }[F.portugues] || 'Não tem'], ['Controle', { full: 'Funciona bem', partial: 'Funciona em parte' }[F.controle]], F.metacritic && ['Metacritic', F.metacritic]].filter((x) => x && x[1]), casas = [['Desenvolvedor', F.devs], F.pubs.join() !== F.devs.join() && ['Distribuidora', F.pubs]].filter((x) => x && x[1].length), rec = RECURSOS.filter(([i]) => F.recursos.includes(i)).map((x) => x[1]);
  return `<section class="card a"><h2>Detalhes</h2><dl class="fatos">${D.votos >= 10 ? `<dt>Análises</dt><dd><button data-ficha="analises">${D.nota}% gostaram</button></dd>` : ''}${pc.curto ? `<dt>Seu PC</dt><dd><button data-ficha="requisitos">${pc.curto}</button></dd>` : ''}${casas.map(([a, b]) => `<dt>${a}</dt><dd data-dado>${b.map((n) => Bib.loja.estudios ? `<button data-estudio="${esc(n)}">${esc(n)}</button>` : esc(n)).join(', ')}</dd>`).join('')}${l.map(([a, b]) => `<dt>${a}</dt><dd data-dado>${esc(b)}</dd>`).join('')}</dl>${o.estilos && o.estilos.length ? `<div class="etiquetas" data-dado>${o.estilos.map((x) => `<span>${esc(x)}</span>`).join('')}</div>` : ''}${rec.length ? `<div class="etiquetas" data-dado>${rec.map((x) => `<span>${x}</span>`).join('')}</div>` : ''}${F.base ? `<div><button class="bt" data-produto="app:${F.base}">Ver o jogo base</button></div>` : ''}${o.produto ? `<div><button class="bt" data-produto="${esc(o.produto)}">${ic('storefront', 16)}Ver na Loja</button></div>` : ''}</section>`;
}
const RECEBE_FICHA = {
  ficha: (m) => { Fi.fichas[m.app] = m; delete Fi.limpo[m.app]; if (appDaTela() === m.app) desenhar(); },
  dlcs: (m) => { Fi.dlcs[m.app] = m.itens; if (appDaTela() === m.app) desenhar(); },
  analises: (m) => { const k = m.app + m.idioma, A = Fi.analises[k]; if (m.falhou && !m.primeira) { if (A) A.pedindo = false; aviso('Sem internet agora'); } else if (m.primeira) Fi.analises[k] = m; else if (A) { const ja = new Set(A.lista.map((x) => x.id)); A.lista.push(...m.lista.filter((x) => !ja.has(x.id))); A.cursor = m.cursor; A.pedindo = false; } if (appDaTela() === m.app) desenhar(); },
  atualizando: (m) => { Bib.atualizando = m.sim; if (E.tela === 'biblioteca') desenhar(); }
};
