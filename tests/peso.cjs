// Quanto a Loja pesa: tempo travado ao abrir, ao rolar e ao receber novidades, num PC 6x mais lento que este.
// Uso: node tests/peso.cjs   (define LIMITE=ms para falhar acima dele)
const fs = require('fs'), path = require('path');
const fonte = fs.readFileSync(path.join(__dirname, 'uso.cjs'), 'utf8').split('(async () => {\n  const nav')[0].replace(/__dirname/g, JSON.stringify(__dirname));
const { pw, abrir, bib, loja } = new Function('require', 'process', 'console', fonte + '\nreturn { pw, abrir, bib, loja };')(require, process, console);
(async () => {
  const nav = await pw.chromium.launch(process.platform === 'win32' ? { channel: 'msedge' } : {}), p = await abrir(nav, 1920, 1040, bib(200)), c = await p.context().newCDPSession(p);
  await c.send('Emulation.setCPUThrottlingRate', { rate: 6 }); await c.send('Performance.enable'); await p.parou();
  const conta = async () => Object.fromEntries((await c.send('Performance.getMetrics')).metrics.map((m) => [m.name, m.value]));
  const mede = async (nome, f) => { const a = await conta(); await f(); const b = await conta(); const r = { nome, trabalho: Math.round((b.TaskDuration - a.TaskDuration) * 1000), estilo: Math.round((b.RecalcStyleDuration - a.RecalcStyleDuration) * 1000), layout: Math.round((b.LayoutDuration - a.LayoutDuration) * 1000), script: Math.round((b.ScriptDuration - a.ScriptDuration) * 1000) }; console.log(JSON.stringify(r)); return r; };
  let soma = 0; const m = async (n, f) => { soma += (await mede(n, f)).trabalho; };
  await m('abrir a Loja', async () => { await p.menu('Loja'); await p.waitForTimeout(1500); });
  await m('rolar', async () => { for (let i = 0; i < 20; i++) { await p.mouse.move(900, 600); await p.mouse.wheel(0, 200); await p.waitForTimeout(50); } });
  await m('10 novidades', async () => { for (let i = 0; i < 10; i++) { await p.rec({ tipo: 'downloads', itens: [{ id: 'steam:1', ativo: true, baixado: i * 100, total: 5000, velocidade: 5 }] }); await p.waitForTimeout(60); } });
  await m('sair e voltar', async () => { await p.menu('Início'); await p.waitForTimeout(1200); await p.menu('Loja'); await p.waitForTimeout(1200); });
  console.log('elementos na tela:', await p.evaluate(() => document.querySelectorAll('#pag *').length), 'total:', soma, 'ms'); await nav.close();
  if (process.env.LIMITE && soma > +process.env.LIMITE) { console.log('FALHOU: a Loja ficou pesada'); process.exit(1); }
})().catch((e) => { console.error(e); process.exit(1); });
