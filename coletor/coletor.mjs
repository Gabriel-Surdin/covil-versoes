// Coletor de preços: pergunta ao IsThereAnyDeal o preço dos jogos mais procurados e deixa arquivos prontos para o Covil baixar.
// Roda no GitHub (.github/workflows/coletor.yml) com a chave no segredo ITAD_KEY; a chave nunca vai para o app nem para os arquivos.
// Saída: <pasta>/indice.json.gz (todos os jogos) e <pasta>/j/<2 últimas letras do número>.json.gz (ofertas de cada um).
// Limite deles: 1000 pedidos a cada 5 minutos. Uma rodada usa por volta de 150.
import fs from 'node:fs'; import path from 'node:path'; import zlib from 'node:zlib';
const CHAVE = process.env.ITAD_KEY, BASE = process.env.ITAD_BASE || 'https://api.isthereanydeal.com', SAIDA = process.argv[2] || 'dados', MAX = +(process.env.MAX || 10000);
if (!CHAVE) { console.error('Falta o segredo ITAD_KEY'); process.exit(2); }
// Só lojas oficiais que vendem no Brasil: as dos launchers e a Nuuvem
const OFICIAIS = [[/^steam$/i, 'Steam'], [/^epic game/i, 'Epic'], [/^gog/i, 'GOG'], [/^nuuvem$/i, 'Nuuvem'], [/^ubisoft/i, 'Ubisoft'], [/^(ea store|ea app|origin)$/i, 'EA'], [/^microsoft store$/i, 'Microsoft']];
const espera = (ms) => new Promise((r) => setTimeout(r, ms)); let pedidos = 0;
async function pedir(rota, q = {}, corpo) {
  const u = new URL(BASE + rota); for (const [k, v] of Object.entries(q)) u.searchParams.set(k, v);
  for (let t = 0; ; t++) {
    pedidos++; let r; try { r = await fetch(u, { method: corpo ? 'POST' : 'GET', headers: { 'ITAD-API-Key': CHAVE, 'User-Agent': 'Covil (coletor de precos)', ...(corpo ? { 'Content-Type': 'application/json' } : {}) }, body: corpo && JSON.stringify(corpo), signal: AbortSignal.timeout(60000) }); } catch (e) { if (t < 4) { await espera(3000 * (t + 1)); continue; } throw e; }
    if (r.ok) { await espera(120); return r.json(); }
    if (r.status === 401 || r.status === 403) throw new Error('O IsThereAnyDeal recusou a chave (' + r.status + ') em ' + rota);
    if (t >= 5 || (r.status < 500 && r.status !== 429)) throw new Error(rota + ' respondeu ' + r.status); await espera(1000 * Math.min(310, +r.headers.get('retry-after') || 5 * (t + 1)));
  }
}
const lotes = (l, n) => Array.from({ length: Math.ceil(l.length / n) }, (_, i) => l.slice(i * n, i * n + n)), cent = (p) => p && Number.isFinite(p.amountInt) ? p.amountInt : p && Number.isFinite(p.amount) ? Math.round(p.amount * 100) : 0, seg = (d) => d ? Math.floor(Date.parse(d) / 1000) || 0 : 0;

// 1. quais lojas
const lojas = new Map(); for (const s of await pedir('/service/shops/v1', { country: 'BR' })) { const o = OFICIAIS.find(([re]) => re.test(s.title || s.name || '')); if (o) lojas.set(+s.id, o[1]); }
if (!lojas.size) throw new Error('Nenhuma loja reconhecida'); const shops = [...lojas.keys()].join(',');
// 2. quais jogos: os que mais gente tem ou deseja, mais as promoções do momento
const jogos = new Map(), por = (g, pop) => { if (!g || !g.id || !g.title || g.mature || !['game', 'dlc', null, undefined].includes(g.type) || jogos.has(g.id)) return; jogos.set(g.id, { nome: g.title, extra: g.type === 'dlc' ? 1 : 0, pop }); };
for (let i = 0; i < MAX; i += 500) { const l = await pedir('/stats/most-popular/v1', { offset: i, limit: 500 }); l.forEach((g, k) => por(g, g.position || i + k + 1)); if (l.length < 500) break; }
for (const sort of ['-trending', '-cut']) for (let o = 0, n = 0; n < 10; n++) { const r = await pedir('/deals/v2', { country: 'BR', shops, limit: 200, offset: o, sort, mature: 'false' }); (r.list || []).forEach((g) => por(g, MAX + jogos.size)); if (!r.hasMore) break; o = r.nextOffset; }
// a lista de mais populares deles para em 1000: completa com os mais desejados, os que mais gente tem e os jogos da lista de saves (mesmo sem promoção)
for (const [k, rota] of ['/stats/most-waitlisted/v1', '/stats/most-collected/v1'].entries()) try { for (let i = 0; i < MAX; i += 500) { const l = await pedir(rota, { offset: i, limit: 500 }); l.forEach((g, n) => por(g, 1000 * (k + 1) + i + n + 1)); if (l.length < 500) break; } } catch (e) { console.log('::warning::' + e.message); }
try {
  const nomes = new Map(); for (const j of JSON.parse(zlib.gunzipSync(fs.readFileSync(new URL('../app/Covil/saves.json.gz', import.meta.url))))) if (j.s && j.s[0]) nomes.set('app/' + j.s[0], j.n);
  for (const l of lotes([...nomes.keys()], 1000)) for (const [a, id] of Object.entries(await pedir('/lookup/id/shop/61/v1', {}, l) || {})) if (id && !jogos.has(id) && nomes.has(a)) jogos.set(id, { nome: nomes.get(a), extra: 0, pop: 2 * MAX + jogos.size, app: +a.slice(4), soBusca: true });
} catch (e) { console.log('::warning::sem os jogos da lista de saves: ' + e.message); }
const ids = [...jogos.keys()];
// 3. número de cada um na Steam (para capa, descrição e saber o que a pessoa já tem)
try { for (const l of lotes(ids, 1000)) { const r = await pedir('/lookup/shop/61/id/v1', {}, l); for (const [id, v] of Object.entries(r || {})) { const a = (v || []).find((x) => /^app\/\d+$/.test(x)); if (a) jogos.get(id).app = +a.slice(4); } } } catch (e) { console.log('::warning::sem o número da Steam: ' + e.message); }
// 4. preços
const fatias = {}, indice = [];
for (const l of lotes(ids, 200)) for (const p of await pedir('/games/prices/v3', { country: 'BR', shops, vouchers: 'true' }, l)) {
  const g = jogos.get(p.id); if (!g) continue;
  const of = (p.deals || []).filter((d) => d.shop && lojas.has(+d.shop.id) && d.price && d.price.currency === 'BRL' && /^https:\/\//.test(d.url || '')).map((d) => [+d.shop.id, cent(d.price), cent(d.regular), d.cut | 0, d.url, d.voucher || '', seg(d.expiry)]).sort((a, b) => a[1] - b[1]);
  if (!of.length) continue; const h = p.historyLow || {}, m = of[0]; (fatias[p.id.slice(-2)] ??= {})[p.id] = of;
  indice.push([p.id, g.app || 0, g.nome, g.extra, m[1], m[2], m[3], m[0], cent(h.all), cent(h.y1), cent(h.m3), g.pop, g.soBusca ? 0 : m[6]]);
}
if (indice.length < (+process.env.MINIMO || 500)) throw new Error('Vieram poucos jogos (' + indice.length + '): não publico');
const gravar = (f, o) => { fs.mkdirSync(path.dirname(path.join(SAIDA, f)), { recursive: true }); fs.writeFileSync(path.join(SAIDA, f), zlib.gzipSync(JSON.stringify(o), { level: 9 })); };
gravar('indice.json.gz', { v: 1, quando: new Date().toISOString(), lojas: Object.fromEntries(lojas), jogos: indice.sort((a, b) => a[11] - b[11]) });
for (const [k, v] of Object.entries(fatias)) gravar('j/' + k + '.json.gz', v);
fs.writeFileSync(path.join(SAIDA, 'LEIA-ME.md'), 'Preços para o Covil, atualizados sozinhos. Dados do [IsThereAnyDeal](https://isthereanydeal.com/), com permissão.\n');
console.log(`${indice.length} jogos, ${Object.keys(fatias).length} arquivos, ${pedidos} pedidos, lojas: ${[...new Set(lojas.values())].join(', ')}, com número da Steam: ${indice.filter((i) => i[1]).length}`);
