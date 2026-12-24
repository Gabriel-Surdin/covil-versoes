// Ícones do menu da barra de tarefas (interface/atalhos): claro para barra escura, escuro para barra clara.
// Uso: node docs/gerar-atalhos.cjs (precisa do playwright-core), depois de docs/gerar-icones.py
const fs = require('fs'), path = require('path'), pw = (() => { try { return require('playwright-core'); } catch { return require('playwright'); } })(), raiz = path.join(__dirname, '..', 'interface'); global.window = {}; require(path.join(raiz, 'icones.js'));
(async () => {
  const nav = await pw.chromium.launch(), p = await nav.newPage(); fs.mkdirSync(path.join(raiz, 'atalhos'), { recursive: true });
  for (const n of ['house', 'squares-four', 'storefront', 'gift', 'download-simple', 'television-simple', 'gear-six', 'arrows-clockwise', 'power']) for (const [t, c] of [['claro', '#f2f2f2'], ['escuro', '#1d1d1d']]) {
    const l = []; for (const s of [16, 20, 24, 32, 48]) { await p.setViewportSize({ width: s, height: s }); await p.setContent(`<style>*{margin:0}</style><svg style="display:block" width="${s}" height="${s}" viewBox="0 0 256 256" fill="${c}"><path d="${window.ICONES[n]}"/></svg>`); l.push([s, await p.screenshot({ omitBackground: true })]); }
    const cab = Buffer.alloc(6 + 16 * l.length); cab.writeUInt16LE(1, 2); cab.writeUInt16LE(l.length, 4); let em = cab.length; l.forEach(([s, b], i) => { const o = 6 + 16 * i; cab[o] = s; cab[o + 1] = s; cab.writeUInt16LE(1, o + 4); cab.writeUInt16LE(32, o + 6); cab.writeUInt32LE(b.length, o + 8); cab.writeUInt32LE(em, o + 12); em += b.length; });
    fs.writeFileSync(path.join(raiz, 'atalhos', `${n}-${t}.ico`), Buffer.concat([cab, ...l.map((x) => x[1])]));
  }
  await nav.close();
})();
