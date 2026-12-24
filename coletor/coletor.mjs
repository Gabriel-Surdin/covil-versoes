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
// os mais vendidos e os lançamentos da Steam (listas públicas da loja). Se a Steam falhar, os preços saem do mesmo jeito
const STEAM = process.env.STEAM_BASE || 'https://api.steampowered.com', VITRINE = process.env.STEAM_BASE || 'https://store.steampowered.com';
async function steam(u, q) { for (let t = 0; ; t++) try { const r = await fetch(u + (q ? '?input_json=' + encodeURIComponent(JSON.stringify(q)) : ''), { headers: { 'User-Agent': 'Covil (coletor de precos)' }, signal: AbortSignal.timeout(40000) }); if (!r.ok) throw new Error('respondeu ' + r.status); await espera(250); return await r.json(); } catch (e) { if (t >= 3) throw e; await espera(4000 * (t + 1)); } }
const pt = { language: 'brazilian', country_code: 'BR', steam_realm: 1 }, vendidos = [], novos = [];
try { for (const x of (await steam(STEAM + '/IStoreTopSellersService/GetWeeklyTopSellers/v1/', { country_code: 'BR', context: pt, page_start: 0, page_count: 100 })).response?.ranks || []) if (x.appid) vendidos.push(+x.appid); } catch (e) { console.log('::warning::sem os mais vendidos da semana: ' + e.message); }
try { const f = await steam(VITRINE + '/api/featuredcategories/?cc=br&l=brazilian'); for (const x of f.top_sellers?.items || []) if (x.type === 0) vendidos.push(+x.id); for (const k of ['new_releases', 'specials']) for (const x of f[k]?.items || []) if (x.type === 0) novos.push(+x.id); } catch (e) { console.log('::warning::sem os destaques da Steam: ' + e.message); }
const deApp = new Map();
try { for (const l of lotes([...new Set([...vendidos, ...novos])], 1000)) for (const [a, id] of Object.entries(await pedir('/lookup/id/shop/61/v1', {}, l.map((x) => 'app/' + x)) || {})) if (id) { const app = +a.slice(4); deApp.set(app, id); if (!jogos.has(id)) jogos.set(id, { nome: '', extra: 0, pop: 2 * MAX + jogos.size, app }); } } catch (e) { console.log('::warning::' + e.message); }
const ids = [...jogos.keys()];
// 3. número de cada um na Steam (para capa, descrição e saber o que a pessoa já tem)
try { for (const l of lotes(ids, 1000)) { const r = await pedir('/lookup/shop/61/id/v1', {}, l); for (const [id, v] of Object.entries(r || {})) { const a = (v || []).find((x) => /^app\/\d+$/.test(x)); if (a) jogos.get(id).app = +a.slice(4); } } } catch (e) { console.log('::warning::sem o número da Steam: ' + e.message); }
// ficha curta de cada jogo: foto, estilos, nota, lançamento e se é adulto. Assim o Covil monta a Loja sem perguntar nada
const casas = [], numCasa = new Map(), fichas = new Map(), estilos = {}; let nomesDosEstilos = {};
try { nomesDosEstilos = Object.fromEntries((await steam(VITRINE + '/tagdata/populartags/brazilian')).map((x) => [x.tagid, x.name])); } catch (e) { console.log('::warning::sem o nome dos estilos: ' + e.message); }
try {
  for (const l of lotes([...new Set([...jogos.values()].map((g) => g.app).filter(Boolean))], 100)) for (const n of (await steam(STEAM + '/IStoreBrowseService/GetItems/v1/', { ids: l.map((appid) => ({ appid })), context: pt, data_request: { include_assets: true, include_release: true, include_reviews: true, include_basic_info: true, include_tag_count: 8 } })).response?.store_items || []) {
    if (!n || !n.appid || !n.name) continue; const a = n.assets || {}, r = n.reviews?.summary_filtered || {}, m = String(a.asset_url_format || ''), tg = (n.tags ? [...n.tags].sort((x, y) => (y.weight || 0) - (x.weight || 0)).map((x) => x.tagid) : n.tagids || []).filter((x) => nomesDosEstilos[x]).slice(0, 7);
    const casa = [...new Set([...(n.basic_info?.developers || []), ...(n.basic_info?.publishers || [])].map((x) => String(x?.name || '').trim()).filter(Boolean))].slice(0, 5).map((x) => { if (!numCasa.has(x)) { numCasa.set(x, casas.length); casas.push(x); } return numCasa.get(x); });
    fichas.set(n.appid, { casa, nome: n.name, tipo: n.type, foto: m.startsWith(`steam/apps/${n.appid}/`) && a.header ? a.header : '', tags: tg, nota: r.percent_positive | 0, votos: r.review_count | 0, dia: Math.floor((n.release?.steam_release_date || 0) / 86400), marca: ((n.content_descriptorids || []).some((x) => x === 3 || x === 4) ? 1 : 0) + (n.release?.is_coming_soon ? 2 : 0) });
  }
} catch (e) { console.log('::warning::fichas da Steam incompletas: ' + e.message); }
// 4. preços
const fatias = {}, indice = [];
for (const l of lotes(ids, 200)) for (const p of await pedir('/games/prices/v3', { country: 'BR', shops, vouchers: 'true' }, l)) {
  const g = jogos.get(p.id); if (!g) continue; const f = fichas.get(g.app) || { tags: [] }; if (!g.nome) { if (!f.nome || f.tipo !== 0) continue; g.nome = f.nome; } if (f.tipo === 4) g.extra = 1;
  const of = (p.deals || []).filter((d) => d.shop && lojas.has(+d.shop.id) && d.price && d.price.currency === 'BRL' && /^https:\/\//.test(d.url || '')).map((d) => [+d.shop.id, cent(d.price), cent(d.regular), d.cut | 0, d.url, d.voucher || '', seg(d.expiry), (d.drm || []).map((x) => String(x?.name || '')).filter(Boolean).slice(0, 3).join(', ')]).sort((a, b) => a[1] - b[1]);
  if (!of.length) continue; const h = p.historyLow || {}, m = of[0]; (fatias[p.id.slice(-2)] ??= {})[p.id] = of;
  indice.push([p.id, g.app || 0, g.nome, g.extra, m[1], m[2], m[3], m[0], cent(h.all), cent(h.y1), cent(h.m3), g.pop, g.soBusca ? 0 : m[6], f.foto || '', f.tags, f.nota || 0, f.votos || 0, f.dia || 0, f.marca || 0, f.casa || []]); for (const x of f.tags) estilos[x] = nomesDosEstilos[x];
}
if (indice.length < (+process.env.MINIMO || 500)) throw new Error('Vieram poucos jogos (' + indice.length + '): não publico');
const gravar = (f, o) => { fs.mkdirSync(path.dirname(path.join(SAIDA, f)), { recursive: true }); fs.writeFileSync(path.join(SAIDA, f), zlib.gzipSync(JSON.stringify(o), { level: 9 })); };
gravar('indice.json.gz', { v: 1, quando: new Date().toISOString(), lojas: Object.fromEntries(lojas), estilos, casas, vendidos: [...new Set(vendidos)].map((a) => deApp.get(a)).filter((x) => fatias[x?.slice(-2)]?.[x]), jogos: indice.sort((a, b) => a[11] - b[11]) });
for (const [k, v] of Object.entries(fatias)) gravar('j/' + k + '.json.gz', v);
fs.writeFileSync(path.join(SAIDA, 'LEIA-ME.md'), 'Preços para o Covil, atualizados sozinhos. Dados do [IsThereAnyDeal](https://isthereanydeal.com/), com permissão.\n');
console.log(`${indice.length} jogos, ${Object.keys(fatias).length} arquivos, ${pedidos} pedidos, lojas: ${[...new Set(lojas.values())].join(', ')}, com número da Steam: ${indice.filter((i) => i[1]).length}, com ficha: ${indice.filter((i) => i[14].length).length}, com foto: ${indice.filter((i) => i[13]).length}, com estúdio: ${indice.filter((i) => i[19].length).length}, vendidos: ${vendidos.length}, novos: ${novos.length}`);
