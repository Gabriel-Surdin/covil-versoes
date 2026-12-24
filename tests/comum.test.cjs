const t = require('node:test'), a = require('node:assert/strict');
const { esc, simples, quando, destaque, textoAtualizacao, horas, tamanho, dia, falta, filtrar, fundoDaArte, juntar, ate, reais, centavos } = require('../interface/comum.js');
const agora = new Date(2026, 11, 22, 21, 0);
t('texto de fora não vira HTML', () => a.equal(esc('<b a="1">\'&'), '&lt;b a=&quot;1&quot;&gt;&#39;&amp;'));
t('busca ignora acento e maiúscula', () => a.equal(simples('  Grátis É '), 'gratis e'));
t('quando', () => {
  a.equal(quando(new Date(2026, 11, 22, 20, 59, 40), agora), 'agora');
  a.equal(quando(new Date(2026, 11, 22, 20, 55), agora), 'há 5 min');
  a.equal(quando(new Date(2026, 11, 22, 9, 5), agora), 'hoje, 09:05');
  a.equal(quando(new Date(2026, 11, 21, 22, 10), agora), 'ontem, 22:10');
  a.equal(quando(new Date(2026, 10, 3, 8, 0), agora), '03/11, 08:00');
  a.equal(quando('', agora), ''); a.equal(quando('lixo', agora), '');
});
t('texto legível em cima da cor de destaque', () => {
  a.deepEqual(destaque('#ffffff', 'clara'), ['#1F4FE0', '#fff']);
  a.deepEqual(destaque('#FFFFFF', 'jogo'), ['#fff', '#000']);
  a.equal(destaque('#8FD3FF', 'jogo')[1], '#000'); a.equal(destaque('#401060', 'jogo')[1], '#fff');
});
t('atualização', () => {
  a.equal(textoAtualizacao({ estado: 'pronta', versao: '1.2.3' }, agora), 'A versão 1.2.3 está pronta para instalar.');
  a.match(textoAtualizacao({ estado: 'em-dia', ultima: new Date(2026, 11, 22, 18, 40) }, agora), /hoje, 18:40/);
});

t('horas e tamanho', () => {
  a.equal(horas(0), 'Nunca jogado'); a.equal(horas(35), '35 min'); a.equal(horas(2470), '41 h');
  a.equal(tamanho(88 * 1073741824), '88 GB'); a.equal(tamanho(4.2 * 1073741824), '4,2 GB'); a.equal(tamanho(350 * 1048576), '350 MB'); a.equal(tamanho(0), '');
  a.equal(falta(60), '1 min'); a.equal(falta(540), '9 min'); a.equal(falta(7200), '2 h'); a.equal(falta(Infinity), '');
});
t('última vez', () => {
  const s = (...d) => new Date(...d) / 1000;
  a.equal(dia(s(2026, 11, 22, 1), agora), 'Hoje'); a.equal(dia(s(2026, 11, 21, 23, 59), agora), 'Ontem'); a.equal(dia(s(2026, 11, 20), agora), 'Domingo');
  a.equal(dia(s(2026, 11, 10), agora), '10/12'); a.equal(dia(s(2026, 6, 10), agora), 'Em julho'); a.equal(dia(s(2023, 2, 1), agora), 'Em 2023'); a.equal(dia(0, agora), '');
});
t('filtros da biblioteca', () => {
  const j = [{ id: 'a', nome: 'Órbita', instalado: true, ultima: 5, minutos: 10, tamanho: 9 }, { id: 'b', nome: 'Balão', instalado: false, ultima: 9, minutos: 50, tamanho: 0 }, { id: 'c', nome: 'Casa', instalado: true, ultima: 0, minutos: 0, tamanho: 20 }];
  const L = { favoritos: ['b'], escondidos: ['c'], colecoes: [{ id: 'x', nome: 'Sofá', jogos: ['a', 'c'] }] }, f = (o) => filtrar(j, { filtro: 'todos', texto: '', ordem: 'recentes', colecao: '', ...o }, L).map((x) => x.id).join('');
  a.equal(f({}), 'ba'); a.equal(f({ filtro: 'instalados' }), 'a'); a.equal(f({ filtro: 'favoritos' }), 'b'); a.equal(f({ filtro: 'escondidos' }), 'c'); a.equal(f({ colecao: 'x' }), 'a'); a.equal(f({ texto: 'orb' }), 'a'); a.equal(f({ ordem: 'nome' }), 'ba'); a.equal(f({ ordem: 'horas' }), 'ba');
});
t('cor do fundo sempre escura para o texto branco', () => {
  const px = []; for (let i = 0; i < 400; i++) px.push(255, 200 - i % 30, 40, 255);
  const c = fundoDaArte(px)[1].match(/\d+/g).map(Number); a.ok(Math.max(...c) < 120, c.join());
  a.equal(fundoDaArte([10, 10, 10, 255]).length, 3);
});

t('jogo repetido em duas lojas vira um só', () => {
  const j = (id, nome, loja, instalado, ultima) => ({ id, nome, loja, instalado: !!instalado, ultima: ultima || 0, minutos: 0, tamanho: 0 });
  const l = [j('steam:1', 'Vale: Cinzento™', 'Steam', 0, 9), j('gog:1', 'VALE CINZENTO', 'GOG', 1), j('steam:2', 'Vale Cinzento 2', 'Steam'), j('epic:1', 'Ω', 'Epic'), j('gog:9', 'Ω', 'GOG'), j('steam:5', 'Demo', 'Steam'), j('steam:6', 'Demo', 'Steam')];
  const r = juntar(l, {}); a.equal(r.length, 5); a.equal(r[0].id, 'gog:1'); a.deepEqual(r[0].outras, ['steam:1']);
  a.equal(juntar(l, { valecinzento: 'steam:1' })[0].id, 'steam:1');
  const L = { favoritos: ['steam:1'], escondidos: [], colecoes: [] }; a.deepEqual(filtrar(r, { filtro: 'favoritos', texto: '', ordem: 'nome' }, L).map((x) => x.id), ['gog:1']);
});
t('até quando', () => {
  a.equal(ate(new Date(2026, 11, 22, 23, 0), agora), 'hoje, 23:00'); a.equal(ate(new Date(2026, 11, 23, 13, 0), agora), 'amanhã, 13:00'); a.equal(ate(new Date(2027, 0, 2), agora), '02/01'); a.equal(ate(''), '');
});

t('dinheiro', () => {
  a.equal(reais(123450).replace(/\s/g, ' '), 'R$ 1.234,50'); a.equal(reais(0), 'Grátis');
  a.equal(centavos('49,90'), 4990); a.equal(centavos('R$ 1.200'), 120000); a.equal(centavos('50'), 5000); a.equal(centavos('12.5'), 1250); a.equal(centavos('1.299,99'), 129999); a.equal(centavos(''), 0); a.equal(centavos('abc'), 0); a.equal(centavos('-5'), 500);
});

t('clássicos: ordem por espaço, filtro por console e nunca junta com o jogo de PC', () => {
  const L = { favoritos: [], escondidos: [], colecoes: [] }, f = (o) => ({ filtro: 'todos', texto: '', ordem: 'tamanho', colecao: '', loja: '', ...o });
  const j = [{ id: 'steam:1', nome: 'Beta', loja: 'Steam', instalado: true, tamanho: 5 }, { id: 'steam:2', nome: 'Alfa', loja: 'Steam', instalado: false, tamanho: 0 }, { id: 'classico:ps2-1', nome: 'Beta', loja: 'Clássicos', console: 'PS2', instalado: true, nuvem: true, tamanho: 900 }, { id: 'classico:nes-1', nome: 'Gama', loja: 'Clássicos', console: 'NES', instalado: true, nuvem: false, tamanho: 9 }];
  a.equal(juntar(j, {}).length, 4); a.deepEqual(filtrar(j, f(), L).map((x) => x.id), ['classico:nes-1', 'steam:1', 'classico:ps2-1', 'steam:2']);
  a.deepEqual(filtrar(j, f({ filtro: 'instalados' }), L).map((x) => x.id), ['steam:1']); a.deepEqual(filtrar(j, f({ filtro: 'classicos', console: 'PS2' }), L).map((x) => x.id), ['classico:ps2-1']);
});
