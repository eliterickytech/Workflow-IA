# Dominio 11 - Seguranca, parametros e integracao

Revisao estrutural: 18/10/2026. Este guia preserva o contexto funcional do dominio. Campos, tipos e indices tem fonte unica no [catalogo auditado](../05-campos-e-indices-auditados.md). Relacoes e regras narrativas precisam ser confrontadas com o caso de uso atual antes de uma alteracao.


Tres assuntos que nao pertencem ao fluxo orcamentario mas condicionam tudo: quem ve o que,
como o produto esta parametrizado e como ele conversa com o mundo externo.

Campos herdados: ver [../01-convencoes.md](../01-convencoes.md).

---

## Seguranca: dois eixos independentes

| Pergunta | Colecao |
|---|---|
| Quais **telas** o usuario acessa? | `AccessProfile` |
| Quais **registros** o usuario enxerga? | `PermissionDataAccess` |

Os dois sao ligados ao usuario por `Person.PortalUser` (`ProfileAccessId[]` e
`PermissionDataAccess[]`), e um usuario pode ter varios de cada.

### `AccessProfile`

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

`Menu` e o enum `EProfileMenus` - cada valor corresponde a um item do menu do portal.
Ausencia do menu na lista significa que o usuario nao ve a tela.

### `PermissionDataAccess`

Cada dimensao e um subdocumento `DataAccess` = `{ AllowAll: bool, Items: [Guid] }`.
`AllowAll: true` libera a dimensao inteira e `Items` e ignorado.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

`SimulationManagement` e `ExportQueue` guardam `PermissionDataAccessId` - o recorte fica
congelado no objeto, entao alterar a permissao depois nao muda o que ja foi gerado.

---

## `GlobalParameter`

Parametros do produto por grupo de empresa.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#globalparameter). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

Os valores sao sempre **string**, mesmo quando representam numero ou booleano -
`ValueType` diz como interpretar.

---

## `TextCulture`

Textos por funcionalidade e idioma (conteudo, nao rotulo de tela).

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#textculture). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `ProvisioningAuditLog`

Auditoria de provisionamento de usuarios.

**Entidade:** `ProvisioningAuditLog` (management, base `Entity`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#provisioningauditlog). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Indices:** `OccurredAtUtc:desc`, `AdministratorId + OccurredAtUtc:desc`,
`Action + OccurredAtUtc:desc`.

## `AuthorizationUsePersonalDataLog`

Colecao com indice declarado (`Active`) e **sem entidade nos repositorios analisados**.
Pelo nome, registra autorizacoes de uso de dado pessoal (LGPD). Tratar como legado ate
confirmacao no banco.

---

## Erros de integracao

### `HRPlatformIntegrationError`

Erros da integracao com a HR Platform. TTL 30 dias.

**Entidade:** `HRPlatformIntegrationError` (repo `hr-peoplebudget-worker`, base `Entity`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#authorizationusepersonaldatalog). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Indices:** `TenantId + EntityType`, `TenantId + CommandName`, alem de combinacoes com
`DateCreated` e `ErrorList`.

### `IntegrationError`

Erros da integracao B2B, guardando o payload bruto para reprocessamento.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#authorizationusepersonaldatalog). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## Database de controle `peoplebudget`

Estas colecoes **nao ficam no database do tenant** - vivem no database compartilhado
`peoplebudget`, que e onde o produto descobre quais tenants existem. As entidades nao
herdam de `Entity`: tem `Id` proprio e nem sempre tem `Active` ou `DateUpdated`.

### `TenantInformation`

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#authorizationusepersonaldatalog). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**E aqui que se descobre o database de um tenant a partir do id, e vice-versa.**

### `TenantCompanyRelationship`

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#authorizationusepersonaldatalog). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `PersonCompanyRelationship`

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#authorizationusepersonaldatalog). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `PartnerAccess`

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#authorizationusepersonaldatalog). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `B2B`

Concessao de acesso do parceiro sobre a empresa do tenant.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#authorizationusepersonaldatalog). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `EnterpriseEnvironment`

Provisionamento do ambiente do cliente.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#authorizationusepersonaldatalog). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

> Contem credencial (`AdminPassword`, `ClientSecret`, `ApiKey`). **Nao expor o conteudo
> desta colecao em resposta, log ou relatorio.**

### `FormulaInformation`

De/para entre nome de formula e id no formulador.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#authorizationusepersonaldatalog). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## Outros databases

| Database | Conteudo |
|---|---|
| `peoplebudget` | Colecoes de controle acima. |
| `peoplebudget-log` | Log da aplicacao (`LogRepository`). Fora do escopo deste levantamento. |
| `tenant{guid}` | Um por tenant; o total de colecoes depende da versao e dos repositorios em uso. |
