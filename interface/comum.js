// Funções puras, sem tela: testadas em tests/comum.test.cjs
'use strict';
(function (g) {
  // Texto de fora nunca entra como HTML
  const esc = (t) => String(t == null ? '' : t).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);

  // Para buscar sem ligar para acento e maiúscula
  const simples = (t) => String(t || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().trim();

  // "agora", "5 min", "hoje, 18:40", "ontem, 22:10", "22/12, 09:05"
  function quando(iso, agora) {
    const d = new Date(iso); if (!iso || isNaN(d)) return '';
    const h = agora || new Date(), min = Math.floor((h - d) / 60000);
    if (min >= 0 && min < 1) return 'agora';
    if (min >= 1 && min < 60) return 'há ' + min + ' min';
    const dois = (n) => String(n).padStart(2, '0'), hora = dois(d.getHours()) + ':' + dois(d.getMinutes());
    const ontem = new Date(h); ontem.setDate(h.getDate() - 1);
    if (d.toDateString() === h.toDateString()) return 'hoje, ' + hora;
    if (d.toDateString() === ontem.toDateString()) return 'ontem, ' + hora;
    return dois(d.getDate()) + '/' + dois(d.getMonth() + 1) + ', ' + hora;
  }

  // Cor de destaque e a cor do texto em cima dela (branco vira azul no visual Clara)
  function destaque(cor, visual) {
    if (cor.toUpperCase() === '#FFFFFF') return visual === 'clara' ? ['#1F4FE0', '#fff'] : ['#fff', '#000'];
    const v = (i) => parseInt(cor.slice(i, i + 2), 16);
    return [cor, v(1) * .299 + v(3) * .587 + v(5) * .114 > 150 ? '#000' : '#fff'];
  }

  // Situação da atualização, no jeito de falar do app
  function textoAtualizacao(m, agora) {
    const q = quando(m.ultima, agora);
    switch (m.estado) {
      case 'conferindo': return 'Procurando versão nova…';
      case 'em-dia': return 'Você tem a versão mais nova. Conferido ' + (q || 'agora') + '.';
      case 'baixando': return 'Baixando a versão ' + m.versao + '…';
      case 'pronta': return 'A versão ' + m.versao + ' está pronta para instalar.';
      case 'sem-acesso': return 'Não consegui conferir agora. Tento de novo mais tarde.';
      default: return q ? 'Conferido ' + q + '.' : 'Ainda não conferiu.';
    }
  }

  // "41 h", "35 min", "Nunca jogado"
  const horas = (min) => !min ? 'Nunca jogado' : min < 60 ? min + ' min' : Math.round(min / 60).toLocaleString('pt-BR') + ' h';

  // "88 GB", "4,2 GB", "350 MB"
  function tamanho(b) {
    if (!(b > 0)) return '';
    if (!b) return '';
    const g = b / 1073741824; if (g >= 1) return (g >= 10 ? Math.round(g) : g.toFixed(1).replace('.', ',')) + ' GB';
    return Math.max(1, Math.round(b / 1048576)) + ' MB';
  }

  // Última vez: "Hoje", "Ontem", "Domingo", "17/12", "Em outubro", "Em 2023"
  function dia(seg, agora) {
    if (!seg || seg < 86400 * 365) return '';
    const d = new Date(seg * 1000), h = agora || new Date(), zero = (x) => new Date(x.getFullYear(), x.getMonth(), x.getDate());
    const n = Math.round((zero(h) - zero(d)) / 86400000);
    if (n <= 0) return 'Hoje'; if (n === 1) return 'Ontem';
    if (n < 7) return ['Domingo', 'Segunda', 'Terça', 'Quarta', 'Quinta', 'Sexta', 'Sábado'][d.getDay()];
    if (n < 60) return String(d.getDate()).padStart(2, '0') + '/' + String(d.getMonth() + 1).padStart(2, '0');
    if (d.getFullYear() === h.getFullYear() || n < 300) return 'Em ' + ['janeiro', 'fevereiro', 'março', 'abril', 'maio', 'junho', 'julho', 'agosto', 'setembro', 'outubro', 'novembro', 'dezembro'][d.getMonth()];
    return 'Em ' + d.getFullYear();
  }

  const falta = (seg) => !isFinite(seg) || seg <= 0 ? '' : seg < 90 ? '1 min' : seg < 5400 ? Math.round(seg / 60) + ' min' : Math.round(seg / 3600) + ' h';

  // O mesmo jogo em duas lojas vira um só: vale a versão escolhida pela pessoa, senão a instalada, senão a jogada por último
  const chaveDoNome = (n) => simples(n).replace(/[^\p{L}\p{Nd}]/gu, '');
  function juntar(jogos, versoes) {
    const g = new Map(), nota = (j) => (j.instalado ? 1e12 : 0) + (j.ultima || 0);
    for (const j of jogos) { const k = j.console ? j.id : chaveDoNome(j.nome) || j.id, l = g.get(k); if (!l) g.set(k, [j]); else l.push(j); }
    const r = [];
    for (const [k, l] of g) {
      if (l.length === 1 || new Set(l.map((j) => j.loja)).size < l.length) { r.push(...l); continue; } // dois na mesma loja são jogos diferentes
      const p = l.find((j) => j.id === (versoes || {})[k]) || l.reduce((a, b) => nota(b) > nota(a) ? b : a);
      r.push({ ...p, outras: l.filter((j) => j !== p).map((j) => j.id) });
    }
    return r;
  }
  const idsDe = (j) => [j.id, ...(j.outras || [])];

  // "hoje, 13:00", "amanhã, 13:00", "29/12"
  function ate(iso, agora) {
    const d = new Date(iso), h = agora || new Date(); if (!iso || isNaN(d)) return '';
    const dois = (n) => String(n).padStart(2, '0'), zero = (x) => new Date(x.getFullYear(), x.getMonth(), x.getDate()), n = Math.round((zero(d) - zero(h)) / 86400000), hora = dois(d.getHours()) + ':' + dois(d.getMinutes());
    return n <= 0 ? 'hoje, ' + hora : n === 1 ? 'amanhã, ' + hora : dois(d.getDate()) + '/' + dois(d.getMonth() + 1);
  }

  // "R$ 1.234,50"; zero é de graça
  const reais = (c) => !c ? 'Grátis' : 'R$ ' + (c / 100).toLocaleString('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
  // O que a pessoa escreve ("50", "49,90", "R$ 1.200") em centavos; vazio ou inválido dá 0
  function centavos(t) { const s = String(t || '').replace(/[^\d,.]/g, ''), p = s.includes(',') ? s.replace(/\./g, '').replace(',', '.') : /\.\d{3}(\.|$)/.test(s) ? s.replace(/\./g, '') : s, n = parseFloat(p); return Number.isFinite(n) && n > 0 ? Math.min(1e7, Math.round(n * 100)) : 0; }

  // Filtros e ordem da biblioteca
  const noDisco = (j) => j.instalado ? (j.nuvem ? 1 : 0) : 2; // 0 ocupa este disco, 1 fica na nuvem, 2 não instalado
  function filtrar(jogos, f, listas) {
    const tem = (c, j) => idsDe(j).some((i) => c.has(i)), esc = new Set(listas.escondidos), fav = new Set(listas.favoritos), cj = (listas.colecoes.find((c) => c.id === f.colecao) || {}).jogos, col = cj && new Set(cj), q = simples(f.texto);
    const l = jogos.filter((j) => (f.filtro === 'escondidos' ? tem(esc, j) : !tem(esc, j)) && (f.filtro !== 'instalados' || j.instalado && !j.console) && (f.filtro !== 'classicos' || j.console && (!f.console || j.console === f.console)) && (f.filtro !== 'favoritos' || tem(fav, j)) && (!f.loja || j.loja === f.loja) && (!col || tem(col, j)) && (!q || simples(j.nome).includes(q)));
    const nome = (a, b) => a.nome.localeCompare(b.nome, 'pt-BR');
    return l.sort({ recentes: (a, b) => b.ultima - a.ultima || nome(a, b), nome, horas: (a, b) => b.minutos - a.minutos || nome(a, b), tamanho: (a, b) => noDisco(a) - noDisco(b) || (noDisco(a) ? 0 : b.tamanho - a.tamanho) || nome(a, b) }[f.ordem]);
  }

  // Cor da arte: o mesmo cálculo da Ilhota (surdin-shell, app.js). Vale a família de cor que mais aparece.
  function luzCor(c) { const f = c.map((x) => { x /= 255; return x <= .03928 ? x / 12.92 : Math.pow((x + .055) / 1.055, 2.4); }); return .2126 * f[0] + .7152 * f[1] + .0722 * f[2]; }
  function escurecer(c, limite) { let k = 1, d = c; while (k > .05 && luzCor(d) > limite) { k -= .04; d = c.map((x) => Math.round(x * k)); } return d; }
  function avivar(c) { const x = Math.max(...c), n = Math.min(...c), s = x ? (x - n) / x : 0; if (s < .15 || s >= .78) return c; const k = Math.min(.78, s * 1.7) / s; return c.map((v) => Math.round(x - (x - v) * k)); }
  function tomRgb(r, g, b) { const x = Math.max(r, g, b), n = Math.min(r, g, b), d = x - n; if (!d) return 0; return ((x === r ? (g - b) / d : x === g ? 2 + (b - r) / d : 4 + (r - g) / d) * 60 + 360) % 360; }
  function coresPrincipais(d) {
    const f = Array.from({ length: 24 }, () => [0, 0, 0, 0]);
    for (let i = 0; i < d.length; i += 4) {
      const R = d[i], G = d[i + 1], B = d[i + 2], mx = Math.max(R, G, B), v = mx - Math.min(R, G, B); if (v < 30 || mx < 40) continue;
      const x = f[Math.floor(tomRgb(R, G, B) / 15) % 24]; x[0] += R * v; x[1] += G * v; x[2] += B * v; x[3] += v;
    }
    const peso = (c) => f[(c + 23) % 24][3] + f[c][3] + f[(c + 1) % 24][3];
    const melhor = (longe) => { let m = -1; for (let c = 0; c < 24; c++) { let dt = longe < 0 ? 12 : Math.abs(c - longe); dt = Math.min(dt, 24 - dt); if (longe >= 0 && dt < 5) continue; if (m < 0 || peso(c) > peso(m)) m = c; } return m; };
    const media = (c) => { const t = [0, 0, 0], q = peso(c); [c + 23, c, c + 1].forEach((z) => { for (let w = 0; w < 3; w++) t[w] += f[z % 24][w]; }); return t.map((z) => z / q | 0); };
    const a = melhor(-1); if (!peso(a)) return [];
    const b = melhor(a); return peso(b) > peso(a) * .12 ? [media(a), media(b)] : [media(a)];
  }
  // As três cores do fundo; arte em preto e branco dá um cinza-azulado escuro
  function fundoDaArte(pixels) {
    const [p, q] = coresPrincipais(pixels); if (!p) return ['rgb(52,58,68)', 'rgb(28,32,39)', 'rgb(12,14,17)'];
    const a = escurecer(avivar(q || p), .108), b = escurecer(avivar(p), q ? .055 : .035);
    return [a, b, b.map((x) => Math.round(x * .42))].map((c) => 'rgb(' + c.join(',') + ')');
  }

  const api = { reais, centavos, juntar, idsDe, chaveDoNome, ate, horas, tamanho, dia, falta, filtrar, noDisco, fundoDaArte, esc, simples, quando, destaque, textoAtualizacao };
  if (typeof module !== 'undefined') module.exports = api; else Object.assign(g, api);
})(typeof window === 'undefined' ? globalThis : window);
