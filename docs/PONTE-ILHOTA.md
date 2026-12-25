# Ponte: como outro programa conversa com o Covil

Feita para a Ilhota. Os dois apps funcionam separados: sem o outro lado, nada muda. Exemplo de uso em `docs/ponte/ClienteExemplo.cs`.

## 1. Quem não tem o Covil

- Descoberta: chave `HKCU\Software\Surdin\Jogos`, com `Exe` (texto), `Versao` (texto), `Protocolo` (DWORD) e `Nome` (texto, hoje "Covil"; mostre este nome, porque ele pode mudar). O Covil cria a chave ao abrir pela primeira vez, e o desinstalador apaga.
- Só vale como instalado se a chave existir **e** o arquivo de `Exe` existir. Confira ao abrir o painel, não de tempos em tempos.
- `Protocolo` maior que o conhecido: continue usando o que você conhece. Campo novo nunca quebra o antigo.
- Nunca baixe nem instale o Covil sozinho.

## 2. Contrato v1

- Canal local do Windows (named pipe): `Surdin.Jogos.<SID do usuário>`. O servidor é o Covil, com `PipeOptions.CurrentUserOnly`. Até 8 conversas ao mesmo tempo. Nada de porta de rede.
- Chave existe, mas o canal não responde: o Covil está fechado. Abra `"<Exe>" --fundo` (abre quieto, só o ícone perto do relógio) e tente de novo por até 10 s. **Só faça isso quando a pessoa pedir algo de jogos** (abriu a aba, clicou em jogar), nunca ao ligar o PC.
- Texto UTF-8, um JSON por linha, terminado em `\n`. Pedido até 256 KB. Resposta pode chegar perto de 1 MB por causa das capas; leia até o `\n`.
- Pedido: `{"v":1,"id":7,"tipo":"resumo"}`. O `id` volta igual na resposta.
- Resposta boa: `{"v":1,"id":7,"ok":true,"dados":{…}}`. Erro: `{"v":1,"id":7,"ok":false,"erro":"O jogo não está instalado"}`. O `erro` já é um texto para mostrar.
- Na mesma conexão dá para mandar vários pedidos, um depois do outro. Eventos podem chegar entre duas respostas: separe pelo campo `evento`.

### Pedidos

| Pedido | Dados que voltam |
|---|---|
| `resumo` | `nome`, `versao`, `jogando` (um Jogo ou nulo), `jogandoDesde` (hora local ou nulo, desde a 0.12.0), `recentes` (até 8 Jogos), `downloads` (lista, com `capa` desde a 0.12.0), `gratisNovos` (número), `desejosNoPreco` (número) |
| `buscar`, com `q` | `jogos`: até 8. Primeiro os nomes que começam com `q`; entre eles, os instalados e os jogados por último |
| `jogar`, com `jogo` | vazio. O jogo abre; o evento `jogo-abriu` confirma |
| `parar`, com `jogo` | vazio. Pede para o jogo fechar com educação; `jogo-fechou` confirma |
| `instalar`, com `jogo` | vazio. Na Steam, abre a instalação dela. Nas outras, abre a página do jogo no Covil, porque a pasta se escolhe lá |
| `abrir`, com `tela` e, se for `jogo`, também `jogo` | vazio. Telas: `inicio`, `biblioteca`, `jogo`, `loja`, `gratis`, `downloads`, `ajustes` |
| `download`, com `jogo` e `acao` | vazio. `acao`: `pausar` ou `continuar`. Só nos downloads com `pausa: true` |
| `arte`, com `jogo` (desde a 0.12.0) | `jogo` e `arte`: a arte larga, até 1000 px, em `data:image/jpeg`. Vazia se ainda não está no PC: peça de novo depois de um `mudou` |
| `voltar` (desde a 0.12.0) | vazio. Traz a janela do jogo aberto para a frente |
| `ouvir` | `protocolo`. A conexão passa a receber eventos |

**Jogo:** `{"id":"steam:292030","nome":"…","loja":"steam","instalado":true,"horas":41.5,"ultima":"2026-12-20T21:10:00","capa":"data:image/jpeg;base64,…"}`
- `id` é opaco: guarde e devolva igual, sem interpretar. `loja`: `steam`, `epic`, `gog`, `prime`, `ubisoft`, `ea` ou `xbox`; trate valor novo sem quebrar.
- `ultima` é hora local e pode ser nula. `capa` tem 200 px de largura e pode vir vazia: mostre o nome no lugar.
- O mesmo jogo em duas lojas vem uma vez só. Jogo escondido no Covil não vem.

**Download:** `{"id":"epic:abc","nome":"…","estado":"baixando","porcento":42,"velocidade":5242880,"pausa":true}`
- `estado`: `baixando`, `pausado`, `fila`, `instalando` ou `erro`. `velocidade` em bytes por segundo; 0 quando não se sabe.

### Eventos (depois de `ouvir`)

Formato: `{"v":1,"evento":"jogo-abriu","dados":{…}}`

| Evento | Dados |
|---|---|
| `jogo-abriu`, `jogo-fechou` | `id`, `nome` |
| `download` | `downloads`, a lista inteira, sem `capa`. No máximo 1 por segundo; os da Steam andam mais devagar, no ritmo em que ela anota no PC |
| `gratis`, `preco` | `titulo`, `texto` |
| `mudou` | vazio: peça `resumo` de novo |

### Trazer a janela para a frente
Antes de mandar `abrir` ou `instalar`, chame `AllowSetForegroundWindow(-1)` logo depois do clique. Sem isso, o Windows só pisca o ícone.

### O que nunca passa pela ponte
Conta, e-mail, senha, código de acesso e caminho de save. Não peça e não registre no log. Nomes de jogos também ficam fora do log da Ilhota.

## 3. Avisos do Windows

O Covil já manda os próprios avisos (jogo pronto, grátis novo, desejo no preço) pelo Windows quando a janela dele está guardada, e registra nome e ícone em `HKCU\Software\Classes\AppUserModelId\GabrielSurdin.Covil`. A Ilhota já mostra os avisos do Windows. **Não crie um segundo aviso** a partir dos eventos `gratis` e `preco`: use-os só para atualizar os números da aba.

## 4. Regras para não atrapalhar

- Uma conexão `ouvir` pode ficar aberta enquanto o Covil estiver aberto: parada, não gasta nada. Não abra o Covil por causa dela, e não redesenhe nada enquanto o jogo cobrir a tela.
- Limite de tempo em tudo: 1 s para ligar com o Covil aberto e 5 s por resposta. Passou disso, mostre "O Covil não respondeu" com "Tentar de novo".
- Fora da linha da janela, sempre. A Ilhota não pode travar por causa do Covil.
- Mostre na hora que o clique valeu ("Abrindo…"). Solte o botão com `jogo-abriu`, com um erro ou depois de 2 min, porque alguns programas de loja demoram.
- `mudou` atualiza só o que mudou: não refaça a fileira, para as capas não piscarem.

