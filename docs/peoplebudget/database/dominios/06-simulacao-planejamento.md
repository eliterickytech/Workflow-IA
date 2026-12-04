# Dominio 06 - Simulacao de planejamento

Revisao estrutural: 18/10/2026. Este guia preserva o contexto funcional do dominio. Campos, tipos e indices tem fonte unica no [catalogo auditado](../05-campos-e-indices-auditados.md). Relacoes e regras narrativas precisam ser confrontadas com o caso de uso atual antes de uma alteracao.


Cenario corporativo: RH/controladoria projeta o ano inteiro sobre uma base de referencia,
aplicando um grupo de premissas e percentuais de turnover e ferias por estrutura.

Diferenca para o dominio 05: aqui o recorte e por **estrutura** (filtros de escopo), nao por
colaborador nominal. As alteracoes nominais entram por importacao
(`SimulationPlanningNominalValues`, dominio 08).

Campos herdados: ver [../01-convencoes.md](../01-convencoes.md).

---

## `SimulationPlanning`

**Entidade:** `SimulationPlanning` (library, base `Entity`)

### Identificacao e base

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#simulationplanning). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### Escopo (filtros do cenario)

Todos sao arrays; vazio significa "sem restricao nessa dimensao".

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#simulationplanning). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### Opcoes de calculo

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#simulationplanning). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### Progresso

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#simulationplanning). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

Subdocumento `SimulationCalculationMonth` (dentro de `Months`): `{ Month: string }` mais os
mesmos contadores acima por mes, incluindo `TotalErrors`, `Retrys` e os pares
`*Recalculate` / `*RecalculateProcessed`.

**Indice notavel:** `Active + BudgetCycleId + CompanyGroupId + DateCreated:desc + Status`
(listagem da tela de cenarios).

---

## `TurnoverPercent`

Percentual de turnover por estrutura e competencia. Alimenta o calculo de desligamentos
projetados.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#turnoverpercent). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

## `VacationCurvePercent`

Mesma estrutura de `TurnoverPercent`, para curva de ferias.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#vacationcurvepercent). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

Ambas tem indice por
`AccountingItemId + CostCenterId + Month + SimulationPlanningId + ValueClassId + Year`.

---

## `SimulationPlanningAlert` e `SimulationPlanningError`

`SimulationPlanningAlert`:

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#simulationplanningalert). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

`SimulationPlanningError`: `{ SimulationPlanningId, Message }`.

---

## Colecoes relacionadas em outros dominios

| Colecao | Onde esta | Relacao |
|---|---|---|
| `SimulationPlanningNominalValues` | [08](08-importacoes-e-cargas.md) | Valores nominais importados que entram no cenario (`SimulationId`). |
| `SimulationPlanningNonNominalValues` | [08](08-importacoes-e-cargas.md) | Valores nao nominais importados (`SimulationId`). |
| `SimulationPlanningCalculation*` | [07](07-motor-de-calculo.md) | Filas de execucao do calculo. TTL 7 dias. |
| `BudgetAllocation` | [04](04-ciclo-orcamentario.md) | Onde o resultado do cenario e efetivamente gravado. |
