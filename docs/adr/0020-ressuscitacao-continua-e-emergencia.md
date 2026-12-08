# ADR-0020 — Ressuscitação contínua e nenhum paciente esquecido
- **Status:** Aceita (2026-12-08). Revê, na ADR-0018, a intocabilidade pela ordem Aguardar.
- **Contexto (relatos do usuário e revisão):**
  - O médico começava a massagem cardíaca, largava, voltava, em ciclo.
  - Uma paciente em parada cardiorrespiratória ficou no chão com a médica parada ao lado.
  - Causas achadas no código:
    1. A pontuação da RCP vem do ETR (~0,008 numa parada); o Ambu, a transfusão e afins pontuam 0,03–0,6 e venciam a cada janela de dose. A reavaliação também não passava a escolha atual, e a histerese nunca agia.
    2. O bloqueio "paciente consciente" da RCP lia a consciência do instante, que oscila na fibrilação.
    3. O NT põe o Ambu vazio no armário, e o bot nunca punha o tanque: a parada respiratória ficava sem nenhuma opção.
    4. O desacordado afogando, sem outro achado, nunca entrava no despacho.
    5. A ordem Aguardar deixava o paciente intocável mesmo desacordado e morrendo.
    6. A marca "nada acionável" de um médico sem o item excluía o médico que o carregava.
- **Decisão:**
  - **Foco na parada** (03 §4): enquanto houver parada cardíaca, só disputam a RCP, o AED, o desfibrilador, a adrenalina e a hemorragia maciça imediata. No NT, sem circulação o oxigênio disponível e a pressão-alvo são zero: o resto espera.
  - **Continuidade:** a reavaliação de 1 s da RCP passa a escolha atual (histerese de 25%); a ameaça imediata recém-tratada vai para o fim da fila da faixa dela (cede a vez a outra emergência, nunca a um achado menor) e não tira o médico de perto do paciente.
  - **RCP e consciência:** na parada, nunca bloqueada; fora dela, tolera 5 s de oscilação.
  - **Item vazio preparado:** com o conteúdo exigido disponível (tanque solto), o Ambu vazio vira candidato com o tempo de preparo; o passo de buscar põe o tanque. Nunca o tanque de um traje.
  - **Desacordado em perigo** vira achado (`unsafe_unconscious`, 0,85) e entra no despacho; o passo de assegurar resolve.
  - **Ordem Aguardar cede na emergência** (`WaitOrderPolicy`): incapacitado, ameaça imediata e nenhum jogador mexendo no paciente há 10 s. Só o que salva a vida, nunca cirurgia. Com o jogador atendendo, a ordem continua valendo.
  - **Marca ciente do item:** quem carrega um item que faltou não fica excluído.
- **Alternativas consideradas:**
  - Pontuar a RCP como as demais intervenções: misturaria tempo até a reversão com benefício e quebraria a escolha entre RCP, AED e adrenalina, que o ETR resolve bem.
  - Foco também na fibrilação: sem AED, o Ambu ficaria parado por ~40 s com o paciente sem respirar; a cobertura da ameaça imediata basta para o choque vir logo.
  - Manter a ordem Aguardar absoluta: o próprio bot desacordado não se trata, e ninguém mais o atenderia.
- **Consequências:**
  - (+) A massagem só para para reverter a parada (choque, adrenalina) ou para a hemorragia maciça; o médico não fica parado ao lado de quem pode ser ajudado.
  - (+) O Ambu do armário passa a funcionar sem um jogador carregá-lo antes.
  - (−) Na parada com perda de sangue alta, a transfusão espera a circulação voltar (no NT ela não age antes).
  - (−) Um bot posto em Aguardar pelo jogador pode ser atendido por outro quando desmaia em emergência e o jogador não está com ele.
- **Referências:** [03 §4–§5, §7](../03-modelo-clinico.md); [02 §6.5](../02-arquitetura.md#65-coordenação); revisão; `TreatmentSelector`, `CirculationPack`, `AirwayPack`, `WaitOrderPolicy`, `NothingActionableBoard`, `AcquireStep`.
