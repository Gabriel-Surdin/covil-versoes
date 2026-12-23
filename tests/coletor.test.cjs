// O coletor contra um IsThereAnyDeal de mentira, no formato da documentação deles
const t = require('node:test'), a = require('node:assert/strict'), http = require('http'), fs = require('fs'), os = require('os'), path = require('path'), zlib = require('zlib'), { execFile } = require('child_process');
const id = (n) => '018d937f-0000-7000-8000-' + String(n).padStart(12, '0'), R = (v) => ({ amount: v, amountInt: Math.round(v * 100), currency: 'BRL' });
const jogos = Array.from({ length: 30 }, (_, i) => ({ position: i + 1, id: id(i + 1), slug: 'j' + i, title: 'Jogo ' + (i + 1), type: i === 4 ? 'dlc' : i === 5 ? 'package' : 'game', mature: i === 6, count: 9 }));
t('coletor', async () => {
  let tropecou = false;
  const s = http.createServer(async (q, r) => {
    const u = new URL(q.url, 'http://x'); let b = ''; for await (const c of q) b += c; const j = (o, c = 200, h = {}) => { r.writeHead(c, h); r.end(JSON.stringify(o)); };
    if (q.headers['itad-api-key'] !== 'k') return j({}, 403);
    if (u.pathname === '/service/shops/v1') return j([{ id: 61, title: 'Steam' }, { id: 16, title: 'Epic Game Store' }, { id: 50, title: 'Nuuvem' }, { id: 7, title: 'Loja Estranha' }]);
    if (u.pathname === '/stats/most-popular/v1') { if (!tropecou) { tropecou = true; return j({}, 429, { 'retry-after': '1' }); } return j(jogos); }
    if (u.pathname.startsWith('/stats/')) return j([{ id: id(98), title: 'Muito Desejado', type: 'game', mature: false }]);
    if (u.pathname === '/lookup/id/shop/61/v1') return j(Object.fromEntries(JSON.parse(b).map((x) => [x, x === 'app/413150' ? id(97) : x === 'app/367520' ? id(1) : null])));
    if (u.pathname === '/deals/v2') return j({ nextOffset: 1, hasMore: false, list: [{ id: id(99), title: 'Só na Promoção', type: 'game', mature: false }] });
    if (u.pathname === '/lookup/shop/61/id/v1') return j(Object.fromEntries(JSON.parse(b).map((x, i) => [x, i === 0 ? ['sub/9', 'app/620'] : i === 1 ? null : ['app/' + (1000 + i)]])));
    if (u.pathname === '/games/prices/v3') { a.equal(u.searchParams.get('shops'), '16,50,61'.split(',').sort((x, y) => 0).join(',') && u.searchParams.get('shops')); return j(JSON.parse(b).map((x, i) => ({ id: x, historyLow: { all: R(9.99), y1: R(12), m3: null }, deals: i === 2 ? [] : [{ shop: { id: 61, name: 'Steam' }, price: R(50), regular: R(100), cut: 50, voucher: null, url: 'https://itad.link/a', expiry: '2030-01-01T00:00:00Z' }, { shop: { id: 50, name: 'Nuuvem' }, price: R(39.9), regular: R(100), cut: 60, voucher: 'X10', url: 'https://itad.link/b', expiry: null }, { shop: { id: 7, name: 'Loja Estranha' }, price: R(1), regular: R(2), cut: 50, url: 'https://x/y' }] }))); }
    j({}, 404);
  }).listen(0); await new Promise((r) => s.once('listening', r));
  const d = fs.mkdtempSync(path.join(os.tmpdir(), 'col')), roda = (env) => new Promise((r) => execFile(process.execPath, [path.join(__dirname, '..', 'coletor', 'coletor.mjs'), d], { env: { ...process.env, ITAD_BASE: 'http://127.0.0.1:' + s.address().port, MINIMO: 5, ...env } }, (e, o, x) => r([e ? e.code : 0, o + x])));
  const [c, saida] = await roda({ ITAD_KEY: 'k' }); a.equal(c, 0, saida); const le = (f) => JSON.parse(zlib.gunzipSync(fs.readFileSync(path.join(d, f)))), i = le('indice.json.gz');
  a.equal(i.jogos.length, 30); const sv = i.jogos.find((x) => x[0] === id(97)); a.equal(sv[2], 'Stardew Valley'); a.ok(sv[1] > 0); a.equal(sv[12], 0); a.ok(i.jogos.some((x) => x[2] === 'Muito Desejado')); a.deepEqual(i.jogos[0].slice(0, 12), [id(1), 620, 'Jogo 1', 0, 3990, 10000, 60, 50, 999, 1200, 0, 1]); a.equal(i.lojas['50'], 'Nuuvem'); a.ok(!i.lojas['7']); a.ok(i.jogos.some((x) => x[2] === 'Só na Promoção')); a.ok(!i.jogos.some((x) => ['Jogo 6', 'Jogo 7', 'Jogo 3'].includes(x[2])));
  const of = le('j/01.json.gz')[id(1)]; a.equal(of.length, 2); a.deepEqual(of[0], [50, 3990, 10000, 60, 'https://itad.link/b', 'X10', 0]); a.ok(!fs.readFileSync(path.join(d, 'indice.json.gz')).includes('"k"'));
  a.equal((await roda({ ITAD_KEY: '' }))[0], 2); a.notEqual((await roda({ ITAD_KEY: 'errada' }))[0], 0); s.close();
});
