# MultiScala — Especificação formal das regras do motor (v1)

Este documento é a **fonte única** das regras que o motor (`MultiScala.Engine`) aplica e que o
validador independente (`MultiScala.Validation`) reconfere. Motor e validador são escritos a partir
**deste texto**, nunca um a partir do código do outro. Os tipos citados estão em
`src/MultiScala.Scheduling.Contracts`.

Limite jurídico: o MultiScala garante o cumprimento das regras **configuradas e modeladas**. Ele não
conhece a legislação, CCT/ACT ou normas municipais e não certifica conformidade trabalhista.

## 1. Horizonte e semana

- Semana operacional: domingo a sábado. A contagem nunca reinicia em virada de mês ou ano.
- Horizonte de um pedido (`ScheduleHorizon.For(ano, mês)`): do domingo da semana que contém o dia 1
  até o sábado da semana que contém o último dia do mês. Sempre semanas completas.
- Dias do horizonte fora do mês recebem a marca `ForaDoMes`.
- Cada colaborador recebe exatamente **uma** célula por dia do horizonte.
- Dias do horizonte antes do dia 1 e continuidade (dias seguidos, domingos, última equipe dominical) vêm da escala
  **publicada** do mês anterior (com o realizado). Sem ela, vêm do **ajuste inicial** (desde a 1.1.0): o administrador
  informa, para cada pessoa, os dias da semana anterior ao horizonte até o último dia do mês anterior. Trabalho, folga e
  retroativa informados viram células fixas; férias, licença, afastamento e ausência especial viram ausências; dias não
  informados ficam livres para o motor. Os dias informados seguem as mesmas regras dos demais (não há regra relaxada).

## 2. Classificação de cada dia de cada colaborador

Para o colaborador `e` do setor `s` e a data `d`, em ordem de precedência:

1. **Ausência** — existe `AbsenceInput` de `e` com `Start ≤ d ≤ End` → célula `Ausencia`.
2. **Fechado** — existe `SpecialDayInput` com `Mode = SemExpediente` na data `d` e
   (`SectorId` nulo ou igual a `s`) → célula `Fechado`.
3. **Aberto** — os demais dias. Só dias abertos podem ser `Trabalho`, `Folga` ou `FolgaRetroativa`.

Regra `AUSENCIA_NAO_E_FOLGA` (nível 1): dia de ausência é sempre `Ausencia` e `Ausencia` só aparece em dia
de ausência. Regra `DIA_FECHADO` (nível 1): dia fechado é sempre `Fechado` (nunca `Trabalho`) e `Fechado`
só aparece em dia fechado sem ausência.

## 3. Folga retroativa

Ciclo de seis semanas: sábado, sexta, quinta, quarta, terça, segunda, recomeça. Cada colaborador tem
referência (`RetroReferenceWeekStart`, um domingo; `RetroReferenceDay`, segunda a sábado). Para a semana
que começa no domingo `W`:

```
delta  = (W − RetroReferenceWeekStart) em dias / 7          (pode ser negativo)
indice = (posição de RetroReferenceDay no ciclo + delta) mod 6   (módulo sempre positivo)
R      = W + (número do dia da semana do ciclo[indice])        (segunda=1 … sábado=6)
```

## 4. Alvo semanal de folgas (`WeeklyTarget`)

Para `e` e a semana `W`:

- `A` = dias de ausência, `C` = dias fechados, `O` = dias abertos (`|A|+|C|+|O| = 7`).
- `R` = data da retroativa da semana.
- Redução por dias fechados:
  - política `ClosedDayIsExtraRest = true`: `red = 1` se `R ∈ C`, senão `0`
    (feriado sem expediente é descanso a mais; se coincidir com a retroativa, conta como ela);
  - política `ClosedDayIsExtraRest = false`: `red = |C|`.
- `t = max(0, 2 − red)`.
- Semana parcial (`|A| > 0`):
  - `PartialWeekKeepsTwoRests = true`: `t` não muda;
  - `PartialWeekKeepsTwoRests = false` (**fórmula provisória, pendência 12.1**):
    `t = arredondamento meio-para-cima de t × (7 − |A|) / 7`, isto é, `floor((2·t·(7−|A|) + 7) / 14)`.
- `RestsRequired = min(t, |O|)`. Se `min` cortou (`t > |O|`), é emitido aviso `SEMANA_5X2`.

Regras (nível 1):

- `SEMANA_5X2`: em `O`, exatamente `RestsRequired` dias são `Folga` ou `FolgaRetroativa`; os demais
  dias de `O` são `Trabalho`.
- `FOLGA_RETROATIVA`: se `R ∈ O` e `RestsRequired ≥ 1`, a célula de `R` é `FolgaRetroativa`. Em nenhum
  outro dia da semana aparece `FolgaRetroativa`. Se `R ∉ O` ou `RestsRequired = 0`, a semana não tem
  `FolgaRetroativa`.

### 4.1 Feriado com equipe reduzida (descanso a mais para quem não trabalha)

Seja `H` o conjunto de dias de `O`, de segunda a sábado, com `SpecialDayInput` `EquipeReduzida` para o
setor. Com `ClosedDayIsExtraRest = true`, quem **não trabalha** num dia `h ∈ H` com `h ≠ R` (ou com
`RestsRequired = 0`) recebe `FolgaFeriado`: descanso a mais, que **não** conta entre as folgas da semana.
Nesse caso a regra `SEMANA_5X2` passa a ser: em `O \ {dias de H com FolgaFeriado}`, exatamente
`RestsRequired` dias são `Folga`/`FolgaRetroativa` e os demais são `Trabalho`. Se `R ∈ H`, `R` continua
sendo `FolgaRetroativa` (o feriado conta como a retroativa, sem descanso extra). Com
`ClosedDayIsExtraRest = false`, não existe `FolgaFeriado`: quem não trabalha no feriado reduzido recebe
`Folga` comum, que conta normalmente. `FolgaFeriado` em qualquer outra situação é violação `SEMANA_5X2`.
`FolgaFeriado` não é `Folga` para `PAR_NAO_FOLGAM_JUNTOS` nem para `EQUILIBRIO_TURNOS`, e não é `Trabalho`
para `DIAS_CONSECUTIVOS`.

Consequências (não são regras extras): domingo aberto trabalhado → retroativa + uma folga complementar
em outro dia de segunda a sábado; domingo de folga → domingo + retroativa e nenhuma outra.

## 5. Domingo

- Domingo trabalhado tem turno único: célula `Trabalho` com `ShiftId = null`.
- Quantidade exigida no domingo aberto `d` do setor `s`, em ordem de precedência:
  1. `StaffingOverride` de `(s, d)` (simulação);
  2. `SpecialDayInput` `EquipeReduzida` de `(s, d)` → `ReducedHeadcount`;
  3. `SectorInput.SundayHeadcount`.
- `DOMINGO_QUANTIDADE` (nível 1): número de `Trabalho` do setor no domingo aberto = quantidade exigida.
  Domingo fechado exige zero.

### 5.1 Rodízio de equipes dominicais — `RODIZIO_DOMINICAL` (nível 2)

Vale quando o setor tem ao menos uma equipe e `EnforceSundayTeamRotation = true`.

- Equipes ordenadas por `Order` (empate: `Id`). Domingos **abertos** do horizonte, em ordem de data,
  recebem índices `k = 0, 1, …`. Domingos fechados não avançam o rodízio.
- Equipe de plantão do domingo `k`: posição `(p + 1 + k) mod nEquipes`, onde `p` é a posição de
  `SectorContinuity.LastSundayTeamId` (equipe do último domingo aberto antes do horizonte); se nulo ou
  desconhecido, `p = −1`.
- Seja `D` = membros da equipe de plantão disponíveis — dia aberto para eles **e sem `FixedCells` de
  `Folga`/`FolgaRetroativa` naquele domingo** (a ordem do administrador de tirar alguém do domingo o torna
  indisponível) — e `q` a quantidade exigida.
  - Se `|D| ≥ q`: todos os que trabalham no domingo pertencem a `D`.
  - Se `|D| < q`: todos de `D` trabalham e `q − |D|` pessoas de fora da equipe completam o domingo.
    Essas células recebem a marca `DomingoExtraCobertura` (exceção formal 4.4, informada como `Info`).

### 5.2 Domingos seguidos — `DOMINGOS_SEGUIDOS` (nível 2)

Com `MaxConsecutiveSundays = N`: nenhum colaborador trabalha mais de `N` domingos abertos seguidos,
contando `EmployeeContinuity.ConsecutiveSundaysWorkedBeforeStart` imediatamente antes do horizonte.
Domingo não trabalhado (folga, ausência ou fechado) zera a sequência.

## 6. Cobertura

- `COBERTURA_SETOR` (nível 1): em todo dia aberto para o setor (há pelo menos um colaborador do setor com
  o dia aberto), pelo menos um `Trabalho` no setor. Pendência 12.6: premissa "por setor".
- `COBERTURA_TURNO` (nível 2): em todo dia aberto de segunda a sábado que **não** é `EquipeReduzida` do
  setor e **não** tem `StaffingOverride`, para cada turno `t` do setor, o número de `Trabalho` de
  colaboradores cujo grupo está no turno `t` ≥ `ShiftInput.MinCoverage`.
- `FERIADO_EQUIPE_REDUZIDA` (nível 2): em dia de segunda a sábado com `EquipeReduzida` para o setor, o
  número de `Trabalho` do setor = `ReducedHeadcount`.
- `AJUSTE_SIMULADO` (nível 2): em dia de segunda a sábado com `StaffingOverride` para o setor, o número de
  `Trabalho` do setor = `ExactHeadcount` (a cobertura por turno continua valendo).
- `TURNO_DO_GRUPO` (nível 1): `Trabalho` de segunda a sábado tem `ShiftId` = turno do grupo do
  colaborador no mês (`GroupInput.ShiftId`); domingo trabalhado tem `ShiftId = null`.

## 7. Equilíbrio de folgas entre turnos — `EQUILIBRIO_TURNOS` (nível 2)

Vale com `BalanceRestsAcrossShifts = true`, setor com dois ou mais turnos, em dia aberto de segunda a
sábado que não é `EquipeReduzida`. Para cada turno `t`: `a_t` = colaboradores do turno com o dia aberto,
`N = Σ a_t`, `f_t` = folgas (`Folga` + `FolgaRetroativa`) do turno no dia, `F = Σ f_t`. Exige-se

```
| f_t · N − F · a_t |  ≤  N − 1          (equivale a f_t ∈ { piso(F·a_t/N), teto(F·a_t/N) })
```

## 8. Dias consecutivos — `DIAS_CONSECUTIVOS` (nível 2)

Com `MaxConsecutiveWorkDays = M`: não existe sequência de mais de `M` dias seguidos de `Trabalho`,
contando `EmployeeContinuity.ConsecutiveWorkDaysBeforeStart` imediatamente antes do horizonte.

`PreferredConsecutiveWorkDays = P` (opcional, `P < M`) **não** é regra: é a preferência da seção 13.
Padrão da empresa definido em 15/12/2026: preferido 6, máximo 7. O caso típico de 7 dias é a virada da
folga retroativa de segunda para sábado (folgas de domingo e segunda numa semana, domingo trabalhado e
retroativa no sábado na seguinte), quando a segunda seguinte não pode ser folga por cobertura do turno.

## 9. Regras entre pessoas (nível 2)

- `PAR_NAO_FOLGAM_JUNTOS` (`NaoFolgamMesmoDia`): nenhuma data em que ambos têm `Folga`/`FolgaRetroativa`.
- `PAR_TURNOS_DIFERENTES` (`NaoTrabalhamMesmoTurno`): nenhuma data em que ambos têm `Trabalho` no mesmo
  turno (domingo conta como o mesmo turno).
- `PAR_TRABALHAM_JUNTAS` (`TrabalhamJuntas`): em toda data aberta para os dois, ambos `Trabalho` ou ambos
  não `Trabalho`; quando ambos trabalham, o mesmo `ShiftId`.

As duas pessoas de um par devem ser do mesmo setor (caso contrário: configuração inválida).

## 10. Férias simultâneas — `FERIAS_SIMULTANEAS` (nível 2)

Com `SectorInput.MaxSimultaneousVacations = L`: em nenhuma data do horizonte o setor tem mais de `L`
colaboradores com ausência do tipo `Ferias`.

## 11. Alterações do administrador — `ALTERACAO_ADMIN` (nível 2)

Cada `FixedCells` com `Kind = Trabalho` exige `Trabalho`; com `Kind = Folga` ou `FolgaRetroativa` exige
`Folga` ou `FolgaRetroativa`. Uma fixação que contraria regra de nível 1 (ex.: trabalho na retroativa,
domingo acima do limite) é rejeitada com explicação.

## 12. Exceções autorizadas

`AuthorizedException(RuleCode, EmployeeId?, Date?, SectorId?, Justification)` autoriza violações da regra
`RuleCode` cujo escopo casa: cada campo não nulo da exceção deve ser igual ao da violação (para regras
semanais, `Date` é o domingo da semana). **Regras de nível 1 nunca são autorizáveis**; uma exceção para
elas é ignorada e gera erro. Escala válida = nenhuma violação de nível 1 e nenhuma de nível 2 sem
autorização.

## 13. Preferências (nível 3, só no motor; o validador não as julga)

Mudar o mínimo em relação a `Baseline` (primeiro na mesma semana da alteração); distribuir domingos e
sábados de folga considerando a continuidade; preferir quem tem `ExtraSundaysOwed = 0` para domingos;
rodízio entre feriados de equipe reduzida (`LastReducedHolidayWorkers` têm prioridade de folga) e
equilíbrio de turnos nesses feriados; evitar concentração de folgas no mesmo dia.

Dias seguidos acima do preferido (`DIAS_SEGUIDOS_ACIMA_PREFERIDO`): com `PreferredConsecutiveWorkDays = P`,
cada janela de `P + 1` dias todos de `Trabalho` (contando a continuidade) tem custo alto (acima das preferências de distribuição de
domingos, sábados e folgas), para que o motor só passe de `P` quando não houver outra forma de
cumprir as regras. Cada sequência acima de `P` na escala gerada vira um aviso (não bloqueia a publicação).
