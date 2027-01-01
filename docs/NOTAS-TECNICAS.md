# Notas técnicas (ler antes de mexer)

## Estrutura

```
app/Covil/         programa (C#, .NET 8, WinForms + WebView2)
  Program.cs       modos do exe (sem nada, --logon, --fechar), instância única
  Contexto.cs      janela + ícone perto do relógio; X esconde, "Sair do Covil" fecha
  Janela.cs        janela com WebView2; página servida em https://covil.app/ (pasta interface\)
  Atualizacao.cs   confere o GitHub, baixa, confere SHA-256, instala
  Sinal.cs         "mostrar" e "fechar" entre um Covil.exe novo e o aberto (eventos do Windows)
  Vigia.cs         volta automática: se a versão nova não abre em 2 min, devolve a anterior
  Ajustes.cs       ajustes que a página pode mudar (lista fechada) e "abrir com o Windows"
  Leve.cs          sem foco, o WebView2 vai para prioridade baixa e modo econômico
  Dados.cs         pastas, log, config.json
interface/         a cara do Covil (HTML/CSS/JS puro, fontes embutidas)
instalador/        Inno Setup (por usuário, sem admin)
.github/workflows/ build no Windows; tag vX.Y.Z publica
docs/              plano, notas, notas de versão (docs/versoes/X.Y.Z.md vira o texto da Release)
```

## Janela (0.2.0)

- Sem faixa de título por `WM_NCCALCSIZE`; o estilo da janela continua normal, então maximiza só na área livre (a Ilhota reserva o topo). A página arrasta com `app-region: drag` (`.arrasta`); a borda de cima é puxada por `#puxa` → `janela-borda`.
- O WinForms soma a faixa inexistente ao voltar do maximizado e a janela crescia 31 px por vez: `SetBoundsCore` é ignorado durante `WM_WINDOWPOSCHANGED`/`WM_SIZE`.
- `WM_CLOSE` mandado por outro programa chega como `TaskManagerClosing`: tratar como o X, senão a janela morre e sobra só o ícone.
- Não chamar o WebView2 nem mudar a janela dentro dos avisos dele: usar `NaTela(...)`.
- Escondida há 30 min, a página é descartada; volta ao abrir.

## Volta automática

Antes de instalar, o programa é copiado para `%LOCALAPPDATA%\Covil\anterior` e a cópia roda como `--vigia`. A versão nova grava o próprio número em `saude.txt` quando a página manda `pronta`. Sem isso em 2 min, o vigia devolve os arquivos e marca `atualizacao_ruim` no config (não é tentada de novo).
Toda versão nova PRECISA mandar `pronta`, senão ela mesma se desfaz.

## Versões

- Ramos: `trabalho` monta e testa; `main` monta, testa e publica; `dados` guarda só os preços da Loja.
- `versao.txt` tem a versão base. Envio para `main`: se `vX.Y.Z` (do versao.txt) ainda não existe na página de downloads, publica; senão gera `X.Y.Z-dev.N` (só artifact). Publicar = subir o versao.txt e escrever `docs/versoes/X.Y.Z.md`.
- A atualização lê `api.github.com/repos/Gabriel-Surdin/covil-versoes/releases/latest`.

## Página ↔ app

- Página manda `chrome.webview.postMessage({tipo})`: `pronta`, `ajuste {chave, valor}`, `procurar-atualizacao`, `instalar-atualizacao`, `abrir-pasta-dados`, `janela-minimizar`, `janela-tamanho`, `janela-fechar`, `janela-borda`.
- App manda: `app {versao, voltou}`, `ajustes {visual, cor, fechar, atualizar, iniciar}`, `atualizacao {estado, versao, ultima}`, `janela {max}`, `foco {ativo}`, `ir {tela}`.
- Estados da atualização: `nunca`, `conferindo`, `em-dia`, `baixando`, `pronta`, `sem-acesso`.
- Navegação travada em `https://covil.app/`; links externos abrem no navegador padrão. Mensagens de outra origem são ignoradas.
- Ferramentas de desenvolvedor: criar `%LOCALAPPDATA%\Covil\dev.txt`.

## Validação

- Aqui na nuvem o NuGet é bloqueado: quem compila de verdade é o GitHub Actions (`windows-2022`). Conferir o resultado do build antes de dizer que está pronto.
- JS: `node --check`.
- Teste de verdade: `tests/fumaca.ps1` roda no GitHub Actions (instala, janela, atualiza para uma boa, para uma quebrada, desinstala). As fotos saem no registro em linhas `FOTO=` (base64), porque o espaço de artifacts do GitHub vive cheio.
- Página: `node --test tests/*.test.cjs`.

## Steam (0.3.0)

- `Lojas/Steam.cs` lê só arquivos locais (loginusers, libraryfolders, appmanifest, localconfig, `RunningAppID` no registro) e age por `steam://`. Sem chave.
- `Lojas/SteamCatalogo.cs`: nomes e imagens pelo catálogo público da loja (lotes de 100), em `catalogo.json` e `imagens\steam`.
- `Lojas/SteamConta.cs`: login na página oficial, num WebView2 separado (`lojas\steam`). Lê só a lista de jogos da conta; nunca copiar nem registrar o token.
- `Biblioteca.cs`: junta tudo, confere a cada 2,5 s. Listas da pessoa em `listas.json`.
- Mensagens novas: página manda `jogo {acao, id}` e `listas`; app manda `biblioteca`, `downloads`, `rodando`, `avisar`, `nao-fechou` (o Windows não deixou encerrar: a página oferece fechar como administrador).
- Pausar e cancelar download só dá na própria Steam; o botão abre a tela dela.
- O teste usa uma Steam de mentira (`C:\SteamTeste`). Login de verdade, jogar, instalar e progresso real só se confirmam no PC do dono.
- O histórico (`localconfig.vdf`) inclui reembolsados e emprestados: serve só para horas e última vez, nunca para pôr jogo na lista (corrigido na 0.3.1).

## Uso (0.3.2)

- `interface/troca.js`: a página muda só o que mudou. Nunca usar `innerHTML` para atualizar a tela que está aberta; item de lista leva `data-k`.
- Cada tela lembra o ponto da rolagem (`lugar`), e a volta guarda filtro, ponto e item.
- Ação que demora entra em `DEMORA` (biblioteca.js); o app responde com `fim {acao}`.
- `node tests/uso.cjs` usa o app como uma pessoa e barra a publicação se algo falhar. Tela ou botão novo entra nele junto.
- Tela que ainda não funciona não aparece no menu.

## Lojas diretas e GOG (0.4.0)

- `Lojas/LojaDireta.cs`: molde para lojas que o Covil atende sem o programa delas. `Lojas/Gog.cs` é a primeira. `Baixador.cs`: fila única (`downloads.json`). `BibliotecaDiretas.cs`: liga tudo à página e conta horas (`tempos.json`).
- Acesso da GOG em `gog.acesso`, protegido pelo Windows (DPAPI). Nunca registrar endereço de login nem código.
- O instalador oficial é conferido pelo MD5 da GOG e roda quieto; o Windows pode pedir permissão.
- Pasta padrão: `Jogos` no disco com mais espaço. Parciais em `.covil-baixando`.
- Teste: `tests/gog-falsa.cjs` + um joguinho feito na hora. Só vale com `dev.txt` e `gog-teste.txt` apontando para 127.0.0.1.
- Mensagens novas: app manda `info`; `downloads` traz `nosso`, `estado` e `erro`; `biblioteca` traz `lojas`.

## Epic, Prime, Ubisoft, EA, Xbox e Grátis (0.5.0)

- Epic = `legendary`, Prime = `nile`: programas GPL-3 montados no build a partir do commit fixo (com `uv.lock`), em `ferramentas\`. Trocar de versão: mudar o commit e a chave do cache no `build.yml`.
- Eles terminam com sucesso mesmo quando falham: o Covil só acredita no `installed.json`. A saída pode ter dados da conta; nunca registrar inteira.
- Contas em `%LOCALAPPDATA%\Covil\epic` e `\prime`. Sair da conta não apaga `installed.json`.
- Atualização de jogo não tem cancelar (deixaria pela metade), só pausar.
- `Programas.cs`: Ubisoft lê o cache do Ubisoft Connect (biblioteca inteira); EA e Xbox só os instalados.
- `Artes.cs`: capa pela loja da Steam quando o nome é idêntico. `Gratis.cs`: Epic + GamerPower (exige citar o site).
- Jogo repetido: `juntar` em comum.js; a escolha fica em `listas.json` > `versoes`.
- Testes de mentira: `tests/gog-falsa.cjs` (servidor), `ferramenta-falsa.cs`, `ubisoft-falsa.cjs`; só valem com `dev.txt`.

## Rolagem e ordem (0.5.1)

- Capa é guardada com até 360 px de largura (`Encolher`). Na grade: nada de `filter` em foto, nada de animação, e o mouse não levanta a capa enquanto rola (`.rolando`); nunca usar `pointer-events: none` ali, porque perde o clique.
- A ordem da Biblioteca é o ajuste `ordem` (config.json), não faz parte do filtro nem da volta.

## Loja, saves, página do jogo e ponte (0.6.0)

- **Preços:** `coletor/coletor.mjs` pergunta ao IsThereAnyDeal (segredo `ITAD_KEY` do GitHub) e publica arquivos prontos no ramo `dados` do `covil-versoes`; `Precos.cs` baixa. A chave nunca vai no app. Sem arquivos publicados, a Loja não aparece no menu.
- **Desejos:** `desejos.json`; os da Steam vêm da lista que a conta já traz (`rgWishlist`). Avisa uma vez por preço.
- **Saves:** `Saves.cs`. Onde cada jogo salva: `saves.json.gz`, gerado por `docs/saves/gerar.py` do ludusavi-manifest (MIT). Um .zip por versão na pasta escolhida; caminhos com apelido. Ao voltar, só escreve em lugar que a lista diz ser daquele jogo, e guarda o atual antes. Saves no registro do Windows ficam de fora.
- **Ponte:** `Ponte.cs` + `docs/PONTE-ILHOTA.md`. Mudar o contrato só acrescentando campos.
- **Testes:** `tests/real.cjs` mexe na página dentro do app aberto (porta de depuração ligada só pelo teste).
- Enter em janelinha: sempre `preventDefault`, senão o Enter clica de novo no botão que a abriu.


## Loja nova e topo da janela (0.7.0)

- O índice de preços ganhou colunas no fim (foto, estilos, nota, votos, dia do lançamento, marcas) e as listas `estilos` e `vendidos`. Coluna nova sempre no fim: versões antigas ignoram.
- `Precos.Renovar()` junta pedidos seguidos e monta a vitrine fora da linha da janela; mensagem igual à anterior não é enviada. As sugestões são calculadas no PC da pessoa (estilos dos jogos mais jogados) e nada sai dele.
- Desejo sem oferta na lista usa o id `app:<número da Steam>` e vira o id normal quando ganha preço.
- Peso: a troca de cor da janela anima só a camada `.tinta`. Animar `--mc1..3` no `.cv` recalculava a tela inteira. `tests/peso.cjs` mede.
- Topo: `app-region: drag` não deixava mover maximizada nem dar dois cliques. A página avisa (`janela-mover`, `janela-tamanho`) e `Janela.Arrastar` entrega o movimento ao Windows.
- No WebView2, botão com `flex` em coluna não estica o conteúdo: dar `width: 100%`.

## Página do jogo e atualização (0.8.0)

- `interface/ficha.js` monta o miolo das duas páginas (Loja e Biblioteca) pelo número da Steam; `SteamFicha.cs` busca (appdetails, ajaxappreviews) e guarda 3 dias em `fichas\\`. O HTML da Steam passa por `limpar()`: nenhum atributo, link ou script. Imagem só de `*.steamstatic.com`.
- Vídeo em HLS pelo `terceiros/hls.min.js` (Apache-2.0), carregado só no clique.
- `requisitos.js` compara com o PC por uma tabela aproximada de placas; as peças nunca saem do PC.
- Conquistas: `userdata\\<conta>\\config\\librarycache\\<jogo>.json`, resumo da própria Steam. Formato não documentado: sem ele, a aba não aparece.
- Download da Steam: ela só grava `BytesDownloaded` ao pausar ou terminar; `Steam.BaixadoNoRegistro` soma pelo `content_log.txt`.
- Contas: conferidas de 6 em 6 horas; se falhar, em 1 hora; botão Atualizar na Biblioteca (`atualizar-tudo`).

## 0.9.0
- Sugestões (`Sugestoes.cs`): gosto = estilos dos 25 jogos com mais horas (2 h ou mais), genéricos valem 25%, jogado nos últimos 60 dias vale 40% mais. Valor = gosto × nota × popularidade. Rodada de 3 h (hora UTC / 3) com sorteio estável (`Sorte`), escolha e últimos 60 vistos em `sugestoes.json`. A página segura a rodada nova (`Bib.lojaNova`) enquanto a Loja está aberta. "Trocar" = `loja-girar`.
- "Porque você jogou X": exige juntos os 3 estilos típicos do jogo; jogos com a mesma receita não repetem fileira.
- Avulsos (`Lojas/Avulsos.cs`, `avulsos.json`): programa escolhido na janela do Windows (a página nunca manda caminho) ou pasta de avulsos (uma pasta por jogo). Nunca apaga arquivos.
- Tamanhos que a loja não informa: `MedirPastas`, `tamanhos.json`, vale 3 dias, para com jogo aberto. -1 = não deu para medir.
- Novidades: `Noticias.cs` (ISteamNews, sem chave), 6 h na memória. Edições: `package_groups` da ficha da Steam + nomes parecidos na lista de preços.
- Coletor: coluna 19 = estúdios (posição em `casas`); oferta ganhou o 8º campo, onde ativa (`drm`).
- Menu da bandeja (`Contexto.Montar`): refeito ao abrir. Com `dev.txt`, a mensagem `menu-bandeja` abre para foto.

## 0.10.0: Clássicos (`app/Covil/Classicos`)
- `Consoles.cs`: tabela (emulador, núcleo, acervo de capas, extensões, BIOS, nomes de pasta aceitos). Id do jogo: `classico:<console>-<hash do nome do arquivo>`.
- `LojaClassicos.cs`: pasta em `ajustes.pasta_classicos` (vazio = procura `Covil\Classico` nas nuvens; `-` = desligado). Lê `Roms\<console>`; PS3 e PS4 também em `<pasta dos jogos>\Classico`. Relê se uma pasta mudou ou a cada 10 min. Capas do libretro-thumbnails, montadas em 400x600 e 1600x900; tenta de novo em 7 dias.
- `Emuladores.cs`: cópia própria em `%LOCALAPPDATA%\Covil\classicos\emuladores`, do endereço oficial; confere o SHA-256 quando o GitHub informa. `ajustes.emulador_<x>` = o da pessoa, que nunca é configurado nem tem save sincronizado. Se o site recusar, a tela oferece apontar o programa.
- `SavesClassicos.cs`: vale o arquivo mais novo de cada lado, antes e depois de jogar; o que seria trocado vai para `_versoes`. Só apaga versões que ele mesmo criou (`-covil`, `-antes`, acima de 60). RetroArch: save por jogo. Os outros: cartão do console inteiro.
- Clássico não conta como "já é seu" na Loja, não junta com o jogo de PC de mesmo nome e não entra no gosto.
- Versão de teste menor ou igual à publicada se atualiza no meio do teste: subir `versao.txt` antes de testar.

## 0.11.0: Modo TV e painel
- `interface/tv.js`: navegação por vizinhança (`mover`), controle pela Gamepad API só com a janela na frente, e o Modo TV (`zoom` pela variável `--tv`). `Janela.TelaDaTv` cobre a tela principal. `Covil.exe --tv` abre direto.
- Botão Home: a página não recebe; `Controle.cs` lê do XInput (`xinput1_4` #100). Sem Home: Select e Start por 0,5 s. Controle que não é XInput só navega dentro do Covil.
- `Painel.cs`: janela própria sempre na frente com `painel.html`. Jogo em tela cheia puxa a frente de volta na abertura: um relógio insiste até firmar e só depois passa a fechar quando perde a frente. Não aparece sobre tela cheia exclusiva.
- Save rápido: tecla do emulador (RetroArch F2/F4, PCSX2 F1/F3), só com o jogo de volta na frente. Os dois pausam ao perder a frente. RetroArch precisa de `sort_savestates_enable = false` para guardar na pasta do console.
- `ajustes.pasta_avulsos`: vazio = padrão (`Outros jogos` na pasta dos jogos, criada sozinha), `-` = desligada.
- Teste: a mensagem `painel` (só com `dev.txt`) abre o painel sem controle.

## 0.11.1
- Barra de tarefas (`BarraDeTarefas.cs`): jump list do Windows, reescrita 1,2 s depois de algo mudar. Cada linha abre `Covil.exe` com um pedido (`--ir`, `--jogar`, `--parar`, `--reiniciar`, `--sair`); o Covil aberto recebe por `pedido.txt` e pelo evento `Pedido`. O desenho do menu é do Windows, não dá para mudar. Ícones: `docs/gerar-atalhos.cjs`.
- Painel do Home na página: `pintarLado` em `tv.js`. Não repete as seções do topo.

## 0.12.1
- Tamanho antes de instalar: `LojaDireta.Medida` guarda por 7 dias em `tamanhos-lojas.json` e junta pedidos iguais. `info` responde duas vezes: na hora (pasta, espaço, `medindo`) e quando a loja responde. `info-antes` antecipa.
- Espera: botão desligado que termina em "…" ganha a rodinha sozinho (`vivo` em `troca.js`). `.espera` e `.barra.indo` também se mexem. Tela nova que espera algo usa um desses três ou `.osso`.

## 0.13.4: jogo completo (`Lojas/EpicCompleto.cs`)
- Alguns jogos da Epic vêm em partes com etiqueta (Hogwarts Legacy: 6 arquivos `pt-BR`). O `--skip-sdl` do legendary baixa só o básico: NUNCA usar. A lista das partes vem de `api.legendary.gl/v1/sdl/<jogo>.json`.
- `Escolher`: tudo o que não é idioma, mais português e inglês. Na dúvida, a parte entra. Sem a lista, `--disable-sdl` (vem tudo).
- `Completar`: depois de toda fase, `list-files` contra o disco. Para baixar só o que falta, o Covil escreve o `<jogo>.resume` com o que já está bom e usa `--disable-patching`. Sem isso, um download de parte pausado no meio deixa arquivo cortado que o legendary conta como pronto.
- Arquivo maior que o esperado não é tocado (pode ser mod). `Incompletos` põe na fila de atualização quem está sem parte ou sem expansão.
- Expansões: uma por uma, porque `update --with-dlcs` para o programa se alguma não estiver instalada. A que falha só tenta de novo quando o Covil reabre.
- `launch --language pt-BR`: sem isso o legendary manda só `pt`.
- O app novo da Epic (`com.epicgames.eglv2`) guarda os instalados em `installations.jsonl`, não mais em `ProgramData`. O Covil ainda não lê nem escreve lá.
