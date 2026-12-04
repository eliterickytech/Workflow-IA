# Dominio 01 - Organizacao e cadastros

Revisao estrutural: 18/10/2026. Este guia preserva o contexto funcional do dominio. Campos, tipos e indices tem fonte unica no [catalogo auditado](../05-campos-e-indices-auditados.md). Relacoes e regras narrativas precisam ser confrontadas com o caso de uso atual antes de uma alteracao.


Estrutura sobre a qual todo o resto se apoia. Praticamente toda colecao de orcamento,
simulacao e contabilizacao aponta para os ids daqui.

Campos herdados (`_id`, `Active`, `DateCreated`, `DateUpdated`) e campos `HRPlatform*` estao
descritos em [../01-convencoes.md](../01-convencoes.md) e nao se repetem abaixo.

---

## `CompanyGroup`

Grupo de empresas. E o escopo mais alto do produto: quase todo cadastro carrega
`CompanyGroupId`. Nao confundir com tenant - um tenant pode ter varios grupos.

**Entidade:** `CompanyGroup` (library, base `Entity`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#companygroup). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Relacionamentos:** referenciado por `CostCenter`, `AccountingItem`, `ValueClass`,
`LedgerAccount`, `BudgetCycle`, `SimulationManagement`, `SimulationPlanning`,
`ReferenceBase`, `TableIndex`, `GlobalParameter`, `Package`, `Billing` e outros.

**Indices:** `Active`.

---

## `Employer`

Empregador - a pessoa juridica que contrata. Vem da HR Platform.

**Entidade:** `Employer` (library, base `EntityHRPlatformHistory`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#employer). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Historico:** `EmployerHistory` (mesmos campos + `ParentEntityId`).

---

## `Establishment`

Estabelecimento/filial. Carrega endereco e as aliquotas de risco.

**Entidade:** `Establishment` (library, base `EntityHRPlatformHistory`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#establishment). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Historico:** `EstablishmentHistory`.

---

## `Department`

Departamento (lotacao). Tem hierarquia propria e liga a um centro de custo.

**Entidade:** `Department` (library, base `EntityHRPlatformHistory`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#department). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Historico:** `DepartmentHistory`.

**Indices notaveis:** `CostCenterId + _id`, `Code + HRPlatformEmployerId + Active + HRPlatformId`.

---

## `CostCenter`

Centro de custo. Junto com `AccountingItem` e `ValueClass`, forma o trio de rateio que
aparece em praticamente todas as colecoes de valor.

**Entidade:** `CostCenter` (library, base `EntityHRPlatform`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#costcenter). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Indices notaveis:** varias combinacoes de `Code + CompanyGroupId + EmployerId + Active` -
sinal de que a busca por codigo dentro do grupo e o caminho quente.

---

## `CostCenterGroup`

Agrupamento hierarquico de centros de custo, com responsaveis. E a estrutura usada para
delegar orcamento a gestores.

**Entidade:** `CostCenterGroup` (library, base `Entity`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#costcentergroup). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `CostCenterGroupCostCenter`

Ligacao N:N entre grupo e centro de custo.

**Entidade:** `CostCenterGroupCostCenter` (library, base `Entity`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#costcentergroupcostcenter). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Indices:** cobrem a navegacao nos dois sentidos (`CostCenterGroupId -> CostCenterId` e o
inverso), sempre com `Active`.

---

## Transferencia de centros de custo

Fluxo que move centros de custo de um grupo para outro em lote.

### `CostCenterTransferEnsemble`

Lote da operacao.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#costcentergroupcostcenter). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `CostCenterTransfer`

Um pedido dentro do lote: origem(ns) -> destino.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#costcentergroupcostcenter). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `CostCenterTransferExecution`

Execucao item a item.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#costcentergroupcostcenter). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `CostCenterTransferError`

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#costcentergroupcostcenter). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `MessageCostCenterTransferEnsemble`

Mensageria do lote. TTL 7 dias.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#costcentergroupcostcenter). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `TributaryAllocation`

Lotacao tributaria: onde o trabalhador presta servico para fins previdenciarios (obra,
tomador de servico, orgao publico).

**Entidade:** `TributaryAllocation` (library, base `EntityHRPlatformHistory`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#tributaryallocation). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Historico:** `TributaryAllocationHistory`.

---

## `Function`

Funcao/cargo.

**Entidade:** `Function` (library, base `EntityHRPlatformHistory`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#function). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Historico:** `FunctionHistory`.

---

## `CarrierLevel`

Nivel de carreira. (O nome no codigo e `CarrierLevel`; a UI e varios campos denormalizados
usam "CareerLevel" - sao a mesma coisa.)

**Entidade:** `CarrierLevel` (library, base `EntityHRPlatform`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#carrierlevel). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `SalaryRange`

Faixa salarial.

**Entidade:** `SalaryRange` (library, base `EntityHRPlatform`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#salaryrange). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `EmployeeCategory`

Catalogo de categorias de trabalhador (codigo eSocial).

**Entidade:** `EmployeeCategory` (library, base `Entity`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#employeecategory). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `Syndicate`

Sindicato, com o que ele impoe: piso, data-base e regra de vale-transporte.

**Entidade:** `Syndicate` (library, base `EntityHRPlatformHistory`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#syndicate). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Historico:** `SyndicateHistory`.

---

## Colecoes sem mapeamento no codigo atual

### `Position`

Aparece na criacao de indices (`Active`) mas nao tem entidade nos repositorios analisados.
Atencao: `Person` tem um **campo** `Position` (string, cargo declarado da pessoa) - sao
coisas diferentes.

### `Registration`

Aparece na criacao de indices e nao tem entidade. Os indices revelam os campos
`Code`, `CompanyId`, `PersonId`, `SituationStatus` e `Active` - o formato sugere matricula
de pessoa em empresa com status de situacao. Trate como colecao legada ate confirmacao no
banco.
