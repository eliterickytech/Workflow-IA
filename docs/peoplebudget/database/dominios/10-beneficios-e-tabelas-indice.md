# Dominio 10 - Beneficios e tabelas de indice

Revisao estrutural: 18/10/2026. Este guia preserva o contexto funcional do dominio. Campos, tipos e indices tem fonte unica no [catalogo auditado](../05-campos-e-indices-auditados.md). Relacoes e regras narrativas precisam ser confrontadas com o caso de uso atual antes de uma alteracao.


Dois assuntos que andam juntos: os **planos de beneficio** contratados e as **tabelas de
indice**, que sao a regra parametrizada usada pelo formulador para converter uma condicao
(faixa salarial, categoria, plano) em um valor.

Campos herdados: ver [../01-convencoes.md](../01-convencoes.md).

---

## `BenefitPlan`

Plano de beneficio ou adicional, com o fornecedor e a lista de planos oferecidos.

**Entidade:** `BenefitPlan` (library, base `Entity`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#benefitplan). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `EmployeeBenefitPlan`

Vinculo entre funcionario (ou dependente) e plano, com periodo de vigencia.

**Entidade:** `EmployeeBenefitPlan` (library, base `Entity`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#employeebenefitplan). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Indices:** `BenefitPlanCode + DependentId + EmployeeId + Active`,
`EmployeeId + PurposeTableId + Active + DependentId`.

Todo documento carrega a importacao de origem - nao ha cadastro manual deste vinculo, ele
sempre vem de `EmployeeBenefitPlanImport` (dominio 08).

---

## `PurposeTable`

Tabela de finalidade: diz **para que serve** uma tabela de indice (vale-transporte,
plano de saude, adicional de periculosidade, ...).

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#purposetable). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `TableIndex`

Cabecalho da tabela de indice: a que grupo pertence, qual finalidade atende, qual e a
referencia de calculo e a vigencia.

**Entidade:** `TableIndex` (library, base `Entity`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#tableindex). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `TableIndexComposition`

A regra em si: para qual publico vale, como calcula e quais sao as faixas.

**Entidade:** `TableIndexComposition` (library, base `Entity`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#tableindexcomposition). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

`ReferenceIds` e um campo polimorfico: o tipo do id depende de `TableIndex.Reference`. Sem
olhar o cabecalho da tabela nao da para saber a qual colecao esses ids pertencem.

Esta e a colecao usada na extracao recorrente de "tabelas e indices" - o relatorio
tipicamente parte de `TableIndexComposition` e faz lookup em `TableIndex`, `PurposeTable` e
nas colecoes de referencia (`Function`, `CostCenter`, `Department`, `Employer`,
`Establishment`, `BenefitPlan`, `Syndicate`, `EmployeeCategory`, `CarrierLevel`).
