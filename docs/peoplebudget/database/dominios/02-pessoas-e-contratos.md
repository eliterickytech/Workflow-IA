# Dominio 02 - Pessoas e contratos

Revisao estrutural: 18/10/2026. Este guia preserva o contexto funcional do dominio. Campos, tipos e indices tem fonte unica no [catalogo auditado](../05-campos-e-indices-auditados.md). Relacoes e regras narrativas precisam ser confrontadas com o caso de uso atual antes de uma alteracao.


Quem sao as pessoas, como estao contratadas e o que muda no contrato ao longo do tempo.
Este dominio alimenta diretamente o headcount e a massa salarial do orcamento.

Distincao central: **`Person` e a pessoa fisica; `Employee` e o contrato de trabalho.**
A mesma pessoa pode ter mais de um `Employee` (recontratacao, multiplos vinculos). Todo
dado pessoal (nome, CPF, endereco) mora em `Person`; todo dado contratual (salario, funcao,
admissao) mora em `Employee`.

Campos herdados e campos `HRPlatform*`: ver [../01-convencoes.md](../01-convencoes.md).

---

## `Person`

Pessoa fisica. Tambem e onde vive o acesso ao portal - o usuario do sistema e uma `Person`
com `PortalUser` preenchido.

**Entidade:** `Person` (library, base `EntityHRPlatformHistory`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#person). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### Subdocumento `PortalUser`

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#person). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Historico:** `PersonHistory`.

**Indices notaveis:** `PortalUser.UserId + Active` (login), `Identification.Number`,
`Name + Position + PortalUser.ProfileAccessId`.

---

## `Employee`

Contrato de trabalho. Toda a estrutura de custeio do funcionario esta aqui.

**Entidade:** `Employee` (library, base `EntityHRPlatformHistory`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#employee). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Historico:** `EmployeeHistory` (mesmos campos + `ParentEntityId`). E a fonte para
reconstruir a situacao do funcionario em uma competencia passada - `BudgetAllocation`
guarda `EmployeeHistoryId` exatamente para amarrar a alocacao a versao do contrato vigente
naquele mes.

**Indices notaveis:** `Registration + Active`, `PersonId`,
`Registration + EstablishmentId + Active`.

---

## `EmployeeAbsence`

Afastamentos.

**Entidade:** `EmployeeAbsence` (library, base `EntityHRPlatform`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#employeeabsence). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

`SimulationPlanning.ConsiderAbsences` controla se o calculo leva estes registros em conta.

---

## `EmployeeCostCenterHistory`

Historico do rateio por centro de custo do funcionario. Diferente das colecoes `*History`
tradicionais: aqui cada documento e uma **alteracao datada**, nao um retrato completo.

**Entidade:** `EmployeeCostCenterHistory` (library, base `EntityHRPlatform`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#employeecostcenterhistory). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

`ReferenceBase.UseEmployeeCostCenterHistory` decide se a base de referencia usa este
historico em vez do rateio atual do funcionario.

---

## `Dependent`

Dependentes do funcionario.

**Entidade:** `Dependent` (library, base `EntityHRPlatformHistory`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#dependent). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Historico:** `DependentHistory`.

---

## `Leadership`

Relacao de lideranca entre funcionarios.

**Entidade:** `Leadership` (library, base `EntityHRPlatform`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#leadership). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

Um subordinado pode ter mais de um documento se houver mudanca de lider; filtre `Active`.

---

## `Request`

Requisicao de RH. Cobre admissao, desligamento, transferencia e alteracoes de funcao ou
salario - por isso tem campos de origem e destino no mesmo documento.

**Entidade:** `Request` (library, base `EntityHRPlatformHistory`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#request). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Historico:** `RequestHistory`.

**Uso no orcamento:** as requisicoes abertas sao confrontadas com as travas do ciclo - ver
`CheckingAccountControlsLocks.Requests` em
[04-ciclo-orcamentario.md](04-ciclo-orcamentario.md).
