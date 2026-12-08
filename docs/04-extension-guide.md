# 04 — Guia de extensão

> Receitas para evoluir o NtcsBotAi **sem modificar o núcleo**. Cada receita lista arquivos, passos, testes obrigatórios e armadilhas. Toda extensão também segue os [padrões de engenharia](05-padroes-de-engenharia.md), inclusive a definição de pronto (§9 de lá).
> Pontos de extensão: [02-arquitetura.md §8](02-arquitetura.md#8-pontos-de-extensão).

## R1 — Adicionar condição ou intervenção a um pacote existente

**Quando:** um novo tratamento de primeiros socorros (ex.: adicionar `mannitol` ao pacote de circulação).

1. **Documente primeiro** em [03-modelo-clinico.md](03-modelo-clinico.md):
   - linha no catálogo (§7 ou §8);
   - evidência (§6);
   - risco de falha (§11).

   Os valores precisam vir do código do mod médico, com referência (`pesquisa/` ou fonte).
2. Adicione os IDs novos em `NtIds` (nunca uma string solta no pacote).
3. No pacote (`src/NtcsBotAi.Profiles.Neurotrauma/Packs/<Domínio>Pack.cs`), crie o `ConditionDef`/`InterventionDef`:
   - `Blocker` com **motivo legível**;
   - `Evidence` com o sinal de execução **e** o de falha, quando existir;
   - `FailureHarm` coerente com o §11;
   - `NeedsModProcessing = true` se o benefício depender do loop fisiológico do NT (drogas com entrega ao longo do tempo);
   - `UsesProfileHandler = true` se a execução depender do handler do mod (C#); `false` se o efeito for só de XML;
   - `RequiredContent` (item → conteúdo exigido) para itens que precisam de conteúdo (tanque, antisséptico);
   - `Etr` se for uma intervenção de ressuscitação ([03 §5](03-modelo-clinico.md#5-ressuscitação)).
4. **Testes** (`tests/NtcsBotAi.Tests/Profiles/Neurotrauma/<Domínio>Tests.cs`):
   - um teste de seleção positiva (o caso clássico escolhe a intervenção);
   - um teste por bloqueio ("nunca faça");
   - um teste de risco, se `FailureHarm > 0`;
   - garantir que `CatalogTests.InstalledNt_ContainsAllIds` passa com `NTCS_CONTENT_DIR` **e** `BAROTRAUMA_CONTENT_DIR` definidos (sem elas, o teste aparece como `IGNORADO`).
5. Adicione um cenário no jogo em [06-estrategia-de-testes.md](06-estrategia-de-testes.md) se a intervenção tiver um passo de execução novo ou um item com conteúdo (bateria, tanque).

**Armadilhas:**
- leitura ausente vale 0: condição de valor "baixo" exige presença;
- `ApplyTreatment` exige um `Limb` real, e algumas intervenções exigem o torso;
- doses com entrega no tempo precisam de `DeliverySeconds` correto, senão dão dose dupla.

## R2 — Criar um novo pacote de protocolos

**Quando:** um domínio novo (ex.: `surgery` no futuro).

1. Escreva um ADR se o pacote exigir comportamento novo do núcleo (ex.: procedimentos com etapas encadeadas).
2. Crie `Packs/<Domínio>Pack.cs`, implementando `IProtocolPack` (`Id` único, condições e intervenções).
3. Registre o pacote em `NeurotraumaProfile.Packs`. A ordem da lista não importa: a seleção é por faixa, pontuação e desempate.
4. Se o domínio precisar de passos novos (ex.: incisão → retração → reparo), siga também a receita R5.
5. **Testes:**
   - suíte do pacote;
   - `CatalogTests.AllDefaultIdsAreNonEmptyAndUnique` continua passando (IDs únicos entre pacotes).

## R3 — Atualizar para uma nova versão do Neurotrauma

**Quando:** o NT CS lança uma versão que renomeia IDs ou muda regras de itens.

1. Rode o jogo com a versão nova: `ntcsbotai status` lista o `ValidationReport` (entradas desativadas por ID ausente) e o aviso de versão.
2. Rode `CatalogTests.InstalledNt_ContainsAllIds` com `NTCS_CONTENT_DIR` apontando para a pasta de conteúdo da nova versão e `BAROTRAUMA_CONTENT_DIR` para a pasta `Content` do jogo.
3. Para cada ID mudado, atualize `NtIds`. Para cada regra mudada (requisito de skill, efeito, falha), atualize o pacote **e** o [03-modelo-clinico.md](03-modelo-clinico.md), com referência ao código novo.
4. Confira se as premissas do perfil continuam valendo:
   - `ApplyTreatment` ainda tem o prefix do NT;
   - estado clínico em afflictions;
   - `NTHuman.NTHumans` e `NTConfig` com a mesma forma.

   Se a sonda cair para heurística, ajuste o `NtProbe` (forma dos tipos) e documente.
5. Atualize `NeurotraumaProfile.SupportedVersions` e o `CHANGELOG.md`.

## R4 — Criar um novo perfil médico

**Quando:** suportar outro mod médico, o jogo base sem mod, ou o overhaul próprio do autor (ver [`IDEIA-overhaul-medico.md`](../../IDEIA-overhaul-medico.md)).

1. **ADR** descrevendo o mod-alvo e as premissas: onde fica o estado clínico, como os itens aplicam efeitos, como detectar prontidão.
2. **Projeto puro:** `src/NtcsBotAi.Profiles.<Mod>/`, referenciando só o Core, com:
   - `<Mod>Ids`;
   - `<Mod>Profile : IMedicalProfile` (nome do pacote, IDs do Workshop, versões suportadas, `Packs`, mapeamento de tipo sanguíneo, tags de contaminação);
   - `Packs/*` (com as funções `Etr`, se o mod tiver ressuscitação).
3. **Integração de runtime**, em `src/NtcsBotAi.Plugin/Integration/<Mod>/`:
   - `<Mod>Probe : IMedicalRuntimeProbe`: só leitura, protegida, com modo heurístico e a heurística de prontidão do mod;
   - `<Mod>ItemInspector : IItemInspector`: prontidão, cargas e conteúdo dos itens do mod.
4. **Composição:** em `NtcsBotAiPlugin`, escolha o perfil pelo pacote de conteúdo ativo. Se dois perfis estiverem ativos ao mesmo tempo, degrade com aviso (não há mistura de perfis).
5. **Empacotamento:**
   - hoje a `Dependency` do NT CS é obrigatória (sem ele, o pacote nem carrega). Um segundo perfil exige rever isso num ADR, com a escolha do perfil feita na raiz de composição, **nunca** por `<Conditional>` no `MainAssemblyInfo`, que impede o descarregamento ([ADR-0010](adr/0010-pacote-so-servidor.md));
   - inclua o projeto do perfil nos csproj Client/Server.
6. **Testes:** `ArchitectureTests.Profiles_ReferenceOnlyCoreAndBcl` passa a cobrir o projeto novo; suíte dos pacotes do perfil.

## R5 — Criar um novo passo de execução

**Quando:** uma ação física nova (ex.: deitar o paciente na maca; etapas cirúrgicas).

1. Acrescente o valor em `SessionStep` e crie `src/NtcsBotAi.Plugin/AI/Steps/<Nome>Step.cs`, implementando `IStepHandler` ([02 §6.6](02-arquitetura.md#66-passos-de-execução)):
   - `Enter` **idempotente**: recriar filhos a partir da sessão é seguro;
   - `Tick` devolve `StepResult`; nenhuma exceção para resultados esperados;
   - `Exit` **idempotente**: solta seleção, cancela filhos próprios.
2. Use **só** `ctx.RunChild`/`ctx.CancelChildren` para subobjetivos. Nunca chame APIs protegidas do `AIObjective`.
3. Guarde todo estado na `TreatmentSession` (campos novos documentados). O handler não guarda estado.
4. Reporte **marcos únicos** (`Ownership.ReportProgress`) e escreva no trace cada decisão.
5. Respeite a autoridade: verifique `ctx.IsCurrent` antes de mexer em sessão, posse ou reservas.
6. Registre o handler no `StepRegistry` e documente as transições em [02 §5.4](02-arquitetura.md#54-um-atendimento).
7. **Testes:** cenário no jogo cobrindo entrada, reconstrução (reseleção no meio), cancelamento e paciente morto durante o passo.

## R6 — Adicionar um comando de diagnóstico
1. Adicione o subcomando na tabela de `Diagnostics/Commands.cs`, com nome, ajuda e handler protegido por `Guard`.
2. A saída é só leitura (exceto subcomandos `debug`, que só existem com a configuração de depuração ligada).
3. Documente o comando no `README.md`.

## R7 — Adicionar uma configuração
1. Crie um `BooleanSetting` (ou outro tipo oficial) em `Settings/Settings.cs` com identificador `ntcsbotai.<nome>`, padrão seguro e rótulo.
2. Leve o valor para `NtcsBotAiOptions` (Core). Componentes do Core recebem `NtcsBotAiOptions` por parâmetro e nunca leem configuração diretamente.
3. Teste no Core cobrindo os dois valores. Documente no `README.md`.

## R8 — Adicionar uma fala
1. Adicione a chave e os textos (português e inglês) na tabela de `Diagnostics/Speech.cs`.
2. Chame `Speech.SayOnce(falante, chave, texto, cooldown)`. Toda fala tem cooldown, e falas por paciente usam a chave com o ID do paciente.
3. Respeite a configuração `ntcsbotai.speech`.

## R9 — Alterar uma constante de arbitragem ou de contrato
Exemplos: prioridades, prazos de posse, TTLs, limite de risco, margem de histerese.

1. **Proibido** "ajustar no código e ver no que dá". Abra um ADR curto (ou atualize o existente), com motivo, valor antigo, valor novo e efeito esperado.
2. Atualize o documento normativo ([02](02-arquitetura.md) ou [03](03-modelo-clinico.md)) e os testes que fixam o valor.
3. Registre no `CHANGELOG.md`.
