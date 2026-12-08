# Registros de decisão de arquitetura (ADR)

Cada ADR registra **uma** decisão: contexto, decisão, alternativas e consequências. ADRs aceitos não são reescritos. Uma decisão nova que substitui outra ganha um ADR novo, e o antigo passa a "Substituído por ADR-XXXX". O raciocínio completo do debate que originou estas decisões está em [../historico/2026-12-05-design-v2.1-e-debate.md](../historico/2026-12-05-design-v2.1-e-debate.md) (§13).

| ADR | Decisão | Status |
|---|---|---|
| [0001](0001-plugin-oficial-addon-separado.md) | Plugin oficial em C#, addon separado do Neurotrauma, sem LuaCs/Harmony | Aceita |
| [0002](0002-entrada-pela-factory-rescue.md) | Entrada pela factory da ordem `rescue`, com subclasse de `AIObjectiveRescueAll` | Aceita |
| [0003](0003-fatos-compartilhados-execucao-local.md) | Fatos compartilhados num coordenador; execução com autoridade local | Aceita |
| [0004](0004-nucleo-puro-e-modulos.md) | Núcleo puro e módulos com fronteiras verificadas; uma DLL por lado | Aceita |
| [0005](0005-protocolos-tipados-por-perfil.md) | Protocolos em C# tipado, organizados em pacotes por perfil médico | Aceita |
| [0006](0006-contrato-de-ciclo-de-vida.md) | Posse por atribuição, gerações, mandatos com marcos, teto e penalidade no despacho; descarregamento mínimo | Aceita |
| [0007](0007-tentativas-tres-eixos.md) | Tentativas com três eixos e evidência por marcador | Aceita |
| [0008](0008-faixas-de-ameaca-e-etr.md) | Seleção por faixas de ameaça + pontuação; ressuscitação por ETR | Aceita |
| [0009](0009-prioridade-unica-e-seguranca.md) | Política única de prioridade; instância canônica; veto de segurança | Aceita |
| [0010](0010-pacote-so-servidor.md) | Pacote só-servidor no multiplayer; build Client só para singleplayer | Aceita |
| [0011](0011-sonda-do-nt-e-modo-restrito.md) | Sonda só-leitura do NT por reflexão; modos heurístico/restrito; vivacidade | Aceita |
| [0012](0012-runner-de-testes-proprio.md) | Runner de testes próprio, sem pacotes | Aceita |
| [0013](0013-passos-como-handlers.md) | Passos de execução como handlers plugáveis | Aceita |
| [0014](0014-medico-substituto.md) | Médico substituto quando a equipe fica sem médico | Aceita |
| [0015](0015-medico-primeiro.md) | Médico primeiro; dono que trabalha não troca; uma viagem leva vários itens | Aceita |
| [0016](0016-triagem-por-chance-de-sobrevivencia.md) | Triagem por chance de sobrevivência (expectante) | Aceita |
| [0017](0017-assegurar-desacordado.md) | Assegurar o paciente desacordado: local seco, física completa e equipamento | Aceita |
| [0018](0018-cirurgia-pelos-bots.md) | Cirurgia pelos bots | Aceita |
| [0019](0019-itens-de-corpos.md) | Itens do corpo de um morto | Aceita |
| [0020](0020-ressuscitacao-continua-e-emergencia.md) | Ressuscitação contínua e nenhum paciente esquecido | Aceita |

## Modelo
```
# ADR-XXXX — Título
- **Status:** Proposta | Aceita (data) | Substituída por ADR-YYYY
- **Contexto:** o problema e as forças em jogo.
- **Decisão:** o que foi decidido, de forma verificável.
- **Alternativas consideradas:** e por que perderam.
- **Consequências:** ganhos (+) e custos (−).
- **Referências:** documentos, pesquisa, rodada do debate.
```
