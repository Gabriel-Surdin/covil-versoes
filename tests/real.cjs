// Mexe na página de verdade, dentro do Covil aberto no Windows de teste (porta de depuração ligada só pelo teste).
// Uso: node tests/real.cjs <pasta das fotos> <parte>
const pw = require('playwright-core'), path = require('path'); const [, , fotos, parte] = process.argv;
(async () => {
  let nav; for (let i = 0; i < 20 && !nav; i++) try { nav = await pw.chromium.connectOverCDP('http://127.0.0.1:9333'); } catch { await new Promise((r) => setTimeout(r, 1000)); }
  let p; for (let i = 0; i < 40 && !p; i++) { p = nav.contexts().flatMap((c) => c.pages()).find((x) => x.url().startsWith(process.argv[3] === 'no-painel' ? 'https://covil.app/painel' : 'https://covil.app/index')); if (!p) await new Promise((r) => setTimeout(r, 500)); }
  p.setDefaultTimeout(20000); const ok = (c, t) => { if (!c) throw new Error('FALHOU: ' + t); console.log('[teste] ok: ' + t); }, foto = async (n) => { await p.waitForTimeout(900); await p.screenshot({ path: path.join(fotos, n + '.png') }); };
  const jogo = async (n) => { await p.click('#abas [aria-label=Biblioteca]'); await p.click('[data-filtro=todos]'); await p.fill('#filtro', n); await p.click('.item >> nth=0'); await p.waitForSelector('.heroi'); };
  if (parte === 'clica') { await p.click(process.argv[4]); process.exit(0); }
  if (parte === 'loja') {
    const cheias = (sel, w, h) => p.evaluate(([s, w, h]) => { const l = [...document.querySelectorAll(s)]; return l.length > 0 && l.every((x) => { const i = x.querySelector('img.ok') || x; return x.offsetWidth > w && x.offsetHeight > h && i.offsetWidth > w && getComputedStyle(i).opacity === '1'; }); }, [sel, w, h]);
    await p.click('#abas [aria-label=Loja]'); await p.waitForSelector('.bento .quadro'); await p.waitForFunction(() => document.querySelectorAll('.bento img.ok').length === 5 && document.querySelectorAll('.posto img.ok').length > 6); await foto('30-loja');
    ok(await cheias('.bento .quadro', 200, 100) && await cheias('.posto', 80, 40), 'as fotos dos destaques e das filas aparecem'); ok(!(await p.evaluate(() => [...document.querySelectorAll('[data-produto] b[data-dado]')].some((x) => /^Portal 2$/.test(x.textContent.trim())))), 'a Loja não oferece o que a pessoa já tem');
    await p.click('[data-vista=ofertas]'); await p.waitForFunction(() => document.querySelectorAll('.cartao img.ok').length === 7); await foto('30b-ofertas'); ok(await cheias('.cartao .foto', 200, 90), 'e as da lista de ofertas também');
    await p.fill('#buscaloja', 'stardew'); await p.waitForFunction(() => document.querySelectorAll('.cartao').length === 1); await p.click('.cartao'); await p.waitForSelector('.compra .outras .preco');
    const t = await p.textContent('.compra'); ok(/Nuuvem/.test(t) && /Steam/.test(t) && /Menor da história/.test(t), 'mostra as lojas e o menor preço da história');
    await p.waitForSelector('.tiras button'); await p.waitForSelector('.palco img.ok'); ok(await p.locator('.tiras button').count() > 5 && await p.locator('.fatos dt').count() > 5, 'galeria e detalhes vieram da Steam de verdade'); await foto('31-produto');
    await p.click('.palco .cheio'); let toca = 0; for (let i = 0; i < 40 && toca < 1; i++) { await p.waitForTimeout(500); toca = await p.evaluate(() => (document.querySelector('#video') || {}).currentTime || 0); } await foto('31b-video'); ok(toca >= 1, 'o vídeo toca (' + toca.toFixed(1) + ' s)'); await p.click('.tiras button >> nth=-1'); ok(await p.locator('video').count() === 0, 'e para ao trocar');
    await p.click('.abinhas [data-ficha=requisitos]'); await p.waitForSelector('.tabela'); await foto('31c-requisitos'); console.log('[teste] pc: ' + (await p.textContent('.tabela')).slice(0, 300)); await p.click('.abinhas [data-ficha=dlcs]'); await p.waitForSelector('button.desejo'); ok(true, 'as DLCs aparecem'); await p.click('.abinhas [data-ficha=analises]'); await p.waitForSelector('.analise'); ok(await p.locator('.analise').count() >= 5, 'as análises aparecem'); await foto('31d-analises');
    await p.click('[data-deseja]'); await p.fill('#alvo', '10'); await p.keyboard.press('Enter'); await p.waitForTimeout(500); await p.click('[data-acao=voltar]'); await p.click('.campo'); await p.keyboard.press('Escape'); await p.click('[data-vista=desejos]'); await p.waitForFunction(() => /Até R\$\s10,00/.test((document.querySelector('.lista') || {}).textContent || '')); await p.waitForSelector('.desejo img.ok'); ok(true, 'o desejo com preço aparece na lista'); ok(/Red Dead/.test(await p.textContent('.lista')) && await p.locator('.desejo').count() === 2, 'os desejos da Steam vieram, até o que não está na lista de preços'); await foto('32-desejo');
  } else if (parte === 'saves') {
    await jogo('Portal'); await p.waitForSelector('.versoes'); await p.waitForSelector('.abinhas [data-ficha=conquistas]'); await foto('33b-jogo'); ok(await p.locator('.versoes .linha').count() === 2, 'a página do jogo mostra as 2 versões do save'); await p.evaluate(() => { document.querySelector('.rola').scrollTop = 1e4; }); await foto('33-saves');
    await p.click('.versoes .linha >> nth=1 >> button'); await p.click('#ok'); await p.waitForFunction(() => /o save voltou/.test(document.querySelector('#aviso').textContent)); ok(true, 'avisou que o save voltou'); await foto('34-save-voltou');
  } else if (parte === 'novo') {
    await jogo('Portal'); await p.waitForSelector('.abinhas [data-ficha=novidades]'); await p.click('.abinhas [data-ficha=novidades]'); await p.waitForSelector('[data-noticia]'); ok(await p.locator('[data-noticia]').count() > 0 && !/\[\/?(b|h\d|p|list|img|url)[\]=]/i.test(await p.textContent('#pag')), 'as novidades do jogo vêm limpas'); await foto('36-novidades');
    await p.click('#abas [aria-label=Biblioteca]'); await p.fill('#filtro', ''); await p.click('[data-menu=ordem]'); await p.click('.menu >> text=Espaço em disco'); await p.waitForFunction(() => /[MGk]B/i.test(document.querySelector('.item small').textContent)); await foto('36b-espaco'); ok(await p.locator('.lojinhas svg').count() > 2, 'as capas têm o símbolo da loja');
    await p.click('#abas [aria-label="Início"]'); await foto('36c-inicio');
  } else if (parte === 'faz-parte') { await p.click('#abas [aria-label=Biblioteca]'); await p.click('[data-jogo=avulso-escolher]');
  } else if (parte === 'faz-parte-sim') { await p.waitForSelector('.caixa >> text=Usar o SKSE para abrir Portal 2'); await foto('37-faz-parte'); await p.click('#ok');
  } else if (parte === 'abrir-com') {
    await jogo('Portal'); await p.click('.heroi .mais'); await p.click('.menu >> text=Abrir com: SKSE'); await p.waitForSelector('.caixa [data-com="0"][aria-checked=true]'); await foto('37c-abrir-com'); ok(await p.locator('.caixa [data-com]').count() === 2, 'mostra o Original e o SKSE achado na pasta'); await p.keyboard.press('Escape');
  } else if (parte === 'sem-abrir-com') { await jogo('Portal'); await p.click('.heroi .jogar'); await p.waitForSelector('.caixa >> text=Não achei o SKSE'); await foto('37d-sumiu'); await p.click('#ok');
  } else if (parte === 'tv') {
    await p.click('[aria-label="Modo TV"]'); await p.waitForSelector('.tv-inicio'); await p.waitForTimeout(1200); const [l, a, sl, sa] = await p.evaluate(() => [innerWidth, innerHeight, screen.width, screen.height]); ok(l === sl && a === sa, `o Modo TV cobre a tela inteira (${l}x${a})`); await foto('41-tv');
    await p.keyboard.press('PageDown'); await p.waitForSelector('.grade'); await p.keyboard.press('ArrowDown'); await foto('41b-tv-biblioteca'); await p.keyboard.press('Escape'); await p.keyboard.press('Escape'); await p.waitForSelector('.lado .op'); await foto('41d-painel-do-covil'); await p.click('[data-lado=tv]'); await p.waitForSelector('#abas .aba'); await p.waitForTimeout(1200); ok(await p.evaluate(() => innerHeight < screen.height), 'e ao sair a janela volta como era'); await foto('41c-saiu-tv');
  } else if (parte === 'voltar-jogo') { await p.evaluate(() => window.chrome.webview.postMessage({ tipo: 'voltar-jogo' }));
  } else if (parte === 'sai-tv') { await p.keyboard.press('Escape'); await p.click('[data-lado=tv]'); await p.waitForSelector('#abas .aba');
  } else if (parte === 'abre-painel') { await p.evaluate(() => window.chrome.webview.postMessage({ tipo: 'painel' }));
  } else if (parte === 'no-painel') {
    await p.waitForSelector('.op'); if (process.argv[4]) await p.click(`[data-acao=${process.argv[4]}]`); ok(true, 'painel: ' + (process.argv[4] || 'aberto')); process.exit(0);
  } else if (parte === 'classicos') {
    await p.click('#abas [aria-label=Biblioteca]'); await p.fill('#filtro', ''); await p.click('[data-filtro=classicos]'); await p.waitForSelector('.item .capa img.ok'); await foto('38a-classicos'); ok(await p.locator('.item').count() === 2, 'os clássicos têm filtro próprio');
    await p.click('.item >> text=Shadow'); await p.waitForSelector('text=Falta a BIOS'); await foto('38b-sem-bios'); ok(true, 'avisa que falta a BIOS'); await p.click('#abas [aria-label=Ajustes]'); await p.click('.sec >> text=Clássicos'); await p.waitForSelector('text=falta a BIOS'); await foto('38c-ajustes');
  } else if (parte === 'save-classico') {
    await jogo('Jogo de Teste'); await p.click('[data-jogo=save-guardar]'); await p.waitForFunction(() => /Save guardado/.test(document.querySelector('#aviso').textContent)); await p.waitForFunction(() => document.querySelectorAll('.versoes .linha').length >= 2); await foto('40-save-classico'); const v = await p.evaluate(() => { const b = [...document.querySelectorAll('.versoes [data-volta]')].filter((x) => /covil$/.test(x.dataset.volta)); return b[1].dataset.volta; });
    await p.click(`[data-volta="${v}"]`); await p.click('#ok'); await p.waitForFunction(() => /o save voltou/.test(document.querySelector('#aviso').textContent)); ok(true, 'o save do clássico voltou');
  } else if (parte === 'emuladores') { await p.evaluate(() => window.chrome.webview.postMessage({ tipo: 'jogo', acao: 'classico-baixar-tudo' }));
  } else if (parte === 'bandeja') { await p.evaluate(() => window.chrome.webview.postMessage({ tipo: 'menu-bandeja' }));
  } else if (parte === 'mau') {
    await jogo('Portal'); await p.waitForFunction(() => /INVASOR/.test((document.querySelector('.versoes') || {}).textContent || '')); await p.click('.linha.destaque button'); await p.click('#ok'); await p.waitForFunction(() => /fora do lugar/.test(document.querySelector('#aviso').textContent)); ok(true, 'recusou o save adulterado'); await foto('35-recusado');
  }
  process.exit(0);
})().catch((e) => { console.log(String(e.message).split('\n')[0]); process.exit(1); });
