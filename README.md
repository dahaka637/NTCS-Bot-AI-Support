# NtcsBotAi

> Nome provisório. **IA de primeiros socorros** para os bots do Barotrauma, feita para o **Neurotrauma CS**.

O NtcsBotAi faz os bots da tripulação socorrerem feridos com competência: estancar hemorragias, reverter paradas cardíacas, transfundir sangue compatível, descomprimir pneumotórax, imobilizar fraturas. O objetivo é manter o paciente **vivo e operacional**.

É um **plugin oficial do jogo em C#**, sem LuaCs e sem Harmony. É um addon **separado** do Neurotrauma, ligado a ele só por identificadores de conteúdo e pela API pública de tratamento. No multiplayer, só quem hospeda precisa instalar.

## Estado

v1 completa no código (20 tarefas do [plano](docs/plano/2026-12-05-plano-v1.md)): 146 testes do núcleo e o smoke no servidor dedicado passando. Falta a rodada manual no jogo com jogadores (veja a [matriz](#matriz-de-multiplayer)).

## O que os bots fazem

| Área | Intervenções |
|---|---|
| Hemorragia | bandagem, torniquete, sutura, cola antibiótica |
| Circulação | adrenalina, desfibrilador manual e AED, RCP, transfusão de sangue compatível, soro |
| Via aérea e respiração | parada respiratória, naloxona, agulha (pneumotórax e tamponamento) |
| Operacional | bandagem e gesso em fratura, morfina, pomada, pinça |
| Manutenção | trocar bandagem suja, tirar torniquete depois do reparo, tratar infecção |
| Cirurgia | reparo arterial, carótida, aorta, sangramento interno, AVC, dreno do tórax, fixação de fraturas (crânio, pescoço, costelas, membro), implante na coluna, amputação do membro necrosado |
| Toxicologia | infecção husk (calyxanida), venenos (antídotos), radiação (antirad), sepse (antibiótico sistêmico) |
| Equipamento | recarregar o Ambu (tanque de oxigênio ou oxigenita), o AED e o desfibrilador (bateria) e o spray (antisséptico) quando estão vazios ou gastos |
| Segurança | tirar o paciente desmaiado de compartimento sem ar, alagado, em chamas ou com pressão letal; traje sem oxigênio: trocar o tanque, tirar o traje onde há ar, ou buscar um tanque no submarino |

- Um coordenador por rodada distribui pacientes por gravidade e distância; um único bot atende cada paciente, e os itens são reservados para ninguém buscar o mesmo.
- O médico atende todos e vai até o ferido grave mesmo longe. Se a equipe fica sem médico (morto, desmaiado ou ausente), o bot com mais medicina assume como **médico substituto**. Os demais cuidam de si e, só quando não há médico livre, socorrem outro em ameaça à vida (torniquete, bandagem em sangramento forte), sem mexer no resto.
- Quem pega um item no armário leva junto os outros que o paciente precisa agora.
- Cada aplicação é conferida pelo efeito no NT: sem evidência, a tentativa fica "incerta", nunca "sucesso".
- **Cirurgia** ([ADR-0018](docs/adr/0018-cirurgia-pelos-bots.md)):
  - com um jogador médico em condições na equipe, a cirurgia é dele, e os bots só estabilizam e avisam;
  - sem ele, o médico bot opera com o kit cirúrgico do NT;
  - não-médico só opera sem médico e com medicina ≥ 60, ou com mais medicina que o médico;
  - nenhum bot mexe numa cirurgia em andamento (de outro bot ou de jogador), e o bot com a ordem Aguardar fica intocável, salvo desacordado e em risco de vida sem jogador com ele ([ADR-0020](docs/adr/0020-ressuscitacao-continua-e-emergencia.md));
  - o paciente nunca é deixado aberto.
  - Precisa do kit no submarino; procedimentos longos num paciente acordado precisam de propofol.
- Itens vêm de armários, do chão, do próprio bot ou do corpo de quem morreu: nunca de um personagem vivo, jogador ou bot ([ADR-0019](docs/adr/0019-itens-de-corpos.md)).

## Instalação

1. Assine o **Neurotrauma CS 2.0.15** (Workshop `3744761298`) e a dependência dele, o **LuaCs plugin** (`2559634234`). O NtcsBotAi em si não usa LuaCs nem Harmony.
2. Copie a pasta `NtcsBotAi` para `LocalMods/` (ou assine pelo Workshop, quando publicado).
3. Na lista de mods, deixe o NtcsBotAi **acima** do Neurotrauma CS.
4. Ao iniciar, o jogo pede aprovação para o plugin sem assinatura; cada build nova pede de novo.

No multiplayer, **só quem hospeda** instala. O pacote não é sincronizado: os clientes entram sem baixar nada.

## Configurações

No menu de configurações do jogo (seção de mods). No multiplayer, quem manda é o servidor, e só quem tem a permissão *ManageSettings* altera.

| Configuração | Padrão | Efeito |
|---|---|---|
| `ntcsbotai.enabled` | ligado | Liga o NtcsBotAi. Desligado, os bots largam os atendimentos na hora. |
| `ntcsbotai.nonmedic` | ligado | Sem médico disponível, outros bots socorrem ameaças imediatas; sem médico na equipe, o bot com mais medicina vira médico substituto. |
| `ntcsbotai.selfcare` | ligado | Bots feridos sem médico disponível tratam a si mesmos. |
| `ntcsbotai.speech` | ligado | Falas no chat: intervenção imediata, item em falta, cirurgia necessária, cirurgia começando e concluída, material de cirurgia em falta, paciente inalcançável. Cada fala tem intervalo mínimo (15 a 120 s). |
| `ntcsbotai.debug` | desligado | Habilita os subcomandos `ntcsbotai debug`. |

## Comandos no console

- `ntcsbotai status`: se está ativo, configurações, sonda do NT, cirurgia disponível, pacote do perfil, catálogo, posses, atribuições, médico substituto e tick médio.
- `ntcsbotai why "<bot>"`: o que o bot está fazendo e por quê (passo atual e rastro de decisões).
- `ntcsbotai patient "<nome>"`: leituras por parte do corpo, achados, categoria de triagem, última seleção com as rejeições, cirurgia em andamento (próxima etapa) e recusas de cirurgia, e as tentativas.
- Com `ntcsbotai.debug`: `ntcsbotai debug throw` (força 25 exceções para testar a degradação) e `ntcsbotai debug nt-silent` (simula o NT sem resposta).

## Limitações conhecidas

- **Física simplificada:** o jogo a liga para bots longe de qualquer jogador, e nela não há arrasto nem RCP. O NtcsBotAi dá física completa só ao socorrista enquanto ele arrasta ou faz RCP, e devolve depois.
- **Doses de jogadores ainda em andamento não são detectáveis.** Se um jogador e um bot medicarem o mesmo paciente ao mesmo tempo, pode haver dose dupla.
- **Cirurgia:** transplante e prótese ainda não. Balão e stent da aorta e o dreno quase não aparecem nos submarinos: a aorta vai pela via aberta, e sem dreno o pneumotórax fica com a agulha. Com o modo difícil da aorta do NT, a sutura não a cura: o bot tenta uma vez e não repete na rodada.
- Paciente fora do submarino só é atendido por médico, ou por quem recebeu ordem, com traje.
- Se o NT parar de responder (3 pacientes seguidos sem efeito confirmado), o NtcsBotAi desativa as intervenções que dependem dele até o fim da rodada. Mais de 20 erros internos em 60 s desligam o NtcsBotAi na rodada (modo degradado), sem afetar o jogo.

## Matriz de multiplayer

| Modo | Situação |
|---|---|
| Servidor dedicado | ✅ Verificado pelo smoke automático: hemorragia, torniquete, parada cardíaca, arrasto, não-médicos, configurações, vivacidade e degradação ([registro](docs/testes/registro.md)) |
| Singleplayer | ⏳ Teste manual pendente |
| Host pelo menu | ⏳ Teste manual pendente |
| Cliente sem o NtcsBotAi entrando num servidor com ele | ⏳ Teste manual pendente (o pacote não é sincronizado; deve entrar sem baixar nada) |
| Cliente com o NtcsBotAi num servidor | ⏳ Teste manual pendente (não pode agir localmente: falas e comandos de depuração ficam com o servidor) |
| Transição SP → MP → SP | ⏳ Teste manual pendente |

Em cada modo, os cenários são S1 (torniquete), ressuscitação e fratura ([06 §5](docs/06-estrategia-de-testes.md)).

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
| [docs/adr/](docs/adr/README.md) | 17 decisões de arquitetura com contexto e alternativas | Para entender **por que** algo é assim |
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
6. **Observável:** toda decisão é explicável (`ntcsbotai why`).
7. **Aberto para extensão:** pacotes de protocolos, perfis médicos e passos de execução são plugáveis.

## Estrutura do repositório (alvo da v1)

```
NtcsBotAi-dev/                         (o jogo ignora: não tem filelist.xml)
  README.md  CHANGELOG.md
  Directory.Build.props               (comum: C# 12, nullable, warnings como erro)
  src/
    NtcsBotAi.Core/                    domínio puro (sem jogo)
    NtcsBotAi.Profiles.Neurotrauma/    perfil do NT (IDs + pacotes de protocolos)
    NtcsBotAi.Plugin/                  adaptador do jogo (pasta de código)
    NtcsBotAi.Client/  NtcsBotAi.Server/   builds: uma DLL por lado
  tests/NtcsBotAi.Tests/               runner próprio + suíte
  content/                            filelist.xml, plugin.xml
  tools/                              deploy.sh
  docs/                               documentação (acima)
```

O deploy gera `LocalMods/NtcsBotAi/`, que é o mod em si e o que vai para o Workshop.

## Requisitos de desenvolvimento
- .NET SDK 8 ou superior (testado com 10.0.112; o alvo é `net8.0`).
- Barotrauma **v1.15.34.1**.
- Para testes no jogo: **Neurotrauma CS 2.0.15** (Workshop `3744761298`) e o **LuaCs plugin** (`2559634234`).

## Compilar, testar e implantar
```bash
tools/deploy.sh                                         # builds Client e Server + LocalMods/NtcsBotAi/
tools/smoke-server.sh                                   # servidor sem interface: rodada com bots e os cenários A a G
NTCSBOTAI_SMOKE=granada tools/smoke-server.sh            # granada em cheio num tripulante sozinho: linha do tempo do atendimento
dotnet run --project tests/NtcsBotAi.Tests -c Release   # suíte: deve terminar com "N testes, 0 falhas, 0 ignorados"
# A suíte lê o conteúdo real do jogo e do NT: defina BAROTRAUMA_CONTENT_DIR e NTCS_CONTENT_DIR.
```

No jogo, habilite o NtcsBotAi **acima** do Neurotrauma CS. Plugins sem assinatura pedem aprovação ao iniciar, e cada build nova pede de novo: o jogo guarda a aprovação pelo hash da DLL. Rode o deploy com o jogo fechado: ele só relê o mod ao iniciar.

## Licença
A definir pelo autor. O NtcsBotAi não contém código nem conteúdo do Neurotrauma.
