# SP2 Server Mod

Mod BepInEx para o SimplePlanes 2 (Unity 6, Mono, `netstandard2.1`, C#) para quem **organiza partidas customizadas**: spawns fixos, times, veículos predefinidos por time, feedback na tela e espectador para eliminados. O plano completo está em `PLANO.md`; este arquivo guarda o estado e as lições.

Companheiro do mod de blindagem (`C:\Users\lucia\source\repos\Armor Mod`, repositório do Luciano): as convenções de trabalho são as mesmas. O código decompilado do jogo (só estudo pessoal, não vai para o repositório) é consultado em `...\scratchpad\gamesrc\game` das conversas do Armor Mod; reenviar se faltar.

**Quem é o usuário:** Luciano, iniciante em programação e em Unity, usa Windows e o Visual Studio em português, conhece bem o SimplePlanes 2 como jogador. Responder no idioma da última mensagem; dizer sempre o que foi **testado no jogo** e o que só **compilou**; pedir o texto exato dos erros ou as últimas linhas de `BepInEx/LogOutput.log`.

## Estado

| Fase | Estado |
| --- | --- |
| F0 esqueleto em C#, plugin, `CompatibilityCheck` | Escrita e compilada (0 erros). **Não testada no jogo.** |
| F1 partida customizada com spawns fixos | Escrita e compilada. O XML gerado foi passado pelo **parser do próprio jogo fora do jogo** (`NetworkedActivityData.LoadFromXml` e `StartLocationData`): lê tudo certo e sobrevive à ida e volta da rede. **Registro na lista de atividades e a partida em si: não testados no jogo.** |
| Menu do mod + raios nos spawns (pedido à parte, ver "Menu do mod") | Escrito e compilado. O layout da janela, o texto das linhas e a checagem de compatibilidade foram conferidos **fora do jogo**. **A janela, o botão no menu de voo e o raio desenhado: não testados no jogo.** |
| F2 editor da partida no painel | Escrita e compilada. **Ida e volta conferida fora do jogo** (`scratchpad/roundtrip`, 40 verificações, todas ok): montar a partida como o painel faz, salvar, ler de novo (XML idêntico, acentos e `& " < >` no nome), sobrescrever, clonar (cópia funda), `FreeId`, apagar guardando cópia, e o `<Activity>` gerado passa pelo parser do jogo (`lives`/`killLimit` incluídos). **Os botões, os campos de texto, os controles deslizantes e o "Go to spawn" do painel: não testados no jogo.** |
| F3 veículo por time | Escrita e compilada. **Fora do jogo:** salvar/ler o veículo e o hash de cada time no `.match.xml`, copiar na partida, e os atributos `craft1/craftHash1/craft2` no `<Data>` da atividade (passam pelo parser do jogo e pela ida e volta da rede), `SafeName`, `TryLoad`, `Check` (17 verificações novas, todas ok). **Não testável fora do jogo:** o hash (`CraftDatabase.CompressCraftXml/ComputeHash` usam o profiler nativo do Unity) e tudo que troca o veículo. **A troca do veículo, o bloqueio e a devolução do veículo próprio: não testados no jogo.** |
| F4 regras no servidor | Escrita e compilada. **Fora do jogo:** a decisão do árbitro (`RefereeLogic`, 20 casos: vidas, limite de abates, times, empate, jogador sozinho) e a checagem de compatibilidade contra as DLLs reais do jogo (acha os métodos `RpcLogic___...` do servidor, `OnUpdateServer`, `CanJoinActivity` etc.). **Os patches em si (aplicar no jogo), a partida terminar, a recusa de spawn e a checagem de veículo no servidor: não testados no jogo.** |
| F5 feedback na tela | Escrita e compilada. **Fora do jogo:** os textos das mensagens (`RefereeLogic.StartText/Changes`, 10 casos: morte com vidas sobrando, eliminado, quem resta, time, nome do abatedor só quando é claro, sem mensagem sem vidas) e a compatibilidade com as DLLs do jogo. **As barras na tela, os marcadores no mundo e as mensagens aparecendo na tela de todos: não testados no jogo.** |
| F6 modo espectador | Escrita e compilada; a checagem de compatibilidade contra as DLLs reais do jogo acha tudo o que ela usa (`EnterKillCam`, `ExitKillCam`, `IsKillCam`, `GameInput`, `MainCockpit`...). **Nada do espectador rodou no jogo** (a escolha do alvo, a câmera presa em jogador remoto, as teclas e a dica na tela). |
| F7 robustez, testes e lançamento | **Pacote de teste v0.7.0 pronto** (ver "Distribuição"). A verificação da F7 é o teste do Luciano com outros jogadores (`dist-src/TEST-PLAN.txt`); os reparos e a versão pública final vêm depois dele. | `Lives` e `Kill limit` já são salvos no arquivo e no XML da atividade, mas **nenhuma regra os aplica ainda** (vem na F4). |

O projeto era VB (`Class1.vb` vazio) e foi trocado por C# na F0.

## Como usar (F1)

1. Copiar `SP2ServerMod.dll` (de `SP2-Server-Mod\bin\Debug\netstandard2.1`) para `BepInEx\scripts` do jogo (recarrega com **F6**) ou para `BepInEx\plugins`.
2. Na primeira vez o mod cria `BepInEx\config\sp2servermod\example.match.xml`. Cada `*.match.xml` dessa pasta vira uma atividade na categoria **Combat** do menu de atividades.
3. Em voo, **Insert** (`Keys/MarkSpawnKey`) escreve a linha `<Spawn .../>` do lugar onde o jogador está (log, tela e área de transferência) para colar no arquivo. **End** (`Keys/ReloadMatchesKey`) lê os arquivos de novo sem reiniciar o jogo.
4. Formato do `.match.xml`:

```xml
<Match id="arena" name="Arena" description="..." mode="TDM" timer="300">
  <Team id="1"><Spawn position="12873,4.55,-29883" rotation="0,45,0" onGround="true" speed="0" spread="15" /></Team>
  <Team id="2">...</Team>
</Match>
```

`mode`: `FFA` (padrão) ou `TDM`. `timer` em segundos. `spread` = quanto o jogo espalha, lado a lado, os veículos que largam juntos (padrão 15 m). Com `onGround="false"` e `speed` > 0 o veículo larga no ar com essa velocidade.

## Como funciona (fatos lidos no código do jogo)

- A lista de atividades é um dicionário (`NetworkedActivityManager._registeredActivities`) preenchido por `LoadActivitiesFromXml(XElement)`, que é público. O mod gera um `<Activity prefab="Deathmatch/DeathmatchActivity" category="Combat" icon="IconCombat" allowPeacefulMode="false">` com `<Data position rotation timer teamDeathmatch>` e `<StartLocations teamId="Team1|Team2">` (`MatchRegistry.BuildActivityXml`). O deathmatch lê só esses atributos.
- Ao criar uma atividade, o cliente manda o XML dela ao servidor, que instancia o prefab pelo nome e usa esses dados (não compara com os dele); os outros clientes recebem o mesmo XML. Por isso não precisa de rede própria na F1. **Não verificado no jogo:** que um servidor sem o mod aceita a atividade.
- O jogo não tem "remover atividade": `MatchRegistry.Unregister` tira as entradas do mod do dicionário privado por reflexão (para uma partida editada substituir a antiga e para o F6 limpar). `OnDestroy` do plugin chama isso.
- O menu de atividades monta a lista quando abre (`SelectActivityDialogScript.Start`); as categorias são fixas (Air Races, Car Races, Combat, Challenges), por isso as partidas ficam em Combat.
- `StartLocationData.GetSpawnLocationHashCode` identifica um local temporário pela posição **arredondada a 10 m**: dois spawns na mesma célula de 10 m contam como um. `MatchDefinition.Validate` avisa no log.
- `FlightScenePlayer.GlobalPosition` é a posição absoluta (a mesma dos locais de largada do XML); `Rotation.y` é o rumo.
- `Game.Instance.NetworkedActivityManager` existe desde o início do jogo; `MatchRegistry.Tick` espera por ele e registra uma vez (ou de novo se a instância mudar ou a tecla de recarregar for apertada).

## Menu do mod (janela no menu de voo)

- **Botão "SP2 Server Mod"** (azul) no menu de voo do jogo, ao lado do botão do Armor Mod; abre/fecha a janela do mod (`UI/ServerPanel.cs`). Nenhuma janela bloqueia o jogo; todas somem junto com a interface de voo.
- **Três janelas, uma de cada vez (redesenho de 14/12/2026, ver "Interface em três janelas").**
- **Raio vertical (`Beams/SpawnBeams.cs`):** um `LineRenderer` em coordenadas do mundo, de 3 m abaixo do spawn até `Beams/BeamHeight` (padrão 1000 m, 100 a 3000, ajustável no menu e no `.cfg`), azul no time 1, vermelho no time 2, laranja no FFA, opaco no pé e quase transparente no alto. A posição é refeita **todo quadro** a partir da coordenada absoluta do spawn (`Utility.ConvertAbsoluteToFloatingOriginPosition`: o jogo move o mundo em volta do jogador), e a espessura cresce com a distância da câmera (0,0035 × distância, mínimo 0,6 m) para o raio aparecer de quilômetros. Material: o primeiro shader existente da lista de sempre (`Sprites/Default`...), camada "Mod Layer 1" (a câmera principal desenha; cai para a camada 0 se não existir). Os raios ficam "ligados" fora de um voo e voltam no voo seguinte; se a partida ou o spawn some do arquivo (editado e recarregado), o raio some.
- **Como o jogo constrói a janela (portado do Armor Mod, onde funciona):** três patches Harmony em `UI/UiPatches.cs`: `MenuPanelScript.OnWidgetInitialized` (Postfix, põe o botão), `Jundroo.Juicy.ResourceLoader.LoadXml` (Prefix, entrega o XML de layout para os caminhos `Mods/SP2ServerMod/Panel`, `.../Editor` e `.../SpawnBar`) e `ResourceLoader.GetScriptType` (Postfix, resolve nomes que começam com `SP2ServerMod.`). Os dois mods respondem só pelos próprios nomes e deixam o resto passar, então convivem. `UI/PanelBuilder.cs` cria os controles do próprio jogo (cabeçalho, linha de texto, interruptor, controle deslizante, botões).
- **Recarga (F6):** `Patcher` usa um id de Harmony **único por cópia do plugin** e `UnpatchSelf` no `OnDestroy`, para a cópia nova nunca perder os patches por causa da antiga; `ServerPanel.Tick` põe o botão no menu que já existe 1,5 s depois de carregar (a cópia nova perdeu o momento em que o jogo montou o menu); `OnDestroy` fecha a janela, tira o botão, destrói os raios e retira as partidas da lista do jogo.
- **`MatchRegistry`** agora guarda `Loaded` (as partidas lidas, mesmo as que não puderam ser registradas), `StatusOf(id)`, `Version` (sobe a cada leitura; a janela reconstrói as linhas quando muda) e `RequestReload()`.

## Editor da partida (F2)

**Cada mudança grava o `.match.xml` na hora** (`MatchEditing.Commit`: `MatchStore.Save` escreve num `.tmp` e troca o arquivo, depois `MatchRegistry.Apply` registra de novo na lista de atividades do jogo, então arquivo, janela e jogo ficam iguais). Excluir move o arquivo para `sp2servermod\deleted\<arquivo>.<data-hora>`. Um spawn novo pega a posição e o rumo do jogador (no chão se estiver a menos de 10 m do solo, senão no ar com a velocidade atual) e já liga o raio. "Go" teleporta o próprio veículo (`PositionUtility.TeleportPlayer`; recusa dentro de uma atividade e onde o servidor desligou o teleporte). Ao apagar um spawn, os raios dos seguintes acompanham os seus (`SpawnBeams.RemoveSpawn`).

## Interface em três janelas (14/12/2026; **testada no jogo pelo Luciano: ok**)

Aprovada pelo Luciano numa maquete antes de implementar. `ServerPanel` mantém **uma** janela aberta por vez (o botão do menu fecha a que estiver aberta ou abre a principal).
- **Principal** (`ServerPanelScript`, 520 px, canto superior direito): "This match" (só dentro de uma partida do mod: vidas/abates, veículo e a escolha do veículo); "Matches" como lista clicável, com o modelo `craft-list-item` do seletor de aeronaves (nome, modo, tempo, spawns e, em laranja, o que falta); "+ New match" (abre o editor da nova); e três seções dobradas: "My screen", "When I host" e "Spawn beams and files".
- **Editor** (`MatchEditorScript`, 1040 px, centro, título = nome da partida): "< All matches" e "Minimize"; aviso só quando há problema ("Not in the activity list yet: add a spawn for team 2."); "Match settings" em duas colunas (nome, descrição, Two teams | Time limit, Lives, Kill limit) com Duplicate e Delete match; depois uma coluna por time (azul e vermelho): spawns (`#1 on the ground` + Go, Move here, More) e veículos (+ Craft I'm flying, + Link or name, lixeira). "More" abre chão/ar, velocidade, spread, raio e Delete spawn. Em FFA: spawns numa coluna e veículos na outra.
- **Barra** (`SpawnBarScript`, 560 px, topo): "You are at", "+ Spawn team 1 (n)", "+ Spawn team 2 (n)", "Expand".
- **Um campo só** para veículo do site ou da lista (`MatchEditing.AddCraftFromText`): link → site; nome que existe na lista do jogo → lista; senão, id do site. "Remove all crafts" saiu (remove-se um a um).
- **Como as colunas funcionam:** `PanelBuilder.Columns` cria um `HorizontalLayout` com `VerticalLayout`s (`useLayoutElement`, `preferredWidth=0`, `flexibleWidth=1`); as linhas em grade (`Row`, 12 colunas) têm altura fixa e não crescem com o conteúdo, por isso não servem para as colunas. Os botões das linhas levam `height` igual ao da linha (o estilo do jogo é 48). Textos digitados pelo jogador vão no widget depois de criado (num atributo, um `@` no começo seria lido como constante do estilo).
- **Reconstrução:** `ModDialogScript` refaz as linhas quando `MatchRegistry.Version` muda, quando um botão chama `Rebuild()` ou quando a `Signature()` muda (a cada 0,5 s). **A assinatura não pode conter nada que um controle deslizante mude enquanto é arrastado** (tempo, vidas...), senão a janela é refeita debaixo do mouse.
- **Conferido fora do jogo:** compila sem avisos, os testes de `tools/model-test` passam e os três layouts são XML válido apontando para classes que existem.

**Testada no jogo (14/12/2026):** "está tudo certo". Os testes das seções antigas abaixo usam os nomes dos botões do painel antigo.
- **Novos arquivos:** `Match/MatchEditing.cs` (as operações), `Notifier.cs` (log + aviso na tela). `MatchDefinition` ganhou `Lives`, `KillLimit`, `Clone()`, `GetOrAddTeam()`; `MatchStore` ganhou `ToXml`, `Save`, `Delete`, `FreeId`; `MatchRegistry` ganhou `Apply`, `Add`, `Remove`, `WarningsOf`; `PanelBuilder` ganhou `TextInput`.
- **Limite do teste fora do jogo:** `Quaternion.Euler` (velocidade de um spawn no ar com `speed` > 0) é chamada nativa do Unity e só roda no jogo; o teste usa velocidade 0 nessa parte.

## Veículo por time (F3)

- **Definição:** `<Team id="1" craft="tank-a.xml" craftHash="...">` no `.match.xml` (`TeamDefinition.CraftFile/CraftHash`). Na atividade, `<Data craft1= craftHash1= craft2= craftHash2=>` (FFA só leva o do time 1): viaja a todos os clientes dentro do XML da atividade, então quem tem o mod conhece o veículo mesmo sem ter o arquivo da partida.
- **De onde vem o veículo (`Loadout/CraftProvider.cs`):** o arquivo mora em `BepInEx\config\sp2servermod\crafts`; se não está lá, procura o mesmo nome na lista de veículos do próprio jogo. Hash = o do jogo (SHA-256 em base64 do XML comprimido, `CraftDatabase.ComputeHash(CompressCraftXml(xml))`): se a definição tem hash e o veículo do jogador tem outro, **não é usado** (mensagem: peça o arquivo ao organizador). Sem hash na definição, qualquer versão serve.
- **No painel (por time):** "Team craft" (nome ou "none"), **Use the craft I'm flying** (salva o veículo que você pilota na pasta `crafts` como `<id>-team<N>.xml` e grava o hash), **No fixed craft**, e **Craft from my list** (digite o nome de um veículo da sua lista; é copiado para a pasta). A linha "Team craft" no topo mostra o estado ao vivo do veículo do jogador (`TeamLoadout.Status`). Quem joga precisa ter o arquivo na pasta `crafts` (o organizador entrega a pasta); a transferência automática entre jogadores (opção B do plano) **não foi feita**; para veículos publicados no site, ver abaixo.
- **Veículo publicado no site (`Loadout/SiteCrafts.cs`):** no painel, "Craft from the website" aceita o link (`.../a/<id>/...` ou `.../Feedback/View/<id>`) ou o id. O mod baixa como o próprio jogo faz (`Game.GetDownloadAircraftUrl(id)` + `WebRequest.Get` do jogo, resposta "0" = não existe; bytes lidos por `Utility.LoadCraftXmlFromBytes`, sem a janela de download do jogo, e com tempo limite de 60 s), grava `crafts\site-<id>.xml`, lê o hash do arquivo gravado e põe `craftSite` (e `craft`, `craftHash`) no time. A atividade leva `craftSite1/craftSite2`: o jogador que entra no time e **não tem o arquivo** baixa sozinho (estado "downloading the team's craft from the website") e a troca segue como antes; falha de download = aviso e nova tentativa em 30 s. O id só aceita letras e dígitos (`ParseId`; usado no nome do arquivo). **Limites:** baixa sempre a revisão atual do autor: se ele publicar outra revisão, o hash não bate e o jogador é avisado (o jogo aceita `revision` no endereço, mas não há como saber o número da revisão que o organizador usou); só funciona com internet; o hash e o download só rodam dentro do jogo.
- **Troca no jogador (`Loadout/TeamLoadout.cs`, a cada 0,25 s):** quando o jogador local está numa atividade `SP2SM.*` e num time (Team1/Team2) que tem veículo: carrega o veículo, grava como oculto `__sp2_<partida>_t<N>__.xml` na lista do jogo (nomes entre dois sublinhados duplos ficam escondidos), guarda o `CraftId` anterior, põe o novo e chama `FlightUI.RestartHere()` (espera o veículo terminar de carregar e o tempo de espera do jogo). Dali em diante todo reaparecimento usa esse veículo porque o jogo reaparece com o `CraftId`. Ao sair da partida (ou ela sumir), o `CraftId` volta e o veículo é reiniciado com o próprio. Time espectador: nada. Veículo que não achou ou com hash diferente: avisa uma vez e tenta de novo a cada 30 s (o jogador pode pôr o arquivo na pasta).
- **Bloqueio:** `CraftIdLockPatch` (Prefix no setter de `NetworkPlayerScript.CraftId`) devolve o veículo da partida a qualquer tentativa de troca (Change craft, copiar veículo da lista, designer) com a mensagem "This match requires your team's craft"; rede de segurança: o `Tick` confere o `CraftId` e refaz. Se o jogo tiver compilado o setter dentro dos chamadores, só a rede de segurança age (um ou dois reinícios a mais). Os arquivos `__editor__.xml` do jogador não são tocados (só o `CraftId` muda).
- **Não é regra de servidor:** quem não tem o mod voa o que quiser. A checagem no servidor (recusar veículo com outro hash: o servidor recebe o hash em `NetworkAircraftScript.RpcLoadRemoteCraftServer`) fica na **F4**, junto com o resto da imposição no servidor.
- **Armadilha de compilação:** `Game.Instance` sozinho não compila neste projeto (existe um namespace `Game` no caminho); usar `Assets.Scripts.Game.Instance`.

## Regras no servidor (F4)

Tudo roda **onde o jogo é o servidor** (quem hospeda a partida; só ele precisa do mod). Funciona para jogadores com e sem o mod. As regras só valem para atividades `SP2SM.*`.
- **Contagem (do próprio jogo):** o deathmatch já soma "Score" (abates) e "Deaths" (mortes) de cada jogador em todas as máquinas; o mod só lê (`Rules/MatchRules.cs`). Eliminado = `lives` > 0 e `Deaths` ≥ `lives`.
- **Fim da partida (`Rules/MatchReferee.cs` + `RefereeLogic.cs`):** um Postfix em `NetworkedActivityScript.OnUpdateServer` (a cada 0,5 s, só com a partida em `Started`) olha os jogadores em `Playing/Starting`: **limite de abates** (individual; com times, a soma do time), **vidas** (o último jogador, ou o último time, com vidas vence; todos fora = empate; um jogador sozinho nunca "sobra": é preciso ter havido pelo menos 2). Ao decidir: mensagem a todos (`ShowMessageToAllPlayers`, texto de fábrica) e `EndActivity()`. O tempo continua sendo do jogo (o criador da atividade). `Server/Referee` liga e desliga.
- **Sem volta sem vidas (`Server/EnforceRespawn`):** (1) servidor: Prefix em `NetworkPlayerScript.RpcLogic___RpcSpawnPlayerAircraft___*` (nome achado pelo começo: o número do fim muda com atualizações) recusa o spawn de eliminado de partida em andamento, com mensagem (`ShowMessageToTargetPlayer`); vale para qualquer caminho (menu, teclas, Change craft, designer). (2) cliente com o mod: Prefix em `FlightScenePlayer.SpawnAircraft` recusa antes de despawnar (não deixa o jogador pela metade). (3) `CanJoinActivity` (Postfix): com vidas, ninguém entra numa partida já iniciada (senão sair e entrar daria vidas novas, porque a contagem é por entrada). O eliminado continua "Playing" e sem veículo (modo espectador é a F6).
- **Checagem de veículo (`Rules/ServerCraftCheck.cs`, `Server/CraftCheck` = Off | Log | Enforce):** Prefix em `NetworkAircraftScript.RpcLogic___RpcLoadRemoteCraftServer___*`: quando o veículo do jogador chega ao servidor (hash SHA-256 do XML comprimido, que o dono manda), compara com `craftHash<N>` do time do jogador na atividade, só com a partida em `Starting/Started` (no saguão cada um ainda voa o seu). Combina → linha `[craft check] ... the hash matches`. Não combina → aviso no log com os dois hashes; em `Enforce`, mensagem ao jogador com o nome do veículo (e o id do site) e `RequestDespawn()` do veículo. **Padrão: `Log`.** O hash do mod (`CraftProvider.HashOf`) agora é o do próprio jogo: grava o veículo num arquivo de sondagem oculto (`__sp2_probe__.xml`) e o lê de volta pela lista do jogo, como acontece com o veículo de qualquer jogador; a conta é a mesma que o dono faz ao mandar. **Não confirmado no jogo:** que o hash do organizador é igual ao que o servidor recebe; por isso `Log` primeiro. O servidor confia no hash que o jogador manda quando já tem o veículo em cache (não é proteção contra trapaça).
- **No painel:** seção "Server rules (when you host)" (Referee, No spawn without lives, Craft check: off / log only / enforce) e a linha "In the match" (vidas e abates do jogador local). Os controles deslizantes "Lives" e "Kill limit" agora valem de verdade.
- **Não feito:** `CompareScores` (placar com o sobrevivente primeiro), espectador (F6), contar mortes do Armor Mod (usam a morte do jogo, deve contar, não verificado), HUD de vidas (F5). Um eliminado que sai e volta antes do início não ganha vidas (a contagem some com a saída, mas o `CanJoinActivity` impede a volta depois do início).

## Feedback na tela (F5)

- **Para todos, com ou sem o mod (`Server/Announce`, padrão ligado; no servidor, em `Rules/MatchReferee.cs`):** mensagens de fábrica (`ShowMessageToAllPlayers`) numa fila, uma a cada 1,5 s para uma rajada de mortes não enterrar as outras: o início ("The match begins: time 5:00, two teams, 3 lives each, first to 10 kills."), cada morte quando a partida tem vidas ("B was shot down by A: 2 lives left."; o nome do abatedor só aparece quando exatamente um jogador morreu e exatamente um jogador pontuou desde a última olhada, senão fica sem), e a eliminação ("B is out of lives (shot down by A). 2 players left." / com times "Alive: team 1 1, team 2 1."). Sem vidas na partida não há mensagem de morte (seria uma por morte). O fim da partida (F4) vem depois do que ainda estava na fila. Os textos são lógica pura (`RefereeLogic`), testada fora do jogo.
- **Para quem tem o mod, em `Feedback/MatchHud.cs` (`Display/MatchDisplay`, padrão ligado):** barras na borda esquerda, no meio da altura (o canto esquerdo de cima é do menu do jogo e o direito de baixo do Armor Mod), feitas como as do Armor Mod (botão `btn btn-flight` com barra que enche, `main-ui`, atrás dos menus do jogo): **Time** (tempo que falta, vermelho nos últimos 30 s), **Lives** (as suas, vermelho com 1 ou menos, "OUT" sem vidas), **Kills** (com o limite, se houver), **Alive** (com vidas: vivos/total, ou "a vs b" com times) e **Teams** (abates de cada time, na cor do seu). Só aparecem com a partida em `Starting/Started/Ending` e você dentro dela; recalculadas a cada 0,25 s e só tocam nos widgets quando algo muda. Lê tudo do que o jogo já compartilha (placar, tempo, dados da atividade): nada novo na rede. Falha → a exibição se desliga sozinha e o log diz.
- **Marcadores no mundo (`Feedback/SpawnMarkers.cs`, `Display/SpawnMarkers`, padrão ligado):** antes da partida começar (`Created/Initialized`), um anel e "Spawn N  1.2 km" nos spawns do seu time (FFA: time 1), lidos dos `StartLocations` da atividade e mostrados com widgets do jogo (em `main-ui`, reposicionados em `Canvas.willRenderCanvases` a partir do ponto convertido para a origem flutuante). Somem ao começar a partida. Não é o raio vertical do organizador (esse é do painel e só dele).
- **Link do veículo no chat, para quem não tem o mod (`Server/CraftLink`, padrão ligado; `MatchReferee.SendCraftLinks/ChatTo`):** quando um jogador entra num time cujo veículo é do site (`craftSite<N>`), o servidor escreve no chat dele "Team N's craft: https://www.simpleplanes.com/a/<id>  (open it, download it, then Change craft and restart)", uma vez por time; e de novo quando a checagem de veículo (`ServerCraftCheck`) vê um veículo diferente do do time (em `Log` e `Enforce`). O jogo transforma qualquer endereço de simpleplanes.com recebido no chat em link clicável (`ChatMessages.ReplaceUrlsInMessage`: `<link=url>url</link>` azul; conferido fora do jogo com a própria classe do jogo). A mensagem sai pelo método **privado** `FlightSceneNetworkScript.SendChatMessageToTarget(conexão, -1, bytes)` (o que o servidor usa para responder um chat; dono -1 = mensagem do servidor, sem nome), chamado por reflexão (a checagem de compatibilidade confere que existe). **Limites:** o texto do link é o próprio endereço: o chat não aceita rótulo ("[Vehicle](url)" aparece com os colchetes e o endereço inteiro; o jogo ainda escapa `[` e `]`), então não dá para esconder o endereço de quem não tem o mod. O jogador precisa ter o chat ligado. O dono do jogo que hospeda não recebe (é quem manda). Só funciona com `craftSite` (veículo do site). **Quem tem o mod não recebe** (ver "Quem tem o mod" abaixo): um membro novo do time espera `ModHello.GraceSeconds` (7 s) pelo "hello" antes de ser tratado como jogador sem o mod; no caso de veículo diferente na checagem (`ServerCraftCheck`) o link vai a qualquer um.
- **Quem tem o mod (`Net/ModHello.cs`):** o cliente com o mod avisa "eu rodo o mod" (HELLO, tipo 210) a cada 5 s, só quando não é o servidor e há mais de um jogador. Vai pelo canal de mensagens de peça do jogo (`INetworkAircraft.SendPartNetworkMessage`, numa peça do veículo do próprio jogador: precisa de veículo carregado), que o jogo entrega a todos e que ignora tipos desconhecidos (quem não tem o mod nada vê). `HelloMessagePatch` (Prefix em `NetworkAircraftScript.ProcessPartNetworkMessage`) pega o tipo 210 e deixa os outros passarem (convive com o patch do Armor Mod, tipos 200 a 203). O host guarda o hello por 15 s (`ModHello.IsModded(idDoJogador)`; o jogador local conta como tendo o mod). No painel, "Players with the mod: 2 of 3 (counting you)". Padrão copiado do `NetSync` do Armor Mod, que já funciona no jogo; **nesta cópia ainda não testado**.
- **Painel:** seção "Match display (only you)" (os dois interruptores) e "Announce on screen" em "Server rules".
- **Posição das barras:** `MatchHud` usa `anchor=MiddleLeft`, `position=15 90 - 40·i`; se ficar torta (a âncora `MiddleLeft` e os deslocamentos são suposições a confirmar), os números estão no topo do arquivo. Não verificado onde o jogo mostra o seu próprio resumo de placar da atividade.
- **Não feito:** marcadores de companheiros/inimigos, ponto A (objetivos), HUD do espectador (F6).

## Modo espectador (F6)

`Spectator/Spectator.cs`; só para quem tem o mod; só uma câmera, **sem mexer no estado do jogador na atividade** (decisão: `ChangePlayerState(Spectating)` tiraria o jogador da lista de quem está jogando e o árbitro deixaria de ver "todos fora" e de contar os vivos; o eliminado continua "Playing", sem veículo e sem vidas, como o servidor já o trata).
- **Quando liga:** o jogador local está numa atividade `SP2SM.*` em `Started/Ending` e está eliminado (`MatchRules.IsEliminated`). Desliga quando a partida acaba, o jogador sai dela ou o espectador é desligado (`Spectator/Enabled`, painel "Spectator camera"). Ao ligar: mensagem "You are out of lives: you are watching the others (, previous, . next)".
- **A câmera:** a "câmera de impacto" do próprio jogo (`KillCameraController`, via `CameraManagerScript.EnterKillCam(PartScript)`: orbita a peça com o mouse, distância 15 m, centrada no corpo rígido se houver) na `MainCockpit` do alvo. A cada 0,5 s confere se a câmera ainda está no alvo e, se o jogo a tirou (ele põe o jogador a pé quando o veículo some), põe de volta. Ao terminar: `ExitKillCam()` (cai na visão de cabine se a anterior já não existe).
- **Alvos:** jogadores da atividade que não sou eu, não estão eliminados e têm veículo inteiro (`Aircraft` não nulo, não `CriticallyDamaged`, cockpit ativo); o meu time primeiro, depois por id (ordem estável). Se o alvo morre, sai ou é eliminado, passa sozinho para o próximo; sem ninguém: "Out of lives. Nobody left to watch." e a câmera fica onde está.
- **Teclas (`Spectator/NextKey` = `.`, `PreviousKey` = `,`):** próximo e anterior; não valem digitando em campo de texto. A tecla de trocar a vista do jogo (C) e a de vista anterior ficam sem efeito enquanto espectador (`SpectatorViewKeyPatch/SpectatorViewKeyDownPatch`, o mesmo que o Armor Mod faz na mira), senão tirariam a câmera do alvo.
- **Dica:** uma caixa na parte de baixo da tela ("Watching NOME (team 1)      , previous   . next"), que é um botão do jogo (clicar = próximo); no painel a linha "Spectator" mostra o mesmo.
- **Dúvidas para o jogo:** (1) a câmera de impacto orbitando um veículo de **outro jogador** (cópia de rede): o `KillCameraController` usa o `Rigidbody` pai da peça, se não houver cai na posição da peça, e as cópias de rede podem não ter corpo físico (risco 7 do plano); (2) se o jogo, ao eliminado ficar a pé, reinicializa as câmeras com frequência (`ReinitializeCameras`): a recolocação de 0,5 s cobre, com um piscar; (3) o servidor recusa o spawn do eliminado, então ele fica sem veículo (a pé) o resto da partida.
- **Não feito:** câmera livre sem alvo; trocar de alvo pelo painel de jogadores do jogo; espectador para quem não tem o mod (não há como: o jogo não tem espectador, e sem o mod só há a vista a pé).

## Distribuição (pacote de teste v0.7.0, 2026-11-25)

- **Gerar:** `python tools/make-dist.py` (compila Release, lê a versão de `SP2ServerModPlugin.cs`, preenche `{version}` nos textos de `dist-src/` e monta `dist/SP2ServerMod-<versão>.zip`). Não publica nada.
- **Conteúdo do zip** (descompacta na pasta do jogo): `BepInEx/plugins/SP2ServerMod/SP2ServerMod.dll`, `README.txt` (instalar, fazer uma partida, regras, como reportar, limites) e `TEST-PLAN.txt` (roteiro com host, jogador com o mod e jogador sem o mod; os mesmos casos da F7). Textos em inglês, com fim de linha do Windows.
- **v0.7.0:** número escolhido por mim (o 0.1.0 era das fases iniciais); basta mudar `Version` e rodar o script de novo. O log de partida ganhou uma linha com a versão do jogo e as regras em vigor ("Game ..., Server rules (when this game hosts): ...").
- **Conferido:** compila sem avisos; os 101 testes fora do jogo (arquivo, XML, atividade, árbitro, mensagens, link) e a checagem de compatibilidade contra as DLLs reais do jogo passam rodando contra ESTA DLL de Release (SHA-256 `7fc388cc...`); o zip foi extraído numa pasta temporária e a DLL de dentro tem o mesmo hash.
- **Decisões que ficaram como estavam (o Luciano ainda não respondeu):** id do plugin `com.yourname.sp2servermod` (mudar renomearia o `.cfg`); sem licença; nenhuma marca `RELEASE-STRIP` (nada aqui é só de desenvolvimento: o `OnDestroy`/`Shutdown` também protege a saída do jogo e o `CompatibilityCheck` ajuda nos relatos); `Server/CraftCheck` continua em `Log`.
- **Para o teste:** pôr a DLL em `plugins` (nunca também em `scripts`; a cópia `SP2_ALT` do Luciano tem uma DLL de desenvolvimento em `scripts`, tirar de lá para testar o pacote).
- **Não feito (F7, depois dos testes):** os reparos do item 1 do plano (reenvio do "The match begins" depois do F6, aviso de compatibilidade no painel, limpeza dos arquivos ocultos), levar os testes para `tools/` do repositório, `PATCH_NOTES.md`, repositório git, nome/id definitivo e licença.

## Repositório e release (2026-11-26)

- **Repositório:** https://github.com/Luciano-crtl/SP2-Server-Mod (**público**; o Luciano o criou vazio em 20/11 e, perguntado, escolheu publicar nele). Branch padrão `master`. Sem licença (todos os direitos reservados): decisão pendente do Luciano. `.gitignore`: `bin/`, `obj/`, `.vs/`, `dist/`.
- **v0.8.0:** commit `410b052` em `master`, tag anotada `v0.8.0`, release no GitHub marcado como **pré-lançamento** (versão de teste) com `SP2ServerMod-0.8.0.zip` anexado (SHA-256 `6e2ce523...`; baixado de volta anonimamente e conferido). A DLL de dentro (`b5e4a697...`) é a que passou nos 122 testes de `tools/model-test`.
- **Como fazer o próximo release:** (1) mudar `Version` em `SP2ServerModPlugin.cs`; (2) `python tools/make-dist.py` (compila e monta o zip); (3) rodar `tools/model-test` contra a DLL de Release (`dotnet build -p:ModConfiguration=Release`, `dotnet run --no-build`); (4) commit em `master`, `git tag -a v<versão>`, `git push origin master` e `git push origin v<versão>`; (5) `python tools/publish-release.py` (cria o release e anexa o zip; usa o login que o git já tem, pelo credential manager, sem imprimir o token). **Nada disso sem o "sim" explícito do Luciano.** O `gh` (GitHub CLI) não está instalado nesta máquina; por isso o script usa a API.
- **Lição:** o `master` deste repositório guarda o código-fonte completo (não há nada só de desenvolvimento para tirar, ao contrário do Armor Mod).

- **v0.9.0 ("Alpha v0.9.0", pré-lançamento, 14/12/2026):** mapa, tipos de spawn, três janelas, trava de armas e ajustes de feixes. O texto do release é a seção da versão em `PATCH_NOTES.md` (o `publish-release.py` a lê; criar a seção antes de publicar). Publicado com boa parte **sem teste no jogo** (lista no fim das notas).

## Vários veículos por time (v0.8.0, 2026-11-26)

- **Modelo:** `TeamDefinition.Crafts` = lista de `CraftChoice` (`File`, `Hash`, `Site`, `Label` = o nome do próprio veículo, limpo por `CraftList.CleanLabel`: letras, números, espaço e `- _ . ( ) '`, 24 caracteres), no máximo `CraftList.Max` = 8. `Match/CraftChoice.cs` (sem nada do jogo, testado fora dele): `Upsert` (mesmo arquivo substitui), `IndexOfHash`, `Write/Read` do `<Data>` da atividade, `From`, `Accepts` (regra do servidor) e `DefaultIndex`. No `.match.xml`: `<Craft file= hash= site= label=/>` dentro de `<Team>`; o formato antigo (um veículo em atributos de `<Team>`: `craft`, `craftHash`, `craftSite`) ainda é lido como o primeiro da lista; a v0.7.0 não lê o formato novo (um arquivo gravado pela 0.8.0 perde os veículos se aberto na 0.7.0).
- **Atividade:** `<Data>` leva `<Craft team="1" file= hash= site= label=/>`, um por veículo (substitui os atributos `craft1/craftHash1/craftSite1`; a 0.7.0 não entende os novos). Tudo que chega pela rede é limpo em `CraftList.From` (arquivo só nome, id só letras e números).
- **Painel do host (por time):** desde 14/12/2026 a lista é por tipo de spawn (ver "Tipos de spawn"). Arquivos de veículo em voo: `<partida>-team<N>-<k>.xml` (primeiro `k` livre; `CraftProvider.NextFileName`); o mesmo hash não entra duas vezes. Cada veículo guarda o nome do próprio veículo como rótulo.
- **Jogador com o mod (`TeamLoadout`):** escolhe um da lista do seu time; padrão = o primeiro que ele pode usar (`CraftProvider.Available`: arquivo aqui, na lista do jogo, ou com id do site). Escolher: botões "Your team's crafts" no topo da janela (azul = o escolhido; "(missing)" = sem o arquivo) ou clicar na barra "Craft" da tela de voo (escolhe o próximo; `Feedback/MatchHud`, só com mais de um veículo). **Antes da partida começar (`Created/Initialized`) o veículo é trocado na hora; com a partida em andamento a escolha só vale no próximo reaparecimento** (`CraftId` muda, sem `RestartHere`), para ninguém trocar de veículo no ar. Cada veículo tem o seu arquivo oculto `__sp2_<partida>_t<N>_<k>__.xml`. A escolha fica na memória (por partida e time).
- **Servidor:** `CraftList.Accepts`: aceita qualquer veículo da lista; sem veículos no time, ou com algum veículo sem hash (nada para comparar), aceita tudo. A mensagem de recusa lista os nomes e, para os que têm id do site, o chat recebe uma linha por veículo ("Team 2 craft 2 of 3, Heavy Tank: <link>"; com um veículo só, o texto de antes). Quem não tem o mod e entra no time recebe uma linha por veículo com id do site.
- **Testes fora do jogo:** agora no repositório, `tools/model-test` (122 verificações): compile o mod primeiro (`dotnet build SP2-Server-Mod\SP2-Server-Mod.csproj`) e depois, na pasta do teste, `dotnet build` e `dotnet run --no-build` (`-p:ModConfiguration=Release` para testar a DLL de Release). **Não testado no jogo:** os botões e a barra de escolha, a troca antes e durante a partida, o servidor aceitando dois veículos de um time.

## Cor dos marcadores de jogador (IFF, `Feedback/EnemyTint.cs`)

- **Cores do jogo** (estilo `target-color` nos assets): azul = `friendly` (mesmo time), **verde** = `neutral`, vermelho = `enemy`, cinza = sem classe. O marcador é o `TargetBoxScriptJuicy`, classe pelo `TrackedTarget.AggressionLevel`; o alvo de um jogador remoto é um `PlayerTarget`.
- **1ª tentativa, falhou no jogo (14/12/2026):** Postfix em `TeamAggressionManager.GetAggressionLevel` casando os números de time do jogo. O patch aplicou sem erro e os dois lados continuaram **azuis**; azul indica que o jogo via o mesmo número de time (o patch saía logo nesse caso). Por que os números coincidem: **não sabemos**.
- **2ª, funciona (testada no jogo pelo Luciano em 14/12/2026):** `EnemyMarkerPatch`, Prefix em `TargetBoxScriptJuicy.LateUpdate`, decide pela equipe de cada jogador **na atividade** (`activity.GetPlayer(x).Team.Id`), sem usar os números de time. Só muda o marcador (mira automática, mísseis e dano seguem os números do jogo). Cada decisão sai uma vez no log como `[IFF] '<nome>' ...`, com os números de time (você, jogador, marcador).
- **Causa (do log do mesmo teste):** no cliente, o número de time do jogo era **0** para você e para os outros jogadores, por isso o jogo via todos como amigos. Só o marcador ficou certo: no teste seguinte **o radar não travava as armas no adversário** (ver a seção abaixo).
- **ScriptEngine na pasta da Steam (14/12/2026):** copiado de `C:\Geral\SP2_ALT`, com `LoadOnStart = true`; a DLL do mod fica agora em `BepInEx\scripts` (copiar e apertar F6), **não** em `plugins`. Carregar assim nessa pasta **funciona** (o `Player.log` mostra o ScriptEngine carregando o mod).

## Números de time do jogo: trava de armas (`Rules/TeamNumbers.cs`, 14/12/2026; **testado no jogo pelo Luciano como cliente: o radar trava o adversário**)

- **Por que não travava:** armas, radar e torres decidem amigo/inimigo pelo número de time (`TargetingSystem` → `TeamAggressionManager.GetAggressionLevel`); número igual = `Friendly`, e o míssil não aceita alvo `Friendly` (`MissileSeeker.CanAcquireTarget`).
- **Por que o número era 0 (lido no código do jogo, coerente com o log):** `DeathmatchActivityScript.IsTeamBasedDeathmatch` só é lido em `ReadPayload` (no cliente). No servidor, `ServerInitialize` reserva os números **antes** disso, e guarda 0 para os dois times. É um defeito do jogo no deathmatch em equipes. O servidor do teste era de outro jogador.
- **Reparo 1 (quem hospeda tem o mod):** Prefix em `NetworkedActivityScript.ServerInitialize` marca o deathmatch como de dois times nas partidas `SP2SM.*`; o próprio jogo dá um número a cada lado. Vale para todos, com ou sem o mod.
- **Reparo 2 (servidor de outra pessoa):** se os dois lados têm o mesmo número, **só neste computador** os jogadores passam a ser 98 (time 1) e 99 (time 2), pelo método do próprio cliente (`RpcLogic___ChangeTeamClientRpc___*`), e `GetAggressionLevel(98, 99)` = `Hostile`. Ao sair da partida o número do servidor volta. Os outros jogadores sem o mod continuam sem travar. Ao travar, o jogo manda ao servidor a relação 98–99 (números que ninguém usa).
- **No jogo (log de 14/12/2026, cliente):** os dois times vinham com 0 e passaram a 98/99; depois disso o jogo marcava o adversário como `Hostile` por conta própria. Quando se entra no time, o número 0 do servidor pode chegar depois da troca; a próxima olhada (0,25 s) refaz. Reparo 1 (hospedando): não testado.
- **Configuração:** `[Teams] FixTeamNumbers`. No log: `Teams: the server gave both sides the game team number 0...` (cliente) ou `Teams: this game is the server...` (host).
- **O que testar:** (1) partida TDM no servidor de outro: o radar trava o adversário, o míssil segue, o companheiro continua azul e não trava; o `[IFF]` mostra 98/99; (2) hospedando: idem, e um jogador sem o mod também trava; (3) sair da partida e entrar de novo.

## Mapa para configurar as partidas (`MapView/`, 14/12/2026)

Câmera própria desenhando o mundo em tempo real. **Só abre pelo botão "Map" do editor da partida** (a tecla M foi removida a pedido do Luciano: o mapa é só para configurar). A primeira versão **foi testada no jogo** (60 fps com o mapa aberto, spawns criados e apagados; a água piscava). A segunda (UI do jogo, menu do botão direito) o Luciano **abriu no jogo**: as janelas aparecem, a seta de velocidade foi usada e o log não teve erros; o resto dela não foi confirmado. **Os tipos de spawn (abaixo) só compilaram e passaram nos testes fora do jogo.**

- **Vista:** ortográfica; **botão do meio arrastando** gira (`Heading`) e inclina (`Pitch` 30° a 90°; quase de cima ou quase norte "encaixa"). Roda = zoom no mouse (50 m a 26 km), botão esquerdo = mover.
- **Rosa dos ventos** (canto superior esquerdo; `MapView/CompassRose.cs`, desenho próprio sem nada do jogo): gira com a vista, letras sempre em pé; clicar volta o norte para cima (a inclinação fica).
- **Sem botões de câmera na barra** (pedido do Luciano; saíram Isometric/Top view, Turn, My craft e Spawns). Ficaram como teclas: `H` = meu veículo, `F` = todos os spawns.
- **Seletor de time (barra de cima, "New spawns for"):** diz de qual time são os spawns adicionados no mapa (`SpawnMap.Team`). Em FFA, adicionar um spawn do time 2 liga "Two teams". O botão "Types" mostra/esconde o painel "Spawn types".
- **Botão direito no mapa:** janela pequena no mouse com todos os tipos (ícone e nome); o spawn nasce do time escolhido na barra.
- **Botão direito num spawn:** botões de ícone para trocar o tipo, altura (0 a 3000 m acima do chão ou do mar, de 10 em 10), "+ Velocity arrow" (ou "Start speed" e "Remove velocity arrow"), "Go there", "Delete spawn".
- **Setas:** arrastar a ponta gira (de 5 em 5°). Com velocidade (seta amarela) o comprimento também é a velocidade (5 a 400 m/s). A velocidade vale **também no chão e na água** (o jogo dá a velocidade antes de pousar o veículo: `PositionAtLocationInternal`). **Não verificado no jogo** que o veículo no chão larga mesmo andando.
- **Spawns:** teclas `1` a `9` criam, no lugar do mouse, um spawn do 1º, 2º... tipo da lista (não valem digitando num campo); arrastar o ponto move (mantém a altura). Tudo grava na hora. No mapa o spawn é um disco da cor do time com o ícone do tipo e o número.
- **Tipo "Water" em terra e tipo "Ground" na água** ganham um "!" no mapa e um aviso.
- **Altura e água (`Match/SpawnMath.cs`, testado fora do jogo):** altura 0 em terra = `onGround`, 1 m acima; altura 0 na água = `onGround=false`, 0,5 m acima do mar (o "no chão" do jogo poderia pousar o veículo no fundo raso). O chão sob um spawn é um raio vertical que ignora veículos e a camada da água (`MapWorld.GroundAt`). **Não verificado no jogo** que um barco larga bem assim.
- **Água (`MapView/MapSea.cs`):** a água do jogo (Crest) é construída em volta da câmera do voo, por isso piscava na câmera do mapa. A câmera do mapa agora não desenha a camada da água e desenha um plano azul liso no nível do mar (`GameWorld.SeaLevel`). Rios acima do nível do mar podem não aparecer como água.
- **UI do jogo (`MapView/MapScreen.cs`, `MapWindows.cs`):** o mapa tem um canvas próprio (ordem 30000) com um `WidgetContext` do jogo (`UserInterface.CreateContext`); as janelas são `ModDialogScript` normais (layouts `Mods/SP2ServerMod/MapBar|MapTeams|MapStatus|MapMenu` em `ServerPanel`), os textos são widgets do jogo; só os pontos, linhas e setas são imagens desenhadas. **A janela do template "dialog" ocupa a tela inteira por fora:** para posicioná-la, mover `Panel.Rect`, não `Widget.Rect`.
- **Marcadores de spawn e caixa do espectador** também passaram a ser widgets do jogo (em `main-ui`); não há mais `OnGUI`. A caixa do espectador é um botão (clicar = próximo jogador).
- **Enquanto aberto:** `MapInputPatch` faz `UserInterface.AllowKeyboardInputs` devolver false; a câmera do voo fica com `cullingMask = 0`, sem pós-processamento; oclusão desligada, `lodBias` alto só de perto, terreno com `pixelError` 5; textura sem alfa, no máximo 10 quadros por segundo quando nada mexe. `MapCamera.Close` devolve tudo.
- **Lugares distantes:** com zoom abaixo de 3 km de meia-altura, o centro da vista entra em `ProximityLoader._playerTransforms` (~7 s; testado na sonda 2 como cliente, **não hospedando**).

**A conferir no jogo:** (1) o menu do botão direito abre junto do mouse; (2) a água não pisca; (3) altura e seta de velocidade, e a largada com elas (avião no ar, barco na água, carro andando); (4) marcadores de spawn antes da partida e a caixa do espectador; (5) o X do mapa; (6) ao fechar, a imagem do voo normal; (7) F6 com o mapa aberto; e a lista de "Tipos de spawn" abaixo.

**Estudos anteriores (sondas, fora do repositório):** o terreno inteiro fica sempre carregado (12 terrenos 8100 m, x 0..16200, z -40500..8100); pistas e construções são `ProximityLoadedObjects` com distâncias de 3 a 40 km; o mapa do Terrain Diffusion não serve (tiles do servidor dele).

## Tipos de spawn editáveis (14/12/2026; **só compilados e testados fora do jogo**)

Pedidos do Luciano: ícones "como no War Thunder"; depois, poder apagar os quatro prontos e criar os próprios, com ícone próprio. Substitui o `enum SpawnKind`.
- **Biblioteca única** (`Match/SpawnTypes.cs`, sem nada do jogo): `SpawnType { Id, Name, Icon, Domain (Air | Water | Ground) }`, até 12, guardada em `sp2servermod\spawntypes.xml` (vale para todas as partidas; arquivo quebrado vira `.broken-<hora>` e voltam os quatro de fábrica: fighter, bomber, ship, land). `Domain` só decide o aviso de terra/água e a velocidade inicial de uma seta nova.
- **Modelo:** cada spawn tem `SpawnPoint.TypeId` e cada time uma lista de veículos por tipo (`TeamDefinition.CraftsFor/CraftTypes/AllCrafts/Add/RemoveType`, até 8 por tipo). No `.match.xml`: `<Spawn type=>`, `<Craft type=>` e `<Types>` com as definições dos tipos usados (quem recebe o arquivo ganha os tipos que não tem). Arquivo antigo: sem atributo ou `aircraft` = fighter. Na atividade: `<SpawnType>` (toda a biblioteca, para o jogador ver os nomes do organizador), `<Craft type=>` e `sp2smType=` em cada `<Location>` (o jogo ignora).
- **Apagar um tipo** (`MatchEditing.DeleteType`): pergunta antes (quantos spawns, veículos e partidas); os spawns viram o primeiro tipo que sobrar (fighter, se existir) no mesmo lugar e as listas de veículos daquele tipo saem, **em todas as partidas carregadas**. O último tipo não se apaga.
- **Painel "Spawn types"** (canto superior direito do mapa, `MapTypesScript`): os tipos em lista (como as partidas do painel principal). Aberto, o tipo mostra nome, "Change icon", "Delete type", "Moves in" e as duas colunas de veículos por time; no fim, "+ New spawn type".
- **Ícones:** 10 desenhos próprios (`Match/KindShapes.cs`: fighter, bomber, helicopter, rocket, ship, submarine, tank, truck, anchor, star) e imagens do usuário (`.png/.jpg` até 4 MB em `sp2servermod\icons`; "+ My own picture" copia o arquivo do caminho colado, "Open icons folder" abre a pasta). No arquivo fica `file:<nome>`. Imagens próprias aparecem com as cores delas. **Outros jogadores precisam do mesmo arquivo**, senão veem uma estrela. Os testes gravam `icons.bmp` e `compass.bmp` em `tools/model-test/bin/...` para olhar.
- **Editor e barra:** botões de ícone por time escolhem a lista mostrada e o tipo do próximo "+ spawn where I am" (`MatchEditing.NewType`); "More" do spawn troca o tipo.
- **Nascer no spawn do tipo (`Rules/TypedSpawns.cs`):** o jogo escolhe o lugar **no servidor**, rodando os spawns do time; dois Prefix (`RegisterPlayerWithInitialStartLocation` = primeiro nascimento; `GetPlayerSpawnLocation` = reaparecimentos) mudam o "próximo" (`_startLocationsNextIndex`) para o próximo spawn do tipo do jogador. **Só o host precisa do mod.** O tipo vem de: escolha do próprio host (`TeamLoadout.CurrentType`); o que o jogador com o mod avisou no HELLO (`|k=<id>`); senão o hash do veículo que o servidor recebeu (`ServerCraftCheck`) procurado nas listas. Veículo fora das listas = spawn do primeiro tipo; time sem veículos, ou sem spawn do tipo = o jogo escolhe como antes. Log: `[spawn] nome (team N, Bomber) starts at spawn K`.
- **A conferir no jogo:** (1) rosa dos ventos: aparece no canto, gira junto e o clique volta ao norte; (2) botão do meio: girar e inclinar, e o mapa continua certo inclinado (clicar, arrastar spawn, zoom); (3) teclas `H`, `F`, `1` a `9`; (4) criar, renomear, trocar ícone e apagar um tipo; imagem própria; "Open icons folder"; (5) hospedando: `Patch applied: TypedFirstSpawnPatch` e `TypedRespawnPatch`, e cada um nasce no spawn do seu tipo (linhas `[spawn]`); (6) jogador **sem** o mod com um veículo da lista (depende do hash do servidor ser igual ao do organizador, **ainda não confirmado**).

## Editor só com as configurações da partida (14/12/2026; **só compilado e testado fora do jogo**)

Pedido do Luciano: o menu da partida não tem nada de spawn, só **um** botão "Open spawn map (n spawns)". Saíram as colunas dos times e a barra "Minimize" (`SpawnBarScript` apagado; não se cria spawn voando pelo painel, só pela tecla Insert, que apenas anota a posição). Spawns, tipos e veículos de cada time: tudo no mapa (menu do botão direito e painel "Spawn types"). A descrição é uma caixa de várias linhas (`PanelBuilder.LongTextInput`, o `<Input lineType="MultiLineNewline">` do próprio jogo), até 500 caracteres, gravada ao sair do campo.

**Lição:** um texto com `overflow="Ellipsis"` numa linha mais baixa que o estilo do jogo (26) **não é desenhado**. `Row` e `LiveLine` usam `Overflow` nas linhas baixas.

## Mapa e feixes: ajustes de 14/12/2026 (**só compilados e testados fora do jogo**)

Pedidos do Luciano.
- **Seta de velocidade pelo botão direito:** segurar o botão direito na ponta da seta de um spawn e arrastar cria a seta de velocidade (o comprimento é a velocidade; começa em 5 m/s). Soltar sem mexer abre o menu do spawn, como antes. O botão esquerdo na seta continua só girando (ou girando e mudando a velocidade, se já houver).
- **Altura AGL ou ASL** (botões no menu do spawn, padrão AGL): `SpawnPoint.AboveSea`, no arquivo `<Spawn alt="asl">`. Muda o que o controle mostra (acima do chão/água ou acima do mar, até 5000 m) e o que se mantém ao arrastar o spawn. Trocar o modo não move o spawn. Altitude abaixo do terreno = no chão (`SpawnMath.SetAltitude/AltitudeOf`).
- **Feixes:** acabaram os feixes por spawn (e o "Vertical beam" do menu). Agora só aparecem para **quem criou a atividade** (`activity.IsActivityHost`, não o host do servidor), enquanto está nela, com a opção "Spawn beams" ligada (`Beams/SpawnBeams` no `.cfg`, **padrão desligada**; painel principal, "Spawn beams and files").
- **Círculo da área de spawn:** botão "Show spawn areas" abaixo do "Spread" (vale para todos os spawns, só no mapa, em escala real; achatado quando o mapa está inclinado). O jogo espalha até `spread` metros **para cada lado** (lido em `PositionUtility.FindClosestPosition` e `StartingLocationScript`), então o raio é o spread. Com 15 m, só se vê com zoom.

## Arquivos

```
SP2ServerModPlugin.cs      plugin, configurações (teclas), Update, OnDestroy
CompatibilityCheck.cs      confere por reflexão o que o mod usa do jogo ([COMPAT] no log)
Match/MatchDefinition.cs   modelo da partida (tipos de spawn incluídos) e validação
Match/SpawnTypes.cs        os tipos de spawn do organizador e o arquivo deles, sem nada do jogo
Match/KindShapes.cs        os desenhos dos ícones prontos, sem nada do jogo
Match/MatchStore.cs        lê e grava os .match.xml (Save atômico, Delete com cópia, FreeId, exemplo)
Match/SpawnMath.cs         altura de um spawn sobre o chão ou o mar, sem nada do jogo (testado fora dele)
Match/MatchRegistry.cs     gera o <Activity>, registra/retira da lista do jogo, guarda as partidas lidas e o estado
Match/MatchEditing.cs      o que o painel faz: criar, duplicar, apagar, spawns (adicionar/mover/apagar), ir até o spawn, veículo do time
Loadout/CraftProvider.cs   de onde vem o veículo de um time, o hash, salvar o veículo em voo na pasta crafts
Spectator/Spectator.cs     câmera de espectador para o eliminado (alvo, teclas, dica, bloqueio da troca de vista)
Feedback/MatchHud.cs       barras do estado da partida na tela (tempo, vidas, abates, vivos, times)
Feedback/SpawnMarkers.cs   ícone e distância nos spawns do seu time antes da partida começar
Rules/MatchRules.cs        lê vidas, limite de abates, mortes e abates da atividade; quem está eliminado; texto "In the match"
Rules/RefereeLogic.cs      a decisão de fim de partida, sem nada do jogo (testável fora dele)
Rules/MatchReferee.cs      o árbitro no servidor, recusa de spawn, entrada tardia
Rules/ServerCraftCheck.cs  checagem do veículo (hash) no servidor
Rules/TeamNumbers.cs       números de time do jogo para as armas travarem no outro time
Rules/TypedSpawns.cs       cada jogador nasce no spawn do tipo do seu veículo (no servidor)
Loadout/SiteCrafts.cs      baixa veículos publicados no site (link ou id), salva em crafts\site-<id>.xml
Loadout/TeamLoadout.cs     troca o veículo do jogador local ao entrar num time, bloqueia a troca, devolve o próprio
Notifier.cs                mensagem no log e na tela
SpawnMarker.cs             tecla (e botão) que anota a posição de um spawn
UiFocus.cs                 não disparar teclas do mod enquanto se digita (chat, campos)
Patcher.cs                 aplica cada patch Harmony isolado, id único por cópia, retira no OnDestroy
Beams/SpawnBeams.cs        raios verticais nos spawns
UI/ServerPanel.cs          botão no menu de voo, qual das três janelas está aberta, layouts XML
UI/ModDialogScript.cs      o que as três janelas têm em comum (reconstrução, linhas ao vivo, visibilidade)
UI/ServerPanelScript.cs    janela principal: lista de partidas e configurações gerais
UI/MatchEditorScript.cs    editor de uma partida, uma coluna por time
UI/CraftRows.cs            botões dos tipos e a lista de veículos de um time e tipo (editor e mapa)
UI/KindIcons.cs            os ícones (prontos e do usuário) como sprites
UI/PanelText.cs            textos sobre partidas, spawns e jogadores
UI/PanelBuilder.cs         controles do jogo (portado do Armor Mod), linhas, colunas e item de lista
UI/UiPatches.cs            os três patches da interface
Feedback/EnemyTint.cs      marcador vermelho para jogadores do outro time
MapView/SpawnMap.cs        o mapa: abrir/fechar, gestos, teclas, o que é desenhado por cima
MapView/MapWindows.cs      as janelas do mapa (barra com o seletor de time, "Spawn types", menu do botão direito, estado)
MapView/CompassRose.cs     o desenho da rosa dos ventos, sem nada do jogo
MapView/MapSea.cs          o mar liso do mapa e as camadas de água
MapView/MapCamera.cs       a câmera do mapa e o que ela muda (e devolve) no jogo
MapView/MapScreen.cs       canvas do mapa com a UI do jogo, marcadores e textos
MapView/MapWorld.cs        limites do mundo, o que está sob o mouse, carregar lugares distantes
MapView/MapMath.cs         geometria tela/mundo, sem nada do jogo (testada em tools/model-test)
MapView/MapInputPatch.cs   o jogo não lê o teclado com o mapa aberto
```

## Compilar e testar

- `dotnet build SP2-Server-Mod.csproj` (referências ao jogo em `C:\Program Files (x86)\Steam\steamapps\common\SimplePlanes 2`; `-p:GameDir=...` se for outro lugar). Copiar a DLL e apertar **F6**: o log só mostra a DLL nova depois do F6.
- Verificação do XML fora do jogo: um programa de console em `net8.0` que referencia `SP2ServerMod.dll`, `Game.dll` e `Jundroo.Common.dll`, chama `MatchStore.Load` e `MatchRegistry.BuildActivityXml` e passa o resultado para `NetworkedActivityData.LoadFromXml` e `new StartLocationData(xml, Temp)`. Só serve para o que é puro XML (não usa nada do Unity que seja nativo: spawns no ar com velocidade usam `Quaternion.Euler`, que só roda dentro do jogo).

## O que testar no jogo (F6: espectador)

Dois ou mais jogadores, partida com **vidas = 1**, o jogador que vai morrer com o mod.
1. Ao morrer: mensagem "You are out of lives ... watching the others", a câmera passa a orbitar o veículo de um jogador vivo (arrastar o mouse gira em volta) e aparece a caixa "Watching NOME ...". Log: `Spectator: you are out of lives; watching the others` e `Spectator: watching NOME`.
2. `.` e `,` trocam de jogador (com 3 ou mais jogadores); `C` (trocar vista) não faz nada.
3. O jogador observado morre: a câmera passa sozinha para o próximo; sem ninguém vivo a caixa diz "Nobody left to watch".
4. A partida termina: a câmera volta ao normal (log `Spectator ends`).
5. Se a câmera ficar parada no lugar onde o veículo observado estava, ou não girar, é a dúvida (1): mandar o log.

## O que testar no jogo (F5: feedback na tela)

00. **Quem tem o mod:** com o host e outro jogador COM o mod, a linha "Players with the mod" do painel do host passa a "2 of 2" em até ~7 s; com um jogador sem o mod fica "1 of 2". O jogador com o mod que entra num time com veículo do site NÃO recebe o link no chat; o sem o mod recebe ~7 s depois de entrar no time.
0. **Link no chat (jogador sem o mod):** com um time cujo veículo veio de "Craft from the website", o jogador sem o mod que entra nesse time recebe no chat (aparece também como prévia embaixo) "Team N's craft: https://www.simpleplanes.com/a/..."; clicar abre a página do veículo. O log do servidor diz `Could not write in the chat of the player` se a chamada falhar.

1. Com a partida (vidas = 3, limite de abates = 5) em andamento, jogador com o mod: aparecem as barras na borda esquerda (Time, Lives, Kills, Alive; Teams em TDM) e mudam ao morrer/abater. Se a posição ou o tamanho estiver errado, mandar uma captura.
2. Antes de iniciar (no saguão), com o time escolhido: anéis "Spawn N ... m" nos spawns do seu time; ao começar a partida somem.
3. Outro jogador **sem o mod** (ou você com `Match bars` desligado): vê as mensagens de fábrica: início, "was shot down ... lives left", "is out of lives ..." e o fim.
4. Uma rajada de mortes: as mensagens saem uma a cada ~1,5 s, na ordem.
5. Desligar "Announce on screen": nada disso aparece na tela dos outros; os "Match bars" e "Spawn markers" desligam sozinhos pelo painel.

## O que testar no jogo (F4: regras no servidor)

Hospedar a partida (você é o servidor) com pelo menos um outro jogador (ou uma IA); o mod só age em partidas `SP2SM.*`.
1. Log ao carregar: `Patch applied:` para `RefereeTickPatch`, `LateJoinPatch`, `ServerRespawnPatch`, `ClientRespawnPatch`, `ServerCraftCheckPatch`; nenhum `Patch ... failed`.
2. **Vidas = 1**, dois jogadores: um mata o outro. O morto tenta reaparecer (Restart, Change craft): mensagem "You are out of lives" e nenhum veículo. Em seguida, a partida termina sozinha com "X is the last one standing!" e o placar.
3. **Limite de abates = 3**: ao 3º abate a partida termina com o vencedor. Com times, a soma do time.
4. **Entrada tardia:** com vidas, um jogador tenta entrar com a partida em andamento: recusado ("This match has lives and it is already running").
5. **Veículo por time e `CraftCheck`:** em `Log`, o log do servidor mostra `[craft check] ... the hash matches` para quem entrou com o veículo do time e o aviso com os dois hashes para quem voa outro. **Mandar essas linhas**: se os hashes do veículo do time não combinarem, não ligar `Enforce`. Em `Enforce` (só depois): quem voa outro veículo recebe a mensagem e o veículo some.
6. Sem vidas e sem limite de abates, nada muda (só o tempo termina a partida).

## O que testar no jogo (F3: veículo por time)

0. **Do site:** colar o link de um veículo seu publicado em "Craft from the website" do time: a mensagem "Downloading craft ..." e depois "Team N ... flies 'site-<id>.xml'"; o arquivo aparece em `crafts`. Apagar esse arquivo e entrar na partida: o mod baixa de novo sozinho (log `Downloading craft '<id>' from the website`).

1. Pilotar um veículo, abrir o painel, numa partida (TDM com os dois times com spawns) apertar **Use the craft I'm flying** no time 1: aparece o arquivo `crafts\<id>-team1.xml` e a linha "Team craft" muda para o nome. Repetir no time 2 com outro veículo.
2. Criar a atividade (Atividades → Combat) e entrar num time: a mensagem "Your team's craft: ..." aparece, o veículo é trocado no lugar e o log mostra `Loadout: team N of the match flies ...`.
3. Largar a partida: cada time sai nos seus spawns com o veículo do seu time. Morrer e reaparecer: o mesmo veículo.
4. Tentar **Change craft** durante a partida: aparece "This match requires your team's craft" e o veículo continua o do time.
5. Sair da partida: o seu veículo volta (o log diz `you left the match`).
6. Apagar o arquivo da pasta `crafts` e entrar: aviso "is not on your computer" (e de novo a cada 30 s); depois de pôr o arquivo, ele é usado.
7. Mandar o log (`SP2 Server Mod`, `Loadout`) se algo falhar: principalmente o que acontece quando se entra no time com o veículo trocado no meio do lobby.

## O que testar no jogo (F2: editor)

1. **New match**: aparece uma partida "New match" no painel e o arquivo `BepInEx\config\sp2servermod\match.match.xml`. Mudar o nome (Enter): o título da seção muda e o arquivo também.
2. Ir a um lugar, **Add spawn here** (time 1): a linha do spawn aparece com a posição certa e um raio liga nesse lugar. Repetir para outros lugares e para o time 2 (ligar "Two teams" antes).
3. Num spawn: desligar "Starts on the ground" mostra "Air speed"; mexer em "Spread"/"Time limit" e conferir o arquivo; **Move here** muda a posição; **Delete spawn** apaga e os raios dos outros ficam nos seus lugares.
4. **Go to spawn** (fora de uma atividade): o veículo é levado ao spawn.
5. **Duplicate** e **Delete**: a cópia aparece; a apagada vai para `sp2servermod\deleted`.
6. **Fechar o jogo, abrir de novo**: a partida está no painel (a leitura é a mesma do arquivo) e aparece em Atividades → Combat; criar e largar: cada time nos seus spawns.
7. Os controles deslizantes (Time limit, Lives, Kill limit, Air speed, Spread) gravam ao **soltar**; digitar o número na caixa ao lado também grava.
8. Se algo falhar, mandar as linhas do `LogOutput.log` com `SP2SM`.

## O que testar no jogo (menu e raios)

1. Depois do F6 (ou ao abrir o jogo), o log mostra `Patch applied: MenuButtonPatch`, `PanelLayoutPatch` e `PanelScriptTypePatch`, e `[COMPAT] everything the mod uses was found`.
2. Em voo, o menu do jogo tem o botão azul "SP2 Server Mod"; ele abre a janela no canto superior direito.
3. A janela mostra "You are at" e "Nearest spawn" mudando enquanto você anda, e a partida de exemplo com os spawns do time 1 e do time 2 (posição, rumo, chão ou ar).
4. O interruptor "Vertical beam" de um spawn liga um raio azul (time 1) ou vermelho (time 2) nesse lugar, visível de longe e do mesmo tamanho aparente de perto e de longe; desligar o apaga. "Beam at every spawn" liga todos; "Beam height" muda a altura na hora.
5. Voar para longe (a floating origin se move) e voltar: o raio continua no mesmo lugar do mapa.
6. Editar o arquivo, apertar o botão "Reload matches": as linhas da janela mudam; um spawn removido perde o raio.
7. Com o Armor Mod carregado, os dois botões e as duas janelas convivem.
8. Se o raio não aparecer, o log diz `Spawn beams use shader '...'` ou `Spawn beams cannot be drawn`.

## O que testar no jogo (F1)

1. O log mostra `SP2 Server Mod 0.1.0 loaded` e `[COMPAT] everything the mod uses was found`.
2. Depois de entrar na fase, o log mostra `Match 'Example match (edit me)' registered as activity SP2SM.example`.
3. Menu de atividades → Combat → a partida aparece; criar e largar: cada time nos seus spawns; o tempo vale o do `timer`.
4. Tecla Insert em voo: aparece a linha na tela e ela é copiada.
5. Editar o arquivo, apertar End, abrir o menu de novo: a mudança vale.
6. Servidor sem o mod (se der): a atividade criada por quem tem o mod roda?

## Regras de trabalho

- Compilar depois de toda mudança; nunca acessar membros do jogo que possam mudar de tipo sem passar por `CompatibilityCheck`/reflexão onde a falha seria silenciosa.
- Nada de push, tag ou release sem o "sim" explícito do usuário.
- Teclas do mod: evitar `[`, `]`, `P`, `G`, `L`, Alt; o Armor Mod usa Backspace, Tab, Shift, C, F8, F9, F10; o SP2Bridge usa F7; F6 é o recarregar do ScriptEngine.
