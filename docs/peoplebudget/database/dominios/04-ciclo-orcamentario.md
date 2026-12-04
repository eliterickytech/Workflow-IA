# Dominio 04 - Ciclo orcamentario

Revisao estrutural: 18/10/2026. Este guia preserva o contexto funcional do dominio. Campos, tipos e indices tem fonte unica no [catalogo auditado](../05-campos-e-indices-auditados.md). Relacoes e regras narrativas precisam ser confrontadas com o caso de uso atual antes de uma alteracao.


O nucleo do produto. Um **ciclo** define o periodo e as regras; a **alocacao**
(`BudgetAllocation`) e a linha que carrega o custo de cada pessoa (ou vaga) em cada mes.

Se a pergunta e "quanto esta orcado", a resposta comeca em `BudgetAllocation`.

Campos herdados: ver [../01-convencoes.md](../01-convencoes.md).

---

## `BudgetCycle`

**Entidade:** `BudgetCycle` (library, base `Entity`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#budgetcycle). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Indices:** `Active + Situation + Status + Released + EndDate`, `CompanyGroupId + Type`.

---

## `BudgetStep`

Catalogo de etapas do ciclo.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#budgetstep). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `BudgetPremise`

Premissa de calculo - a regra que gera valor no orcamento (encargo, beneficio, provisao).
Aponta para um roteiro do formulador.

**Entidade:** `BudgetPremise` (library, base `Entity`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#budgetpremise). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `BudgetPremiseGroup`

Receita: quais premissas e em que ordem.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#budgetpremisegroup). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `BudgetAllocation`

**A colecao mais importante e a de maior volume.** Uma linha por competencia x alocacao.
Alocacao pode ser um funcionario existente ou uma vaga simulada (`Grade`).

**Entidade:** `BudgetAllocation` (library, base `Entity`)

### Identificacao e periodo

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#budgetallocation). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### Estrutura (id + campos denormalizados)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#budgetallocation). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### Estrutura do funcionario (sufixo `Employee`)

Existem dois conjuntos de estrutura: o da **alocacao** e o do **funcionario**. Eles divergem
quando a simulacao move a pessoa (transferencia, rateio) sem mudar o cadastro.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#budgetallocation). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### Pessoa ou vaga

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#budgetallocation). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

Subdocumento `BudgetAllocationGrade`: `{ Id, Type (EBudgetAllocationGradeType),
SubType, ContractType, EmployeeCategory, SourceRequestCodes[], RequestCode, PositionCode,
Start, End, BenefitPlanId, PlanCode }`.

### Valores

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#budgetallocation). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

> Atencao a duplicidade proposital: os valores por conta existem **embutidos** em
> `Accountings` e tambem **como colecao propria** (`BudgetAllocationAccounting`). O array
> serve a leitura da tela da alocacao; a colecao serve a relatorio contabil agregado.

**Indices notaveis:** mais de vinte indices compostos, quase todos comecando por `Active`
e `BudgetCycleId` e terminando em algum recorte de estrutura. Ao montar query nova, siga o
prefixo `Active + BudgetCycleId + YearMonth + ...`.

---

## Travas e conta-corrente

### `BudgetCycleControlsLocks`

Liga/desliga as travas do ciclo.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#budgetallocation). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `BudgetCycleControlsLocksProcessing`

Execucao do recalculo das travas.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#budgetallocation). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `CheckingAccountControlsLocks`

Conta-corrente por centro de custo: quanto foi orcado, quanto ja foi consumido e o que as
requisicoes em aberto pretendem consumir.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#budgetallocation). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## Base de referencia

### `ReferenceBase`

Retrato consolidado que serve de ponto de partida para simular. Define o escopo (quais
empregadores, estabelecimentos, centros de custo) e a composicao de meses.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#budgetallocation). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `ReferenceBaseStructureAdjustment`

Ajuste de estrutura aplicado sobre a base (de/para).

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#budgetallocation). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `ReferenceBaseError`

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#budgetallocation). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `ReferenceBaseCalculationIds` e `ReferenceBaseCalculationMonth`

Controle de paralelismo do calculo da base. TTL 7 dias.

- `ReferenceBaseCalculationIds`: `{ ReferenceBaseId, BudgetAllocationId }`
- `ReferenceBaseCalculationMonth`: `{ ReferenceBaseId, Month, Year }`

---

## Ponte e conciliacao

A **ponte** (bridge) e o grafico waterfall que explica a variacao da massa salarial entre
dois pontos: cada evento e um degrau.

### `BridgeEvent`

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#budgetallocation). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `BridgeEventTypeConfiguration`

Catalogo dos tipos, com ordem de exibicao no waterfall.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#budgetallocation). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `ConciliationEvent`

Mesma estrutura da ponte, mas comparando dois cenarios (`BudgetCycleSimulationId`) em vez
de dois ciclos. Campo de valor: `Value` (decimal), sem `ValueBefore`/`Delta`.

---

## `MessageInitialBaseValuesCalculationMonth`

Mensageria do calculo dos valores iniciais por mes. TTL 7 dias.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#messageinitialbasevaluescalculationmonth). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.
