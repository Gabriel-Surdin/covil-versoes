// Usa o Covil como uma pessoa usaria e reclama do que atrapalha: voltar ao ponto, tela piscando, clique perdido,
// botão mudo, coisa cortada ou por cima da outra, texto demais, tela sem função.
// Rodar: node tests/uso.cjs   (precisa do pacote "playwright" ou "playwright-core"; FOTOS=pasta guarda as fotos)
'use strict';
const fs = require('fs'), path = require('path');
let pw; for (const n of ['playwright-core', 'playwright', '/opt/npm-tools/node_modules/playwright', '/opt/node22/lib/node_modules/playwright']) { try { pw = require(n); break; } catch { /* tenta o próximo */ } }
if (!pw) { console.error('Falta o playwright-core'); process.exit(1); }
const PASTA = path.join(__dirname, '..', 'interface'), FOTOS = process.env.FOTOS;
const falhas = []; let certos = 0;
const exige = (ok, oque) => { if (ok) certos++; else { falhas.push(oque); console.log('  FALHOU: ' + oque); } };

// ---- uma biblioteca de mentira, com nomes curtos, enormes e perigosos ----
const NOMES = ['Vale Cinzento', 'Órbita Nove: Edição Definitiva do Vigésimo Aniversário com Todas as Expansões', 'Ω', 'Superlongapalavrasemespaçonenhumparaquebrar', 'Jogo <b>com</b> "marcas"', 'Lâmina do Norte'];
const agora = Math.floor(Date.now() / 1000);
const jogos = (n) => Array.from({ length: n }, (_, i) => ({ id: (i % 4 === 3 ? 'gog:' : 'steam:') + (i + 1), nome: (NOMES[i] || 'Jogo número ' + (i + 1)), loja: i % 4 === 3 ? 'GOG' : 'Steam', direta: i % 4 === 3, instalado: i % 3 !== 2, tamanho: i % 3 !== 2 ? (i + 1) * 9e8 : 0, minutos: i % 5 === 4 ? 0 : (n - i) * 37, ultima: i % 5 === 4 ? 0 : agora - i * 90000, estudio: 'Estúdio', ano: 2024, capa: i === 7 ? 'https://covil.app/arte/quebrada.svg' : `https://covil.app/arte/${i + 1}-capa.svg`, larga: `https://covil.app/arte/${i + 1}-larga.svg` }));
const bib = (n, extra) => ({ tipo: 'biblioteca', jogos: jogos(n), listas: { favoritos: ['steam:2'], escondidos: [], colecoes: [{ id: 'c1', nome: 'Para jogar no sofá', jogos: ['steam:1', 'steam:5'] }] }, steam: { instalada: true, conta: 'Teste', conectada: true, entrar: false, quando: '2026-01-02T10:00:00' }, lojas: [{ chave: 'gog', nome: 'GOG', conectada: true, entrar: false, quando: '2026-01-02T10:00:00', total: 9 }, { chave: 'ea', nome: 'EA', programa: true, conectada: false, total: 1 }], ...extra });
const dl = (baixado) => ({ tipo: 'downloads', itens: [{ id: 'steam:3', ativo: true, baixado, total: 40e9, velocidade: 5e7, atualizacao: false }, { id: 'steam:6', ativo: false, baixado: 0, total: 0, velocidade: 0, atualizacao: false }, { id: 'gog:12', nosso: true, estado: 'pausado', erro: '', ativo: false, baixado: 3e9, total: 9e9, velocidade: 0 }, { id: 'gog:24', nosso: true, estado: 'erro', erro: 'Falta espaço no disco: libere 14 GB ou escolha outra pasta', ativo: false, baixado: 0, total: 9e9, velocidade: 0 }] });
const G = (n, e) => ({ id: 'epic:' + n, nome: ['Bosque Miúdo', NOMES[1], 'Ω', 'Maré Baixa', 'Balão Errante', 'Vento de Bambu'][n], loja: ['Epic', 'Prime', 'Steam'][n % 3], de: null, ate: new Date(Date.now() + n * 864e5 + 36e5).toISOString(), app: n % 3 === 0, tenho: false, produto: n < 2 ? 'p' + n : '', imagem: n === 2 ? 'https://covil.app/arte/quebrada.svg' : `https://covil.app/arte/${n + 30}-larga.svg`, ...e });
const gratis = { tipo: 'gratis', chegou: true, falhou: false, epic: true, itens: [G(0), G(1), G(2), G(3, { tenho: true }), G(4, { ate: null }), G(5, { de: new Date(Date.now() + 4 * 864e5).toISOString() })] };
const P = (n, e) => { const c = [90, 0, 60, 35, 75][n % 5], normal = [19990, 9900, 5999, 100000, 24990][n % 5]; return { id: 'p' + n, app: 1000 + n, nome: NOMES[n % 6] + (n > 5 ? ' ' + n : ''), preco: Math.round(normal * (100 - c) / 100), normal, corte: c, loja: ['Steam', 'Nuuvem', 'Epic'][n % 3], selo: ['minimo', 'esperar', 'bom', 'otimo'][n % 4], tenho: n === 8, desejo: n === 0, alvo: n === 0 ? 1500 : 0, ate: null, estilos: ['Ação', 'Mundo Aberto', 'Boa Trama'].slice(0, n % 4), porque: 'Porque você joga RPG e Mundo Aberto', imagem: n === 3 ? 'https://covil.app/arte/quebrada.svg' : `https://covil.app/arte/${n + 50}-larga.svg`, ...e }; };
const noticias = { tipo: 'noticias', itens: [{ id: 'steam:1', app: 620, titulo: 'Atualização 1.4: novo capítulo, correções e uma lista enorme de melhorias', quando: agora - 90000, patch: true }, { id: 'steam:2', app: 621, titulo: 'Ω', quando: agora - 190000, patch: false }] };
const varios = (de, n) => Array.from({ length: n }, (_, i) => P(de + i));
const loja = { tipo: 'loja', tem: true, quando: '2026-01-02T10:00:00', steam: true, rodada: 1, estudios: true, sugeridos: varios(300, 12), dlcs: varios(330, 6), destaque: varios(1, 5).map((o, i) => ({ ...o, larga: i ? '' : 'https://covil.app/arte/90-larga.svg' })), parecidos: [NOMES[1], NOMES[2], 'Vale'].map((jogo, k) => ({ jogo, itens: varios(100 + k * 20, 12) })), filas: [['vendidos', 'Mais vendidos'], ['novidades', 'Novidades'], ['minimo', 'Menor preço da história']].map(([chave, nome], k) => ({ chave, nome, itens: varios(20 + k * 6, 6) })), estilos: ['Ação', 'Aventura', 'RPG', 'Estratégia', 'Simulação', 'Terror', 'Mundo Aberto', 'Sobrevivência', 'Corrida', 'Esportes', 'Cooperativo', 'Tiro', 'Quebra-Cabeça', 'Plataforma', 'Luta', 'Roguelike', 'Metroidvania', 'Boa Trama', 'Relaxante'].map((nome, k) => ({ id: k + 1, nome, imagem: k === 4 ? '' : `https://covil.app/arte/${k + 70}-larga.svg` })), desejos: [P(0), P(40, { desejo: true }), P(6, { desejo: true, semPreco: true, breve: true, corte: 0 }), P(43, { desejo: true })] };
const lista = (m, n, total) => ({ tipo: 'loja-lista', chave: m.id, ordem: m.ordem, promo: m.promo, total: total || n, itens: varios(200, n) });
const produto = (id, e) => ({ tipo: 'produto', id, nome: P(+id.slice(1)).nome, falhou: false, edicoes: [{ id: 'p77', nome: 'Vale Cinzento: Edição Completa com um nome grande', preco: 25990, loja: 'Nuuvem' }], ofertas: [{ loja: 'Nuuvem', preco: 1999, normal: 19990, corte: 90, cupom: 'COVIL10', ativa: 'Steam', ate: '2030-01-02T10:00:00' }, { loja: 'Steam', preco: 2500, normal: 19990, corte: 87, cupom: '', ate: null }, { loja: 'Microsoft', preco: 100000, normal: 100000, corte: 0, cupom: '', ate: null }], selo: 'minimo', minimo: 1999, minimoAno: 2500, minimoTres: 4000, tenho: false, desejo: false, alvo: 0, app: 620, larga: 'https://covil.app/arte/77-larga.svg', texto: 'Uma história comprida sobre um vale, uma fogueira e tudo o que acontece quando a noite não termina. '.repeat(2), telas: [1, 2, 3, 4, 5].map((i) => `https://covil.app/arte/${i + 60}-larga.svg`), nota: 94, votos: 123456, estudio: 'Estúdio', ano: 2024, ...e });
const saves = (id, e) => ({ tipo: 'saves', id, conhece: true, tem: true, pasta: 'G:\\Meu Drive\\Covil Saves', novo: '', versoes: Array.from({ length: 11 }, (_, i) => ({ arquivo: 'v' + i, quando: new Date(Date.now() - i * 5e7).toISOString(), pc: i % 3 === 2 ? 'NOTEBOOK' : '', seguranca: i === 4, tamanho: 4e6 * (i + 1) })), ...e });
const sobre = (id) => ({ ...produto('p1'), tipo: 'sobre', id, produto: 'p1' });
const F1 = (n) => ({ p: `https://covil.app/arte/${n}-larga.svg`, g: `https://covil.app/arte/${n}-larga.svg` });
const ficha = (e) => ({ tipo: 'ficha', app: 620, falhou: false, nota: 94, votos: 123456, pc: { cpu: 'AMD Ryzen 7 5700X 8-Core Processor', gpu: 'NVIDIA GeForce RTX 4060 Ti', ram: 32 }, conquistas: { feitas: 2, total: 40, lista: Array.from({ length: 9 }, (_, i) => ({ id: 'c' + i, nome: NOMES[i % 6], texto: 'Termine o capítulo ' + i, foto: '', feita: i < 2, quando: i < 2 ? 1700000000 : 0, raro: 12.5 })) },
  ficha: { edicoes: [{ nome: 'Vale Cinzento', preco: 19990 }, { nome: 'Vale Cinzento Deluxe Edition', preco: 29990 }], sobre: '<h2>Um vale</h2><p>Texto <b>forte</b> com <a href="javascript:alert(1)">link</a><img src="https://x.y/z.png" onerror="window.furou=1"><script>window.furou=1<\/script></p>' + '<ul><li>Um item comprido da lista que explica o que o jogo tem de bom.</li></ul>'.repeat(24), curta: 'Curta', devs: ['Estúdio de nome bem comprido Ltda.'], pubs: ['Editora'], lanc: '26/fev./2016', breve: false, fotos: [61, 62, 63, 64, 65].map(F1), videos: [{ nome: 'Trailer', foto: 'https://covil.app/arte/66-larga.svg', hls: '', mp4: 'https://covil.app/arte/nada.mp4' }], recursos: [2, 38, 22, 23], controle: 'full', portugues: 'texto', metacritic: 89, min: '<strong>Mínimos:</strong><br><ul class="bb_ul"><li><strong>Processador:</strong> Intel Core i5-8400<br></li><li><strong>Memória:</strong> 8 GB de RAM<br></li><li><strong>Placa de vídeo:</strong> NVIDIA GeForce GTX 1060 6GB<br></li></ul><img src=x onerror="window.furou=1">', rec: '<strong>Recomendados:</strong><br><ul><li><strong>Processador:</strong> Intel Core i7-10700<br></li><li><strong>Memória:</strong> 16 GB de RAM<br></li><li><strong>Placa de vídeo:</strong> NVIDIA GeForce RTX 3060<br></li></ul>', dlcs: [1, 2, 3], base: 0, baseNome: '' }, ...e });
const analises = (n, e) => ({ tipo: 'analises', app: 620, idioma: 'br', primeira: true, falhou: false, geral: { total: 123456, boas: 116000, rotulo: 'Muito positivas' }, aqui: null, cursor: 'c2', lista: Array.from({ length: 10 }, (_, i) => ({ id: 'r' + (n + i), texto: (i % 3 ? 'Curto <b>x</b> [b]forte[/b]' : 'Uma análise bem comprida, dessas que contam a vida. '.repeat(20)), sim: i % 4 > 0, horas: 12.5, uteis: 40, quando: 1700000000, gratis: false, cedo: i === 2 })), ...e });
const nuvens = { tipo: 'nuvens', pasta: '', opcoes: [{ nome: 'Google Drive', caminho: 'G:\\Meu Drive\\Covil Saves' }, { nome: 'OneDrive', caminho: 'C:\\Users\\Uma pessoa com nome comprido\\OneDrive\\Covil Saves' }] };
const arte = (u) => { const n = parseInt(u.split('/').pop()) || 1, l = u.includes('larga'); return `<svg xmlns="http://www.w3.org/2000/svg" width="${l ? 960 : 300}" height="${l ? 540 : 450}"><rect width="100%" height="100%" fill="hsl(${n * 47 % 360} 55% 38%)"/><circle cx="60%" cy="40%" r="90" fill="hsl(${n * 47 % 360 + 40} 70% 65%)"/></svg>`; };
const TIPOS = { html: 'text/html', js: 'text/javascript', css: 'text/css', jpg: 'image/jpeg', woff2: 'font/woff2' };

async function abrir(nav, w, h, dados) {
  const p = await nav.newPage({ viewport: { width: w, height: h } }); p.setDefaultTimeout(8000);
  p.on('pageerror', (e) => exige(false, 'erro na página: ' + e.message));
  await p.route('**/*', (r) => {
    const u = new URL(r.request().url()).pathname;
    if (u.startsWith('/arte/')) return u.includes('quebrada') ? r.fulfill({ status: 404, body: '' }) : r.fulfill({ contentType: 'image/svg+xml', body: arte(u), headers: { 'access-control-allow-origin': '*' } });
    const f = path.join(PASTA, u); return fs.existsSync(f) ? r.fulfill({ body: fs.readFileSync(f), contentType: TIPOS[f.split('.').pop()] || 'application/octet-stream' }) : r.fulfill({ status: 404, body: '' });
  });
  await p.addInitScript(() => { window.env = []; const c = window.chrome || (window.chrome = {}); Object.defineProperty(c, 'webview', { value: { postMessage: (m) => window.env.push(m), addEventListener: (t, f) => { window.rec = (m) => f({ data: m }); } } }); });
  await p.goto('https://covil.app/index.html'); await p.waitForFunction(() => window.env.some((m) => m.tipo === 'pronta'));
  p.rec = (m) => p.evaluate((x) => window.rec(x), m);
  p.parou = () => p.evaluate(() => Promise.all(document.getAnimations().map((a) => a.finished.catch(() => {}))));
  p.meio = async () => { await p.parou(); return p.evaluate(() => { const e = [...document.querySelectorAll('.item')].find((x) => x.querySelector('.capa').getBoundingClientRect().top > innerHeight * .35), b = e.querySelector('.capa').getBoundingClientRect(); window.no = e; window.img = e.querySelector('img'); return { id: e.dataset.abre, top: e.getBoundingClientRect().top, x: b.left + b.width / 2, y: b.top + 20 }; }); };
  p.menu = (n) => p.click(`#abas [aria-label="${n}"]`);
  p.foto = async (n) => { if (FOTOS) { await p.waitForTimeout(700); await p.screenshot({ path: path.join(FOTOS, n + '.png') }); } };
  await p.rec({ tipo: 'app', versao: '1.0.0' });
  if (dados) { await p.rec(noticias); await p.rec(gratis); await p.rec(loja); await p.rec(nuvens); await p.rec(dados); await p.waitForTimeout(150); }
  return p;
}

// O que está cortado, por cima de outro, pequeno demais ou sem nome
const defeitos = () => {
  const r = [], W = innerWidth, H = innerHeight, nome = (e) => (e.getAttribute('aria-label') || e.textContent || e.className).trim().slice(0, 40);
  const raiz = document.querySelector('#cima .caixa, #cima .menu, #cima .visor') || document.querySelector('#app');
  const visivel = (e) => { const b = e.getBoundingClientRect(); if (!b.width || !b.height) return null; const tr = e.closest('.trilho'); if (tr) { const c = tr.getBoundingClientRect(); if (b.left < c.left - 1 || b.right > c.right + 1) return null; } const p = e.closest('.rola'); let t = b.top, f = b.bottom; if (p) { const c = p.getBoundingClientRect(); t = Math.max(t, c.top); f = Math.min(f, c.bottom); if (f - t < b.height * .6) return null; } return { x: b.left, y: t, r: b.right, b: f, w: b.width, h: b.height }; };
  const bs = [...raiz.querySelectorAll('button:not(.fecha), input')].map((e) => [e, visivel(e)]).filter((x) => x[1]);
  for (const [e, b] of bs) {
    if (!nome(e) && e.tagName === 'BUTTON') r.push('botão sem nome: ' + e.outerHTML.slice(0, 80));
    if (b.x < -1 || b.r > W + 1 || b.y < -1 || b.b > H + 1) r.push('fora da janela: ' + nome(e));
    if (e.tagName === 'BUTTON' && (b.w < 28 || b.h < 28)) r.push('pequeno demais para clicar: ' + nome(e));
    if (!e.dataset.dica && e.scrollWidth > e.clientWidth + 2 && getComputedStyle(e).overflow === 'visible') r.push('texto vazando do botão: ' + nome(e));
  }
  for (let i = 0; i < bs.length; i++) for (let j = i + 1; j < bs.length; j++) {
    const [e, a] = bs[i], [f, b] = bs[j]; if (e.closest('.palco') && f.closest('.palco')) continue; if (e.contains(f) || f.contains(e)) continue;
    if (Math.min(a.r, b.r) - Math.max(a.x, b.x) > 2 && Math.min(a.b, b.b) - Math.max(a.y, b.y) > 2) r.push('um por cima do outro: ' + nome(e) + ' / ' + nome(f));
  }
  for (const e of raiz.querySelectorAll('h1,h2,b,small,p,.num,.meta span')) { const b = visivel(e); if (!b) continue; if (b.r > W + 1 || b.x < 0) r.push('texto fora da janela: ' + nome(e)); if (e.scrollWidth > e.clientWidth + 3 && getComputedStyle(e).display !== 'inline' && getComputedStyle(e).overflow === 'visible') r.push('texto vazando: ' + nome(e)); }
  return [...new Set(r)];
};
// Palavras da tela que não são nome de jogo nem número
const palavras = () => { const c = document.querySelector('#pag').cloneNode(true); c.querySelectorAll('[data-abre],h1,.pil,[data-dado]').forEach((e) => e.remove()); return (c.textContent.match(/[A-Za-zÀ-ú]{2,}/g) || []).length; };

(async () => {
  const nav = await pw.chromium.launch(process.platform === 'win32' ? { channel: 'msedge' } : {});
  const TELAS = ['Início', 'Biblioteca', 'Loja', 'Grátis', 'Downloads', 'Ajustes'];

  console.log('1. Voltar devolve ao mesmo ponto');
  let p = await abrir(nav, 1280, 760, bib(150));
  for (const [como, fn] of [['botão Voltar', () => p.click('[data-acao="voltar"]')], ['Esc', () => p.keyboard.press('Escape')], ['botão do mouse', () => p.evaluate(() => document.body.dispatchEvent(new MouseEvent('mouseup', { button: 3, bubbles: true })))]]) {
    await p.menu('Biblioteca'); await p.evaluate(() => { document.querySelector('.rola').scrollTop = 2600; }); await p.waitForTimeout(120);
    const m = await p.meio(), alvo = [m.id, m.top];
    await p.mouse.click(m.x, m.y); await p.waitForTimeout(120);
    exige(await p.evaluate(() => !!document.querySelector('[data-acao="voltar"]')), 'abrir o jogo (' + como + ')');
    await p.rec({ ...bib(150), jogos: jogos(150).map((j) => ({ ...j, minutos: j.minutos + 1 })) }); // chega novidade enquanto a página do jogo está aberta
    await fn(); await p.mouse.move(700, 5); await p.waitForTimeout(100); await p.parou();
    const top = await p.evaluate((id) => { const e = document.querySelector(`.item[data-abre="${id}"]`); return e ? e.getBoundingClientRect().top : -9999; }, alvo[0]);
    exige(Math.abs(top - alvo[1]) < 3, `${como}: volta com o jogo no mesmo lugar (saiu de ${Math.round(alvo[1])}, voltou em ${Math.round(top)})`);
    const brancas = await p.evaluate(() => [...document.querySelectorAll('.item img')].filter((i) => { const b = i.getBoundingClientRect(); return b.bottom > 0 && b.top < innerHeight && (!i.complete || getComputedStyle(i).opacity < 1); }).length);
    exige(brancas === 0, `${como}: as capas já aparecem prontas (${brancas} em branco)`);
  }
  await p.evaluate(() => { document.querySelector('.rola').scrollTop = 1800; }); await p.menu('Início'); await p.menu('Biblioteca'); await p.waitForTimeout(60);
  exige(Math.abs(await p.evaluate(() => document.querySelector('.rola').scrollTop) - 1800) < 3, 'ir ao Início pelo menu e voltar mantém o ponto da Biblioteca');
  await p.click('[data-filtro="instalados"]'); exige(await p.evaluate(() => document.querySelector('.rola').scrollTop) === 0, 'mudar o filtro começa do topo');
  await p.fill('#filtro', 'número 4'); await p.click('.item'); await p.click('[data-acao="voltar"]');
  exige(await p.inputValue('#filtro') === 'número 4', 'voltar mantém o que foi escrito no filtro');
  await p.focus('#filtro'); await p.keyboard.press('Escape'); exige(await p.inputValue('#filtro') === '', 'Esc no filtro limpa o filtro');
  await p.click('[data-filtro="todos"]'); await p.click('.item >> nth=0'); await p.keyboard.press('Control+k'); await p.keyboard.type('número 20'); await p.keyboard.press('Enter'); await p.click('[data-acao="voltar"]');
  exige((await p.textContent('h1')).includes('Vale Cinzento'), 'de um jogo para outro pela busca, voltar passa pelo primeiro');
  // a ordem escolhida fica: ao trocar de tela, ao voltar de um jogo e ao abrir de novo
  await p.menu('Biblioteca'); await p.click('.item >> nth=0'); await p.click('[data-acao="voltar"]'); await p.click('[data-menu=ordem]'); await p.click('.menu >> text=Nome');
  exige(await p.evaluate(() => window.env.some((m) => m.tipo === 'ajuste' && m.chave === 'ordem' && m.valor === 'nome')), 'a ordem é guardada no PC');
  const ordem = () => p.textContent('[data-menu=ordem]'); await p.menu('Início'); await p.menu('Biblioteca'); exige(await ordem() === 'Nome', 'trocar de tela mantém a ordem');
  await p.click('.item >> nth=0'); await p.click('[data-acao="voltar"]'); exige(await ordem() === 'Nome', 'voltar de um jogo mantém a ordem'); await p.keyboard.press('Escape');
  await p.close(); p = await abrir(nav, 1280, 760, bib(150)); await p.rec({ tipo: 'ajustes', ordem: 'nome' }); await p.menu('Biblioteca'); exige(await ordem() === 'Nome', 'abrir o app de novo mantém a ordem');
  // rolagem leve: nada anima nem reage ao mouse enquanto rola
  await p.waitForTimeout(500); await p.mouse.move(640, 450); let anima = 0; for (let i = 0; i < 25; i++) { await p.mouse.wheel(0, 120); await p.waitForTimeout(30); if (i > 7) anima += await p.evaluate(() => document.getAnimations().filter((a) => a.effect.target.closest('.grade')).length); }
  exige(anima <= 2, `rolar a Biblioteca não dispara animação (${anima})`); await p.waitForTimeout(400); exige(await p.evaluate(() => !document.querySelector('.rolando')), 'parou de rolar, o mouse volta a valer');
  const mv = await p.meio(); await p.mouse.move(mv.x, mv.y); await p.evaluate(() => { const r = document.querySelector('.rola'); r.scrollTop += 1; r.dispatchEvent(new Event('scroll')); }); await p.mouse.down(); await p.mouse.up(); await p.waitForTimeout(80); exige(await p.evaluate(() => !!document.querySelector('[data-acao="voltar"]')), 'clicar logo depois de rolar não perde o clique');
  await p.close();

  console.log('2. Novidade chegando não atrapalha quem está usando');
  p = await abrir(nav, 1280, 760, bib(150)); await p.menu('Biblioteca'); await p.evaluate(() => { document.querySelector('.rola').scrollTop = 900; }); await p.waitForTimeout(350);
  const alvo = await p.meio(); await p.mouse.move(alvo.x, alvo.y); await p.mouse.down(); await p.rec(dl(1e9)); await p.rec({ ...bib(150), jogos: jogos(150).map((j) => ({ ...j, minutos: j.minutos + 2 })) }); 
  exige(await p.evaluate(() => window.no.isConnected && window.img.isConnected), 'a lista não é refeita do zero (as capas não piscam)');
  await p.mouse.up(); await p.waitForTimeout(80); exige(await p.evaluate(() => !!document.querySelector('[data-acao="voltar"]')), 'clique no meio de uma atualização não se perde');
  await p.keyboard.press('Escape'); await p.focus('#filtro'); await p.keyboard.type('jo'); await p.rec(dl(2e9)); await p.rec(bib(149)); await p.keyboard.type('go');
  exige(await p.inputValue('#filtro') === 'jogo', 'escrever durante uma atualização não perde letra');
  await p.close();

  console.log('3. Todo botão responde');
  p = await abrir(nav, 1280, 760, bib(40)); await p.rec(dl(1e9));
  const estado = () => p.evaluate(() => { const c = document.querySelector('#app').cloneNode(true); return c.className + c.innerHTML; });
  const LIVRES = ['fonte-gratis', 'fonte-precos', 'janela-minimizar', 'janela-tamanho', 'janela-fechar', 'abrir-pasta-dados']; // quem responde é o Windows
  for (const t of [...TELAS, 'jogo', 'jogo-fora']) {
    const vai = async () => { await p.evaluate(() => { document.querySelector('#aviso').innerHTML = ''; }); await p.keyboard.press('Escape'); if (t === 'jogo' || t === 'jogo-fora') { await p.menu('Biblioteca'); await p.click('[data-filtro="todos"]'); await p.click(`.item[data-abre="steam:${t === 'jogo' ? 1 : 9}"] b`); } else await p.menu(t); await p.mouse.move(700, 5); await p.waitForTimeout(380); };
    await vai(); const n = await p.locator('#pag button:not([data-abre]):not([disabled]):not([data-k^=p]):not(.oferta ~ .oferta *)').count();
    for (let i = 0; i < n; i++) {
      await vai(); const b = p.locator('#pag button:not([data-abre]):not([disabled]):not([data-k^=p]):not(.oferta ~ .oferta *)').nth(i); if (!await b.count()) continue;
      const nome = (await b.getAttribute('aria-label')) || (await b.textContent()), ja = await b.evaluate((e) => e.classList.contains('ativa') || e.classList.contains('on'));
      await p.evaluate(() => { window.env = []; }); const antes = await estado(); await b.click(); await p.waitForTimeout(100);
      const livre = await p.evaluate((l) => window.env.some((m) => l.includes(m.tipo) || l.includes(m.acao)), LIVRES);
      exige(ja || livre || await estado() !== antes, `${t}: o botão "${nome.trim()}" não mostra nada ao ser clicado`);
      await p.rec({ tipo: 'fim' }); await p.rec({ tipo: 'rodando', id: '', abrindo: '' });
    }
  }
  await p.close();

  console.log('4. Coleções e menus');
  p = await abrir(nav, 1280, 760, bib(40)); await p.menu('Biblioteca'); await p.click('.item >> nth=1', { button: 'right' }); await p.click('text=Pôr em coleção');
  await p.evaluate(() => { window.cx = document.querySelector('.caixa'); }); await p.click('.caixa [role=switch]');
  exige(await p.evaluate(() => window.cx.isConnected && document.querySelector('.caixa .chave').classList.contains('on')), 'marcar uma coleção não reabre a janelinha');
  await p.keyboard.press('Escape'); await p.click('.item >> nth=1', { button: 'right' }); const m2 = await p.meio(); await p.mouse.click(m2.x + 660, m2.y, { button: 'right' }); await p.waitForTimeout(80);
  exige(await p.evaluate(() => !!document.querySelector('.menu')), 'botão direito em outro jogo troca o menu, sem precisar fechar antes'); await p.keyboard.press('Escape');
  await p.close();

  console.log('5. Nada cortado, por cima ou sobrando');
  const LIMITE = { 'Início': 14, Biblioteca: 14, Downloads: 40, 'Grátis': 30, Loja: 170, Ajustes: 30, jogo: 32 };
  for (const [w, h] of [[1000, 640], [1366, 728], [1920, 1040], [2560, 1400]]) for (const visual of w === 1366 ? ['jogo', 'vidro', 'clara', 'preta'] : ['jogo']) {
    p = await abrir(nav, w, h, bib(60)); await p.rec(dl(9e9)); await p.rec({ tipo: 'ajustes', visual });
    const ver = async (t) => { await p.mouse.move(w / 2, 4); await p.waitForTimeout(420); for (const d of await p.evaluate(defeitos)) exige(false, `${t} ${w}x${h}: ${d}`); certos++; if (LIMITE[t]) { const n = await p.evaluate(palavras); exige(n <= LIMITE[t], `${t}: texto demais (${n} palavras, limite ${LIMITE[t]})`); } await p.foto(`${w}-${visual}-${t}`); };
    for (const t of TELAS) { await p.menu(t); await ver(t); }
    for (const s of ['Lojas', 'Saves', 'Sistema']) { await p.click(`.sec >> text=${s}`); await ver('Ajustes ' + s); }
    for (const i of [1, 2, 9]) { await p.menu('Biblioteca'); await p.click('[data-filtro="todos"]'); await p.fill('#filtro', ''); await p.click(`.item[data-abre="steam:${i}"] b`); await p.rec(sobre('steam:' + i)); if (i < 9) await p.rec(saves('steam:' + i, i === 2 ? { novo: 'v2' } : {})); await ver(i === 1 ? 'jogo' : 'jogo ' + i); }
    await p.click('.mais'); await ver('menu'); await p.keyboard.press('Escape');
    await p.menu('Início'); await p.hover('[data-foco="steam:2"]'); await p.waitForTimeout(300); await ver('Início nome longo');
    await p.keyboard.press('Control+k'); await p.keyboard.type('jogo'); await ver('busca'); await p.keyboard.press('Escape');
    await p.menu('Biblioteca'); await p.fill('#filtro', 'zzzz'); await ver('sem resultado');
    await p.close();
  }

  console.log('5b. Loja que o Covil atende sozinho');
  p = await abrir(nav, 1000, 640, bib(40)); await p.menu('Biblioteca'); await p.click('[data-menu=loja]'); await p.click('.menu >> text=GOG');
  exige(await p.locator('.item').count() === 10 && await p.locator('.item[data-abre^="steam"]').count() === 0, 'filtrar por loja'); 
  await p.click('.item[data-abre="gog:36"] .selo'); const olha = async (n) => { await p.parou(); for (const d of await p.evaluate(defeitos)) exige(false, n + ': ' + d); await p.foto('gog-' + n); };
  exige(await p.isDisabled('#ok'), 'só dá para instalar depois de saber o tamanho'); await olha('instalar-esperando');
  await p.evaluate(() => { window.cx = document.querySelector('.caixa'); });
  await p.rec({ tipo: 'info', id: 'gog:36', tamanho: 21e9, pasta: 'D:\\Jogos\\Uma pasta com um nome bem comprido que não cabe\\Outra dentro dela com mais nome', livre: 9e11, erro: '' }); await olha('instalar');
  exige(await p.evaluate(() => window.cx.isConnected), 'a janelinha não pisca quando o tamanho chega');
  await p.rec({ tipo: 'info', id: 'gog:36', tamanho: 21e9, precisa: 42e9, pasta: 'E:\\Jogos', livre: 3e10, erro: '' }); exige(await p.isDisabled('#ok') && /Falta espaço/.test(await p.textContent('.caixa')), 'avisa quando não cabe'); await olha('nao-cabe');
  await p.rec({ tipo: 'info', id: 'gog:36', tamanho: 0, pasta: 'E:\\Jogos', livre: 3e10, erro: 'Não consegui falar com a GOG agora' }); await olha('sem-internet'); await p.click('#ok');
  await p.rec({ tipo: 'info', id: 'gog:36', tamanho: 2e9, pasta: 'E:\\Jogos', livre: 3e10, erro: '' }); await p.click('#ok');
  exige(await p.evaluate(() => window.env.some((m) => m.acao === 'instalar' && m.id === 'gog:36') && !document.querySelector('.caixa')), 'instalar pede ao Covil e fecha');
  await p.rec({ tipo: 'downloads', itens: [{ id: 'gog:36', nosso: true, estado: 'baixando', erro: '', ativo: true, baixado: 1e9, total: 2e9, velocidade: 3e7 }, { id: 'gog:12', nosso: true, estado: 'fila', erro: '', ativo: false, baixado: 0, total: 0, velocidade: 0 }] }); await p.menu('Downloads'); await olha('baixando');
  await p.evaluate(() => { window.env = []; }); await p.click('[data-jogo=cancelar] >> nth=0'); exige(await p.evaluate(() => !window.env.some((m) => m.acao === 'cancelar') && !!document.querySelector('.caixa')), 'cancelar pergunta antes de apagar'); await olha('cancelar');
  await p.click('text=Continuar baixando'); await p.click('[data-jogo=pausar] >> nth=0'); exige(await p.evaluate(() => window.env.some((m) => m.acao === 'pausar')), 'pausar é direto');
  await p.rec({ tipo: 'downloads', itens: [{ id: 'gog:36', nosso: true, estado: 'erro', erro: 'O Windows precisa da sua permissão para continuar', ativo: false, baixado: 2e9, total: 2e9, velocidade: 0 }] }); await olha('erro');
  await p.rec({ ...bib(1), jogos: [{ ...jogos(1)[0], minutos: 0, ultima: agora }] }); await p.menu('Início'); exige(!/Nunca jogado/.test(await p.textContent('#pag')), 'jogo aberto hoje não aparece como nunca jogado');
  await p.menu('Ajustes'); await p.click('.sec >> text=Lojas'); await p.rec(bib(40, { lojas: [{ chave: 'gog', nome: 'GOG', conectada: false, entrar: false, quando: null, total: 0 }] })); await p.click('[aria-label="Conectar GOG"]'); exige(await p.isDisabled('[aria-label="Conectar GOG"]') && await p.isEnabled('[aria-label="Atualizar Steam"]'), 'só o botão clicado fica esperando'); await olha('lojas'); await p.close();

  console.log('5c. Grátis e jogo repetido');
  p = await abrir(nav, 1000, 640, bib(40)); const ol = async (n) => { await p.parou(); for (const d of await p.evaluate(defeitos)) exige(false, n + ': ' + d); await p.foto('pac-' + n); };
  await p.menu('Grátis'); await p.click('[data-resgata="epic:0"]'); await ol('resgatar'); await p.evaluate(() => { window.env = []; }); await p.click('#lembra'); await p.click('#nav');
  exige(await p.evaluate(() => window.env.some((m) => m.acao === 'resgatar' && m.onde === 'navegador') && window.env.some((m) => m.chave === 'resgatar')), 'resgatar abre onde a pessoa escolheu e lembra');
  await p.click('[data-resgata="epic:1"]'); exige(await p.evaluate(() => !document.querySelector('.caixa')), 'loja sem app não faz pergunta à toa');
  exige(await p.locator('[data-resgata="epic:3"]').count() === 0 && /Já é seu/.test(await p.textContent('#pag')), 'jogo que a pessoa já tem não pede resgate');
  await p.rec({ ...gratis, itens: [] }); await ol('gratis-vazio'); await p.rec({ ...gratis, itens: [], falhou: true }); await ol('gratis-sem-internet');
  const d = jogos(12); d.push({ ...d[0], id: 'epic:zz', loja: 'Epic', direta: true, instalado: false, ultima: 0 }); await p.rec({ ...bib(1), jogos: d }); await p.menu('Biblioteca');
  exige(await p.locator('.item').count() === 12, 'jogo que está em duas lojas aparece uma vez só'); await p.click('.item[data-abre="steam:1"] b'); exige(/Steam, Epic/.test(await p.textContent('.meta')), 'a página diz em quais lojas ele está');
  await p.click('.mais'); await ol('versoes'); await p.click('text=Usar a versão da Epic'); exige(await p.locator('.jogar >> text=Instalar').count() === 1, 'trocar de versão troca o botão'); await p.click('[data-acao=voltar]');
  exige(await p.locator('.item[data-abre="epic:zz"]').count() === 1 && await p.locator('.item').count() === 12, 'a escolha vale na biblioteca');
  await p.rec({ tipo: 'downloads', itens: [{ id: 'gog:4', nosso: true, estado: 'baixando', atualizacao: true, erro: '', ativo: true, baixado: 1e9, total: 2e9, velocidade: 3e7 }] }); await p.menu('Downloads'); exige(await p.locator('[data-jogo=cancelar]').count() === 0, 'atualização não oferece cancelar (estragaria o jogo)'); await ol('atualizando'); await p.close();

  console.log('5d. Loja, desejos e saves');
  for (const [w, h] of [[1000, 640], [1920, 1040]]) {
    p = await abrir(nav, w, h, bib(40)); const o2 = async (n) => { await p.parou(); for (const d of await p.evaluate(defeitos)) exige(false, `${n} ${w}: ${d}`); await p.foto('lj-' + w + '-' + n); }, mandou = (f) => p.evaluate((x) => window.env.some((m) => Object.entries(x).every(([k, v]) => m[k] === v)), f);
    await p.menu('Loja'); await p.evaluate(() => { document.querySelector('.filas .posto:nth-of-type(3)').scrollIntoView({ block: 'center' }); }); await p.waitForTimeout(150); await p.parou(); const alvo = await p.evaluate(() => { const e = [...document.querySelectorAll('.filas .posto')].find((x) => x.getBoundingClientRect().top > 130), b = e.getBoundingClientRect(); return { id: e.dataset.produto, top: b.top, x: b.left + 60, y: b.top + 24 }; });
    await p.mouse.click(alvo.x, alvo.y); exige((await p.textContent('h1')).length > 0, 'a página abre com o nome antes de os preços chegarem'); await o2('produto-abrindo'); await p.rec(produto(alvo.id)); await o2('produto-sem-ficha'); exige(await mandou({ acao: 'ficha', id: '620' }), 'pede a ficha do jogo'); await p.rec(ficha()); exige(/Ativa na Steam/.test(await p.textContent('.compra')) && await p.locator('.card >> text=Vale Cinzento Deluxe Edition').count() === 1, 'diz onde ativa e mostra as edições'); await o2('produto'); await p.evaluate(() => { document.querySelector('.rola').scrollTop = 1e4; }); await o2('produto-fim');
    await p.rec({ ...loja, quando: '2026-01-02T16:00:00' }); await p.click('[data-acao=voltar]'); await p.waitForTimeout(100); await p.parou(); const top = await p.evaluate((id) => document.querySelector(`.posto[data-produto="${id}"]`).getBoundingClientRect().top, alvo.id); exige(Math.abs(top - alvo.top) < 6, `voltar da compra cai no mesmo ponto da Loja (${Math.round(alvo.top)}, ${Math.round(top)})`);
    await p.fill('#buscaloja', 'vale'); await p.waitForTimeout(260); exige(await mandou({ acao: 'loja-busca', id: 'vale' }), 'a busca da Loja pergunta sozinha'); await p.rec({ tipo: 'loja-busca', q: 'val', itens: [] }); await p.rec({ tipo: 'loja-busca', q: 'vale', itens: [P(0), P(6)] }); exige(await p.locator('.cartao').count() === 2, 'resposta atrasada de outra busca não atrapalha'); await o2('busca');
    await p.click('.cartao >> nth=1'); await p.rec(produto('p6')); await p.click('[data-acao=voltar]'); exige(await p.inputValue('#buscaloja') === 'vale' && await p.locator('.cartao').count() === 2, 'voltar mantém a busca'); await p.fill('#buscaloja', 'zzz'); await p.waitForTimeout(200); await p.rec({ tipo: 'loja-busca', q: 'zzz', itens: [] }); await o2('busca-vazia'); await p.click('text=Voltar à Loja'); exige(await p.inputValue('#buscaloja') === '' && await p.locator('.bento').count() === 1, 'limpar a busca volta à Loja');

    // fileiras de lado, abas, listas e desejos
    await p.evaluate(() => { document.querySelector('.rola').scrollTop = 0; }); await p.waitForTimeout(80); exige(await p.isDisabled('[aria-label="Anteriores"] >> nth=0'), 'a seta que não leva a nada fica apagada'); await p.click('[aria-label="Próximos"] >> nth=0'); await p.evaluate(async () => { const t = document.querySelector('.trilho'); for (let a = -1, n = 0; n < 5;) { await new Promise((r) => setTimeout(r, 90)); n = t.scrollLeft === a && a > 0 ? n + 1 : 0; a = t.scrollLeft; } }); const lado = await p.evaluate(() => document.querySelector('.trilho').scrollLeft); exige(lado > 200 && !await p.isDisabled('[aria-label="Anteriores"] >> nth=0'), 'a seta anda a fileira');
    const doMeio = await p.evaluate(() => { const c = document.querySelector('.trilho').getBoundingClientRect(); return [...document.querySelectorAll('.trilho .cartao')].find((x) => x.getBoundingClientRect().left > c.left - 2).dataset.produto; }); await p.click(`.trilho [data-produto="${doMeio}"]`); await p.rec(produto(doMeio)); await p.click('[data-acao=voltar]'); await p.parou(); exige(Math.abs(await p.evaluate(() => document.querySelector('.trilho').scrollLeft) - lado) < 4, 'voltar deixa a fileira onde estava'); await o2('destaques');
    await p.click('[data-parecido="Vale"]'); exige(/Porque você jogou\s+Vale/.test(await p.textContent('[data-k^="par:"] h2')), 'dá para escolher de qual jogo vêm as sugestões');
    await p.evaluate(() => { window.topo = document.querySelector('#buscaloja'); window.env = []; }); await p.click('[data-vista=ofertas]'); const ped = await p.evaluate(() => window.env.find((m) => m.acao === 'loja-lista')); exige(ped && ped.id === 'ofertas' && await p.evaluate(() => window.topo.isConnected), 'trocar de aba pede a lista e não refaz o topo'); await p.rec(lista(ped, 48, 300)); await o2('ofertas');
    await p.evaluate(() => { document.querySelector('.rola').scrollTop = 1e6; }); await p.waitForTimeout(100); await p.click('text=Mostrar mais'); exige(await mandou({ acao: 'loja-lista', n: 96 }), 'mostrar mais pede mais'); const antesT = await p.evaluate(() => document.querySelector('.rola').scrollTop); await p.rec(lista(ped, 96, 300)); exige(Math.abs(await p.evaluate(() => document.querySelector('.rola').scrollTop) - antesT) < 4 && await p.locator('.cartao').count() === 96, 'e continua no mesmo ponto');
    await p.click('[data-vista=destaques]'); await p.click('[data-vista=ofertas]'); exige(Math.abs(await p.evaluate(() => document.querySelector('.rola').scrollTop) - antesT) < 4, 'ir a outra aba e voltar mantém o ponto'); await p.click('[data-menu="ordem-loja"]'); await o2('ordem'); await p.click('.menu >> text=Menor preço'); exige(await mandou({ acao: 'loja-lista', ordem: 'barato' }) && await p.evaluate(() => document.querySelector('.rola').scrollTop) === 0, 'mudar a ordem começa do topo');
    await p.click('[data-menu=estilos]'); await o2('estilos'); await p.click('.menu >> text=Terror'); await p.evaluate(() => { const m = window.env.filter((x) => x.acao === 'loja-lista').pop(); window.rec({ tipo: 'loja-lista', chave: m.id, ordem: m.ordem, promo: m.promo, total: 0, itens: [] }); }); await o2('estilo-vazio');
    await p.click('[data-vista=desejos]'); exige(await p.locator('.desejo').count() === 4 && /Ainda não lançou/.test(await p.textContent('.lista')), 'a lista de desejos mostra tudo, até o que não lançou'); await o2('desejos'); await p.click('.desejo >> nth=1 >> [data-tira]'); exige(await p.locator('.desejo').count() === 3 && await mandou({ acao: 'desejo', id: 'p40', quer: false }), 'tirar da lista vale na hora'); await p.click('text=Desfazer'); exige(await p.getAttribute('.desejo >> nth=1', 'data-k') === 'p40', 'e desfazer devolve ao mesmo lugar');
    await p.click('.desejo >> nth=1 >> [data-alvo]'); await p.fill('#alvo', '30'); await p.keyboard.press('Enter'); exige(/Até R\$\s30,00/.test(await p.textContent('.desejo >> nth=1')) && await mandou({ acao: 'desejo', id: 'p40', alvo: 3000 }), 'pôr o preço direto na lista'); await p.click('[data-acao=so-promo]'); exige(await p.locator('.desejo').count() < 4, 'só em promoção filtra'); await p.click('[data-acao=so-promo]');
    await p.rec({ ...loja, desejos: [] }); await o2('desejos-vazio'); await p.rec(loja); await p.click('[data-vista=destaques]');
    await p.click('[data-produto=p2]'); await p.rec(produto('p2')); await p.click('.compra .jogar'); exige(await mandou({ acao: 'comprar', loja: 'Nuuvem', onde: 'navegador' }), 'comprar abre a loja mais barata'); await p.click('[aria-label="Comprar na Steam"]'); await o2('comprar-onde'); await p.click('#noapp'); exige(await mandou({ acao: 'comprar', loja: 'Steam', onde: 'app' }), 'na Steam dá para escolher o app');
    await p.evaluate(() => { document.querySelector('.rola').scrollTop = 0; }); await p.click('[data-deseja]'); await o2('desejo'); await p.fill('#alvo', '49,90'); await p.keyboard.press('Enter'); exige(await mandou({ acao: 'desejo', quer: true, alvo: 4990 }) && /49,90/.test(await p.textContent('[data-deseja]')), 'dá para pôr o preço que quer pagar'); await p.click('[data-deseja]'); await p.click('#tira'); await p.click('text=Desfazer'); exige(await p.getAttribute('[data-deseja]', 'aria-pressed') === 'true', 'tirar da lista dá para desfazer');
    exige(!await p.evaluate(() => window.furou) && await p.locator('.prosa a, .prosa script').count() === 0, 'o texto da loja não roda nada nem leva a lugar nenhum');
    await p.evaluate(() => { document.querySelector('.rola').scrollTop = 0; }); exige(await p.locator('.palco .play').count() === 1 && await p.locator('video').count() === 0, 'o vídeo espera o clique'); await p.click('.palco .cheio'); exige(await p.locator('video#video').count() === 1, 'clicar toca o vídeo'); await p.click('.tiras [data-midia="1"]'); exige(await p.locator('video').count() === 0 && await p.locator('.palco [data-tela="0"]').count() === 1, 'escolher outra imagem para o vídeo'); await p.keyboard.press('ArrowRight'); exige(await p.locator('.palco [data-tela="1"]').count() === 1, 'as setas do teclado passam a galeria'); await p.keyboard.press('ArrowLeft');
    await p.click('.palco .cheio'); await o2('imagem'); await p.keyboard.press('ArrowRight'); await p.keyboard.press('ArrowLeft'); await p.keyboard.press('ArrowLeft'); exige(await p.evaluate(() => document.querySelector('.visor img').getAttribute('src').includes('/65-')), 'as setas passam as imagens'); await p.keyboard.press('Escape'); exige(await p.locator('.palco [data-tela="4"]').count() === 1, 'fechar deixa a galeria na mesma imagem');
    await p.click('[data-ficha=requisitos] >> nth=0'); exige(/RTX 4060 Ti/.test(await p.textContent('.tabela')) && /Deve rodar no/.test(await p.textContent('#pag')), 'compara com este PC'); await o2('requisitos'); await p.click('.abinhas [data-ficha=dlcs]'); exige(await mandou({ acao: 'dlcs', id: '620' }), 'pede as DLCs'); await p.rec({ tipo: 'dlcs', app: 620, itens: [{ item: P(31), meu: false }, { item: P(32), meu: true }, { item: P(33, { semPreco: true }), meu: false }] }); await o2('dlcs');
    await p.click('.abinhas [data-ficha=analises]'); await p.rec(analises(0)); await o2('analises'); exige(await p.locator('.analise b b').count() === 0 && await p.locator('.analise').count() === 10, 'as análises entram como texto'); await p.click('[data-ler=r0]'); exige(/Mostrar menos/.test(await p.textContent('[data-ler=r0]')), 'dá para ler a análise inteira'); await p.click('text=Mostrar mais'); await p.rec(analises(10, { primeira: false, cursor: '' })); exige(await p.locator('.analise').count() === 20, 'mostrar mais soma'); await p.click('[data-idioma=todas]'); exige(await mandou({ acao: 'analises', todas: true }), 'e em todos os idiomas'); await p.click('.abinhas [data-ficha=geral]'); await p.click('text=Ler tudo'); exige(await p.locator('.prosa.curta').count() === 0, 'o texto comprido abre inteiro');
    await p.menu('Grátis'); await p.click('.oferta [data-produto="p0"]'); await p.rec(produto('p0')); exige(/Resgatar de graça/.test(await p.textContent('.jogar')), 'jogo grátis leva à página dele, com o resgate'); await o2('produto-gratis'); await p.click('[data-acao=voltar]'); exige((await p.textContent('h1')) === 'Grátis', 'e volta para o Grátis');
    await p.menu('Biblioteca'); await p.click('.item[data-abre="steam:1"] b'); await p.rec(sobre('steam:1')); await p.rec(saves('steam:1', { pasta: '', versoes: [] })); await p.rec(ficha()); await o2('save-sem-nuvem'); await p.click('.abinhas [data-ficha=conquistas]'); await o2('conquistas'); await p.click('.abinhas [data-ficha=geral]'); await p.click('text=Escolher a nuvem'); await o2('escolher'); await p.click('[aria-label="Usar Google Drive"]'); exige(await mandou({ acao: 'nuvem', id: nuvens.opcoes[0].caminho }), 'um clique liga a nuvem'); await p.rec({ ...nuvens, pasta: nuvens.opcoes[0].caminho }); await o2('nuvem-ligada'); await p.click('text=Parar de usar'); await p.rec({ ...nuvens, pasta: nuvens.opcoes[0].caminho });
    await p.menu('Biblioteca'); await p.click('.item[data-abre="steam:1"] b'); await p.rec(saves('steam:1', { novo: 'v2' })); await p.evaluate(() => { document.querySelector('.rola').scrollTop = 1e4; }); await o2('saves'); await p.evaluate(() => { window.env = []; }); await p.click('text=Ver as 11 versões'); await o2('versoes'); await p.click('[data-volta="v3"]'); exige(!await mandou({ acao: 'save-voltar' }), 'voltar o save pergunta antes'); await o2('voltar-save'); await p.click('#ok'); exige(await mandou({ acao: 'save-voltar', versao: 'v3' }) && await p.isDisabled('[data-volta="v1"]'), 'e trava os outros botões enquanto volta');
    await p.rec({ tipo: 'loja', tem: false }); exige(await p.locator('#abas [aria-label="Loja"]').count() === 0, 'sem preços, a Loja sai do menu'); await p.close();
  }

  p = await abrir(nav, 1280, 760, bib(20)); await p.menu('Biblioteca'); await p.click('[data-acao=atualizar-bib]'); exige(await p.isDisabled('[data-acao=atualizar-bib]') && await p.evaluate(() => window.env.some((m) => m.acao === 'atualizar-tudo')), 'o botão Atualizar pergunta às lojas'); await p.rec({ tipo: 'atualizando', sim: true }); await p.rec({ tipo: 'atualizando', sim: false }); exige(!await p.isDisabled('[data-acao=atualizar-bib]'), 'e se solta quando termina'); await p.close();
  console.log('5f. Avisos, espaço em disco, avulsos, novidades e sugestões que trocam');
  for (const [w, h] of [[1000, 640], [1366, 728]]) {
    p = await abrir(nav, w, h, bib(40)); const o3 = async (n) => { await p.parou(); for (const d of await p.evaluate(defeitos)) exige(false, `${n} ${w}: ${d}`); await p.foto('nv-' + w + '-' + n); }, mandou = (f) => p.evaluate((x) => window.env.some((m) => Object.entries(x).every(([k, v]) => m[k] === v)), f);
    exige(await p.locator('.aviso-l').count() === 4 && /para resgatar/.test(await p.textContent('.avisos')) && /Atualização 1.4/.test(await p.textContent('.avisos')), 'o Início junta grátis, preço e novidade'); await o3('avisos');
    const primeiro = await p.getAttribute('.aviso-l', 'data-k'); await p.click('.aviso-l [data-dispensa]'); exige(await p.locator(`.aviso-l[data-k="${primeiro}"]`).count() === 0, 'dispensar tira o aviso'); await p.rec({ ...gratis, itens: [G(0), G(1), G(2)] }); await p.menu('Biblioteca'); await p.menu('Início'); exige(await p.locator(`.aviso-l[data-k="${primeiro}"]`).count() === 0, 'e ele não volta');
    await p.click('[data-novidade="steam:1"]'); await p.rec(sobre('steam:1')); await p.rec(ficha()); exige(await mandou({ acao: 'novidades', id: '620' }), 'o aviso abre as novidades do jogo'); await p.rec({ tipo: 'novidades', app: 620, falhou: false, itens: [{ Titulo: 'Atualização <b>1.4</b>', Texto: 'Um texto comprido com várias linhas.\n'.repeat(20), Url: 'https://store.steampowered.com/x', Quando: agora - 90000, Patch: true }, { Titulo: 'Curta', Texto: 'Só isso.', Url: 'https://store.steampowered.com/y', Quando: agora - 990000, Patch: false }] }); exige(await p.locator('.card [data-noticia]').count() === 2 && await p.locator('#pag .card h2 b').count() === 0, 'e mostra o que o estúdio publicou'); await p.evaluate(() => document.querySelector('.abinhas').scrollIntoView()); await o3('novidades');
    await p.click('.abinhas [data-ficha=geral]'); await p.click('[data-estudio="Editora"]'); exige(await mandou({ acao: 'loja-lista', id: 'estudio:Editora' }), 'o nome da distribuidora abre os jogos dela'); await p.rec({ tipo: 'loja-lista', chave: 'estudio:Editora', ordem: '', promo: false, total: 9, itens: varios(400, 9) }); exige(/Editora/.test(await p.textContent('.rola h2')), 'com o nome em cima'); await o3('estudio'); await p.keyboard.press('Escape'); exige(await p.locator('.heroi').count() === 1, 'e voltar cai no jogo');
    // espaço em disco
    await p.menu('Biblioteca'); await p.click('[data-menu=ordem]'); await p.click('.menu >> text=Espaço em disco'); const g = await p.evaluate(() => [...document.querySelectorAll('.grade > *')].map((e) => e.classList.contains('divide') ? e.firstChild.textContent.trim() : e.dataset.abre)); const J = jogos(40), dentro = g.slice(1, g.indexOf('Não instalados')).map((i) => J.find((j) => j.id === i)), fora = g.slice(g.indexOf('Não instalados') + 1).map((i) => J.find((j) => j.id === i).nome);
    exige(g[0] === 'Instalados' && dentro.every((j, i) => j.instalado && (!i || dentro[i - 1].tamanho >= j.tamanho)), 'instalados do maior para o menor'); exige(fora.length > 5 && fora.join() === [...fora].sort((a, b) => a.localeCompare(b, 'pt-BR')).join(), 'os outros em ordem alfabética'); exige(/GB/.test(await p.textContent('.item small')), 'cada um mostra quanto ocupa'); await o3('espaco');
    // símbolo da loja e menu do jogo
    exige(await p.locator('.item[data-abre="gog:4"] .lojinhas [aria-label=GOG]').count() === 1, 'a capa tem o símbolo da loja'); await p.click('.item[data-abre="steam:1"]', { button: 'right' }); await o3('menu-jogo'); await p.click('text=Verificar arquivos'); exige(await mandou({ acao: 'verificar', id: 'steam:1' }), 'verificar arquivos'); await p.click('.item[data-abre="steam:1"]', { button: 'right' }); await p.click('.menu >> text=Ver na Loja'); exige(await mandou({ acao: 'ver-na-loja', id: 'steam:1' }), 'pede a página na Loja'); await p.rec({ tipo: 'abrir-produto', id: 'p1', nome: 'x' }); await p.rec(produto('p1')); exige(await p.locator('.compra').count() === 1, 'e ela abre'); await p.keyboard.press('Escape');
    // avulsos
    await p.click('[data-jogo=avulso-escolher]'); exige(await p.isDisabled('[data-jogo=avulso-escolher]'), 'o botão espera a escolha'); await p.rec({ tipo: 'fim', acao: 'avulso-escolher' }); await p.rec({ tipo: 'avulso', nome: 'Meu Jogo' }); await o3('avulso'); await p.fill('#nome', 'Meu Jogo Antigo'); await p.keyboard.press('Enter'); exige(await mandou({ acao: 'avulso-por', nome: 'Meu Jogo Antigo' }), 'adiciona com o nome escolhido');
    const com = { ...bib(40), jogos: [...jogos(40), { id: 'avulso:a1', nome: 'Meu Jogo Antigo', loja: 'Avulsos', direta: false, instalado: true, tamanho: 0, minutos: 0, ultima: 0, estudio: '', ano: 0, capa: '', larga: '' }] }; await p.rec(com); await p.rec({ tipo: 'ir', tela: 'jogo', jogo: 'avulso:a1' }); exige(/Meu Jogo Antigo/.test(await p.textContent('h1')), 'e abre a página dele'); await o3('avulso-jogo'); await p.click('.mais'); exige(!/Desinstalar/.test(await p.textContent('.menu')), 'avulso não oferece desinstalar'); await p.click('.menu >> text=Tirar da biblioteca'); exige(await mandou({ acao: 'avulso-tirar', id: 'avulso:a1' }) && /arquivos continuam/.test(await p.textContent('#aviso')), 'tirar não apaga nada, e diz isso'); await p.click('text=Desfazer'); exige(await mandou({ acao: 'avulso-devolver' }), 'e dá para desfazer');
    await p.menu('Ajustes'); await p.click('.sec >> text=Lojas'); await p.rec({ tipo: 'avulsos', pasta: 'D:\\Jogos\\Uma pasta com um nome bem comprido que não cabe\\Avulsos' }); await p.evaluate(() => { document.querySelector('.rola').scrollTop = 1e4; }); await o3('avulsos-ajuste');
    // sugestões
    await p.menu('Loja'); const sug = () => p.getAttribute('[data-k=sug] .cartao', 'data-produto'), antes = await sug(); await p.rec({ ...loja, rodada: 2, sugeridos: varios(360, 12) }); exige(await sug() === antes, 'com a Loja aberta as sugestões não trocam sozinhas'); await p.menu('Início'); await p.menu('Loja'); exige(await sug() === 'p360', 'saiu e voltou: aparecem as novas');
    await p.click('[data-vista=breve]'); await p.rec({ tipo: 'loja-lista', chave: 'breve', ordem: '', promo: false, total: 6, itens: varios(420, 6).map((o, i) => ({ ...o, breve: true, corte: 0, sai: i % 2 ? 0 : 1803427200 })) }); exige(/Sai \d+ \S+ 2027/.test(await p.textContent('.grelha')), 'Em breve mostra a data'); await o3('breve'); await p.click('[data-vista=destaques]'); await p.evaluate(() => document.querySelector('.estilos').scrollIntoView({ block: 'center' })); await o3('estilos-imagem'); exige(await p.locator('.estilos button').count() > 10, 'os estilos viraram cartões');
    await p.click('.estilos button >> nth=0'); exige(await mandou({ acao: 'loja-lista', id: await p.evaluate(() => Bib.vista) }), 'e abrem a lista'); await p.click('[data-vista=destaques]'); await p.evaluate(() => { document.querySelector('.rola').scrollTop = 0; });
    await p.click('[data-acao=outras-sugestoes]'); exige(await p.isDisabled('[data-acao=outras-sugestoes]') && await mandou({ acao: 'loja-girar' }), 'o botão Trocar pede outras'); await p.rec({ ...loja, rodada: 3, sugeridos: varios(380, 12) }); exige(await sug() === 'p380' && !await p.isDisabled('[data-acao=outras-sugestoes]'), 'e elas chegam na hora'); await o3('sugestoes');
    await p.click('[data-k=sug] .cartao', { button: 'right' }); await o3('menu-loja'); await p.click('.menu >> text=Pôr nos desejos'); exige(await mandou({ acao: 'desejo', id: 'p380', quer: true }), 'botão direito põe nos desejos'); await p.click('[data-k=sug] .cartao', { button: 'right' }); await p.click('.menu >> text=Tirar dos desejos'); exige(await mandou({ acao: 'desejo', id: 'p380', quer: false }), 'e tira'); await p.click('[data-k=sug] .cartao', { button: 'right' }); await p.click('.menu >> text=Copiar link'); await p.waitForTimeout(80); exige(/copia/i.test(await p.textContent('#aviso')), 'copiar o link responde');
    await p.close();
  }

  console.log('5e. O topo funciona como faixa de título');
  p = await abrir(nav, 1280, 760, bib(20)); const jan = (t) => p.evaluate((x) => window.env.filter((m) => m.tipo === x).length, t);
  for (const t of ['Início', 'Biblioteca', 'Loja', 'Ajustes']) { await p.menu(t); await p.waitForTimeout(80); await p.evaluate(() => { window.env = []; }); await p.mouse.dblclick(900, 8); exige(await jan('janela-tamanho') === 1, t + ': dois cliques no topo mudam o tamanho'); await p.mouse.move(900, 10); await p.mouse.down(); await p.mouse.move(920, 40); await p.mouse.move(940, 60); await p.mouse.up(); exige(await jan('janela-mover') === 1, t + ': segurar o topo e puxar move a janela'); }
  await p.evaluate(() => { window.env = []; }); await p.click('[data-jan=tamanho]'); exige(await jan('janela-tamanho') === 1 && await jan('janela-mover') === 0, 'os botões do topo continuam botões'); await p.close();

  console.log('6. Sem tela que não faz nada, sem susto ao carregar');
  p = await abrir(nav, 1280, 760, null);
  exige(!await p.evaluate(() => /Conectar|Nenhum/.test(document.querySelector('#pag').innerText)), 'enquanto procura os jogos não diz que não tem nenhum');
  await p.foto('procurando'); await p.rec(bib(0, { steam: { instalada: false, conta: '', conectada: false, entrar: false, quando: null } })); await p.foto('vazio'); await p.menu('Biblioteca'); await p.foto('vazio-biblioteca');
  await p.rec(bib(12));
  for (const n of await p.evaluate(() => [...document.querySelectorAll('#abas button')].map((b) => b.getAttribute('aria-label')))) { await p.menu(n); exige(!/ainda não chegou|em breve/i.test(await p.textContent('#app')), `o menu "${n}" leva a uma tela sem função`); await p.keyboard.press('Escape'); }
  await p.menu('Biblioteca'); await p.waitForTimeout(300); exige(await p.evaluate(() => { const e = document.querySelector('.item[data-abre="gog:8"]'); return !e.querySelector('img') && e.querySelector('.semcapa').textContent.trim() !== ''; }), 'capa que não carregou mostra o nome');
  await nav.close();
  console.log(`\n${certos} certos, ${falhas.length} falhas`); process.exit(falhas.length ? 1 : 0);
})().catch((e) => { console.error(e); process.exit(1); });
