# 05 — Padrões de engenharia

> **Normativo.** As regras que mantêm o NtcsBotAi profissional: sem gambiarra, sem código improvisado, sem erro silencioso. Revisões (humanas ou de agentes) usam este documento como checklist.

## 1. Regras invioláveis

O código do NtcsBotAi **nunca**:
1. usa Harmony, MonoMod, LuaCs, `IgnoresAccessChecksTo`, publicizers ou qualquer forma de acessar membros `internal`/`private` do jogo. Única exceção: a **sonda só-leitura do perfil** ([ADR-0011](adr/0011-sonda-do-nt-e-modo-restrito.md)), isolada em `Integration/<Perfil>/`;
2. escreve em prefabs, adequações de tratamento, configuração de outro mod ou arquivos fora do seu escopo;
3. chama `AIObjectiveRescueAll.IsValidTarget` (base ou estático);
4. pega item cujo dono na raiz seja outro personagem vivo;
5. engole exceção fora do `Guard`, ou usa `try/catch` vazio;
6. guarda estado mutável estático fora do escopo do plugin (`Runtime` e a infraestrutura do plugin: `Log`, `Guard`, serviços oficiais, tudo limpo no `Dispose`) ou da rodada (`RoundCoordinator`);
7. usa `Task`, `Thread`, `async` ou timers do sistema;
8. compara tipos, ordens ou objetivos por **string de nome de tipo**. Use tipos, `Identifier` e as APIs (`GetOrder<T>`, `HasActiveObjective<T>`);
9. adiciona pacote NuGet ao runtime;
10. espalha uma regra clínica fora de `NtcsBotAi.Core` ou do pacote do perfil (regra duplicada é bug).

## 2. Código

- **Linguagem:** C# 12, `Nullable` habilitado, **warnings como erro**, `ImplicitUsings`.
- **Nomes:** identificadores em inglês, PascalCase para tipos e membros, camelCase para locais, `I` em interfaces.
- **Arquivos:**
  - um tipo público por arquivo, com nome igual ao do tipo; tipos pequenos do **mesmo conceito** (ex.: um enum e o record que o usa) podem dividir arquivo;
  - namespace = raiz do projeto (`NtcsBotAi.Core`, `NtcsBotAi.Profiles.Neurotrauma`, `NtcsBotAi`); as pastas organizam os arquivos;
  - arquivos pequenos e com uma única responsabilidade. Quando um arquivo passar de ~300 linhas, avalie dividir.
- **Comentários e documentação** em **português com acentuação correta**:
  - `///` nos tipos e membros públicos e internos relevantes, explicando contrato, unidades e invariantes;
  - comentário no corpo só para o **porquê** que o código não mostra.
- **Sem números mágicos.** Toda constante tem nome e unidade no nome ou no comentário (`ProgressTimeoutSeconds`). Valores clínicos vêm do [03-modelo-clinico.md](03-modelo-clinico.md).
- **Imutabilidade por padrão:** `record`/`readonly record struct` para dados; coleções expostas como `IReadOnlyList`/`IReadOnlyDictionary`.
- **Core e perfis:** sem referência ao jogo; tempo sempre por parâmetro (`double now`); sem aleatoriedade.
- **Plugin:**
  - todo ponto de entrada chamado pelo jogo passa por `Guard.Run`;
  - sem LINQ nem alocação em caminho executado a cada frame (`Update`, `Act`, tick do coordenador), exceto o orçamento da percepção em fatias (≤ 4 snapshots por frame);
  - cache explícito com dono e TTL.
- **Resultados esperados não são exceções:** item sumido, paciente morto e caminho bloqueado viram `StepResult`, `ExecutionSignal` ou motivos de rejeição.

## 3. Erros, logs e trace
- **`Log`:**
  - formato `[área] mensagem` (o jogo já antepõe `[NtcsBotAi] [NtcsBotAi]`, nomes do pacote e do assembly);
  - níveis `Info` (ciclo de vida), `Warn` (degradação, IDs ausentes, versão) e `Error` (exceção capturada, com tipo e mensagem);
  - limite de 1 mensagem a cada 5 s por área.
- **`Trace`:** cada decisão do bot (passo, escolha, rejeição com motivo, desfecho) gera uma entrada curta e legível. **Decisão sem trace é bug** (invariante I-14).
- **Mensagens para o jogador** (falas) nunca expõem detalhes técnicos.

## 4. Estado e ciclo de vida
- **Escopos** ([02 §10](02-arquitetura.md#10-estado-e-escopos)):
  - plugin → `Runtime`;
  - rodada → `RoundCoordinator`;
  - atendimento → `TreatmentSession`;
  - instância de objetivo → apenas a geração e os filhos.
- **Liberação:**
  - todo recurso adquirido (posse, reserva, seleção) tem liberação explícita e **idempotente**;
  - a liberação exige autoridade (geração atual).
- O `Dispose` do plugin deixa o processo como se o NtcsBotAi nunca tivesse rodado (NFR-09).

## 5. Testes
- **Toda regra do Core ou de um pacote tem teste.** Uma mudança de regra sem teste novo ou ajustado não passa na revisão.
- **Nomes:** `Unidade_Condição_ResultadoEsperado` (ex.: `NeedleNeverWithoutPneumothoraxOrTamponade`).
- **Testes verificam propriedades e decisões** ("nunca seleciona X", "escolhe Y quando Z"), não detalhes de implementação.
- **Sem dependência de ordem, relógio ou aleatoriedade.**
- **Fixtures** (`Snap`, `Fx`) são a única forma de montar pacientes, médicos e itens nos testes.
- **Mudanças no Plugin** exigem o cenário correspondente do [06-estrategia-de-testes.md](06-estrategia-de-testes.md) executado e registrado.

## 6. Revisão (checklist)
- [ ] Respeita as regras invioláveis (§1) e as regras de dependência ([02 §3.2](02-arquitetura.md#32-regras-de-dependência-verificadas)).
- [ ] Nenhuma regra clínica duplicada; valores batem com o 03.
- [ ] Todo ponto de entrada do jogo protegido por `Guard`; nenhum `catch` silencioso.
- [ ] Estado novo tem dono, escopo e liberação idempotente com autoridade.
- [ ] Decisões novas aparecem no trace com motivo.
- [ ] Testes novos ou ajustados cobrem o comportamento; a suíte inteira passa.
- [ ] Documentação normativa atualizada junto (02, 03, ADR, README, CHANGELOG).
- [ ] Sem números mágicos, sem `TODO` sem dono, sem código morto.

## 7. Git e versionamento
- **Ramos:** `main` sempre compilável e com testes passando; trabalho em `feat/<assunto>` ou `fix/<assunto>`.
- **Commits** em *Conventional Commits* com descrição em português, um assunto por commit (ex.: `feat(core): seletor com faixas de ameaça`).
- **Versão:** SemVer. `0.x` até a v1 completa. Tag `vX.Y.Z` a cada release.
- **`CHANGELOG.md`** no formato *Keep a Changelog*, seção "Não lançado" sempre atualizada.

## 8. Processo de mudança
1. **Mudança de comportamento clínico:** atualize o [03-modelo-clinico.md](03-modelo-clinico.md) primeiro, depois o código e os testes.
2. **Mudança de contrato, arquitetura ou constante de arbitragem:** ADR novo ou atualizado → [02-arquitetura.md](02-arquitetura.md) → código e testes.
3. **Extensão:** siga a receita do [04-guia-de-extensao.md](04-guia-de-extensao.md).
4. **Bug:** primeiro um teste (ou cenário) que reproduz; depois a correção na causa raiz, nunca um contorno local.

## 9. Definição de pronto
Uma tarefa está pronta quando:
1. o código compila nas builds Client e Server sem warnings;
2. a suíte de testes passa (`0 falhas`), incluindo os testes de arquitetura;
3. os cenários no jogo afetados foram executados e registrados;
4. a documentação normativa e o `CHANGELOG.md` estão atualizados;
5. a revisão (§6) passou;
6. o commit segue o §7.
