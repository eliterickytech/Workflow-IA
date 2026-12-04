# Dominio 03 - Contabilizacao

Revisao estrutural: 18/10/2026. Este guia preserva o contexto funcional do dominio. Campos, tipos e indices tem fonte unica no [catalogo auditado](../05-campos-e-indices-auditados.md). Relacoes e regras narrativas precisam ser confrontadas com o caso de uso atual antes de uma alteracao.


Plano de contas, eixos de rateio contabil e o realizado que vem da folha de pagamento.

Este dominio responde por **"quanto de fato foi gasto"**. O orcado esta no dominio 04.
A ponte entre os dois e `BudgetAllocationAccounting`, que fica aqui por ser a visao
contabil da alocacao.

Campos herdados e `HRPlatform*`: ver [../01-convencoes.md](../01-convencoes.md).

---

## O trio de rateio

Tres colecoes formam o eixo de classificacao usado em quase todo valor do sistema:

| Colecao | Papel |
|---|---|
| `CostCenter` | Onde o custo pertence (dominio 01) |
| `AccountingItem` | Item contabil - a natureza do gasto |
| `ValueClass` | Classe de valor - o desdobramento do item |

Quando um documento tem `CostCenterId + AccountingItemId + ValueClassId`, ele esta
declarando o endereco contabil completo do valor.

---

## `AccountingItem`

**Entidade:** `AccountingItem` (library, base `EntityHRPlatform`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#accountingitem). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `ValueClass`

**Entidade:** `ValueClass` (library, base `EntityHRPlatform`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#valueclass). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `LedgerAccount`

Conta contabil do plano de contas.

**Entidade:** `LedgerAccount` (library, base `EntityHRPlatform`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#ledgeraccount). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `LedgerAccountGroup`

**Entidade:** `LedgerAccountGroup` (library, base `Entity`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#ledgeraccountgroup). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `LedgerAccountGroupComposition`

Diz quais contas formam o grupo e sob qual estrutura de rateio.

**Entidade:** `LedgerAccountGroupComposition` (library, base `EntityHRPlatform`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#ledgeraccountgroupcomposition). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `CompositionLedgerAccount`

Composicao de contas por grupo de empresas e tipo. Diferente de
`LedgerAccountGroupComposition`, aqui as contas vem como lista dentro do proprio documento.

**Entidade:** `CompositionLedgerAccount` (library, base `Entity`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#compositionledgeraccount). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `Package`

Pacote de contas contabeis usado para totalizar valores dentro do ciclo (ex.: "custo de
pessoal", "encargos"). Aparece denormalizado em
`BudgetAllocation.AccountingsSummary[].PackageName`.

**Entidade:** `Package` (library, base `Entity`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#package). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `PayrollRubric`

Rubrica (verba) da folha, com as incidencias que determinam encargos.

**Entidade:** `PayrollRubric` (library, base `EntityHRPlatformHistory`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#payrollrubric). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Historico:** `PayrollRubricHistory`.

---

## O realizado: lote, lancamento e detalhe

A folha entrega o realizado em tres niveis:

```
AccountingLot (lote do periodo)
  -> AccountingEntry (lancamento contabil: conta debito/credito, valor)
       -> AccountingEntryDetail (quebra por funcionario e rubrica)
```

### `AccountingLot`

**Entidade:** `AccountingLot` (library, base `EntityHRPlatform`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#payrollrubric). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

Os quatro contadores servem para conciliar: se `AccountingEntryCount` diverge do total real
em `AccountingEntry`, o lote entrou incompleto.

### `AccountingEntry`

**Entidade:** `AccountingEntry` (library, base `EntityHRPlatform`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#payrollrubric). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `AccountingEntryDetail`

**Entidade:** `AccountingEntryDetail` (library, base `EntityHRPlatform`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#payrollrubric). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**E aqui que se responde "quanto o funcionario X custou de verba Y no mes Z".**

---

## `AccountingLotProcessing`

Execucao do processamento dos lotes de uma competencia.

**Entidade:** `AccountingLotProcessing` (library, base `Entity`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#accountinglotprocessing). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

Subdocumento `AccountingLotProcessingProgress`: `{ Id, EntryCount, EntryDetailCount,
EntryCountProcessed, EntryDetailCountProcessed, Errors[], LastProcessingUpdate }`.

## `AccountingLotProcessingIds`

Controle de paralelismo. TTL 7 dias.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#accountinglotprocessingids). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

## `CancelAccountingLotProcessingLog`

Auditoria do cancelamento de um processamento de lote - registra quem pediu e o que estava
travado no momento.

**Entidade:** `CancelAccountingLotProcessingLog` (library, base `Entity`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `BudgetAllocationAccounting`

A alocacao orcamentaria vista por conta contabil: uma linha por
`BudgetAllocation` x `LedgerAccount`. E a colecao que sustenta relatorio contabil do
orcamento e a conciliacao com o realizado.

**Entidade:** `BudgetAllocationAccounting` (library, base `Entity`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#budgetallocationaccounting). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

Os tres campos `Accounting*Id` no fim so vem preenchidos quando a linha orcada foi
conciliada com o realizado da folha - e o gancho entre orcado e realizado.

**Indices notaveis:** `BudgetAllocationId + LedgerAccountId`,
`BudgetCycleId + YearMonth + EmployerId + EstablishmentId + CostCenterId + LedgerAccountId + Type`.
