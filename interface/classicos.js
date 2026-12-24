// Clássicos: filtro por console na Biblioteca, página do jogo de emulador e a parte deles em Ajustes.
'use strict';
const Cl = { pasta: '', escolhida: false, consoles: [], preparo: {}, veio: false };
const consolesDaqui = () => { const m = new Map(); for (const j of Bib.jogos) if (j.console) m.set(j.console, (m.get(j.console) || 0) + 1); return [...m].sort((a, b) => a[0].localeCompare(b[0], 'pt-BR')); };
const chipsConsoles = () => { const l = consolesDaqui(), f = Bib.f; return f.filtro !== 'classicos' || f.colecao || l.length < 2 ? '' : `<div class="lin g8 consoles" data-k="consoles">${[['', 'Todos os consoles'], ...l.map(([k, n]) => [k, `${k}<span class="ct">${n}</span>`])].map(([k, n]) => `<button class="pil ${(f.console || '') === k ? 'ativa' : ''}" data-k="c${esc(k)}" data-console="${esc(k)}" aria-pressed="${(f.console || '') === k}">${n}</button>`).join('')}</div>`; };
function botaoPreparo(j) {
  const t = Cl.preparo[j.id]; if (!t) return '';
  return `<button class="jogar" disabled>${ic('play!')}<span aria-live="polite">${esc(t)}</span></button><button class="bt" data-jogo="classico-desistir" data-id="${esc(j.id)}">Cancelar</button>`;
}
function corpoClassico(j) {
  const S = Bib.sobre[j.id] || {}, c = Cl.consoles.find((x) => x.nome === j.consoleNome);
  return (S.falta ? `<section class="card a"><h2>Falta a BIOS do ${esc(j.consoleNome)}</h2><p>É um arquivo que vem do seu próprio aparelho. O Covil não pode trazer. Ponha na pasta e volte aqui.</p><div><button class="bt p" data-acao="abrir-bios" data-id="${esc(S.falta)}">${ic('folder', 16)}Abrir a pasta da BIOS</button></div></section>` : '')
    + ((S.cenas || []).length ? `<div class="cenas">${S.cenas.map((u, i) => `<div data-k="cena${i}">${img(u)}</div>`).join('')}</div>` : '')
    + (c && !c.pronto && !S.falta ? `<span class="ap">Na primeira vez, o Covil baixa o ${esc(c.emulador)}, o emulador que abre este console.</span>` : '');
}
function ajusteClassicos() {
  if (!Cl.veio) return '<span class="ap espera">Procurando seus clássicos…</span>'; const vai = Bib.ocupado['classicos-pasta'];
  return `<div class="card">${linha('Pasta dos clássicos', Cl.pasta ? esc(Cl.pasta) : 'Se ela estiver na nuvem, os saves vão junto', `<span class="lin g8">${Cl.pasta ? '<button class="bt" data-jogo="classicos-abrir">Abrir</button>' : ''}<button class="bt ${Cl.pasta ? '' : 'p'}" data-jogo="classicos-pasta" ${vai ? 'disabled' : ''}>${Cl.pasta ? 'Mudar' : 'Escolher'}</button>${Cl.pasta ? '<button class="bt" data-acao="classicos-sair">Parar de usar</button>' : ''}</span>`)}</div>
    ${!Cl.pasta ? '' : Cl.consoles.length ? `<div class="card">${Cl.consoles.map((c) => linha(esc(c.nome), [c.quantos === 1 ? '1 jogo' : c.quantos + ' jogos', c.bios ? '<b class="nao">falta a BIOS</b>' : c.meu ? 'abre no seu ' + esc(c.emulador) : c.pronto ? esc(c.emulador) + ' pronto' : c.falhou ? 'o site do ' + esc(c.emulador) + ' não deixou baixar' : 'baixa o ' + esc(c.emulador) + ' na primeira vez'].join(', '),
    c.bios ? `<button class="bt" data-acao="abrir-bios" data-id="${esc(c.chave)}">${ic('folder', 16)}Abrir a pasta da BIOS</button>` : c.meu ? `<button class="bt" data-emulador="${esc(c.emu)}" data-v="">Usar o do Covil</button>` : c.falhou ? `<span class="lin g8"><button class="bt" data-jogo="classico-site" data-id="${esc(c.emu)}">${ic('arrow-square-out', 15)}Site do ${esc(c.emulador)}</button><button class="bt" data-jogo="classico-escolher" data-id="${esc(c.emu)}" ${Bib.ocupado['classico-escolher' + c.emu] ? 'disabled' : ''}>Escolher o programa</button></span>` : c.noPc ? `<button class="bt" data-emulador="${esc(c.emu)}" data-v="meu">Usar o que já tenho</button>` : '')).join('')}</div>` : '<span class="ap">Ponha seus jogos na pasta de cada console e eles aparecem na Biblioteca.</span>'}
    <span class="ap">O Covil não traz jogos nem BIOS: só abre os que são seus.</span>`;
}
const RECEBE_CLASSICOS = {
  classicos: (m) => { solta('classicos-pasta'); Object.assign(Cl, { pasta: m.pasta, escolhida: m.escolhida, consoles: m.consoles, veio: true }); if (['ajustes', 'jogo'].includes(E.tela)) desenhar(); },
  preparo: (m) => { if (m.texto) Cl.preparo[m.id] = m.texto; else { delete Cl.preparo[m.id]; mandar('jogo', { acao: 'classicos-ver' }); } if (['inicio', 'jogo'].includes(E.tela)) desenhar(); }
};
