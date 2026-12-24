// Avisos do Início (grátis, preço que chegou, novidade de um jogo), a aba Novidades e os jogos de fora das lojas.
'use strict';
const Av = { noticias: [], news: {}, fora: new Set(), pasta: '', padrao: true };
try { JSON.parse(localStorage.getItem('avisos-fora') || '[]').forEach((x) => Av.fora.add(x)); } catch { }
const chegou = (o) => !o.semPreco && (o.alvo ? o.preco <= o.alvo : o.corte > 0 && o.selo === 'minimo');
function avisosDoInicio() {
  const gr = gratisJa().filter((o) => !o.tenho && !Av.fora.has('g' + o.id)), l = [];
  for (const o of (Bib.loja.desejos || []).filter((x) => chegou(x)).slice(0, 2)) l.push({ k: 'p' + o.id + o.preco, t: o.nome, s: (o.selo === 'minimo' ? 'Menor preço da história: ' : 'Chegou no seu preço: ') + reais(o.preco), i: o.imagem, d: `data-produto="${esc(o.id)}"` });
  if (gr.length) l.push({ k: 'g' + gr.map((o) => o.id).join(), gr: gr.map((o) => 'g' + o.id), t: gr.length === 1 ? gr[0].nome : gr.length + ' jogos para resgatar', s: gr.length === 1 ? 'Grátis na ' + gr[0].loja : 'Grátis agora', i: gr[0].imagem, d: 'data-ir="gratis"' });
  for (const n of Av.noticias) { const j = Bib.por[n.id]; if (j) l.push({ k: 'n' + n.app + n.quando, t: n.titulo, s: j.nome, i: j.capa, d: `data-novidade="${esc(n.id)}"`, alta: true }); }
  return l.filter((x) => !Av.fora.has(x.k)).slice(0, 4);
}
const blocoAvisos = () => { const l = avisosDoInicio(); return l.length ? `<section class="avisos sobre" aria-label="Avisos">${l.map((x) => `<div class="aviso-l" data-k="${esc(x.k)}"><button class="nov" ${x.d}>${img(x.i, true) || `<span class="vaga">${ic('newspaper', 18)}</span>`}<span><b class="corta" data-dado>${esc(x.t)}</b><small class="corta" data-dado>${esc(x.s)}</small></span></button><button class="bt q" data-dispensa="${esc((x.gr || [x.k]).join('|'))}" aria-label="Dispensar ${esc(x.t)}">${ic('x', 13)}</button></div>`).join('')}</section>` : ''; };
function dispensar(k) { k.split('|').forEach((x) => Av.fora.add(x)); try { localStorage.setItem('avisos-fora', JSON.stringify([...Av.fora].slice(-200))); } catch { } desenhar(); }
function abrirNovidade(id) { abrirJogo(id); const n = Av.noticias.find((x) => x.id === id); if (n) { Fi.aba[n.app] = 'novidades'; pedirNovidades(n.app); } desenhar(); }
function pedirNovidades(app) { const N = Av.news[app]; if (N && !N.falhou) return; delete Av.news[app]; mandar('jogo', { acao: 'novidades', id: String(app) }); }
function abaNovidades(app) {
  const N = Av.news[app]; if (!N) return '<span class="ap espera">Buscando as novidades…</span>';
  if (N.falhou) return '<div class="vazio" style="padding-top:40px"><h2>Sem internet agora</h2><button class="bt" data-acao="de-novo-novidades" style="margin-top:8px">Tentar de novo</button></div>';
  if (!N.itens.length) return '<div class="vazio" style="padding-top:40px"><h2>Nenhuma novidade publicada</h2></div>';
  return N.itens.map((x) => { const k = 'n' + x.Quando, ab = Fi.lidas.has(k), longa = x.Texto.length > 330; return `<section class="card a" data-k="${esc(k)}"><div class="col" style="gap:4px"><h2 data-dado>${esc(x.Titulo)}</h2><span class="ap">${x.Patch ? 'Atualização, ' : ''}${dia(x.Quando).toLowerCase()}</span></div>${x.Texto ? `<p class="prosa ${longa && !ab ? 'curta' : ''}" style="white-space:pre-line" data-dado>${esc(x.Texto)}</p>` : ''}<div class="lin g8">${longa ? `<button class="bt" data-ler="${esc(k)}">${ab ? 'Mostrar menos' : 'Ler mais'}</button>` : ''}<button class="bt" data-noticia="${esc(x.Url)}">${ic('arrow-square-out', 15)}Abrir na Steam</button></div></section>`; }).join('');
}

// ---------- jogos de fora das lojas ----------
const avulso = (j) => j.id.startsWith('avulso:');
function caixaAvulso(nome) {
  caixa('Adicionar jogo', `<label class="campo" style="height:48px"><input id="nome" maxlength="80" value="${esc(nome)}" aria-label="Nome do jogo" autocomplete="off" spellcheck="false"></label><p class="ap">Com o nome igual ao da Steam, a capa vem sozinha.</p><div class="lin" style="justify-content:flex-end"><button class="bt p" id="ok">Adicionar</button></div>`, (r) => {
    const n = r.querySelector('#nome'), ok = () => { if (!n.value.trim()) return n.focus(); fecharCima(); mandar('jogo', { acao: 'avulso-por', nome: n.value.trim() }); };
    r.querySelector('#ok').onclick = ok; n.onkeydown = (e) => { if (e.key === 'Enter') { e.preventDefault(); ok(); } }; n.focus(); n.select();
  });
}
function renomearAvulso(j) {
  caixa('Mudar o nome', `<label class="campo" style="height:48px"><input id="nome" maxlength="80" value="${esc(j.nome)}" aria-label="Nome do jogo" autocomplete="off" spellcheck="false"></label><div class="lin" style="justify-content:flex-end"><button class="bt p" id="ok">Guardar</button></div>`, (r) => {
    const n = r.querySelector('#nome'), ok = () => { const v = n.value.trim(); if (!v) return n.focus(); fecharCima(); if (Bib.por[j.id]) Bib.por[j.id].nome = v; j.nome = v; mandar('jogo', { acao: 'avulso-nome', id: j.id, nome: v }); desenhar(); };
    r.querySelector('#ok').onclick = ok; n.onkeydown = (e) => { if (e.key === 'Enter') { e.preventDefault(); ok(); } }; n.focus(); n.select();
  });
}
function tirarAvulso(j) { mandar('jogo', { acao: 'avulso-tirar', id: j.id }); receberJogos(Bib.todos.filter((x) => x.id !== j.id)); if (E.tela === 'jogo') voltar(); else desenhar(); aviso(j.nome + ' saiu da biblioteca. Os arquivos continuam no PC.', 'Desfazer', () => mandar('jogo', { acao: 'avulso-devolver' })); }
const ajusteAvulsos = () => { const n = Bib.todos.filter(avulso).length; return `<div class="card">${linha('Pasta dos jogos de fora das lojas', esc(Av.pasta), `<span class="lin g8"><button class="bt" data-jogo="avulso-pasta-abrir">Abrir</button><button class="bt" data-jogo="avulso-pasta" ${Bib.ocupado['avulso-pasta'] ? 'disabled' : ''}>Mudar</button>${Av.padrao ? '' : '<button class="bt" data-acao="avulso-padrao">Voltar ao padrão</button>'}</span>`)}
  ${linha('Um jogo que está em outro lugar', n ? (n === 1 ? '1 jogo' : n + ' jogos') + ' de fora das lojas na Biblioteca' : '', `<button class="bt" data-jogo="avulso-escolher" ${Bib.ocupado['avulso-escolher'] ? 'disabled' : ''}>${ic('plus', 16)}Adicionar jogo</button>`)}</div>
  <span class="ap">Ponha cada jogo numa pasta só dele, dentro dessa, e ele aparece sozinho na Biblioteca.</span>`; };

const RECEBE_AVISOS = {
  noticias: (m) => { Av.noticias = m.itens; if (E.tela === 'inicio') desenhar(); },
  novidades: (m) => { Av.news[m.app] = m; if (appDaTela() === m.app) desenhar(); },
  avulso: (m) => caixaAvulso(m.nome),
  avulsos: (m) => { Av.pasta = m.pasta; Av.padrao = m.padrao; if (E.tela === 'ajustes') desenhar(); },
  'abrir-produto': (m) => { Bib.proximo = null; abrirProduto(m.id); }
};
