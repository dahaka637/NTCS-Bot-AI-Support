# 06 — Estratégia de testes

> **Normativo.** Define os níveis de teste, a organização da suíte, os cenários no jogo (`CEN-xx`, referenciados pelos requisitos e pelo plano) e como registrar resultados.

## 1. Níveis

| Nível | O que cobre | Onde | Quando roda |
|---|---|---|---|
| T1 — Unidade/propriedade (Core) | Modelo, doses, posse, reservas, memória de falhas, política, despacho, fórmulas | `tests/NtcsBotAi.Tests/Core/` | a cada mudança |
| T2 — Protocolos (perfil) | Avaliação e seleção com os pacotes do NT: escolhas corretas, bloqueios, riscos, ETR, sangue | `tests/NtcsBotAi.Tests/Profiles/Neurotrauma/` | a cada mudança |
| T3 — Arquitetura | Regras de dependência (Core só BCL; perfis só Core + BCL) | `tests/NtcsBotAi.Tests/Architecture/` | a cada mudança |
| T4 — Conteúdo instalado | Todos os IDs do perfil existem no NT e no jogo instalados | `CatalogTests.InstalledNt_ContainsAllIds` (com `NTCS_CONTENT_DIR` e `BAROTRAUMA_CONTENT_DIR`; sem elas, `IGNORADO`) | ao trocar versão do NT ou do jogo |
| T5 — Cenários no jogo | Integração real: injeção, ciclo de vida, itens, aplicação, coordenação, segurança | catálogo §4 | por tarefa do plano e antes de release |
| T6 — Matriz de multiplayer | Singleplayer, servidor dedicado, host pelo menu, cliente sem o mod | CEN-14 | antes de release |

**Comando da suíte:** `dotnet run --project tests/NtcsBotAi.Tests -c Release -- [filtro]`. Passou se a última linha for `N testes, 0 falhas, I ignorados` e o código de saída for 0.

## 2. Organização da suíte

```
tests/NtcsBotAi.Tests/
  Program.cs                 entrada (chama TestRunner.Run)
  Runner/   TestRunner.cs, Check.cs
  Fixtures/ Snap.cs (pacientes), Fx.cs (médicos, itens, catálogo NT, Sel)
  Architecture/ ArchitectureTests.cs
  Core/       Model/, Clinical/, Treatment/, Doses/, Policy/, Coordination/, Resilience/
  Profiles/Neurotrauma/  NeurotraumaProfileTests, CatalogTests, AssessorTests, SelectorTests, ResuscitationTests,
                         BloodSelectionTests, FluidTests, AirwayTests, OperationalTests, MaintenanceTests
```

- **Runner próprio, sem pacotes** ([ADR-0012](adr/0012-runner-de-testes-proprio.md)). Ele descobre classes estáticas públicas terminadas em `Tests` e executa seus métodos estáticos públicos sem parâmetros.
- **`Check`:** `True`, `False`, `Equal`, `Near` (tolerância 0,001), `Null`, `NotNull` e `Skip(motivo)` (teste dependente de ambiente; conta como `IGNORADO`).
- **Fixtures obrigatórias:**
  - `Snap.Patient(id).With(id, local, força).WithBody(id, força).Unconscious().Dead().Outside().UnsafeHull().WithBloodGroup(g).At(tempo)`;
  - `Fx.Medic(...)`, `Fx.InHand(...)`, `Fx.InWorld(...)`;
  - `Fx.Profile` (o perfil NT) e `Fx.Nt` (o catálogo dele);
  - `Fx.Sel(...)`.

## 3. Propriedades que a suíte deve garantir
Cada linha tem pelo menos um teste nomeado no plano:
- nunca seleciona: sangue incompatível; O+ com tipo desconhecido; agulha sem pneumotórax/tamponamento; torniquete fora de extremidade; intervenção em paciente morto; intervenção em lockout; intervenção `NeedsModProcessing` em modo restrito; pinça com paciente pior que `Delayed`; ambu sem tanque;
- ameaça de faixa mais alta sempre vence (ex.: torniquete antes de gesso);
- ressuscitação por ETR: AED na mão vence buscar adrenalina; adrenalina + AED na mão → adrenalina primeiro; carga baixa do AED → caminho da adrenalina; **AED alcançável vence RCP indefinido**; RCP nunca com o socorrista em simple physics;
- posse: expira na ordem de precedência (inclusive com várias causas ao mesmo tempo); marco repetido não renova; reaquisição pelo mesmo dono preserva o mandato; teto de 60 s;
- reservas exclusivas; memória de falhas com escopo;
- despacho: ameaça, distância, habilidade, permanência, cobertura antes de usar não-médicos, penalidade de dupla expirada, autocuidado como último recurso;
- prioridades: 90 / 85 / 75 / 65 / 45 / 20 / 0 nas situações do [02 §6.4](02-arquitetura.md#64-arbitragem-e-prioridades), inclusive o autocuidado urgente (65).

## 4. Catálogo de cenários no jogo

**Preparação comum:**
- Workshop: **Neurotrauma CS** + **LuaCs plugin**;
- ordem dos mods: LuaCs, Neurotrauma CS, **NtcsBotAi acima do NT CS**;
- singleplayer com tripulação de bots, incluindo um Medical Doctor;
- console com F3.

**Comandos do jogo:**
- `giveaffliction <id> <força> "<personagem>" [membro]`
- `spawnitem <item> cursor`
- `kill "<personagem>"`
- `control "<personagem>"`

**Comandos do NtcsBotAi:** `ntcsbotai status`, `ntcsbotai why "<bot>"`, `ntcsbotai patient "<personagem>"`.

| ID | Cenário | Passos | Esperado | Tarefas |
|---|---|---|---|---|
| CEN-01 | Hemorragia arterial | `giveaffliction arterialcut 100 "<bot>" LeftArm`; torniquete no armário médico | O médico busca e aplica; `patient` mostra `tourniqueted 100` e a tentativa `Triggered`; o trace explica a escolha | 11 |
| CEN-02 | Item só com o jogador | Único torniquete no inventário do jogador | O médico **não** pega; `why` mostra `sem item` com os itens que faltam; fala de falta uma vez (com cooldown) | 11, 20 |
| CEN-03 | Paciente morre no meio | Durante a aproximação ou a busca: `kill "<paciente>"` | Cancelamento no mesmo segundo; reserva liberada; nada aplicado no cadáver | 6, 11 |
| CEN-04 | Item disputado | Dois médicos, dois pacientes com corte arterial, um torniquete | Uma única reserva; o outro médico não busca o mesmo item | 11 |
| CEN-05 | Sangramento de membro | `giveaffliction bleeding 40 "<bot>" RightLeg` | Bandagem aplicada; `bandaged` sobe | 6, 11 |
| CEN-06 | Socorrista incapacitado | Durante o atendimento: `giveaffliction stun 15 "<médico>"` | Posse liberada em ≤ 0,25 s (motivo `incapaz`, sem penalidade); outro médico assume em cerca de 1 s (pelo refresh do próprio loop até a Task 12; depois, pelo despacho a 1 Hz) | 6, 12 |
| CEN-07 | Vários médicos e pacientes | Dois médicos, três pacientes com ameaças diferentes | Atribuições coerentes no `status`; troca só se o dono ainda não estiver aplicando | 12 |
| CEN-08 | Parada cardíaca | `giveaffliction cardiacarrest 100 "<bot>"` com AED e adrenalina no armário; repetir com o jogador longe (simple physics) | Escolha por ETR, adrenalina → AED, parada revertida; longe dos jogadores, nunca RCP | 13 |
| CEN-09 | Assegurar o paciente | Médico **com traje de mergulho**; paciente inconsciente (`giveaffliction unconsciousness 100`) num hull alagado | Arrastado para um hull seco antes do tratamento; `why` mostra `Secure` | 17 |
| CEN-10 | Ordens | Durante o atendimento, dar `operate weapons` ao médico; depois dispensar. Em outro teste, dar `rescue` com paciente pendente | `Suspended` → posse liberada em 10 s (`graça vencida`). Até a Task 12, a dupla fica excluída por 30 s; a partir dela, só penalizada: outro médico assume se houver, senão o mesmo volta ao dispensar a ordem. Com `rescue`, só a instância de ordem age | 7, 12 |
| CEN-11 | Fora do sub | Paciente na água fora do sub; médico sem traje | `veto: fora do sub sem proteção`; o médico não sai | 7 |
| CEN-12 | Não-médicos e configurações | Sem médico; engenheiro perto de paciente com corte arterial e torniquete na mochila; repetir em combate e com `ntcsbotai.nonmedic` desligado; médico ocioso × médico consertando com bandagem suja pendente; `ntcsbotai.selfcare` desligado | O engenheiro aplica só no primeiro caso; manutenção só com o médico ocioso; sem autocuidado quando desligado | 18 |
| CEN-13 | Falas | CEN-01, CEN-02 e CEN-18 com `ntcsbotai.speech` ligado | Uma fala por evento, respeitando o cooldown | 20 |
| CEN-14 | Matriz de multiplayer | Singleplayer; `./DedicatedServer` com o NtcsBotAi; host pelo menu; cliente **sem** o NtcsBotAi conectando; cliente **com** o NtcsBotAi conectando; SP → MP → SP | Client carrega no SP; Server no dedicado e no host; o cliente entra sem baixar o NtcsBotAi; o cliente com o NtcsBotAi não age localmente; CEN-01 funciona em todos | 1, 20 |
| CEN-15 | Falhas e descarregamento | `ntcsbotai debug throw`; `NT_Calculations` desligado; `ntcsbotai debug nt-silent`; desativar o mod no menu | Modo degradado com motivo e sessões canceladas; modo restrito (intervenções `NeedsModProcessing` rejeitadas); `NT sem resposta` depois de 3 `Uncertain` em pacientes distintos; sem aviso do `PluginUnloadVerifier` | 2, 19 |
| CEN-16 | Pneumotórax | `giveaffliction pneumothorax 40 "<bot>"` | Agulha no torso; `needlec` aparece; sem segunda agulha enquanto ativa | 14 |
| CEN-17 | Fratura de perna | `giveaffliction fracturedextremity 80 "<bot>" LeftLeg` | Bandagem → gesso; `plastercast 100` | 15 |
| CEN-18 | Escalonamento | Ferido com achado cirúrgico e nenhum bot que possa operar (ex.: só não-médicos de medicina baixa) | `escalonar: precisa de cirurgia` uma vez no trace (e fala, se ligada) | 16 |
| CEN-19 | Cirurgia ([ADR-0018](adr/0018-cirurgia-pelos-bots.md)) | `NTCSBOTAI_SMOKE=cirurgia`, `gangrena`, `aguardar` e `cirurgiao-caiu` | Cada procedimento conclui com a indicação curada e nada aberto; ninguém atende o bot com Aguardar; com o cirurgião morto, outro retoma ou fecha | plano da cirurgia |
| CEN-20 | Parada contínua e ordem Aguardar na emergência ([ADR-0020](adr/0020-ressuscitacao-continua-e-emergencia.md)) | `NTCSBOTAI_SMOKE=parada` | A paciente com Aguardar, em parada cardíaca e respiratória com perda de sangue, é atendida; nenhuma escolha de ventilação ou transfusão interrompe a RCP enquanto durar a parada | relato do usuário |
| CEN-21 | Vítimas em massa com um médico ([ADR-0020](adr/0020-ressuscitacao-continua-e-emergencia.md)) | `NTCSBOTAI_SMOKE=massa` | Os quatro desacordados (parada, corte arterial, parada respiratória com o Ambu vazio do armário, afogando) recebem atendimento; o tanque é posto no Ambu; o afogando é tirado da água | revisão |
| CEN-22 | Recarga de equipamento | `NTCSBOTAI_SMOKE=recarga` | O AED de bateria zerada ganha a bateria solta e dá o choque; o Ambu de tanque vazio ganha o tanque solto e ventila | pedido do usuário |

## 5. Registro de resultados
- Cada execução de cenário é registrada em `docs/testes/registro.md` (criado na Task 1), com data, versão do NtcsBotAi, versão do NT, cenário, resultado (ok/falhou) e observações.
- Um cenário que falhou abre um bug com o cenário como reprodução ([05 §8](05-padroes-de-engenharia.md#8-processo-de-mudança)).
- Antes de cada release, a matriz CEN-14 e todos os cenários das tarefas entregues são reexecutados.
