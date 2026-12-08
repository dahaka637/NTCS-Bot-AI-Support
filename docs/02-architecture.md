# 02 — Arquitetura

> **Normativo.** Define a estrutura, os contratos e as invariantes do NtcsBotAi.
> - "**Deve**" e "**nunca**" são obrigatórios.
> - "**Pode**" é opcional.
> - Valores clínicos (ameaças, habilidades, tempos de cada intervenção) estão em [03-modelo-clinico.md](03-modelo-clinico.md).
> - As razões de cada decisão estão nos [ADRs](adr/README.md).
> - Os fatos do jogo e do NT citados aqui estão provados em [pesquisa/](pesquisa/), com referências de arquivo e linha.

## 1. Contexto

```
            ┌──────────────────────────── Processo do jogo (cliente SP ou DedicatedServer) ────────────────────────────┐
            │                                                                                                         │
            │  ┌─────────────── Barotrauma v1.15.34.1 ───────────────┐      ┌────── Neurotrauma CS 2.0.15 ──────┐     │
            │  │ IA dos bots (AIObjectiveManager, objetivos)          │      │ (carregado pelo LuaCs)            │     │
            │  │ Saúde (CharacterHealth, afflictions)                 │◄─────┤ estado clínico = afflictions      │     │
            │  │ Itens (Item.ApplyTreatment, inventários)             │◄─────┤ prefix em Item.ApplyTreatment     │     │
            │  │ Conteúdo (pacotes, filelist, dependências)           │      │ registro NTHuman, NTConfig        │     │
            │  │ Plugins oficiais (factories, hooks, serviços)        │      └───────────────▲───────────────────┘     │
            │  └───────────────▲──────────────────────────────────────┘                      │ leitura (reflexão,   │
            │                  │ API pública / herança                                       │ só na sonda)         │
            │  ┌───────────────┴──────────────────────── NtcsBotAi ────────────────────────────┴───────────────────┐  │
            │  │ factory da ordem "rescue" · objetivos próprios · leitura de afflictions · ApplyTreatment          │  │
            │  └───────────────────────────────────────────────────────────────────────────────────────────────────┘  │
            └─────────────────────────────────────────────────────────────────────────────────────────────────────────┘
```

**Pontos de contato permitidos** (e só estes; ver NFR-02):

| Com quem | Como | Para quê |
|---|---|---|
| IA do jogo | `IAIObjectiveRegistrar` (factory da ordem `rescue`); herança de `AIObjectiveRescueAll` e `AIObjective`; subobjetivos públicos (`AIObjectiveGoTo`, `AIObjectiveGetItem`, `AIObjectiveContainItem`) | Entrar no comportamento médico de todos os bots |
| Saúde | `CharacterHealth` (leitura de afflictions, por membro) | Percepção |
| Itens | `Item.ApplyTreatment(user, alvo, limb)`; inventários; `Item.ItemList` | Tratar; obter suprimentos |
| Plugin oficial | `ISimpleHookService`, `IDebugConsole`, `ISettingsService`, `IAIObjectiveRegistrar` | Ciclo de vida, diagnóstico, configuração |
| Neurotrauma | IDs de afflictions e itens (dados); reflexão **só de leitura** no registro `NTHuman.NTHumans` e no `NTConfig` (sonda) | Protocolos; prontidão |

## 2. Princípios

| # | Princípio | Consequência prática | ADR |
|---|---|---|---|
| P1 | **Fatos compartilhados, execução com autoridade local** | Um coordenador por rodada guarda avaliações, posses, reservas e doses; cada bot só executa o próprio atendimento, revalidando ao vivo. | [0003](adr/0003-fatos-compartilhados-execucao-local.md) |
| P2 | **Núcleo puro** | Toda regra clínica e de coordenação vive em C# sem tipos do jogo, testável fora dele. | [0004](adr/0004-nucleo-puro-e-modulos.md) |
| P3 | **Integração sem patch** | Só API pública ou herança; nada de Harmony, LuaCs, nem escrita em prefabs ou configuração alheia. | [0001](adr/0001-plugin-oficial-addon-separado.md), [0002](adr/0002-entrada-pela-factory-rescue.md) |
| P4 | **Conhecimento isolado por perfil** | Tudo o que é específico do Neurotrauma fica no módulo de perfil; o núcleo é agnóstico ao mod médico. | [0005](adr/0005-protocolos-tipados-por-perfil.md) |
| P5 | **Falha segura e explícita** | Cada ponto de entrada é protegido; falhas degradam com aviso; incerteza nunca vira "sucesso". | [0011](adr/0011-sonda-do-nt-e-modo-restrito.md) |
| P6 | **Observável por padrão** | Toda decisão deixa rastro explicável (`ntcsbotai why`). | — |
| P7 | **Estado com dono e escopo** | Estado mutável só existe no escopo do plugin (`Runtime`) ou da rodada (`RoundCoordinator`); nada estático solto. | — |
| P8 | **Aberto para extensão, fechado para modificação** | Pacotes de protocolos, perfis médicos e passos de execução entram por pontos de extensão (§8). | [0013](adr/0013-passos-como-handlers.md) |

## 3. Módulos e dependências

### 3.1 Projetos

| Projeto | Tipo | Conteúdo | Pode depender de |
|---|---|---|---|
| `NtcsBotAi.Core` | biblioteca `net8.0` | Domínio: modelo do paciente, avaliação clínica, seleção de tratamento, doses, coordenação, política | **só** BCL (`System.*`) |
| `NtcsBotAi.Profiles.Neurotrauma` | biblioteca `net8.0` | Perfil do NT: IDs (`NtIds`), metadados (`NeurotraumaProfile`), pacotes de protocolos (`Packs/*`) | `NtcsBotAi.Core` + BCL |
| `NtcsBotAi.Plugin` | **pasta de código** (sem csproj) | Adaptador do jogo: runtime, integração com o NT, percepção, IA, diagnóstico, configuração | Core, Profiles, DLLs do jogo |
| `NtcsBotAi.Client` / `NtcsBotAi.Server` | csproj de build | Compilam Core + Profiles + Plugin numa **única DLL por lado**, contra `Barotrauma.dll` ou `DedicatedServer.dll` | — |
| `NtcsBotAi.Tests` | console `net8.0` | Runner próprio e testes do Core, dos perfis e de arquitetura | Core, Profiles |

```
   NtcsBotAi.Core  ◄──────────  NtcsBotAi.Profiles.Neurotrauma
        ▲                               ▲
        │                               │
        └──────────  NtcsBotAi.Plugin  ──┘──────►  Barotrauma.dll / DedicatedServer.dll, BarotraumaCore.dll, XNATypes.dll
                            ▲
              compilado por NtcsBotAi.Client / NtcsBotAi.Server (uma DLL por lado)
```

**Por que fontes compiladas juntas, e não várias DLLs?** O loader oficial aceita assemblies extras, mas uma DLL por lado elimina riscos de resolução entre load contexts. As fronteiras continuam garantidas porque Core e Profiles **também** compilam isoladamente, nos próprios csproj, usados pelos testes. Ver [ADR-0004](adr/0004-nucleo-puro-e-modulos.md).

### 3.2 Regras de dependência (verificadas)
1. `NtcsBotAi.Core` **nunca** referencia o jogo, o NT, um perfil, Harmony ou LuaCs. Verificado pelo teste `ArchitectureTests.Core_ReferencesOnlyBcl`.
2. Um perfil referencia **só** o Core e a BCL. Verificado por `ArchitectureTests.Profiles_ReferenceOnlyCoreAndBcl`.
3. O Plugin é o **único** lugar que toca o jogo, e a pasta `Integration/<Perfil>/` é o **único** lugar do Plugin que conhece detalhes de runtime de um mod médico.
4. A DLL publicada **nunca** referencia `0Harmony`, `MoonSharp` ou LuaCs. Verificado no `tools/deploy.sh`.
5. Dentro do Core, as dependências seguem `Model ← Clinical ← Treatment`, `Model ← Doses ← Treatment`, `Treatment ← Profile` e `Clinical ← Policy ← Coordination`, sem ciclos. O `Assessor` recebe a lista de condições, nunca o `Catalog`.

### 3.3 Mapa de pastas e namespaces

```
src/NtcsBotAi.Core/                         namespace NtcsBotAi.Core
  Model/        BodySite, AfflictionReading, Vitals, PatientSnapshot, BloodGroup/Blood (só compatibilidade)
  Clinical/     Tier, TriageCategory, Finding, ClinicalContext, ConditionDef, Assessment, Assessor
  Treatment/    SkillFormula/SkillMath, InterventionDef (+ BlockerContext, EtrContext), EvidenceInput/ExecutionSignal,
                IProtocolPack, Catalog, ValidationReport, ItemOption, MedicProfile, Candidate/Selection, TreatmentSelector
  Profile/      IMedicalProfile (contrato que cada perfil médico implementa)
  Doses/        ExecutionState, Attempt, DoseHistory
  Policy/       Mandate, DutyState, NtcsBotAiOptions, MandatePolicy, PriorityInput, PriorityPolicy
  Coordination/ AssignmentKey, Ownership, Reservations, FailureMemory, Dispatcher (+ PatientSlot, HelperSlot)
  Resilience/   CircuitBreaker, Throttle (lógica pura do Guard e do Log, testada no runner)
src/NtcsBotAi.Profiles.Neurotrauma/        namespace NtcsBotAi.Profiles.Neurotrauma
  NtIds.cs, NeurotraumaProfile.cs (implementa IMedicalProfile: metadados, pacotes, sangue, contaminação)
  Packs/        HemorrhagePack, CirculationPack (com as funções de ETR do NT), AirwayPack, OperationalPack, MaintenancePack
src/NtcsBotAi.Plugin/                       namespace NtcsBotAi
  NtcsBotAiPlugin.cs                        raiz de composição
  Runtime/      Runtime, RoundCoordinator, Guard (usa o CircuitBreaker do Core), Readiness, Unloader
  Integration/  IMedicalRuntimeProbe, IItemInspector;  Neurotrauma/NtProbe, Neurotrauma/NtItemInspector
  Game/         LimbMap, PatientReader, DutyReader, ItemFinder
  AI/           RescueFactory, MedicRescueAllObjective, TreatPatientObjective, TreatmentSession
  AI/Steps/     IStepHandler, StepContext, StepResult, StepRegistry,
                ApproachStep, SecureStep, AcquireStep, PositionStep, ApplyStep, VerifyStep, CprStep, ReleaseStep
  Diagnostics/  Log, Trace, Commands, Speech
  Settings/     Settings
```

## 4. Componentes

### 4.1 Core

| Componente | Responsabilidade | Estado |
|---|---|---|
| `PatientSnapshot` | Foto imutável do paciente: leituras por local, sinais vitais, tipo sanguíneo | imutável |
| `Assessor` | Converte o snapshot em achados (tier, ameaça) e categoria de triagem. **Única** definição de "crítico" | sem estado |
| `IProtocolPack` / `Catalog` | Reúne as condições e intervenções dos pacotes; valida IDs contra o conteúdo carregado e desativa só o que falta | imutável depois de validado |
| `IMedicalProfile` | Contrato de um perfil médico: metadados, pacotes, mapeamento de tipo sanguíneo e de contaminação, e o id da condição de parada (continuidade pós-parada). O Core não conhece IDs de nenhum mod | — |
| `TreatmentSelector` | Escolhe a próxima intervenção: filtros rígidos → faixas → pontuação/ETR → desempate → histerese ([03 §4](03-modelo-clinico.md#4-algoritmo-de-seleção)) | sem estado |
| `DoseHistory` | Tentativas com três eixos (execução, entrega, desfecho); lockouts; contagem para a vivacidade do NT | por rodada |
| `Ownership` | Posse exclusiva por atribuição, com mandatos, marcos, suspensão e precedência de expiração | por rodada |
| `Reservations` | Reserva exclusiva de itens por atribuição, com TTL | por rodada |
| `FailureMemory` | Memórias com escopo e TTL: paciente inalcançável, item inalcançável e atribuição expirada (penalidade no despacho) | por rodada |
| `Dispatcher` | Atribuição gulosa paciente → ajudante, com permanência | sem estado |
| `MandatePolicy` / `PriorityPolicy` | O que cada bot pode fazer e com que prioridade de jogo | sem estado |
| `ProcedureDef` / `ProcedurePlanner` | Receita de cirurgia e a próxima etapa pelo estado do paciente (qualquer cirurgião retoma); efeito de uma ação | imutável / sem estado |
| `ProcedureSelector` / `SurgeonPolicy` / `AnesthesiaPlan` / `SurgeryHold` | Que cirurgia e quando; quem pode operar; preparo de anestesia; o que fazer quando o paciente fica intocável no meio ([ADR-0018](adr/0018-cirurgia-pelos-bots.md)) | sem estado |
| `ISurgeryProfile` | Fatos da cirurgia do mod: kit, anestésico, analgésico, quando opera, anestesia segura, choque | — |

### 4.2 Perfil do Neurotrauma

| Componente | Responsabilidade |
|---|---|
| `NtIds` | Todas as strings de afflictions e itens do NT usadas pelo NtcsBotAi (fonte única) |
| `NeurotraumaProfile` | Implementa `IMedicalProfile`: metadados (nome do pacote, Workshop ID, versões suportadas), lista de pacotes, mapeamento de tipo sanguíneo e tags de contaminação |
| `SurgeryPack` / `NtSurgeryProfile` | Achados cirúrgicos e procedimentos ([03 §13](03-modelo-clinico.md#13-cirurgia)); fatos de cirurgia do NT |
| `Packs/*` | Cada um implementa `IProtocolPack` com as condições e intervenções de um domínio ([03 §7–8](03-modelo-clinico.md#7-catálogo-de-condições)); o `CirculationPack` define as funções de ETR com a mecânica do NT |

### 4.3 Plugin

| Componente | Responsabilidade | Escopo |
|---|---|---|
| `NtcsBotAiPlugin` | Raiz de composição. **Único** lugar que chama `PluginServiceProvider.GetService`. Registra factory, hooks, comandos e configurações; monta o catálogo do perfil; faz o descarregamento | plugin |
| `Runtime` | Estado do plugin: `Enabled`, `Degraded`, `Profile` (`IMedicalProfile`), `Probe`, `Inspector`, `Options`, catálogo montado, `Round` | plugin |
| `RoundCoordinator` | Fatos compartilhados da rodada: catálogo validado e ativo, quadro de pacientes (com refresh prioritário), `Ownership`, `Reservations`, `DoseHistory`, `FailureMemory`, sessões, despacho, expirações, vivacidade, trace | rodada |
| `Guard` / `CircuitBreaker` | Executa todo código de entrada protegido; conta falhas; leva ao modo degradado | plugin |
| `Readiness` | Pacote do perfil ativo e a versão dele | sem estado |
| `IMedicalRuntimeProbe` / `NtProbe` | Sonda só-leitura do runtime do mod médico (registro, configuração, prontidão de personagem, incluindo a heurística do perfil); modos reflexão ou heurístico (= restrito) | plugin |
| `NtSurgeryPort` | Ferramentas do kit cirúrgico pela rotina dos botões do NT (reflexão sobre tipos públicos, com as checagens do servidor do NT); indisponível desliga a cirurgia | plugin |
| `SurgeryReader` / `ItemFetch` | Contexto da escolha de cirurgia (quem opera, material, anestesia); busca segura de item (reservar, caminhar, reconferir, pegar), usada pela escolha de tratamento e pela cirurgia | sem estado |
| `IItemInspector` / `NtItemInspector` | Detalhes de itens específicos do mod: prontidão, carga do AED por tipo de bateria, conteúdo, sangue e contaminação (via perfil) | sem estado |
| `PatientReader` / `LimbMap` | Jogo → `PatientSnapshot`; membro ↔ `BodySite` | sem estado |
| `DutyReader` | Jogo → `DutyState` (médico, ordens, combate, perigo, proteção) | sem estado |
| `ItemFinder` | Opções de itens para o seletor (tempos até a mão, memória de itens inalcançáveis, detalhes via `IItemInspector`); checagens de segurança antes de obter, pegar e aplicar | sem estado |
| `RescueFactory` | Responde à ordem `rescue` com `MedicRescueAllObjective` (ou `null`) | plugin |
| `MedicRescueAllObjective` | Entrada de cada bot: alvos = atribuições do despacho + autocuidado; prioridade; instância canônica; suspensão | objetivo do bot |
| `TreatPatientObjective` | Executa uma sessão: autoridade (geração), cancelamento, filhos; delega cada passo ao handler | objetivo do bot |
| `TreatmentSession` | Estado de um atendimento por atribuição | rodada |
| `IStepHandler` + `Steps/*` | Um handler por passo; contrato em §6.6 | sem estado |
| `Log` / `Trace` / `Commands` / `Speech` | Logs com limite de frequência; rastro de decisões; console; falas com cooldown | plugin / rodada |
| `Settings` | Configurações registradas via `ISettingsService` | plugin |

## 5. Fluxos principais

### 5.1 Inicialização do plugin
1. `NtcsBotAiPlugin.Init` obtém os serviços oficiais e cria o `NtProbe`.
2. Cria o perfil (`NeurotraumaProfile`) e o inspetor de itens, monta `Catalog.From(perfil.Packs)` e registra factory, hooks, comandos e configurações.
3. Se algo falhar → `Runtime.Degrade(motivo)`. O plugin continua carregado, mas inerte.

### 5.2 Rodada
- **`RoundStarted`:**
  - cria o `RoundCoordinator`;
  - valida o catálogo contra `AfflictionPrefab.Prefabs`/`ItemPrefab.Prefabs` e guarda o catálogo ativo da rodada;
  - checa a versão do perfil;
  - chama `Probe.RetryIfHeuristic`.
- **`RoundEnded`:** descarta o `RoundCoordinator` e todo o estado da rodada.

### 5.3 Tick do coordenador (hook `PreUpdate`; só sem rede ou no servidor)

```
a cada frame  ─► percepção em fatias (≤ 4 pacientes/frame; refresh prioritário primeiro; cada um ≤ a cada 0,5 s) ─► Assessor → quadro
a cada 0,25 s ─► Ownership.Expire (precedência §6.1) ─► penalidade na FailureMemory
a cada 1 s    ─► Dispatcher.Assign ─► reatribuições explícitas ─► refresh do loop dos médicos afetados
a cada 1 s    ─► DoseHistory.ExpireUnresolved ─► vivacidade do NT (§6.2)
a cada 30 s   ─► Probe.RetryIfHeuristic (só em modo heurístico)
```

### 5.4 Um atendimento

```
Dispatcher atribui P ao médico M
  └► MedicRescueAllObjective(M).IsValidTarget(P) = true ─► ObjectiveConstructor(P) ─► TreatPatientObjective
        └► Attach(M,P) → sessão + geração ─► Ownership.TryAcquire
              └► Act (folha): StepRegistry.For(sessão.Passo).Tick(ctx)
                    Approach → [Secure] → Acquire → Position → Apply → Verify ─┐
                         ▲                                                    │ próxima intervenção
                         └─────────────────────────────────────────────────────┘
                    Cpr (contínuo enquanto for a escolha)        Release → Done
                    Acquire → Surgery (procedimento inteiro; ameaça imediata no meio vai ao Acquire e volta)
```

### 5.5 Aplicação e verificação
1. **`AcquireStep`:** `TreatmentSelector.Select` → reserva → checagens → `AIObjectiveGetItem(Item exato)` → nova checagem **imediatamente antes de pegar**.
2. **`PositionStep`:** alcance de 100 unidades do paciente.
3. **`ApplyStep`:** revalida (paciente vivo, posse, item, prontidão dos dois) → `SelectCharacter` → tempo de aplicação → **revalida de novo** → `DoseHistory.Record` → `ApplyTreatment(médico, paciente, limb real)` → solta a seleção → pede refresh prioritário do paciente.
4. **`VerifyStep`:** lê o snapshot do quadro (sem ler o jogo a cada frame) e procura o marcador de evidência → `Triggered`, `ExecutionFailed` ou, no limite (contado do registro), `Uncertain` ([03 §6](03-modelo-clinico.md#6-evidência-de-execução)).

### 5.6 Descarregamento
`Dispose`:
1. `Enabled = false`.
2. `Unloader.RemoveOurObjectives()`: remove só objetivos dos nossos tipos de `Objectives`, `CurrentOrders` e `DelayedObjectives` (público; para a corrotina com `CoroutineManager.StopCoroutines`, como o próprio jogo faz), solta seleções e libera reservas.
3. Limpa todo o estado estático.

Não reconstrói os objetivos alheios (ADR-0006).

## 6. Contratos normativos

### 6.1 Ciclo de vida, posse e sessões

| Tópico | Contrato |
|---|---|
| **Identidade** | A chave de um atendimento é `AssignmentKey(MedicId, PatientId)`. Posse, sessão, reservas e tentativas usam essa chave, **nunca** a instância do objetivo (o jogo recria filhos depois de `Reset`). |
| **Instância canônica** | Se o bot tem a instância de **ordem** `rescue` (`objectiveManager.GetOrder<MedicRescueAllObjective>()`), a instância autônoma devolve prioridade 0 e não aceita alvos. |
| **Aquisição** | `Ownership.TryAcquire(chave)` falha se outro médico for o dono. Se a própria chave já for dona (reconstrução), devolve `true` e **preserva** o mandato e os marcos. |
| **Progresso** | Só **marcos novos** renovam o progresso, cada um uma vez por mandato: `acquire:{itemId}`, `pickup:{itemId}`, `dist:{faixa de 1 m}` (só faixa menor), `cpr:{bomba}`. Uma tentativa `Triggered` chama `ReportTriggered`. |
| **Expiração** (decidida pelo coordenador a cada 0,25 s, nesta ordem) | 1) médico morto, removido, inconsciente, incapacitado ou atordoado → `"incapaz"`; 2) ativo sem progresso há > 20 s → `"sem progresso"`; 3) suspenso há > 10 s (prazo absoluto; evidência tardia **não** renova) → `"graça vencida"`; 4) > 60 s sem `Triggered` → `"teto"`; 5) sem achado acionável para este médico → `"concluído"`. |
| **Penalidade pós-expiração** | Expiração por 2, 3 ou 4 grava `FailureMemory.Expired(médico, paciente)` por 30 s. O despacho **penaliza** a dupla (+5000 de custo): outro ajudante elegível assume; se não houver nenhum, o mesmo médico pode voltar. Isso quebra o ciclo "expira e retoma" sem deixar paciente sem atendimento. |
| **Reatribuição** | Quando o despacho troca o médico de um paciente, o coordenador libera a posse antiga explicitamente e zera o `targetUpdateTimer` dos dois médicos. |
| **Autoridade (geração)** | `Attach(chave)` incrementa a geração da sessão. Cada `TreatPatientObjective` guarda a sua. Liberar reservas, suspender ou encerrar a sessão **só** vale se `IsCurrent(chave, geração)`. Uma instância substituída só limpa os **próprios** filhos. |
| **Reset** | `MedicRescueAllObjective.Reset()` faz `Objectives.Clear()` e depois `base.Reset()`; `ResetWhenClearingIgnoreList => false`; `IgnoreListClearInterval => 10 s`. As exclusões vêm da `FailureMemory`. |
| **Cancelamento** | Checado em `Update` (todo frame, barato, porque roda mesmo sem estar selecionado), antes de obter o item, **imediatamente antes de pegar** e **imediatamente antes de aplicar**. Gatilhos: paciente morto ou removido, posse perdida, rodada acabando, addon degradado. |
| **Limpeza** | Idempotente: soltar a seleção (se for o nosso paciente), liberar as reservas da atribuição (com autoridade), abandonar os filhos, registrar o desfecho. |
| **Desfechos** | `Completed`, `Failed(motivo)`, `Cancelled(motivo)`, `Suspended`: distintos no trace e na `FailureMemory`. |
| **Suspensão** | Só o objetivo de topo recebe `OnDeselected`; ele repassa a cada filho vivo **da própria instância**, que suspende a sessão só se tiver a geração atual e solta a seleção do seu paciente. |

### 6.2 Prontidão, modos e perfil de runtime

| Situação | Comportamento |
|---|---|
| **Conteúdo do perfil ausente** (IDs exigidos não existem) | Só as entradas afetadas são desativadas (`ValidationReport`); aviso no `ntcsbotai status`. |
| **Versão do perfil não suportada** | Aviso uma vez por rodada; segue funcionando (a validação de IDs é a proteção real). |
| **Sonda em modo reflexão** | `IsRegistered(personagem)` vem do registro do NT; configuração lida (`NT_Calculations`, `NT_vanillaSkillCheck`, `NT_UpdateInterval_High`). |
| **Sonda em modo heurístico** (falha de reflexão) | "Registrado" ≈ `luabotomy` + ≥ 2 s desde o spawn; **modo restrito**: intervenções com `NeedsModProcessing` desativadas; gate de risco com a fórmula de skill mais pessimista; nova tentativa da sonda a cada rodada e a cada 30 s. |
| **`NT_Calculations` desligado** | Modo restrito (a fisiologia não roda, mas os handlers dos itens sim). |
| **Vivacidade** | 3 tentativas `Uncertain` seguidas de intervenções com `UsesProfileHandler`, em pacientes distintos → NT "sem resposta": essas intervenções são desativadas, com aviso. |
| **Personagem pronto** | Paciente **e** socorrista registrados. Sem isso, a intervenção do NT não é tentada. |
| **Modo degradado** | Circuit breaker (> 20 exceções em 60 s) ou falha de inicialização: a factory devolve `null`, as sessões ativas são canceladas com limpeza e o `status` mostra o motivo. **Não há promessa de fallback.** |

**Contrato `IMedicalRuntimeProbe`:**
- `Mode`, `ProcessingKnown`, `VanillaSkillCheck`;
- `UpdateIntervalSeconds`: intervalo de atualização do mod, com o padrão do mod quando não dá para ler (2 s no NT);
- `DiagnosticLines()`: linhas de diagnóstico para o `ntcsbotai status` (ex.: valores lidos da configuração do mod);
- `IsCharacterReady(personagem, agora, spawns)`: com reflexão, o registro do mod; sem ela, a heurística do perfil, que mora na implementação da sonda;
- `RetryIfHeuristic(agora)`.

### 6.3 Tentativas e exposição
- **Execução:** `Recorded` (registrado **antes** de `ApplyTreatment`) → `Triggered` | `ExecutionFailed` | `Uncertain` (sem sinal no limite).
- **Entrega:** `DeliveryEndsAt = gatilho + duração da entrega + 1 intervalo do NT`. Ver o marcador subir **não** encerra a entrega.
- **Desfecho:** não é estado da tentativa; aparece nos achados das avaliações seguintes.
- **Lockout:** exposição pendente; ou `Triggered` dentro da janela de nova dose; ou `Uncertain` até `registro + max(janela; entrega + 2 intervalos; 30 s)`.
- O histórico é **por paciente**, a rodada inteira; estado observado no paciente (níveis `af*`, `needlec`) vale **antes** do histórico.
- Doses de jogadores ainda entrando não são detectáveis, e isso é uma limitação declarada.

### 6.4 Arbitragem e prioridades
Uma única política (`PriorityPolicy`), usada pela instância autônoma e pela de ordem. Valores fixos na v1:

| Situação | Prioridade |
|---|---|
| Sem trabalho executável, instância não canônica, ou socorrista fora do sub sem proteção | 0 |
| Autocuidado com ameaça à vida | 90 |
| Autocuidado urgente / operacional | 65 / 45 (autocuidado de manutenção: 0) |
| Outro paciente com ameaça à vida, socorrista médico ou com ordem | 85 (acima do `FindSafety` 80 fora do sub; abaixo do perigo real, 100) |
| Outro paciente com ameaça à vida, não-médico (só dentro do sub) | 75 |
| Urgente (médico ou ordem) | 65 |
| Operacional (médico ou ordem) | 45 |
| Manutenção (mandato `Full`: médico ou com ordem; cabe apenas quando ocioso) | 20 |
| Dono com o paciente aberto em cirurgia | pelo menos 80 (acima das ordens, abaixo do perigo real) |
| Instância de ordem | `max(valor acima, GetOrderPriority)` |

**Checagens de segurança do `IsValidTarget`**, replicadas do jogo base com API pública. Ele **nunca** chama o base:
1. humano, vivo, do mesmo time;
2. paciente **fora** do sub (`CurrentHull == null`) → só com mandato `Full` e traje com oxigênio;
3. paciente dentro de um hull e médico num sub → `médico.Submarine.IsEntityFoundOnThisSub(alvo.CurrentHull, includingConnectedSubs: true, ...)`; médico fora e paciente dentro → permitido (o médico volta);
4. sem ordem `rescue`, paciente em `UnsafeHulls` → só com mandato `Full` e proteção;
5. paciente-bot sem combate nem busca de segurança ativos;
6. nenhum hostil ativo no hull do paciente;
7. sem combate do socorrista contra o paciente; `GetDamageDoneByAttacker(alvo) ≤ 0` só vale com o paciente de pé ([ADR-0015](adr/0015-medico-primeiro.md): no jogo base, um acidente bastava para recusar socorro pelo resto da rodada).

### 6.5 Coordenação
- **Despacho** a 1 Hz:
  1. Primeiro, o dono no meio de uma aplicação (Secure, Apply, Verify) fica com o paciente dele. Depois, os pacientes na ordem de triagem (03 §2.6): `Immediate` recuperável → `Urgent` → `Immediate` expectante → `Delayed` → `Minor`; dentro do grupo, maior ameaça e depois menor tempo até a morte.
  2. Custo = |dx| + 3·|dy| + 20 × max(0; 50 − skill médica).
  3. O próprio paciente como ajudante custa 1000. Quem é paciente `Immediate` não socorre outro nem conta como médico livre: cuida de si primeiro.
  4. `LifeSavingOnly` só aceita `Immediate` de outro, e só se nenhum ajudante `Full` estiver livre para esse paciente ([ADR-0015](adr/0015-medico-primeiro.md)). Nesse caso, a seleção só considera achados com ameaça ≥ 0,8. `SelfOnly` só a si mesmo.
  5. O dono fica, salvo se estiver indisponível ou se outro custar < 50% **e** o dono ainda estiver na aproximação. Depois dela (busca, posição, aplicação), a distância não tira o paciente do dono. Um dono `Full` nunca cede para quem não é `Full`; um dono não-`Full` sai quando um `Full` fica livre. O dono que está arrastando ou aplicando (passos Secure, Apply e Verify) fica até terminar, mesmo que o mandato dele não cubra mais o paciente; por exemplo, depois do torniquete o paciente cai para `Minor`. O prazo "sem progresso" continua valendo.
  6. Pares `UnreachablePatient` ficam excluídos; pares `ExpiredAssignment` recebem +5000 de custo.
  7. Para assegurar (arrasto, traje) e para o mandato, "incapacitado" vale por 5 s depois do último instante incapacitado (anotado a cada quadro pelo atendimento e a cada leitura) e sempre que o perfil disser que o paciente está inconsciente pela fisiologia (`IMedicalProfile.Unconscious`; no NT: parada cardíaca, dano neurológico > 100, hipoxemia > 80, overdose de opioide > 60). Sob o NT, a vitalidade de quem está em parada oscila em torno de 0, e o jogo base às vezes diz "acordado". Antes de arrastar, o médico entra no compartimento do paciente. Para quem está desacordado e sem traje, água no chão (≥ 10%), cabeça na água ou compartimento que enche por natureza (lastro, porão, eclusa) é perigo; o destino, até 5 conexões, precisa ser seco. O local é conferido de novo a cada 15 s, inclusive durante a RCP ([ADR-0017](adr/0017-assegurar-desacordado.md)). No arrasto, o destino que fica perigoso no caminho é trocado, e o destino sem caminho (porta trancada) dá lugar ao próximo seguro; sem nenhum, o compartimento do paciente fica.
  8. Só pares da mesma equipe (`TeamID`): o objetivo do bot só enumera os da equipe dele, e um médico atribuído a um paciente de outra equipe (posto avançado, inimigo) ficava preso sem atender ninguém. Ao trocar o socorrista, a sessão antiga termina (`Cancelled: reatribuído`) e libera as reservas dela. Bot fugindo ou em combate (objetivo atual `FindSafety` ou `Combat`) não entra no despacho.
  9. "Nada acionável" de um socorrista sem restrição exclui o paciente por 30 s para todo ajudante com skill médica até 10 pontos acima da dele (`NothingActionableBoard`): a falta de item é do submarino. **Exceção:** quem carrega um dos itens que faltaram não é excluído (o item com outro vivo é invisível para quem marcou). A marca cai quando o paciente muda (piora, desmaia, troca de compartimento seguro/perigoso).
  10. **Cirurgia** ([ADR-0018](adr/0018-cirurgia-pelos-bots.md)):
      - **Intocável** (`HandsOff`; só o próprio paciente pode se tratar):
        - bot com a ordem Aguardar, **salvo na emergência que ele não resolve sozinho** (`WaitOrderPolicy`, [ADR-0020](adr/0020-ressuscitacao-continua-e-emergencia.md)): incapacitado, com ameaça imediata e sem jogador mexendo nele há 10 s. Nesse caso o atendimento é só o que salva a vida (`LifeSavingOnly`) e nunca cirurgia;
        - etapa cirúrgica aberta sem cirurgia nossa, com um jogador mexendo no paciente há menos de 60 s (cirurgia de jogador);
        - paciente que um jogador selecionou há menos de 10 s, para quem ainda não começou a atendê-lo.
      - **Trava:** o dono com o paciente aberto (`OwnerOperating`) fica com ele mesmo com outro mais perto, e o seletor recusa primeiros socorros no local aberto, para todos. Esperas legítimas do dono (jogador olhando, anestesia agindo) renovam a posse (`Ownership.KeepAlive`).
      - **Quem opera:**
        - nunca com jogador médico capaz na equipe;
        - médico bot;
        - não-médico só sem médico bot vivo e consciente e com medicina ≥ 60, ou com mais medicina que o melhor médico bot;
        - ninguém em si mesmo.
      - **Paciente aberto que este bot não pode seguir:** se ele for `Full` e tiver sutura, fecha (emergência).
- **Médico substituto** ([ADR-0014](adr/0014-medico-substituto.md)): antes de cada despacho, por equipe, se nenhum bot médico pela profissão estiver vivo e consciente, o bot com mais skill médica age como médico (mandato `Full`, prioridade de médico). O posto só troca para quem tiver mais de 10 pontos de skill a mais e acaba quando um médico volta. Sem `ntcsbotai.nonmedic`, não há substituto.
- **Reservas:** de `Item` exato, TTL de 60 s. Antes de criar a busca, de pegar e de aplicar, confere-se:
  - o dono na raiz não é outro personagem vivo (o corpo de um morto pode, [ADR-0019](adr/0019-itens-de-corpos.md); a busca vai até o corpo, porque a posição do item guardado não acompanha o portador);
  - `CanInteractWith`;
  - condição e conteúdo (bateria);
  - posse da reserva.
- **`FailureMemory`:**

  | Tipo | Escopo | TTL | Quem lê |
  |---|---|---|---|
  | `UnreachablePatient` | médico, paciente | 30 s; 5 s para veto passageiro (paciente fugindo ou em combate, hostil por perto) | `IsValidTarget` e despacho (exclui) |
  | `UnreachableItem` | médico, item | 30 s | `ItemFinder` (o item some das opções daquele médico) |
  | `ExpiredAssignment` | médico, paciente | 30 s | despacho (penalidade de +5000) |
  | `FailedProcedure` | paciente, procedimento | 120 s; a rodada inteira quando o mod fechou sem curar | escolha da cirurgia (recusa "falhou há pouco"): faltou material ou anestesia, ou não conseguiu fechar |

  Falhas de **intervenção** não ficam aqui: o backoff (≥ 2 falhas em 60 s) vem de `DoseHistory.RecentFailures`.

### 6.6 Passos de execução
Cada `SessionStep` tem um handler:

```csharp
internal interface IStepHandler {
    SessionStep Step { get; }
    void Enter(StepContext ctx);        // idempotente: pode rodar de novo depois de uma reconstrução
    StepResult Tick(StepContext ctx);   // chamado no Act enquanto o passo estiver ativo
    void Exit(StepContext ctx);         // idempotente: solta o que o passo segura
}
```

- `StepContext` expõe: médico, paciente, sessão, coordenador, gerenciador de objetivos, `PriorityModifier`, `now`, `deltaTime`, `IsCurrent` (autoridade) e o host de filhos:
  - `ChildState RunChild(string chave, Func<AIObjective> fábrica)` cria o subobjetivo **uma vez por instância** e devolve `Running`, `Completed` ou `Failed`;
  - `CancelChildren()`.
- `StepResult`: `Running`, `Advance(próximo, motivo)`, `Done(motivo)`, `Fail(motivo)`, `Cancel(motivo)`.
- Handlers **nunca** chamam APIs protegidas do `AIObjective` diretamente. Também não guardam estado próprio: o estado fica na sessão.
- Todo handler reporta marcos (§6.1) e escreve no trace a decisão que tomou.

## 7. Invariantes do sistema

| ID | Invariante | Garantido por | Verificado por |
|---|---|---|---|
| I-01 | No máximo um dono por paciente | `Ownership` | `OwnershipTests` |
| I-02 | Item reservado nunca é obtido ou aplicado por outra atribuição | `Reservations` + checagens do `ItemFinder` | `ReservationsTests`, CEN-04 |
| I-03 | Nenhuma aplicação em paciente morto ou removido | `ApplyStep` + `Assessor` | `SelectorTests.DeadPatient_YieldsNothing`, CEN-03 |
| I-04 | Nenhuma aplicação durante lockout | `DoseHistory` + `TreatmentSelector` | `DoseHistoryTests`, `SelectorTests` |
| I-05 | Nunca pegar item cujo dono na raiz seja outro personagem vivo | `ItemFinder.IsSafeToTake` | CEN-02 |
| I-06 | Sessão encerrada sempre solta a seleção e libera as reservas | limpeza idempotente | CEN-03, CEN-06 |
| I-07 | Instância de geração antiga nunca altera sessão, posse ou reservas | autoridade por geração | CEN-10 |
| I-08 | Nenhuma exceção do NtcsBotAi escapa para o jogo | `Guard` em todo ponto de entrada | CEN-15 |
| I-09 | Nunca chamar `AIObjectiveRescueAll.IsValidTarget` (base ou estático); nunca escrever em prefabs ou configuração do NT | revisão + regra de padrões | revisão |
| I-10 | Core e perfis sem referência ao jogo, ao NT, a Harmony ou a LuaCs | regras §3.2 | `ArchitectureTests`, deploy |
| I-11 | Em modo restrito, nenhuma intervenção `NeedsModProcessing` é escolhida | `TreatmentSelector` | `FluidTests.Restricted_*` |
| I-12 | Socorrista sem proteção nunca tem prioridade > 0 para paciente fora do sub | `PriorityPolicy` + veto | `PriorityTests`, CEN-11 |
| I-13 | Faixa de ameaça mais alta com candidato viável sempre vence faixas menores | `TreatmentSelector` | `SelectorTests`, `OperationalTests` |
| I-14 | Toda decisão do bot é explicável pelo trace | handlers + `Trace` | CEN-01 a CEN-13 |

## 8. Pontos de extensão

| ID | Ponto | Contrato | Estado |
|---|---|---|---|
| E-01 | **Pacote de protocolos** | `IProtocolPack { string Id; IReadOnlyList<ConditionDef> Conditions; IReadOnlyList<InterventionDef> Interventions; }`, registrado na lista `Packs` do perfil | v1 (5 pacotes) |
| E-02 | **Perfil médico** | Projeto `NtcsBotAi.Profiles.<Mod>` com uma classe que implementa `IMedicalProfile` (IDs, metadados, pacotes, sangue, contaminação) + `Integration/<Mod>/` com `IMedicalRuntimeProbe` e `IItemInspector` + seleção na raiz de composição pelo pacote ativo (nunca por `<Conditional>` no `plugin.xml`: [ADR-0010](adr/0010-pacote-so-servidor.md)) | v1 (Neurotrauma) |
| E-03 | **Passo de execução** | Novo valor de `SessionStep` + `IStepHandler` registrado no `StepRegistry` (§6.6). O passo `Surgery` executa os procedimentos ([ADR-0018](adr/0018-cirurgia-pelos-bots.md)) | 9 passos |
| E-09 | **Procedimento cirúrgico** | `ProcedureDef` na lista `Procedures` de um pacote, com `SurgicalStageIds`; o perfil implementa `ISurgeryProfile` | 10 procedimentos (NT) |
| E-04 | **Política de percepção** | Filtro entre `PatientReader` e `Assessor` que esconde o que o bot ainda não diagnosticou | planejado (diagnóstico) |
| E-05 | **Papéis na coordenação** | Mais de um ajudante por paciente com papéis explícitos (ressuscitação, hemorragia) | planejado |
| E-06 | **Comando de diagnóstico** | Subcomando na tabela de `Commands` | v1 |
| E-07 | **Configuração** | `BooleanSetting` em `Settings` + campo em `NtcsBotAiOptions` | v1 |
| E-08 | **Falas** | Chave + textos por idioma na tabela de `Speech` | v1 |

As receitas passo a passo estão em [04-guia-de-extensao.md](04-guia-de-extensao.md).

## 9. Resiliência e erros

- **`Guard.Run(área, ação)`** envolve **todo** ponto em que o jogo chama nosso código: overrides de objetivos, factory, hooks e comandos. Em caso de exceção:
  - log com limite de 1 mensagem a cada 5 s por área;
  - fallback seguro (`false`, 0 ou lista vazia);
  - contagem no circuit breaker.
- **Circuit breaker:** mais de 20 exceções em 60 s → `Runtime.Degrade(motivo)`.
- **Proibido** engolir exceção fora do `Guard`. Erros esperados (item sumiu, paciente morreu) não são exceções: são resultados (`StepResult.Fail/Cancel`).
- **Log:** formato `[área] mensagem`; o jogo antepõe `[NtcsBotAi] [NtcsBotAi]` (nomes do pacote e do assembly) a toda mensagem de plugin. Níveis: info (eventos de ciclo de vida), aviso (degradação, IDs ausentes, versão) e erro (exceções capturadas).

## 10. Estado e escopos

| Escopo | Dono | Conteúdo | Fim |
|---|---|---|---|
| Plugin | `Runtime` e a infraestrutura do plugin (`Log`, `Guard`, serviços oficiais) | flags, perfil, sonda, inspetor, opções, catálogo montado, limitador de log, circuit breaker | `Dispose` |
| Rodada | `RoundCoordinator` | catálogo validado e ativo, quadro de pacientes, posses, reservas, doses, falhas, sessões, trace, horários de spawn | `RoundEnded` |
| Atendimento | `TreatmentSession` (dentro do coordenador) | passo, escolha atual, tentativa, item reservado, cronômetros, geração | `EndSession` |
| Instância de objetivo | `TreatPatientObjective` | geração recebida, filhos criados por chave | descartada pelo jogo |

Nenhum outro estado mutável estático é permitido.

## 11. Tempo e concorrência
- Uma única thread, a do jogo. **Proibido** `Task`, `Thread` e timers do sistema.
- O tempo vem de `Timing.TotalTime` no Plugin; no Core e nos perfis, o tempo **sempre** entra por parâmetro (`now`).

## 12. Desempenho
- **Orçamento:** tick médio do coordenador < 0,3 ms com 16 bots, medido e exibido no `ntcsbotai status`.
- **Técnicas:**
  - percepção em fatias, com **orçamento de alocação** de até 4 snapshots por frame (o único caminho de frame que aloca);
  - avaliação uma vez por paciente, compartilhada; o `VerifyStep` lê o quadro, e não o jogo;
  - despacho a 1 Hz; cache curto de itens;
  - fora disso, sem LINQ nem alocação em caminho de frame.
- Um índice global de itens só entra se a medição mostrar necessidade.

## 13. Empacotamento, implantação e multiplayer

```
LocalMods/NtcsBotAi-dev/   (repositório; ignorado pelo jogo por não ter filelist.xml)
LocalMods/NtcsBotAi/       (gerado por tools/deploy.sh; é o que vai para o Workshop)
  filelist.xml    <Dependency identifier="ntcs" names="Neurotrauma CS" ids="3744761298" order="Above" />
  plugin.xml      <PluginInfo notSyncedInMultiplayer="true"> + MainAssemblyInfo Client/Server, sem <Conditional> (ADR-0010)
  bin/Client/NtcsBotAi.dll   bin/Server/NtcsBotAi.dll
```

- **Singleplayer:** build Client.
- **Multiplayer:** sempre build Server, inclusive host pelo menu.
- **Clientes não precisam do NtcsBotAi:** não há conteúdo sincronizado, e o `PluginInfo` é marcado como não sincronizado.
- Falas são texto já resolvido no servidor, no idioma do servidor.

## 14. Versionamento e compatibilidade
- **NtcsBotAi:** SemVer. `0.x` até a v1 completa; `CHANGELOG.md` no formato *Keep a Changelog*.
- **Compatibilidade declarada em `NeurotraumaProfile.SupportedVersions`.** Fora dela: aviso, com validação de IDs e sonda como proteção real.
- `AssemblyMetadata GameVersion` acompanha a versão do jogo usada na compilação.

## 15. Limitações conhecidas

| Limitação | Origem | Tratamento |
|---|---|---|
| RCP e arrasto não funcionam com simple physics | jogo base | `FullPhysics`: os limites de física simplificada são do próprio personagem; o socorrista os recebe no infinito enquanto arrasta ou faz RCP, e eles voltam depois ([ADR-0017](adr/0017-assegurar-desacordado.md)) |
| Doses de jogadores ainda entrando não são visíveis | NT (timers em C#) | Guardas por nível `af*`; documentado |
| API de plugins é recente | jogo base | Compilar contra a versão-alvo; `Guard` captura `MissingMethodException` |
| Sonda depende de nomes internos do NT | NT | Fallback heurístico + modo restrito |
| Cirurgia depende da rotina dos botões do NT | NT | O `NtSurgeryPort` confere a forma a cada rodada; sem ela, a cirurgia fica desligada com o motivo no `ntcsbotai status` |

## 16. Rastreabilidade

| Requisito | Componentes | Tarefas do plano |
|---|---|---|
| FR-01 | `PatientReader`, quadro do coordenador, `MedicRescueAllObjective` | 6, 11 |
| FR-02 | `Assessor`, `TreatmentSelector` | 9, 10 |
| FR-03 | `TreatmentSelector`, `InterventionDef`, pacotes | 8, 10, 13–16 |
| FR-04 | `ItemFinder`, `Reservations`, `AcquireStep` | 4, 11 |
| FR-05 | `ApplyStep`, `VerifyStep`, `DoseHistory` | 9, 11 |
| FR-06 | `TreatmentSelector` (ETR), `CprStep`, `CirculationPack` | 13 |
| FR-07 | `Dispatcher`, `Ownership` | 4, 12 |
| FR-08 | `MandatePolicy`, `Dispatcher` | 5, 12, 18 |
| FR-09 | arbitragem do `MedicRescueAllObjective`, `PriorityPolicy`, `DutyReader` | 5, 7 |
| FR-10 | `MaintenancePack`, `Selection.Escalation` | 16, 20 |
| FR-11 | `SecureStep` | 17 |
| FR-12 | `Trace`, `Commands` | 1, 2, 6, 11, 19 |
| FR-13 | `Speech` | 20 |
| FR-14 | `Settings` | 18 |
| NFR-01/02/08/10 | regras §3.2, `ArchitectureTests`, deploy | 1, 3, 8 |
| NFR-03 | `plugin.xml`, `filelist.xml` | 1, 20 |
| NFR-04/09 | `Guard`, `CircuitBreaker`, `Unloader` | 2, 19 |
| NFR-05 | `Catalog.Validate`, `NtProbe`, modo restrito | 2, 8, 11 |
| NFR-06 | fatias do coordenador, medição | 11, 19 |
| NFR-07 | Core + perfis puros, runner | 3 em diante |
