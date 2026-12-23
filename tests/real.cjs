// Mexe na página de verdade, dentro do Covil aberto no Windows de teste (porta de depuração ligada só pelo teste).
// Uso: node tests/real.cjs <pasta das fotos> <parte>
const pw = require('playwright-core'), path = require('path'); const [, , fotos, parte] = process.argv;
(async () => {
  let nav; for (let i = 0; i < 20 && !nav; i++) try { nav = await pw.chromium.connectOverCDP('http://127.0.0.1:9333'); } catch { await new Promise((r) => setTimeout(r, 1000)); }
  let p; for (let i = 0; i < 40 && !p; i++) { p = nav.contexts().flatMap((c) => c.pages()).find((x) => x.url().startsWith('https://covil.app/')); if (!p) await new Promise((r) => setTimeout(r, 500)); }
  p.setDefaultTimeout(20000); const ok = (c, t) => { if (!c) throw new Error('FALHOU: ' + t); console.log('[teste] ok: ' + t); }, foto = async (n) => { await p.waitForTimeout(900); await p.screenshot({ path: path.join(fotos, n + '.png') }); };
  const jogo = async (n) => { await p.click('#abas [aria-label=Biblioteca]'); await p.fill('#filtro', n); await p.click('.item >> nth=0'); await p.waitForSelector('.heroi'); };
  if (parte === 'clica') { await p.click(process.argv[4]); process.exit(0); }
  if (parte === 'loja') {
    const cheias = (sel, w, h) => p.evaluate(([s, w, h]) => { const l = [...document.querySelectorAll(s)]; return l.length > 0 && l.every((x) => { const i = x.querySelector('img.ok') || x; return x.offsetWidth > w && x.offsetHeight > h && i.offsetWidth > w && getComputedStyle(i).opacity === '1'; }); }, [sel, w, h]);
    await p.click('#abas [aria-label=Loja]'); await p.waitForSelector('.bento .quadro'); await p.waitForFunction(() => document.querySelectorAll('.bento img.ok').length === 5 && document.querySelectorAll('.posto img.ok').length > 6); await foto('30-loja');
    ok(await cheias('.bento .quadro', 200, 100) && await cheias('.posto', 80, 40), 'as fotos dos destaques e das filas aparecem'); ok(!(await p.evaluate(() => [...document.querySelectorAll('[data-produto]')].some((x) => /Portal 2/.test(x.textContent)))), 'a Loja não oferece o que a pessoa já tem');
    await p.click('[data-vista=ofertas]'); await p.waitForFunction(() => document.querySelectorAll('.cartao img.ok').length === 7); await foto('30b-ofertas'); ok(await cheias('.cartao .foto', 200, 90), 'e as da lista de ofertas também');
    await p.fill('#buscaloja', 'stardew'); await p.waitForFunction(() => document.querySelectorAll('.cartao').length === 1); await p.click('.cartao'); await p.waitForSelector('.linha .preco');
    const t = await p.textContent('.blocos'); ok(/Nuuvem/.test(t) && /Steam/.test(t) && /Menor da história/.test(t), 'mostra as lojas e o menor preço da história'); ok(await p.evaluate(() => [...document.querySelectorAll('.telas .larga')].every((x) => x.offsetHeight > 90 && x.offsetWidth > 200)), 'as imagens do jogo também'); ok(/análises na Steam/.test(t), 'a descrição e a nota vieram da Steam de verdade'); await foto('31-produto');
    await p.click('[data-deseja]'); await p.fill('#alvo', '10'); await p.keyboard.press('Enter'); await p.waitForTimeout(500); await p.click('[data-acao=voltar]'); await p.click('.campo'); await p.keyboard.press('Escape'); await p.click('[data-vista=desejos]'); await p.waitForFunction(() => /Até R\$\s10,00/.test((document.querySelector('.desejo') || {}).textContent || '')); await p.waitForSelector('.desejo img.ok'); ok(true, 'o desejo com preço aparece na lista'); ok(/Red Dead/.test(await p.textContent('.lista')) && await p.locator('.desejo').count() === 2, 'os desejos da Steam vieram, até o que não está na lista de preços'); await foto('32-desejo');
  } else if (parte === 'saves') {
    await jogo('Portal'); await p.waitForSelector('.versoes'); ok(await p.locator('.versoes .linha').count() === 2, 'a página do jogo mostra as 2 versões do save'); await p.evaluate(() => { document.querySelector('.rola').scrollTop = 1e4; }); await foto('33-saves');
    await p.click('.versoes .linha >> nth=1 >> button'); await p.click('#ok'); await p.waitForFunction(() => /o save voltou/.test(document.querySelector('#aviso').textContent)); ok(true, 'avisou que o save voltou'); await foto('34-save-voltou');
  } else if (parte === 'mau') {
    await jogo('Portal'); await p.waitForFunction(() => /INVASOR/.test((document.querySelector('.versoes') || {}).textContent || '')); await p.click('.linha.destaque button'); await p.click('#ok'); await p.waitForFunction(() => /fora do lugar/.test(document.querySelector('#aviso').textContent)); ok(true, 'recusou o save adulterado'); await foto('35-recusado');
  }
  process.exit(0);
})().catch((e) => { console.log(String(e.message).split('\n')[0]); process.exit(1); });
