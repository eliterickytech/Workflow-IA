# Dominio 07 - Motor de calculo (formulador)

Revisao estrutural: 18/10/2026. Este guia preserva o contexto funcional do dominio. Campos, tipos e indices tem fonte unica no [catalogo auditado](../05-campos-e-indices-auditados.md). Relacoes e regras narrativas precisam ser confrontadas com o caso de uso atual antes de uma alteracao.


Colecoes do `worker-formulator`. **Todas sao estado transitorio de execucao**, quase todas
com TTL. Elas dizem o que esta rodando agora, nunca o que aconteceu no mes passado.

Regra pratica para o agente: **nunca responda pergunta de negocio a partir deste dominio.**
Use-o so para diagnosticar execucao ("o calculo travou?", "quantas paginas faltam?").

Campos herdados: ver [../01-convencoes.md](../01-convencoes.md).

---

## `FormulatorCalculationExecute`

Unidade de execucao do formulador: entra contexto + sequencia de formulas, sai resultado
ou erro. TTL 30 dias.

**Entidade:** `FormulatorCalculationExecute` (worker-formulator, base `Entity`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#formulatorcalculationexecute). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Indices:** `AggregateId`, `DateUpdated:desc`, TTL em `DateCreated` (720h).

---

## `FormulatorManagement`

Controle de versao do que esta publicado no formulador.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

Divergencia de hash indica que o formulador precisa ser republicado.

---

## Filas da simulacao gerencial

Todas apontam para o cenario por `SimulationId` (que e o `_id` de `SimulationManagement`).

| Colecao | Campos proprios | Para que serve |
|---|---|---|
| `SimulationManagementCalculation` | `SimulationId`, `Month` (short), `Year` (short), `Page` (int) | Fila principal, paginada por competencia. TTL 7 dias. |
| `SimulationManagementCalculationJobVacancy` | `SimulationId`, `Month`, `Year` | Calculo das vagas do cenario. TTL 7 dias. |
| `SimulationManagementCalculationBridge` | `SimulationId`, `Month`, `Year` | Geracao dos eventos de ponte. |
| `SimulationManagementCalculationConciliation` | `SimulationId`, `Month`, `Year` | Geracao dos eventos de conciliacao. |
| `SimulationManagementOverTimeCalculation` | `SimulationId`, `Month`, `Year` | Calculo de hora extra. TTL 7 dias. |
| `SimulationManagementTurnoverCalculation` | `SimulationId`, `BudgetAllocationId` | Turnover por alocacao. TTL 7 dias. |
| `SimulationManagementTurnoverMonthCalculation` | `SimulationId`, `CostCenterId`, `AccountingItemId?`, `ValueClassId?`, `Month`, `Year`, `Page` | Turnover por mes e estrutura. TTL 7 dias. |
| `SimulationManagementVacationCurveCalculation` | `SimulationId`, `BudgetAllocationId` | Curva de ferias por alocacao. TTL 7 dias. |
| `SimulationManagementVacationCurveMonthCalculation` | `SimulationId`, `CostCenterId`, `AccountingItemId?`, `ValueClassId?`, `Month`, `Year`, `Page` | Curva de ferias por mes e estrutura. TTL 7 dias. |

### Disparadores

| Colecao | Campos | Para que serve |
|---|---|---|
| `SimulationManagementTurnoverExecute` | `SimulationId`, `CalculateVacationCurve` (bool), `ProportionalityForDaysWorked` (bool) | Registra o disparo do turnover com as opcoes escolhidas. |
| `SimulationManagementVacationCurveExecute` | `SimulationId`, `CalculateTurnover` (bool), `ProportionalityForDaysWorked` (bool) | Registra o disparo da curva de ferias. |

`ProportionalityForDaysWorked` = considerar proporcionalidade por dias trabalhados.

---

## Filas da simulacao de planejamento

### `SimulationPlanningCalculation`

A unidade mais rica do planejamento: uma premissa aplicada a uma alocacao em uma
competencia. TTL 7 dias.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Indices:** `FormulatorReferenceId`, `CalculationType + SimulationId`,
`SimulationId + Month + Year + SavedResult`, TTL em `DateCreated`.

### Demais filas do planejamento

| Colecao | Campos proprios | Para que serve |
|---|---|---|
| `SimulationPlanningCalculationIds` | `BudgetCycleId`, `Month`, `Year`, `Page`, `CalculationType?` | Controle de paginacao por ciclo. |
| `SimulationPlanningCalculationMonth` | `SimulationId`, `Month`, `Year`, `CheckFinished` | Fechamento do mes. |
| `SimulationPlanningCalculationSave` | `SimulationId`, `FormulatorCalculationId` | Gravacao do resultado devolvido pelo formulador. |
| `SimulationPlanningCalculationRetry` | `SimulationId`, `RetryError` | Marcacao de reprocessamento. |
| `SimulationPlanningCalculationDynamicSubscription` | `SimulationId`, `CalculationType`, `AggregateId`, `SavedResult`, `ProductStatus` (`EDynamicSubscriptionStatus`), `ResultSuccess`, `ResultStatus`, `ResultMessage` | Assinatura dinamica do resultado; onde aparece a mensagem de erro do formulador. |
| `SimulationPlanningCalculationJobVacancy` | `SimulationId`, `Month`, `Year`, `Page` | Calculo das vagas. |
| `SimulationPlanningCalculationPercentage` | `SimulationId`, `Month`, `Year` | Calculo dos percentuais do mes. |
| `SimulationPlanningCalculationTurnover` | `SimulationId`, `BudgetAllocationId` | Turnover por alocacao. |
| `SimulationPlanningCalculationTurnoverMonth` | `SimulationId`, `Month`, `Year`, `Page` | Turnover por mes. |
| `SimulationPlanningCalculationTurnoverPercent` | `SimulationId`, `CostCenterId?`, `AccountingItemId?`, `ValueClassId?`, `Month`, `Year` | Percentual de turnover por estrutura. |
| `SimulationPlanningCalculationVacationCurve` | `SimulationId`, `BudgetAllocationId` | Curva de ferias por alocacao. |
| `SimulationPlanningCalculationVacationCurveMonth` | `SimulationId`, `Month`, `Year`, `Page` | Curva de ferias por mes. |
| `SimulationPlanningCalculationVacationCurvePercent` | `SimulationId`, `CostCenterId?`, `AccountingItemId?`, `ValueClassId?`, `Month`, `Year` | Percentual de curva de ferias por estrutura. |

Todas com TTL de 7 dias em `DateCreated` e indice por `SimulationId`.

---

## Como diagnosticar uma execucao

1. Estado geral: `SimulationManagement` / `SimulationPlanning` -
   `StartCalculation`, `EndCalculation`, `Total* x Total*Processed`, `LastExecutionId`.
2. Onde parou: `SimulationManagementMonth` (`IsFinished`, `TotalErrors`, `Retrys`) ou
   `SimulationPlanningCalculationMonth` (`CheckFinished`).
3. O que sobrou na fila: contar documentos das colecoes `*Calculation*` filtrando por
   `SimulationId`.
4. Erro real: `SimulationPlanningCalculationDynamicSubscription.ResultMessage`,
   `SimulationPlanningCalculation.Errors`, `FormulatorCalculationExecute.Error`, e as
   colecoes `*Alert` / `*Error` dos dominios 05 e 06.

Fila vazia **nao** significa sucesso: pode ser TTL. Confirme sempre pelos contadores do
cabecalho do cenario.
