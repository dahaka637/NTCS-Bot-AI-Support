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
