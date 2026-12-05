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
