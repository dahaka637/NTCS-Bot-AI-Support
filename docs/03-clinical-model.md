# 03 — Modelo clínico

> **Normativo.** Fonte única dos valores clínicos do NtcsBotAi: escalas, fórmulas, algoritmo de seleção, evidências e o catálogo de condições e intervenções do perfil Neurotrauma. Código e testes devem bater com este documento; mudanças começam aqui ([05-padroes-de-engenharia.md](05-padroes-de-engenharia.md) §8).
> **Fonte do domínio:** Neurotrauma CS 2.0.15, analisado em [pesquisa/02](pesquisa/02-neurotrauma-cs-primeiros-socorros.md) (com referências de arquivo e linha). Identificadores em `NtIds`.

## 1. Escopo clínico
**Primeiros socorros:** manter vivo e depois operacional. **Cirurgia** ([ADR-0018](adr/0018-cirurgia-pelos-bots.md)): o definitivo do que só a cirurgia resolve (§13). Os pacotes de protocolo são `hemorrhage`, `circulation`, `airway`, `operational`, `maintenance`, `toxicology` e `surgery`.

## 2. Conceitos e escalas

### 2.1 Locais (`BodySite`)
`Head`, `Torso`, `LeftArm`, `RightArm`, `LeftLeg`, `RightLeg` (membros) e `Body` (afflictions sem membro). **Extremidades** = braços e pernas. Mapeamento a partir do jogo: `Limb.type`, com mãos e antebraços → braço e coxas → perna. Sem membro → `Body`.

### 2.2 Leituras
A força de uma affliction num local (`PatientSnapshot.Get`), sem local (`Body`) ou a maior entre locais (`Max`). **Leitura ausente vale 0.** Por isso, condições que dependem de um valor "baixo" precisam exigir a **presença** da leitura (por exemplo, `low_pressure`).

### 2.3 Ameaça
Número de 0 a 1 por achado: **o quão perto da morte ou da incapacitação**. **0 significa ausente**: o `Assessor` descarta. Achados só informativos usam 0,01.

### 2.4 Tiers MARCH e pesos

| Tier | Significado | Peso na pontuação |
|---|---|---|
| M | Hemorragia maciça | 1,6 |
| A | Via aérea | 1,5 |
| R | Respiração | 1,4 |
| C | Circulação | 1,3 |
| D | Disfunção neurológica e segurança | 1,1 |
| O | Operacional (fraturas, luxações, dor, queimaduras) | 1,0 |
| K | Manutenção | 0,6 |
| X | Precisa de cirurgia (informativo) | 0 |

### 2.5 Categorias de triagem e faixas
Categoria do paciente:
- `Immediate`: ameaça máxima ≥ 0,8;
- `Urgent`: ≥ 0,5;
- `Delayed`: algum achado O ou D, ou achado M, A, R ou C com ameaça abaixo de 0,5 (ex.: sangramento leve de membro; sem isso ele nunca seria tratado);
- `Minor`: algum achado K ou X;
- `None`: os demais casos.

Paciente morto, ou suspenso pelo mod (no NT, na bolsa de estase, que congela a progressão e força a parada a cada ciclo), → `None`, sem achados. As **faixas de ameaça** do seletor usam os mesmos cortes: ≥ 0,8 / ≥ 0,5 / < 0,5.

### 2.6 Prognóstico e expectante
Com vários feridos e poucos socorristas, o mais grave nem sempre deve ser o primeiro: quem não sobrevive mesmo atendido agora toma o tempo de quem sobreviveria ([ADR-0016](adr/0016-triagem-por-chance-de-sobrevivencia.md)). O perfil calcula, a cada leitura, um `Prognosis` sem tratamento:

- **Tempo até a morte** (`SecondsToDeath`). No NT, a morte vem do dano neurológico (200), que sobe `hipoxemia/100 + choque traumático/100` por segundo. Com o coração ou a respiração parados, a hipoxemia vai a 100 (+1/s). Tempo = (200 − dano neurológico) ÷ taxa; taxa abaixo de 0,05/s → sem relógio (infinito).
- **Tempo para reverter a causa** (`ReversalSeconds`), a mais demorada presente: parada cardíaca **40 s** (RCP, adrenalina, desfibrilador com 20 a 40% por choque); parada respiratória **10 s** (Ambu); hipoxemia ≥ 50 sem parada **20 s** (sangue, soro).
- **Expectante:** tempo até a morte < tempo para reverter.

O despacho ordena os pacientes (02 §6.5): `Immediate` recuperável → `Urgent` → `Immediate` expectante → `Delayed` → `Minor`. Dentro de cada grupo: maior ameaça, depois menor tempo até a morte. O expectante não é abandonado: recebe o socorrista que sobrar (inclusive um não-médico, se não houver médico livre) e, quando os recuperáveis saem de perigo, o médico.

## 3. Habilidade (probabilidade de sucesso)

| Fórmula | P(sucesso) | Usada por |
|---|---|---|
| `Linear` | clamp(skill/req; 0; 1); `req ≤ 0` → 1 | itens com lógica em C# do mod (no NT, os handlers dos itens) |
| `VanillaXml` | min(1; clamp((skill − req + 100)/100; 0; 1) ÷ 0,5), por causa da rolagem `Rand(0; 0,5) < grau` do jogo base | itens só de XML |
| `None` | 1 | ações sem teste de skill no seletor (adrenalina, sangue, RCP, AED, desfibrilador): as chances de RCP, AED e desfibrilador entram no ETR (§5) |

**`NT_vanillaSkillCheck` desconhecido** (sonda heurística): para `Linear`, usar **min(Linear, VanillaXml)**. Se a sonda informar `true`, usar `VanillaXml`; se `false`, `Linear`. A skill usada é a **médica** do socorrista (a cirúrgica do NT é igual à médica sem o addon NTSP).

## 4. Algoritmo de seleção
`TreatmentSelector.Select(avaliação, médico, itens, histórico, agora, atual, catálogo)`:

1. **Candidatos:** para cada achado, cada intervenção do catálogo que o trata, combinada com cada item possível (mão, inventário com mochilas, mundo) ou sem item, se a intervenção não exige item. O local é o de `TargetSite(achado)`.
   - **Tempo até a mão:** mão 0 s; inventário (inclusive mochilas) 1 s; mundo = distância ÷ 300 + 1 s (corrida ≈ 300 unidades/s, estimativa).
   - `Charges = null` (carga desconhecida) é tratado como suficiente.
   - **Item vazio ou gasto:** `RequiredContent` lista os conteúdos aceitos (Ambu: tanque de oxigênio ou de oxigenita, conforme a intervenção; AED e desfibrilador: bateria comum ou de fulgúrio; spray: antisséptico). Conteúdo gasto (bateria zerada, antisséptico no fim, tanque abaixo de 10%) conta como ausente. Sem conteúdo utilizável (o Ambu do armário, que o NT põe sem tanque; o AED depois do último choque), o candidato usa o conteúdo aceito mais próximo que sirva (pronto e com carga; nunca a bateria zerada, nem a de dentro do próprio aparelho, nem o conteúdo de um item reservado por outra dupla): tempo até a mão = item + conteúdo + **2 s**, e a carga do aparelho passa a ser a do conteúdo (a bateria avulsa informa os choques que daria; sem informação, suficiente). O passo de buscar tira o conteúdo gasto (ou o que não serve à intervenção), põe o novo antes de ir ao paciente, conferindo de novo onde ele está, e troca o conteúdo planejado se outro ficar melhor. Tanque de traje ou máscara (inclusive o do próprio médico) e tanque abaixo de 10% nunca entram.
2. **Filtros rígidos**, nesta ordem. Cada rejeição registra (intervenção, motivo):
   1. `Blocker` da intervenção (contraindicação ou pré-condição), que vê paciente, local, item e socorrista (`BlockerContext`);
   2. `MaxPatientCategory` (categoria do paciente pior que o limite);
   3. `NeedsModProcessing` com o médico em modo restrito;
   4. lockout (`DoseHistory.IsLockedOut`);
   5. backoff: ≥ 2 falhas da mesma intervenção no mesmo local nos últimos 60 s;
   6. **gate de risco:** (1 − P) × `FailureHarm` > **0,05**;
   7. item exigido ausente ou não pronto (`Ready = false`), ou ETR inviável (a função `Etr` devolveu `null`).
3. **Faixas:** só disputam os candidatos da **faixa de ameaça mais alta que tenha pelo menos um candidato viável**.
   - **Foco:** com um achado de condição marcada como foco (`ConditionDef.Focus`; no NT, a parada cardíaca), só entram na disputa as intervenções que tratam esse achado e as de hemorragia maciça imediata (grupo M com ameaça ≥ 0,8). O resto espera a circulação voltar: na parada, o NT zera o oxigênio disponível e a pressão-alvo, então ventilar, transfundir ou dar soro não mudam o desfecho, e cada segundo sem compressão é dano neurológico. Sem o foco, o Ambu (nova dose a cada 2 s) e a transfusão (a cada 3 s) interrompiam a RCP a cada janela de dose.
   - **Coberto:** um achado com uma intervenção que o trata confirmada (`Triggered`) no mesmo local há menos de **15 s**. Do grupo M, conta na faixa mais baixa: cada local recebe o primeiro curativo antes de um segundo no mesmo lugar. De ameaça imediata (≥ 0,8, fora do grupo M), fica na faixa dele e só vai para o fim da fila: cada ameaça imediata recebe a primeira ação antes de outra se repetir (ex.: na fibrilação pós-parada, o choque vem depois de uma ventilação, não depois de várias), mas nunca fica atrás de um achado urgente ou operacional.
   - **Espera curta:** um candidato bloqueado só pelo lockout que se abre em até **3 s**, ou só por uma ferramenta reutilizável em recarga (`Ready = false` com carga; sem bateria não conta), é pontuado como se viável. Se ele for melhor que o escolhido (faixa mais alta, ou a mesma faixa com pontuação acima de 1,25 × a dele) e o escolhido exigir mais de **3 s** até a mão (ou não houver escolhido), a seleção não escolhe nada e sinaliza `Waiting`: o socorrista fica com o paciente e seleciona de novo a cada 0,5 s, por no máximo **5 s** seguidos; depois segue com a melhor opção disponível. Exemplo: ventilar a parada respiratória a cada 2 s em vez de ir ao armário.
4. **Pontuação** dentro da faixa = ameaça × `Benefit` × P ÷ (1 + `SecondsToHand` + `ApplySeconds`) × peso do tier.
   - **Intervenções com ETR** (as que definem `Etr`): pontuação = ameaça ÷ (1 + ETR) × peso do tier. `Benefit` e P já estão dentro do ETR (§5).
   - **Item contaminado** (`Contaminated`) divide a pontuação por 2.
5. **Desempate determinístico:** item não contaminado → menor `SecondsToHand` → menor `ItemEntityId`.
6. **Histerese:** se a escolha atual continua válida, só é trocada se o melhor superar `pontuação atual × 1,25`. **Exceção:** um achado novo numa faixa mais alta preempta sem margem. A escolha atual é a do passo em andamento (ex.: a RCP na reavaliação de 1 s); depois de aplicar uma intervenção, não há escolha atual.
7. **Saída:**
   - o escolhido (ou nenhum);
   - `Ranked`: os candidatos viáveis da faixa vencedora, em ordem de pontuação;
   - as rejeições;
   - `Escalation` (texto, quando houver `needs_surgery` ou achado que só a cirurgia trata, §10).

8. **Revalidação** (`StillViable`): imediatamente antes de aplicar, com uma leitura nova do paciente, a escolha precisa continuar viável (mesma intervenção, local e item, passando por todos os filtros) e sem preparo pendente (o Ambu que perdeu o tanque volta para a busca). Durante a busca de um item, a seleção roda de novo a cada **1 s** com a escolha atual (histerese): ameaça de faixa mais alta, opção bem melhor ou escolha que deixou de valer trocam a busca e liberam as reservas. Sem isto, o médico aplicava gesso depois de o paciente parar, ou uma agulha num pneumotórax que outro já tinha resolvido.

## 5. Ressuscitação
**ETR** (tempo esperado até a reversão) = tempo esperado até o **retorno da circulação**, ou seja, sem parada **e** sem fibrilação. Cada intervenção de ressuscitação define a sua função `Etr` no pacote `circulation`: a mecânica é do NT, e o Core só usa o número. **t** = tempo até a mão do item (§4). **AED alcançável** = AED presente entre os itens, pronto (`Ready`) e com carga (`Charges ≠ 0`).

| Intervenção | Na parada (`cardiac_arrest`) | Na fibrilação (`fibrillation`, `increased_heart_rate`) |
|---|---|---|
| `aed` | t + 1 + 3,2 + (1/P − 1) × 5, com P = clamp(skill/200; 0,2; 0,4) | t + 1 + 3,2 (zera a fibrilação de forma determinística) |
| `adrenaline` → `aed` | t_adr + 1 + t_AED + 1 + 3,2. É determinístico: a adrenalina converte a parada em fibrilação 20, e o AED a zera | — |
| `adrenaline` sem AED alcançável | t_adr + 1 + 20 ÷ f (o RCP termina a fibrilação); com o RCP bloqueado, t_adr + 1 + 120 (último recurso) | — |
| `defibrillator` | t + 1 + 2 + (1/Pₐ − 1) × 5, com Pₐ = (skill/100)⁴ | t + 1 + 2 + (1/P_f − 1) × 5, com P_f = (skill/100)² |
| `cpr` | (`cardiacarrest` − 5) ÷ (2 × f) + 20 ÷ f | `fibrillation` ÷ f |

- **Cooldown e atraso:** o choque faz efeito 3,2 s (AED) ou 2 s (desfibrilador) depois. O cooldown de 5 s começa junto, por isso as repetições são a cada 5 s.
- **Chance zero:** com P = 0 (por exemplo, desfibrilador com skill 0), o ETR é inviável.
- **f**, a fração do tempo com `cpr_buff` ativo, = 1 − (1 − P_bomba)⁴, com P_bomba = clamp((0,007 × skill)²; 0,05; 0,5).
  - De onde vem: uma bomba por segundo; cada sucesso enche o `cpr_buff` (teto 2), que decai 0,5/s, ou seja, dura 4 s. Enquanto ele está ativo, a parada cai 2/s e a fibrilação, 1/s.
  - Abaixo de 5, a parada vira fibrilação 20 (daí o termo 20 ÷ f).
  - Exemplos com parada 100: skill 60 → f ≈ 0,54 → ≈ 125 s; skill 100 → f ≈ 0,93 → ≈ 72 s.
  - Consequência: um AED alcançável costuma vencer o RCP, e **o socorrista sozinho vai buscá-lo** em vez de fazer RCP indefinidamente.
- **Carga do AED:** choques = ⌈condição da bateria ÷ gasto⌉, com gasto 10 se a bateria for de fulgúrio e 20 nas demais (o NT aceita qualquer carga positiva antes de descontar).
  - **Na parada:** se 1 − (1 − P)^choques < 0,5 e houver uma adrenalina **utilizável agora** entre os itens (`afadrenaline` ≤ 30 e fora da janela de nova dose), o ETR do AED sozinho é **inviável**, e o caminho adrenalina → AED vence. Com a adrenalina ainda agindo ou em janela, o AED continua candidato. Na fibrilação o choque é determinístico, e a regra não se aplica.
  - Zero choques → inviável, salvo com uma bateria à mão: o item vazio é preparado (§4).
  - Carga desconhecida (`null`) → sem regra de carga.
- **Continuidade pós-parada:** por 60 s depois da última parada observada, a fibrilação tem ameaça **0,9**. Isso garante a sequência com o AED.
- **RCP:** na parada, nunca é bloqueado pela consciência: o NT a tira em segundos, e largar o paciente nesse intervalo deixava o médico parado ao lado. Fora da parada (fibrilação), bloqueado só com o paciente acordado e sem incapacitação nos últimos **5 s** (`Vitals.RecentlyIncapacitated`): a consciência oscila, e o RCP do jogo só age em quem está incapacitado. A física simplificada do socorrista não bloqueia mais: o RCP liga a física completa dele ([ADR-0017](adr/0017-assegurar-desacordado.md)). Cada bomba é um marco, e o sucesso conta como `Triggered`. Com skill < 50, o RCP do jogo machuca o tórax, mas ainda é melhor que nada quando não há opção mais rápida.
- **Hemorragia maciça × parada:** só a imediata entra no foco, e a pontuação decide. Um torniquete já na mão vence; um torniquete distante perde para o AED na mão; um sangramento pequeno espera.

## 6. Evidência de execução

| Intervenção | Sinal de execução (`Triggered`) | Sinal de falha (`ExecutionFailed`) |
|---|---|---|
| `tourniquet` | `tourniqueted` ≥ 1 no membro | `blunttrauma` +5 no membro **e** item não consumido |
| `bandage`, `plastiseal`, `fracture_bandage`, `head_bandage`, `torso_bandage`, `rebandage` | `bandaged` +10 no local | — |
| `suture` | `suturedw` presente no membro | `internaldamage` +5 |
| `antibiotic_glue` | item consumido | — |
| `gypsum` | `plastercast` ≥ 90 | item consumido sem `plastercast` |
| `needle` | `needlec` ≥ 90 | `organdamage` +8 |
| `adrenaline` | `afadrenaline` subiu | — |
| `aed`, `defibrillator` | **qualquer** queda de bateria (a última carga pode ser parcial) | — |
| `cpr` | hook de sucesso do RCP | — (falhas de bomba são só marcos) |
| `transfusion` | `bloodloss` caiu ≥ 15 ou item consumido | — |
| `saline` / `ringer` | `afsaline` / `afringerssolution` subindo (a entrega continua) | — |
| `naloxone` | `opiateoverdose` caindo | — |
| `bvm_oxygen` / `bvm_oxygenite` | `oxygenlow` caiu ≥ 30 / `respiratoryarrest` caiu | — |
| `wrench_analgesic` / `wrench_cold` | `dislocation` = 0 | `fracturedextremity` +1 |
| `morphine` | `analgesia` subindo | — |
| `ointment` / `ointment_infection` | `ointmented` subiu | — |
| `tweezers` | `foreignbody` caiu | `internaldamage` +5; choque traumático ≥ 20 (cada extração soma 5; acima de 30, parada respiratória) |
| `remove_tourniquet` | `tourniqueted` = 0 | `bleeding` +10 no membro |

**Limite de execução:** max(4 s; 2 × intervalo do NT). Sem sinal até lá → `Uncertain`.

## 7. Catálogo de condições

| ID | Pacote | Tier | Locais | Ameaça (presença → valor) |
|---|---|---|---|---|
| `arterial_bleed` | hemorrhage | M | extremidades | `arterialcut` > 0 e `tourniqueted` < 1 → **0,95** |
| `limb_bleeding` | hemorrhage | M | todos os membros | `bleeding` ≥ 2 → clamp(bleeding/60; 0,1; 0,8) |
| `cardiac_arrest` | circulation | C | Body | `cardiacarrest` > 0,1 → **1,0** |
| `fibrillation` | circulation | C | Body | `fibrillation` ≥ 1 → **0,9** se houve parada nos últimos 60 s; senão clamp(fibrillation/40; 0,3; 0,8) |
| `increased_heart_rate` | circulation | C | Body | `increasedheartrate` ≥ 50 → clamp(valor/100 × 0,6; 0,3; 0,6) |
| `blood_loss` | circulation | C | Body | `bloodloss` ≥ 45 → 0,9; ≥ 30 → 0,6; ≥ 15 → 0,3 |
| `low_pressure` | circulation | C | Body | leitura de `bloodpressure` **presente** e < 70 → 0,5 (com perda de sangue alta, a transfusão vem antes pela faixa; sem sangue compatível, o soro segura a pressão) |
| `respiratory_arrest` | airway | A | Body | `respiratoryarrest` > 0,1 → **0,95** |
| `pneumothorax` | airway | R | Body | `pneumothorax` ≥ 10 → clamp(valor/40; 0,3; 0,9) |
| `tamponade` | airway | C | Body | `tamponade` ≥ 10 → clamp(valor/40; 0,3; 0,9) |
| `unsafe_unconscious` | airway | D | Body | incapacitado (com a tolerância de 5 s) **e** compartimento perigoso para quem está deitado (o critério de assegurar) ou traje sem ar → **0,85**. Sem intervenção: quem resolve é o passo de assegurar. Sem ele, o desacordado afogando nunca entrava no despacho |
| `fractured_extremity` | operational | O | extremidades | `fracturedextremity` ≥ 1 e `plastercast` = 0 → perna 0,5; braço 0,35 |
| `dislocation` | operational | O | extremidades | `dislocation` ≥ 1 → 0,4 |
| `neck_fracture` | operational | D | Head | `fracturedneck` ≥ 1 e cabeça sem `bandaged` → 0,6 |
| `rib_fracture` | operational | O | Torso | `fracturedribs` ≥ 1 e torso sem `bandaged` → 0,35 |
| `severe_pain` | operational | O | Body (máx.) | `severepain` > 0 e `analgesia` < 1 → 0,3 |
| `burn` | operational | O | membros | `burn` entre 1 e 50 → 0,3 |
| `foreign_body` | operational | O | membros | `foreignbody` ≥ 8 e (`gunshotwound` ≥ 1 ou `explosiondamage` ≥ 1) → 0,2 |
| `dirty_bandage` | maintenance | K | membros | `bandageddirty` ≥ 10 e `bleeding` ≤ 5 → 0,2 |
| `tourniquet_after_repair` | maintenance | K | extremidades | `tourniqueted` ≥ 1 e `arterialcut` = 0 → 0,4 |
| `infected_wound` | maintenance | K | membros | `infectedwound` ≥ 20 → 0,2 |
| `needs_surgery` | maintenance | X | Body | `gangrene` ≥ 15 ou `burn` > 50 → **0,01** (informativo: a pomada só age até 50 e o NT pede cirurgia; os demais gatilhos viraram achados cirúrgicos, §13.1) |
| `husk_infection` | toxicology | C | Body | `huskinfection` ≥ 80 → 0,85; ≥ 50 → 0,6; ≥ 5 → 0,3 |
| `cyanide_poisoning`, `sufforin_poisoning`, `morbusine_poisoning` | toxicology | C | Body | veneno ≥ 50 → 0,9; ≥ 5 → 0,6 (o NT faz esses venenos pararem a respiração e o coração) |
| `deliriumine_poisoning` | toxicology | C | Body | `deliriuminepoisoning` ≥ 50 → 0,6; ≥ 5 → 0,4 |
| `radiation_sickness` | toxicology | O | Body | `radiationsickness` ≥ 100 → 0,6; ≥ 25 → 0,3 |
| `sepsis` | toxicology | C | Body | `sepsis` ≥ 40 → 0,6; ≥ 10 → 0,4 (cresce sozinha e leva a gangrena, dano neurológico e de órgãos) |

## 8. Catálogo de intervenções
Colunas:
- **Hab.:** fórmula e requisito (§3).
- **B/D:** `Benefit` / `FailureHarm`.
- **Tempos:** aplicar / entrega / nova dose, em segundos.
- **NT:** `NeedsModProcessing`.
- **Cat.:** `MaxPatientCategory`.

| ID | Trata | Itens (ordem de preferência) | Hab. | B/D | Tempos | NT | Cat. | Bloqueios |
|---|---|---|---|---|---|---|---|---|
| `tourniquet` | arterial_bleed | `tourniquet` | Linear 30 | 0,95 / 0,1 | 2 / 0 / 0 | não | — | local não é extremidade; `tourniqueted` ≥ 1 |
| `plastiseal` | limb_bleeding | `antibleeding2` | Linear 22 | 0,6 / 0,05 | 2 / 0 / 6 | não | — | — |
| `bandage` | limb_bleeding | `antibleeding1` | Linear 10 | 0,45 / 0,05 | 2 / 0 / 6 | não | — | — |
| `suture` | limb_bleeding | `suture` | Linear 30 | 0,7 / 0,2 | 3 / 0 / 6 | não | — | sem ferida aberta no membro (`gunshotwound`, `lacerations`, `bitewounds`, `explosiondamage` ≤ 0,1) |
| `antibiotic_glue` | limb_bleeding | `antibleeding3` | VanillaXml 55 | 0,75 / **0,9** | 2 / 0 / 6 | não | — | — (o gate de risco cobre o infarto na falha) |
| `adrenaline` | cardiac_arrest | `adrenaline` | None | 1,0 / 0 | 1 / 0 / 60 | não | — | `afadrenaline` > 30 |
| `aed` | cardiac_arrest, fibrillation, increased_heart_rate | `aed` | None (chance no ETR) | 1,0 / 0 | 1 / 0 / 0 | não | — | AED sem carga ou em cooldown (`Condition` = 0) |
| `defibrillator` | cardiac_arrest, fibrillation | `defibrillator` | None (chance no ETR) | 1,0 / 0 | 1 / 0 / 0 | não | — | sem carga ou em cooldown |
| `cpr` | cardiac_arrest, fibrillation | — | None (chance no ETR) | 1,0 / 0 | contínuo | não | — | paciente consciente (o socorrista recebe física completa) |
| `transfusion` | blood_loss | `antibloodloss2`, `bloodpacko_positive`, `bloodpacka_negative`, `bloodpacka_positive`, `bloodpackb_negative`, `bloodpackb_positive`, `bloodpackab_negative`, `bloodpackab_positive` | None | 0,7 / 0 | 2 / 0 / 3 | não | — | pacote incompatível (§9); tipo desconhecido e pacote ≠ O− |
| `saline` | low_pressure | `antibloodloss1` | Linear 10 | 0,4 / 0 | 2 / 10 / 15 | **sim** | — | `acidosis` > 20 |
| `ringer` | low_pressure | `ringerssolution` | Linear 20 | 0,4 / 0 | 2 / 10 / 15 | **sim** | — | `alkalosis` > 20 |
| `naloxone` | respiratory_arrest | `antinarc` | VanillaXml 39 | 0,8 / 0,6 | 2 / 30 / 40 | **sim** | — | `opiateoverdose` ≤ 30 |
| `bvm_oxygen` | respiratory_arrest | `bvm` com `oxygentank` contido | None | 0,6 / 0 | 1 / 0 / 2 | não | — | sem tanque de oxigênio dentro |
| `bvm_oxygenite` | respiratory_arrest | `bvm` com `oxygenitetank` contido | None | 0,95 / 0 | 1 / 0 / 2 | não | — | sem tanque de oxigenita dentro |
| `needle` | pneumothorax, tamponade | `needle` | Linear 20 | 0,7 / 0,3 | 2 / 0 / 0 | não | — | sempre no **Torso**; sem `pneumothorax` ≥ 5 e sem `tamponade` ≥ 5 ("nunca preventiva"); `needlec` > 20 |
| `fracture_bandage` | fractured_extremity | `antibleeding1`, `antibleeding2` | Linear 10 | 0,3 / 0,05 | 2 / 0 / 6 | não | — | já tem `bandaged` ≥ 0,1 sem `bandageddirty` |
| `gypsum` | fractured_extremity | `gypsum` | Linear 40 | 0,9 / 0,15 | 3 / 0 / 0 | não | — | sem bandagem limpa ("precisa de bandagem limpa"); `plastercast` > 0 |
| `wrench_analgesic` | dislocation | `wrench`, `heavywrench`, `wrenchhardened`, `repairpack` | Linear 30 | 0,9 / 0,5 | 2 / 0 / 0 | não | — | `analgesia` < 0,5 e `afadrenaline` < 0,5 |
| `wrench_cold` | dislocation | idem | Linear 60 | 0,9 / 0,5 | 2 / 0 / 0 | não | — | — |
| `head_bandage` | neck_fracture | `antibleeding1`, `antibleeding2` | Linear 10 | 0,8 / 0,05 | 2 / 0 / 6 | não | — | alvo **Head** |
| `torso_bandage` | rib_fracture | `antibleeding1`, `antibleeding2` | Linear 10 | 0,8 / 0,05 | 2 / 0 / 6 | não | — | alvo **Torso** |
| `morphine` | severe_pain, dislocation (a analgesia libera `wrench_analgesic`; aplicada no corpo) | `antidama1` | VanillaXml 50 | 0,7 / 0,2 | 2 / 20 / 60 | **sim** | — | `opiateoverdose` > 20; `analgesia` > 40 |
| `ointment` | burn | `ointment` | Linear 10 | 0,6 / 0 | 2 / 0 / 10 | não | — | — |
| `tweezers` | foreign_body | `tweezers` | Linear 30 | 0,6 / 0,3 | 3 / 0 / 10 | não | **Delayed** | sem ferida aberta (`gunshotwound`/`explosiondamage` ≥ 1) |
| `rebandage` | dirty_bandage | `antibleeding1`, `antibleeding2` | Linear 10 | 0,8 / 0,05 | 2 / 0 / 6 | não | — | — (a bandagem nova remove a suja) |
| `remove_tourniquet` | tourniquet_after_repair | `traumashears` | Linear 10 | 0,9 / 0,1 | 2 / 0 / 0 | não | — | `plastercast` > 0 no membro ("a tesoura removeria o gesso") |
| `ointment_infection` | infected_wound | `ointment`, `antisepticspray` (com `antiseptic` dentro) | Linear 10 | 0,7 / 0 | 2 / 0 / 10 | não | — | — |
| `calyxanide` | husk_infection | `calyxanide` | XML 22 | 0,9 / 0,1 | 2 / 0 / 30 | não | — | — (só existe com a infecção: sem ela, a calyxanida lesa órgãos) |
| `cyanide_antidote`, `sufforin_antidote`, `morbusine_antidote`, `deliriumine_antidote` | o veneno correspondente | o antídoto do jogo base | XML 26 / 24 / 20 / 25 | 0,9 / 0 | 2 / 0 / 15 | não | — | — (sucesso e falha reduzem igual) |
| `antirad` | radiation_sickness | `antirad` | XML 35 | 0,9 / 0,05 | 2 / 0 / 30 | não | — | — |
| `antibiotics` | sepsis | `antibiotics` (sistêmico do NT, 8–12 por armário médico) | XML 25 | 0,8 / 0 | 2 / 10 / 60 | sim | — | `afantibiotics` > 10 (a dose anterior age e lesa rim e fígado) |

**Notas:**
- **Ordem de preferência dos itens:** é a ordem da lista; em empate de pontuação vale o desempate do §4. As bandagens existem em vários tipos; cada tipo é um item da lista.
- **Depois da `remove_tourniquet`:** a tesoura retira as bandagens do membro. O gesso nunca é retirado, porque a intervenção é bloqueada quando há gesso. Se o sangramento voltar, `limb_bleeding` reaparece e leva a `bandage`/`plastiseal`.
- **Intervenções sem item** (`cpr`) não reservam nada.
- **Conteúdo exigido por item** (`RequiredContent`, item → conteúdo; validado como os demais IDs, e só o item afetado sai se o conteúdo não existir): `bvm` → `oxygentank` (em `bvm_oxygen`) ou `oxygenitetank` (em `bvm_oxygenite`); `antisepticspray` → `antiseptic` (em `ointment_infection`).
- **Item reutilizável** (`ReusableItem`: não se gasta no uso): `wrench_analgesic`, `wrench_cold`, `aed`, `defibrillator`, `bvm_oxygen`, `bvm_oxygenite`, `remove_tourniquet`, `tweezers`. Na coleta em lote, o socorrista leva no máximo uma unidade desses itens.
- **Dependem do handler do perfil** (`UsesProfileHandler`; desativadas quando o NT fica "sem resposta"): todas, **exceto** `antibiotic_glue`, `naloxone`, `bvm_oxygen`, `bvm_oxygenite`, `morphine` (efeito só de XML) e `cpr` (mecânica do jogo).

## 9. Sangue
- **Tipo do paciente:** affliction oculta `o_negative` … `ab_positive`, lida diretamente. **Nunca** chamar a função do NT que atribui tipo como efeito colateral.
- **Tipo do pacote:** `antibloodloss2` = O−; os demais pelo sufixo do identificador. O mapeamento de IDs fica no perfil (`IMedicalProfile.BloodGroupOfItem`/`BloodGroupOfAffliction`); o Core só conhece a regra de compatibilidade.
- **Compatível** = todo antígeno do doador (A, B, Rh) existe no receptor. O− doa para todos.
- **Tipo desconhecido** → **só O−**.
- **Contaminação:** as tags `sepsis`, `acid:N` e `alkal:N` (reconhecidas pelo perfil) marcam o item como `Contaminated`, o que divide a pontuação por 2; em empate, vence o pacote limpo (§4).
- Cada transfusão devolve uma `emptybloodpack` ao socorrista; o `ReleaseStep` a guarda.

## 10. Escalonamento ("precisa de cirurgia")
O aviso sai quando há achado que só a cirurgia trata (§13.1) ou o informativo `needs_surgery` (grupo X: `gangrene` ≥ 15, abaixo da amputação), e **este bot não vai operar** (não pode, falta material, ou há jogador médico capaz). O bot fala **uma vez a cada 120 s por paciente** e continua estabilizando (transfusão, por exemplo).

## 11. Riscos de falha conhecidos (resumo)

| Situação | Consequência no NT | Tratamento no NtcsBotAi |
|---|---|---|
| Cola antibiótica falha com sangramento | 50% de infarto | `FailureHarm` 0,9 + gate de risco |
| Chave inglesa falha | Fratura +1 | `FailureHarm` 0,5; requisito 30 só com analgesia ou adrenalina |
| Gesso falha | Item consumido | `FailureHarm` 0,15 |
| Naloxona falha | 50% de coma | `FailureHarm` 0,6 (na prática, a fórmula do XML quase não falha) |
| Agulha sem pneumotórax/tamponamento | **Cria** pneumotórax | Bloqueio "nunca preventiva" |
| Torniquete na cabeça / no torso | Estrangulamento / desperdício | Bloqueio "só extremidade" |
| Sangue incompatível | Choque transfusional ~94 | Bloqueio de compatibilidade |
| Item em cadáver | Item consumido | Achados zerados em paciente morto + revalidação no `ApplyStep` |
| Reler logo depois de medicar | Dose dupla | Exposição pendente + lockout + `Uncertain` conservador |

## 12. Fora do escopo clínico da v1
Transplante de órgão e prótese (fase C da cirurgia), balão e stent da aorta, `stasisbag`, `streptokinase` (infarto), `liquidoxygenite`, `mannitol`, `autocpr`, `alienblood`/`deusizine`, doação de sangue, queimadura ácida (`acidburn`, sem item que a trate no NT), dano crônico de órgão, convulsão e coma (sem item: trata-se a causa) e vícios. Os motivos e o caminho de entrada estão no [roadmap](07-roadmap.md).

## 13. Cirurgia
Pacote `surgery` ([ADR-0018](adr/0018-cirurgia-pelos-bots.md); fatos do NT na [pesquisa/04](pesquisa/04-neurotrauma-cirurgia.md)). As afecções do corpo inteiro (aorta, carótida, sangramento interno, fraturas de crânio, pescoço e costelas, medula, AVC, pneumotórax) são lidas pelo máximo e operadas no **membro indicador** do NT: os implantes só curam a fratura do corpo nesse membro. "Presente" é força ≥ 1, o mínimo que a sutura e o dreno do NT curam.

### 13.1 Achados cirúrgicos

| ID | Tier | Locais | Ameaça |
|---|---|---|---|
| `aortic_rupture` | C | Torso | `aorticrupture` presente → **0,95** |
| `carotid_cut` | M | Head | `carotidarterialcut` presente → **0,95** |
| `internal_bleeding` | C | Torso | `internalbleeding` ≥ 40 → 0,85; ≥ 20 → 0,6 |
| `vascular_repair` | M | extremidades | `arterialcut` presente com `tourniqueted` ≥ 1 no membro → 0,6 (sem reparo, o membro necrosa) |
| `stroke_surgical` | D | Head | `stroke` presente → 0,6 |
| `skull_fracture` | D | Head | `fracturedskull` presente → 0,5 |
| `spinal_injury` | D | Head | `spinalcordinjury` presente → 0,4 |
| `necrosis` | O | extremidades | `gangrene` ≥ 50 → 0,4 |
| `neck_fracture_surgical` | D | Head | `fracturedneck` presente → 0,3 |
| `drainage_needed` | R | Torso | `needlec` > 20 e (`pneumothorax` ou `tamponade` presente) → 0,3 |
| `rib_fracture_surgical` | O | Torso | `fracturedribs` presente → 0,25 |
| `open_incision` | M | membros | etapa cirúrgica aberta sem procedimento indicado no local → **0,85** |

A fratura de membro usa o achado `fractured_extremity` (§7): a osteossíntese é a alternativa quando o gesso não sai.

### 13.2 Procedimentos
"Abrir" = bisturi (`surgeryincision` ≥ 1) → pinça (exige incisão ≥ 99) → afastadores (exigem pinça ≥ 99). As etapas amadurecem sozinhas (incisão +30/s, pinça +20/s, pele afastada +10/s, osso perfurado +15/s); o osso serrado não.

| ID | Trata | Local | Sequência | Salva a vida | Carga de choque |
|---|---|---|---|---|---|
| `repair_artery` | `vascular_repair` | membro | abrir → sutura (com a pele afastada ≥ 99: repara e tira o torniquete) | sim | 20 |
| `repair_carotid` | `carotid_cut` | Head | abrir → sutura | sim | 20 |
| `repair_aorta` | `aortic_rupture` | Torso | abrir → sutura (via aberta) | sim | 20 |
| `repair_internal_bleeding` | `internal_bleeding` | Torso | abrir → sutura | sim | 20 |
| `repair_stroke` | `stroke_surgical` | Head | abrir → sutura | não | 20 |
| `drain_chest` | `drainage_needed` | Torso | abrir → dreno → sutura | não | 26 |
| `spinal_implant` | `spinal_injury` | Head | abrir → implante espinhal → sutura | não | 26 |
| `osteosynthesis` | `fractured_extremity`, `skull_fracture`, `neck_fracture_surgical`, `rib_fracture_surgical` | o do achado | abrir → broca (até osso perfurado ≥ 99) → implantes → sutura | não | 40 |
| `amputation` | `necrosis` | extremidade | abrir → serra (repete até osso serrado 100) → sutura, que amputa; **irreversível** | não | 40 |
| `close_incision` | `open_incision` | o aberto | sutura | sim | 0 |

**Etapas** (habilidade = medicina, fórmula linear do NT; o dano da falha entra no filtro de risco, §3):

| Etapa | Ferramenta | Requisito | Dano da falha | Choque previsto |
|---|---|---|---|---|
| `incise` | `advscalpel` (kit) | 30 | 0,3 (sangramento +15, lacerações +10) | — |
| `clamp` | `advhemostat` (kit) | — | 0 | — |
| `retract` | `advretractors` (kit) | 30 | 0,2 (dano interno +10) | 10 s |
| `drill` | `surgicaldrill` (kit) | 45 | 0,3 (queimadura +12, dano interno +10) | 7 s |
| `saw` | `surgerysaw` (kit; nunca no tronco) | 50 | 0,3 (sangramento +15, dano interno +6, lacerações +4) | 10 s |
| `implant` | `osteosynthesisimplants` | 45 | 0,15 | 3 s |
| `spinal_implant` | `spinalimplant` | 45 | 0,15 | 3 s |
| `drain` | `drainage` | — | 0 | 3 s |
| `suture` | `suture` | 30 | 0,2 (dano interno +6) | — |

**Carga de choque** = 2/s × soma dos segundos previstos: o tempo em que o paciente acordado, sem anestesia segura, fica com a pele afastada ou o osso aberto (o NT soma de 1,5 a 2 de choque por segundo; acima de 30 vem a parada respiratória, acima de 40 a cardíaca).

### 13.3 Quando operar
- O que **salva a vida** (e fechar um paciente aberto) começa se os primeiros socorros não tiverem achado de ameaça igual ou maior; no empate, os primeiros socorros vão antes. O **restaurador** só com o paciente estável: categoria abaixo de `Immediate` e sem primeiros socorros na mesma faixa ou acima. Nunca com os primeiros socorros prestes a agir (espera curta).
- Local já aberto e não é hora de seguir (ex.: restaurador com o paciente instável), ou quem chegou não pode seguir: **fecha** (sutura), se for médico com mandato completo e tiver a sutura. Nunca fica aberto esperando.
- No meio da cirurgia, só primeiros socorros de ameaça imediata (≥ 0,8) a interrompem; o paciente continua com o cirurgião. Com um jogador olhando o paciente, o cirurgião pausa ao lado sem perder a posse; com o choque acima de 35, fecha mesmo assim.
- Paciente jogador só é operado desacordado.

### 13.4 Anestesia
O NT só deixa operar com `analgesia` ≥ 1 ou `unconsciousness` ≥ 0,1, e a anestesia ≥ 15 (`safesurgery`) anula o choque das etapas. Sutura e dreno não pedem isso: fechar nunca espera anestesia. Antes de cada outra etapa:

| Paciente | Faz |
|---|---|
| Inconsciente, ou com anestesia ≥ 15, e operável | opera |
| Acordado, procedimento curto (carga < 25), com analgesia | opera |
| **Local já aberto** e não pronto | morfina, se resolver (curto, ou desacordado); senão **fecha** (esperar o propofol deixaria o choque subir) |
| Anestesia subindo (entre 0 e 15) | espera ao lado, sem perder a posse (o propofol leva ~47 s) |
| Sem analgesia, curto ou inconsciente | morfina (`antidama1`) |
| Longo e acordado | propofol, e espera a anestesia chegar a 15 |
| Longo, acordado e sem propofol | não abre ("precisamos de propofol") |

Choque traumático > 35 durante a cirurgia → fecha e encerra.

### 13.5 Fechar e encerrar
- Cada ação é conferida no paciente: o plano saiu da etapa, ou a etapa repetida avançou. Duas ações sem efeito na mesma etapa → fecha.
- Falta de material ou de anestesia no meio → fecha. Sem sutura para fechar, ou duas suturas sem efeito → encerra; o local aberto vira `open_incision` para o próximo.
- Fechou com a indicação ainda presente (ex.: aorta no modo difícil do NT, que a sutura não cura) → o procedimento não recomeça naquele paciente nesta rodada. Os demais encerramentos sem concluir o bloqueiam por 120 s.

### 13.6 Interrupções e drogas compartilhadas
- **Jogador olhando a ficha:** a pausa ao lado cede ao choque traumático crítico e a qualquer ameaça imediata que os primeiros socorros tratam (ex.: parada): o cirurgião sai para os primeiros socorros e volta.
- **Perigo no compartimento** (fogo, água, pressão, traje sem ar), pelo mesmo critério do passo de buscar: o cirurgião sai para assegurar o paciente e retoma pelo estado dele; a trava continua.
- **Droga recém-dada** (até 5 s): a anestesia espera o efeito, sem nova dose nem troca de droga.
- **Analgesia da cirurgia** (`DrugGuard`): a mesma droga dos primeiros socorros passa pelas travas da intervenção que a usa (overdose > 20 e analgesia > 40 na morfina, janela de 60 s, entrega pendente) e é registrada no mesmo histórico. O propofol, que os primeiros socorros não usam, não tem trava compartilhada.
