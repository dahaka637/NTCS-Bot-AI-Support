# Changelog

Formato: [Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/). Versionamento: [SemVer](https://semver.org/lang/pt-BR/).

## [Não lançado]

### Adicionado
- Documentação inicial do projeto:
  - visão e requisitos;
  - arquitetura (módulos, contratos, invariantes, pontos de extensão);
  - modelo clínico;
  - guia de extensão;
  - padrões de engenharia;
  - estratégia de testes;
  - roadmap;
  - 13 ADRs;
  - plano de implementação da v1;
  - pesquisa de base.
- Carcaça do plugin (v0.1.0):
  - builds Client e Server do mesmo código (`src/BotMedic.Client`, `src/BotMedic.Server`);
  - pacote só-servidor no multiplayer (`content/filelist.xml`, `content/plugin.xml`), carregado só com o Neurotrauma CS presente;
  - comando `botmedic status`;
  - `tools/deploy.sh`, que recusa substituir uma pasta `LocalMods/BotMedic` que não seja do BotMedic.
- Fundação segura (Fase 0):
  - Core com runner de testes próprio, `CircuitBreaker` e `Throttle` puros e testados;
  - `Guard` em todo ponto de entrada, com disjuntor (mais de 20 exceções em 60 s degradam o mod) e `Log` limitado por área;
  - sonda só-leitura do Neurotrauma, que tenta de novo até o C# do NT carregar;
  - entrada pela ordem `rescue` com objetivo pass-through (ainda sem comportamento próprio);
  - descarregamento que tira da IA os objetivos do BotMedic;
  - configuração `botmedic.debug` e o comando `botmedic debug throw`;
  - `tools/smoke-server.sh`: rodada com bots no servidor dedicado, sem interface.
- Núcleo clínico e de coordenação (Fases 1–3), puro e testado fora do jogo:
  - modelo do paciente, tipos sanguíneos e compatibilidade;
  - posse com precedência de expiração, reservas de item e memória de falhas;
  - mandato por dever e política única de prioridade;
  - catálogo tipado com validação de IDs contra o conteúdo real do NT;
  - avaliação clínica (tier, ameaça, categoria de triagem) e histórico de doses com três eixos (execução, efeito, segurança);
  - seletor de tratamento com filtros rígidos, risco e histerese;
  - despacho guloso com permanência do dono e autocuidado.
- Atendimento no jogo (Fases 2–6):
  - coordenador por rodada, sessões reanexáveis e objetivo de resgate com aproximação;
  - fatia de hemorragia de ponta a ponta: busca segura de item (nunca do inventário de jogador) e evidência por marcador;
  - ressuscitação por ETR: adrenalina, desfibrilador e AED, RCP, transfusão de sangue compatível e soro;
  - via aérea e respiração: parada respiratória, naloxona, agulha;
  - protocolos operacionais: fratura, luxação, dor, queimadura, corpo estranho;
  - manutenção (bandagem suja, torniquete depois do reparo, infecção) e aviso de cirurgia necessária;
  - assegurar o paciente: arrasto para fora de compartimento perigoso (sem ar, alagado, em chamas, pressão letal) e oxigênio do traje;
  - ajuda de não-médicos só em ameaça imediata, sem médico por perto.
- Configurações no menu do jogo, com autoridade do servidor: `botmedic.enabled`, `botmedic.nonmedic`, `botmedic.selfcare`, `botmedic.speech`, `botmedic.debug`.
- Comandos `botmedic why "<bot>"`, `botmedic patient "<nome>"` e `botmedic debug nt-silent`; o `status` mostra configurações, pacote do perfil, catálogo e tick médio.
- Endurecimento: o disjuntor encerra todas as sessões ao degradar; vivacidade desativa as intervenções que dependem do NT quando ele para de responder; a evidência é conferida pelo coordenador mesmo se a sessão terminar antes.
- Falas de continuidade, em português ou inglês conforme o idioma do jogo, com intervalo mínimo por fala: intervenção imediata, item em falta, cirurgia necessária, paciente inalcançável.
- README com instalação, configurações, comandos, limitações e matriz de multiplayer.
- Médico substituto ([ADR-0014](docs/adr/0014-medico-substituto.md)): sem médico bot disponível na equipe, o bot com mais medicina atende como médico.
- Traje sem oxigênio no paciente desmaiado: além de trocar o tanque que estiver à mão, o bot tira o traje onde há ar para respirar ou busca um tanque no submarino (nunca o de outro traje).
- Smoke no servidor dedicado com os cenários de hemorragia, paciente morto, parada cardíaca, arrasto, não-médicos, configurações, NT sem resposta e degradação.
