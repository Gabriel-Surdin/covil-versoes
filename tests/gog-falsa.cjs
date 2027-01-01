// Lojas de mentira neste PC, só para o teste. GOG: conta com 2 jogos, um deles com instalador de verdade e um arquivo grande, devagar.
const http = require('http'), fs = require('fs'), path = require('path'), crypto = require('crypto');
const setup = fs.readFileSync(process.argv[2]), bin = crypto.randomBytes(48e6), notas = path.join(path.dirname(process.argv[2]), 'pedidos.txt'); fs.writeFileSync(notas, '');
const A = { 'setup_falso.exe': setup, 'setup_falso-1.bin': bin, 'setup_pacote.exe': setup }, conta = (r) => r.headers.authorization === 'Bearer acesso-falso';
const arq = (n) => ({ id: n, size: A[n].length, downlink: 'https://api.gog.com/link/' + n });
http.createServer((q, r) => {
  const u = new URL(q.url, 'http://x'), p = u.pathname, j = (o, c = 200) => { r.writeHead(c, { 'content-type': 'application/json' }); r.end(JSON.stringify(o)); }, eu = 'https://';
  if (p === '/auth.gog.com/auth') { r.writeHead(302, { location: '/embed.gog.com/on_login_success?origin=client&code=codigo-falso' }); return r.end(); }
  if (p === '/auth.gog.com/token') return u.searchParams.get('code') === 'codigo-falso' || u.searchParams.get('refresh_token') === 'renova-falso' ? j({ access_token: 'acesso-falso', refresh_token: 'renova-falso', expires_in: 3600 }) : j({}, 400);
  if (p === '/embed.gog.com/account/getFilteredProducts') return conta(q) ? j({ totalPages: 2, products: [u.searchParams.get('page') === '1' ? { id: 1001, title: 'Jogo Falso', image: '' } : { id: 1002, title: 'Outro: "Jogo" <b>', image: '' }] }) : j({}, 401);
  if (p.startsWith('/api.gog.com/v2/games/')) return p.endsWith('1001') ? j({ _links: {}, _embedded: { developers: [{ name: 'Estúdio Falso' }], product: { globalReleaseDate: '2021-05-01T00:00:00+03:00' } } }) : j({}, 404);
  if (p === '/api.gog.com/products/1001') return conta(q) ? j({ downloads: { installers: [{ os: 'windows', language: 'en', files: Object.keys(A).filter((n) => !n.includes('pacote')).map(arq) }], language_packs: [{ os: 'windows', language: 'de', files: [] }, { os: 'windows', language: 'br', files: ['setup_pacote.exe'].map(arq) }] } }) : j({}, 401);
  if (p.startsWith('/api.gog.com/link/')) { const n = p.split('/').pop(); return j({ downlink: eu + 'cdn.gog.com/' + n, checksum: eu + 'cdn.gog.com/' + n + '.xml' }); }
  if (p.endsWith('.xml')) { const n = path.basename(p, '.xml'); return r.end(`<file name="${n}" md5="${crypto.createHash('md5').update(A[n]).digest('hex')}"/>`); }
  if (p.startsWith('/cdn.gog.com/')) {
    const b = A[p.split('/').pop()], de = +((q.headers.range || '').match(/bytes=(\d+)-/) || [0, 0])[1]; if (de) fs.appendFileSync(notas, 'continua de ' + de + '\n');
    r.writeHead(de ? 206 : 200, { 'content-length': b.length - de, ...(de ? { 'content-range': `bytes ${de}-${b.length - 1}/${b.length}` } : {}) });
    let i = de; const t = setInterval(() => { r.write(b.subarray(i, i += 4e5)); if (i >= b.length) { clearInterval(t); r.end(); } }, 100); r.on('close', () => clearInterval(t)); return;
  }
  // Preços da Loja, no formato do coletor
  if (p.startsWith('/raw.githubusercontent.com/')) {
    const zlib = require('zlib'), id = (n) => '018d937f-0000-7000-8000-0000000000' + String(n).padStart(2, '0'), J = [[620, 'Portal 2'], [413150, 'Stardew Valley'], [367520, 'Hollow Knight'], [1145360, 'Hades'], [504230, 'Celeste'], [268910, 'Cuphead'], [391540, 'Undertale'], [105600, 'Terraria']];
    const o = p.endsWith('indice.json.gz') ? { v: 1, quando: new Date().toISOString(), lojas: { 61: 'Steam', 50: 'Nuuvem' }, estilos: { 19: 'Ação', 122: 'RPG', 1695: 'Mundo Aberto' }, vendidos: J.map((x, i) => id(i)), jogos: J.map(([a, n], i) => [id(i), a, n, 0, 1249, 2499, 50, 50, 1249, 1249, 1400, i + 1, 0, '', [19, 122, 1695], 95, 5000, Math.floor(Date.now() / 864e5) - 30, 0]) } : Object.fromEntries(J.map((x, i) => [id(i), [[50, 1249, 2499, 50, 'https://isthereanydeal.com/a', '', 0], [61, 2499, 2499, 0, 'https://isthereanydeal.com/b', '', 0]]]).filter(([k]) => k.endsWith(p.split('/').pop().slice(0, 2))));
    r.writeHead(200, { etag: '"a1"' }); return r.end(q.method === 'HEAD' ? undefined : zlib.gzipSync(JSON.stringify(o)));
  }
  if (p === '/api.legendary.gl/v1/sdl/Falso1.json') return j({ 'pt-BR': { name: 'português', tags: ['pt-BR'] }, de: { name: 'Deutsch', tags: ['de-DE'] } });
  // Epic: login que mostra o código no texto da página; promoções grátis. Amazon: login que devolve o código no endereço
  if (p === '/www.epicgames.com/id/login') { r.writeHead(302, { location: '/www.epicgames.com/id/api/redirect?responseType=code' }); return r.end(); }
  if (p === '/www.epicgames.com/id/api/redirect') return j({ redirectUrl: 'https://localhost/launcher/authorized', authorizationCode: 'c0d1g0ep1c', sid: null });
  if (p === '/amazon/ap/signin') { r.writeHead(302, { location: '/amazon/?openid.oa2.authorization_code=codigo-amazon&openid.mode=id_res' }); return r.end(); }
  const dia = (n) => new Date(Date.now() + n * 864e5).toISOString(), promo = (n, de, ate) => [{ promotionalOffers: [{ startDate: dia(de), endDate: dia(ate), discountSetting: { discountType: 'PERCENTAGE', discountPercentage: n } }] }];
  if (p.endsWith('/freeGamesPromotions')) return j({ data: { Catalog: { searchStore: { elements: [
    { id: 'a', title: 'Grátis de Hoje', keyImages: [], catalogNs: { mappings: [{ pageType: 'productHome', pageSlug: 'gratis-de-hoje' }] }, promotions: { promotionalOffers: promo(0, -1, 5), upcomingPromotionalOffers: [] } },
    { id: 'b', title: 'Grátis Semana que Vem', keyImages: [], productSlug: 'semana/home', promotions: { promotionalOffers: [], upcomingPromotionalOffers: promo(0, 5, 12) } },
    { id: 'c', title: 'Só com Desconto', keyImages: [], promotions: { promotionalOffers: promo(40, -1, 5), upcomingPromotionalOffers: [] } }, { id: 'd', title: 'Sem Promoção', promotions: null }] } } } });
  if (p === '/www.gamerpower.com/api/giveaways') return j([
    { id: 1, title: 'Brinde da Steam (Steam) Giveaway', platforms: 'PC, Steam', status: 'Active', end_date: 'N/A', open_giveaway_url: 'https://www.gamerpower.com/open/x', instructions: '' },
    { id: 2, title: 'Grátis de Hoje (Epic Games) Giveaway', platforms: 'PC, Epic Games Store', status: 'Active', end_date: '2030-01-01 23:59:00', open_giveaway_url: 'https://www.gamerpower.com/open/y', instructions: '' },
    { id: 3, title: 'Chave Suspeita Giveaway', platforms: 'PC, DRM-Free', status: 'Active', end_date: 'N/A', open_giveaway_url: 'https://www.gamerpower.com/open/z', instructions: '' }]);
  j({}, 404);
}).listen(8099, '127.0.0.1');
