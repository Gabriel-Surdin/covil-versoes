// Controle e setas em qualquer tela, e o Modo TV: tela cheia, letras grandes, tudo pelo controle.
// A escolhe, B volta, X abre as opções do jogo, LB e RB trocam de seção, Start e Home abrem o menu do Covil.
'use strict';
const Tv = { ligado: false, direcao: '', repete: 0, antes: [], laco: 0 };
const SECOES = [['inicio', 'Início'], ['biblioteca', 'Biblioteca'], ['loja', 'Loja'], ['gratis', 'Grátis'], ['downloads', 'Downloads']];
const secoes = () => SECOES.filter(([k]) => k !== 'loja' || Bib.loja.tem);

// ---------- ir de botão em botão ----------
const raizDoFoco = () => $('#cima').firstChild ? $('#cima') : $('#app');
function alcancaveis() {
  return [...raizDoFoco().querySelectorAll('button:not(:disabled):not(.fecha),input:not(:disabled)')].map((e) => ({ e, r: e.getBoundingClientRect() })).filter(({ e, r }) => {
    if (r.width < 4 || r.height < 4 || (Tv.ligado && e.closest('#abas,#jan,#tvdicas')) || e.closest('#jan')) return false;
    const l = e.closest('.rola'); if (!l) return true; const c = l.getBoundingClientRect(); return r.right > c.left - 4 && r.left < c.right + innerWidth * 2; // fora da vista na lista também vale: ela rola até lá
  });
}
const usarControle = () => { $('#app').classList.add('controle'); };
function focarEm(e, suave = true) {
  usarControle(); e.focus({ preventScroll: true, focusVisible: true }); const l = e.closest('.rola'), t = e.closest('.trilho,.fileira');
  if (t) t.scrollTo({ left: t.scrollLeft + (e.getBoundingClientRect().left + e.offsetWidth / 2 - t.getBoundingClientRect().left - t.clientWidth / 2), behavior: suave ? 'smooth' : 'auto' });
  if (l) { const a = e.getBoundingClientRect(), b = l.getBoundingClientRect(), z = a.height / (e.offsetHeight || 1), folga = Math.min(120, b.height / 5); let y = 0; if (a.top < b.top + folga) y = a.top - b.top - folga; else if (a.bottom > b.bottom - folga) y = a.bottom - b.bottom + folga; if (y) l.scrollBy({ top: y / z, behavior: suave ? 'smooth' : 'auto' }); }
}
function focarPrimeiro() {
  const c = ($('#cima').firstChild ? ['#cima .mi', '#cima .caixa .bt.p', '#cima .caixa .bt'] : ['#pag .fileira .on', '#pag .jogar:not(:disabled)', '#pag .rola button:not(:disabled)', '#pag button:not(:disabled):not(.solto)']).reduce((a, s) => a || $(s), null); if (c) focarEm(c, false); }
function mover(dir) {
  const eu = document.activeElement, raiz = raizDoFoco(); if (!eu || eu === document.body || !raiz.contains(eu) || eu === $('#app') || eu.classList.contains('caixa')) return focarPrimeiro();
  const a = eu.getBoundingClientRect(), deitado = dir === 'esquerda' || dir === 'direita', frente = dir === 'direita' || dir === 'baixo' ? 1 : -1; let melhor = null, nota = Infinity;
  for (const { e, r } of alcancaveis()) {
    if (e === eu || eu.contains(e)) continue;
    const anda = deitado ? (frente > 0 ? r.left - a.right : a.left - r.right) : (frente > 0 ? r.top - a.bottom : a.top - r.bottom); if (anda < -6) continue;
    const lado = deitado ? Math.max(0, r.top - a.bottom, a.top - r.bottom) : Math.max(0, r.left - a.right, a.left - r.right), centro = deitado ? Math.abs(r.top + r.bottom - a.top - a.bottom) / 2 : Math.abs(r.left + r.right - a.left - a.right) / 2;
    if (deitado && lado > 0) continue; // para os lados, só quem está na mesma linha
    const n = Math.max(0, anda) + lado * 2.5 + centro * .35; if (n < nota) { nota = n; melhor = e; }
  }
  if (melhor) return focarEm(melhor);
  const l = eu.closest('.rola') || $('.rola'); if (l && !deitado) l.scrollBy({ top: frente * 260, behavior: 'smooth' }); // texto comprido: rola
}

// ---------- o que cada botão faz ----------
function secao(passo) { if (!Tv.ligado || $('#cima').firstChild) return; const l = secoes().map(([k]) => k), i = Math.max(0, l.indexOf({ jogo: 'biblioteca', produto: 'loja' }[E.tela] || E.tela)); ir(l[(i + passo + l.length) % l.length]); }
function opcoes() { const e = document.activeElement, b = e && e.closest('[data-ctx],[data-abre],[data-tvjoga],[data-produto]'); if ($('#cima').firstChild) return; const id = b ? b.dataset.ctx || b.dataset.abre || b.dataset.tvjoga : E.tela === 'jogo' ? Bib.jogo : ''; const r = b ? b.getBoundingClientRect() : { left: innerWidth / 3, top: innerHeight / 3, width: 0 }; if (b && b.dataset.produto) MENUS.produto(r.left + r.width / 2, r.top + 40, b.dataset.produto); else if (id) MENUS.jogo(r.left + r.width / 2, r.top + 40, id); }
// O painel do botão Home: o jogo da vez, o que está baixando e o que não tem lugar no topo
const noLado = () => $('.lado');
function pintarLado() {
  const c = noLado(); if (!c) return; const r = Bib.por[Bib.rodando], j = r || recentes().find((x) => x.instalado), d = Bib.downloads.find((x) => x.ativo), abre = j && (Cl.preparo[j.id] || Bib.abrindo === j.id);
  const op = (k, i, t, cls = '', off = '') => `<button class="op ${cls}" data-k="${k}" data-lado="${k}" ${off}>${ic(i, 20)}<span class="corta">${t}</span></button>`;
  trocar(c, `${j ? `<div class="lin" style="gap:18px;flex-wrap:nowrap;align-items:flex-end">${img(j.capa) ? `<span class="capa">${img(j.capa)}</span>` : ''}<div class="col" style="gap:8px;min-width:0"><h2 class="linhas3">${esc(j.nome)}</h2><span class="fr">${esc(r ? 'Jogando agora' : [tempo(j), dia(j.ultima)].filter(Boolean).join(', '))}</span></div></div>` : '<h2>Covil</h2>'}
    <div class="col ops">${r ? op('voltar', 'play!', 'Voltar ao jogo', 'p') + op('parar', 'stop!', Bib.ocupado['parar' + r.id] ? 'Fechando…' : Tv.certeza ? 'Fechar mesmo?' : 'Fechar o jogo', Tv.certeza ? 'certeza' : '', Bib.ocupado['parar' + r.id] ? 'disabled' : '') : j ? op('jogar', 'play!', abre ? 'Abrindo…' : 'Continuar jogando', 'p', abre ? 'disabled' : '') : ''}
    ${d ? `<button class="op" data-k="baixa" data-lado="baixa">${ic('download-simple', 20)}<span class="col cresce" style="gap:7px;min-width:0"><span class="corta">${esc((Bib.por[d.id] || {}).nome || 'Download')}</span><span class="trilha"><i style="width:${pct(d)}%"></i></span></span><span class="fr">${Math.floor(pct(d))}%</span></button>` : ''}
    ${op('ajustes', 'gear-six', 'Ajustes')}${op('tv', 'television-simple', Tv.ligado ? 'Sair do Modo TV' : 'Modo TV')}${Tv.ligado ? op('minimiza', 'minus', 'Minimizar o Covil') : ''}</div><div class="lin" style="gap:20px;font-size:14px;font-weight:600"><span class="lin g8"><i class="tec">A</i>Escolher</span><span class="lin g8"><i class="tec">B</i>Voltar</span></div>`);
}
const LADO = {
  voltar: () => { fecharCima(); mandar('voltar-jogo'); }, jogar: () => { const j = recentes().find((x) => x.instalado); fecharCima(); if (j) pedir('jogar', j.id); },
  parar: () => { if (!Tv.certeza) { Tv.certeza = true; return pintarLado(); } Tv.certeza = false; pedir('parar', Bib.rodando); pintarLado(); },
  baixa: () => { fecharCima(); ir('downloads'); }, ajustes: () => { fecharCima(); ir('ajustes'); }, tv: () => { fecharCima(); modoTv(!Tv.ligado); }, minimiza: () => { fecharCima(); mandar('janela-minimizar'); }
};
function menuDoCovil() {
  if (noLado()) return fecharCima(); fecharCima(); usarControle(); Tv.certeza = false; deOnde = document.activeElement;
  $('#cima').innerHTML = '<div class="veu claro"><button class="fecha" tabindex="-1" aria-label="Fechar" data-acao="fechar-cima"></button><div class="lado" role="dialog" aria-label="Menu do Covil"></div></div>'; pintarLado(); $('.lado .op:not(:disabled)').focus({ focusVisible: true });
}
document.addEventListener('focusin', (e) => { if (Tv.certeza && !(e.target.dataset || {}).lado?.startsWith('parar')) { Tv.certeza = false; pintarLado(); } });
const ACAO = {
  ok: () => { const e = document.activeElement; if (!e || e === document.body || e === $('#app')) return focarPrimeiro(); if (e.tagName === 'INPUT') return mover('baixo'); usarControle(); e.click(); },
  volta: () => { if ($('#cima').firstChild) return fecharCima(); if (['jogo', 'produto'].includes(E.tela) || E.tela === 'loja' && Bib.vista.startsWith('estudio:')) return voltar(); if (Tv.ligado) return E.tela === 'inicio' ? menuDoCovil() : ir('inicio'); if (E.volta.length) voltar(); },
  opcoes, menu: menuDoCovil, anterior: () => secao(-1), proxima: () => secao(1)
};
const BOTOES = { 0: 'ok', 1: 'volta', 2: 'opcoes', 4: 'anterior', 5: 'proxima', 9: 'menu' };
function lerControles(t) {
  Tv.laco = 0; const l = [...navigator.getGamepads()].filter((g) => g && g.connected); if (!l.length || !document.hasFocus()) { Tv.antes = []; return; } // sem controle ou sem estar na frente, nada roda
  let d = '';
  for (const g of l) {
    const ant = Tv.antes[g.index]; const ag = g.buttons.map((b) => b.pressed); if (ant) for (const i in BOTOES) if (ag[i] && !ant[i]) ACAO[BOTOES[i]](); Tv.antes[g.index] = ag;
    const [x = 0, y = 0] = g.axes; if (ag[12] || y < -.55) d = 'cima'; else if (ag[13] || y > .55) d = 'baixo'; else if (ag[14] || x < -.55) d = 'esquerda'; else if (ag[15] || x > .55) d = 'direita';
  }
  if (d !== Tv.direcao) { Tv.direcao = d; Tv.repete = t + 420; if (d) mover(d); } else if (d && t > Tv.repete) { Tv.repete = t + 115; mover(d); }
  ouvirControles();
}
const ouvirControles = () => { if (!Tv.laco) Tv.laco = requestAnimationFrame(lerControles); };
addEventListener('gamepadconnected', ouvirControles); addEventListener('focus', ouvirControles);
document.addEventListener('mousemove', (e) => { if (Date.now() - (Tv.desde || 0) > 1500 && Math.abs(e.movementX) + Math.abs(e.movementY) > 2) $('#app').classList.remove('controle'); });
document.addEventListener('mousedown', (e) => { if (e.target.closest('#tvdicas')) e.preventDefault(); }); // clicar na dica não tira o jogo escolhido
const SETAS = { ArrowUp: 'cima', ArrowDown: 'baixo', ArrowLeft: 'esquerda', ArrowRight: 'direita' };
document.addEventListener('keydown', (e) => {
  if (!Tv.ligado && !noLado() || E.busca !== null) return; const m = $('#cima .menu');
  if (SETAS[e.key] && !(m && ['ArrowUp', 'ArrowDown'].includes(e.key)) && !$('.visor')) { e.preventDefault(); e.stopImmediatePropagation(); mover(SETAS[e.key]); }
  else if (e.key === 'PageDown' || e.key === 'PageUp') { e.preventDefault(); e.stopImmediatePropagation(); secao(e.key === 'PageDown' ? 1 : -1); }
  else if (e.key === 'Escape') { e.preventDefault(); e.stopImmediatePropagation(); ACAO.volta(); }
}, true);

// ---------- Modo TV ----------
function modoTv(liga) {
  if (Tv.ligado === liga) return; guardarLugar(); Tv.ligado = liga; E.volta = []; clearInterval(Tv.relogio); fecharCima();
  if (liga) { Tv.desde = Date.now(); if (Bib.f.texto || Bib.f.colecao || Bib.f.loja) Object.assign(Bib.f, { texto: '', colecao: '', loja: '' }); /* lá não aparece o que estava buscando */ E.tela = 'inicio'; Tv.relogio = setInterval(topoTv, 15000); usarControle(); } else $('#app').classList.remove('controle');
  mandar('tv', { ativo: liga }); ultima = ''; tamanhoTv(); desenhar(); if (liga) focarPrimeiro();
}
const tamanhoTv = () => $('#app').style.setProperty('--tv', Tv.ligado ? Math.max(1, Math.min(innerHeight / 800, innerWidth / 1300)).toFixed(3) : 1);
addEventListener('resize', tamanhoTv);
function topoTv() {
  pintarLado();
  const c = $('#tvtopo'), d = $('#tvdicas'); if (!Tv.ligado) { if (c.firstChild) { c.innerHTML = ''; d.innerHTML = ''; } return; }
  const n = ({ jogo: 'biblioteca', produto: 'loja' }[E.tela] || E.tela), dica = (b, t, a) => `<button data-tvbotao="${a}"><i class="tec">${b}</i>${t}</button>`;
  trocar(c, `<span class="tec">LB</span>${secoes().map(([k, t]) => `<button class="${n === k ? 'ativa' : ''}" data-k="tv${k}" data-ir="${k}" ${n === k ? 'aria-current="page"' : ''}>${t}</button>`).join('')}<span class="tec">RB</span><span class="cresce"></span><b class="sg" data-dado>${new Date().toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })}</b>`);
  trocar(d, dica('A', E.tela === 'inicio' ? 'Jogar' : 'Escolher', 'ok') + dica('B', E.tela === 'inicio' ? 'Menu' : 'Voltar', 'volta') + (['inicio', 'biblioteca', 'jogo'].includes(E.tela) ? dica('X', 'Opções', 'opcoes') : ''));
}
function inicioTv() {
  const l = recentes(), j = Bib.por[Bib.foco] || l[0]; if (!j) return telaInicio();
  const s = Cl.preparo[j.id] || (Bib.abrindo === j.id ? 'Abrindo…' : Bib.rodando === j.id ? 'Jogando agora' : baixandoDe(j.id) ? situacao(j) : '');
  return `<div class="pag passa tv-inicio"><div class="col" style="gap:14px"><h1 style="font-size:${j.nome.length > 26 ? 50 : 72}px">${esc(j.nome)}</h1><div class="meta" style="font-size:18px">${[s, tempo(j), dia(j.ultima), lojasDe(j)].filter(Boolean).map((x) => `<span>${esc(x)}</span>`).join('')}</div></div>
    <div class="fileira">${l.map((x) => `<button class="capa ${x.id === j.id ? 'on' : ''}" data-k="${esc(x.id)}" data-tvjoga="${esc(x.id)}" data-foco="${esc(x.id)}" aria-label="${esc(x.nome)}"><span class="semcapa">${img(x.capa) ? '' : esc(x.nome)}</span>${img(x.capa)}${lojinhas(x)}</button>`).join('')}</div></div>`;
}
function bibliotecaTv() {
  const f = Bib.f, fs = [['todos', 'Todos'], ['instalados', 'Instalados'], ['favoritos', 'Favoritos'], ...(Bib.jogos.some((j) => j.console) ? [['classicos', 'Clássicos']] : [])];
  return `<div class="pag"><div class="fontes">${fs.map(([k, n]) => `<button class="fonte ${f.filtro === k && !f.colecao ? 'ativa' : ''}" data-k="f${k}" data-filtro="${k}">${n}</button>`).join('')}</div>${chipsConsoles()}<div class="rola" id="grade">${grade()}</div></div>`;
}
// Na fileira do Início, A já abre o jogo; o que não está instalado leva à página dele
function jogarTv(id) { const j = Bib.por[id]; if (!j) return; if (Bib.foco !== id) focar(id); if (j.instalado && Bib.rodando !== id && !Cl.preparo[id]) pedir('jogar', id); else abrirJogo(id); }

const ajusteTv = () => `<div class="card">${chave('home', 'Botão Home abre o painel por cima do jogo', 'Sem esse botão no controle, segure Select e Start')}
  ${E.aj.home && E.aj.barraDeJogos ? linha('A Barra de Jogos do Windows usa o mesmo botão', 'Desligue por lá para não abrirem as duas', '<button class="bt" data-acao="barra-de-jogos">Abrir no Windows</button>') : ''}</div>`;
const RECEBE_TV = { tv: (m) => modoTv(!!m.ativo), home: () => menuDoCovil() };
