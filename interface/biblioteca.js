// Telas dos jogos: Início, Biblioteca, página do jogo e Downloads. Os dados vêm do app na mensagem "biblioteca".
'use strict';

const Bib = {
  jogos: [], todos: [], por: {}, gratis: { chegou: false, itens: [] }, loja: { tem: false }, vista: 'destaques', parecido: '', lista: { chave: '', ordem: '', promo: false, n: 48, total: 0, itens: null }, ordemDesejos: { ordem: '', promo: false }, busca: { q: '', itens: null }, produto: { id: '' }, sobre: {}, saves: {}, nuvens: { pasta: '', opcoes: [] }, visor: 0, listas: { favoritos: [], escondidos: [], colecoes: [], versoes: {} }, steam: { instalada: false, conta: '', conectada: false }, chegou: false,
  f: { filtro: 'todos', texto: '', colecao: '', loja: '' }, foco: '', jogo: '', rodando: '', abrindo: '', downloads: [], ocupado: {}, faltam: 0, lojas: [], info: null, cores: {}
};
try { Object.assign(Bib.ordemDesejos, JSON.parse(localStorage.getItem('desejos') || '{}')); } catch { }
const ORDENS = { recentes: 'Jogados há pouco', nome: 'Nome', horas: 'Mais horas', tamanho: 'Espaço em disco' };
// O que demora mostra na hora que começou; o app avisa quando termina ("fim"), e o tempo limite evita botão preso
const DEMORA = { conectar: 600, atualizar: 90, instalar: 10, desinstalar: 6, parar: 45, 'parar-forca': 60, downloads: 4, info: 40, produto: 30, resgatar: 3, comprar: 3, nuvem: 300, 'save-guardar': 120, 'save-voltar': 300, verificar: 4, 'ver-na-loja': 4, 'avulso-escolher': 900, 'abrir-com-escolher': 900, 'avulso-pasta': 900, 'classicos-pasta': 900, 'classico-desistir': 4, 'classico-escolher': 900 };
const direta = (id) => !!(Bib.por[id] || {}).direta;
function pedir(acao, id, certeza) {
  const k = acao + (id || ''), j = Bib.por[id];
  if (direta(id) && !certeza) { // o Covil mesmo faz: pergunta antes, porque a loja não vai perguntar
    if (acao === 'instalar') return caixaInstalar(j);
    if (acao === 'desinstalar') return certeira('Desinstalar ' + j.nome + '?', 'Os arquivos do jogo saem deste PC.', 'Desinstalar', () => pedir(acao, id, true));
    if (acao === 'cancelar') return certeira('Cancelar o download?', 'O que já baixou de ' + j.nome + ' será apagado.', 'Cancelar download', () => pedir(acao, id, true), 'Continuar baixando');
  }
  if (DEMORA[acao] && !(direta(id) && acao === 'instalar')) { if (Bib.ocupado[k]) return; Bib.ocupado[k] = setTimeout(() => solta(k), (direta(id) && acao === 'desinstalar' ? 600 : DEMORA[acao]) * 1000); desenhar(); }
  const d = { pausar: 'pausado', continuar: 'fila' }[acao], dl = d && baixandoDe(id); if (dl) { dl.estado = d; dl.ativo = false; desenhar(); }
  if (acao === 'jogar') { Bib.abrindo = id; desenhar(); }
  mandar('jogo', { acao, id });
}
function solta(k) { if (!Bib.ocupado[k]) return; clearTimeout(Bib.ocupado[k]); delete Bib.ocupado[k]; desenhar(); }
const descendo = () => Bib.downloads.filter((d) => Bib.por[d.id]);
const temConta = () => Bib.steam.conectada || Bib.lojas.some((l) => l.conectada);
const variasLojas = () => new Set(Bib.todos.filter((j) => !j.console).map((j) => j.loja)).size > 1;
const lojasDe = (j) => j.console ? j.consoleNome : variasLojas() && idsDe(j).map((i) => (Bib.por[i] || {}).loja).filter(Boolean).join(', ');
const abrindo = (j) => 'Abrindo ' + (j.programa || 'a Steam') + '…';
const recentes = () => filtrar(Bib.jogos.filter((j) => j.ultima || j.instalado), { filtro: 'todos', texto: '', ordem: 'recentes', colecao: '' }, Bib.listas).slice(0, 8);
const baixandoDe = (id) => Bib.downloads.find((d) => d.id === id);

// ---------- pedaços ----------
// O símbolo branco da loja, pequeno, no canto da capa. Jogo em duas lojas mostra os dois
const glifo = (l) => GLIFOS[l] ? `<svg viewBox="0 0 24 24" fill="currentColor" role="img" aria-label="${esc(l)}"><path d="${GLIFOS[l]}"/></svg>` : '';
const lojinhas = (j) => { if (j.console) return `<span class="lojinhas texto">${esc(j.console)}</span>`; const l = [...new Set(idsDe(j).map((i) => (Bib.por[i] || j).loja))].map(glifo).join(''); return l ? `<span class="lojinhas">${l}</span>` : ''; };
const capa = (j, cls = '', extra = '') => `<span class="capa ${cls}" ${extra}><span class="semcapa">${img(j.capa) ? '' : esc(j.nome)}</span>${img(j.capa, true)}${lojinhas(j)}${!j.instalado && !baixandoDe(j.id) ? `<span class="selo" data-instala="${esc(j.id)}" title="Instalar">${ic('download-simple', 16)}</span>` : ''}</span>`;
const pct = (d) => d.total ? Math.min(100, d.baixado / d.total * 100) : 0;
function situacao(j) {
  if (Bib.rodando === j.id) return 'Jogando agora';
  if (Bib.ocupado['instalar' + j.id] && !baixandoDe(j.id)) return abrindo(j);
  if (Bib.ocupado['desinstalar' + j.id] && j.direta) return 'Desinstalando…';
  const d = baixandoDe(j.id); if (d && d.nosso) return { fila: 'Na fila', instalando: 'Instalando…', erro: 'Parou', pausado: 'Pausado, ' + Math.floor(pct(d)) + '%' }[d.estado] || (d.total ? 'Baixando, ' + Math.floor(pct(d)) + '%' : 'Preparando…');
  if (d) return d.total ? (d.ativo ? 'Baixando, ' : 'Pausado, ') + Math.floor(pct(d)) + '%' : 'Preparando…';
  return j.ultima && !j.minutos ? dia(j.ultima) : horas(j.minutos);
}
const tempo = (j) => j.minutos ? horas(j.minutos) + (j.minutos < 60 ? ' jogados' : ' jogadas') : j.ultima ? '' : 'Nunca jogado';
function botao(j) {
  if (Cl.preparo[j.id]) return botaoPreparo(j);
  if (Bib.abrindo === j.id) return `<button class="jogar" disabled>${ic('play!')}Abrindo…</button>`;
  if (Bib.ocupado['parar' + j.id] || Bib.ocupado['parar-forca' + j.id]) return `<button class="jogar" disabled>${ic('stop!')}Parando…</button>`;
  if (Bib.ocupado['desinstalar' + j.id] && j.direta) return `<button class="jogar" disabled>${ic('trash')}Desinstalando…</button>`;
  if (Bib.ocupado['instalar' + j.id] && !baixandoDe(j.id)) return `<button class="jogar" disabled>${ic('download-simple')}${esc(abrindo(j))}</button>`;
  if (Bib.rodando === j.id) return `<button class="jogar" data-jogo="parar" data-id="${esc(j.id)}">${ic('stop!')}Parar</button>`;
  const b = baixandoDe(j.id); if (b && (!j.instalado || b.nosso && b.ativo)) return `<button class="jogar" data-ir="downloads">${ic('download-simple')}${j.instalado ? 'Atualizando' : 'Ver download'}</button>`;
  return j.instalado ? `<button class="jogar" data-jogo="jogar" data-id="${esc(j.id)}">${ic('play!')}Jogar</button>` : `<button class="jogar" data-jogo="instalar" data-id="${esc(j.id)}">${ic('download-simple')}Instalar</button>`;
}
const mais = (j) => `<button class="mais" aria-label="Mais opções" data-menu="jogo" data-id="${esc(j.id)}">${ic('dots-three', 20)}</button>`;
const meta = (l) => `<div class="meta">${l.filter(Boolean).map((x) => `<span>${esc(x)}</span>`).join('')}</div>`;

// ---------- telas ----------
function telaInicio() {
  const l = recentes(), j = Bib.por[Bib.foco] || l[0];
  if (!j) {
    return `<div class="pag passa ${Bib.chegou ? '' : 'espera'}" style="justify-content:flex-end;gap:22px;padding:0 0 30px 8px"><h1 style="font-size:68px;max-width:11ch">Seus jogos num lugar só</h1>${Bib.chegou ? `<div class="acoes"><button class="jogar" data-ir="ajustes" data-parte="Lojas">Conectar uma loja</button></div>` : '<p class="fr" style="font-size:16px">Procurando seus jogos…</p>'}</div>`;
  }
  const d = descendo()[0], dj = d && Bib.por[d.id];
  return `<div class="pag passa" style="justify-content:flex-end;gap:28px;padding:0 0 8px 8px"><div style="display:flex;align-items:flex-end;justify-content:space-between;gap:40px">
    <div class="col" style="gap:18px;max-width:760px"><h1 style="font-size:${j.nome.length > 26 ? 46 : 66}px">${esc(j.nome)}</h1>${meta([tempo(j), Bib.rodando === j.id ? 'Jogando agora' : dia(j.ultima), lojasDe(j)])}<div class="acoes">${botao(j)}${mais(j)}</div></div>
    <div class="col g8" style="width:290px;flex:none">${dj ? `<button class="nov sobre" data-ir="downloads">${img(dj.capa)}<span><b class="corta" style="display:block">${esc(dj.nome)}</b><small>${textoDl(d)}</small><span class="barra"><i style="width:${pct(d)}%"></i></span></span></button>` : ''}
    ${!temConta() ? `<button class="nov sobre" data-ir="ajustes" data-parte="Lojas" style="padding:14px 16px">${ic('plus', 20)}<span><b>Conectar uma loja</b></span></button>` : ''}${blocoAvisos()}</div></div>
    <div class="fileira">${l.map((x) => `<button class="capa ${x.id === j.id ? 'on' : ''}" data-k="${esc(x.id)}" data-abre="${esc(x.id)}" data-foco="${esc(x.id)}" aria-label="${esc(x.nome)}"><span class="semcapa">${img(x.capa) ? '' : esc(x.nome)}</span>${img(x.capa)}${lojinhas(x)}</button>`).join('')}</div></div>`;
}

// Quando as lojas foram perguntadas pela última vez, e o botão para perguntar agora
function conferida() {
  const l = [Bib.steam, ...Bib.lojas.filter((x) => !x.programa)].filter((x) => x.conectada); if (!l.length) return ''; const q = l.map((x) => x.quando).filter(Boolean).sort().pop();
  return `<button class="bt" data-acao="atualizar-bib" title="${q ? 'Conferida ' + esc(quando(q)) : ''}" ${Bib.atualizando ? 'disabled' : ''}>${ic('arrows-clockwise', 16)}${Bib.atualizando ? 'Atualizando…' : 'Atualizar'}</button>`;
}
function telaBiblioteca() {
  const f = Bib.f, L = Bib.listas, q = (filtro) => filtrar(Bib.jogos, { filtro, texto: '', ordem: 'nome', colecao: '' }, L).length;
  const fs = [['todos', 'Todos'], ['instalados', 'Instalados'], ['favoritos', 'Favoritos']]; if (Bib.jogos.some((j) => j.console)) fs.push(['classicos', 'Clássicos']); else if (f.filtro === 'classicos') f.filtro = 'todos'; if (L.escondidos.length) fs.push(['escondidos', 'Escondidos']); else if (f.filtro === 'escondidos') f.filtro = 'todos';
  if (!Bib.jogos.length) return `<div class="pag passa ${Bib.chegou ? '' : 'espera'}"><div class="topo"><h1 class="t">Biblioteca</h1></div><div class="vazio">${ic('squares-four', 44)}<h2>${Bib.chegou ? 'Nenhum jogo ainda' : 'Procurando seus jogos…'}</h2>${Bib.chegou ? '<button class="bt p" data-ir="ajustes" data-parte="Lojas" style="margin-top:8px">Conectar uma loja</button>' : ''}</div></div>`;
  return `<div class="pag"><div class="topo"><h1 class="t">Biblioteca</h1><div class="fontes">${fs.map(([k, n]) => `<button class="fonte ${f.filtro === k && !f.colecao ? 'ativa' : ''}" data-filtro="${k}">${n} <small>${q(k)}</small></button>`).join('')}</div>${conferida()}<button class="bt" data-jogo="avulso-escolher" ${Bib.ocupado['avulso-escolher'] ? 'disabled' : ''}>${ic('plus', 16)}Adicionar jogo</button>${Bib.faltam ? `<span class="ap" role="status">Trazendo mais ${Bib.faltam}…</span>` : ''}</div>
    <div class="lin"><label class="campo" style="width:230px">${ic('magnifying-glass', 16)}<input id="filtro" value="${esc(f.texto)}" placeholder="Filtrar por nome" aria-label="Filtrar por nome" autocomplete="off" spellcheck="false"></label>
      <button class="bt" data-menu="ordem">${ic('sort-ascending', 16)}${ORDENS[E.aj.ordem]}</button>${variasLojas() && f.filtro !== 'classicos' ? `<button class="bt" data-menu="loja">${ic('storefront', 16)}${esc(f.loja || 'Todas as lojas')}</button>` : ''}${L.colecoes.map((c) => `<button class="pil ${f.colecao === c.id ? 'ativa' : ''}" data-k="${esc(c.id)}" data-colecao="${esc(c.id)}">${esc(c.nome)}</button>`).join('')}<button class="bt q" data-k="nova" data-acao="nova-colecao" aria-label="Nova coleção" title="Nova coleção">${ic('plus', 16)}</button></div>
    ${chipsConsoles()}<div class="rola" id="grade">${grade()}</div></div>`;
}
function grade() {
  const l = filtrar(Bib.f.loja ? Bib.todos : Bib.jogos, { ...Bib.f, ordem: E.aj.ordem }, Bib.listas);
  if (!l.length) return `<div class="vazio" style="padding-top:70px"><h2>Nada por aqui.</h2><p>${Bib.f.colecao && !Bib.f.texto ? 'Clique com o botão direito num jogo e escolha “Pôr em coleção”.' : 'Nenhum jogo combina com o filtro.'}</p><button class="bt" data-acao="limpar-filtros" style="margin-top:8px">Mostrar todos</button></div>`;
  const porEspaco = E.aj.ordem === 'tamanho', dentro = porEspaco ? l.filter((j) => !noDisco(j)) : [], naNuvem = porEspaco ? l.filter((j) => noDisco(j) === 1).length : 0, soma = dentro.reduce((t, j) => t + Math.max(0, j.tamanho), 0), faixa = (k, t, s) => `<h2 class="divide" data-k="${k}">${t}${s ? ` <small data-dado>${s}</small>` : ''}</h2>`;
  return `<div class="grade">${l.map((j, i) => (dentro.length && i === 0 ? faixa('div-in', 'Instalados', tamanho(soma)) : '') + (naNuvem && i === dentro.length ? faixa('div-nuvem', 'Na nuvem') : '') + (porEspaco && i === dentro.length + naNuvem ? faixa('div-fora', 'Não instalados') : '') + `<button class="item" data-k="${esc(j.id)}" data-abre="${esc(j.id)}" data-ctx="${esc(j.id)}">${capa(j, j.instalado ? '' : 'fora')}<span class="col"><b>${esc(j.nome)}</b><small class="corta">${esc(porEspaco && j.instalado && !baixandoDe(j.id) ? j.tamanho < 0 ? 'Tamanho desconhecido' : tamanho(j.tamanho) || 'Medindo…' : situacao(j))}</small></span></button>`).join('')}</div>`;
}

function telaJogo() {
  const j = Bib.por[Bib.jogo]; if (!j) return telaBiblioteca();
  const cols = Bib.listas.colecoes.filter((c) => idsDe(j).some((i) => c.jogos.includes(i)));
  const S = Bib.sobre[j.id] || {}, D = Fi.fichas[S.app], lado = blocoSaves(j, Bib.saves[j.id]) + detalhes(S.app, D, { produto: S.produto });
  return `<div class="pag"><div><button class="bt solto" data-acao="voltar">${ic('caret-left', 15)}Voltar</button></div><div class="rola"><div class="heroi baixo">
    <h1 style="font-size:${j.nome.length > 26 ? 44 : 60}px">${esc(j.nome)}</h1>${meta([tempo(j), Bib.rodando === j.id ? 'Jogando agora' : dia(j.ultima), j.instalado && tamanho(j.tamanho), lojasDe(j)])}
    <div class="acoes">${botao(j)}${mais(j)}</div>${cols.length ? `<div class="lin g8">${cols.map((c) => `<button class="pil" data-k="${esc(c.id)}" data-colecao="${esc(c.id)}">${esc(c.nome)}</button>`).join('')}</div>` : ''}</div>
    <div class="duas ${lado ? '' : 'uma'}"><div class="col g16">${j.console ? corpoClassico(j) : corpoDaFicha(S.app, '', S.texto)}</div>${lado ? `<aside class="col g16">${lado}</aside>` : ''}</div></div></div>`;
}
function verTelas(n) {
  const D = Fi.fichas[appDaTela()], F = D && D.ficha, l = F ? F.fotos : []; if (!l.length) return; Bib.visor = (n + l.length) % l.length; if (!$('#cima').firstChild) deOnde = null; Fi.midia[D.app] = F.videos.length + Bib.visor; desenhar();
  trocar($('#cima'), `<div class="veu visor"><button class="fecha" tabindex="-1" aria-label="Fechar" data-acao="fechar-cima"></button>${img(l[Bib.visor].g)}<button class="bt q esq" aria-label="Anterior" data-tela="${Bib.visor - 1}">${ic('arrow-left', 18)}</button><button class="bt q dir" aria-label="Próxima" data-tela="${Bib.visor + 1}">${ic('arrow-right', 18)}</button><button class="bt q sai" aria-label="Fechar" data-acao="fechar-cima">${ic('x', 18)}</button></div>`);
}

// ---------- saves ----------
const quandoSave = (v) => { const q = quando(v.quando); return q[0].toUpperCase() + q.slice(1); };
function blocoSaves(j, V) {
  if (!V || !V.conhece || (!V.tem && !V.versoes.length)) return '';
  const o = Bib.ocupado['save-guardar' + j.id], volta = Bib.ocupado['save-voltar' + j.id];
  if (!V.pasta) return `<section class="card a"><h2>Save</h2><p>Guarde o progresso na nuvem e volte para ele quando quiser.</p><div><button class="bt" data-ir="ajustes" data-parte="Saves">${ic('cloud', 16)}Escolher a nuvem</button></div></section>`;
  const novo = V.novo && V.versoes.find((v) => v.arquivo === V.novo);
  return `<section class="card a"><div class="lin" style="justify-content:space-between"><h2>${V.juntos ? 'Cartão de memória' : 'Save na nuvem'}</h2>${V.tem ? `<button class="bt" data-jogo="save-guardar" data-id="${esc(j.id)}" ${o ? 'disabled' : ''}>${ic('cloud-arrow-up', 16)}${o ? 'Guardando…' : 'Guardar agora'}</button>` : ''}</div>
    ${novo ? `<div class="linha destaque"><span><b>Há um save mais novo do ${esc(novo.pc)}</b><small>${esc(quandoSave(novo))}</small></span><button class="bt p" data-volta="${esc(novo.arquivo)}" ${volta ? 'disabled' : ''}>${volta ? 'Trazendo…' : 'Usar este'}</button></div>` : ''}
    ${V.versoes.length ? `<div class="col versoes" data-dado>${V.versoes.slice(0, Bib.todasVersoes === j.id ? 99 : 4).map((v) => `<div class="linha" data-k="${esc(v.arquivo)}"><span><b>${esc(quandoSave(v))}</b><small>${[v.seguranca ? 'Antes de voltar um save' : '', v.pc ? 'Do ' + esc(v.pc) : '', tamanho(v.tamanho)].filter(Boolean).join(', ')}</small></span><button class="bt" data-volta="${esc(v.arquivo)}" aria-label="Usar o save de ${esc(quandoSave(v))}" ${volta ? 'disabled' : ''}>Usar</button></div>`).join('')}</div>${V.versoes.length > 4 && Bib.todasVersoes !== j.id ? `<div><button class="bt" data-acao="todas-versoes">Ver as ${V.versoes.length} versões</button></div>` : ''}` : '<span class="ap">Nenhuma versão guardada ainda</span>'}</section>`;
}
function voltarSave(arquivo) {
  const j = Bib.por[Bib.jogo], V = Bib.saves[j.id], v = V.versoes.find((x) => x.arquivo === arquivo); if (!v) return;
  certeira('Usar o save de ' + quandoSave(v).toLowerCase() + '?', (V.juntos ? 'Vale para todos os jogos de ' + j.consoleNome + ', porque eles dividem o mesmo cartão. ' : '') + 'O save atual é guardado antes, então dá para desfazer.', 'Usar este save', () => { const k = 'save-voltar' + j.id; Bib.ocupado[k] = setTimeout(() => solta(k), DEMORA['save-voltar'] * 1000); desenhar(); mandar('jogo', { acao: 'save-voltar', id: j.id, versao: arquivo }); });
}
function ajusteSaves() {
  const N = Bib.nuvens, usa = N.opcoes.find((o) => o.caminho === N.pasta), vai = (c) => Bib.ocupado['nuvem' + c];
  const bt = (c, n, rot) => `<button class="bt ${rot ? '' : 'p'}" data-jogo="nuvem" data-id="${esc(c)}" aria-label="Usar ${esc(n)}" ${vai(c) ? 'disabled' : ''}>${rot || 'Usar'}</button>`;
  return `<div class="card">${N.pasta ? linha(usa ? esc(usa.nome) : 'Outra pasta', esc(N.pasta), `<button class="bt" data-jogo="nuvem-desligar" aria-label="Parar de guardar saves">Parar de usar</button>`) + chave('saves', 'Guardar ao fechar o jogo', '') : N.opcoes.map((o) => linha(esc(o.nome), esc(o.caminho), bt(o.caminho, o.nome))).join('') + linha('Outra pasta', '', bt('', 'outra pasta', 'Escolher'))}</div>
    <span class="ap">${N.pasta ? 'O Covil guarda as 10 últimas versões de cada jogo.' : 'O Covil põe uma cópia do progresso de cada jogo nessa pasta. Nada é guardado até você escolher.'}</span>`;
}

const textoDl = (d) => d.estado === 'erro' ? d.erro : d.estado === 'instalando' ? 'Instalando…' : d.estado === 'fila' ? 'Na fila' : !d.total ? 'Preparando…' : !d.ativo ? 'Pausado em ' + Math.floor(pct(d)) + '%' : 'Baixando' + (falta((d.total - d.baixado) / d.velocidade) ? ', faltam ' + falta((d.total - d.baixado) / d.velocidade) : ', ' + Math.floor(pct(d)) + '%');
const botoesDl = (d) => d.estado === 'instalando' ? '' : `<span class="lin g8" style="flex:none">${['pausado', 'erro'].includes(d.estado) ? `<button class="bt" data-jogo="continuar" data-id="${esc(d.id)}">${ic('play!', 14)}${d.estado === 'erro' ? 'Tentar de novo' : 'Continuar'}</button>` : `<button class="bt" data-jogo="pausar" data-id="${esc(d.id)}">${ic('pause!', 14)}Pausar</button>`}${d.atualizacao ? '' : `<button class="bt q" aria-label="Cancelar download" title="Cancelar download" data-jogo="cancelar" data-id="${esc(d.id)}">${ic('x', 16)}</button>`}</span>`;
function telaDownloads() {
  const l = descendo();
  if (!l.length) return `<div class="pag passa"><div class="topo"><h1 class="t">Downloads</h1></div><div class="vazio">${ic('download-simple', 44)}<h2>Nada baixando</h2><button class="bt" data-ir="biblioteca" style="margin-top:8px">Abrir biblioteca</button></div></div>`;
  const [d, ...resto] = l, j = Bib.por[d.id], n = (v, r) => `<span class="col"><span class="num">${v}</span><span class="ap">${r}</span></span>`, t = numerosDl(d);
  return `<div class="pag"><div class="topo"><h1 class="t">Downloads</h1></div><div class="rola"><div class="col g30"><div class="larga" style="border-radius:26px;min-height:250px">${img(j.larga)}<div style="position:absolute;inset:0;background:linear-gradient(90deg,color-mix(in srgb,var(--lav) 94%,transparent),color-mix(in srgb,var(--lav) 62%,transparent) 60%,color-mix(in srgb,var(--lav) 25%,transparent))"></div>
    <div class="col g16" style="position:relative;padding:28px 30px"><div class="lin" style="justify-content:space-between"><div class="col" style="gap:6px"><span class="fr" style="font-weight:600">${d.atualizacao ? 'Atualização' : 'Instalação'}, ${j.loja}</span><h1 style="font-size:40px">${esc(j.nome)}</h1></div>${d.nosso ? botoesDl(d) : `<button class="bt" data-jogo="downloads" ${Bib.ocupado.downloads ? 'disabled' : ''}>${ic('arrow-square-out', 16)}${Bib.ocupado.downloads ? 'Abrindo a Steam…' : 'Pausar ou cancelar na Steam'}</button>`}</div>
    ${d.estado === 'erro' ? '' : `<div class="lin" style="gap:44px">${d.ativo && d.total && d.estado !== 'instalando' ? n(t.falta, 'Tempo que falta') + n(t.vel, 'Velocidade') : n(t.falta, 'Agora')}${d.total ? n(t.baixado, d.estimado ? 'Baixado, mais ou menos' : 'Baixado') : ''}</div>`}${d.estado === 'erro' ? `<b role="alert">${esc(d.erro)}</b>` : ''}<span class="barra g ${d.ativo && !d.total || d.estado === 'instalando' ? 'indo' : ''}"><i style="width:${pct(d)}%"></i></span></div></div>
    ${resto.length ? `<section class="col g12"><h2>Na fila</h2><div class="lista">${resto.map((x) => { const y = Bib.por[x.id]; return `<div class="li" data-k="${esc(y.id)}"><button class="lin cresce" data-abre="${esc(y.id)}" style="flex-wrap:nowrap;gap:16px">${img(y.capa)}<span class="cresce"><b>${esc(y.nome)}</b><span class="ap" style="display:block">${esc(textoDl(x))}</span></span></button>${x.nosso ? botoesDl(x) : ''}</div>`; }).join('')}</div></section>` : ''}</div></div></div>`;
}
const numerosDl = (d) => ({ falta: d.estado === 'instalando' ? 'Instalando' : d.estado === 'erro' ? 'Parou' : !d.total ? 'Preparando' : !d.ativo ? 'Pausado' : falta((d.total - d.baixado) / d.velocidade) || 'Calculando', vel: d.ativo && d.velocidade ? (d.velocidade / 1048576).toFixed(d.velocidade < 10485760 ? 1 : 0).replace('.', ',') + ' MB/s' : '0 MB/s', baixado: d.total ? (tamanho(d.baixado) || '0 MB') + ' de ' + tamanho(d.total) : 'Nada ainda' });

const ajusteLojas = () => {
  const s = Bib.steam, todas = [{ chave: 'steam', nome: 'Steam', ...s, total: Bib.todos.filter((j) => j.loja === 'Steam').length, falta: s.instalada ? 'Só os instalados aparecem' : 'Não achei a Steam neste PC' }, ...Bib.lojas];
  return `<div class="card">${todas.map((l) => { const o = (a) => Bib.ocupado[a + l.chave], bt = (a, n, indo, p) => `<button class="bt ${p}" data-jogo="${a}" data-id="${l.chave}" aria-label="${n} ${l.nome}" ${o(a) ? 'disabled' : ''}>${o(a) ? indo : n}</button>`;
    if (l.programa) return linha(l.nome, l.total + (l.total === 1 ? ' jogo, visto' : ' jogos, vistos') + ' neste PC', '');
    return linha(l.nome + (l.conta ? ', ' + esc(l.conta) : ''), l.entrar ? 'Pediu para entrar de novo' : l.conectada ? l.total + (l.total === 1 ? ' jogo' : ' jogos') + ', conferido ' + (quando(l.quando) || 'agora') : l.falta || '',
      `<span class="lin g8">${l.conectada && !l.entrar ? bt('atualizar', 'Atualizar', 'Atualizando…', '') : bt('conectar', l.entrar ? 'Entrar' : 'Conectar', 'Conectando…', 'p')}${l.conectada ? `<button class="bt" data-acao="desconectar" data-id="${l.chave}" data-nome="${l.nome}" aria-label="Desconectar ${l.nome}">Desconectar</button>` : ''}</span>`); }).join('')}</div>
    ${todas.every((l) => l.conectada || l.programa) ? '' : '<span class="ap">Você entra na página oficial da loja. O Covil não vê a sua senha.</span>'}
    <div class="card">${chave('jogos', 'Atualizar os jogos sozinho', '')}${chave('gratis', 'Avisar jogo grátis', '')}${Bib.loja.tem ? chave('precos', 'Avisar bom preço', '') : ''}${Bib.gratis.epic || Bib.loja.tem ? linha('Comprar e resgatar', '', segs('resgatar', [['perguntar', 'Perguntar'], ['navegador', 'No navegador'], ['app', 'No app']])) : ''}</div>`;
};

// ---------- cor e arte do fundo ----------
function arteDaVez() { if (E.tela === 'produto') { const p = Bib.produto; return p.larga ? { id: 'loja:' + p.id, larga: p.larga } : null; } const j = E.tela === 'jogo' ? Bib.por[Bib.jogo] : Bib.por[Bib.foco] || recentes()[0]; return j || null; }
function corDaArte(j, fn) {
  const src = j.larga || j.capa; if (!src) return; if (Bib.cores[src]) return fn(Bib.cores[src]);
  const i = new Image(); i.crossOrigin = 'anonymous';
  i.onload = () => { try { const c = document.createElement('canvas'); c.width = c.height = 24; const x = c.getContext('2d', { willReadFrequently: true }); x.drawImage(i, 0, 0, 24, 24); fn(Bib.cores[src] = fundoDaArte(x.getImageData(0, 0, 24, 24).data)); } catch (e) { /* sem cor: fica a atual */ } };
  i.src = src;
}

// ---------- listas ----------
function gravarListas() { mandar('listas', Bib.listas); }
// Num jogo que está em duas lojas, a marca vale para as duas versões
function trocarMarca(l, j) { const ids = idsDe(j), tinha = ids.some((i) => l.includes(i)); if (tinha) for (const i of ids) { const p = l.indexOf(i); if (p >= 0) l.splice(p, 1); } else l.push(j.id); return !tinha; }
const marcado = (l, j) => idsDe(j).some((i) => l.includes(i));
function alternar(lista, j) { const pos = trocarMarca(Bib.listas[lista], j); gravarListas(); desenhar(); return pos; }

function itensDoJogo(j) {
  const L = Bib.listas, fav = marcado(L.favoritos, j), esc2 = marcado(L.escondidos, j), rod = Bib.rodando === j.id, it = [];
  it.push(rod ? ['stop!', 'Parar', () => pedir('parar', j.id)] : j.instalado ? ['play!', 'Jogar', () => pedir('jogar', j.id)] : ['download-simple', 'Instalar', () => pedir('instalar', j.id)]);
  if (E.tela !== 'jogo') it.push(['game-controller', 'Abrir página', () => abrirJogo(j.id)]);
  it.push([fav ? 'heart!' : 'heart', fav ? 'Tirar dos favoritos' : 'Pôr nos favoritos', () => alternar('favoritos', j)]);
  it.push(['folders', 'Pôr em coleção', () => caixaColecoes(j)]);
  it.push(['eye-slash', esc2 ? 'Mostrar na biblioteca' : 'Esconder', () => { const foi = alternar('escondidos', j); aviso(foi ? j.nome + ' foi escondido' : j.nome + ' voltou para a biblioteca', 'Desfazer', () => alternar('escondidos', j)); }]);
  for (const i of j.outras || []) { const o = Bib.por[i]; if (o) it.push(['storefront', 'Usar a versão ' + (['Prime', 'Xbox'].includes(o.loja) ? 'do ' : 'da ') + o.loja, () => usarVersao(o)]); }
  if (Bib.loja.tem && !j.console) it.push(['storefront', 'Ver na Loja', () => pedir('ver-na-loja', j.id)]);
  if (j.instalado && !j.console && !rod) it.push(['arrow-square-out', j.com ? 'Abrir com: ' + (j.com.length > 20 ? j.com.slice(0, 19) + '…' : j.com) : 'Abrir com…', () => abrirCom(j)]);
  if (j.instalado) it.push(['folder', 'Abrir pasta do jogo', () => pedir('pasta', j.id)]);
  if (j.instalado && j.loja === 'Steam' && !rod) it.push(['shield-check', 'Verificar arquivos', () => pedir('verificar', j.id)]);
  if (avulso(j)) it.push(['pencil-simple', 'Mudar o nome', () => renomearAvulso(j)], ['x', 'Tirar da biblioteca', () => tirarAvulso(j)]);
  else if (j.instalado && !j.console) it.push(['trash', 'Desinstalar', () => pedir('desinstalar', j.id)]);
  return it;
}
function caixaColecoes(j) {
  const des = () => caixa('Coleções de ' + esc(j.nome), `<div class="col" style="overflow-y:auto">${Bib.listas.colecoes.map((c) => `<button class="linha" role="switch" aria-checked="${marcado(c.jogos, j)}" data-poe="${esc(c.id)}" style="min-height:48px"><span><b>${esc(c.nome)}</b></span><span class="chave ${marcado(c.jogos, j) ? 'on' : ''}"></span></button>`).join('') || '<p class="fr" style="padding:4px 14px 10px">Você ainda não tem coleções.</p>'}</div><div><button class="bt" id="cria">${ic('plus', 16)}Nova coleção</button></div>`, (r) => {
    r.querySelectorAll('[data-poe]').forEach((b) => { b.onclick = () => { const c = Bib.listas.colecoes.find((x) => x.id === b.dataset.poe); trocarMarca(c.jogos, j); gravarListas(); desenhar(); des(); }; });
    r.querySelector('#cria').onclick = () => nomeColecao(null, j.id);
  });
  des();
}
// Pergunta curta antes do que não dá para desfazer
function certeira(titulo, texto, botaoSim, sim, botaoNao) {
  caixa(esc(titulo), `<p class="fr">${esc(texto)}</p><div class="lin" style="justify-content:flex-end"><button class="bt" data-acao="fechar-cima">${esc(botaoNao || 'Cancelar')}</button><button class="bt p" id="ok">${esc(botaoSim)}</button></div>`, (r) => { const b = r.querySelector('#ok'); b.onclick = () => { fecharCima(); sim(); }; b.focus(); });
}
function caixaInstalar(j) {
  Bib.info = { id: j.id, medindo: true }; pedir('info', j.id); pintarInstalar();
}
const osso = (l) => `<span class="osso" style="width:${l}px"></span>`; // o lugar de um número que ainda vem
function pintarInstalar() {
  const i = Bib.info, j = Bib.por[i.id], cabe = !i.tamanho || !i.livre || i.livre > (i.precisa || i.tamanho), num = (n, r, l = 0) => `<span class="col" style="gap:3px;min-width:${l}px"><span class="num" style="font-size:24px">${n}</span><span class="ap">${r}</span></span>`;
  caixa('Instalar ' + esc(j.nome), `<div class="lin" style="gap:20px;flex-wrap:nowrap;align-items:stretch">${img(j.capa) ? `<span class="capa instala" data-voa>${img(j.capa)}</span>` : ''}<div class="col cresce" style="gap:16px;min-width:0;justify-content:center">
    ${i.erro ? `<p role="alert">${esc(i.erro)}</p>` : `<div class="lin" style="gap:34px">${num(i.tamanho ? `<span class="chega">${tamanho(i.tamanho)}</span>` : osso(96), i.tamanho ? 'Download' : `<span class="lin g8" role="status"><i class="roda"></i>Vendo o tamanho</span>`, 128)}${num(i.livre ? tamanho(i.livre) : osso(84), 'Livre no disco')}</div>`}
    <div class="lin" style="flex-wrap:nowrap"><span class="cresce corta" title="${esc(i.pasta)}">${i.pasta ? esc(i.pasta) : osso(150)}</span><button class="bt" id="pasta">${ic('folder', 16)}Mudar pasta</button></div>
    ${cabe ? '' : '<p role="alert">Falta espaço neste disco. São precisos ' + tamanho(i.precisa || i.tamanho) + ' livres para instalar.</p>'}</div></div>
    <div class="lin" style="justify-content:flex-end">${i.erro ? '<button class="bt p" id="ok">Tentar de novo</button>' : `<button class="bt p" id="ok" ${i.pasta && cabe ? '' : 'disabled'}>${ic('download-simple', 16)}Instalar</button>`}</div>`, (r) => {
    r.querySelector('#pasta').onclick = () => mandar('jogo', { acao: 'escolher-pasta', id: j.id });
    r.querySelector('#ok').onclick = () => { if (i.erro) return caixaInstalar(j); voar(r.querySelector('[data-voa]')); fecharCima(); pedir('instalar', j.id, true); aviso(j.nome + ' entrou nos downloads', 'Ver', () => ir('downloads'), 'downloads'); };
  });
}
// A capa voa até Downloads, no menu: mostra para onde o jogo foi
function voar(de) {
  const ate = $('#abas [data-ir=downloads]'); if (!de || !ate || !ate.offsetWidth || matchMedia('(prefers-reduced-motion: reduce)').matches) return;
  const a = de.getBoundingClientRect(), b = ate.getBoundingClientRect(), c = de.cloneNode(true); c.removeAttribute('data-voa'); c.className = 'capa voando'; c.style.cssText = `left:${a.left}px;top:${a.top}px;width:${a.width}px;height:${a.height}px`; $('#app').appendChild(c);
  const x = b.left + b.width / 2 - a.left - a.width / 2, y = b.top + b.height / 2 - a.top - a.height / 2;
  c.animate([{ transform: 'none', opacity: 1 }, { transform: `translate(${x * .45}px,${y * .45 - 60}px) scale(.6)`, opacity: 1, offset: .5 }, { transform: `translate(${x}px,${y}px) scale(.12)`, opacity: .3 }], { duration: 620, easing: 'cubic-bezier(.4,0,.3,1)' }).onfinish = () => { c.remove(); ate.animate([{ transform: 'scale(1)' }, { transform: 'scale(1.22)' }, { transform: 'scale(1)' }], { duration: 300, easing: 'ease-out' }); };
}
// Olhou um jogo que não tem: o tamanho já vai sendo perguntado, para a janela de instalar abrir pronta
const antecipados = new Set(); function antecipar(id) { const j = Bib.por[id]; if (!j || !j.direta || j.instalado || antecipados.has(id) || baixandoDe(id)) return; antecipados.add(id); mandar('jogo', { acao: 'info-antes', id }); }
function nomeColecao(c, comJogo) {
  caixa(c ? 'Mudar o nome' : 'Nova coleção', `<label class="campo" style="height:48px"><input id="nome" maxlength="60" value="${c ? esc(c.nome) : ''}" placeholder="Para jogar no sofá" aria-label="Nome da coleção" autocomplete="off"></label><div class="lin" style="justify-content:flex-end"><button class="bt p" id="ok">${c ? 'Guardar' : 'Criar'}</button></div>`, (r) => {
    const n = r.querySelector('#nome'), ok = () => { const v = n.value.trim(); if (!v) return n.focus(); if (c) c.nome = v; else { const novo = { id: 'c' + Date.now().toString(36), nome: v, jogos: comJogo ? [comJogo] : [] }; Bib.listas.colecoes.push(novo); if (!comJogo) Bib.f = { ...Bib.f, filtro: 'todos', colecao: novo.id }; } gravarListas(); fecharCima(); desenhar(); };
    r.querySelector('#ok').onclick = ok; n.onkeydown = (e) => { if (e.key === 'Enter') { e.preventDefault(); ok(); } }; n.focus(); n.select();
  });
}
function itensDaColecao(c) {
  return [['pencil-simple', 'Mudar o nome', () => nomeColecao(c)], ['trash', 'Apagar coleção', () => { const i = Bib.listas.colecoes.indexOf(c); Bib.listas.colecoes.splice(i, 1); if (Bib.f.colecao === c.id) Bib.f.colecao = ''; gravarListas(); desenhar(); aviso(c.nome + ' foi apagada. Os jogos continuam na biblioteca.', 'Desfazer', () => { Bib.listas.colecoes.splice(i, 0, c); gravarListas(); desenhar(); }); }]];
}
function abrirJogo(id) { antecipar(id); pedir('arte', id); mandar('jogo', { acao: 'sobre', id }); ir('jogo', '', id); }

// Bib.jogos: um por jogo, para mostrar. Bib.todos: cada versão. Bib.por acha qualquer uma pelo número.
function receberJogos(l) {
  Bib.todos = l; Bib.jogos = juntar(l, Bib.listas.versoes); Bib.por = Object.fromEntries(l.map((j) => [j.id, j]));
  for (const j of Bib.jogos) if (j.outras) for (const i of idsDe(j)) Bib.por[i] = { ...Bib.por[i], outras: idsDe(j).filter((x) => x !== i) };
}
function usarVersao(o) {
  Bib.listas.versoes[chaveDoNome(o.nome)] = o.id; gravarListas(); receberJogos(Bib.todos); pedir('arte', o.id);
  if (E.tela === 'jogo') Bib.jogo = o.id; else if (E.tela === 'inicio') Bib.foco = o.id; desenhar();
}

// ---------- loja ----------
const SELOS = { minimo: 'Menor preço da história', otimo: 'Ótimo preço', bom: 'Bom preço', esperar: 'Vale esperar' };
const LISTAS = { breve: 'Em breve', ofertas: 'Ofertas', novidades: 'Novidades', vendidos: 'Mais vendidos', minimo: 'Menor preço da história', 'preco:20': 'Até R$ 20', 'preco:50': 'Até R$ 50', 'preco:100': 'Até R$ 100' };
const ORDENS_LOJA = { '': 'Mais procurados', gosto: 'Combina com você', barato: 'Menor preço', desconto: 'Maior desconto', nota: 'Mais bem avaliados', novos: 'Mais recentes', nome: 'Nome' };
const ORDENS_DESEJOS = { '': 'Adicionados por último', barato: 'Menor preço', desconto: 'Maior desconto', nome: 'Nome' };
const nomeDaLista = (c) => LISTAS[c] || (c.startsWith('estudio:') ? c.slice(8) : '') || ((Bib.loja.estilos || []).find((e) => 'estilo:' + e.id === c) || {}).nome || 'Loja';
const precoDe = (o) => o.semPreco ? `<small>${o.breve ? 'Ainda não lançou' : 'Sem preço no Brasil'}</small>` : `<span class="preco">${o.corte > 0 ? `<i>-${o.corte}%</i>` : ''}<b>${reais(o.preco)}</b>${o.corte > 0 && o.normal ? `<s>${reais(o.normal)}</s>` : ''}</span>`;
const dataCurta = (s) => new Date(s * 1000).toLocaleDateString('pt-BR', { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' }).replace(/ de /g, ' ').replace('.', '');
const foto = (o) => `<span class="foto"><span class="semcapa">${img(o.imagem) ? '' : esc(o.nome)}</span>${img(o.imagem, true)}${o.breve ? `<span class="faixa">${o.sai ? 'Sai ' + dataCurta(o.sai) : 'Sem data'}</span>` : o.tenho ? '<span class="faixa">Já é seu</span>' : o.selo === 'minimo' ? '<span class="faixa">Menor da história</span>' : ''}</span>`;
const cartaoLoja = (o) => `<button class="cartao" data-k="${esc(o.id)}" data-produto="${esc(o.id)}">${foto(o)}<span class="corpo"><b class="nome corta" data-dado>${esc(o.nome)}</b><small class="corta" data-dado>${esc((o.estilos || []).join(', '))}</small><span class="pe">${precoDe(o)}${o.semPreco ? '' : `<small>${esc(o.loja)}</small>`}</span></span></button>`;
const quadro = (o, grande) => `<button class="quadro ${grande ? 'grande' : ''}" data-k="${esc(o.id)}" data-produto="${esc(o.id)}"><span class="semcapa">${img(o.larga || o.imagem) ? '' : esc(o.nome)}</span>${img(o.larga || o.imagem)}<span class="txt"><b data-dado class="${grande ? '' : 'corta'}">${esc(o.nome)}</b>${grande && o.porque ? `<span class="pq">${esc(o.porque)}</span>` : ''}${precoDe(o)}</span></button>`;
const posto = (o, i) => `<button class="posto" data-k="${esc(o.id)}" data-produto="${esc(o.id)}"><span class="n">${i + 1}</span>${img(o.imagem, true) || '<span class="vaga"></span>'}<span class="col"><b class="corta" data-dado>${esc(o.nome)}</b><small class="corta">${esc(o.loja)}</small></span>${precoDe(o)}</button>`;
// Fileira de lado: rola com as setas, com a roda do mouse na horizontal ou com o Tab
const fileira = (k, titulo, itens, extra = '') => `<section class="col g12" data-k="${esc(k)}"><div class="titulo"><h2>${titulo}</h2><span class="fim">${extra}<button class="seta" data-trilho="${esc(k)}" data-para="-1" aria-label="Anteriores">${ic('arrow-left', 15)}</button><button class="seta" data-trilho="${esc(k)}" data-para="1" aria-label="Próximos">${ic('arrow-right', 15)}</button></span></div><div class="trilho" data-fila="${esc(k)}">${itens.map(cartaoLoja).join('')}</div></section>`;
const vazioLoja = (t, bt = '') => `<div class="vazio" style="padding-top:70px"><h2>${t}</h2>${bt}</div>`;

function telaDestaques(L) {
  const D = L.destaque || [], par = L.parecidos || [], p = par.find((x) => x.jogo === Bib.parecido) || par[0], q = (L.desejos || []).filter((o) => !o.semPreco && o.corte > 0);
  return (D.length >= 5 ? `<section class="bento" data-k="topo">${D.slice(0, 5).map((o, i) => quadro(o, !i)).join('')}</section>` : D.length ? `<section class="grelha" data-k="topo">${D.map(cartaoLoja).join('')}</section>` : '')
    + ((L.sugeridos || []).length ? fileira('sug', 'Escolhidos para você', L.sugeridos, `<button class="bt mini" data-acao="outras-sugestoes" ${Bib.trocando ? 'disabled' : ''}>${ic('shuffle', 14)}${Bib.trocando ? 'Trocando…' : 'Trocar'}</button>`) : '')
    + (p ? fileira('par:' + p.jogo, `Porque você jogou <span data-dado>${esc(p.jogo)}</span>`, p.itens, par.length > 1 ? `<span class="segs">${par.map((x) => `<button class="corta ${x === p ? 'ativa' : ''}" style="max-width:190px" aria-pressed="${x === p}" data-parecido="${esc(x.jogo)}" data-dado>${esc(x.jogo)}</button>`).join('')}</span>` : '') : '')
    + (q.length ? fileira('desejos', 'Da sua lista, em promoção', q, '<button class="bt mini" data-vista="desejos">Ver lista</button>') : '')
    + ((L.dlcs || []).length >= 3 ? fileira('dlcs', 'DLCs dos seus jogos, em promoção', L.dlcs) : '')
    + ((L.filas || []).length ? `<section class="filas" data-k="filas">${L.filas.map((f) => `<div class="card fila" data-k="${f.chave}"><div class="titulo"><h2>${esc(f.nome)}</h2><span class="fim"><button class="bt mini" data-vista="${f.chave}" aria-label="Ver mais em ${esc(f.nome)}">Ver mais</button></span></div>${f.itens.map(posto).join('')}</div>`).join('')}</section>` : '')
    + ((L.estilos || []).length ? `<section class="col g12" data-k="estilos"><div class="titulo"><h2>Estilos</h2></div><div class="estilos">${L.estilos.map((e) => `<button data-k="e${e.id}" data-vista="estilo:${e.id}">${img(e.imagem, true)}<b data-dado>${esc(e.nome)}</b></button>`).join('')}</div></section>` : '');
}
const barraDaLista = (titulo, total, ordem, promo, soPromo) => `<div class="titulo"><h2>${esc(titulo)}</h2><span class="ap">${total === 1 ? '1 jogo' : total + ' jogos'}</span><span class="fim">${soPromo ? '' : `<button class="pil ${promo ? 'ativa' : ''}" data-acao="so-promo" aria-pressed="${!!promo}">Só em promoção</button>`}<button class="bt" data-menu="ordem-loja">${ic('sort-ascending', 16)}${ordem}</button></span></div>`;
function telaLista(l) {
  const est = l.chave.startsWith('estudio:'), volta = est ? `<div><button class="bt solto" data-acao="voltar">${ic('caret-left', 15)}Voltar</button></div>` : '';
  if (!l.itens) return volta + '<div class="espera ap">Buscando…</div>';
  return volta + barraDaLista(nomeDaLista(l.chave), l.total, l.chave === 'breve' && !l.ordem ? 'Lançam primeiro' : ORDENS_LOJA[l.ordem], l.promo, ['ofertas', 'minimo', 'breve'].includes(l.chave)) + (l.itens.length ? `<div class="grelha">${l.itens.map(cartaoLoja).join('')}</div>${l.total > l.itens.length ? `<div class="lin" style="justify-content:center"><button class="bt" data-acao="mais-da-lista" ${l.pedindo ? 'disabled' : ''}>${l.pedindo ? 'Buscando…' : 'Mostrar mais'}</button></div>` : ''}` : vazioLoja(est && !l.promo ? 'Nenhum jogo à venda no Brasil' : 'Nada em promoção aqui agora'));
}
function telaDesejos(L) {
  const F = Bib.ordemDesejos, todos = L.desejos || [], preco = (o) => o.semPreco ? 1e9 : o.preco;
  if (!todos.length) return `<div class="vazio" style="padding-top:70px">${ic('heart', 44)}<h2>Sua lista está vazia</h2><p>${Bib.steam.conectada ? 'Abra um jogo na Loja e clique em Pôr nos desejos.' : 'Conecte a Steam para trazer a sua lista, ou ponha jogos por aqui.'}</p>${Bib.steam.conectada ? '' : `<button class="bt p" data-ir="ajustes" data-parte="Lojas" style="margin-top:8px">Conectar a Steam</button>`}</div>`;
  const l = todos.filter((o) => !F.promo || o.corte > 0); if (F.ordem) l.sort({ barato: (a, b) => preco(a) - preco(b), desconto: (a, b) => b.corte - a.corte || preco(a) - preco(b), nome: (a, b) => a.nome.localeCompare(b.nome, 'pt-BR') }[F.ordem]);
  const sub = (o) => o.semPreco ? '' : o.alvo && o.preco <= o.alvo ? '<span class="bom">Chegou no seu preço</span>' : o.selo === 'minimo' && o.corte ? '<span class="bom">Menor da história</span>' : o.corte > 0 ? SELOS[o.selo] || '' : '';
  return barraDaLista('Lista de desejos', l.length, ORDENS_DESEJOS[F.ordem], F.promo) + (l.length ? `<div class="lista">${l.map((o) => `<div class="desejo" data-k="${esc(o.id)}"><button class="abre" data-produto="${esc(o.id)}"><span class="foto"><span class="semcapa">${img(o.imagem) ? '' : esc(o.nome)}</span>${img(o.imagem, true)}</span><span class="col cresce"><b class="nome corta" data-dado>${esc(o.nome)}</b><small class="corta">${[o.semPreco ? '' : 'Na ' + esc(o.loja), sub(o)].filter(Boolean).join(', ')}</small></span>${precoDe(o)}</button><button class="bt" data-alvo="${esc(o.id)}" aria-label="Avisar o preço de ${esc(o.nome)}">${ic('tag', 15)}${o.alvo ? 'Até ' + reais(o.alvo) : 'Avisar'}</button><button class="bt q" data-tira="${esc(o.id)}" aria-label="Tirar ${esc(o.nome)} da lista">${ic('x', 14)}</button></div>`).join('')}</div>` : vazioLoja('Nenhum em promoção agora'));
}
function telaLoja() {
  const L = Bib.loja, B = Bib.busca, v = Bib.vista, n = (L.desejos || []).length, outra = /^(estilo|preco):/.test(v), chip = (k, t, ct) => `<button class="pil ${v === k && !B.q ? 'ativa' : ''}" data-vista="${k}" ${v === k && !B.q ? 'aria-current="page"' : ''}>${t}${ct ? `<span class="ct">${ct}</span>` : ''}</button>`;
  const corpo = B.q ? (!B.itens ? '' : B.itens.length ? `<div class="grelha">${B.itens.map(cartaoLoja).join('')}</div>` : B.procurando ? '<div class="espera ap">Buscando…</div>' : B.falhou ? vazioLoja('Sem internet agora', '<button class="bt" data-acao="buscar-de-novo" style="margin-top:8px">Tentar de novo</button>') : vazioLoja('Não achei esse jogo', '<button class="bt" data-acao="limpar-loja" style="margin-top:8px">Voltar à Loja</button>')) : v === 'destaques' ? telaDestaques(L) : v === 'desejos' ? telaDesejos(L) : telaLista(Bib.lista);
  return `<div class="pag"><div class="topo"><h1 class="t">Loja</h1><label class="campo" style="width:min(340px,34vw)">${ic('magnifying-glass', 16)}<input id="buscaloja" value="${esc(B.q)}" placeholder="Buscar um jogo" aria-label="Buscar um jogo na loja" autocomplete="off" spellcheck="false"></label></div>
    <div class="chips">${chip('destaques', 'Destaques')}${chip('ofertas', 'Ofertas')}${chip('novidades', 'Novidades')}${chip('vendidos', 'Mais vendidos')}${chip('breve', 'Em breve')}${chip('desejos', 'Lista de desejos', n)}<button class="pil ${outra && !B.q ? 'ativa' : ''}" data-menu="estilos">${outra ? esc(nomeDaLista(v)) : 'Estilos e preços'}${ic('sort-ascending', 14)}</button></div>
    <div class="rola loja"><div class="col">${corpo}<button class="ap fonte-dados" data-acao="fonte-precos">Preços do IsThereAnyDeal.com${L.quando ? ', de ' + quando(L.quando) : ''}</button></div></div></div>`;
}
const pedirLista = () => { const l = Bib.lista; mandar('jogo', { acao: 'loja-lista', id: l.chave, ordem: l.ordem, promo: l.promo, n: l.n }); };
function verNaLoja(v) {
  guardarLugar(); const c = $('#buscaloja'); if (c) c.value = ''; Bib.busca = { q: '', itens: null }; Bib.vista = v;
  if (v !== 'destaques' && v !== 'desejos' && Bib.lista.chave !== v) { Bib.lista = { chave: v, ordem: '', promo: false, n: 48, total: 0, itens: null }; lugar['loja' + v] = 0; pedirLista(); } desenhar();
}
function mudarLista(f) { const l = $('.rola'); if (Bib.vista === 'desejos') { Object.assign(Bib.ordemDesejos, f); try { localStorage.setItem('desejos', JSON.stringify(Bib.ordemDesejos)); } catch { } } else { Object.assign(Bib.lista, f, { n: 48 }); pedirLista(); } if (l) l.scrollTop = 0; desenhar(); }
function andarTrilho(k, para) { const t = $(`[data-fila="${CSS.escape(k)}"]`); if (t) t.scrollBy({ left: para * (t.clientWidth + 16), behavior: 'smooth' }); }
function setasDosTrilhos(so) { for (const t of so ? [so] : document.querySelectorAll('#pag .trilho')) for (const b of t.parentElement.querySelectorAll('.seta')) { const fim = b.dataset.para === '1' ? t.scrollLeft + t.clientWidth > t.scrollWidth - 8 : t.scrollLeft < 8; if (b.disabled !== fim) b.disabled = fim; b.hidden = t.scrollWidth <= t.clientWidth + 8; } }
let buscaT;
function buscarLoja(q) { if (q.trim() && !Bib.busca.q) guardarLugar(); Bib.busca = { q: q.trim(), itens: q.trim() ? Bib.busca.itens : null, procurando: true }; lugar.loja = 0; const r = $('.rola'); if (r && Bib.busca.q) r.scrollTop = 0; desenhar(); clearTimeout(buscaT); if (Bib.busca.q) buscaT = setTimeout(() => mandar('jogo', { acao: 'loja-busca', id: Bib.busca.q }), 160); }
function acharOferta(id) { const L = Bib.loja; for (const l of [L.desejos, L.destaque, L.sugeridos, L.dlcs, ...(L.parecidos || []).map((s) => s.itens), ...(L.filas || []).map((s) => s.itens), Bib.lista.itens, Bib.busca.itens]) { const o = (l || []).find((x) => x.id === id); if (o) return o; } return null; }
function abrirProduto(id) {
  guardarLugar(); const o = acharOferta(id) || {}, g = Bib.gratis.itens.find((x) => x.produto === id) || {}, antes = Bib.produto, novo = antes.id === id && antes.ofertas ? antes : { id, nome: o.nome || g.nome || (Bib.por[Bib.jogo] || {}).nome || '', tenho: o.tenho, desejo: o.desejo, alvo: o.alvo };
  if (E.tela === 'produto' && antes.id === id) return; Bib.proximo = novo; ir('produto', '', id); mandar('jogo', { acao: 'produto', id });
}
function compra(p) {
  const gr = gratisJa().find((o) => o.produto === p.id && !o.tenho), l = p.ofertas || [], m = l[0], vai = (o) => Bib.ocupado['comprar' + o.loja];
  const quer = p.tenho ? '' : `<button class="bt ${p.desejo ? 'on' : ''}" data-deseja="${esc(p.id)}" aria-pressed="${!!p.desejo}">${ic(p.desejo ? 'heart!' : 'heart', 16)}${p.desejo ? (p.alvo ? 'Quero por ' + reais(p.alvo) : 'Na lista de desejos') : 'Pôr nos desejos'}</button>`;
  const ativa = (o) => !o.ativa || o.ativa.toLowerCase().includes(o.loja.toLowerCase()) ? '' : /drm.?free/i.test(o.ativa) ? 'Baixa direto, sem ativar em loja' : 'Ativa na ' + esc(o.ativa.replace(/ (client|launcher|games launcher)$/i, ''));
  const dica = (o) => [o.cupom ? 'Com o cupom ' + esc(o.cupom) : '', o.ate ? (o.cupom ? 'até ' : 'Até ') + ate(o.ate) : ''].filter(Boolean).join(', ');
  if (!p.ofertas) return '<section class="card a compra"></section>';
  if (p.falhou) return `<section class="card a compra"><h2>Sem internet agora</h2><div><button class="bt" data-jogo="produto" data-id="${esc(p.id)}">Tentar de novo</button></div></section>`;
  if (!m) return `<section class="card a compra"><h2>${p.tenho ? 'Já é seu' : p.breve ? 'Ainda não está à venda' : 'Sem preço no Brasil agora'}</h2>${gr ? `<button class="jogar" data-resgata="${esc(gr.id)}">${ic('gift!')}Resgatar de graça</button>` : ''}${quer}</section>`;
  const cheio = Math.max(m.normal, ...l.map((o) => o.normal)), onde = cheio > p.minimo && p.minimo > 0 ? Math.max(0, Math.min(100, (m.preco - p.minimo) / (cheio - p.minimo) * 100)) : 0;
  return `<section class="card a compra"><h2>${p.tenho ? 'Já é seu' : gr ? 'Grátis na ' + esc(gr.loja) + (gr.ate ? ' até ' + ate(gr.ate) : '') : SELOS[p.selo] || 'Preço'}</h2>
    <div class="grandao">${precoDe(m)}<span class="ap">Na ${esc(m.loja)}${dica(m) ? '. ' + dica(m) : ''}</span>${ativa(m) ? `<span class="ativa-em">${ic('check', 14)}${ativa(m)}</span>` : ''}</div>
    ${gr ? `<button class="jogar" data-resgata="${esc(gr.id)}">${ic('gift!')}Resgatar de graça</button>` : p.tenho ? '' : `<button class="jogar" data-comprar="${esc(m.loja)}" ${vai(m) ? 'disabled' : ''}>${vai(m) ? 'Abrindo…' : (m.preco ? 'Comprar na ' : 'Pegar na ') + esc(m.loja)}</button>`}${quer}
    ${p.minimo > 0 && cheio > p.minimo ? `<div class="termo" aria-hidden="true"><i style="left:${onde.toFixed(1)}%"></i></div><div class="lin termo-l"><span><b>${reais(p.minimo)}</b><small>Menor da história</small></span>${p.minimoAno && p.minimoAno !== p.minimo ? `<span><b>${reais(p.minimoAno)}</b><small>Menor em 1 ano</small></span>` : ''}<span><b>${reais(cheio)}</b><small>Sem desconto</small></span></div>` : ''}
    ${l.length > 1 ? `<div class="col outras"><h2>Outras lojas</h2>${l.slice(1).map((o) => `<div class="linha" data-k="${esc(o.loja)}"><span><b>${esc(o.loja)}</b>${dica(o) || ativa(o) ? `<small>${[ativa(o), dica(o)].filter(Boolean).join('. ')}</small>` : ''}</span>${precoDe({ ...o, normal: 0 })}${p.tenho ? '' : `<button class="bt mini" data-comprar="${esc(o.loja)}" aria-label="Comprar na ${esc(o.loja)}" ${vai(o) ? 'disabled' : ''}>${vai(o) ? 'Abrindo…' : 'Comprar'}</button>`}</div>`).join('')}</div>` : ''}</section>`;
}
// As versões do jogo: as que a Steam vende na página dele e as que têm preço próprio nas outras lojas
function edicoes(p, D) {
  const s = (D && D.ficha && D.ficha.edicoes) || [], o = p.edicoes || [], temSteam = (p.ofertas || []).some((x) => x.loja === 'Steam'); if (s.length < 2 && !o.length) return '';
  return `<section class="card a"><h2>Edições</h2><div class="col">${(s.length > 1 ? s : []).map((x, i) => `<div class="linha" data-k="s${i}"><span><b data-dado>${esc(x.nome)}</b><small>Na Steam</small></span><span class="preco"><b>${reais(x.preco)}</b></span></div>`).join('')}${o.map((x) => `<button class="linha" data-k="${esc(x.id)}" data-produto="${esc(x.id)}"><span><b data-dado>${esc(x.nome)}</b><small>Na ${esc(x.loja)}</small></span><span class="preco"><b>${reais(x.preco)}</b></span></button>`).join('')}</div>${s.length > 1 && temSteam && !p.tenho ? '<div><button class="bt" data-comprar="Steam">Escolher na Steam</button></div>' : ''}</section>`;
}
function telaProduto() {
  const p = Bib.produto, D = Fi.fichas[p.app];
  return `<div class="pag"><div><button class="bt solto" data-acao="voltar">${ic('caret-left', 15)}Voltar</button></div><div class="rola"><div class="titulo-jogo"><h1 style="font-size:${p.nome.length > 40 ? 34 : 44}px">${esc(p.nome)}</h1></div>
    <div class="duas"><div class="col g16">${corpoDaFicha(p.app, p.larga, p.texto)}</div><aside class="col g16">${compra(p)}${edicoes(p, D)}${detalhes(p.app, D, { estilos: p.estilos })}</aside></div></div></div>`;
}
function perguntarOnde(titulo, app, abrir) {
  if (E.aj.resgatar !== 'perguntar') return abrir(E.aj.resgatar);
  let lembra = false;
  caixa(titulo, `<button class="linha" role="switch" aria-checked="false" id="lembra"><span><b>Lembrar minha escolha</b></span><span class="chave"></span></button><div class="lin" style="justify-content:flex-end"><button class="bt" id="noapp">${app}</button><button class="bt p" id="nav">No navegador</button></div>`, (r) => {
    const l = r.querySelector('#lembra'), vai = (onde) => { if (lembra) mudar('resgatar', onde); fecharCima(); abrir(onde); };
    l.onclick = () => { lembra = !lembra; l.setAttribute('aria-checked', lembra); l.querySelector('.chave').classList.toggle('on', lembra); };
    r.querySelector('#noapp').onclick = () => vai('app'); r.querySelector('#nav').onclick = () => vai('navegador'); r.querySelector('#nav').focus();
  });
}
function comprar(loja) {
  const p = Bib.produto, abrir = (onde) => { const k = 'comprar' + loja; if (Bib.ocupado[k]) return; Bib.ocupado[k] = setTimeout(() => solta(k), DEMORA.comprar * 1000); desenhar(); mandar('jogo', { acao: 'comprar', id: p.id, loja, onde }); };
  if (loja === 'Steam' && Bib.loja.steam && p.app) perguntarOnde(((p.ofertas || []).some((o) => o.loja === loja && !o.preco) ? 'Pegar ' : 'Comprar ') + esc(p.nome), 'No app da Steam', abrir); else abrir('navegador');
}
// Muda na tela na hora; o app confirma em seguida
function marcarDesejo(o, quer, alvo) { const L = Bib.loja, d = L.desejos || (L.desejos = []), i = d.findIndex((x) => x.id === o.id); if (!quer) { if (i >= 0) d.splice(i, 1); } else if (i >= 0) d[i].alvo = alvo; else if (o.imagem !== undefined) d.unshift({ ...o, desejo: true, alvo }); }
function tirarDesejo(id) {
  const d = Bib.loja.desejos || [], i = d.findIndex((x) => x.id === id), o = d[i]; if (!o) return; d.splice(i, 1); mandar('jogo', { acao: 'desejo', id, quer: false, alvo: 0 }); desenhar();
  aviso(o.nome + ' saiu da lista', 'Desfazer', () => { Bib.loja.desejos.splice(i, 0, o); mandar('jogo', { acao: 'desejo', id, quer: true, alvo: o.alvo }); desenhar(); });
}
// Direto do botão direito: põe ou tira sem abrir nada
function trocarDesejo(o) {
  if (o.desejo && (Bib.loja.desejos || []).some((x) => x.id === o.id)) return tirarDesejo(o.id);
  const quer = !o.desejo, faz = (q) => { o.desejo = q; o.alvo = 0; if (Bib.produto.id === o.id) { Bib.produto.desejo = q; Bib.produto.alvo = 0; } marcarDesejo(acharOferta(o.id) || o, q, 0); mandar('jogo', { acao: 'desejo', id: o.id, quer: q, alvo: 0 }); desenhar(); };
  faz(quer); aviso(o.nome + (quer ? ' entrou na lista de desejos' : ' saiu da lista'), 'Desfazer', () => faz(!quer));
}
function desejar(id, daLista) {
  const p = daLista || Bib.produto, manda = (quer, alvo) => { p.desejo = quer; p.alvo = alvo; marcarDesejo(acharOferta(id) || p, quer, alvo); mandar('jogo', { acao: 'desejo', id, quer, alvo }); desenhar(); }; if (!p.desejo) manda(true, 0);
  caixa('Na lista de desejos', `<label class="col g8"><span class="fr">Avisar quando custar até</span><span class="campo" style="height:48px"><input id="alvo" inputmode="decimal" value="${p.alvo ? (p.alvo / 100).toFixed(2).replace('.', ',') : ''}" placeholder="${p.minimo ? 'Menor da história, ' + reais(p.minimo) : 'Menor da história'}" aria-label="Avisar quando custar até" autocomplete="off"></span></label><div class="lin" style="justify-content:space-between"><button class="bt" id="tira">Tirar da lista</button><button class="bt p" id="ok">Pronto</button></div>`, (r) => {
    const n = r.querySelector('#alvo'), ok = () => { const a = centavos(n.value); fecharCima(); if (a !== (p.alvo || 0)) manda(true, a); };
    r.querySelector('#ok').onclick = ok; n.onkeydown = (e) => { if (e.key === 'Enter') { e.preventDefault(); ok(); } }; r.querySelector('#tira').onclick = () => { fecharCima(); if (daLista) return tirarDesejo(id); manda(false, 0); aviso(p.nome + ' saiu da lista', 'Desfazer', () => { if (Bib.produto === p) manda(true, 0); else mandar('jogo', { acao: 'desejo', id, quer: true, alvo: 0 }); }); }; n.focus(); n.select();
  });
}

// ---------- jogos grátis ----------
// O relógio manda: o que venceu sai e o que começou entra, mesmo com a tela aberta e sem esperar o app
const gratisJa = () => Bib.gratis.itens.filter((o) => !(o.de && new Date(o.de) > Date.now()) && !(o.ate && new Date(o.ate) <= Date.now()));
let trocaT; function marcarTroca() { clearTimeout(trocaT); const p = Bib.gratis.itens.flatMap((o) => [o.de, o.ate]).filter(Boolean).map((d) => new Date(d) - Date.now()).filter((d) => d > 0).sort((a, b) => a - b)[0]; if (p < 864e5) trocaT = setTimeout(() => { desenhar(); marcarTroca(); }, p + 300); }
function telaGratis() {
  const G = Bib.gratis, topo = '<div class="topo"><h1 class="t">Grátis</h1></div>', agora = gratisJa().sort((a, b) => a.tenho - b.tenho), depois = G.itens.filter((o) => o.de && new Date(o.de) > Date.now());
  if (!agora.length && !depois.length) return `<div class="pag passa ${G.chegou ? '' : 'espera'}">${topo}<div class="vazio">${ic('gift', 44)}<h2>${!G.chegou ? 'Procurando jogos grátis…' : G.falhou ? 'Sem internet agora' : 'Nenhum jogo grátis hoje'}</h2>${G.falhou ? `<button class="bt" data-jogo="resgatar" data-id="conferir" style="margin-top:8px" ${Bib.ocupado.resgatarconferir ? 'disabled' : ''}>${Bib.ocupado.resgatarconferir ? 'Procurando…' : 'Tentar de novo'}</button>` : ''}</div></div>`;
  const naLoja = (o) => o.produto && Bib.loja.tem, cartao = (o) => { const vai = Bib.ocupado['resgatar' + o.id]; return `<div class="oferta" data-k="${esc(o.id)}"><${naLoja(o) ? `button data-produto="${esc(o.produto)}" aria-label="Ver ${esc(o.nome)} na loja"` : 'span'} class="larga"><span class="semcapa">${img(o.imagem) ? '' : esc(o.nome)}</span>${img(o.imagem, true)}</${naLoja(o) ? 'button' : 'span'}><b data-dado>${esc(o.nome)}</b><span class="lin" style="justify-content:space-between;flex-wrap:nowrap"><small>${esc(o.loja)}${o.de && new Date(o.de) > Date.now() ? ', a partir de ' + ate(o.de) : o.ate ? ', até ' + ate(o.ate) : ''}</small>${o.tenho ? '<small>Já é seu</small>' : o.de && new Date(o.de) > Date.now() ? '' : `<button class="bt" data-resgata="${esc(o.id)}" aria-label="Resgatar ${esc(o.nome)}" ${vai ? 'disabled' : ''}>${vai ? 'Abrindo…' : 'Resgatar'}</button>`}</span></div>`; };
  return `<div class="pag">${topo}<div class="rola"><div class="col g30"><div class="ofertas">${agora.map(cartao).join('')}</div>${depois.length ? `<section class="col g12"><h2>Próximos</h2><div class="ofertas">${depois.map(cartao).join('')}</div></section>` : ''}<button class="ap fonte-dados" data-acao="fonte-gratis">Com dados do GamerPower.com</button></div></div></div>`;
}
function resgatar(id) {
  const o = Bib.gratis.itens.find((x) => x.id === id); if (!o) return;
  const abrir = (onde) => { const k = 'resgatar' + id; if (Bib.ocupado[k]) return; Bib.ocupado[k] = setTimeout(() => solta(k), DEMORA.resgatar * 1000); desenhar(); mandar('jogo', { acao: 'resgatar', id, onde }); };
  if (!o.app || !Bib.gratis.epic) return abrir('navegador');
  perguntarOnde('Resgatar ' + esc(o.nome), 'No app da Epic', abrir);
}

// ---------- mensagens do app ----------
let lojaNoMenu = false, ultimaBib = '', ultimaGratis = '', ultimaLoja = '';
const RECEBE_BIB = {
  ...RECEBE_FICHA, ...RECEBE_AVISOS, ...RECEBE_CLASSICOS,
  biblioteca: (m) => {
    const t = JSON.stringify(m); if (t === ultimaBib) return; ultimaBib = t; // nada mudou: não redesenha
    Bib.chegou = true; Bib.faltam = m.faltam || 0; Bib.lojas = m.lojas || []; Bib.steam = m.steam;
    for (const k of ['favoritos', 'escondidos', 'colecoes']) Bib.listas[k] = m.listas[k] || []; Bib.listas.versoes = m.listas.versoes || {};
    receberJogos(m.jogos);
    desenhar();
  },
  downloads: (m) => { Bib.downloads = m.itens; for (const d of m.itens) if (Bib.ocupado['instalar' + d.id]) solta('instalar' + d.id); desenhar(); },
  rodando: (m) => { if (Bib.rodando === m.id && Bib.abrindo === m.abrindo) return; if (!m.id && Bib.rodando) { solta('parar' + Bib.rodando); solta('parar-forca' + Bib.rodando); } Bib.rodando = m.id; Bib.abrindo = m.abrindo; desenhar(); },
  gratis: (m) => { solta('resgatarconferir'); const t = JSON.stringify(m); if (t === ultimaGratis) return; ultimaGratis = t; Bib.gratis = m; marcarTroca(); desenhar(); },
  loja: (m) => { const t = JSON.stringify(m); if (t === ultimaLoja) return; ultimaLoja = t;
    // as sugestões mudaram sozinhas com a Loja aberta: troca só quando a pessoa sair e voltar, para nada pular na frente dela
    if (Bib.trocando) { Bib.trocando = false; const r = $('.rola'); if (r && E.tela === 'loja') r.scrollTop = 0; } else if (Bib.loja.tem && m.tem && m.rodada !== Bib.loja.rodada && ['loja', 'produto'].includes(E.tela)) { Bib.lojaNova = m; const { destaque, sugeridos, parecidos, rodada } = Bib.loja; m = { ...m, destaque, sugeridos, parecidos, rodada }; } else Bib.lojaNova = null;
    const novos = Bib.loja.quando !== m.quando; Bib.loja = m; if (!m.tem && E.tela === 'loja') E.tela = 'inicio'; if (novos && Bib.lista.chave) pedirLista(); if (['loja', 'produto', 'gratis'].includes(E.tela) || !lojaNoMenu !== !m.tem) desenhar(); lojaNoMenu = m.tem; },
  'loja-lista': (m) => { const l = Bib.lista; if (m.chave !== l.chave || m.ordem !== l.ordem || m.promo !== l.promo) return; l.itens = m.itens; l.total = m.total; l.pedindo = false; if (E.tela === 'loja') desenhar(); },
  'loja-busca': (m) => { if (m.q !== Bib.busca.q) return; Bib.busca = { q: m.q, itens: m.itens, procurando: m.procurando, falhou: m.falhou }; if (E.tela === 'loja') desenhar(); },
  produto: (m) => { solta('produto' + m.id); if (Bib.produto.id === m.id) { Bib.produto = m; desenhar(); } pedirFicha(m.app); },
  sobre: (m) => { Bib.sobre[m.id] = m; if (E.tela === 'jogo') desenhar(); pedirFicha(m.app); },
  saves: (m) => { Bib.saves[m.id] = m; if (E.tela === 'jogo') desenhar(); },
  nuvens: (m) => { for (const k of Object.keys(Bib.ocupado)) if (k.startsWith('nuvem')) solta(k); Bib.nuvens = m; for (const k in Bib.saves) Bib.saves[k].pasta = m.pasta; desenhar(); if (E.tela === 'jogo') mandar('jogo', { acao: 'sobre', id: Bib.jogo }); },
  avisar: (m) => m.leva ? aviso(m.texto, m.parte ? 'Entrar' : 'Ver', () => ir(m.leva, m.parte), m.leva) : aviso(m.texto),
  info: (m) => { solta('info' + m.id); if (!Bib.info || Bib.info.id !== m.id || !$('#pasta')) return; Bib.info = { ...m, tamanho: m.tamanho < 0 ? Bib.info.tamanho : m.tamanho, precisa: m.tamanho < 0 ? Bib.info.precisa : m.precisa, medindo: m.tamanho < 0 ? Bib.info.medindo : m.medindo, erro: m.tamanho < 0 ? Bib.info.erro : m.erro }; pintarInstalar(); },
  fim: (m) => solta(m.acao || ''),
  'nao-fechou': (m) => { solta('parar' + m.id); const j = Bib.por[m.id]; if (j) aviso('O Windows não deixou fechar ' + j.nome, 'Fechar como administrador', () => pedir('parar-forca', m.id)); }
};
