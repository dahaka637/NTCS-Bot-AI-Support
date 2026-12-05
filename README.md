# BotMedic

> Nome provisório. **IA de primeiros socorros** para os bots do Barotrauma, feita para o **Neurotrauma CS**.

O BotMedic faz os bots da tripulação socorrerem feridos com competência: estancar hemorragias, reverter paradas cardíacas, transfundir sangue compatível, descomprimir pneumotórax, imobilizar fraturas. O objetivo é manter o paciente **vivo e operacional**.

É um **plugin oficial do jogo em C#**, sem LuaCs e sem Harmony. É um addon **separado** do Neurotrauma, ligado a ele só por identificadores de conteúdo e pela API pública de tratamento. No multiplayer, só quem hospeda precisa instalar.

## Estado

| Item | Situação |
|---|---|
| Visão, requisitos e arquitetura | ✅ Concluídos; revisados em 4 rodadas de revisão e 2 verificações independentes de consistência (contas dos testes recalculadas) |
| Plano de implementação da v1 | ✅ Pronto (20 tarefas, 8 fases) |
| Código | 🧱 Fase 0 (v0.1.0), ainda sem comportamento médico: no servidor dedicado, todos os bots recebem o objetivo do BotMedic e a sonda lê o NT; singleplayer aguarda teste no jogo ([registro](docs/testes/registro.md)) |

## Mapa da documentação

| Documento | Para que serve | Leia quando |
|---|---|---|
| [docs/01-visao-e-requisitos.md](docs/01-visao-e-requisitos.md) | O quê e por quê: objetivos, escopo, requisitos `FR`/`NFR`, glossário | Primeiro de tudo |
| [docs/02-arquitetura.md](docs/02-arquitetura.md) | Como: módulos, dependências, componentes, fluxos, **contratos**, **invariantes**, pontos de extensão | Antes de escrever ou revisar código |
| [docs/03-modelo-clinico.md](docs/03-modelo-clinico.md) | Fonte única dos valores clínicos: fórmulas, algoritmo de seleção, ETR, evidências, catálogo | Ao mexer em qualquer regra clínica |
| [docs/04-guia-de-extensao.md](docs/04-guia-de-extensao.md) | Receitas: nova intervenção, novo pacote, nova versão do NT, novo perfil médico, novo passo… | Ao estender o projeto |
| [docs/05-padroes-de-engenharia.md](docs/05-padroes-de-engenharia.md) | Regras invioláveis, código, erros, estado, testes, revisão, definição de pronto | Sempre; é o checklist de revisão |
| [docs/06-estrategia-de-testes.md](docs/06-estrategia-de-testes.md) | Níveis de teste, organização da suíte, **cenários no jogo** (`CEN-xx`) | Ao testar ou validar uma tarefa |
| [docs/07-roadmap.md](docs/07-roadmap.md) | v1, melhorias e expansões (cirurgia, diagnóstico, perfis) | Ao planejar o próximo passo |
| [docs/adr/](docs/adr/README.md) | 13 decisões de arquitetura com contexto e alternativas | Para entender **por que** algo é assim |
| [docs/plano/2026-12-05-plano-v1.md](docs/plano/2026-12-05-plano-v1.md) | Plano executável da v1: tarefas, arquivos, assinaturas, testes | Durante a implementação |
| [docs/pesquisa/](docs/pesquisa/) | Fatos do jogo base, do NT CS e do addon antigo, com referências de arquivo e linha | Para checar uma premissa |
| [docs/historico/](docs/historico/) | Design original com o registro completo do debate (não normativo) | Para ver a história das decisões |

**Precedência quando houver divergência:** 01 → 02/03 → ADRs → plano. O plano é derivado e deve ser corrigido para bater com os documentos normativos.

## Princípios em uma linha cada
1. **Fatos compartilhados, execução local:** um coordenador por rodada; cada bot executa com autoridade sobre o próprio atendimento.
2. **Núcleo puro:** regras clínicas e de coordenação sem tipos do jogo, testadas fora dele.
3. **Integração sem patch:** só API pública e herança.
4. **Conhecimento isolado por perfil:** tudo o que é do Neurotrauma fica no perfil dele.
5. **Falha segura e explícita:** nada escapa para o jogo; incerteza nunca vira sucesso.
6. **Observável:** toda decisão é explicável (`botmedic why`).
7. **Aberto para extensão:** pacotes de protocolos, perfis médicos e passos de execução são plugáveis.

## Estrutura do repositório (alvo da v1)

```
BotMedic-dev/                         (o jogo ignora: não tem filelist.xml)
  README.md  CHANGELOG.md
  Directory.Build.props               (comum: C# 12, nullable, warnings como erro)
  src/
    BotMedic.Core/                    domínio puro (sem jogo)
    BotMedic.Profiles.Neurotrauma/    perfil do NT (IDs + pacotes de protocolos)
    BotMedic.Plugin/                  adaptador do jogo (pasta de código)
    BotMedic.Client/  BotMedic.Server/   builds: uma DLL por lado
  tests/BotMedic.Tests/               runner próprio + suíte
  content/                            filelist.xml, plugin.xml
  tools/                              deploy.sh
  docs/                               documentação (acima)
```

O deploy gera `LocalMods/BotMedic/`, que é o mod em si e o que vai para o Workshop.

## Requisitos de desenvolvimento
- .NET SDK 8 ou superior (testado com 10.0.112; o alvo é `net8.0`).
- Barotrauma **v1.15.34.1**.
- Para testes no jogo: **Neurotrauma CS 2.0.15** (Workshop `3744761298`) e o **LuaCs plugin** (`2559634234`).

## Compilar, testar e implantar
```bash
tools/deploy.sh                                         # builds Client e Server + LocalMods/BotMedic/
tools/smoke-server.sh                                   # servidor sem interface: rodada com bots e relatório da injeção
dotnet run --project tests/BotMedic.Tests -c Release   # suíte: deve terminar com "N testes, 0 falhas, 0 ignorados"
```

No jogo, habilite o BotMedic **acima** do Neurotrauma CS. Plugins sem assinatura pedem aprovação ao iniciar, e cada build nova pede de novo: o jogo guarda a aprovação pelo hash da DLL. Rode o deploy com o jogo fechado: ele só relê o mod ao iniciar.

## Comandos no jogo
*(disponíveis conforme o plano avança)*
- `botmedic status`: prontidão, modo da sonda, posses, reservas, desempenho.
- `botmedic why "<bot>"`: o que o bot está fazendo e por quê.
- `botmedic patient "<nome>"`: avaliação, achados, rejeições e doses do paciente.

## Licença
A definir pelo autor. O BotMedic não contém código nem conteúdo do Neurotrauma.
