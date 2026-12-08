# 07 — Roadmap

> Para onde o BotMedic vai, e **por qual ponto de extensão** cada evolução entra ([02 §8](02-arquitetura.md#8-pontos-de-extensão)). Itens futuros não são compromisso de data; a ordem reflete valor e risco.

## v1 — Primeiros socorros (em plano)
Plano detalhado: [plano/2026-12-05-plano-v1.md](plano/2026-12-05-plano-v1.md).

| Fase | Entrega | Tarefas |
|---|---|---|
| 0. Fundação segura | Builds Client/Server, pacote só-servidor, injeção, sonda do NT, modos degradado e restrito, descarregamento | 1–2 |
| 1. Ciclo de vida e arbitragem | Core inicial, posse, sessões com geração, passos como handlers, instância canônica, veto de segurança, trace | 3–7 |
| 2. Fatia de hemorragia | Catálogo tipado, avaliação, doses, seletor, obtenção segura, aplicação com evidência | 8–11 |
| 3. Coordenação | Despacho com permanência e autocuidado | 12 |
| 4. Protocolos da v1 | Ressuscitação (ETR), sangue, fluidos, via aérea, operacional, manutenção, assegurar o paciente | 13–17 |
| 5. Política | Não-médicos, configurações, manutenção só quando ocioso | 18 |
| 6. Endurecimento | Guard total, degradação, vivacidade, desempenho, descarregamento | 19 |
| 7. Polimento | Falas, README, matriz final | 20 |

## v1.x — Melhorias previstas

| Melhoria | Valor | Entrada |
|---|---|---|
| Ajuste fino de pesos e limiares com dados de jogo | Decisões mais naturais | R9 (ADR + 03) |
| Kit pessoal do médico: reabastecer torniquetes, bandagens e O− quando ocioso | Resposta mais rápida, parece "preparado" | novo passo (R5) + política |
| Paciente-bot espera o médico: encontro curto e seguro, nunca em combate ou fuga | Menos perseguição | novo passo (R5) + coordenação |
| Itens adicionais: `autocpr`, `liquidoxygenite`, `mannitol`, `antibiotics` sistêmicos | Cobertura clínica | R1 |
| Levar o paciente estabilizado para a enfermaria ou a maca | Continuidade | novo passo (R5) |
| Overlay visual no singleplayer (`why` na tela) | Depuração e diversão | Diagnostics (E-06) |

## v2 — Expansões maiores

| Expansão | Descrição | Entrada | Pré-requisito |
|---|---|---|---|
| **Cirurgia, fase C** | Transplante de órgão destruído com órgão doador já no submarino e prótese depois da amputação. As fases A e B (reparos, drenos, osteossíntese, implante espinhal, amputação) já existem ([ADR-0018](adr/0018-cirurgia-pelos-bots.md)) | procedimentos novos no pacote `surgery` (E-09) | Pesquisa de compatibilidade de órgão, imunossupressor e próteses no NT |
| **Diagnóstico** | O bot só "sabe" o que examinou (scanner, sinais visíveis) | política de percepção (E-04) | Avaliar o custo do scanner no NT (radiação) |
| **Papéis na equipe** | Dois socorristas no mesmo paciente (ressuscitação + hemorragia) | coordenação (E-05) + ADR | Medir ganho real na v1 |
| **Perfil do jogo base** | Funcionar sem o NT, com a medicina padrão | perfil novo (R4) | — |
| **Perfil do overhaul próprio** | O BotMedic como IA médica do overhaul planejado pelo autor ([`IDEIA-overhaul-medico.md`](../../IDEIA-overhaul-medico.md)) | perfil novo (R4) | Overhaul com estado clínico em afflictions e tratamentos via `ApplyTreatment` |

## Perguntas em aberto
1. Quanto o RCP feito por bots realmente reverte paradas no NT? A ponte LuaCs dos hooks de RCP precisa ser validada no jogo (Task 13).
2. O pacote só-servidor se comporta como esperado na prática? (CEN-14, Task 1.)
3. Os pesos de tier e os limiares de ameaça produzem comportamento natural? Calibrar depois da fatia de hemorragia.
4. Vale um índice global de itens? Só se a medição de desempenho mostrar necessidade (NFR-06).
5. Nome definitivo do mod, licença e autor (`Company` no assembly): decisão do autor antes do primeiro release.
