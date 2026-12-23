# Gera app/Covil/saves.json.gz: onde cada jogo guarda o progresso no Windows.
# Fonte: github.com/mtkennerly/ludusavi-manifest (licença MIT, dados do PCGamingWiki). Uso: python3 docs/saves/gerar.py <pasta do ludusavi-manifest>
import sys, yaml, json, gzip, re
L = getattr(yaml, 'CSafeLoader', yaml.SafeLoader)
m = yaml.load(open(sys.argv[1] + '/data/manifest.yaml', encoding='utf-8'), L)
NAO = ('<xdgData>', '<xdgConfig>')
def vale(e):
    if 'save' not in (e.get('tags') or []): return False
    w = e.get('when') or []
    return not w or any(x.get('os') in (None, 'windows') for x in w)
def item(n, g, nivel=0):
    a = g.get('alias')
    if a and nivel < 3 and a in m: return item(n, {**m[a], **{k: v for k, v in g.items() if k != 'alias'}}, nivel + 1)
    p = [k for k, e in (g.get('files') or {}).items() if vale(e or {}) and k.startswith('<') and not k.startswith(NAO) and '..' not in k and '~' not in k]
    r = [k for k, e in (g.get('registry') or {}).items() if 'save' in ((e or {}).get('tags') or []) and k.upper().startswith('HKEY_CURRENT_USER')]
    if not p and not r: return None
    i = g.get('id') or {}; o = {'n': n, 'p': p}
    s = [x for x in [(g.get('steam') or {}).get('id')] + (i.get('steamExtra') or []) if x]; gog = [x for x in [(g.get('gog') or {}).get('id')] + (i.get('gogExtra') or []) if x]
    if s: o['s'] = s
    if gog: o['g'] = gog
    if g.get('installDir'): o['d'] = list(g['installDir'])
    if r: o['r'] = r
    return o
l = [x for x in (item(str(n), g or {}) for n, g in m.items()) if x]
b = json.dumps(l, ensure_ascii=False, separators=(',', ':')).encode()
gzip.GzipFile('app/Covil/saves.json.gz', 'wb', 9, mtime=0).write(b)
print(len(l), 'jogos')
