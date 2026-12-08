# 01 — Visão e requisitos

> **Normativo.** Este documento define **o que** o NtcsBotAi deve fazer e **por quê**. O **como** está em [02-arquitetura.md](02-arquitetura.md) e [03-modelo-clinico.md](03-modelo-clinico.md). Os identificadores `FR-xx` e `NFR-xx` são estáveis: arquitetura, testes e plano os referenciam.

## 1. Visão

### 1.1 O problema
No Neurotrauma CS (NT CS), o modelo médico do jogo é substituído por fisiologia detalhada: hemorragia arterial, perda de sangue, parada cardíaca, fibrilação, pneumotórax, fraturas, doses de drogas. A IA médica do jogo base não enxerga nada disso. Ela decide pela *vitalidade*, que as afflictions do NT quase não afetam, e ainda é **bloqueada** pelo próprio NT (`NT_disableBotAlgorithms`). Resultado: **bots não tratam ninguém**. Numa tripulação de bots, cada ferimento sério vira morte certa.

A solução anterior do autor, o *NT Bot AI Support* (Lua), provou que dá para resolver, mas a arquitetura dele era frágil:
- três camadas soltas que se comunicavam pelo personagem selecionado;
- regras duplicadas que divergiam entre si;
- erros silenciados;
- patches que desfaziam patches do NT.

Ver [pesquisa/03](pesquisa/03-addon-antigo-licoes.md).

### 1.2 A proposta
O **NtcsBotAi** é um addon **separado** do NT CS, escrito como **plugin oficial do Barotrauma em C#**. Ele faz os bots prestarem **primeiros socorros competentes**: manter o paciente **vivo** e, depois, **operacional**. Sem LuaCs, sem Harmony, sem alterar nada do NT ou do jogo. O acoplamento com o NT se limita a identificadores de conteúdo e à API pública de tratamento (`Item.ApplyTreatment`).

### 1.3 Para quem
- **Quem joga singleplayer** com tripulação de bots e o NT CS.
- **Quem hospeda multiplayer** com bots. Os demais jogadores **não** precisam instalar o NtcsBotAi.
- **Quem for evoluir o projeto:** o próprio autor, colaboradores ou agentes. Daí a exigência de arquitetura modular, documentada e testável.

### 1.4 O que torna o NtcsBotAi diferente
1. **Inteligência visível como continuidade.** O médico busca o item certo, trata primeiro o que mata primeiro, não oscila, desiste do impossível, avisa uma vez o que falta e volta ao posto.
2. **Robustez como requisito.** Nada derruba o jogo. Falhas degradam com aviso, e atualizações do NT desativam só o que mudou.
3. **Extensível por construção.** Cirurgia, diagnóstico e outros mods médicos (inclusive um overhaul próprio do autor) entram como módulos novos, sem reescrever o núcleo.

## 2. Objetivos e critérios de sucesso

| ID | Objetivo | Critério observável |
|---|---|---|
| O1 | **Sobrevivência** | Diante de ameaça à vida (hemorragia arterial, parada cardíaca, parada respiratória, perda de sangue crítica), um médico disponível inicia a intervenção correta assim que há item acessível; nenhuma tarefa menor passa na frente. |
| O2 | **Competência sem dano** | O bot nunca aplica intervenções contraindicadas (torniquete na cabeça, agulha sem pneumotórax, sangue incompatível, dose dupla) e recusa procedimentos cujo risco de falha seja alto demais para a sua habilidade. |
| O3 | **Continuidade** | Nenhum bot fica preso a um paciente, nem alterna entre alvos sem motivo, nem repete a mesma tentativa impossível; faltas de suprimento são avisadas uma vez por ocorrência, com intervalo mínimo entre repetições. |
| O4 | **Robustez** | Nenhuma exceção do NtcsBotAi chega ao jogo; com o NT ausente, mudado ou desligado, o addon se desativa ou se restringe com aviso, sem comportamento indefinido. |
| O5 | **Extensibilidade** | Um novo pacote de protocolos, um novo passo de execução ou um novo perfil de mod médico entram sem modificar o núcleo (ver [04-guia-de-extensao.md](04-guia-de-extensao.md)). |

## 3. Escopo

### 3.1 Dentro do escopo (v1)
- **Primeiros socorros**:
  - controle de hemorragia;
  - ressuscitação (RCP, adrenalina, desfibrilação);
  - transfusão compatível e fluidos;
  - via aérea e respiração (naloxona, ambu, agulha de descompressão);
  - imobilização (bandagem → gesso), luxações, dor, queimaduras leves, corpo estranho com o paciente estável;
  - manutenção (rebandagem, retirada de torniquete após reparo, infecção leve);
  - toxicologia: infecção husk (calyxanida), venenos (antídotos), radiação (antirad) e sepse (antibiótico sistêmico);
  - assegurar o desacordado em perigo (água, sem ar, fogo, pressão), mesmo sem outro ferimento;
  - **escalonamento** de quem precisa de cirurgia que ninguém pode fazer.
- **Cirurgia** ([ADR-0018](adr/0018-cirurgia-pelos-bots.md)): reparos vasculares e de sangramento, AVC, dreno do tórax, osteossíntese, implante espinhal e amputação do membro necrosado, sem jogador médico em condições.
- **Assegurar o paciente:** arrastar o inconsciente para fora de perigo e garantir oxigênio no traje.
- **Coordenação entre bots**, **autocuidado** e ajuda de **não-médicos** em ameaças à vida.
- **Observabilidade:** comandos de console e trace de decisões.
- Singleplayer e multiplayer (só-servidor).

### 3.2 Fora do escopo da v1 (planejado no [roadmap](07-roadmap.md))
- Cirurgia: transplante de órgão e prótese (fase C da [ADR-0018](adr/0018-cirurgia-pelos-bots.md)), balão e stent da aorta, mesa de operação, talentos do SurgeryPlus.
- Diagnóstico com scanner: os bots leem o estado real.
- Ordens novas no menu, como "trate fulano": exigiriam conteúdo sincronizado (ver NFR-03).
- AutoPulse, bolsa de estase, estreptoquinase, oxigenita líquida, manitol, doação de sangue.
- Funcionar sem o NT CS (perfil do jogo base).
- Overlay visual.

### 3.3 Antiobjetivos
Seria um fracasso, mesmo que "funcionasse":
- usar Harmony ou LuaCs no código do NtcsBotAi;
- alterar prefabs, adequações de tratamento ou a configuração do NT;
- pegar item do inventário de jogadores ou de outros personagens vivos (do corpo de um morto, sim: [ADR-0019](adr/0019-itens-de-corpos.md));
- errar em silêncio;
- prometer comportamento que o jogo não garante (por exemplo, "fallback do jogo base" enquanto o NT bloqueia o resgate padrão).

## 4. Requisitos funcionais

| ID | Requisito | Verificação |
|---|---|---|
| FR-01 | **Percepção própria.** O NtcsBotAi identifica pacientes pelo estado real das afflictions, sem depender de reportes nem da vitalidade do jogo base. | Cenários CEN-01, CEN-05 |
| FR-02 | **Triagem por ameaça.** Cada achado clínico recebe uma ameaça de 0 a 1 e um tier MARCH; as faixas de ameaça definem o que é tratado primeiro. | Testes do `Assessor`; `SelectorTests` |
| FR-03 | **Filtros rígidos.** Contraindicações, regras "nunca faça", lockouts de dose, gate de risco por habilidade e backoff de falhas excluem intervenções antes de qualquer pontuação. | `SelectorTests`, testes dos pacotes |
| FR-04 | **Obtenção segura de itens.** Itens vêm da mão, do inventário (inclusive mochilas) ou do submarino, inclusive do corpo de um morto; nunca de outro personagem vivo ([ADR-0019](adr/0019-itens-de-corpos.md)); um item disputado é reservado para um único médico. | `ReservationsTests`; CEN-02, CEN-04 |
| FR-05 | **Aplicação com evidência.** Toda aplicação passa por `ApplyTreatment` com membro real e é confirmada por marcadores específicos; tentativas sem sinal viram incertas, nunca "sucesso". | `DoseHistoryTests`; CEN-01 |
| FR-06 | **Ressuscitação por tempo até a reversão.** Na parada cardíaca e na fibrilação, a escolha entre AED, adrenalina→AED, desfibrilador e RCP minimiza o tempo esperado até o retorno da circulação, considerando a carga do AED e a simple physics do socorrista. | `ResuscitationTests`; CEN-08 |
| FR-07 | **Coordenação.** Um único médico atende cada paciente por vez; o despacho considera ameaça, distância e habilidade, mantém atribuições em andamento e reatribui com critério. | `DispatcherTests`, `OwnershipTests`; CEN-07 |
| FR-08 | **Mandato.** Médicos tratam tudo; outras profissões só ameaças imediatas dentro do sub e quando nenhum médico chega a tempo; o autocuidado é configurável. | `MandateTests`; CEN-12 |
| FR-09 | **Ordens e segurança.** Ordens do jogador são respeitadas; o bot não sai do sub sem proteção; perigo real sempre tem precedência. | `PriorityTests`; CEN-10, CEN-11 |
| FR-10 | **Escalonamento.** Pacientes que precisam de cirurgia são sinalizados uma vez, e o bot continua estabilizando. | `MaintenanceTests` |
| FR-11 | **Assegurar o paciente.** Paciente incapacitado em hull perigoso é arrastado para local seguro; traje sem oxigênio recebe tanque. | CEN-09 |
| FR-12 | **Observabilidade.** Comandos `ntcsbotai status`, `why` e `patient` explicam estado, decisões, rejeições e doses; toda decisão fica no trace. | CEN-01 a CEN-12 |
| FR-13 | **Falas de continuidade.** O bot anuncia intervenções críticas, faltas de suprimento, escalonamentos e pacientes inalcançáveis, com limite de repetição. | CEN-13 |
| FR-14 | **Configuração.** Ligado/desligado, ajuda de não-médicos, autocuidado, falas e depuração. | CEN-12 |
| FR-15 | **Cirurgia.** Sem jogador médico capaz, o médico bot (ou o não-médico pela regra da ADR-0018) faz o procedimento inteiro pelo estado do paciente, com anestesia adequada, sem interferir na cirurgia de outro, respeitando a ordem Aguardar e sem nunca deixar o paciente aberto. | `ProcedurePlannerTests`, `ProcedureSelectorTests`, `SurgeonPolicyTests`, `SurgeryHoldTests`, `AnesthesiaPlanTests`, `SurgeryTests`; smoke `cirurgia`, `gangrena`, `aguardar`, `cirurgiao-caiu` |

## 5. Requisitos não-funcionais

| ID | Requisito | Medida |
|---|---|---|
| NFR-01 | **Zero dependências de runtime.** Nenhum pacote NuGet, LuaCs ou Harmony no NtcsBotAi. | Teste de arquitetura; checagem do deploy |
| NFR-02 | **Integração sem patch.** Só API pública ou protegida via herança; a reflexão fica restrita à sonda só-leitura do NT (ADR-0011) e ao porto cirúrgico, que chama a rotina pública dos botões do kit do NT (ADR-0018). | Revisão; checagem do deploy |
| NFR-03 | **Multiplayer só-servidor.** Clientes não precisam do NtcsBotAi para entrar. | Matriz MP (CEN-14) |
| NFR-04 | **Tolerância a falhas.** Nenhuma exceção escapa; circuit breaker leva ao modo degradado com aviso; falhas do NT levam ao modo restrito. | CEN-15 |
| NFR-05 | **Compatibilidade de versões.** IDs validados no início da rodada; só o que mudou é desativado; versão do NT não suportada gera aviso. | `CatalogTests`; `ntcsbotai status` |
| NFR-06 | **Desempenho.** Tick médio do coordenador < 0,3 ms com 16 bots; a única alocação por frame é a da percepção em fatias (≤ 4 snapshots). | `ntcsbotai status` (tick médio) |
| NFR-07 | **Testabilidade.** Toda regra clínica e de coordenação é testável fora do jogo. | Suíte do Core e dos perfis |
| NFR-08 | **Manutenibilidade.** Módulos com fronteiras verificadas pelo compilador e por testes de arquitetura; decisões registradas em ADR. | Testes de arquitetura; `docs/adr/` |
| NFR-09 | **Descarregamento limpo.** Desativar o mod não deixa objetivos, seleções nem referências vivas. | Sem aviso do `PluginUnloadVerifier` |
| NFR-10 | **Determinismo.** O núcleo não usa relógio nem aleatoriedade próprios; o tempo entra por parâmetro. | Revisão; testes reproduzíveis |

## 6. Restrições e premissas

- **Versões-alvo:** Barotrauma **v1.15.34.1**; Neurotrauma CS **2.0.15** (Workshop `3744761298`, que depende do LuaCs plugin `2559634234`).
- **Plataforma:** .NET 8 (`net8.0`), C# 12; build Client (`Barotrauma.dll`) e Server (`DedicatedServer.dll`).
- **Onde a IA roda:** no **servidor** em multiplayer, inclusive no host pelo menu, que sobe `./DedicatedServer` como processo filho; e no **cliente** em singleplayer.
- **Execução:** lógica de jogo single-thread; tempo de jogo como única fonte de tempo.
- **Premissa:** o NT aplica a lógica dos itens num prefix de `Item.ApplyTreatment` e guarda o estado clínico em afflictions. Se isso mudar, o perfil do NT precisa de revisão (ver [04-guia-de-extensao.md](04-guia-de-extensao.md), receita R3).

## 7. Glossário

| Termo | Significado |
|---|---|
| **Affliction** | Condição registrada no personagem pelo jogo (força de 0 a um máximo). O NT guarda quase todo o estado clínico assim. |
| **Achado (finding)** | Condição clínica detectada num local do corpo, com tier e ameaça. |
| **Ameaça** | Número de 0 a 1 que mede o quão perto da morte ou da incapacitação o achado está; 0 = ausente. |
| **Faixa de ameaça** | Agrupamento das ameaças: ≥ 0,8 (imediata), ≥ 0,5 (urgente), demais. Só a faixa mais alta com opção viável disputa. |
| **Tier MARCH** | Ordem clínica: **M** hemorragia maciça, **A** via aérea, **R** respiração, **C** circulação, **D** disfunção neurológica e segurança; estendida com **O** operacional, **K** manutenção e **X** precisa de cirurgia. |
| **Intervenção** | Ação de tratamento: item + local + regras + evidência. |
| **Pacote de protocolos** | Conjunto de condições e intervenções de um domínio (por exemplo, hemorragia). |
| **Perfil médico** | Tudo o que é específico de um mod médico: IDs, pacotes de protocolos, sonda de runtime. Hoje só existe o perfil do Neurotrauma. |
| **Atribuição** | Dupla (médico, paciente). Identidade estável de um atendimento. |
| **Posse** | Direito exclusivo de uma atribuição de atender um paciente. |
| **Mandato de posse** | Período contínuo de uma posse; marcos de progresso contam uma vez por mandato. |
| **Marco** | Evento de progresso único (pegar item X, entrar numa faixa de distância menor, tentativa disparada). |
| **Geração** | Contador da sessão que identifica a instância de objetivo com autoridade sobre ela. |
| **Sessão** | Estado de um atendimento (passo atual, intervenção escolhida, tentativa, item reservado), que sobrevive à recriação de objetivos. |
| **Passo** | Etapa da sessão (aproximar, assegurar, obter, posicionar, aplicar, verificar, RCP, liberar), executada por um handler. |
| **Tentativa** | Registro de uma aplicação, com três eixos: execução, entrega e desfecho. |
| **Exposição pendente** | Dose ainda entrando no paciente (por exemplo, soro em 10 s). |
| **Lockout** | Período em que uma intervenção não pode ser repetida. |
| **ETR** | Tempo esperado até o retorno da circulação (sem parada e sem fibrilação). |
| **Mandato (de ajuda)** | O que um bot pode fazer: nada, só autocuidado, só salvar vidas, ou tudo. |
| **Modo restrito** | Quando não dá para verificar se a fisiologia do NT está rodando: só intervenções de efeito direto. |
| **Modo degradado** | Quando o NtcsBotAi detectou falhas demais: para de iniciar tratamentos e avisa. |
| **Simple physics** | Otimização do jogo para personagens longe da câmera ou dos jogadores; desliga RCP e arrasto. |
