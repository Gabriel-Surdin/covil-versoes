# Gera interface/icones.js a partir do pacote @phosphor-icons/core (npm i @phosphor-icons/core).
# Uso: python3 docs/gerar-icones.py <pasta node_modules> ; para um ícone novo, inclua o nome em NOMES.
import re, sys
NOMES = """house magnifying-glass squares-four storefront gift download-simple television-simple gear-six minus square cards x palette check clock-counter-clockwise folder power arrows-clockwise play pause stop dots-three sort-ascending plus trash heart eye-slash folders star caret-left warning arrow-square-out hard-drive clock pencil-simple sign-out game-controller cloud cloud-arrow-up tag arrow-left arrow-right download arrows-out newspaper shield-check copy shuffle floppy-disk clock-clockwise""".split()
P = sys.argv[1] + '/@phosphor-icons/core/assets/'
saida = []
for n in NOMES:
    for peso in ('bold', 'fill'):
        svg = open(f'{P}{peso}/{n}-{peso}.svg').read()
        saida.append("  '%s': '%s'" % (n + ('' if peso == 'bold' else '!'), ' '.join(re.findall(r' d="([^"]*)"', svg))))
open('interface/icones.js', 'w', encoding='utf-8').write("// Ícones Phosphor (licença MIT, phosphoricons.com). Nome com ! é o preenchido. Gerado por docs/gerar-icones.py\nwindow.ICONES = {\n" + ',\n'.join(saida) + '\n};\n')
