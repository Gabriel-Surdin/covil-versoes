// Escreve uma biblioteca da Ubisoft de mentira, no formato que o Ubisoft Connect guarda. Uso: node ubisoft-falsa.cjs <arquivo>
const fs = require('fs'), path = require('path');
const num = (n) => { const b = []; do { b.push((n & 127) | (n > 127 ? 128 : 0)); n >>>= 7; } while (n); return Buffer.from(b); }, bloco = (c, b) => Buffer.concat([num(c << 3 | 2), num(b.length), b]);
const jogo = (id, t) => bloco(1, Buffer.concat([num(8), num(id), num(16), num(id), bloco(3, Buffer.from(t))]));
const f = (nome, mais = '', textos = '') => `version: 2.0\nroot:\n  name: ${nome}\n  background_image: BG\n  start_game:\n    online:\n      executables:\n        - path:\n            relative: x.exe\n${mais}localizations:\n  default:\n    l1: "Ubi Falso™"\n    BG: fundo.jpg\n${textos}  pt-BR:\n    l1: Outro nome\n`;
fs.mkdirSync(path.dirname(process.argv[2]), { recursive: true });
fs.writeFileSync(process.argv[2], Buffer.concat([jogo(4, f('l1', '  addons:\n    - id: 900\n      name: extra\n')), jogo(900, f('Extra do Ubi')), jogo(300, f('Ubi na Estante')), jogo(301, f('Vem da Steam', '  third_party_platform:\n    platform: steam\n')), jogo(302, 'root:\n  name: Sem Inicio\n')]));
