// Covil: compara os requisitos de um jogo com o seu PC e estima a qualidade gráfica (Baixo, Médio, Alto, Ultra).
// É uma estimativa: usa uma tabela de desempenho relativo das placas de vídeo e uma regra simples para os processadores.
(() => {
// Desempenho relativo das placas (aprox. PassMark G3D). Ordem importa: nomes mais específicos primeiro.
const GPU = [
  // NVIDIA RTX 50 / 40 / 30 / 20
  ['rtx 5090', 42000], ['rtx 5080', 36500], ['rtx 5070 ti', 33000], ['rtx 5070', 29000], ['rtx 5060 ti', 25000], ['rtx 5060', 22000], ['rtx 5050', 18000],
  ['rtx 4090', 38500], ['rtx 4080 super', 35000], ['rtx 4080', 34500], ['rtx 4070 ti super', 32000], ['rtx 4070 ti', 31500], ['rtx 4070 super', 30000], ['rtx 4070', 26700], ['rtx 4060 ti', 22500], ['rtx 4060', 19600], ['rtx 4050', 15500],
  ['rtx 3090 ti', 29000], ['rtx 3090', 26500], ['rtx 3080 ti', 26800], ['rtx 3080', 25000], ['rtx 3070 ti', 23500], ['rtx 3070', 22400], ['rtx 3060 ti', 20000], ['rtx 3060', 17000], ['rtx 3050', 12800],
  ['rtx 2080 ti', 21800], ['rtx 2080 super', 19500], ['rtx 2080', 18800], ['rtx 2070 super', 18200], ['rtx 2070', 16000], ['rtx 2060 super', 16000], ['rtx 2060', 14000],
  // NVIDIA GTX
  ['gtx 1660 super', 12700], ['gtx 1660 ti', 12700], ['gtx 1660', 11600], ['gtx 1650 super', 10000], ['gtx 1650', 7800], ['gtx 1630', 5000],
  ['gtx 1080 ti', 18500], ['gtx 1080', 15400], ['gtx 1070 ti', 14500], ['gtx 1070', 13400], ['gtx 1060', 10000], ['gtx 1050 ti', 6000], ['gtx 1050', 4900], ['gt 1030', 2700],
  ['gtx titan x', 13000], ['gtx 980 ti', 13500], ['gtx 980', 11000], ['gtx 970', 9600], ['gtx 960', 6000], ['gtx 950', 5300],
  ['gtx 780 ti', 8600], ['gtx 780', 7600], ['gtx 770', 6000], ['gtx 760', 4900], ['gtx 750 ti', 3900], ['gtx 750', 3300],
  ['gtx 690', 6500], ['gtx 680', 5800], ['gtx 670', 5500], ['gtx 660 ti', 4600], ['gtx 660', 4000], ['gtx 650 ti', 2900], ['gtx 650', 1800],
  ['gtx 580', 4200], ['gtx 570', 3700], ['gtx 560 ti', 3100], ['gtx 560', 2700], ['gtx 550 ti', 1900], ['gtx 480', 3800], ['gtx 470', 3200], ['gtx 460', 2300], ['gts 450', 1400],
  ['gtx 295', 1300], ['gtx 285', 1200], ['gtx 280', 1100], ['gtx 260', 900], ['9800 gt', 650], ['8800 gt', 600],
  // AMD Radeon
  ['rx 9070 xt', 34000], ['rx 9070', 31000], ['rx 9060 xt', 25000],
  ['rx 7900 xtx', 34000], ['rx 7900 xt', 31000], ['rx 7900 gre', 28000], ['rx 7800 xt', 27500], ['rx 7700 xt', 24000], ['rx 7600 xt', 19000], ['rx 7600', 18500],
  ['rx 6950 xt', 28000], ['rx 6900 xt', 26500], ['rx 6800 xt', 25000], ['rx 6800', 22500], ['rx 6750 xt', 20500], ['rx 6700 xt', 19500], ['rx 6700', 18000], ['rx 6650 xt', 17500], ['rx 6600 xt', 17000], ['rx 6600', 15000], ['rx 6500 xt', 8500], ['rx 6400', 6800],
  ['rx 5700 xt', 16600], ['rx 5700', 15000], ['rx 5600 xt', 13000], ['rx 5500 xt', 9000], ['rx 5500', 8500],
  ['radeon vii', 17000], ['vega 64', 13500], ['vega 56', 12500],
  ['rx 590', 9500], ['rx 580', 8800], ['rx 570', 7800], ['rx 560', 3900], ['rx 550', 2900], ['rx 480', 8500], ['rx 470', 7500], ['rx 460', 3800],
  ['r9 fury x', 10500], ['r9 fury', 9800], ['r9 390x', 9300], ['r9 390', 9000], ['r9 380x', 7000], ['r9 380', 6500], ['r9 290x', 8800], ['r9 290', 8300], ['r9 285', 6000], ['r9 280x', 6400], ['r9 280', 5700], ['r9 270x', 5300], ['r9 270', 4900], ['r7 370', 4500], ['r7 265', 4300], ['r7 260x', 3300], ['r7 260', 2900], ['r7 250', 1700],
  ['hd 7970', 6400], ['hd 7950', 5600], ['hd 7870', 5000], ['hd 7850', 4000], ['hd 7790', 3300], ['hd 7770', 2700], ['hd 7750', 2000],
  ['hd 6970', 3700], ['hd 6950', 3300], ['hd 6870', 2900], ['hd 6850', 2500], ['hd 6770', 1600], ['hd 5870', 2800], ['hd 5850', 2400], ['hd 5770', 1500], ['hd 4870', 900], ['hd 4850', 750],
  ['radeon 780m', 7000], ['radeon 760m', 5500], ['radeon 680m', 6000], ['radeon 660m', 4000], ['vega 11', 2700], ['vega 8', 2200],
  // Intel
  ['arc b580', 19000], ['arc b570', 17000], ['arc a770', 16500], ['arc a750', 15000], ['arc a580', 13000], ['arc a380', 6500], ['arc a310', 4500],
  ['iris xe', 2500], ['iris plus', 1600], ['uhd 770', 1700], ['uhd 750', 1500], ['uhd 730', 1300], ['uhd 630', 1350], ['uhd 620', 1050], ['hd 630', 1300], ['hd 620', 1000], ['hd 530', 1100], ['hd 520', 950], ['hd 4600', 750], ['hd 4400', 600], ['hd 4000', 550], ['hd 3000', 300],
];
function gpuNota(txt) {
  const t = ' ' + String(txt || '').toLowerCase().replace(/[®™]/g, '').replace(/(\d)(ti|xtx|xt|super)\b/g, '$1 $2').replace(/\s+/g, ' ') + ' ';
  const achadas = [];
  for (const [n, v] of GPU) {
    const i = t.indexOf(n); if (i < 0) continue;
    const dep = t.slice(i + n.length, i + n.length + 8);
    if (/^\s*(ti|xt|super)\b/.test(dep) && !/ti|xt|super/.test(n)) continue; // "1070" não casa com "1070 ti"
    if (/^\d/.test(dep)) continue;
    if (achadas.some((a) => a.i <= i && a.f >= i + n.length)) continue;
    achadas.push({ i, f: i + n.length, v });
  }
  if (!achadas.length) return 0;
  return Math.round(achadas.reduce((s, a) => s + a.v, 0) / achadas.length); // requisitos listam alternativas: usa a média
}
// Processador: regra por geração e linha (i3/i5/i7/i9, Ryzen 3/5/7/9). Valor relativo; i5 de 2ª geração = 1.
function cpuNota(txt) {
  const t = String(txt || '').toLowerCase();
  const notas = [];
  let m;
  const reI = /\bi([3579])[\s-]*(\d{4,5})/g;
  while ((m = reI.exec(t))) {
    const num = m[2]; const ger = num.length === 5 ? +num.slice(0, 2) : +num[0];
    const G = { 2: 1, 3: 1.1, 4: 1.2, 5: 1.3, 6: 1.45, 7: 1.5, 8: 1.75, 9: 1.85, 10: 2, 11: 2.2, 12: 2.8, 13: 3.1, 14: 3.2 }[ger] || (ger > 14 ? 3.3 : 0.9);
    notas.push(G * { 3: 0.6, 5: 1, 7: 1.25, 9: 1.45 }[m[1]]);
  }
  const reU = /core\s*ultra\s*([579])\s*(\d{3})/g;
  while ((m = reU.exec(t))) notas.push(3.3 * { 5: 1, 7: 1.25, 9: 1.45 }[m[1]]);
  const reR = /ryzen\s*([3579])\s*(?:pro\s*)?(\d{4})/g;
  while ((m = reR.exec(t))) {
    const s = +m[2][0];
    const G = { 1: 1.6, 2: 1.75, 3: 2.1, 4: 2.3, 5: 2.7, 6: 2.8, 7: 3.2, 8: 3.1, 9: 3.6 }[s] || 2;
    notas.push(G * { 3: 0.6, 5: 1, 7: 1.25, 9: 1.45 }[m[1]]);
  }
  if (/fx[\s-]*8\d{3}/.test(t)) notas.push(0.9); else if (/fx[\s-]*6\d{3}/.test(t)) notas.push(0.7); else if (/fx[\s-]*4\d{3}/.test(t)) notas.push(0.5);
  if (/core\s*2\s*quad|q6600|q9\d{3}/.test(t)) notas.push(0.4); else if (/core\s*2\s*duo|e8\d{3}|e6\d{3}/.test(t)) notas.push(0.3);
  if (/phenom\s*ii\s*x4|athlon\s*ii\s*x4/.test(t)) notas.push(0.45);
  if (!notas.length) { const ghz = t.match(/(\d[.,]\d)\s*ghz/); const nuc = t.match(/(dual|quad|hexa|octa|\d+)[\s-]*(core|núcleos)/); if (ghz || nuc) { const c = nuc ? ({ dual: 2, quad: 4, hexa: 6, octa: 8 }[nuc[1]] || +nuc[1] || 2) : 2; notas.push(Math.min(2, 0.2 * c * (ghz ? parseFloat(ghz[1].replace(',', '.')) / 2.5 : 1))); } }
  if (!notas.length) return 0;
  return notas.reduce((s, x) => s + x, 0) / notas.length;
}
function ramGb(txt) { const m = String(txt || '').match(/(\d+)\s*GB\s*(de\s*)?(RAM|mem)/i) || String(txt || '').match(/(\d+)\s*GB/i); return m ? +m[1] : 0; }
// Separa o texto dos requisitos (HTML da Steam) em processador, memória e vídeo
function partes(html) {
  const d = new DOMParser().parseFromString(String(html || '').replace(/<br\s*\/?>/gi, '\n').replace(/<\/li>/gi, '\n'), 'text/html').body; // documento parado: nada do texto roda
  const txt = d.textContent || '';
  const pega = (re) => { for (const l of txt.split('\n')) { const m = l.match(re); if (m) return l.slice(m.index + m[0].length).trim(); } return ''; };
  return {
    cpu: pega(/(processador|processor|cpu)\s*:/i),
    ram: pega(/(memória|memoria|memory|ram)\s*:/i),
    gpu: pega(/(placa de vídeo|placa de video|vídeo|video|graphics|gráficos|graficos|gpu)\s*:/i),
  };
}
const NIVEIS = ['Baixo', 'Médio', 'Alto', 'Ultra'];
function estimar(minHtml, recHtml, pc) {
  if (!pc) return null;
  const mi = partes(minHtml), re = partes(recHtml);
  const g = { eu: gpuNota(pc.gpu), min: gpuNota(mi.gpu), rec: gpuNota(re.gpu) };
  const c = { eu: cpuNota(pc.cpu), min: cpuNota(mi.cpu), rec: cpuNota(re.cpu) };
  const r = { eu: +pc.ram || 0, min: ramGb(mi.ram), rec: ramGb(re.ram) };
  if (!g.rec && g.min) g.rec = Math.round(g.min * 1.8);
  if (!c.rec && c.min) c.rec = c.min * 1.4;
  if (!r.rec && r.min) r.rec = r.min;
  const res = { gpu: g, cpu: c, ram: r, partes: { min: mi, rec: re }, nivel: -1, roda: null, gargalo: '' };
  if (!g.eu || !g.rec) { // sem dados da placa: decide só pelo que der
    if (r.min && r.eu < r.min) { res.roda = false; res.gargalo = 'memória'; }
    return res;
  }
  // nota da placa em relação ao recomendado (o recomendado costuma ser Alto em 1080p)
  let k = g.eu / g.rec;
  if (c.eu && c.rec) k = Math.min(k, (c.eu / c.rec) * 1.15); // processador fraco segura a placa
  if (r.rec && r.eu < r.rec) k = Math.min(k, 0.85);
  const abaixoMin = (g.min && g.eu < g.min * 0.85) || (c.min && c.eu && c.eu < c.min * 0.75) || (r.min && r.eu < r.min);
  res.roda = !abaixoMin;
  res.nivel = abaixoMin ? -1 : k < 0.7 ? 0 : k < 1 ? 1 : k < 1.7 ? 2 : 3;
  const lim = [['placa de vídeo', g.eu / (g.rec || 1)], ['processador', c.eu && c.rec ? c.eu / c.rec : 9], ['memória', r.rec ? r.eu / r.rec : 9]].sort((a, b) => a[1] - b[1])[0];
  if (lim[1] < 1) res.gargalo = lim[0];
  return res;
}
window.REQ = { estimar, gpuNota, cpuNota, ramGb, partes, NIVEIS };
})();
