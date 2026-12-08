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
  - builds Client e Server do mesmo código (`src/NtcsBotAi.Client`, `src/NtcsBotAi.Server`);
  - pacote só-servidor no multiplayer (`content/filelist.xml`, `content/plugin.xml`), carregado só com o Neurotrauma CS presente;
  - comando `ntcsbotai status`;
  - `tools/deploy.sh`, que recusa substituir uma pasta `LocalMods/NtcsBotAi` que não seja do NtcsBotAi.
- Fundação segura (Fase 0):
  - Core com runner de testes próprio, `CircuitBreaker` e `Throttle` puros e testados;
  - `Guard` em todo ponto de entrada, com disjuntor (mais de 20 exceções em 60 s degradam o mod) e `Log` limitado por área;
  - sonda só-leitura do Neurotrauma, que tenta de novo até o C# do NT carregar;
  - entrada pela ordem `rescue` com objetivo pass-through (ainda sem comportamento próprio);
  - descarregamento que tira da IA os objetivos do NtcsBotAi;
  - configuração `ntcsbotai.debug` e o comando `ntcsbotai debug throw`;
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
- Configurações no menu do jogo, com autoridade do servidor: `ntcsbotai.enabled`, `ntcsbotai.nonmedic`, `ntcsbotai.selfcare`, `ntcsbotai.speech`, `ntcsbotai.debug`.
- Comandos `ntcsbotai why "<bot>"`, `ntcsbotai patient "<nome>"` e `ntcsbotai debug nt-silent`; o `status` mostra configurações, pacote do perfil, catálogo e tick médio.
- Endurecimento: o disjuntor encerra todas as sessões ao degradar; vivacidade desativa as intervenções que dependem do NT quando ele para de responder; a evidência é conferida pelo coordenador mesmo se a sessão terminar antes.
- Falas de continuidade, em português ou inglês conforme o idioma do jogo, com intervalo mínimo por fala: intervenção imediata, item em falta, cirurgia necessária, paciente inalcançável.
- README com instalação, configurações, comandos, limitações e matriz de multiplayer.
- Médico substituto ([ADR-0014](docs/adr/0014-medico-substituto.md)): sem médico bot disponível na equipe, o bot com mais medicina atende como médico.
- Itens do corpo de um morto ([ADR-0019](docs/adr/0019-itens-de-corpos.md)): o médico pode usar o material de quem morreu (o kit do cirurgião caído, por exemplo); personagem vivo continua intocável.
- Toxicologia: calyxanida para a infecção husk, antídotos para cianeto, sufforina, morbusina e deliriumina, antirad para a radiação e o antibiótico sistêmico do NT para a sepse (auditoria das aflições: sob o NT a IA do jogo base não trata nada, e estas não tinham protocolo).
- O Ambu vazio do armário (o NT o põe sem tanque) é preparado: o médico busca um tanque solto e o põe antes de ventilar; nunca o tanque de um traje.
- Recarga de equipamento: tanque de oxigênio ou oxigenita vazio no Ambu, bateria zerada no AED e no desfibrilador e antisséptico no fim do spray são trocados por um do submarino antes do uso; o gasto vai para o inventário do médico.
- Desacordado afogando, sem ar ou em fogo, sem outro ferimento, entra no despacho (`unsafe_unconscious`) e é assegurado.
- Cirurgia pelos bots ([ADR-0018](docs/adr/0018-cirurgia-pelos-bots.md)): sem jogador médico em condições, o médico bot opera com o kit cirúrgico do NT, pela mesma rotina dos botões da interface de saúde:
  - reparo arterial sob torniquete, carótida, aorta, sangramento interno, AVC e dreno do tórax;
  - fixação de fraturas de crânio, pescoço, costelas e membro sem gesso, e implante na coluna;
  - amputação do membro necrosado (gangrena ≥ 50);
  - anestesia pelo procedimento: morfina no curto, propofol no longo com o paciente acordado;
  - nenhum bot mexe numa cirurgia em andamento; paciente com a ordem Aguardar é intocável;
  - não-médico só opera sem médico e com medicina ≥ 60, ou acima do médico;
  - nenhum paciente fica aberto: falha, choque alto ou falta de material fecham, e quem chega e não pode seguir fecha a incisão.

  O `ntcsbotai patient` mostra a cirurgia em andamento e as recusas; o `ntcsbotai status`, se a cirurgia está disponível.
- Assegurar o paciente desacordado ([ADR-0017](docs/adr/0017-assegurar-desacordado.md)): água no chão, cabeça na água ou tanque de lastro, porão e eclusa contam como perigo, e o destino precisa ser seco; médico sem traje busca equipamento; o local é conferido a cada 15 s; o socorrista recebe física completa para arrastar e fazer RCP longe dos jogadores; a inconsciência vem da fisiologia do NT (o paciente em parada não tenta se tratar sozinho), com tolerância de 5 s à oscilação do jogo base.
- Triagem por chance de sobrevivência ([ADR-0016](docs/adr/0016-triagem-por-chance-de-sobrevivencia.md)): com vários feridos, o médico atende primeiro o grave recuperável; quem morre antes de dar tempo de reverter a causa (expectante) vem depois, sem ser abandonado. O `ntcsbotai patient` mostra o prognóstico.
- Médico primeiro ([ADR-0015](docs/adr/0015-medico-primeiro.md)): com médico livre, ele atende o ferido grave mesmo longe; o não-médico só socorre outro sem médico livre, e só no que ameaça a vida. Quem já está trabalhando no paciente não o perde por distância. Uma viagem ao armário traz todos os itens necessários de lá. O socorro não é mais recusado a quem feriu o socorrista por acidente.
- Ferido grave com vários problemas: na parada respiratória, o médico espera a nova dose ou a recarga do Ambu (no máximo 5 s seguidos) em vez de ir ao armário; sem sangue compatível, o soro segura a pressão; cada sangramento recebe o primeiro curativo antes de um segundo curativo no mesmo lugar; ao trocar o socorrista, as reservas do anterior são liberadas na hora (o único desfibrilador ficava preso por 60 s); veto por "paciente fugindo" dura 5 s, não 30; bot fugindo ou em combate não recebe paciente.

- Luxação: sem skill para a redução a frio, o médico dá o analgésico antes e então usa a chave.
- "Nada acionável" vale para toda a equipe por 30 s (salvo quem tem bem mais medicina): os médicos não se revezam mais indo até um paciente sem nada a fazer.
- Smoke com granada (`NTCSBOTAI_SMOKE=granada tools/smoke-server.sh`): tripulante sozinho numa sala longe de todos, linha do tempo completa do atendimento.
- Traje sem oxigênio no paciente desmaiado: além de trocar o tanque que estiver à mão, o bot tira o traje onde há ar para respirar ou busca um tanque no submarino (nunca o de outro traje).
- Smoke no servidor dedicado com os cenários de hemorragia, paciente morto, parada cardíaca, arrasto, não-médicos, configurações, NT sem resposta e degradação.

### Corrigido
- Perna arrancada abaixo do joelho (granada): o bot passava membro nulo ao NT, que descartava o torniquete, a sutura e o resto sem aplicar nada, e repetia a cada 30 s. O membro tratado agora é o mesmo que a interface de saúde do jogo usa (o primeiro da região, decepado ou não: a coxa, na perna). Smoke `NTCSBOTAI_SMOKE=perna`.
- RCP contínua na parada ([ADR-0020](docs/adr/0020-ressuscitacao-continua-e-emergencia.md)): só a reversão da parada e a hemorragia maciça imediata interrompem a massagem; a histerese passa a valer na reavaliação; a consciência que oscila não tira mais a RCP.
- Paciente esquecido: a ordem Aguardar cede na emergência que o bot não resolve sozinho (só o que salva a vida, nunca cirurgia); a marca "nada acionável" não exclui quem carrega o item que faltou; o despacho só junta a mesma equipe.
- Escolha revalidada com leitura nova imediatamente antes de aplicar e reavaliada a cada 1 s durante a busca do item.
- Cirurgia: a pausa do jogador olhando a ficha cede à parada; perigo no compartimento leva a assegurar e retomar; a analgesia passa pelas travas da morfina e entra no mesmo histórico.
- Paciente na bolsa de estase fica sem achados; a pinça espera o choque traumático cair abaixo de 20; queimadura acima de 50 vira aviso de cirurgia.
- **Autocuidado nunca funcionava:** o atendimento de si mesmo ficava parado na aproximação (o "ir até" do jogo com o próprio bot como alvo não termina). Nenhum bot se tratava sozinho; agora o autocuidado pula a aproximação.
- Arrasto: do lado de fora da porta, "ir até o compartimento seguro" terminava na hora sem mover o paciente; agora o médico entra no compartimento do paciente antes.
- Sob o NT, o paciente em parada "acorda" e "desmaia" a cada atualização: o passo de assegurar (traje, arrasto) tolera 3 s de oscilação.
- Guardar item no inventário sem a lista de espaços permitidos sempre falhava (o jogo recusa): a coleta em lote nunca levava nada, e pegar um item com as mãos ocupadas também falhava.
