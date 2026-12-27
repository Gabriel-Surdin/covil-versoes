// A página do Covil. Cada tela é uma função que devolve HTML; desenhar() troca o miolo.
// Conversa com o app (Covil.exe): manda {tipo:...} e recebe {tipo:...}. Lista das mensagens em docs/NOTAS-TECNICAS.md.
'use strict';

const app = window.chrome && window.chrome.webview;
const mandar = (tipo, extra) => { if (app) app.postMessage(Object.assign({ tipo }, extra)); };
const $ = (s) => document.querySelector(s);
const ic = (nome, t = 18) => `<svg width="${t}" height="${t}" viewBox="0 0 256 256" fill="currentColor" aria-hidden="true"><path d="${ICONES[nome]}"/></svg>`;

const E = {
  tela: 'inicio', volta: [], parte: 'Aparência', busca: null, sel: 0, max: true,
  versao: '', atu: { estado: 'nunca' },
  aj: { visual: 'jogo', cor: '#FFFFFF', fechar: 'guardar', atualizar: true, iniciar: false, jogos: true, gratis: true, resgatar: 'perguntar', precos: true, saves: true, home: true, barraDeJogos: false, ordem: 'recentes' }
};

const TODOS_MENUS = [['inicio', 'Início', 'house'], ['busca', 'Busca', 'magnifying-glass'], ['biblioteca', 'Biblioteca', 'squares-four'], ['loja', 'Loja', 'storefront'], ['gratis', 'Grátis', 'gift'], ['downloads', 'Downloads', 'download-simple'], null, ['tv', 'Modo TV', 'television-simple'], ['ajustes', 'Ajustes', 'gear-six']];
const menus = () => TODOS_MENUS.filter((m) => !m || m[0] !== 'loja' || Bib.loja.tem); // sem preços ainda, a Loja não aparece
const VISUAIS = [['jogo', 'Cor do jogo'], ['vidro', 'Vidro'], ['clara', 'Clara'], ['preta', 'Preta']];
const CORES = [['#FFFFFF', 'Branco'], ['#FFE3AE', 'Areia'], ['#8FD3FF', 'Azul'], ['#A9F0C2', 'Verde'], ['#FFB3C7', 'Rosa'], ['#D9C2FF', 'Lilás']];
const FECHAR = [['guardar', 'Guardar perto do relógio'], ['sair', 'Fechar de vez']];
const PARTES = [['Aparência', 'palette'], ['Lojas', 'storefront'], ['Saves', 'cloud'], ['Outros jogos', 'folder'], ['Clássicos', 'game-controller'], ['Controle', 'television-simple'], ['Sistema', 'gear-six']];

// ---------- pedaços ----------
const segs = (chave, ops) => `<span class="segs">${ops.map(([v, n]) => `<button class="${E.aj[chave] === v ? 'ativa' : ''}" aria-pressed="${E.aj[chave] === v}" data-aj="${chave}" data-v="${v}">${n}</button>`).join('')}</span>`;
const linha = (nome, sub, direita) => `<div class="linha"><span><b>${nome}</b>${sub ? `<small>${sub}</small>` : ''}</span>${direita}</div>`;
const chave = (k, nome, sub) => `<button class="linha" role="switch" aria-checked="${E.aj[k]}" data-aj="${k}" data-v="${!E.aj[k]}"><span><b>${nome}</b>${sub ? `<small>${sub}</small>` : ''}</span><span class="chave ${E.aj[k] ? 'on' : ''}"></span></button>`;

// ---------- telas ----------
const TELAS = {
  inicio: () => Tv.ligado ? inicioTv() : telaInicio(),
  biblioteca: () => Tv.ligado && Bib.jogos.length ? bibliotecaTv() : telaBiblioteca(),
  jogo: () => telaJogo(),
  loja: () => telaLoja(),
  produto: () => telaProduto(),
  gratis: () => telaGratis(),
  downloads: () => telaDownloads(),
  ajustes: () => `<div class="pag" style="flex-direction:row;gap:22px"><div class="col g8" style="width:214px;flex:none"><h1 class="t" style="padding:0 14px">Ajustes</h1><div class="col" style="gap:2px">${PARTES.map(([n, i]) => `<button class="sec ${E.parte === n ? 'ativa' : ''}" data-parte="${n}">${ic(i, 17)}${n}</button>`).join('')}</div></div>
    <div class="col cresce g16"><div class="topo"><h2 style="font-size:18px">${E.parte}</h2></div><div class="rola"><div class="col g12" style="max-width:860px">${AJUSTES[E.parte]()}</div></div></div></div>`
};

const AJUSTES = {
  'Lojas': () => ajusteLojas(),
  'Saves': () => ajusteSaves(),
  'Outros jogos': () => ajusteAvulsos(),
  'Clássicos': () => ajusteClassicos(),
  'Controle': () => ajusteTv(),
  'Aparência': () => `<div class="card">${linha('Visual', '', segs('visual', VISUAIS))}
    ${linha('Cor de destaque', '', `<span class="lin g12">${CORES.map(([c, n]) => `<button class="bola ${E.aj.cor.toUpperCase() === c ? 'on' : ''}" aria-label="${n}" aria-pressed="${E.aj.cor.toUpperCase() === c}" style="background:${c}" data-aj="cor" data-v="${c}"></button>`).join('')}</span>`)}</div>`,
  'Sistema': () => { const ocupado = ['conferindo', 'baixando'].includes(E.atu.estado), pronta = E.atu.estado === 'pronta'; return `<div class="card">${chave('iniciar', 'Abrir com o Windows', '')}
    ${linha('Ao fechar a janela', '', segs('fechar', FECHAR))}</div>
    <div class="card">${chave('atualizar', 'Atualizar sozinho', '')}
    ${linha('Covil ' + esc(E.versao), esc(textoAtualizacao(E.atu)), pronta ? `<button class="bt p" data-acao="instalar">Instalar agora</button>` : `<button class="bt" data-acao="procurar" ${ocupado ? 'disabled' : ''}>Procurar atualização</button>`)}</div>
    <div class="card">${linha('Seus dados', '', `<button class="bt" data-acao="pasta">${ic('folder', 16)}Abrir pasta</button>`)}</div>`; }
};

// ---------- desenho ----------
const aqui = (id) => E.tela === id || (id === 'biblioteca' && E.tela === 'jogo') || (id === 'loja' && E.tela === 'produto');
const PADRAO = ['rgb(23,100,105)', 'rgb(13,58,61)', 'rgb(5,24,26)']; // da arte de abertura
let corDe = '';
function pintarFundo() {
  if (E.tela === 'produto' && !Bib.produto.ofertas) return; // espera a arte chegar, sem piscar outra
  const r = $('#app'), j = arteDaVez(), cor = (c) => c.forEach((x, i) => r.style.setProperty('--mc' + (i + 1), x));
  corDe = j ? j.id : ''; if (!j) cor(PADRAO); else corDaArte(j, (c) => { if (corDe === j.id) cor(c); });
  const comArte = ['inicio', 'jogo', 'produto'].includes(E.tela), src = !comArte ? '' : j ? j.larga : 'abertura.jpg', f = $('#fundo');
  if (f.dataset.src === src && f.dataset.tela === E.tela) return;
  f.dataset.tela = E.tela;
  if (!src) { f.dataset.src = ''; f.innerHTML = ''; return; }
  if (!f.firstChild) f.innerHTML = '<div class="artes"></div><div class="lava"></div>';
  f.lastChild.className = E.tela === 'produto' ? 'lava total' : 'lava';
  if (f.dataset.src === src) return;
  f.dataset.src = src;
  const i = new Image(); i.alt = ''; i.onload = () => { if (f.dataset.src !== src || !f.firstChild) return; f.firstChild.append(i); requestAnimationFrame(() => i.classList.add('on')); [...f.firstChild.children].slice(0, -1).forEach((v) => setTimeout(() => v.remove(), 700)); };
  i.src = src;
}
// Cada tela lembra onde a pessoa parou; "onde" é o nome da tela aberta
const lugar = {}, onde = () => E.tela + (E.tela === 'ajustes' ? E.parte : E.tela === 'jogo' ? Bib.jogo  : E.tela === 'produto' ? Bib.produto.id : E.tela === 'loja' && !Bib.busca.q ? Bib.vista : '');
let ultima = '', ultimoHtml = '';
function desenhar() {
  const [cor, txt] = destaque(E.aj.cor, E.aj.visual), r = $('#app'), aqui2 = onde(), pag = $('#pag');
  r.className = 'cv app ' + E.aj.visual + (E.max ? ' max' : '') + (Tv.ligado ? ' tv' : '') + (r.classList.contains('controle') ? ' controle' : '');
  r.style.setProperty('--cor', cor); r.style.setProperty('--cor-txt', txt);
  pintarFundo();
  trocar($('#abas'), menus().map((m) => !m ? '<span class="vao"></span>' : `<button class="aba ${aqui(m[0]) ? 'ativa' : ''}" data-ir="${m[0]}" data-dica="${m[1]}${m[0] === 'busca' ? ', Ctrl K' : ''}" aria-label="${m[1]}" ${aqui(m[0]) ? 'aria-current="page"' : ''}>${ic(m[2] + (aqui(m[0]) ? '!' : ''))}${(m[0] === 'downloads' && descendo().length) || (m[0] === 'ajustes' && E.atu.estado === 'pronta') ? '<span class="pt"></span>' : ''}</button>`).join(''));
  const html = TELAS[E.tela]();
  if (ultima === aqui2) { if (html !== ultimoHtml) trocar(pag, html); } // nada mudou nesta tela: não mexe
  else {
    const mesma = ultima.startsWith('loja') && aqui2.startsWith('loja'); if (mesma) trocar(pag, html); else pag.innerHTML = vivo(html); ultima = aqui2; // trocar de aba na Loja não refaz o topo
    if ($('.rola')) $('.rola').scrollTop = lugar[aqui2] || 0;
    for (const t of document.querySelectorAll('#pag .trilho')) t.scrollLeft = lugar['>' + t.dataset.fila] || 0;
    if (!mesma && !$('#cima').firstChild) r.focus({ preventScroll: true });
  }
  topoTv(); if (r.classList.contains('controle') && [r, document.body].includes(document.activeElement) && !$('#cima').firstChild) focarPrimeiro();
  ultimoHtml = html; if (E.tela === 'loja') setasDosTrilhos(); ligarVideo();
  if (E.busca !== null) listar();
  trocar($('#jan'), `<button aria-label="Minimizar" data-jan="minimizar">${ic('minus', 14)}</button><button aria-label="${E.max ? 'Restaurar tamanho' : 'Maximizar'}" data-jan="tamanho">${ic(E.max ? 'cards' : 'square', 13)}</button><button aria-label="Fechar" data-jan="fechar">${ic('x', 14)}</button>`);
}
const guardarLugar = () => { const l = $('.rola'); if (l) lugar[ultima] = l.scrollTop; for (const t of document.querySelectorAll('#pag .trilho')) lugar['>' + t.dataset.fila] = t.scrollLeft; };

function ir(tela, parte, jogo) {
  if (tela === 'busca') return abrirBusca(); if (tela === 'tv') return modoTv(true);
  if (!TELAS[tela]) return;
  if (Bib.lojaNova && !['loja', 'produto'].includes(E.tela)) { Bib.loja = Bib.lojaNova; Bib.lojaNova = null; }
  guardarLugar(); pararVideo(); const novo = tela !== E.tela || (jogo && jogo !== (tela === 'produto' ? Bib.produto.id : Bib.jogo));
  if (novo) { const f = document.activeElement; E.volta.push({ tela: E.tela, vista: Bib.vista, lista: Bib.lista, jogo: Bib.jogo, produto: Bib.produto, f: Bib.f, rola: lugar[ultima] || 0, foco: f && f.dataset ? f.dataset.k : '' }); if (E.volta.length > 30) E.volta.shift(); }
  if (avisoDe === tela) { $('#aviso').innerHTML = ''; avisoDe = ''; } // já chegou aonde o aviso levava
  E.tela = tela; if (jogo) { if (tela === 'produto') Bib.produto = jogo === (Bib.proximo || {}).id ? Bib.proximo : { id: jogo, nome: '' }; else Bib.jogo = jogo; } if (parte && AJUSTES[parte]) E.parte = parte;
  fecharBusca(); desenhar();
}
// Volta para a tela de antes do jeito que ela estava: mesmo filtro, mesmo ponto, mesmo item
function voltar() {
  const v = E.volta.pop(); if (!v) { if (['jogo', 'produto'].includes(E.tela)) { E.tela = E.tela === 'jogo' ? 'biblioteca' : 'loja'; desenhar(); } return; }
  guardarLugar(); pararVideo(); E.tela = v.tela; Bib.jogo = v.jogo; Bib.produto = v.produto; Bib.f = v.f; if (v.vista) { Bib.vista = v.vista; Bib.lista = v.lista; } lugar[onde()] = v.rola; desenhar();
  const e = v.foco && document.querySelector(`#pag [data-k="${CSS.escape(v.foco)}"]`); if (e) e.focus({ preventScroll: true });
}
// Mudou o que a lista mostra: começa do topo
function filtro(f) { Bib.f = { ...Bib.f, ...f }; const l = $('#grade'); if (l) l.scrollTop = 0; desenhar(); }

let avisoT, avisoDe = '';
function aviso(texto, rotulo, fn, leva) {
  avisoDe = leva || '';
  clearTimeout(avisoT);
  $('#aviso').innerHTML = `<div class="aviso" role="status">${esc(texto)}${rotulo ? `<button>${esc(rotulo)}</button>` : ''}</div>`;
  if (rotulo) $('#aviso button').onclick = () => { $('#aviso').innerHTML = ''; fn(); };
  avisoT = setTimeout(() => { $('#aviso').innerHTML = ''; }, rotulo ? 12000 : 4500);
}

function mudar(k, v) { E.aj[k] = v; mandar('ajuste', { chave: k, valor: v }); desenhar(); }

// ---------- busca ----------
function achados() {
  const q = simples(E.busca), t = menus().filter((m) => m && m[0] !== 'busca').map(([id, n, i]) => ({ n, s: 'Abrir', i, f: () => ir(id) }));
  const a = [['Visual', 'Aparência'], ['Cor de destaque', 'Aparência'], ['Abrir com o Windows', 'Sistema'], ['Ao fechar a janela', 'Sistema'], ['Atualizar sozinho', 'Sistema'], ['Procurar atualização', 'Sistema'], ['Seus dados', 'Sistema'], ['Conectar uma loja', 'Lojas'], ['Atualizar os jogos sozinho', 'Lojas'], ['Avisar jogo grátis', 'Lojas'], ['Avisar bom preço', 'Lojas'], ['Saves na nuvem', 'Saves'], ['Pasta dos jogos de fora das lojas', 'Outros jogos'], ['Botão Home do controle', 'Controle'], ['Pasta dos clássicos', 'Clássicos']].map(([n, p]) => ({ n, s: 'Em Ajustes, ' + p, i: 'gear-six', f: () => ir('ajustes', p) }));
  const g = (q ? filtrar(Bib.jogos, { filtro: 'todos', texto: q, ordem: 'recentes', colecao: '' }, Bib.listas) : recentes().slice(0, 4)).slice(0, 6).map((j) => ({ n: j.nome, s: j.instalado ? situacao(j) : 'Não instalado', capa: j.capa, i: 'game-controller', f: () => { fecharBusca(); abrirJogo(j.id); } }));
  return [...g, ...(q ? [...t, ...a].filter((x) => simples(x.n).includes(q)) : g.length ? [] : t)].slice(0, 7);
}
function abrirBusca() {
  if (!$('#cima').firstChild) deOnde = document.activeElement;
  E.busca = ''; E.sel = 0;
  $('#cima').innerHTML = `<div class="veu"><button class="fecha" tabindex="-1" aria-label="Fechar busca" data-acao="fechar-busca"></button><div class="caixa" style="gap:10px;padding:16px"><label class="campo" style="height:52px;flex:none">${ic('magnifying-glass', 19)}<input id="q" placeholder="Buscar jogos, telas e ajustes" aria-label="Buscar" style="font-size:16px" autocomplete="off" spellcheck="false"></label><div id="achados" class="col" style="gap:2px;overflow-y:auto"></div></div></div>`;
  $('#q').oninput = (e) => { E.busca = e.target.value; E.sel = 0; listar(); };
  listar(); $('#q').focus();
  $('#achados').onmousemove = (e) => { const b = e.target.closest('[data-achado]'); if (b && +b.dataset.achado !== E.sel) { E.sel = +b.dataset.achado; listar(); } };
}
function listar() {
  const l = achados();
  trocar($('#achados'), l.map((x, i) => `<button class="res ${i === E.sel ? 'on' : ''}" data-achado="${i}">${img(x.capa) || `<span style="width:34px;height:40px;display:flex;align-items:center;justify-content:center">${ic(x.i, 20)}</span>`}<span class="cresce"><b>${esc(x.n)}</b><span class="ap" style="display:block">${esc(x.s)}</span></span></button>`).join('') || '<p class="fr" style="padding:18px 8px">Nada com esse nome.</p>');
  const on = $('#achados .on'); if (on) on.scrollIntoView({ block: 'nearest' });
}
function fecharBusca() { if (E.busca !== null) fecharCima(); }

// ---------- caixa e menu por cima ----------
function caixa(titulo, corpo, ligar) {
  E.busca = null; if (!$('#cima').firstChild) deOnde = document.activeElement;
  trocar($('#cima'), `<div class="veu"><button class="fecha" tabindex="-1" aria-label="Fechar" data-acao="fechar-cima"></button><div class="caixa"><div class="lin" style="justify-content:space-between;flex-wrap:nowrap"><h2 class="corta">${titulo}</h2><button class="bt q" aria-label="Fechar" data-acao="fechar-cima">${ic('x', 16)}</button></div>${corpo}</div></div>`);
  if (!$('.caixa').contains(document.activeElement)) { $('.caixa').tabIndex = -1; $('.caixa').focus({ preventScroll: true }); }
  ligar($('.caixa'));
}
document.addEventListener('mouseover', (e) => { const s = e.target.closest('[data-instala],[data-jogo=instalar]'); if (s) antecipar(s.dataset.instala || s.dataset.id); });
let deOnde = null; // quem abriu recebe o teclado de volta
function fecharCima() { if (!$('#cima').firstChild) return; E.busca = null; $('#cima').innerHTML = ''; (deOnde && deOnde.isConnected ? deOnde : $('#app')).focus({ preventScroll: true }); deOnde = null; }
function menu(x, y, titulo, itens) {
  fecharCima(); deOnde = document.activeElement;
  $('#cima').innerHTML = `<button class="fecha" style="z-index:49" tabindex="-1" aria-label="Fechar menu" data-acao="fechar-cima"></button><div class="menu ${itens.length > 14 ? 'dupla' : ''}" role="menu"><span class="ap corta" style="padding:6px 10px 4px;font-weight:600;max-width:260px">${esc(titulo)}</span>${itens.map(([i, n], k) => `<button class="mi" role="menuitem" data-item="${k}">${ic(i, 16)}${esc(n)}</button>`).join('')}</div>`;
  const m = $('.menu'), z = Tv.ligado ? +$('#app').style.getPropertyValue('--tv') || 1 : 1, W = innerWidth / z, H = innerHeight / z; x /= z; y /= z; // offset*: a animação de entrada não muda a medida
  m.style.left = Math.max(8, Math.min(x, W - m.offsetWidth - 10)) + 'px'; m.style.top = Math.max(8, Math.min(y, H - m.offsetHeight - 10)) + 'px';
  m.querySelectorAll('[data-item]').forEach((b) => { b.onclick = (e) => { e.stopPropagation(); fecharCima(); itens[+b.dataset.item][2](); }; });
  m.querySelector('[data-item]').focus();
}
const MENUS = {
  produto: (x, y, id) => {
    const o = acharOferta(id) || (Bib.produto.id === id ? Bib.produto : null) || {}, g = Bib.gratis.itens.find((k) => k.produto === id), l = [['storefront', 'Abrir na Loja', () => abrirProduto(id)]];
    if (o.nome && !o.tenho) l.push([o.desejo ? 'heart!' : 'heart', o.desejo ? 'Tirar dos desejos' : 'Pôr nos desejos', () => trocarDesejo(o)]);
    if (o.app) l.push(['copy', 'Copiar link da Steam', () => navigator.clipboard.writeText('https://store.steampowered.com/app/' + o.app + '/').then(() => aviso('Link copiado'), () => aviso('Não consegui copiar'))], ['arrow-square-out', 'Abrir na Steam', () => mandar('jogo', { acao: 'abrir-steam', id: String(o.app) })]);
    menu(x, y, o.nome || (g || {}).nome || 'Jogo', l);
  },
  jogo: (x, y, id) => { const j = Bib.por[id]; if (j) menu(x, y, j.nome, itensDoJogo(j)); },
  loja: (x, y) => menu(x, y, 'Loja', ['', ...new Set(Bib.todos.filter((j) => !j.console).map((j) => j.loja))].map((n) => [Bib.f.loja === n ? 'check' : 'storefront', n || 'Todas as lojas', () => filtro({ loja: n })])),
  estilos: (x, y) => menu(x, y, 'Estilos e preços', [...['preco:20', 'preco:50', 'preco:100'].map((k) => [k, LISTAS[k], 'tag']), ...(Bib.loja.estilos || []).map((e) => ['estilo:' + e.id, e.nome, 'game-controller'])].map(([k, n, i]) => [Bib.vista === k ? 'check' : i, n, () => verNaLoja(k)])),
  'ordem-loja': (x, y) => { const d = Bib.vista === 'desejos', o = d ? Bib.ordemDesejos : Bib.lista; menu(x, y, 'Ordenar por', Object.entries(d ? ORDENS_DESEJOS : ORDENS_LOJA).map(([k, n]) => [o.ordem === k ? 'check' : 'sort-ascending', !k && !d && Bib.vista === 'breve' ? 'Lançam primeiro' : n, () => mudarLista({ ordem: k })])); },
  ordem: (x, y) => menu(x, y, 'Ordenar por', Object.entries(ORDENS).map(([k, n]) => [E.aj.ordem === k ? 'check' : 'sort-ascending', n, () => { mudar('ordem', k); filtro({}); }]))
};

// ---------- cliques e teclado ----------
const ACOES = {
  'fechar-busca': fecharBusca, 'fechar-cima': fecharCima, voltar,
  'limpar-filtros': () => filtro({ filtro: 'todos', texto: '', colecao: '', loja: '' }),
  'nova-colecao': () => nomeColecao(null),
  desconectar: (d) => caixa('Desconectar ' + esc(d.nome) + '?', '<p class="fr">Para ver a biblioteca inteira de novo, você vai precisar entrar na conta.</p><div class="lin" style="justify-content:flex-end"><button class="bt" data-acao="fechar-cima">Cancelar</button><button class="bt p" id="ok">Desconectar</button></div>', (r) => { r.querySelector('#ok').onclick = () => { fecharCima(); pedir('sair-da-conta', d.id); aviso(d.nome + ' desconectada'); }; r.querySelector('#ok').focus(); }),
  'todas-versoes': () => { Bib.todasVersoes = Bib.jogo; desenhar(); },
  'fonte-precos': () => mandar('jogo', { acao: 'fonte-precos' }),
  'outras-sugestoes': () => { Bib.trocando = true; desenhar(); mandar('jogo', { acao: 'loja-girar' }); setTimeout(() => { if (Bib.trocando) { Bib.trocando = false; desenhar(); } }, 8000); },
  'de-novo-novidades': () => { pedirNovidades(appDaTela()); desenhar(); },
  'avulso-padrao': () => mandar('jogo', { acao: 'avulso-pasta-padrao' }),
  'barra-de-jogos': () => mandar('barra-de-jogos'),
  'abrir-bios': (d) => mandar('jogo', { acao: 'classico-bios', id: d.id }),
  'classicos-sair': () => { Cl.pasta = ''; Cl.consoles = []; mandar('jogo', { acao: 'classicos-sem-pasta' }); desenhar(); },
  tocar: () => { Fi.tocando = true; desenhar(); },
  'ler-tudo': () => { const a = appDaTela(); Fi.aberto[a] = !Fi.aberto[a]; desenhar(); },
  'mais-analises': () => { pedirAnalises(appDaTela(), true); desenhar(); },
  'de-novo-analises': () => { pedirAnalises(appDaTela()); desenhar(); },
  'atualizar-bib': () => { Bib.atualizando = true; desenhar(); mandar('jogo', { acao: 'atualizar-tudo' }); },
  'so-promo': () => mudarLista({ promo: !(Bib.vista === 'desejos' ? Bib.ordemDesejos : Bib.lista).promo }),
  'mais-da-lista': () => { Bib.lista.n += 48; Bib.lista.pedindo = true; pedirLista(); desenhar(); },
  'buscar-de-novo': () => buscarLoja(Bib.busca.q),
  'limpar-loja': () => { const c = $('#buscaloja'); if (c) c.value = ''; buscarLoja(''); },
  'fonte-gratis': () => mandar('jogo', { acao: 'fonte-gratis' }),
  procurar: () => { E.atu = { ...E.atu, estado: 'conferindo' }; desenhar(); mandar('procurar-atualizacao'); },
  instalar: () => { aviso('Instalando. O Covil fecha e abre sozinho.'); mandar('instalar-atualizacao'); },
  pasta: () => mandar('abrir-pasta-dados')
};
document.addEventListener('click', (e) => {
  const s = e.target.closest('[data-instala]'); if (s) return pedir('instalar', s.dataset.instala); // o selo da capa instala direto
  const b = e.target.closest('button'); if (!b || b.disabled) return;
  const d = b.dataset;
  if (d.jan) mandar('janela-' + d.jan);
  else if (d.achado) { const x = achados()[+d.achado]; if (x) x.f(); }
  else if (d.aj) mudar(d.aj, d.v === 'true' ? true : d.v === 'false' ? false : d.v);
  else if (d.menu) { const r = b.getBoundingClientRect(); MENUS[d.menu](r.left, r.bottom + 6, d.id); }
  else if (d.jogo) pedir(d.jogo, d.id);
  else if (d.resgata) resgatar(d.resgata);
  else if (d.produto) abrirProduto(d.produto);
  else if (d.console !== undefined) filtro({ console: d.console });
  else if (d.emulador) { mandar('jogo', { acao: 'classico-emulador', id: d.emulador, meu: !!d.v }); const c = Cl.consoles.filter((x) => x.emu === d.emulador); c.forEach((x) => { x.meu = !!d.v; x.noPc = !d.v; }); desenhar(); }
  else if (d.dispensa) dispensar(d.dispensa);
  else if (d.novidade) abrirNovidade(d.novidade);
  else if (d.noticia) mandar('jogo', { acao: 'abrir-novidade', id: String(appDaTela()), url: d.noticia });
  else if (d.estudio) { ir('loja'); verNaLoja('estudio:' + d.estudio); }
  else if (d.comprar) comprar(d.comprar);
  else if (d.deseja) desejar(d.deseja);
  else if (d.ficha) abrirAba(d.ficha);
  else if (d.midia) irMidia(+d.midia);
  else if (d.idioma) { Fi.idioma = d.idioma; pedirAnalises(appDaTela()); desenhar(); }
  else if (d.ler) { if (!Fi.lidas.delete(d.ler)) Fi.lidas.add(d.ler); desenhar(); }
  else if (d.vista) verNaLoja(d.vista);
  else if (d.trilho) andarTrilho(d.trilho, +d.para);
  else if (d.parecido) { Bib.parecido = d.parecido; desenhar(); }
  else if (d.alvo) { const o = (Bib.loja.desejos || []).find((x) => x.id === d.alvo); if (o) desejar(o.id, o); }
  else if (d.tira) tirarDesejo(d.tira);
  else if (d.tela) verTelas(+d.tela);
  else if (d.volta) voltarSave(d.volta);
  else if (d.lado) LADO[d.lado]();
  else if (d.tvbotao) ACAO[d.tvbotao]();
  else if (d.tvjoga) jogarTv(d.tvjoga);
  else if (d.abre) abrirJogo(d.abre);
  else if (d.filtro) filtro({ filtro: d.filtro, colecao: '', console: '' });
  else if (d.colecao) { const liga = E.tela !== 'biblioteca' || Bib.f.colecao !== d.colecao; const f = { filtro: 'todos', texto: '', colecao: liga ? d.colecao : '' }; if (E.tela === 'biblioteca') filtro(f); else { ir('biblioteca'); filtro(f); } }
  else if (d.acao) ACOES[d.acao](d);
  else if (d.ir) ir(d.ir, d.parte);
  else if (d.parte) { guardarLugar(); E.parte = d.parte; if (d.parte === 'Clássicos') mandar('jogo', { acao: 'classicos-ver' }); desenhar(); }
});
document.addEventListener('keydown', (e) => {
  if (e.ctrlKey && e.key.toLowerCase() === 'k') { e.preventDefault(); return E.busca === null ? abrirBusca() : fecharBusca(); }
  if ($('.visor') && ['ArrowLeft', 'ArrowRight'].includes(e.key)) return verTelas(Bib.visor + (e.key === 'ArrowRight' ? 1 : -1));
  if (e.key === 'Escape') {
    if ($('#cima').firstChild) return fecharCima();
    if (e.target.id === 'filtro') { e.target.value = ''; e.target.blur(); return filtro({ texto: '' }); }
    if (e.target.id === 'buscaloja') { e.target.value = ''; e.target.blur(); return buscarLoja(''); }
    return ['jogo', 'produto'].includes(E.tela) || E.tela === 'loja' && Bib.vista.startsWith('estudio:') ? voltar() : undefined;
  }
  if (['ArrowLeft', 'ArrowRight'].includes(e.key) && !$('#cima').firstChild && $('.palco') && !e.target.closest('input,video')) { const b = $('.palco .' + (e.key === 'ArrowRight' ? 'dir' : 'esq')); if (b) { e.preventDefault(); irMidia(+b.dataset.midia); } return; }
  const mi = document.activeElement && document.activeElement.closest('.menu');
  if (mi && ['ArrowDown', 'ArrowUp'].includes(e.key)) { e.preventDefault(); const l = [...mi.querySelectorAll('.mi')], i = l.indexOf(document.activeElement); l[(i + (e.key === 'ArrowDown' ? 1 : l.length - 1)) % l.length].focus(); return; }
  if (E.busca !== null && ['ArrowDown', 'ArrowUp', 'Enter'].includes(e.key)) {
    e.preventDefault(); const l = achados();
    if (e.key === 'Enter') { if (l[E.sel]) l[E.sel].f(); return; }
    E.sel = Math.max(0, Math.min(l.length - 1, E.sel + (e.key === 'ArrowDown' ? 1 : -1))); listar();
  }
});
document.addEventListener('mouseup', (e) => { if (e.button === 3) { e.preventDefault(); if ($('#cima').firstChild) fecharCima(); else voltar(); } }); // botão Voltar do mouse
document.addEventListener('contextmenu', (e) => {
  e.preventDefault(); if ($('#cima .veu')) return;
  fecharCima(); const b = (document.elementFromPoint(e.clientX, e.clientY) || e.target).closest('[data-ctx],[data-abre],[data-colecao],[data-produto]'); if (!b) return; if (b.dataset.produto) return MENUS.produto(e.clientX, e.clientY, b.dataset.produto);
  if (b.dataset.colecao) { const c = Bib.listas.colecoes.find((x) => x.id === b.dataset.colecao); if (c) menu(e.clientX, e.clientY, c.nome, itensDaColecao(c)); }
  else MENUS.jogo(e.clientX, e.clientY, b.dataset.ctx || b.dataset.abre);
});
document.addEventListener('input', (e) => { if (e.target.id === 'buscaloja') return buscarLoja(e.target.value); if (e.target.id === 'filtro') filtro({ texto: e.target.value }); });
// No Início, parar o mouse numa capa mostra o jogo (sem pressa: quem só passa não troca)
document.addEventListener('scroll', (e) => { const r = e.target; if (r.classList && r.classList.contains('trilho')) return setasDosTrilhos(r); if (!r.classList || !r.classList.contains('rola')) return; r.classList.add('rolando'); clearTimeout(rolaT); rolaT = setTimeout(() => r.classList.remove('rolando'), 120); }, { capture: true, passive: true });
let focoT, rolaT;
function focar(id) { if (E.tela !== 'inicio' || Bib.foco === id) return; Bib.foco = id; pedir('arte', id); desenhar(); }
document.addEventListener('mouseover', (e) => { const b = e.target.closest('[data-foco]'); clearTimeout(focoT); if (b) focoT = setTimeout(() => focar(b.dataset.foco), 170); });
document.addEventListener('focusin', (e) => { if (e.target.dataset && e.target.dataset.foco && (e.target.matches(':focus-visible') || $('#app').classList.contains('controle'))) focar(e.target.dataset.foco); });
document.addEventListener('dragstart', (e) => e.preventDefault());
// O topo da janela funciona como a faixa de título: segurar e puxar move (mesmo maximizada), dois cliques aumentam ou diminuem
let pegou = null;
const noTopo = (e) => e.button === 0 && e.clientY <= 58 && !$('#cima').firstChild && !e.target.closest('button,input,label,a,#puxa,.trilho');
document.addEventListener('mousedown', (e) => { pegou = noTopo(e) ? [e.screenX, e.screenY] : null; });
document.addEventListener('mousemove', (e) => { if (!pegou) return; if (!(e.buttons & 1)) { pegou = null; return; } if (Math.abs(e.screenX - pegou[0]) + Math.abs(e.screenY - pegou[1]) > 4) { pegou = null; mandar('janela-mover'); } });
document.addEventListener('mouseup', () => { pegou = null; });
document.addEventListener('dblclick', (e) => { if (noTopo(e)) mandar('janela-tamanho'); });
$('#puxa').addEventListener('mousedown', (e) => { if (e.button === 0) mandar('janela-borda'); });

// ---------- mensagens do app ----------
const RECEBE = {
  ...RECEBE_BIB, ...RECEBE_TV,
  app: (m) => { E.versao = m.versao; if (m.voltou) aviso('A versão ' + m.voltou + ' não abriu direito. O Covil voltou para a ' + m.versao + '.'); desenhar(); },
  ajustes: (m) => { const { tipo, ...a } = m; Object.assign(E.aj, a); desenhar(); },
  atualizacao: (m) => { const antes = E.atu.estado; E.atu = m; desenhar(); if (m.estado === 'pronta' && antes !== 'pronta' && E.parte + E.tela !== 'Sistemaajustes') aviso('A versão ' + m.versao + ' está pronta', 'Instalar agora', ACOES.instalar); },
  janela: (m) => { if (E.max !== m.max) { E.max = m.max; desenhar(); } },
  foco: (m) => { document.documentElement.classList.toggle('sem-foco', !m.ativo); const v = $('#video'); if (v && !m.ativo) v.pause(); },
  ir: (m) => m.tela === 'jogo' && m.jogo ? abrirJogo(m.jogo) : ir(m.tela)
};
if (app) app.addEventListener('message', (e) => { const m = e.data || {}; if (Object.hasOwn(RECEBE, m.tipo)) RECEBE[m.tipo](m); });

desenhar();
mandar('pronta');
