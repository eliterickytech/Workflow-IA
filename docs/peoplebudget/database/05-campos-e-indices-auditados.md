# Campos e indices auditados no codigo

Revisao: 18/10/2026. Tipos sao os tipos C# declarados; a representacao BSON depende dos atributos e class maps. Propriedades marcadas com BsonIgnore sao identificadas como nao persistidas. Heranca e registrada explicitamente. Campos sem comentario XML permanecem sem descricao de negocio confirmada.

## EnterpriseEnvironment

Database: controle. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2403`.

### HR.PeopleBudget.Library.SharedDomain.Entities.EnterpriseEnvironment.EnterpriseEnvironment

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/EnterpriseEnvironment/EnterpriseEnvironment.cs:7`. Bases: .



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Id` | `Guid` |  |  | 9 |
| `RacProvisioningRequestId` | `Guid` |  |  | 10 |
| `CarolProvisioningRequestId` | `Guid` |  |  | 11 |
| `TenantId` | `Guid` |  |  | 12 |
| `TenantName` | `string` |  |  | 13 |
| `TenantCNPJ` | `string` |  |  | 14 |
| `AdminEmail` | `string` |  |  | 15 |
| `AdminName` | `string` |  |  | 16 |
| `AdminCPF` | `string` |  |  | 17 |
| `AdminPassword` | `string` |  |  | 18 |
| `FluigTenantId` | `string` |  |  | 19 |
| `Status` | `EEnterpriseEnvironmentStatus` |  |  | 20 |
| `Erp` | `EErpSource` |  |  | 21 |
| `FluigInformation` | `FluigEnvironment` |  |  | 22 |
| `RacInformation` | `RacEnvironment` |  |  | 23 |
| `CarolInformation` | `CarolEnvironment` |  |  | 24 |
### Indices declarados

```csharp
new CreateIndexModel<EnterpriseEnvironment>(Builders<EnterpriseEnvironment>.IndexKeys.Descending(p => p.TenantId))
```

```csharp
new CreateIndexModel<EnterpriseEnvironment>(Builders<EnterpriseEnvironment>.IndexKeys.Descending(p => p.Status))
```

## HRPlatformIntegrationError

Database: controle. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2414`.

### PeopleBudget.Worker.Domain.Entities.HRPlatform.HRPlatformIntegrationError

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.Domain/Entities/HRPlatform/HRPlatformIntegrationError.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `TenantId` | `Guid` |  |  | 10 |
| `PartnerCode` | `string` |  |  | 11 |
| `IntegrationObject` | `ExceptionDTOMessage` |  |  | 12 |
| `IntegrationObjectRaw` | `string` |  |  | 13 |
| `CommandName` | `string` |  |  | 14 |
| `EntityType` | `string` |  |  | 15 |
| `ErrorList` | `IEnumerable<string>` |  |  | 16 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("TenantId") .Ascending("EntityType"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("TenantId") .Ascending("CommandName"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(72, 0, 0) })
```

## IntegrationError

Database: controle. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2384`.

### HR.PeopleBudget.Library.SharedDomain.Entities.Integration.IntegrationError

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Integration/IntegrationError.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `TenantId` | `Guid` |  |  | 10 |
| `PartnerCode` | `string` |  |  | 11 |
| `IntegrationObject` | `ExceptionDTOMessage` |  |  | 12 |
| `IntegrationObjectRaw` | `string` |  |  | 13 |
| `CommandName` | `string` |  |  | 14 |
| `EntityType` | `string` |  |  | 15 |
| `ErrorList` | `IEnumerable<string>` |  |  | 16 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<IntegrationError>(Builders<IntegrationError>.IndexKeys.Descending(p => p.TenantId) .Descending(p => p.EntityType))
```

```csharp
new CreateIndexModel<IntegrationError>(Builders<IntegrationError>.IndexKeys.Ascending(p => p.TenantId) .Ascending(p => p.CommandName))
```

```csharp
new CreateIndexModel<IntegrationError>(Builders<IntegrationError>.IndexKeys.Descending(p => p.TenantId) .Descending(p => p.Active))
```

```csharp
new CreateIndexModel<IntegrationError>(Builders<IntegrationError>.IndexKeys.Ascending(p => p.DateCreated), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(72, 0, 0) })
```

## ProvisioningAuditLog

Database: controle. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2430`.

### PeopleBudget.Management.Domain.Entities.ProvisioningAuditLog

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/ProvisioningAuditLog.cs:22`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `AdministratorId` | `string` |  |  | 25 |
| `AdministratorName` | `string` |  |  | 28 |
| `Action` | `EProvisioningAuditAction` |  |  | 30 |
| `AffectedUser` | `string` |  |  | 34 |
| `TargetProfile` | `string` |  |  | 37 |
| `IpAddress` | `string` |  |  | 40 |
| `OccurredAtUtc` | `DateTime` |  |  | 43 |
| `AttemptedResource` | `string` |  |  | 46 |
| `LgpdTpd` | `bool` |  |  | 49 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("OccurredAtUtc"), new CreateIndexOptions { Name = "IX_ProvisioningAuditLog_OccurredAtUtc" })
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("AdministratorId") .Descending("OccurredAtUtc"), new CreateIndexOptions { Name = "IX_ProvisioningAuditLog_Administrator_OccurredAtUtc" })
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Action") .Descending("OccurredAtUtc"), new CreateIndexOptions { Name = "IX_ProvisioningAuditLog_Action_OccurredAtUtc" })
```

## TenantInformation

Database: controle. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2368`.

### HR.PeopleBudget.Library.SharedDomain.Entities.B2B.TenantInformation

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/B2B/TenantInformation.cs:8`. Bases: `IEquatable<TenantInformation>`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Id` | `Guid` |  |  | 10 |
| `TenantIdApp` | `Guid` |  |  | 11 |
| `IsActive` | `bool` |  |  | 12 |
| `DataBaseName` | `string` |  |  | 13 |
| `CreationDate` | `DateTime` |  |  | 14 |
| `RACAuthInformation` | `AuthInformation` |  |  | 15 |
| `FluigTenantId` | `string` |  |  | 16 |
| `RacTenantId` | `Guid` |  |  | 17 |
| `CarolAppLastExecution` | `CarolAppLastExecution` |  |  | 18 |
### Indices declarados

```csharp
new CreateIndexModel<TenantInformation>(Builders<TenantInformation>.IndexKeys.Descending(p => p.FluigTenantId) .Descending(p => p.IsActive))
```

```csharp
new CreateIndexModel<TenantInformation>(Builders<TenantInformation>.IndexKeys.Descending(p => p.RacTenantId) .Descending(p => p.IsActive))
```

```csharp
new CreateIndexModel<TenantInformation>(Builders<TenantInformation>.IndexKeys.Descending(p => p.TenantIdApp) .Descending(p => p.IsActive))
```

## AccessProfile

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:31`.

### HR.PeopleBudget.Library.SharedDomain.Entities.AccessProfile

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/AccessProfile.cs:9`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Name` | `string` | [BsonDefaultValue(null)] |  | 21 |
| `Default` | `bool` | [BsonDefaultValue(false)] |  | 24 |
| `ListAllowedMenus` | `List<AccessProfilePermission>` | [BsonDefaultValue(null)] |  | 27 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.AccessProfile

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/AccessProfile.cs:8`. Bases: `ProfileEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### PeopleBudget.Worker.Domain.Entities.AccessProfile

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.Domain/Entities/AccessProfile.cs:9`. Bases: `ProfileEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

## AccountingEntry

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:40`.

### HR.PeopleBudget.Library.SharedDomain.Entities.AccountingEntry

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/AccountingEntry.cs:7`. Bases: `EntityHRPlatform`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `EmployerId` | `Guid` | [BsonDefaultValue(null)] |  | 9 |
| `AccountingLotId` | `Guid` | [BsonDefaultValue(null)] |  | 12 |
| `CostCenterId` | `Guid?` | [BsonDefaultValue(null)] |  | 15 |
| `CreditAccountId` | `Guid?` | [BsonDefaultValue(null)] |  | 18 |
| `DebitAccountId` | `Guid?` | [BsonDefaultValue(null)] |  | 21 |
| `AccountingValueClassId` | `Guid?` | [BsonDefaultValue(null)] |  | 24 |
| `AccountingItemId` | `Guid?` | [BsonDefaultValue(null)] |  | 27 |
| `AccountingEntryDocument` | `string` | [BsonDefaultValue(null)] |  | 30 |
| `Date` | `DateTime` | [BsonDefaultValue(null)] |  | 33 |
| `Value` | `double` | [BsonDefaultValue(null)] |  | 36 |
| `AddOn` | `string` | [BsonDefaultValue(null)] |  | 39 |
| `EstablishmentId` | `Guid?` | [BsonDefaultValue(null)] |  | 42 |

Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.AccountingEntry

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/AccountingEntry.cs:6`. Bases: `AccountingEntryEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### PeopleBudget.Worker.Domain.Entities.AccountingEntry

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.Domain/Entities/AccountingEntry.cs:6`. Bases: `AccountingEntryEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("AccountingLotId") .Ascending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("HRPlatformId") .Descending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("EstablishmentId") .Ascending("Date"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("AccountingLot") .Ascending("EstablishmentId") .Ascending("Date"))
```

## AccountingEntryDetail

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:64`.

### HR.PeopleBudget.Library.SharedDomain.Entities.AccountingEntryDetail

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/AccountingEntryDetail.cs:6`. Bases: `EntityHRPlatform`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `AccountingEntryId` | `Guid` |  |  | 8 |
| `AccountingLotId` | `Guid` |  |  | 9 |
| `EmployeeId` | `Guid` |  |  | 10 |
| `EmployerId` | `Guid` |  |  | 11 |
| `PayrollRubricId` | `Guid?` |  |  | 12 |
| `Value` | `double` |  |  | 13 |

Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.AccountingEntryDetail

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/AccountingEntryDetail.cs:7`. Bases: `AccountingEntryDetailEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### PeopleBudget.Worker.Domain.Entities.AccountingEntryDetail

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.Domain/Entities/AccountingEntryDetail.cs:6`. Bases: `AccountingEntryDetailEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("HRPlatformId") .Descending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("AccountingLotId") .Ascending("Active") .Ascending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

## AccountingItem

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:82`.

### HR.PeopleBudget.Library.SharedDomain.Entities.AccountingItem

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/AccountingItem.cs:7`. Bases: `EntityHRPlatform`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CompanyGroupId` | `Guid` |  |  | 9 |
| `EmployerId` | `Guid?` | [BsonDefaultValue(null)] |  | 11 |
| `Code` | `string` | [BsonDefaultValue(null)] |  | 14 |
| `Name` | `string` | [BsonDefaultValue(null)] |  | 17 |
| `Number` | `string` | [BsonDefaultValue(null)] |  | 20 |

Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.AccountingItem

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/AccountingItem.cs:6`. Bases: `AccountingItemEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### PeopleBudget.Worker.Domain.Entities.AccountingItem

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.Domain/Entities/AccountingItem.cs:6`. Bases: `AccountingItemEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("HRPlatformId") .Descending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Number") .Ascending("CompanyGroupId") .Ascending("EmployerId") .Ascending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("_id") .Ascending("CompanyGroupId") .Ascending("EmployerId") .Ascending("Active") .Ascending("Code"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("_id") .Ascending("Active") .Ascending("Code"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("CompanyGroupId") .Ascending("EmployerId") .Ascending("Number") .Ascending("Active"))
```

## AccountingLot

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:116`.

### HR.PeopleBudget.Library.SharedDomain.Entities.AccountingLot

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/AccountingLot.cs:8`. Bases: `EntityHRPlatform`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Code` | `string` |  |  | 10 |
| `Description` | `string` | [BsonDefaultValue(null)] |  | 12 |
| `GenerationDate` | `DateTime?` | [BsonDefaultValue(null)] |  | 15 |
| `StartDate` | `DateTime` |  |  | 18 |
| `EndDate` | `DateTime` | [BsonDefaultValue(null)] |  | 20 |
| `TotalDebits` | `decimal` | [BsonDefaultValue(0)] |  | 23 |
| `TotalCredits` | `decimal` | [BsonDefaultValue(0)] |  | 26 |
| `SumValue` | `decimal` | [BsonDefaultValue(0)] |  | 29 |
| `EmployerId` | `Guid` |  |  | 32 |
| `HRPlatformEmployerId` | `Guid?` | [BsonDefaultValue(null)] |  | 34 |
| `Status` | `EAccountingLotStatus` | [BsonDefaultValue(0)] |  | 37 |
| `IntegratedBackoffice` | `bool?` | [BsonDefaultValue(false)] |  | 40 |
| `AccountingEntryCount` | `int` | [BsonDefaultValue(0)] |  | 43 |
| `AccountingEntryDetailCount` | `int` | [BsonDefaultValue(0)] |  | 46 |
| `AccountingEntryErpCount` | `int` | [BsonDefaultValue(0)] |  | 49 |
| `AccountingEntryDetailErpCount` | `int` | [BsonDefaultValue(0)] |  | 52 |

Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.AccountingLot

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/AccountingLot.cs:7`. Bases: `AccountingLotEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### PeopleBudget.Worker.Domain.Entities.AccountingLot

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.Domain/Entities/AccountingLot.cs:6`. Bases: `AccountingLotEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("HRPlatformId") .Descending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformEmployerId") .Ascending("Active") .Ascending("Code") .Ascending("HRPlatformId"))
```

## AccountingLotProcessing

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:135`.

### HR.PeopleBudget.Library.SharedDomain.Entities.AccountingLotProcessing

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/AccountingLotProcessing.cs:11`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Month` | `int` |  |  | 13 |
| `Year` | `int` |  |  | 15 |
| `Mode` | `EAccountingLotProcessingMode` |  |  | 17 |
| `Status` | `EAccountingLotProcessingStatus` |  |  | 19 |
| `AccountingLots` | `IEnumerable<AccountingLotProcessingProgress>` |  |  | 21 |
| `AccountingLot` | `AccountingLotProcessingProgress` | [BsonDefaultValue(null)] |  | 23 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.AccountingLotProcessing

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/AccountingLotProcessing.cs:9`. Bases: `AccountingLotProcessingEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Month") .Ascending("Status") .Ascending("Year") .Ascending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("AccountingLot._id"))
```

## AccountingLotProcessingIds

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:151`.

### HR.PeopleBudget.Library.SharedDomain.Entities.AccountingLotProcessingIds

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/AccountingLotProcessingIds.cs:7`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `AccountingLotId` | `Guid` |  |  | 10 |
| `AccountingEntryId` | `Guid` |  |  | 12 |
| `EmployeeId` | `Guid?` |  |  | 14 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("AccountingEntryId") .Ascending("AccountingLotId") .Ascending("EmployeeId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("AccountingLotId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## AuthorizationUsePersonalDataLog

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:169`.

Entidade nao localizada nos repositorios auditados; nao inferir o formato dos documentos.

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

## BenefitPlan

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:178`.

### HR.PeopleBudget.Library.SharedDomain.Entities.BenefitPlan

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/BenefitPlan.cs:10`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SupplierName` | `string` |  |  | 50 |
| `Type` | `EBenefitPlanType` | [BsonDefaultValue(EBenefitPlanType.Benefit)] | Type of the benefit plan (Benefit or Additional). Immutable after creation to preserve historical integrity. | 56 |
| `Plans` | `List<Plan>` |  |  | 59 |
| `JobsVariableRemuneration` | `bool` | [BsonDefaultValue(false)] |  | 61 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

## Billing

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:187`.

### HR.PeopleBudget.Library.SharedDomain.Entities.Billing

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Billing.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CompanyGroupId` | `Guid` | [BsonDefaultValue(null)] |  | 10 |
| `ProcessType` | `EProcessType` | [BsonDefaultValue(null)] |  | 13 |
| `ProcessId` | `Guid` | [BsonDefaultValue(null)] |  | 16 |
| `ExecutionId` | `Guid?` | [BsonDefaultValue(null)] |  | 19 |
| `TotalConsumed` | `long` | [BsonDefaultValue(null)] |  | 22 |
| `ProcessingDate` | `DateTime` | [BsonDefaultValue(null)] |  | 25 |
| `Month` | `int` | [BsonDefaultValue(null)] |  | 28 |
| `Year` | `int` | [BsonDefaultValue(null)] |  | 31 |
| `User` | `Guid` | [BsonDefaultValue(null)] |  | 34 |
| `StatusProcess` | `EStatusProcess` | [BsonDefaultValue(null)] |  | 38 |
| `IntegrationStatus` | `EIntegrationStatus` | [BsonDefaultValue(null)] |  | 42 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("ExecutionId") .Ascending("ProcessId"))
```

## BridgeEvent

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:197`.

### HR.PeopleBudget.Library.SharedDomain.Entities.BridgeEvent

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/BridgeEvent.cs:9`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `BudgetCycleId` | `Guid` | [BsonRequired] |  | 61 |
| `Type` | `EBridgeEventType` | [BsonDefaultValue(null)] |  | 64 |
| `BridgeEventTypeName` | `string` | [BsonDefaultValue(null)] | Denormalized display name from the bridge event type. | 70 |
| `BudgetAllocationId` | `Guid?` | [BsonDefaultValue(null)] | Optional reference to the budget allocation that originated this event. | 76 |
| `EmployerId` | `Guid?` | [BsonDefaultValue(null)] |  | 79 |
| `EstablishmentId` | `Guid?` | [BsonDefaultValue(null)] |  | 82 |
| `CostCenterId` | `Guid?` | [BsonDefaultValue(null)] |  | 85 |
| `ValueClassId` | `Guid?` | [BsonDefaultValue(null)] |  | 88 |
| `AccountingItemId` | `Guid?` | [BsonDefaultValue(null)] |  | 91 |
| `EmployeeId` | `Guid?` | [BsonDefaultValue(null)] | Employee reference. Optional — either EmployeeId or SimulationManagementJobId must be informed. | 97 |
| `SimulationManagementJobId` | `Guid?` | [BsonDefaultValue(null)] | Job vacancy reference. Optional — either EmployeeId or SimulationManagementJobId must be informed. | 103 |
| `LedgerAccountId` | `Guid?` | [BsonDefaultValue(null)] |  | 106 |
| `SimulationPlanningId` | `Guid?` | [BsonDefaultValue(null)] |  | 109 |
| `SimulationManagementId` | `Guid?` | [BsonDefaultValue(null)] |  | 112 |
| `ContextBudgetCycleId` | `Guid` | [BsonDefaultValue(null)] |  | 115 |
| `Year` | `int` | [BsonRequired] |  | 118 |
| `Month` | `int` | [BsonRequired] |  | 121 |
| `YearMonth` | `int` | [BsonRequired] |  | 124 |
| `ValueBefore` | `decimal` | [BsonDefaultValue(0)] | Salary mass value before this event. | 131 |
| `ValueCurrent` | `decimal` | [BsonDefaultValue(0)] | Current salary mass value after this event. | 137 |
| `Delta` | `decimal` | [BsonDefaultValue(0)] | Difference: ValueAfter - ValueBefore. | 143 |
| `CreatedBy` | `string` | [BsonDefaultValue(null)] | User who created this record. | 149 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>( indexKeys.Ascending("BudgetCycleId") .Ascending("Year") .Ascending("Month"), new CreateIndexOptions { Name = "IX_BridgeEvent_BudgetCycleIdYearMonth", Background = true } )
```

```csharp
new CreateIndexModel<BsonDocument>( indexKeys.Ascending("SimulationPlanningId") .Ascending("Year") .Ascending("Month") .Ascending("CostCenterId"), new CreateIndexOptions<BsonDocument> { Name = "IX_BridgeEvent_SimulationPlanningIdYearMonthCostCenterIdActive", Background = true, PartialFilterExpression = Builders<BsonDocument>.Filter.Eq("Active", true) } )
```

## BridgeEventTypeConfiguration

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:230`.

### HR.PeopleBudget.Library.SharedDomain.Entities.BridgeEventTypeConfiguration

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/BridgeEventTypeConfiguration.cs:10`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Type` | `EBridgeEventType` | [BsonDefaultValue(0)] | Unique numeric code of the bridge event type (1-99). | 25 |
| `Name` | `string` | [BsonDefaultValue(null)] | Display name of the bridge event type. | 31 |
| `Order` | `int` | [BsonDefaultValue(0)] | Display order in the bridge chart (waterfall). | 37 |
| `CreatedBy` | `string` | [BsonDefaultValue(null)] | User who created this record. | 43 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Type"), new CreateIndexOptions { Unique = true, Name = "IX_BridgeEventTypeConfiguration_Type_Unique" })
```

## BudgetAllocation

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:240`.

### HR.PeopleBudget.Library.SharedDomain.Entities.BudgetAllocation

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/BudgetAllocation.cs:13`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `BudgetCycleId` | `Guid?` | [BsonDefaultValue(null)] |  | 63 |
| `Year` | `int?` | [BsonDefaultValue(null)] |  | 66 |
| `Month` | `int?` | [BsonDefaultValue(null)] |  | 69 |
| `YearMonth` | `int?` | [BsonDefaultValue(null)] |  | 72 |
| `Type` | `EBudgetAllocationType?` | [BsonDefaultValue(null)] |  | 75 |
| `ManagerPersonId` | `Guid?` | [BsonDefaultValue(null)] |  | 78 |
| `VicePresidentPersonId` | `Guid?` | [BsonDefaultValue(null)] |  | 81 |
| `DepartmentId` | `Guid?` | [BsonDefaultValue(null)] |  | 84 |
| `DepartmentName` | `string` | [BsonDefaultValue(null)] |  | 87 |
| `CostCenterId` | `Guid?` | [BsonDefaultValue(null)] |  | 90 |
| `CostCenterCode` | `string` | [BsonDefaultValue(null)] |  | 93 |
| `CostCenterName` | `string` | [BsonDefaultValue(null)] |  | 96 |
| `AccountingItemId` | `Guid?` | [BsonDefaultValue(null)] |  | 99 |
| `AccountingItemName` | `string` | [BsonDefaultValue(null)] |  | 102 |
| `AccountingItemNumber` | `string` | [BsonDefaultValue(null)] |  | 105 |
| `ValueClassId` | `Guid?` | [BsonDefaultValue(null)] |  | 108 |
| `ValueClassName` | `string` | [BsonDefaultValue(null)] |  | 111 |
| `ValueClassNumber` | `string` | [BsonDefaultValue(null)] |  | 114 |
| `EmployerId` | `Guid?` | [BsonDefaultValue(null)] |  | 117 |
| `EmployerIdentificationMasked` | `string` | [BsonDefaultValue(null)] |  | 120 |
| `EmployerIdentificationNumber` | `string` | [BsonDefaultValue(null)] |  | 123 |
| `EmployerName` | `string` | [BsonDefaultValue(null)] |  | 126 |
| `EstablishmentId` | `Guid?` | [BsonDefaultValue(null)] |  | 129 |
| `EstablishmentBusinessName` | `string` | [BsonDefaultValue(null)] |  | 132 |
| `EstablishmentIdentificationMasked` | `string` | [BsonDefaultValue(null)] |  | 135 |
| `EstablishmentIdentificationNumber` | `string` | [BsonDefaultValue(null)] |  | 138 |
| `Grade` | `BudgetAllocationGrade` | [BsonDefaultValue(null)] |  | 141 |
| `CarrierLevelId` | `Guid?` | [BsonDefaultValue(null)] |  | 144 |
| `CareerLevelName` | `string` | [BsonDefaultValue(null)] |  | 147 |
| `FunctionId` | `Guid?` | [BsonDefaultValue(null)] |  | 150 |
| `FunctionName` | `string` | [BsonDefaultValue(null)] |  | 153 |
| `EmployeeId` | `Guid?` | [BsonDefaultValue(null)] |  | 156 |
| `EmployeeAdmissionDate` | `DateTime?` | [BsonDefaultValue(null)] |  | 159 |
| `EmployeeName` | `string` | [BsonDefaultValue(null)] |  | 162 |
| `EmployeeRegistration` | `string` | [BsonDefaultValue(null)] |  | 165 |
| `EmployeeHistoryId` | `Guid?` | [BsonDefaultValue(null)] |  | 168 |
| `CostCenterEmployeeId` | `Guid?` | [BsonDefaultValue(null)] |  | 171 |
| `CostCenterEmployeeCode` | `string` | [BsonDefaultValue(null)] |  | 174 |
| `CostCenterEmployeeName` | `string` | [BsonDefaultValue(null)] |  | 177 |
| `AccountingItemEmployeeId` | `Guid?` | [BsonDefaultValue(null)] |  | 180 |
| `AccountingItemEmployeeName` | `string` | [BsonDefaultValue(null)] |  | 183 |
| `AccountingItemEmployeeNumber` | `string` | [BsonDefaultValue(null)] |  | 186 |
| `ValueClassEmployeeId` | `Guid?` | [BsonDefaultValue(null)] |  | 189 |
| `ValueClassEmployeeName` | `string` | [BsonDefaultValue(null)] |  | 192 |
| `ValueClassEmployeeNumber` | `string` | [BsonDefaultValue(null)] |  | 195 |
| `Situation` | `EBudgetAllocationSituation?` | [BsonDefaultValue(null)] |  | 198 |
| `Category` | `EBudgetAllocationCategory?` | [BsonDefaultValue(null)] |  | 201 |
| `MonthlyBaseSalary` | `Money` | [BsonDefaultValue(null)] |  | 204 |
| `Accountings` | `ICollection<BudgetAllocationAccountingValueObject>` | [BsonDefaultValue(null)] |  | 207 |
| `AccountingsSummary` | `ICollection<BudgetAllocationAccountingSummary>` | [BsonDefaultValue(null)] |  | 210 |
| `BudgetCycleImportId` | `Guid?` | [BsonDefaultValue(null)] |  | 213 |
| `MonthlyProvison13` | `decimal?` | [BsonDefaultValue(null)] |  | 216 |
| `MonthlyProvisionVacation` | `decimal?` | [BsonDefaultValue(null)] |  | 219 |
| `SalaryUpdated` | `bool?` | [BsonDefaultValue(false)] |  | 222 |
| `Provision13Updated` | `bool?` | [BsonDefaultValue(false)] |  | 225 |
| `ProvisionVacationUpdated` | `bool?` | [BsonDefaultValue(false)] |  | 228 |
| `DismissalDate` | `DateTime?` | [BsonDefaultValue(null)] |  | 231 |
| `InitialMonthlyBaseSalaryValue` | `decimal?` | [BsonDefaultValue(null)] |  | 234 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.BudgetAllocation

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/BudgetAllocation.cs:9`. Bases: `BudgetAllocationEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>( Builders<BsonDocument>.IndexKeys .Ascending("Active") .Ascending("BudgetCycleId") .Ascending("Type") .Ascending("EmployerId") .Ascending("EstablishmentId") .Ascending("CostCenterId") .Ascending("AccountingItemId") .Ascending("ValueClassId") .Ascending("EmployeeId") .Ascending("Month") .Ascending("Year"), new CreateIndexOptions<BsonDocument> { Unique = true, Name = "IX_BudgetAllocation_Employee_Unique", PartialFilterExpression = new BsonDocument { { "EmployeeId", new BsonDocument("$type", "binData") }, { "DateCreated", new BsonDocument("$gte", currentDate) } } } )
```

```csharp
new CreateIndexModel<BsonDocument>( Builders<BsonDocument>.IndexKeys .Ascending("Active") .Ascending("BudgetCycleId") .Ascending("Type") .Ascending("EmployerId") .Ascending("EstablishmentId") .Ascending("CostCenterId") .Ascending("AccountingItemId") .Ascending("ValueClassId") .Ascending("Grade.PositionCode") .Ascending("Month") .Ascending("Year"), new CreateIndexOptions<BsonDocument> { Unique = true, Name = "IX_BudgetAllocation_Job_Unique", PartialFilterExpression = new BsonDocument { { "Grade.PositionCode", new BsonDocument("$type", "string") }, { "DateCreated", new BsonDocument("$gte", currentDate) } } } )
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("BudgetCycleId") .Descending("Year") .Descending("Month") .Descending("EstablishmentId") .Descending("CostCenterId") .Descending("AccountingItemId") .Descending("ValueClassId") .Descending("EmployeeId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("YearMonth"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("BudgetCycleId") .Descending("Year") .Descending("Month") .Descending("EstablishmentId") .Descending("CostCenterId") .Descending("AccountingItemId") .Descending("ValueClassId") .Descending("EmployeeId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Month") .Ascending("Year") .Ascending("BudgetCycleId") .Ascending("Active") .Ascending("_id"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("BudgetCycleId") .Ascending("Month") .Ascending("Year") .Ascending("Accountings.0") .Ascending("Accountings"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Month") .Ascending("Year") .Ascending("ValueClassId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Month") .Ascending("Year") .Ascending("BudgetCycleId") .Ascending("Active") .Ascending("CostCenterId") .Ascending("EmployerId") .Ascending("EstablishmentId") .Ascending("Type"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("BudgetCycleId") .Ascending("CostCenterId") .Ascending("EmployerId") .Ascending("EstablishmentId") .Ascending("YearMonth"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("BudgetCycleId") .Ascending("Month") .Ascending("Type") .Ascending("Year"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Month") .Ascending("Year") .Ascending("BudgetCycleId") .Ascending("EmployeeId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("BudgetCycleId") .Ascending("Active") .Ascending("Month") .Ascending("Year") .Ascending("Type") .Ascending("EmployerId") .Ascending("EstablishmentId") .Ascending("CostCenterId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("EmployeeId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("YearMonth") .Ascending("EstablishmentId") .Ascending("EmployerId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("BudgetCycleId") .Ascending("YearMonth") .Ascending("EmployerId") .Ascending("EstablishmentId") .Ascending("CostCenterId") .Ascending("AccoutingItemId") .Ascending("ValueClassId") .Ascending("EmployeeId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("Month") .Ascending("CostCenterId") .Ascending("AccountingItemId") .Ascending("ValueClassId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("BudgetCycleId") .Ascending("Month") .Ascending("CostCenterId") .Ascending("AccountingItemId") .Ascending("ValueClassId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("BudgetCycleId") .Ascending("Active") .Ascending("Month") .Ascending("Year") .Ascending("CostCenterId") .Ascending("AccountingItemId") .Ascending("ValueClassId") .Ascending("EmployerId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("BudgetCycleId") .Ascending("DepartmentId") .Ascending("EmployerId") .Ascending("EstablishmentId") .Ascending("YearMonth"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("BudgetCycleId") .Ascending("YearMonth") .Ascending("Situation") .Ascending("Type") .Ascending("EmployerId") .Ascending("EstablishmentId") .Ascending("CostCenterId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("BudgetCycleId") .Ascending("YearMonth") .Ascending("EmployerId") .Ascending("EstablishmentId") .Ascending("CostCenterEmployeeId") .Ascending("AccountingItemEmployeeId") .Ascending("ValueClassEmployeeId") .Ascending("EmployeeId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("BudgetCycleId") .Ascending("CostCenterEmployeeId") .Ascending("EmployerId") .Ascending("EstablishmentId") .Ascending("Type") .Ascending("Situation") .Ascending("YearMonth"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("BudgetCycleId") .Ascending("YearMonth") .Ascending("CostCenterEmployeeId") .Ascending("Type") .Ascending("Situation"))
```

## BudgetAllocationAccounting

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:458`.

### HR.PeopleBudget.Library.SharedDomain.Entities.BudgetAllocationAccounting

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/BudgetAllocationAccounting.cs:10`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `BudgetAllocationId` | `Guid` | [BsonDefaultValue(null)] |  | 61 |
| `BudgetCycleId` | `Guid?` | [BsonDefaultValue(null)] |  | 64 |
| `Year` | `int?` | [BsonDefaultValue(null)] |  | 67 |
| `Month` | `int?` | [BsonDefaultValue(null)] |  | 70 |
| `YearMonth` | `int?` | [BsonDefaultValue(null)] |  | 73 |
| `Type` | `EBudgetAllocationType?` | [BsonDefaultValue(null)] |  | 76 |
| `DepartmentId` | `Guid?` | [BsonDefaultValue(null)] |  | 79 |
| `DepartmentName` | `string` | [BsonDefaultValue(null)] |  | 82 |
| `CostCenterId` | `Guid?` | [BsonDefaultValue(null)] |  | 85 |
| `CostCenterCode` | `string` | [BsonDefaultValue(null)] |  | 88 |
| `CostCenterName` | `string` | [BsonDefaultValue(null)] |  | 91 |
| `AccountingItemId` | `Guid?` | [BsonDefaultValue(null)] |  | 94 |
| `AccountingItemName` | `string` | [BsonDefaultValue(null)] |  | 97 |
| `AccountingItemNumber` | `string` | [BsonDefaultValue(null)] |  | 100 |
| `ValueClassId` | `Guid?` | [BsonDefaultValue(null)] |  | 103 |
| `ValueClassName` | `string` | [BsonDefaultValue(null)] |  | 106 |
| `ValueClassNumber` | `string` | [BsonDefaultValue(null)] |  | 109 |
| `EmployerId` | `Guid?` | [BsonDefaultValue(null)] |  | 112 |
| `EmployerIdentificationMasked` | `string` | [BsonDefaultValue(null)] |  | 115 |
| `EmployerIdentificationNumber` | `string` | [BsonDefaultValue(null)] |  | 118 |
| `EmployerName` | `string` | [BsonDefaultValue(null)] |  | 121 |
| `EstablishmentId` | `Guid?` | [BsonDefaultValue(null)] |  | 124 |
| `EstablishmentBusinessName` | `string` | [BsonDefaultValue(null)] |  | 127 |
| `EstablishmentIdentificationMasked` | `string` | [BsonDefaultValue(null)] |  | 130 |
| `EstablishmentIdentificationNumber` | `string` | [BsonDefaultValue(null)] |  | 133 |
| `CarrierLevelId` | `Guid?` | [BsonDefaultValue(null)] |  | 136 |
| `CareerLevelName` | `string` | [BsonDefaultValue(null)] |  | 139 |
| `FunctionId` | `Guid?` | [BsonDefaultValue(null)] |  | 142 |
| `FunctionName` | `string` | [BsonDefaultValue(null)] |  | 145 |
| `EmployeeId` | `Guid?` | [BsonDefaultValue(null)] |  | 148 |
| `EmployeeAdmissionDate` | `DateTime?` | [BsonDefaultValue(null)] |  | 151 |
| `EmployeeName` | `string` | [BsonDefaultValue(null)] |  | 154 |
| `EmployeeRegistration` | `string` | [BsonDefaultValue(null)] |  | 157 |
| `Situation` | `EBudgetAllocationSituation?` | [BsonDefaultValue(null)] |  | 160 |
| `LedgerAccountId` | `Guid` | [BsonDefaultValue(null)] |  | 163 |
| `LedgerAccountCode` | `string` | [BsonDefaultValue(null)] |  | 166 |
| `LedgerAccountName` | `string` | [BsonDefaultValue(null)] |  | 169 |
| `Money` | `Money` | [BsonDefaultValue(null)] |  | 172 |
| `AccountingLotId` | `Guid?` | [BsonDefaultValue(null)] |  | 175 |
| `AccountingEntryId` | `Guid?` | [BsonDefaultValue(null)] |  | 178 |
| `AccountingEntryDetailId` | `Guid?` | [BsonDefaultValue(null)] |  | 181 |
| `BudgetCycleImportId` | `Guid?` | [BsonDefaultValue(null)] |  | 184 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("BudgetAllocationId") .Ascending("LedgerAccountId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("BudgetCycleId") .Ascending("YearMonth") .Ascending("EmployerId") .Ascending("EstablishmentId") .Ascending("LedgerAccountId") .Ascending("Type"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("BudgetCycleId") .Ascending("YearMonth") .Ascending("EmployerId") .Ascending("EstablishmentId") .Ascending("CostCenterId") .Ascending("LedgerAccountId") .Ascending("Type"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("BudgetCycleId") .Ascending("Year") .Ascending("Month") .Ascending("AccountingLotId") .Ascending("AccountingEntryId") .Ascending("AccountingEntryDetailId"))
```

## BudgetCycle

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:490`.

### HR.PeopleBudget.Library.SharedDomain.Entities.BudgetCycle

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/BudgetCycle.cs:11`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CompanyGroupId` | `Guid?` | [BsonDefaultValue(null)] |  | 13 |
| `Name` | `string` | [BsonDefaultValue(null)] |  | 15 |
| `StartDate` | `DateTime` | [BsonDefaultValue(null)] |  | 17 |
| `EndDate` | `DateTime` | [BsonDefaultValue(null)] |  | 19 |
| `Situation` | `EBudgetSituation` | [BsonDefaultValue(null)] |  | 21 |
| `Type` | `EBudgetType` | [BsonDefaultValue(null)] |  | 23 |
| `Status` | `EBudgetCycleStatus` | [BsonDefaultValue(null)] |  | 25 |
| `Steps` | `IEnumerable<BudgetCycleStep>` | [BsonDefaultValue(null)] |  | 27 |
| `Released` | `bool` | [BsonDefaultValue(null)] |  | 29 |
| `BudgetPremiseGroupId` | `Guid` | [BsonDefaultValue(null)] |  | 31 |
| `ContextBudgetCycleId` | `Guid?` | [BsonDefaultValue(null)] |  | 33 |
| `ReferenceBaseId` | `Guid?` | [BsonDefaultValue(null)] |  | 35 |
| `SimulationPlanningId` | `Guid?` | [BsonDefaultValue(null)] |  | 37 |
| `SimulationManagementId` | `Guid?` | [BsonDefaultValue(null)] |  | 39 |
| `IsCheckingAccountCalculated` | `bool` | [BsonDefaultValue(false)] |  | 41 |
| `IsCheckingAccountCalculationFinished` | `bool` | [BsonDefaultValue(false)] |  | 43 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.BudgetCycle

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/BudgetCycle.cs:7`. Bases: `BudgetCycleEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("Situation") .Descending("Status") .Descending("Released") .Descending("EndDate"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Type") .Descending("StartDate"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("CompanyGroupId") .Ascending("Type"))
```

## BudgetCycleControlsLocks

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:509`.

### HR.PeopleBudget.Library.SharedDomain.Entities.BudgetCycleControlsLocks

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/BudgetCycleControlsLocks.cs:7`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `BudgetCycleId` | `Guid` | [BsonDefaultValue(null)] |  | 9 |
| `HeadCount` | `bool` | [BsonDefaultValue(true)] |  | 11 |
| `SalaryMass` | `bool` | [BsonDefaultValue(true)] |  | 13 |
| `RequestGreaterThanBudget` | `bool` | [BsonDefaultValue(false)] |  | 15 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

## BudgetCycleImport

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:518`.

### HR.PeopleBudget.Library.SharedDomain.Entities.BudgetCycleImport

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/BudgetCycleImport.cs:13`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `BudgetCycleId` | `Guid` | [BsonDefaultValue(null)] |  | 15 |
| `FileId` | `Guid` | [BsonDefaultValue(null)] |  | 17 |
| `FileName` | `string` | [BsonDefaultValue(null)] |  | 19 |
| `PersonId` | `Guid` | [BsonDefaultValue(null)] |  | 21 |
| `Date` | `DateTime` | [BsonDefaultValue(null)] |  | 23 |
| `Status` | `EBudgetCycleImportStatus` | [BsonDefaultValue(null)] |  | 25 |
| `Progress` | `int` | [BsonDefaultValue(null)] |  | 27 |
| `ValidationProcessedBytes` | `long` | [BsonDefaultValue(null)] |  | 29 |
| `ImportationProcessedBytes` | `long` | [BsonDefaultValue(null)] |  | 31 |
| `TotalBytes` | `long` | [BsonDefaultValue(null)] |  | 33 |
| `ValidationProcessedLines` | `int` | [BsonDefaultValue(null)] |  | 35 |
| `ImportationProcessedLines` | `int` | [BsonDefaultValue(null)] |  | 37 |
| `TotalLines` | `int` | [BsonDefaultValue(null)] |  | 39 |
| `HeaderColumns` | `string` | [BsonDefaultValue(null)] |  | 41 |
| `LastImportationUpdate` | `DateTime?` |  |  | 43 |
| `TotalCanceled` | `int?` | [BsonDefaultValue(0)] |  | 44 |
| `CancelExecution` | `bool?` | [BsonDefaultValue(false)] |  | 46 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.BudgetCycleImport

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/BudgetCycleImport.cs:10`. Bases: `BudgetCycleImportEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

## BudgetCycleImportError

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:527`.

### HR.PeopleBudget.Library.SharedDomain.Entities.BudgetCycleImportError

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/BudgetCycleImportError.cs:6`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `BudgetCycleImportId` | `Guid` |  |  | 17 |
| `LineNumber` | `int` |  |  | 18 |
| `Message` | `string` |  |  | 19 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("BudgetCycleImportId") .Ascending("Active") .Ascending("LineNumber"))
```

## BudgetPremise

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:539`.

### HR.PeopleBudget.Library.SharedDomain.Entities.BudgetPremise

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/BudgetPremise.cs:10`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Name` | `string` | [BsonDefaultValue(null)] |  | 12 |
| `StartDate` | `DateTime` | [BsonDefaultValue(null)] |  | 14 |
| `EndDate` | `DateTime?` | [BsonDefaultValue(null)] |  | 16 |
| `Format` | `EBudgetPremiseFormat` | [BsonDefaultValue(null)] |  | 18 |
| `Type` | `EBudgetPremiseType` | [BsonDefaultValue(null)] |  | 20 |
| `Description` | `string` | [BsonDefaultValue(null)] |  | 22 |
| `CalculationDescription` | `string` | [BsonDefaultValue(null)] |  | 24 |
| `CalculationType` | `EBudgetPremiseFormulaType` | [BsonDefaultValue(null)] |  | 26 |
| `FormulatorLedgerAccounts` | `IEnumerable<FormulatorLedgerAccount>` | [BsonDefaultValue(null)] |  | 28 |
| `RoadmapId` | `Guid?` | [BsonDefaultValue(null)] |  | 30 |
| `EnableBridge` | `bool` | [BsonDefaultValue(false)] |  | 32 |
| `BridgeEventType` | `EBridgeEventType?` | [BsonDefaultValue(null)] |  | 34 |
| `ConciliationEventType` | `EConciliationEventType?` | [BsonDefaultValue(null)] |  | 36 |
| `ConciliationEventSubType` | `EConciliationEventSubType?` | [BsonDefaultValue(null)] |  | 38 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.BudgetPremise

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/BudgetPremise.cs:12`. Bases: `BudgetPremiseEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

## BudgetPremiseGroup

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:548`.

### HR.PeopleBudget.Library.SharedDomain.Entities.BudgetPremiseGroup

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/BudgetPremiseGroup.cs:10`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Name` | `string` | [BsonDefaultValue(null)] |  | 12 |
| `StartDate` | `DateTime` | [BsonDefaultValue(null)] |  | 14 |
| `EndDate` | `DateTime?` | [BsonDefaultValue(null)] |  | 16 |
| `Description` | `string` | [BsonDefaultValue(null)] |  | 18 |
| `BudgetPremiseRecipes` | `IEnumerable<BudgetPremiseRecipes>` | [BsonDefaultValue(null)] |  | 20 |
| `RoadmapId` | `Guid?` | [BsonDefaultValue(null)] |  | 22 |
| `RoadmapName` | `string` | [BsonDefaultValue(null)] |  | 24 |
| `Synchronized` | `bool?` | [BsonDefaultValue(null)] |  | 26 |
| `SyncErrors` | `string[]` | [BsonDefaultValue(null)] |  | 28 |
| `NumberOfSynchronizationAttempts` | `int` | [BsonDefaultValue(0)] |  | 31 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.BudgetPremiseGroup

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/BudgetPremiseGroup.cs:8`. Bases: `BudgetPremiseGroupEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

## BudgetStep

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:557`.

### HR.PeopleBudget.Library.SharedDomain.Entities.BudgetStep

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/BudgetStep.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Name` | `string` | [BsonDefaultValue(null)] |  | 10 |
| `Description` | `string` | [BsonDefaultValue(null)] |  | 13 |
| `Type` | `EBudgetStepType?` | [BsonDefaultValue(null)] |  | 16 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.BudgetStep

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/BudgetStep.cs:11`. Bases: `BudgetStepEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

## CarrierLevel

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:566`.

### HR.PeopleBudget.Library.SharedDomain.Entities.CarrierLevel

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/CarrierLevel.cs:7`. Bases: `EntityHRPlatform`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Code` | `string` | [BsonDefaultValue(null)] |  | 9 |
| `Name` | `string` | [BsonDefaultValue(null)] |  | 11 |
| `EmployerId` | `Guid` |  |  | 13 |
| `HRPlatformEmployerId` | `Guid?` | [BsonDefaultValue(null)] |  | 14 |

Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.CarrierLevel

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/CarrierLevel.cs:6`. Bases: `CarrierLevelEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### PeopleBudget.Worker.Domain.Entities.CarrierLevel

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.Domain/Entities/CarrierLevel.cs:6`. Bases: `CarrierLevelEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("HRPlatformId") .Descending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

## CompanyGroup

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:580`.

### HR.PeopleBudget.Library.SharedDomain.Entities.CompanyGroup

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/CompanyGroup.cs:9`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Name` | `string` | [BsonDefaultValue(null)] |  | 11 |
| `Employers` | `IEnumerable<Guid>` | [BsonDefaultValue(null)] |  | 13 |
| `Establishments` | `IEnumerable<Guid>` |  |  | 15 |
| `Global` | `bool?` | [BsonDefaultValue(false)] |  | 16 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.CompanyGroup

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/CompanyGroup.cs:7`. Bases: `CompanyGroupEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

## CompositionLedgerAccount

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:589`.

### HR.PeopleBudget.Library.SharedDomain.Entities.CompositionLedgerAccount

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/CompositionLedgerAccount.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CompanyGroupId` | `Guid` |  |  | 10 |
| `Name` | `string` |  |  | 12 |
| `Type` | `ECompositionLedgerAccountType` |  |  | 14 |
| `LedgerAccountIds` | `ICollection<Guid>` |  |  | 16 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

## ConciliationEvent

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:598`.

### HR.PeopleBudget.Library.SharedDomain.Entities.ConciliationEvent

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/ConciliationEvent.cs:9`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `BudgetCycleId` | `Guid` | [BsonRequired] |  | 151 |
| `Type` | `EConciliationEventType` |  |  | 154 |
| `ConciliationEventTypeName` | `string` |  |  | 156 |
| `SubType` | `EConciliationEventSubType` | [BsonDefaultValue(null)] |  | 158 |
| `ConciliationEventSubTypeName` | `string` | [BsonDefaultValue(null)] |  | 161 |
| `BudgetAllocationId` | `Guid?` | [BsonDefaultValue(null)] |  | 164 |
| `EmployerId` | `Guid?` | [BsonDefaultValue(null)] |  | 167 |
| `EstablishmentId` | `Guid?` | [BsonDefaultValue(null)] |  | 170 |
| `CostCenterId` | `Guid?` | [BsonDefaultValue(null)] |  | 173 |
| `ValueClassId` | `Guid?` | [BsonDefaultValue(null)] |  | 176 |
| `AccountingItemId` | `Guid?` | [BsonDefaultValue(null)] |  | 179 |
| `EmployeeId` | `Guid?` | [BsonDefaultValue(null)] |  | 182 |
| `SimulationManagementJobId` | `Guid?` | [BsonDefaultValue(null)] |  | 185 |
| `LedgerAccountId` | `Guid?` | [BsonDefaultValue(null)] |  | 188 |
| `SimulationPlanningId` | `Guid?` | [BsonDefaultValue(null)] |  | 191 |
| `SimulationManagementId` | `Guid?` | [BsonDefaultValue(null)] |  | 194 |
| `BudgetCycleSimulationId` | `Guid` | [BsonDefaultValue(null)] |  | 197 |
| `Year` | `int` | [BsonRequired] |  | 200 |
| `Month` | `int` | [BsonRequired] |  | 203 |
| `YearMonth` | `int` | [BsonRequired] |  | 206 |
| `Value` | `decimal` | [BsonDefaultValue(0)] |  | 209 |
| `CreatedBy` | `string` | [BsonDefaultValue(null)] |  | 212 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>( indexKeys.Ascending("SimulationPlanningId") .Ascending("BudgetCycleId") .Ascending("EmployeeId") .Ascending("Type") .Ascending("Year") .Ascending("Month"), new CreateIndexOptions<BsonDocument> { Name = "IX_ConciliationEvent_SimulationPlanningIdBudgetCycleIdEmployeeIdTypeYearMonth", Background = true, PartialFilterExpression = Builders<BsonDocument>.Filter.Exists("SimulationPlanningId", true) } )
```

```csharp
new CreateIndexModel<BsonDocument>( indexKeys.Ascending("SimulationManagementId") .Ascending("BudgetCycleId") .Ascending("EmployeeId") .Ascending("Type") .Ascending("Year") .Ascending("Month"), new CreateIndexOptions<BsonDocument> { Name = "IX_ConciliationEvent_SimulationManagementIdBudgetCycleIdEmployeeIdTypeYearMonth", Background = true, PartialFilterExpression = Builders<BsonDocument>.Filter.Exists("SimulationManagementId", true) } )
```

```csharp
new CreateIndexModel<BsonDocument>( indexKeys.Ascending("BudgetCycleId") .Ascending("Year") .Ascending("Month"), new CreateIndexOptions<BsonDocument> { Name = "IX_ConciliationEvent_BudgetCycleIdYearMonth", Background = true } )
```

## CostCenter

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:646`.

### HR.PeopleBudget.Library.SharedDomain.Entities.CostCenter

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/CostCenter.cs:7`. Bases: `EntityHRPlatform`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CompanyGroupId` | `Guid` |  |  | 9 |
| `EmployerId` | `Guid?` | [BsonDefaultValue(null)] |  | 11 |
| `Code` | `string` | [BsonDefaultValue(null)] |  | 14 |
| `Name` | `string` | [BsonDefaultValue(null)] |  | 17 |

Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.CostCenter

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/CostCenter.cs:6`. Bases: `CostCenterEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### PeopleBudget.Worker.Domain.Entities.CostCenter

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.Domain/Entities/CostCenter.cs:6`. Bases: `CostCenterEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("HRPlatformId") .Descending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Code") .Ascending("CompanyGroupId") .Ascending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("_id") .Ascending("Active") .Ascending("Code"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("_id") .Ascending("CompanyGroupId") .Ascending("Active") .Ascending("Code"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("_id") .Ascending("Active") .Ascending("EmployerId") .Ascending("Code"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("_id") .Ascending("CompanyGroupId") .Ascending("Active") .Ascending("EmployerId") .Ascending("Code"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("Code") .Ascending("Name") .Ascending("CompanyGroupId") .Ascending("EmployerId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Code") .Ascending("Active") .Ascending("Name") .Ascending("_id"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("_id") .Ascending("Name") .Ascending("Active") .Ascending("Code") .Ascending("CompanyGroupId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("CompanyGroupId") .Ascending("EmployerId") .Ascending("Code") .Ascending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("CompanyGroupId") .Ascending("Code") .Ascending("Active"))
```

## CostCenterGroup

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:710`.

### HR.PeopleBudget.Library.SharedDomain.Entities.CostCenterGroup

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/CostCenterGroup.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CompanyGroupId` | `Guid` | [BsonDefaultValue(null)] |  | 10 |
| `ParentGroupId` | `Guid?` | [BsonDefaultValue(null)] |  | 13 |
| `Name` | `string` | [BsonDefaultValue(null)] |  | 16 |
| `ManagerId` | `Guid?` | [BsonDefaultValue(null)] |  | 19 |
| `ApproverIds` | `List<Guid>` | [BsonDefaultValue(null)] |  | 22 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("CompanyGroupId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("DateUpdated"))
```

## CostCenterGroupCostCenter

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:724`.

### HR.PeopleBudget.Library.SharedDomain.Entities.CostCenterGroupCostCenter

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/CostCenterGroupCostCenter.cs:6`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CostCenterGroupId` | `Guid` |  |  | 8 |
| `CostCenterId` | `Guid` |  |  | 10 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("CostCenterGroupId") .Ascending("CostCenterId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("CostCenterId") .Ascending("CostCenterGroupId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("CostCenterGroupId") .Ascending("Active") .Ascending("CostCenterId"))
```

## CostCenterGroupImport

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:744`.

### HR.PeopleBudget.Library.SharedDomain.Entities.CostCenterGroupImport

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/CostCenterGroupImport.cs:7`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CompanyGroupId` | `Guid` |  |  | 9 |
| `FileId` | `Guid` |  |  | 10 |
| `FileName` | `string` |  |  | 11 |
| `Status` | `EBudgetCycleImportStatus` |  |  | 12 |
| `PersonId` | `Guid` |  |  | 13 |
| `Progress` | `int` |  |  | 14 |
| `ValidationProcessedBytes` | `long` |  |  | 15 |
| `ValidationProcessedLines` | `int` |  |  | 16 |
| `ImportationProcessedBytes` | `long` |  |  | 17 |
| `ImportationProcessedLines` | `int` |  |  | 18 |
| `LineNumber` | `int` |  |  | 19 |
| `StartByte` | `long` |  |  | 20 |
| `TotalBytes` | `long` |  |  | 21 |
| `TotalLines` | `int` |  |  | 22 |
| `ControlType` | `EMessageImportControlType` |  |  | 23 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("CostCenterGroupId") .Ascending("CostCenterId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("CostCenterId") .Ascending("CostCenterGroupId"))
```

## CostCenterGroupImportLine

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:761`.

### HR.PeopleBudget.Library.SharedDomain.Entities.CostCenterGroupImportLine

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/CostCenterGroupImportLine.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CostCenterGroupImportId` | `Guid` | [BsonDefaultValue(null)] |  | 10 |
| `LineType` | `ECostCenterGroupImportLineType` | [BsonDefaultValue(null)] |  | 13 |
| `Name` | `string` | [BsonDefaultValue(null)] |  | 16 |
| `LevelNameParent` | `string` | [BsonDefaultValue(null)] |  | 19 |
| `CostCenterCode` | `string` | [BsonDefaultValue(null)] |  | 22 |
| `CostCenterEmployerCNPJ` | `string` | [BsonDefaultValue(null)] |  | 25 |
| `Approver` | `string` | [BsonDefaultValue(null)] |  | 28 |
| `EstablishmentCode` | `string` | [BsonDefaultValue(null)] |  | 31 |
| `ReadyToImport` | `bool` | [BsonDefaultValue(null)] |  | 34 |
| `LineNumber` | `int` | [BsonDefaultValue(null)] |  | 37 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("CostCenterGroupImportId") .Ascending("LineType") .Ascending("LevelNameParent") .Ascending("LineNumber"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("CostCenterCode") .Ascending("CostCenterGroupImportId") .Ascending("LevelNameParent"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("CostCenterGroupImportId") .Ascending("LineType") .Ascending("Name") .Ascending("LevelNameParent"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("CostCenterGroupImportId") .Ascending("LineType") .Ascending("_id"))
```

## Department

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:789`.

### HR.PeopleBudget.Library.SharedDomain.Entities.Department

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Department.cs:8`. Bases: `EntityHRPlatformHistory`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Code` | `string` | [BsonDefaultValue(null)] |  | 33 |
| `Name` | `string` | [BsonDefaultValue(null)] |  | 36 |
| `DepartamentGradeAvalaible` | `int` | [BsonDefaultValue(null)] |  | 39 |
| `DepartamentGradeLimit` | `int` | [BsonDefaultValue(null)] |  | 42 |
| `CostCenterId` | `Guid?` | [BsonDefaultValue(null)] |  | 45 |
| `ParentCode` | `string` | [BsonDefaultValue(null)] |  | 48 |
| `ParentId` | `Guid?` | [BsonDefaultValue(null)] |  | 51 |
| `Identification` | `Identification` | [BsonDefaultValue(null)] |  | 54 |
| `EmployerId` | `Guid` |  |  | 57 |
| `EstablishmentId` | `Guid?` | [BsonDefaultValue(null)] |  | 59 |
| `HRPlatformEmployerId` | `Guid?` | [BsonDefaultValue(null)] |  | 62 |
| `HRPlatformEstablishmentId` | `Guid?` | [BsonDefaultValue(null)] |  | 65 |

Campos herdados de `EntityHRPlatformHistory` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatformHistory.cs:9`): `HRLastHistoryId: Guid?`.


Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.Department

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/Department.cs:6`. Bases: `DepartmentEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### PeopleBudget.Worker.Domain.Entities.Department

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.Domain/Entities/Department.cs:7`. Bases: `DepartmentEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("HRPlatformId") .Descending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Code") .Ascending("HRPlatformEmployerId") .Ascending("Active") .Ascending("HRPlatformId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("_id") .Ascending("Active") .Ascending("CostCenterId") .Ascending("EmployerId") .Ascending("EstablishmentId") .Ascending("Code"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("_id") .Ascending("Active") .Ascending("EmployerId") .Ascending("EstablishmentId") .Ascending("Code"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("_id") .Ascending("Active") .Ascending("Code") .Ascending("CostCenterId") .Ascending("EmployerId") .Ascending("Name"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("CostCenterId") .Ascending("_id"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("_id") .Ascending("EmployerId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("CostCenterId") .Ascending("EmployerId") .Ascending("_id"))
```

## DepartmentHistory

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:839`.

### HR.PeopleBudget.Library.SharedDomain.Entities.DepartmentHistory

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/DepartmentHistory.cs:9`. Bases: `Department`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `ParentEntityId` | `Guid` |  |  | 11 |

Campos herdados de `Department` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Department.cs:8`): `Code: string`, `Name: string`, `DepartamentGradeAvalaible: int`, `DepartamentGradeLimit: int`, `CostCenterId: Guid?`, `ParentCode: string`, `ParentId: Guid?`, `Identification: Identification`, `EmployerId: Guid`, `EstablishmentId: Guid?`, `HRPlatformEmployerId: Guid?`, `HRPlatformEstablishmentId: Guid?`.


Campos herdados de `EntityHRPlatformHistory` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatformHistory.cs:9`): `HRLastHistoryId: Guid?`.


Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("ParentEntityId"))
```

## Dependent

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:850`.

### HR.PeopleBudget.Library.SharedDomain.Entities.Dependent

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Dependent.cs:10`. Bases: `EntityHRPlatformHistory`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Identification` | `Identification` |  |  | 14 |
| `Name` | `string` | [SgdpData(true, SgdpDataTypes.Empty, true, false)]      [SgdpPurpose(SgdpClassification.CONSENTMENT, "Usado identificar o dependente da pessoa pelo nome")]      [SgdpDescription("Nome do dependente da pessoa")] |  | 16 |
| `BirthDate` | `DateTime?` | [SgdpData(true, SgdpDataTypes.Empty, true, false)]      [SgdpPurpose(SgdpClassification.CONSENTMENT, "Usado para conhecimento da data de nascimento do dependente da pessoa")]      [SgdpDescription("Data de nascimento do dependente da pessoa")] |  | 21 |
| `IncomeTaxDeduction` | `bool` |  |  | 26 |
| `FamilySalary` | `bool` |  |  | 27 |
| `Inability` | `bool` |  |  | 28 |
| `EmployerId` | `Guid` |  |  | 29 |
| `EmployeeId` | `Guid` |  |  | 30 |
| `DependentType` | `DependentTypeEnum` |  |  | 31 |
| `HRPlatformEmployerId` | `Guid?` | [BsonDefaultValue(null)] |  | 32 |
| `HRPlatformEmployeeId` | `Guid?` | [BsonDefaultValue(null)] |  | 34 |

Campos herdados de `EntityHRPlatformHistory` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatformHistory.cs:9`): `HRLastHistoryId: Guid?`.


Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Worker.Product.Domain.Entities.Dependent

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-product/PeopleBudget.Worker.Product.Domain/Entities/Dependent.cs:11`. Bases: `DependentEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `IdentificationNumber` | `string` | [SgdpData(true, SgdpDataTypes.CPF, true, true)]      [SgdpPurpose(SgdpClassification.CONSENTMENT, "Usado para identificar a pessoa")]      [SgdpDescription("Número da identificação da pessoa")]      [BsonIgnore] |  | 24 |
### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("HRPlatformId") .Descending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DependentType") .Ascending("HRPlatformEmployeeId") .Ascending("HRPlatformEmployerId") .Ascending("Active") .Ascending("Name") .Ascending("BirthDate") .Ascending("HRPlatformId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("EmployeeId") .Ascending("Active") .Ascending("Identification.Masked"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("EmployeeId") .Ascending("Active") .Ascending("Identification.Number"))
```

## DependentHistory

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:880`.

### HR.PeopleBudget.Library.SharedDomain.Entities.DependentHistory

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/DependentHistory.cs:9`. Bases: `Dependent`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `ParentEntityId` | `Guid` |  |  | 11 |

Campos herdados de `Dependent` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Dependent.cs:10`): `Identification: Identification`, `Name: string`, `BirthDate: DateTime?`, `IncomeTaxDeduction: bool`, `FamilySalary: bool`, `Inability: bool`, `EmployerId: Guid`, `EmployeeId: Guid`, `DependentType: DependentTypeEnum`, `HRPlatformEmployerId: Guid?`, `HRPlatformEmployeeId: Guid?`.


Campos herdados de `EntityHRPlatformHistory` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatformHistory.cs:9`): `HRLastHistoryId: Guid?`.


Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("ParentEntityId"))
```

## Employee

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:891`.

### HR.PeopleBudget.Library.SharedDomain.Entities.Employee

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Employee.cs:11`. Bases: `EntityHRPlatformHistory`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `DisabilityQuota` | `string` | [BsonDefaultValue(null)]      [SgdpData(true, SgdpDataTypes.Empty, true, false)]      [SgdpPurpose(SgdpClassification.CONSENTMENT, "Usado para conhecimento se o funcionário preenche cota de pessoas com deficiência")]      [SgdpDescription("Funcionário preenche cota de pessoas com deficiência")] | Informa se o trabalhador preenche cota de pessoas com deficiencia | 17 |
| `Retiree` | `string` | [BsonDefaultValue(null)]      [SgdpData(true, SgdpDataTypes.Empty, true, false)]      [SgdpPurpose(SgdpClassification.CONSENTMENT, "Usado para conhecimento de indicativo de funcionário aposentado")]      [SgdpDescription("Indicativo de funcionário aposentado")] | Indicativo de trabalhador aposentado | 25 |
| `Registration` | `string` | [BsonDefaultValue(null)]      [SgdpData(true, SgdpDataTypes.Empty, true, false)]      [SgdpPurpose(SgdpClassification.CONSENTMENT, "Usado para identificar o funcionário")]      [SgdpDescription("Número da identificação do funcionário")] | Matricula do trabalhador | 33 |
| `EmployerId` | `Guid` | [BsonDefaultValue(null)] | Identificador do empregador | 41 |
| `TaxAllotmentId` | `Guid` | [BsonDefaultValue(null)] | Identificador da lotacao tributaria | 46 |
| `EstablishmentId` | `Guid` | [BsonDefaultValue(null)] | Identificador do estabelecimento | 51 |
| `AllocationId` | `Guid` | [BsonDefaultValue(null)] | Identificador do departamento | 56 |
| `PersonId` | `Guid` | [BsonDefaultValue(null)] | Identificdador da pessoa | 61 |
| `SyndicateId` | `Guid` | [BsonDefaultValue(null)] | Identificador do sindicato | 66 |
| `LaborRegimeType` | `short` | [BsonDefaultValue(null)] | Tipo de regime trabalhista | 71 |
| `SocialSecurityType` | `short` | [BsonDefaultValue(null)] | Tipo de regime previdenciario | 76 |
| `Admission` | `Admission` | [BsonDefaultValue(null)] | Informacoes de Trabalhador Celetista | 81 |
| `WorkRegime` | `short` | [BsonDefaultValue(null)] | Identifica o regime de jornada do empregado | 86 |
| `ActivityNature` | `short` | [BsonDefaultValue(null)] | Natureza da atividade | 91 |
| `GuaranteeFund` | `GuaranteeFund` | [BsonDefaultValue(null)] | Informacoes do Fundo de Garantia do Tempo de Servico - FGTS | 96 |
| `FunctionId` | `Guid` | [BsonDefaultValue(null)] | Identificador da funcao | 101 |
| `EmployeeCategory` | `int` | [BsonDefaultValue(null)] | Ccodigo da categoria do trabalhador | 106 |
| `Remuneration` | `Remuneration` | [BsonDefaultValue(null)] | Informacoes da remuneracao e periodicidade de pagamento | 111 |
| `Duration` | `Duration` | [BsonDefaultValue(null)] | Duracao do Contrato de Trabalho | 116 |
| `WorkingHours` | `WorkingHours` | [BsonDefaultValue(null)] | Informacoes do Horario Contratual do Trabalhador | 121 |
| `DismissalDate` | `DateTime?` | [BsonDefaultValue(null)] | Data de demissao | 126 |
| `CostCenterId` | `Guid?` | [BsonDefaultValue(null)] | Codigo do centro de custo | 131 |
| `AccountingItemId` | `Guid?` | [BsonDefaultValue(null)] | Codigo do item contabil | 136 |
| `AccountingValueClassId` | `Guid?` | [BsonDefaultValue(null)] | Codigo da classe de valor contabil | 141 |
| `HRPlatformEmployerId` | `Guid?` | [BsonDefaultValue(null)] | Identificador do empregador na integracao com a Carol | 146 |
| `HRPlatformEstablishmentId` | `Guid?` | [BsonDefaultValue(null)] | Identificador do estabelecimento na integracao com a Carol | 151 |
| `CostCenterApportionment` | `List<CostCenterApportionment>` |  |  | 154 |

Campos herdados de `EntityHRPlatformHistory` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatformHistory.cs:9`): `HRLastHistoryId: Guid?`.


Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.Employee

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/Employee.cs:10`. Bases: `EmployeeEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### PeopleBudget.Worker.Domain.Entities.Employee

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.Domain/Entities/Employee.cs:9`. Bases: `EmployeeEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("HRPlatformId") .Descending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Registration") .Ascending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("PersonId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Registration") .Descending("EstablishmentId") .Descending("Active"))
```

## EmployeeAbsence

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:914`.

### HR.PeopleBudget.Library.SharedDomain.Entities.EmployeeAbsence

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/EmployeeAbsence.cs:7`. Bases: `EntityHRPlatform`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `EmployerId` | `Guid` | [BsonDefaultValue(null)] | Empregador | 12 |
| `EmployeeId` | `Guid` | [BsonDefaultValue(null)] | Trabalhador | 18 |
| `Registration` | `string` | [BsonDefaultValue(null)] | Matricula do trabalhador | 24 |
| `CategoryCode` | `string` | [BsonDefaultValue(null)] | Codigo da categoria do trabalhador -> Employee.EmployeeCategory | 30 |
| `ReasonCode` | `string` | [BsonDefaultValue(null)] | Codigo do motivo do afastamento | 36 |
| `AbsenceStartDate` | `DateTime?` | [BsonDefaultValue(null)] | Inicio do afastamento | 42 |
| `AbsenceEndDate` | `DateTime?` | [BsonDefaultValue(null)] | Termino do afastamento | 48 |
| `AcquisitionStartPeriod` | `DateTime?` | [BsonDefaultValue(null)] | Perido aquisitivo de ferias, inicial | 54 |
| `AcquisitionEndPeriod` | `DateTime?` | [BsonDefaultValue(null)] | Perido aquisitivo de ferias, final | 60 |
| `SameReason` | `bool` |  | Afastamento e mesmo motivo de afastamento anterior | 67 |
| `BeforeReasonCode` | `bool` | [BsonDefaultValue(null)] |  | 69 |
| `HRPlatformEmployerId` | `Guid` | [BsonDefaultValue(null)] | Empregador HR Platform | 75 |
| `HRPlatformEmployeeId` | `Guid` |  | Trabalhador HR Platform | 81 |

Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.EmployeeAbsence

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/EmployeeAbsence.cs:6`. Bases: `EmployeeAbsenceEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### PeopleBudget.Worker.Domain.Entities.EmployeeAbsence

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.Domain/Entities/EmployeeAbsence.cs:6`. Bases: `EmployeeAbsenceEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("HRPlatformId") .Descending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("AbsenceStartDate") .Ascending("HRPlatformEmployeeId") .Ascending("HRPlatformEmployerId") .Ascending("Active") .Ascending("HRPlatformId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformEmployeeId") .Ascending("HRPlatformEmployerId") .Ascending("Active") .Ascending("AbsenceEndDate") .Ascending("AbsenceStartDate"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("EmployeeId") .Ascending("EmployerId") .Ascending("Active") .Ascending("_id") .Ascending("AbsenceEndDate") .Ascending("AbsenceStartDate"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

## EmployeeBenefitPlan

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:947`.

### HR.PeopleBudget.Library.SharedDomain.Entities.EmployeeBenefitPlan

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/EmployeeBenefitPlan.cs:9`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `EmployeeBenefitPlanImportId` | `Guid` |  |  | 11 |
| `ImportDate` | `DateTime` |  |  | 12 |
| `EmployeeId` | `Guid` |  |  | 13 |
| `BenefitPlanId` | `Guid?` |  |  | 14 |
| `BenefitPlanCode` | `string` |  |  | 15 |
| `PurposeTableId` | `Guid?` |  |  | 16 |
| `DependentId` | `Guid?` |  |  | 17 |
| `Type` | `EBenefitPlanType?` |  |  | 18 |
| `StartPeriod` | `YearMonth` |  |  | 19 |
| `EndPeriod` | `YearMonth` |  |  | 20 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.EmployeeBenefitPlan

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/EmployeeBenefitPlan.cs:8`. Bases: `EmployeeBenefitPlanEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("BenefitPlanCode") .Ascending("DependentId") .Ascending("EmployeeId") .Ascending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("EmployeeId") .Ascending("PurposeTableId") .Ascending("Active") .Ascending("DependentId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("EmployeeId") .Ascending("Active") .Ascending("PurposeTableId"))
```

## EmployeeBenefitPlanImport

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:968`.

### HR.PeopleBudget.Library.SharedDomain.Entities.EmployeeBenefitPlanImport

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/EmployeeBenefitPlanImport.cs:9`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `FileId` | `Guid` |  |  | 11 |
| `FileName` | `string` |  |  | 13 |
| `PersonId` | `Guid` |  |  | 15 |
| `DeletePersonId` | `Guid?` |  |  | 17 |
| `Date` | `DateTime` |  |  | 19 |
| `Status` | `EEmployeeBenefitPlanImportStatus` |  |  | 21 |
| `Progress` | `int` |  |  | 23 |
| `ValidationProcessedBytes` | `long` |  |  | 25 |
| `ImportationProcessedBytes` | `long` |  |  | 27 |
| `TotalBytes` | `long` |  |  | 29 |
| `ValidationProcessedLines` | `int` |  |  | 31 |
| `ImportationProcessedLines` | `int` |  |  | 33 |
| `TotalLines` | `int` |  |  | 35 |
| `HeaderColumns` | `string` |  |  | 37 |
| `LastImportationUpdate` | `DateTime?` |  |  | 39 |
| `StartedAt` | `DateTime?` |  |  | 41 |
| `FinishedAt` | `DateTime?` |  |  | 43 |
| `Override` | `bool` | [BsonElement("Override")]    [BsonIgnoreIfDefault] | When true, existing EmployeeBenefitPlan records for the employee will be replaced. When false (default), if employee already has EmployeeBenefitPlan record, the import line will be ignored. Same behavior as user import Override flag. | 50 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.EmployeeBenefitPlanImport

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/EmployeeBenefitPlanImport.cs:10`. Bases: `EmployeeBenefitPlanImportEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

## EmployeeBenefitPlanImportError

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:977`.

### HR.PeopleBudget.Library.SharedDomain.Entities.EmployeeBenefitPlanImportError

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/EmployeeBenefitPlanImportError.cs:6`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `EmployeeBenefitPlanImportId` | `Guid` |  |  | 17 |
| `LineNumber` | `int` |  |  | 18 |
| `Message` | `string` |  |  | 19 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("EmployeeBenefitPlanImportId") .Ascending("Active") .Ascending("LineNumber"))
```

## EmployeeCategory

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:989`.

### HR.PeopleBudget.Library.SharedDomain.Entities.EmployeeCategory

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/EmployeeCategory.cs:12`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Code` | `int` | [BsonDefaultValue(null)] |  | 14 |
| `Description` | `string` | [BsonDefaultValue(null)] |  | 17 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.EmployeeCategory

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/EmployeeCategory.cs:14`. Bases: `EmployeeCategoryEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

## EmployeeCostCenterHistory

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:998`.

### HR.PeopleBudget.Library.SharedDomain.Entities.EmployeeCostCenterHistory

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/EmployeeCostCenterHistory.cs:9`. Bases: `EntityHRPlatform`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `EmployerId` | `Guid` | [BsonDefaultValue(null)] | Identificador do empregador | 14 |
| `EstablishmentId` | `Guid?` | [BsonDefaultValue(null)] | Identificador do estabelecimento | 19 |
| `EmployeeId` | `Guid` | [BsonDefaultValue(null)] | Identificador do empregado | 24 |
| `AccountingItemId` | `Guid?` | [BsonDefaultValue(null)] | Codigo do item contabil | 29 |
| `AccountingValueClassId` | `Guid?` | [BsonDefaultValue(null)] | Codigo da classe de valor contabil | 34 |
| `DateChange` | `DateTime` | [BsonDefaultValue(null)] | Data da alteracao | 39 |
| `CostCenterApportionment` | `List<CostCenterApportionment>` |  | Rateio por centro de custo | 44 |
| `HRPlatformEmployerId` | `Guid` | [BsonDefaultValue(null)] | Id do empregador na Carol | 48 |
| `HRPlatformEmployeeId` | `Guid` | [BsonDefaultValue(null)] | Id do empregado na Carol | 53 |

Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

## EmployeeHistory

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1008`.

### HR.PeopleBudget.Library.SharedDomain.Entities.EmployeeHistory

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/EmployeeHistory.cs:9`. Bases: `Employee`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `ParentEntityId` | `Guid` |  |  | 11 |

Campos herdados de `Employee` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Employee.cs:11`): `DisabilityQuota: string`, `Retiree: string`, `Registration: string`, `EmployerId: Guid`, `TaxAllotmentId: Guid`, `EstablishmentId: Guid`, `AllocationId: Guid`, `PersonId: Guid`, `SyndicateId: Guid`, `LaborRegimeType: short`, `SocialSecurityType: short`, `Admission: Admission`, `WorkRegime: short`, `ActivityNature: short`, `GuaranteeFund: GuaranteeFund`, `FunctionId: Guid`, `EmployeeCategory: int`, `Remuneration: Remuneration`, `Duration: Duration`, `WorkingHours: WorkingHours`, `DismissalDate: DateTime?`, `CostCenterId: Guid?`, `AccountingItemId: Guid?`, `AccountingValueClassId: Guid?`, `HRPlatformEmployerId: Guid?`, `HRPlatformEstablishmentId: Guid?`, `CostCenterApportionment: List<CostCenterApportionment>`.


Campos herdados de `EntityHRPlatformHistory` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatformHistory.cs:9`): `HRLastHistoryId: Guid?`.


Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("ParentEntityId") .Descending("DateCreated"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("CostCenterApportionment.CostCenterId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("_id") .Descending("DateCreated"))
```

## Employer

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1025`.

### HR.PeopleBudget.Library.SharedDomain.Entities.Employer

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Employer.cs:8`. Bases: `EntityHRPlatformHistory`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Identification` | `Identification` | [BsonDefaultValue(null)] |  | 10 |
| `Name` | `string` | [BsonDefaultValue(null)] |  | 12 |
| `LegalName` | `string` | [BsonDefaultValue(null)] |  | 14 |
| `TaxClassificationIndicative` | `int` | [BsonDefaultValue(null)] |  | 16 |
| `LegalNatureIndicative` | `string` | [BsonDefaultValue(null)] |  | 18 |
| `CooperativeIndicative` | `int` | [BsonDefaultValue(null)] |  | 20 |
| `ConstructorIndicative` | `int` | [BsonDefaultValue(null)] |  | 22 |
| `RuralProducerIndicative` | `int` | [BsonDefaultValue(null)] |  | 24 |
| `TemporaryJobIndicative` | `int` | [BsonDefaultValue(null)] |  | 26 |
| `Global` | `bool?` | [BsonDefaultValue(false)] |  | 28 |

Campos herdados de `EntityHRPlatformHistory` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatformHistory.cs:9`): `HRLastHistoryId: Guid?`.


Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("HRPlatformId") .Descending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

## EmployerHistory

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1039`.

### HR.PeopleBudget.Library.SharedDomain.Entities.EmployerHistory

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/EmployerHistory.cs:6`. Bases: `Employer`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `ParentEntityId` | `Guid` |  |  | 8 |

Campos herdados de `Employer` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Employer.cs:8`): `Identification: Identification`, `Name: string`, `LegalName: string`, `TaxClassificationIndicative: int`, `LegalNatureIndicative: string`, `CooperativeIndicative: int`, `ConstructorIndicative: int`, `RuralProducerIndicative: int`, `TemporaryJobIndicative: int`, `Global: bool?`.


Campos herdados de `EntityHRPlatformHistory` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatformHistory.cs:9`): `HRLastHistoryId: Guid?`.


Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("ParentEntityId"))
```

## Establishment

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1050`.

### HR.PeopleBudget.Library.SharedDomain.Entities.Establishment

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Establishment.cs:14`. Bases: `EntityHRPlatformHistory`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `EmployerId` | `Guid` |  |  | 16 |
| `HRPlatformEmployerId` | `Guid` |  |  | 17 |
| `Identification` | `Identification` |  |  | 18 |
| `Description` | `string` | [BsonDefaultValue(null)] |  | 20 |
| `LegalName` | `string` | [BsonDefaultValue(null)] |  | 23 |
| `BusinessName` | `string` | [BsonDefaultValue(null)] |  | 26 |
| `AliquotRat` | `decimal` |  |  | 28 |
| `AliquotFap` | `decimal` |  |  | 29 |
| `AliquotRatAdjustment` | `decimal` |  |  | 30 |
| `ConstructionContributionIndicative` | `string` | [BsonDefaultValue(null)] |  | 32 |
| `Address` | `Address` | [BsonDefaultValue(null)] |  | 35 |
| `ExternalCode` | `string` | [BsonDefaultValue(null)] |  | 38 |

Campos herdados de `EntityHRPlatformHistory` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatformHistory.cs:9`): `HRLastHistoryId: Guid?`.


Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.Establishment

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/Establishment.cs:13`. Bases: `EstablishmentEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### PeopleBudget.Worker.Domain.Entities.Establishment

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.Domain/Entities/Establishment.cs:7`. Bases: `EstablishmentEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("HRPlatformId") .Descending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

## EstablishmentHistory

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1064`.

### HR.PeopleBudget.Library.SharedDomain.Entities.EstablishmentHistory

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/EstablishmentHistory.cs:9`. Bases: `Establishment`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `ParentEntityId` | `Guid` |  |  | 11 |

Campos herdados de `Establishment` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Establishment.cs:14`): `EmployerId: Guid`, `HRPlatformEmployerId: Guid`, `Identification: Identification`, `Description: string`, `LegalName: string`, `BusinessName: string`, `AliquotRat: decimal`, `AliquotFap: decimal`, `AliquotRatAdjustment: decimal`, `ConstructionContributionIndicative: string`, `Address: Address`, `ExternalCode: string`.


Campos herdados de `EntityHRPlatformHistory` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatformHistory.cs:9`): `HRLastHistoryId: Guid?`.


Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("ParentEntityId"))
```

## ExportQueue

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1075`.

### HR.PeopleBudget.Library.SharedDomain.Entities.ExportQueue

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/ExportQueue.cs:9`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CompanyGroupId` | `Guid?` | [BsonDefaultValue(null)] |  | 11 |
| `BudgetCycleId` | `Guid?` | [BsonDefaultValue(null)] |  | 14 |
| `PermissionDataAccessId` | `Guid?` | [BsonDefaultValue(null)] |  | 17 |
| `Routine` | `ERoutine?` |  |  | 19 |
| `ExportType` | `EExportType?` |  |  | 20 |
| `UserName` | `string` |  |  | 21 |
| `Name` | `string` |  |  | 22 |
| `Filter` | `FilterExport` |  |  | 23 |
| `Status` | `EExportQueueStatus` |  |  | 24 |
| `ReferenceBaseId` | `Guid?` | [BsonDefaultValue(null)] |  | 26 |
| `SimulationManagementId` | `Guid?` | [BsonDefaultValue(null)] |  | 29 |
| `SimulationPlaningId` | `Guid?` | [BsonDefaultValue(null)] |  | 32 |
| `TotalProcessing` | `int` | [BsonDefaultValue(0)] |  | 35 |
| `TotalProcessed` | `int` | [BsonDefaultValue(0)] |  | 38 |
| `TotalSlicing` | `int` | [BsonDefaultValue(0)] |  | 41 |
| `TotalSliced` | `int` | [BsonDefaultValue(0)] |  | 44 |
| `DownloadLink` | `string` | [BsonDefaultValue(null)] |  | 47 |
| `FileName` | `string` | [BsonDefaultValue(null)] |  | 50 |
| `HasHeader` | `bool` |  |  | 53 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("UserName"))
```

## ExportQueueCostCenterIds

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1085`.

### HR.PeopleBudget.Library.SharedDomain.Entities.ExportQueueCostCenterIds

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/ExportQueueCostCenterIds.cs:7`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CorrelationId` | `Guid` |  |  | 10 |
| `ExportQueueId` | `Guid` |  |  | 11 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## ExportQueueIds

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1095`.

### HR.PeopleBudget.Library.SharedDomain.Entities.ExportQueueIds

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/ExportQueueIds.cs:7`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CorrelationId` | `Guid` |  |  | 10 |
| `ExportQueueId` | `Guid` |  |  | 11 |
| `ToComposeFile` | `bool` |  |  | 12 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## FileRead

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1105`.

Entidade nao localizada nos repositorios auditados; nao inferir o formato dos documentos.

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

## FormulatorCalculationExecute

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1114`.

### PeopleBudget.Worker.Formulator.Domain.Entities.FormulatorCalculationExecute

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/FormulatorCalculationExecute.cs:11`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `AggregateId` | `Guid` |  |  | 27 |
| `Headers` | `Dictionary<string, string>` | [BsonDefaultValue(null)] |  | 28 |
| `Context` | `IEnumerable<CalculationContext>` |  |  | 30 |
| `Sequence` | `IEnumerable<CalculationSequence>` |  |  | 31 |
| `HasError` | `bool` |  |  | 32 |
| `Result` | `object` |  |  | 33 |
| `Error` | `object` |  |  | 34 |
| `ProductProcess` | `ProductProcessEnum` |  |  | 35 |
| `ErrorRetrys` | `int` | [BsonDefaultValue(0)] |  | 36 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("DateUpdated"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(720, 0, 0) })
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("AggregateId"))
```

## Function

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1128`.

### HR.PeopleBudget.Library.SharedDomain.Entities.Function

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Function.cs:7`. Bases: `EntityHRPlatformHistory`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `BrazilianClassificationOccupation` | `string` |  |  | 9 |
| `Code` | `string` |  |  | 10 |
| `Name` | `string` |  |  | 11 |
| `EmployerId` | `Guid` |  |  | 12 |
| `HRPlatformEmployerId` | `Guid?` | [BsonDefaultValue(null)] |  | 13 |

Campos herdados de `EntityHRPlatformHistory` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatformHistory.cs:9`): `HRLastHistoryId: Guid?`.


Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("HRPlatformId") .Descending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Code") .Ascending("HRPlatformEmployerId") .Ascending("Active") .Ascending("HRPlatformId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("EmployerId") .Ascending("Name") .Ascending("_id"))
```

## FunctionHistory

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1152`.

### HR.PeopleBudget.Library.SharedDomain.Entities.FunctionHistory

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/FunctionHistory.cs:9`. Bases: `Function`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `ParentEntityId` | `Guid` |  |  | 11 |

Campos herdados de `Function` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Function.cs:7`): `BrazilianClassificationOccupation: string`, `Code: string`, `Name: string`, `EmployerId: Guid`, `HRPlatformEmployerId: Guid?`.


Campos herdados de `EntityHRPlatformHistory` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatformHistory.cs:9`): `HRLastHistoryId: Guid?`.


Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("ParentEntityId"))
```

## GlobalParameter

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1163`.

### HR.PeopleBudget.Library.SharedDomain.Entities.GlobalParameter

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/GlobalParameter.cs:9`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CompanyGroupId` | `Guid` |  |  | 11 |
| `Type` | `EGlobalParameterType` |  |  | 13 |
| `Parameters` | `ICollection<Parameter>` |  |  | 15 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

## HRPlatformIntegrationError

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1172`.

### PeopleBudget.Worker.Domain.Entities.HRPlatform.HRPlatformIntegrationError

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.Domain/Entities/HRPlatform/HRPlatformIntegrationError.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `TenantId` | `Guid` |  |  | 10 |
| `PartnerCode` | `string` |  |  | 11 |
| `IntegrationObject` | `ExceptionDTOMessage` |  |  | 12 |
| `IntegrationObjectRaw` | `string` |  |  | 13 |
| `CommandName` | `string` |  |  | 14 |
| `EntityType` | `string` |  |  | 15 |
| `ErrorList` | `IEnumerable<string>` |  |  | 16 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("EntityType") .Ascending("TenantId") .Descending("DateCreated") .Ascending("ErrorList"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("EntityType") .Ascending("TenantId") .Ascending("DateCreated") .Ascending("ErrorList"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("EntityType") .Ascending("ErrorList") .Ascending("TenantId"))
```

## Leadership

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1193`.

### HR.PeopleBudget.Library.SharedDomain.Entities.Leadership

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Leadership.cs:12`. Bases: `EntityHRPlatform`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `EmployerId` | `Guid` |  |  | 14 |
| `EmployeeSubordinateId` | `Guid` |  |  | 16 |
| `EmployeeLeaderId` | `Guid` |  |  | 18 |
| `HRPlatformEmployerId` | `Guid?` | [BsonDefaultValue(null)] |  | 20 |

Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Worker.Domain.Entities.Leadership

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.Domain/Entities/Leadership.cs:10`. Bases: `LeadershipEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("HRPlatformId") .Descending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

## LedgerAccount

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1207`.

### HR.PeopleBudget.Library.SharedDomain.Entities.LedgerAccount

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/LedgerAccount.cs:8`. Bases: `EntityHRPlatform`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Code` | `string` | [BsonDefaultValue(null)] |  | 10 |
| `Name` | `string` | [BsonDefaultValue(null)] |  | 13 |
| `CompanyGroupId` | `Guid` |  |  | 16 |
| `EmployerId` | `Guid?` | [BsonDefaultValue(null)] |  | 18 |
| `Reduced` | `string` | [BsonDefaultValue(null)] |  | 23 |
| `Nature` | `ELedgerAccountNature` | [BsonDefaultValue(null)] |  | 26 |
| `Analytic` | `bool` | [BsonDefaultValue(null)] |  | 29 |
| `Apportionment` | `bool` | [BsonDefaultValue(null)] |  | 32 |
| `AccountNaturePublicDeedSystem` | `string` | [BsonDefaultValue(null)] |  | 35 |
| `HRPlatformEmployerId` | `Guid` |  |  | 38 |

Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.LedgerAccount

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/LedgerAccount.cs:7`. Bases: `LedgerAccounttEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### PeopleBudget.Worker.Domain.Entities.LedgerAccount

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.Domain/Entities/LedgerAccount.cs:6`. Bases: `LedgerAccountEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("HRPlatformId") .Descending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Code") .Ascending("CompanyGroupId") .Ascending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("_id") .Ascending("Active") .Ascending("Code"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("CompanyGroupId") .Ascending("Active") .Ascending("_id") .Ascending("Code"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("_id") .Ascending("CompanyGroupId") .Ascending("Active") .Ascending("EmployerId") .Ascending("Code"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("_id") .Ascending("Active") .Ascending("EmployerId") .Ascending("Code"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Code") .Ascending("CompanyGroupId") .Ascending("EmployerId") .Ascending("Active"))
```

## LedgerAccountGroup

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1250`.

### HR.PeopleBudget.Library.SharedDomain.Entities.LedgerAccountGroup

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/LedgerAccountGroup.cs:12`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Code` | `string` | [BsonDefaultValue(null)] |  | 14 |
| `Name` | `string` | [BsonDefaultValue(null)] |  | 17 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.LedgerAccountGroup

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/LedgerAccountGroup.cs:7`. Bases: `LedgerAccountGroupEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Code") .Ascending("Active"))
```

## LedgerAccountGroupComposition

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1260`.

### HR.PeopleBudget.Library.SharedDomain.Entities.LedgerAccountGroupComposition

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/LedgerAccountGroupComposition.cs:5`. Bases: `EntityHRPlatform`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `LedgerAccountGroupId` | `Guid` |  |  | 7 |
| `LedgerAccountId` | `Guid` |  |  | 8 |
| `EmployerId` | `Guid` |  |  | 9 |
| `CostCenterId` | `Guid?` |  |  | 10 |
| `AccountingItemId` | `Guid?` |  |  | 11 |
| `ValueClassId` | `Guid?` |  |  | 12 |

Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("EmployerId") .Ascending("LedgerAccountGroupId") .Ascending("CostCenterId") .Ascending("AccountingItemId") .Ascending("ValueClassId") .Ascending("HRPlatformId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("LedgerAccountGroupId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

## MessageBudetCycleImport

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1281`.

### HR.PeopleBudget.Library.SharedDomain.Entities.MessageBudetCycleImport

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/MessageBudetCycleImport.cs:7`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `BudgetCycleImportId` | `Guid` |  |  | 9 |
| `LineNumber` | `int?` |  |  | 10 |
| `StartByte` | `long?` |  |  | 11 |
| `FileId` | `Guid` |  |  | 12 |
| `MessageImportControlType` | `EMessageImportControlType` |  |  | 13 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("LineNumber") .Ascending("MessageImportControlType") .Ascending("BudgetCycleImportId") .Ascending("FileId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## MessageCostCenterGroupImport

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1296`.

### HR.PeopleBudget.Library.SharedDomain.Entities.MessageCostCenterGroupImport

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/MessageCostCenterGroupImport.cs:7`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CompanyGroupId` | `Guid` |  |  | 9 |
| `LineNumber` | `int?` |  |  | 10 |
| `StartByte` | `long?` |  |  | 11 |
| `FileId` | `Guid` |  |  | 12 |
| `MessageImportControlType` | `EMessageImportControlType` |  |  | 13 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## MessageCostCenterTransferEnsemble

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1306`.

### PeopleBudget.Worker.Product.Domain.Entities.MessageCostCenterTransferEnsemble

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-product/PeopleBudget.Worker.Product.Domain/Entities/MessageCostCenterTransferEnsemble.cs:10`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CostCenterTransferEnsembleId` | `Guid` |  |  | 13 |
| `MessageControlType` | `EMessageCostCenterTransferEnsembleType` |  |  | 14 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## MessageEmployeeBenefitPlanImport

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1316`.

### HR.PeopleBudget.Library.SharedDomain.Entities.MessageEmployeeBenefitPlanImport

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/MessageEmployeeBenefitPlanImport.cs:7`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `EmployeeBenefitPlanImportId` | `Guid` |  |  | 9 |
| `LineNumber` | `int?` |  |  | 10 |
| `StartByte` | `long?` |  |  | 11 |
| `FileId` | `Guid` |  |  | 12 |
| `MessageImportControlType` | `EMessageImportControlType` |  |  | 13 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## MessageInitialBaseValuesCalculationMonth

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1328`.

### HR.PeopleBudget.Library.SharedDomain.Entities.MessageInitialBaseValuesCalculationMonth

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/MessageInitialBaseValuesCalculationMonth.cs:6`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `BudgetCycleId` | `Guid` |  |  | 8 |
| `Month` | `int` |  |  | 10 |
| `Year` | `int` |  |  | 12 |
| `Page` | `int` |  |  | 14 |
| `IsEmployeeCalculation` | `bool` |  |  | 16 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## MessageSimulationPlanningNominalImport

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1338`.

### HR.PeopleBudget.Library.SharedDomain.Entities.MessageSimulationPlanningNominalImport

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/MessageSimulationPlanningNominalImport.cs:7`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationPlanningNominalImportId` | `Guid` |  |  | 9 |
| `LineNumber` | `int?` |  |  | 10 |
| `StartByte` | `long?` |  |  | 11 |
| `FileId` | `Guid` |  |  | 12 |
| `MessageImportControlType` | `EMessageImportControlType` |  |  | 13 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## MessageSimulationPlanningNonNominalImport

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1348`.

### HR.PeopleBudget.Library.SharedDomain.Entities.MessageSimulationPlanningNonNominalImport

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/MessageSimulationPlanningNonNominalImport.cs:7`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationPlanningNonNominalImportId` | `Guid` |  |  | 9 |
| `LineNumber` | `int?` |  |  | 10 |
| `StartByte` | `long?` |  |  | 11 |
| `FileId` | `Guid` |  |  | 12 |
| `MessageImportControlType` | `EMessageImportControlType` |  |  | 13 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## Package

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1358`.

### HR.PeopleBudget.Library.SharedDomain.Entities.Package

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Package.cs:13`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CompanyGroupId` | `Guid` | [BsonDefaultValue(null)] |  | 15 |
| `BudgetCycleId` | `Guid` | [BsonDefaultValue(null)] |  | 18 |
| `Name` | `string` | [BsonDefaultValue(null)] |  | 21 |
| `LedgerAccountIds` | `IEnumerable<Guid>` | [BsonDefaultValue(null)] |  | 24 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.Package

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/Package.cs:10`. Bases: `PackageEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("LedgerAccountIds"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("BudgetCycleId") .Ascending("CompanyGroupId") .Ascending("Active") .Ascending("_id"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("BudgetCycleId") .Ascending("Active") .Ascending("LedgerAccountIds"))
```

## PayrollRubric

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1378`.

### HR.PeopleBudget.Library.SharedDomain.Entities.PayrollRubric

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/PayrollRubric.cs:9`. Bases: `EntityHRPlatformHistory`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `EmployerId` | `Guid` | [BsonDefaultValue(null)] |  | 12 |
| `HRPlatformEmployerId` | `Guid` | [BsonDefaultValue(null)] |  | 15 |
| `Code` | `string` | [BsonDefaultValue(null)] |  | 18 |
| `Name` | `string` | [BsonDefaultValue(null)] |  | 21 |
| `Nature` | `int` | [BsonDefaultValue(null)] |  | 24 |
| `PayrollRubricType` | `int` | [BsonDefaultValue(null)] |  | 27 |
| `SocialPension` | `string` | [BsonDefaultValue(null)] |  | 30 |
| `IncomeTax` | `string` | [BsonDefaultValue(null)] |  | 33 |
| `GuaranteeFund` | `string` | [BsonDefaultValue(null)] |  | 36 |
| `OwnRegime` | `string` | [BsonDefaultValue(null)] |  | 39 |
| `SalaryCeiling` | `bool` | [BsonDefaultValue(null)] |  | 42 |

Campos herdados de `EntityHRPlatformHistory` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatformHistory.cs:9`): `HRLastHistoryId: Guid?`.


Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.PayrollRubric

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/PayrollRubric.cs:8`. Bases: `PayrollRubricEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### PeopleBudget.Worker.Domain.Entities.PayrollRubric

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.Domain/Entities/PayrollRubric.cs:11`. Bases: `PayrollRubricEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("HRPlatformId") .Descending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("EmployerId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Code") .Ascending("HRPlatformEmployerId") .Ascending("Active") .Ascending("HRPlatformId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

## PayrollRubricHistory

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1399`.

### HR.PeopleBudget.Library.SharedDomain.Entities.PayrollRubricHistory

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/PayrollRubricHistory.cs:9`. Bases: `PayrollRubric`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `ParentEntityId` | `Guid` |  |  | 11 |

Campos herdados de `PayrollRubric` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/PayrollRubric.cs:9`): `EmployerId: Guid`, `HRPlatformEmployerId: Guid`, `Code: string`, `Name: string`, `Nature: int`, `PayrollRubricType: int`, `SocialPension: string`, `IncomeTax: string`, `GuaranteeFund: string`, `OwnRegime: string`, `SalaryCeiling: bool`.


Campos herdados de `EntityHRPlatformHistory` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatformHistory.cs:9`): `HRLastHistoryId: Guid?`.


Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("ParentEntityId"))
```

## PermissionDataAccess

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1410`.

### HR.PeopleBudget.Library.SharedDomain.Entities.PermissionDataAccess

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/PermissionDataAccess.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Name` | `string` | [BsonDefaultValue(null)] |  | 20 |
| `CompanyGroups` | `DataAccess` | [BsonDefaultValue(null)] |  | 23 |
| `Employers` | `DataAccess` | [BsonDefaultValue(null)] |  | 26 |
| `Establishments` | `DataAccess` | [BsonDefaultValue(null)] |  | 29 |
| `Departments` | `DataAccess` | [BsonDefaultValue(null)] |  | 32 |
| `CostCenterGroups` | `DataAccess` | [BsonDefaultValue(null)] |  | 35 |
| `CostCenters` | `DataAccess` | [BsonDefaultValue(null)] |  | 38 |
| `AccountingItems` | `DataAccess` | [BsonDefaultValue(null)] |  | 41 |
| `ValueClass` | `DataAccess` | [BsonDefaultValue(null)] |  | 44 |
| `ViewAllSimulationManagements` | `bool` | [BsonDefaultValue(false)] |  | 47 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.PermissionDataAccess

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/PermissionDataAccess.cs:8`. Bases: `PermissionDataAccessEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("DateUpdated"))
```

## Person

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1421`.

### HR.PeopleBudget.Library.SharedDomain.Entities.Person

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Person.cs:10`. Bases: `EntityHRPlatformHistory`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Identification` | `Identification` | [BsonDefaultValue(null)] |  | 14 |
| `Name` | `string` | [BsonDefaultValue(null)]      [SgdpData(true, SgdpDataTypes.Empty, true, false)]      [SgdpPurpose(SgdpClassification.CONSENTMENT, "Usado identificar a pessoa pelo nome")]      [SgdpDescription("Nome da pessoa")] |  | 17 |
| `SocialName` | `string` | [BsonDefaultValue(null)]      [SgdpData(true, SgdpDataTypes.Empty, true, false)]      [SgdpPurpose(SgdpClassification.CONSENTMENT, "Usado identificar a pessoa pelo nome social")]      [SgdpDescription("Nome social da pessoa")] |  | 23 |
| `BirthDate` | `DateTime?` | [BsonDefaultValue(null)]      [SgdpData(true, SgdpDataTypes.Empty, true, false)]      [SgdpPurpose(SgdpClassification.CONSENTMENT, "Usado para conhecimento da data de nascimento da pessoa")]      [SgdpDescription("Data de nascimento da pessoa")] |  | 29 |
| `Position` | `string` | [BsonDefaultValue(null)]      [SgdpData(true, SgdpDataTypes.Empty, true, false)]      [SgdpPurpose(SgdpClassification.CONSENTMENT, "Usado para descrever uma pessoa de login no sistema")]      [SgdpDescription("Descrição da pessoa de login do sistema")] |  | 35 |
| `Email` | `Email` | [BsonDefaultValue(null)] |  | 41 |
| `Gender` | `string` | [BsonDefaultValue(null)]      [SgdpData(true, SgdpDataTypes.Empty, true, false)]      [SgdpPurpose(SgdpClassification.CONSENTMENT, "Usado para conhecimento do sexo da pessoa")]      [SgdpDescription("Sexo da pessoa")] |  | 44 |
| `MaritalStatus` | `EMaritalStatus?` | [BsonDefaultValue(null)]      [SgdpData(true, SgdpDataTypes.Empty, true, false)]      [SgdpPurpose(SgdpClassification.CONSENTMENT, "Usado para conhecimento do estado civil da pessoa")]      [SgdpDescription("Estado civil da pessoa")] |  | 50 |
| `Address` | `Address` | [BsonDefaultValue(null)] |  | 56 |
| `EducationLevel` | `string` | [BsonDefaultValue(null)] |  | 59 |
| `PortalUser` | `PortalUser` | [BsonDefaultValue(null)] |  | 62 |
| `External` | `bool` | [BsonDefaultValue(null)] |  | 65 |

Campos herdados de `EntityHRPlatformHistory` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatformHistory.cs:9`): `HRLastHistoryId: Guid?`.


Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.Person

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/Person.cs:8`. Bases: `PersonEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### PeopleBudget.Worker.Domain.Entities.Person

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.Domain/Entities/Person.cs:10`. Bases: `PersonEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### PeopleBudget.Worker.Formulator.Domain.Entities.Person

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/Person.cs:9`. Bases: `PersonEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### PeopleBudget.Worker.Product.Domain.Entities.Person

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-product/PeopleBudget.Worker.Product.Domain/Entities/Person.cs:12`. Bases: `PersonEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `IdentificationNumber` | `string` | [SgdpData(true, SgdpDataTypes.CPF, true, true)]      [SgdpPurpose(SgdpClassification.CONSENTMENT, "Usado para identificar a pessoa")]      [SgdpDescription("Número da identificação da pessoa")]      [BsonIgnore] |  | 15 |
| `Adresses` | `string` | [SgdpData(true, SgdpDataTypes.Empty, true, false)]      [SgdpPurpose(SgdpClassification.CONSENTMENT, "Usado para conhecimento do endereço da pessoa")]      [SgdpDescription("Endereço da pessoa")]      [BsonIgnore] |  | 21 |
| `EmailAddress` | `string` | [SgdpData(true, SgdpDataTypes.Email, true, false)]      [SgdpPurpose(SgdpClassification.CONSENTMENT, "Usado para conhecimento do email da pessoa")]      [SgdpDescription("Email da pessoa")]      [BsonIgnore] |  | 27 |
### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("HRPlatformId") .Descending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("CPF.Value") .Descending("Access") .Descending("UserId") .Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("PortalUser.UserId") .Ascending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Identification.Type") .Ascending("Identification.Number") .Ascending("HRPlatformId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Ascending("Name") .Descending("HRPlatformId") .Descending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Ascending("Identification.Number") .Descending("HRPlatformId") .Descending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("_id") .Ascending("PortalUser.UserId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Name") .Ascending("Position") .Ascending("PortalUser.ProfileAccessId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("Position") .Ascending("PortalUser.UserId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("Name") .Ascending("PortalUser.UserId"))
```

## PersonHistory

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1473`.

### HR.PeopleBudget.Library.SharedDomain.Entities.PersonHistory

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/PersonHistory.cs:9`. Bases: `Person`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `ParentEntityId` | `Guid` |  |  | 11 |

Campos herdados de `Person` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Person.cs:10`): `Identification: Identification`, `Name: string`, `SocialName: string`, `BirthDate: DateTime?`, `Position: string`, `Email: Email`, `Gender: string`, `MaritalStatus: EMaritalStatus?`, `Address: Address`, `EducationLevel: string`, `PortalUser: PortalUser`, `External: bool`.


Campos herdados de `EntityHRPlatformHistory` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatformHistory.cs:9`): `HRLastHistoryId: Guid?`.


Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("ParentEntityId"))
```

## Position

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1484`.

Entidade nao localizada nos repositorios auditados; nao inferir o formato dos documentos.

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("EmployerId") .Ascending("LedgerAccountGroupId") .Ascending("CostCenterId") .Ascending("AccountingItemId") .Ascending("ValueClassId") .Ascending("HRPlatformId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("LedgerAccountGroupId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

## PurposeTable

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1493`.

### HR.PeopleBudget.Library.SharedDomain.Entities.PurposeTable

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/PurposeTable.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Code` | `string` | [BsonDefaultValue(null)] |  | 25 |
| `Name` | `string` | [BsonDefaultValue(null)] |  | 27 |
| `Category` | `ETableIndexCategory?` | [BsonDefaultValue(null)] |  | 29 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

## ReferenceBase

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1502`.

### HR.PeopleBudget.Library.SharedDomain.Entities.ReferenceBase

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/ReferenceBase.cs:10`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Name` | `string` |  |  | 78 |
| `CompanyGroupId` | `Guid` |  |  | 80 |
| `Status` | `EReferenceBaseStatus` |  |  | 82 |
| `Compositions` | `ICollection<ReferenceBaseComposition>` |  |  | 84 |
| `AllocationCount` | `int` |  |  | 87 |
| `AllocationProcessed` | `int` |  |  | 89 |
| `Employers` | `IEnumerable<Guid>?` |  |  | 91 |
| `Establishments` | `IEnumerable<Guid>?` |  |  | 93 |
| `CostCenterGroups` | `IEnumerable<Guid>?` |  |  | 95 |
| `CostCenters` | `IEnumerable<Guid>?` |  |  | 97 |
| `StartCalculation` | `DateTime?` |  |  | 99 |
| `EndCalculation` | `DateTime?` |  |  | 101 |
| `LastCalculationUpdate` | `DateTime?` |  |  | 103 |
| `TotalCanceled` | `int?` | [BsonDefaultValue(0)] |  | 105 |
| `CancelExecution` | `bool?` | [BsonDefaultValue(false)] |  | 108 |
| `PackageBudgetCycleId` | `Guid?` | [BsonDefaultValue(null)] |  | 111 |
| `UseEmployeeCostCenterHistory` | `bool?` | [BsonDefaultValue(false)] |  | 114 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

## ReferenceBaseCalculationIds

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1511`.

### HR.PeopleBudget.Library.SharedDomain.Entities.ReferenceBaseCalculationIds

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/ReferenceBaseCalculationIds.cs:11`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `ReferenceBaseId` | `Guid` |  |  | 14 |
| `BudgetAllocationId` | `Guid` |  |  | 16 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("BudgetAllocationId") .Ascending("ReferenceBaseId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("ReferenceBaseId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## ReferenceBaseCalculationMonth

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1526`.

### PeopleBudget.Worker.Product.Domain.Entities.ReferenceBaseCalculationMonth

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-product/PeopleBudget.Worker.Product.Domain/Entities/ReferenceBaseCalculationMonth.cs:7`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `ReferenceBaseId` | `Guid` |  |  | 10 |
| `Month` | `int` |  |  | 11 |
| `Year` | `int` |  |  | 12 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("ReferenceBaseId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## ReferenceBaseStructureAdjustment

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1538`.

### HR.PeopleBudget.Library.SharedDomain.Entities.ReferenceBaseStructureAdjustment

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/ReferenceBaseStructureAdjustment.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `ReferenceBaseId` | `Guid` |  |  | 28 |
| `Name` | `string` | [BsonDefaultValue(null)] |  | 30 |
| `StartDate` | `DateTime` | [BsonDefaultValue(null)] |  | 33 |
| `EndDate` | `DateTime?` | [BsonDefaultValue(null)] |  | 36 |
| `LoggedUser` | `string` | [BsonDefaultValue(null)] |  | 39 |
| `RemoveFromBase` | `bool` |  |  | 42 |
| `Source` | `SourceStructureAdjustment` |  |  | 44 |
| `Destination` | `DestinationStructureAdjustment` |  |  | 46 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("ReferenceBaseId") .Ascending("Name"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("LoggedUser") .Ascending("ReferenceBaseId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("ReferenceBaseId"))
```

## Registration

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1556`.

Entidade nao localizada nos repositorios auditados; nao inferir o formato dos documentos.

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Code") .Descending("SituationStatus") .Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("CompanyId") .Descending("PersonId") .Descending("SituationStatus") .Descending("Active"))
```

## Request

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1574`.

### HR.PeopleBudget.Library.SharedDomain.Entities.Request

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Request.cs:11`. Bases: `EntityHRPlatformHistory`.

Requisicao

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `EmployerId` | `Guid` |  | Id do empregador | 16 |
| `HRPlatformEmployerId` | `Guid?` | [BsonDefaultValue(null)] | Identificador do empregador na integracao com a Carol | 20 |
| `EmployeeId` | `Guid?` | [BsonDefaultValue(null)] | Id do funcionario | 25 |
| `Code` | `string` |  | Codigo da requisicao | 30 |
| `Type` | `ERequestType` |  | Tipo da requisicao | 34 |
| `Status` | `ERequestStatus` |  | Status da reuisicao | 38 |
| `OpeningDate` | `DateTime` |  | Data de abertura | 42 |
| `CancellationDate` | `DateTime?` | [BsonDefaultValue(null)] | Data de cancelamento | 46 |
| `CompletionDate` | `DateTime?` | [BsonDefaultValue(null)] | Data da conclusao | 51 |
| `ExpectedDate` | `DateTime?` | [BsonDefaultValue(null)] | Data prevista | 56 |
| `RequestingEmployerId` | `Guid?` | [BsonDefaultValue(null)] | Id empregador do requisitante | 61 |
| `RequestingEmployeeId` | `Guid?` | [BsonDefaultValue(null)] | Id do funcionario requisitante | 66 |
| `DepartmentId` | `Guid?` | [BsonDefaultValue(null)] | Id do departamento | 71 |
| `EstablishmentId` | `Guid?` | [BsonDefaultValue(null)] | Id do estabelecimento | 76 |
| `FunctionId` | `Guid?` | [BsonDefaultValue(null)] | Id da funcao | 81 |
| `CareerLevelId` | `Guid?` | [BsonDefaultValue(null)] | Id do Nivel de Carreira | 86 |
| `SalaryRangeId` | `Guid?` | [BsonDefaultValue(null)] | Id da Faixa Salarial | 91 |
| `SalaryValue` | `double` | [BsonDefaultValue(null)] | Valor do salario | 96 |
| `NumberOfVacancies` | `int` | [BsonDefaultValue(null)] | Numero de vagas | 101 |
| `NumberOfDaysNotice` | `int` | [BsonDefaultValue(null)] | Numero dias de aviso | 106 |
| `DismissalReasonType` | `string` | [BsonDefaultValue(null)] | Motivo da demissao | 111 |
| `DismissalType` | `string` | [BsonDefaultValue(null)] | Tipo de demissao | 116 |
| `OriginEstablishmentId` | `Guid?` | [BsonDefaultValue(null)] | Id filial de origem | 121 |
| `OriginDepartmentId` | `Guid?` | [BsonDefaultValue(null)] | Id do departamento de origem | 126 |
| `DepartmentChangeReasonType` | `string` | [BsonDefaultValue(null)] | Motivo alteracao de departamento | 131 |
| `OriginFunctionId` | `Guid?` | [BsonDefaultValue(null)] | Id funcao de origem | 136 |
| `OriginCareerLevelId` | `Guid?` | [BsonDefaultValue(null)] | Id nivel de carreira de origem | 141 |
| `OriginSalaryRangeId` | `Guid?` | [BsonDefaultValue(null)] | Id faixa salarial de origem | 146 |
| `FunctionChangeReasonType` | `string` | [BsonDefaultValue(null)] | Motivo alteracao de funcao | 151 |
| `OriginSalaryValue` | `double` | [BsonDefaultValue(null)] | Valor salario de origem | 156 |
| `SalaryChangeReasonType` | `string` | [BsonDefaultValue(null)] | Motivo alteracao do salario | 161 |
| `CostCenterId` | `Guid?` | [BsonDefaultValue(null)] |  | 164 |
| `AccountingItemId` | `Guid?` | [BsonDefaultValue(null)] |  | 167 |
| `ValueClassId` | `Guid?` | [BsonDefaultValue(null)] |  | 170 |

Campos herdados de `EntityHRPlatformHistory` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatformHistory.cs:9`): `HRLastHistoryId: Guid?`.


Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Worker.Domain.Entities.Request

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.Domain/Entities/Request.cs:11`. Bases: `RequestEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("HRPlatformId") .Descending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("EmployerId") .Ascending("Status") .Ascending("Type") .Ascending("ExpectedDate"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("EmployeeId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

## RequestDataLoad

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1596`.

### HR.PeopleBudget.Library.SharedDomain.Entities.RequestDataLoad

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/RequestDataLoad.cs:9`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Entity` | `int` |  |  | 11 |
| `CorrelationId` | `Guid?` | [BsonDefaultValue(null)] |  | 13 |
| `TotalRecordsRequested` | `long?` | [BsonDefaultValue(null)] |  | 16 |
| `TotalRecordsIntegrated` | `long` |  |  | 19 |
| `TotalRecordsError` | `long` |  |  | 21 |
| `Integrated` | `bool` |  |  | 23 |
| `Status` | `EDataLoadStatus` | [BsonDefaultValue(EDataLoadStatus.NotStarted)] | Persisted lifecycle state of the data load, written by the backend on every transition. | 28 |
| `ForceIntegratedWithErrors` | `ForceIntegratedWithErrors` | [BsonDefaultValue(null)] |  | 31 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Entity"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Entity") .Ascending("CorrelationId"), new CreateIndexOptions { Name = "IX_RequestDataLoad_Entity_CorrelationId" })
```

## RequestDataLoadError

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1626`.

### HR.PeopleBudget.Library.SharedDomain.Entities.RequestDataLoadError

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/RequestDataLoadError.cs:7`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CorrelationId` | `Guid` |  |  | 9 |
| `Entity` | `int` |  |  | 11 |
| `AffectedRecord` | `string` |  |  | 13 |
| `ErrorCode` | `string` |  |  | 15 |
| `IsFunctional` | `bool` |  |  | 17 |
| `Message` | `string` |  |  | 19 |
| `RecommendedAction` | `string` |  | What the person running the load should do to fix the record at the source (DRHOPERACAO-754). Persisted already translated, because the culture is known when the failure happens and not when the screen renders it. | 26 |
| `DocumentationUrl` | `string` |  | TDN page that documents this entity in the ERP, shown as "Ver instrucao tecnica no ERP". Null when the entity has no documented page. | 32 |
| `AffectedRecordLabel` | `string` |  | Readable identification of the failed record - the employee name, the union name, the establishment description. Resolved at the source, where the payload and the already integrated entities are at hand. Null when there is nothing to show: a record that failed exactly because its reference is missing has no name to resolve, and the screen falls back to the id. | 42 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("CorrelationId") .Ascending("Entity") .Ascending("IsFunctional"), new CreateIndexOptions { Name = "IX_RequestDataLoadError_CorrelationId_Entity_IsFunctional" })
```

## RequestDataLoadProcessingIds

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1609`.

### HR.PeopleBudget.Library.SharedDomain.Entities.RequestDataLoadProcessingIds

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/RequestDataLoadProcessingIds.cs:6`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CorrelationId` | `Guid` |  |  | 8 |
| `Entity` | `int` |  |  | 10 |
| `RecordId` | `string` |  |  | 12 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>( Builders<BsonDocument>.IndexKeys.Ascending("CorrelationId") .Ascending("RecordId"), new CreateIndexOptions { Unique = true, Name = "IX_RequestDataLoadProcessingIds_CorrelationId_RecordId_Unique" })
```

```csharp
new CreateIndexModel<BsonDocument>( Builders<BsonDocument>.IndexKeys.Ascending("CorrelationId") .Ascending("Entity"), new CreateIndexOptions { Name = "IX_RequestDataLoadProcessingIds_CorrelationId_Entity" })
```

## SalaryRange

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1638`.

### HR.PeopleBudget.Library.SharedDomain.Entities.SalaryRange

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SalaryRange.cs:7`. Bases: `EntityHRPlatform`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `EmployerId` | `Guid` |  |  | 9 |
| `Code` | `string` | [BsonDefaultValue(null)] |  | 11 |
| `Name` | `string` | [BsonDefaultValue(null)] |  | 14 |
| `HRPlatformEmployerId` | `Guid?` | [BsonDefaultValue(null)] |  | 17 |

Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.SalaryRange

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/SalaryRange.cs:6`. Bases: `SalaryRangeEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### PeopleBudget.Worker.Domain.Entities.SalaryRange

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.Domain/Entities/SalaryRange.cs:6`. Bases: `SalaryRangeEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("HRPlatformId") .Descending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

## ScenarioCosolidationExportProcessingIntegrationIds

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1652`.

### HR.PeopleBudget.Library.SharedDomain.Entities.ScenarioCosolidationExportProcessingIntegrationIds

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/ScenarioCosolidationExportProcessingIntegrationIds.cs:9`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `ScenarioCosolidationExportId` | `Guid` |  |  | 22 |
| `RequestId` | `string` | [BsonDefaultValue(null)] |  | 23 |
| `CenarioId` | `string` | [BsonDefaultValue(null)] |  | 25 |
| `Message` | `string` | [BsonDefaultValue(null)] |  | 27 |
| `Status` | `EScenarioCosolidationOutput` | [BsonDefaultValue(0)] |  | 29 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## ScenariosConsolidation

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1662`.

### PeopleBudget.Worker.Product.Domain.Entities.ScenariosConsolidation

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-product/PeopleBudget.Worker.Product.Domain/Entities/ScenariosConsolidation.cs:6`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `ScenariosConsolidationExportId` | `Guid` |  |  | 8 |
| `Year` | `int` |  |  | 9 |
| `Month` | `int` |  |  | 10 |
| `CompanyName` | `string` |  |  | 11 |
| `EstablishmentCode` | `string` |  |  | 12 |
| `CostCenterCode` | `string` |  |  | 13 |
| `AccountingItemCode` | `string` |  |  | 14 |
| `ValueClassCode` | `string` |  |  | 15 |
| `LedgerAccountCode` | `string` |  |  | 16 |
| `LedgerAccountValue` | `decimal` |  |  | 17 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("ScenariosConsolidationExportId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("ScenariosConsolidationExportId"))
```

## ScenariosConsolidationExportIds

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1674`.

### HR.PeopleBudget.Library.SharedDomain.Entities.ScenariosConsolidationExportIds

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/ScenariosConsolidationExportIds.cs:7`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `ScenariosConsolidationExportId` | `Guid` |  |  | 16 |
| `ToComposeFile` | `bool` |  |  | 18 |
| `SaveAllocation` | `bool` |  |  | 19 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## SimulationManagement

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1684`.

### HR.PeopleBudget.Library.SharedDomain.Entities.SimulationManagement

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SimulationManagement.cs:11`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Name` | `string` |  |  | 52 |
| `CompanyGroupId` | `Guid` |  |  | 53 |
| `BudgetCycleId` | `Guid` |  |  | 54 |
| `PermissionDataAccessId` | `Guid` |  |  | 55 |
| `PermissionDataCalculationId` | `Guid?` |  |  | 56 |
| `SimulationPlaninngId` | `Guid?` |  |  | 57 |
| `Status` | `ESimulationManagementStatus?` |  |  | 58 |
| `ChangedHolidayCurves` | `bool` |  |  | 59 |
| `ChangedTurnoverCurves` | `bool` |  |  | 60 |
| `ChangedSalaryAction` | `bool` |  |  | 61 |
| `StartCalculation` | `DateTime?` |  |  | 62 |
| `EndCalculation` | `DateTime?` |  |  | 63 |
| `LastCalculationUpdate` | `DateTime?` |  |  | 64 |
| `TotalAllocations` | `int` |  |  | 65 |
| `TotalAllocationsProcessed` | `int` |  |  | 66 |
| `TotalVacationCurve` | `int` |  |  | 67 |
| `TotalVacationCurveProcessed` | `int` |  |  | 68 |
| `TotalTurnover` | `int` | [BsonDefaultValue(0)] |  | 69 |
| `TotalTurnoverProcessed` | `int` | [BsonDefaultValue(0)] |  | 71 |
| `ManagerName` | `string` | [BsonDefaultValue(null)] |  | 74 |
| `ForApproval` | `bool` | [BsonDefaultValue(false)] |  | 77 |
| `Justification` | `string` | [BsonDefaultValue(null)] |  | 80 |
| `ApprovalDate` | `DateTime?` | [BsonDefaultValue(null)] |  | 83 |
| `CancelExecution` | `bool?` | [BsonDefaultValue(false)] |  | 86 |
| `TotalCanceled` | `int?` | [BsonDefaultValue(0)] |  | 89 |
| `LastExecutionId` | `Guid?` | [BsonDefaultValue(null)] |  | 92 |
| `LastUpdateUser` | `string` | [BsonDefaultValue(null)] |  | 95 |
| `Recalculation` | `bool?` | [BsonDefaultValue(false)] |  | 98 |
| `TotalRecalculate` | `int?` | [BsonDefaultValue(0)] |  | 101 |
| `TotalRecalculateProcessed` | `int?` | [BsonDefaultValue(0)] |  | 104 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

## SimulationManagementAlert

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1693`.

### HR.PeopleBudget.Library.SharedDomain.Entities.SimulationManagementAlert

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SimulationManagementAlert.cs:7`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationManagementId` | `Guid` |  |  | 21 |
| `Message` | `string` |  |  | 22 |
| `EmployeeId` | `Guid?` | [BsonDefaultValue(null)] |  | 23 |
| `Year` | `int?` | [BsonDefaultValue(null)] |  | 25 |
| `Month` | `int?` | [BsonDefaultValue(null)] |  | 28 |
| `YearMonth` | `int?` | [BsonDefaultValue(null)] |  | 31 |
| `FormulaName` | `string?` | [BsonDefaultValue(null)] |  | 33 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("SimulationManagementId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("SimulationManagementId"))
```

## SimulationManagementCalculation

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1706`.

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationManagementCalculation

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationManagementCalculation.cs:12`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 15 |
| `Month` | `short` |  |  | 17 |
| `Year` | `short` |  |  | 19 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 21 |
| `Page` | `int` |  |  | 24 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("SimulationId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## SimulationManagementCalculationJobVacancy

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1720`.

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationManagementCalculationJobVacancy

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationManagementCalculationJobVacancy.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 11 |
| `Month` | `short` |  |  | 12 |
| `Year` | `short` |  |  | 13 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 14 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## SimulationManagementCollaborator

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1848`.

### HR.PeopleBudget.Library.SharedDomain.Entities.SimulationManagementCollaborator

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SimulationManagementCollaborator.cs:9`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `EmployeeId` | `Guid` | [BsonDefaultValue(null)] |  | 11 |
| `SimulationManagementId` | `Guid` | [BsonDefaultValue(null)] |  | 13 |
| `Vacation` | `Vacation` | [BsonDefaultValue(null)] |  | 16 |
| `Dismissal` | `Dismissal` | [BsonDefaultValue(null)] |  | 19 |
| `TransferOrLoan` | `List<TransferOrLoan>` | [BsonDefaultValue(null)] |  | 22 |
| `ChangePositionSalary` | `List<ChangePositionSalary>` | [BsonDefaultValue(null)] |  | 25 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("SimulationManagementId") .Descending("EmployeeId") .Descending("Active"))
```

## SimulationManagementError

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1732`.

### HR.PeopleBudget.Library.SharedDomain.Entities.SimulationManagementError

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SimulationManagementError.cs:6`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationManagementId` | `Guid` |  |  | 16 |
| `Message` | `string` |  |  | 17 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("SimulationManagementId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("SimulationManagementId"))
```

## SimulationManagementJob

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1745`.

### HR.PeopleBudget.Library.SharedDomain.Entities.SimulationManagementJob

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SimulationManagementJob.cs:9`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationManagementId` | `Guid` |  |  | 11 |
| `Type` | `EBudgetAllocationGradeType?` | [BsonDefaultValue(null)] |  | 13 |
| `SubType` | `EBudgetAllocationGradeSubType?` | [BsonDefaultValue(null)] |  | 16 |
| `PositionCode` | `string` | [BsonDefaultValue(null)] |  | 19 |
| `RequestCode` | `string` | [BsonDefaultValue(null)] |  | 22 |
| `StartDate` | `DateTime?` | [BsonDefaultValue(null)] |  | 25 |
| `EndDate` | `DateTime?` | [BsonDefaultValue(null)] |  | 28 |
| `EstablishmentId` | `Guid?` | [BsonDefaultValue(null)] |  | 31 |
| `EmployerId` | `Guid?` | [BsonDefaultValue(null)] |  | 34 |
| `DepartmentId` | `Guid?` | [BsonDefaultValue(null)] |  | 37 |
| `CostCenterId` | `Guid?` | [BsonDefaultValue(null)] |  | 40 |
| `AccountingItemId` | `Guid?` | [BsonDefaultValue(null)] |  | 43 |
| `ValueClassId` | `Guid?` | [BsonDefaultValue(null)] |  | 46 |
| `CarrierLevelId` | `Guid?` | [BsonDefaultValue(null)] |  | 49 |
| `FunctionId` | `Guid?` | [BsonDefaultValue(null)] |  | 52 |
| `Salary` | `Money` | [BsonDefaultValue(null)] |  | 55 |
| `JobType` | `ERequestJobType` | [BsonDefaultValue(ERequestJobType.Manually)] |  | 58 |
| `ContractType` | `EJobContractType?` | [BsonDefaultValue(null)] |  | 61 |
| `BenefitPlanId` | `Guid?` | [BsonDefaultValue(null)] |  | 64 |
| `PlanCode` | `string` | [BsonDefaultValue(null)] |  | 67 |
| `EmployeeCategory` | `EEmploymentType` | [BsonDefaultValue(EEmploymentType.CLT)] |  | 70 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("SimulationManagementId") .Descending("Active"))
```

## SimulationManagementMonth

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1757`.

### HR.PeopleBudget.Library.SharedDomain.Entities.Calculations.SimulationManagementMonth

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SimulationManagementMonth.cs:7`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationManagementId` | `Guid` |  |  | 19 |
| `YearMonth` | `int` |  |  | 21 |
| `TotalAllocations` | `int` | [BsonDefaultValue(0)] |  | 23 |
| `TotalAllocationsProcessed` | `int` | [BsonDefaultValue(0)] |  | 26 |
| `TotalOverTimes` | `int?` | [BsonDefaultValue(null)]      [BsonIgnoreIfNull] |  | 29 |
| `TotalOverTimesProcessed` | `int?` | [BsonDefaultValue(null)]      [BsonIgnoreIfNull] |  | 33 |
| `TotalImportedValues` | `int` | [BsonDefaultValue(0)] |  | 37 |
| `TotalImportedValuesProcessed` | `int` | [BsonDefaultValue(0)] |  | 40 |
| `TotalTurnoverPercent` | `int?` | [BsonDefaultValue(null)]      [BsonIgnoreIfNull] |  | 43 |
| `TotalTurnoverPercentProcessed` | `int?` | [BsonDefaultValue(null)]      [BsonIgnoreIfNull] |  | 47 |
| `TotalVacationCurvePercent` | `int?` | [BsonDefaultValue(null)]      [BsonIgnoreIfNull] |  | 51 |
| `TotalVacationCurvePercentProcessed` | `int?` | [BsonDefaultValue(null)]      [BsonIgnoreIfNull] |  | 55 |
| `TotalVacationCurve` | `int?` | [BsonDefaultValue(null)]      [BsonIgnoreIfNull] |  | 59 |
| `TotalVacationCurveProcessed` | `int?` | [BsonDefaultValue(null)]      [BsonIgnoreIfNull] |  | 63 |
| `TotalTurnover` | `int?` | [BsonDefaultValue(null)]      [BsonIgnoreIfNull] |  | 67 |
| `TotalTurnoverProcessed` | `int?` | [BsonDefaultValue(null)]      [BsonIgnoreIfNull] |  | 71 |
| `TotalErrors` | `int` | [BsonDefaultValue(0)] |  | 75 |
| `Retrys` | `int` | [BsonDefaultValue(0)] |  | 78 |
| `VacationCurveRetrys` | `int` | [BsonDefaultValue(0)] |  | 81 |
| `TurnoverRetrys` | `int` | [BsonDefaultValue(0)] |  | 84 |
| `TotalRecalculate` | `int?` | [BsonDefaultValue(null)]      [BsonIgnoreIfNull] |  | 87 |
| `TotalRecalculateProcessed` | `int?` | [BsonDefaultValue(null)]      [BsonIgnoreIfNull] |  | 91 |
| `TotalTurnoverPercentRecalculate` | `int?` | [BsonDefaultValue(null)]      [BsonIgnoreIfNull] |  | 95 |
| `TotalTurnoverPercentRecalculateProcessed` | `int?` | [BsonDefaultValue(null)]      [BsonIgnoreIfNull] |  | 99 |
| `TotalVacationCurvePercentRecalculate` | `int?` | [BsonDefaultValue(null)]      [BsonIgnoreIfNull] |  | 103 |
| `TotalVacationCurvePercentRecalculateProcessed` | `int?` | [BsonDefaultValue(null)]      [BsonIgnoreIfNull] |  | 107 |
| `IsFinished` | `bool` | [BsonDefaultValue(false)] |  | 111 |
| `FinishedAt` | `DateTime?` | [BsonDefaultValue(null)]      [BsonIgnoreIfNull] |  | 114 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("SimulationManagementId") .Ascending("YearMonth"), new CreateIndexOptions { Name = "IX_SimulationManagementMonth_SimulationManagementId_YearMonth" })
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"), new CreateIndexOptions { Name = "IX_SimulationManagementMonth_Active" })
```

## SimulationManagementOvertime

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1783`.

### HR.PeopleBudget.Library.SharedDomain.Entities.SimulationManagementOvertime

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SimulationManagementOvertime.cs:9`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationManagementId` | `Guid` | [BsonDefaultValue(null)] |  | 63 |
| `OvertimeType` | `ESimulationManagementOvertimeType` | [BsonDefaultValue(null)] |  | 66 |
| `EstablishmentId` | `Guid?` | [BsonDefaultValue(null)] |  | 69 |
| `DepartmentId` | `Guid?` | [BsonDefaultValue(null)] |  | 72 |
| `CostCenterId` | `Guid` | [BsonDefaultValue(null)] |  | 75 |
| `AccountingItemId` | `Guid?` | [BsonDefaultValue(null)] |  | 78 |
| `ValueClassId` | `Guid?` | [BsonDefaultValue(null)] |  | 81 |
| `EmployerId` | `Guid?` | [BsonDefaultValue(null)] |  | 84 |
| `Months` | `List<SimulationManagementOvertimeMonth>` | [BsonDefaultValue(null)] |  | 87 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("SimulationManagementId") .Descending("Active"))
```

## SimulationManagementOverTimeCalculation

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1771`.

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationManagementOverTimeCalculation

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationManagementOverTimeCalculation.cs:12`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 15 |
| `Month` | `short` |  |  | 16 |
| `Year` | `short` |  |  | 17 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 18 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## SimulationManagementSalaryAction

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1795`.

### HR.PeopleBudget.Library.SharedDomain.Entities.SimulationManagementSalaryAction

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SimulationManagementSalaryAction.cs:9`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationManagementId` | `Guid` | [BsonDefaultValue(null)] |  | 58 |
| `CostCenterId` | `Guid` | [BsonDefaultValue(null)] |  | 61 |
| `AccountingItemId` | `Guid?` | [BsonDefaultValue(null)] |  | 64 |
| `ValueClassId` | `Guid?` | [BsonDefaultValue(null)] |  | 67 |
| `DepartmentId` | `Guid?` | [BsonDefaultValue(null)] |  | 70 |
| `EstablishmentId` | `Guid?` | [BsonDefaultValue(null)] |  | 73 |
| `EmployerId` | `Guid?` | [BsonDefaultValue(null)] |  | 76 |
| `Months` | `List<SimulationManagementMonth>` | [BsonDefaultValue(null)] |  | 79 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("SimulationManagementId") .Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("AccountingItemId") .Ascending("Active") .Ascending("CostCenterId") .Ascending("DepartmentId") .Ascending("EmployerId") .Ascending("EstablishmentId") .Ascending("SimulationManagementId") .Ascending("ValueClassId"))
```

## SimulationManagementTurnoverCalculation

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1816`.

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationManagementTurnoverCalculation

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationManagementTurnoverCalculation.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 11 |
| `BudgetAllocationId` | `Guid` |  |  | 13 |
| `Month` | `int` |  |  | 15 |
| `Year` | `int` |  |  | 17 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 19 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## SimulationManagementTurnoverCurve

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1830`.

### HR.PeopleBudget.Library.SharedDomain.Entities.SimulationManagementTurnoverCurve

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SimulationManagementTurnoverCurve.cs:8`. Bases: `CurveBaseEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationManagementId` | `Guid` | [BsonDefaultValue(null)] |  | 10 |
| `Months` | `List<SimulationManagementMonthTurnover>` | [BsonDefaultValue(null)] |  | 13 |

Campos herdados de `CurveBaseEntity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/ValueObjects/CurveBaseEntity.cs:7`): `CostCenterId: Guid`, `AccountingItemId: Guid`, `ValueClassId: Guid`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("SimulationManagementId") .Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("SimulationManagementId") .Ascending("Active") .Ascending("Months.Month") .Ascending("Months.TurnoverPercentage") .Ascending("CostCenterId"))
```

## SimulationManagementTurnoverExecute

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1861`.

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationManagementTurnoverExecute

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationManagementTurnoverExecute.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 11 |
| `CalculateVacationCurve` | `bool` |  |  | 13 |
| `ProportionalityForDaysWorked` | `bool` |  |  | 15 |
| `Month` | `int` |  |  | 17 |
| `Year` | `int` |  |  | 19 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 21 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

## SimulationManagementTurnoverMonthCalculation

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1870`.

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationManagementTurnoverMonthCalculation

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationManagementTurnoverMonthCalculation.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 11 |
| `CostCenterId` | `Guid` |  |  | 12 |
| `AccountingItemId` | `Guid?` |  |  | 13 |
| `ValueClassId` | `Guid?` |  |  | 14 |
| `Month` | `short` |  |  | 15 |
| `Year` | `short` |  |  | 16 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 17 |
| `Page` | `int` |  |  | 19 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## SimulationManagementVacationCurve

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1882`.

### HR.PeopleBudget.Library.SharedDomain.Entities.SimulationManagementVacationCurve

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SimulationManagementVacationCurve.cs:9`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationManagementId` | `Guid` | [BsonDefaultValue(null)] |  | 21 |
| `CostCenterId` | `Guid` | [BsonDefaultValue(null)] |  | 24 |
| `AccountingItemId` | `Guid` | [BsonDefaultValue(null)] |  | 27 |
| `ValueClassId` | `Guid` | [BsonDefaultValue(null)] |  | 30 |
| `Months` | `List<SimulationManagementMonth>` | [BsonDefaultValue(null)] |  | 33 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("SimulationManagementId") .Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("SimulationManagementId") .Ascending("Active") .Ascending("Months.Month") .Ascending("Months.VacationPercentage") .Ascending("CostCenterId"))
```

## SimulationManagementVacationCurveCalculation

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1900`.

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationManagementVacationCurveCalculation

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationManagementVacationCurveCalculation.cs:12`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 15 |
| `BudgetAllocationId` | `Guid` |  |  | 17 |
| `Month` | `int` |  |  | 19 |
| `Year` | `int` |  |  | 21 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 23 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("SimulationId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## SimulationManagementVacationCurveExecute

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1914`.

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationManagementVacationCurveExecute

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationManagementVacationCurveExecute.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 11 |
| `CalculateTurnover` | `bool` |  |  | 13 |
| `ProportionalityForDaysWorked` | `bool` |  |  | 15 |
| `Month` | `int` |  |  | 17 |
| `Year` | `int` |  |  | 19 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 21 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

## SimulationManagementVacationCurveMonthCalculation

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1923`.

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationManagementVacationCurveMonthCalculation

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationManagementVacationCurveMonthCalculation.cs:12`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 15 |
| `CostCenterId` | `Guid` |  |  | 16 |
| `AccountingItemId` | `Guid?` |  |  | 17 |
| `ValueClassId` | `Guid?` |  |  | 18 |
| `Month` | `short` |  |  | 19 |
| `Year` | `short` |  |  | 20 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 21 |
| `Page` | `int` |  |  | 23 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## SimulationPlanning

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1935`.

### HR.PeopleBudget.Library.SharedDomain.Entities.SimulationPlanning

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SimulationPlanning.cs:10`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Name` | `string` |  |  | 12 |
| `CompanyGroupId` | `Guid` |  |  | 13 |
| `BudgetCycleId` | `Guid` |  |  | 14 |
| `PremisseGroupId` | `Guid` |  |  | 15 |
| `ReferenceBaseId` | `Guid?` |  |  | 16 |
| `InitialVacancyDate` | `DateTime?` |  |  | 17 |
| `ExpectedVacancyDate` | `DateTime?` |  |  | 18 |
| `Status` | `ESimulationPlanningStatus` |  |  | 19 |
| `StartCalculation` | `DateTime?` |  |  | 20 |
| `EndCalculation` | `DateTime?` |  |  | 21 |
| `LastCalculationUpdate` | `DateTime?` |  |  | 22 |
| `Months` | `List<SimulationCalculationMonth>` |  |  | 23 |
| `TotalAllocations` | `int` | [BsonDefaultValue(0)] |  | 24 |
| `TotalAllocationsProcessed` | `int` | [BsonDefaultValue(0)] |  | 26 |
| `TotalVacationCurve` | `int` | [BsonDefaultValue(0)] |  | 28 |
| `TotalVacationCurvePercent` | `int` | [BsonDefaultValue(0)] |  | 30 |
| `TotalVacationCurveProcessed` | `int` | [BsonDefaultValue(0)] |  | 32 |
| `TotalVacationCurvePercentProcessed` | `int` | [BsonDefaultValue(0)] |  | 34 |
| `TotalTurnover` | `int` | [BsonDefaultValue(0)] |  | 36 |
| `TotalTurnoverPercent` | `int` | [BsonDefaultValue(0)] |  | 38 |
| `TotalTurnoverProcessed` | `int` | [BsonDefaultValue(0)] |  | 40 |
| `TotalTurnoverPercentProcessed` | `int` | [BsonDefaultValue(0)] |  | 42 |
| `CancelExecution` | `bool?` | [BsonDefaultValue(false)] |  | 44 |
| `TotalCanceled` | `int?` | [BsonDefaultValue(0)] |  | 46 |
| `LastExecutionId` | `Guid?` | [BsonDefaultValue(null)] |  | 48 |
| `HeadcountReferenceDate` | `DateTime?` | [BsonDefaultValue(null)] |  | 50 |
| `ConsiderAbsences` | `bool?` | [BsonDefaultValue(null)] |  | 52 |
| `ConsiderMaternity` | `bool?` | [BsonDefaultValue(null)] |  | 54 |
| `UseZeroBase` | `bool?` | [BsonDefaultValue(null)] |  | 56 |
| `Recalculation` | `bool?` | [BsonDefaultValue(false)] |  | 58 |
| `TotalRecalculate` | `int?` | [BsonDefaultValue(0)] |  | 60 |
| `TotalRecalculateProcessed` | `int?` | [BsonDefaultValue(0)] |  | 62 |
| `IntegrationJob` | `bool` | [BsonDefaultValue(false)] |  | 64 |
| `EnableBridge` | `bool` | [BsonDefaultValue(false)] |  | 66 |
| `JobsCutOffDate` | `DateTime?` | [BsonDefaultValue (null)] |  | 69 |
| `EmployerIds` | `List<Guid>` | [BsonDefaultValue(null)] |  | 71 |
| `EstablishmentIds` | `List<Guid>` | [BsonDefaultValue(null)] |  | 73 |
| `DepartmentIds` | `List<Guid>` | [BsonDefaultValue(null)] |  | 75 |
| `CostCenterGroupIds` | `List<Guid>` | [BsonDefaultValue(null)] |  | 77 |
| `CostCenterIds` | `List<Guid>` | [BsonDefaultValue(null)] |  | 79 |
| `AccountingItemIds` | `List<Guid>` | [BsonDefaultValue(null)] |  | 81 |
| `ValueClassIds` | `List<Guid>` | [BsonDefaultValue(null)] |  | 83 |
| `CategoryIds` | `List<Guid>` | [BsonDefaultValue(null)] |  | 85 |
| `EmployeeIds` | `List<Guid>` | [BsonDefaultValue(null)] |  | 87 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("BudgetCycleId") .Ascending("CompanyGroupId") .Descending("DateCreated") .Ascending("Status"))
```

## SimulationPlanningAlert

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1950`.

### HR.PeopleBudget.Library.SharedDomain.Entities.SimulationPlanningAlert

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SimulationPlanningAlert.cs:7`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationPlanningId` | `Guid` |  |  | 21 |
| `Message` | `string` |  |  | 22 |
| `EmployeeId` | `Guid?` | [BsonDefaultValue(null)] |  | 23 |
| `Year` | `int?` | [BsonDefaultValue(null)] |  | 25 |
| `Month` | `int?` | [BsonDefaultValue(null)] |  | 28 |
| `YearMonth` | `int?` | [BsonDefaultValue(null)] |  | 31 |
| `FormulaName` | `string?` | [BsonDefaultValue(null)] |  | 33 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("SimulationPlanningId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("SimulationPlanningId"))
```

## SimulationPlanningCalculation

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1963`.

### HR.PeopleBudget.Library.SharedDomain.Entities.SimulationPlanningCalculation

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SimulationPlanningCalculation.cs:10`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 13 |
| `BudgetCycleId` | `Guid` |  |  | 14 |
| `BudgetCycleSimulationId` | `Guid` |  |  | 15 |
| `ReferenceBaseId` | `Guid?` |  |  | 16 |
| `PremiseId` | `Guid?` |  |  | 17 |
| `GroupPremiseId` | `Guid?` |  |  | 18 |
| `PremiseType` | `EBudgetPremiseType` |  |  | 19 |
| `FormulatorReferenceId` | `Guid` |  |  | 20 |
| `AllocationId` | `Guid` |  |  | 21 |
| `AllocationReferenceId` | `Guid` |  |  | 22 |
| `Month` | `int` |  |  | 23 |
| `Year` | `int` |  |  | 24 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 25 |
| `TotalPremises` | `int` |  |  | 27 |
| `CalculationType` | `ESimulationCalculationType` |  |  | 28 |
| `SavedResult` | `bool` |  |  | 29 |
| `ErrorSendMessage` | `bool?` | [BsonDefaultValue(false)] |  | 30 |
| `Errors` | `string[]` | [BsonDefaultValue(null)] |  | 32 |
| `ErrorRetrys` | `int` | [BsonDefaultValue(0)] |  | 34 |
| `LockRetrys` | `int` | [BsonDefaultValue(0)] |  | 36 |
| `AggregateId` | `Guid?` | [BsonDefaultValue(null)] |  | 38 |
| `Recalculation` | `bool?` | [BsonDefaultValue(false)] |  | 40 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("FormulatorReferenceId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("CalculationType") .Ascending("SimulationId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("SimulationId") .Ascending("Month") .Ascending("Year") .Ascending("SavedResult"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## SimulationPlanningCalculationDynamicSubscription

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1984`.

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationDynamicSubscription

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationPlanningCalculationDynamicSubscription.cs:9`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 12 |
| `CalculationType` | `ESimulationCalculationType` |  |  | 13 |
| `AggregateId` | `Guid` |  |  | 14 |
| `SavedResult` | `bool` |  |  | 15 |
| `ProductStatus` | `EDynamicSubscriptionStatus` |  |  | 16 |
| `ResultSuccess` | `bool` |  |  | 17 |
| `ResultStatus` | `int` |  |  | 18 |
| `ResultMessage` | `string` |  |  | 19 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("AggregateId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## SimulationPlanningCalculationIds

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:1997`.

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationIds

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationPlanningCalculationIds.cs:9`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `BudgetCycleId` | `Guid` |  |  | 12 |
| `Month` | `short` |  |  | 13 |
| `Year` | `short` |  |  | 14 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 15 |
| `Page` | `int` |  |  | 17 |
| `CalculationType` | `ECalculationTypeId?` | [BsonDefaultValue(null)] |  | 18 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("BudgetCycleId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Month") .Ascending("Page") .Ascending("Year") .Ascending("BudgetCycleId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## SimulationPlanningCalculationJobVacancy

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2016`.

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationJobVacancy

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationPlanningCalculationJobVacancy.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 11 |
| `Month` | `short` |  |  | 12 |
| `Year` | `short` |  |  | 13 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 14 |
| `Page` | `int` |  |  | 16 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## SimulationPlanningCalculationMonth

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2028`.

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationMonth

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationPlanningCalculationMonth.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 11 |
| `Month` | `short` |  |  | 12 |
| `Year` | `short` |  |  | 13 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 14 |
| `CheckFinished` | `bool` |  |  | 16 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("SimulationId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## SimulationPlanningCalculationPercentage

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2042`.

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationPercentage

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationPlanningCalculationPercentage.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 11 |
| `Month` | `short` |  |  | 12 |
| `Year` | `short` |  |  | 13 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 14 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## SimulationPlanningCalculationRetry

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2054`.

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationRetry

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationPlanningCalculationRetry.cs:7`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 10 |
| `RetryError` | `bool` |  |  | 11 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## SimulationPlanningCalculationSave

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2066`.

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationSave

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationPlanningCalculationSave.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 11 |
| `FormulatorCalculationId` | `Guid` |  |  | 13 |
| `Month` | `int` |  |  | 15 |
| `Year` | `int` |  |  | 17 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 19 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("SimulationId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## SimulationPlanningCalculationTurnover

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2078`.

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationTurnover

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationPlanningCalculationTurnover.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 11 |
| `BudgetAllocationId` | `Guid` |  |  | 13 |
| `Month` | `int` |  |  | 15 |
| `Year` | `int` |  |  | 17 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 19 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("SimulationId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## SimulationPlanningCalculationTurnoverMonth

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2092`.

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationTurnoverMonth

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationPlanningCalculationTurnoverMonth.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 11 |
| `Month` | `short` |  |  | 12 |
| `Year` | `short` |  |  | 13 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 14 |
| `Page` | `int` |  |  | 16 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("SimulationId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## SimulationPlanningCalculationTurnoverPercent

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2106`.

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationTurnoverPercent

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationPlanningCalculationTurnoverPercent.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 11 |
| `CostCenterId` | `Guid?` |  |  | 12 |
| `AccountingItemId` | `Guid?` |  |  | 13 |
| `ValueClassId` | `Guid?` |  |  | 14 |
| `Month` | `short` |  |  | 15 |
| `Year` | `short` |  |  | 16 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 17 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("SimulationId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## SimulationPlanningCalculationVacationCurve

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2120`.

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationVacationCurve

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationPlanningCalculationVacationCurve.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 11 |
| `BudgetAllocationId` | `Guid` |  |  | 13 |
| `Month` | `int` |  |  | 15 |
| `Year` | `int` |  |  | 17 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 19 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("SimulationId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## SimulationPlanningCalculationVacationCurveMonth

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2134`.

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationVacationCurveMonth

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationPlanningCalculationVacationCurveMonth.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 11 |
| `Month` | `short` |  |  | 12 |
| `Year` | `short` |  |  | 13 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 14 |
| `Page` | `int` |  |  | 16 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("SimulationId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## SimulationPlanningCalculationVacationCurvePercent

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2148`.

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationVacationCurvePercent

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationPlanningCalculationVacationCurvePercent.cs:8`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 11 |
| `CostCenterId` | `Guid?` |  |  | 12 |
| `AccountingItemId` | `Guid?` |  |  | 13 |
| `ValueClassId` | `Guid?` |  |  | 14 |
| `Month` | `short` |  |  | 15 |
| `Year` | `short` |  |  | 16 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 17 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("SimulationId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("DateCreated"), new CreateIndexOptions { ExpireAfter = new System.TimeSpan(168, 0, 0) })
```

## SimulationPlanningError

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2162`.

### HR.PeopleBudget.Library.SharedDomain.Entities.SimulationPlanningError

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SimulationPlanningError.cs:6`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationPlanningId` | `Guid` |  |  | 16 |
| `Message` | `string` |  |  | 17 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("SimulationPlanningId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("SimulationPlanningId"))
```

## SimulationPlanningNominalImportError

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2175`.

### HR.PeopleBudget.Library.SharedDomain.Entities.SimulationPlanningNominalImportError

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SimulationPlanningNominalImportError.cs:6`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationPlanningNominalImportId` | `Guid` |  |  | 17 |
| `LineNumber` | `int` |  |  | 18 |
| `Message` | `string` |  |  | 19 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("SimulationPlanningNominalImportId") .Ascending("Active") .Ascending("LineNumber"))
```

## SimulationPlanningNonNominalImportError

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2187`.

### HR.PeopleBudget.Library.SharedDomain.Entities.SimulationPlanningNonNominalImportError

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SimulationPlanningNonNominalImportError.cs:6`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationPlanningNonNominalImportId` | `Guid` |  |  | 17 |
| `LineNumber` | `int` |  |  | 18 |
| `Message` | `string` |  |  | 19 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("SimulationPlanningNonNominalImportId") .Ascending("Active") .Ascending("LineNumber"))
```

## Syndicate

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2199`.

### HR.PeopleBudget.Library.SharedDomain.Entities.Syndicate

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Syndicate.cs:8`. Bases: `EntityHRPlatformHistory`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `EmployerId` | `Guid` | [BsonDefaultValue(null)] |  | 10 |
| `Name` | `string` | [BsonDefaultValue(null)] |  | 13 |
| `Identification` | `Identification?` | [BsonDefaultValue(null)] |  | 16 |
| `MinimumWage` | `decimal` | [BsonDefaultValue(null)] |  | 19 |
| `BaseDate` | `BaseDate` | [BsonDefaultValue(null)] |  | 22 |
| `TransportationVoucher` | `TransportationVoucher` | [BsonDefaultValue(null)] |  | 25 |
| `HRPlatformEmployerId` | `Guid` | [BsonDefaultValue(null)] |  | 28 |

Campos herdados de `EntityHRPlatformHistory` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatformHistory.cs:9`): `HRLastHistoryId: Guid?`.


Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.Syndicate

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/Syndicate.cs:7`. Bases: `SyndicateEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### PeopleBudget.Worker.Domain.Entities.Syndicate

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.Domain/Entities/Syndicate.cs:7`. Bases: `SyndicateEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("HRPlatformId") .Descending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

## SyndicateHistory

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2213`.

### HR.PeopleBudget.Library.SharedDomain.Entities.SyndicateHistory

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SyndicateHistory.cs:9`. Bases: `Syndicate`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `ParentEntityId` | `Guid` |  |  | 11 |

Campos herdados de `Syndicate` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Syndicate.cs:8`): `EmployerId: Guid`, `Name: string`, `Identification: Identification?`, `MinimumWage: decimal`, `BaseDate: BaseDate`, `TransportationVoucher: TransportationVoucher`, `HRPlatformEmployerId: Guid`.


Campos herdados de `EntityHRPlatformHistory` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatformHistory.cs:9`): `HRLastHistoryId: Guid?`.


Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("ParentEntityId"))
```

## TableIndex

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2224`.

### HR.PeopleBudget.Library.SharedDomain.Entities.TableIndex

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/TableIndex.cs:7`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CompanyGroupId` | `Guid` |  |  | 9 |
| `PurposeTableId` | `Guid` |  |  | 11 |
| `Name` | `string` |  |  | 13 |
| `Category` | `ETableIndexCategory` |  |  | 15 |
| `Reference` | `ETableIndexReference` |  |  | 17 |
| `StartDate` | `DateTime` |  |  | 19 |
| `EndDate` | `DateTime?` |  |  | 21 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

## TableIndexComposition

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2233`.

### HR.PeopleBudget.Library.SharedDomain.Entities.TableIndexComposition

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/TableIndexComposition.cs:10`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `TableIndexId` | `Guid` |  |  | 12 |
| `Status` | `ICollection<ETableIndexStatus>` | [BsonDefaultValue(null)] |  | 14 |
| `EmployeeCategories` | `ICollection<EEmploymentType>` | [BsonDefaultValue(null)] |  | 17 |
| `ReferenceIds` | `ICollection<Guid>` | [BsonDefaultValue(null)] |  | 20 |
| `CalculationType` | `ECalculationType?` | [BsonDefaultValue(null)] |  | 23 |
| `CalculationValue` | `decimal?` | [BsonDefaultValue(null)] |  | 26 |
| `CalculationAdditionalValue` | `decimal?` | [BsonDefaultValue(null)] |  | 29 |
| `RangeType` | `ERangeType?` | [BsonDefaultValue(null)] |  | 32 |
| `RangeCalculationType` | `ERangeCalculationType?` | [BsonDefaultValue(null)] |  | 35 |
| `Ranges` | `ICollection<TableIndexCompositionRange>` | [BsonDefaultValue(null)] |  | 38 |
| `ReferenceBenefitPlanCodes` | `ICollection<string>` | [BsonDefaultValue(null)] |  | 41 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

## TextCulture

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2242`.

### HR.PeopleBudget.Library.SharedDomain.Entities.TextCulture

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/TextCulture.cs:13`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Feature` | `string` |  |  | 15 |
| `Texts` | `IEnumerable<TextObject>` |  |  | 17 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

## TributaryAllocation

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2251`.

### HR.PeopleBudget.Library.SharedDomain.Entities.TributaryAllocation

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/TributaryAllocation.cs:8`. Bases: `EntityHRPlatformHistory`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `TaxAllotmentCode` | `string` | [BsonDefaultValue(null)] |  | 10 |
| `EmployerId` | `Guid` | [BsonDefaultValue(null)] |  | 13 |
| `EstablishmentId` | `Guid` | [BsonDefaultValue(null)] |  | 16 |
| `Name` | `string` | [BsonDefaultValue(null)] |  | 19 |
| `Allocation` | `Allocation` | [BsonDefaultValue(null)] |  | 22 |
| `PensionFund` | `PensionFund` | [BsonDefaultValue(null)] |  | 25 |
| `Contractor` | `Identification` | [BsonDefaultValue(null)] |  | 28 |
| `Owner` | `Identification` | [BsonDefaultValue(null)] |  | 31 |
| `HRPlatformEmployerId` | `Guid?` | [BsonDefaultValue(null)] |  | 34 |
| `HRPlatformEstablishmentId` | `Guid?` | [BsonDefaultValue(null)] |  | 37 |

Campos herdados de `EntityHRPlatformHistory` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatformHistory.cs:9`): `HRLastHistoryId: Guid?`.


Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.TributaryAllocation

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/TributaryAllocation.cs:7`. Bases: `TributaryAllocationEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### PeopleBudget.Worker.Domain.Entities.TributaryAllocation

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.Domain/Entities/TributaryAllocation.cs:7`. Bases: `TributaryAllocationEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active") .Descending("HRPlatformId") .Descending("HRPlatformMdmDeleted"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("TaxAllotmentCode") .Ascending("HRPlatformEmployerId") .Ascending("Active") .Ascending("HRPlatformId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

## TributaryAllocationHistory

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2270`.

### HR.PeopleBudget.Library.SharedDomain.Entities.TributaryAllocationHistory

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/TributaryAllocationHistory.cs:9`. Bases: `TributaryAllocation`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `ParentEntityId` | `Guid` |  |  | 11 |

Campos herdados de `TributaryAllocation` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/TributaryAllocation.cs:8`): `TaxAllotmentCode: string`, `EmployerId: Guid`, `EstablishmentId: Guid`, `Name: string`, `Allocation: Allocation`, `PensionFund: PensionFund`, `Contractor: Identification`, `Owner: Identification`, `HRPlatformEmployerId: Guid?`, `HRPlatformEstablishmentId: Guid?`.


Campos herdados de `EntityHRPlatformHistory` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatformHistory.cs:9`): `HRLastHistoryId: Guid?`.


Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("ParentEntityId"))
```

## TurnoverPercent

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2281`.

### HR.PeopleBudget.Library.SharedDomain.Entities.TurnoverPercent

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/TurnoverPercent.cs:12`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CompanyGroupId` | `Guid` |  |  | 14 |
| `SimulationPlanningId` | `Guid` |  |  | 15 |
| `CostCenterId` | `Guid` |  |  | 16 |
| `ValueClassId` | `Guid?` |  |  | 17 |
| `AccountingItemId` | `Guid?` |  |  | 18 |
| `Month` | `int` |  |  | 19 |
| `Year` | `int` |  |  | 20 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 21 |
| `Percent` | `decimal` |  |  | 23 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("AccountingItemId") .Ascending("CostCenterId") .Ascending("Month") .Ascending("SimulationPlanningId") .Ascending("ValueClassId") .Ascending("Year"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("SimulationPlanningId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("CompanyGroupId") .Ascending("SimulationPlanningId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("CompanyGroupId") .Ascending("CostCenterId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("CompanyGroupId") .Ascending("_id"))
```

## VacationCurvePercent

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2307`.

### HR.PeopleBudget.Library.SharedDomain.Entities.VacationCurvePercent

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/VacationCurvePercent.cs:12`. Bases: `Entity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CompanyGroupId` | `Guid` |  |  | 14 |
| `SimulationPlanningId` | `Guid` |  |  | 15 |
| `CostCenterId` | `Guid` |  |  | 16 |
| `ValueClassId` | `Guid?` |  |  | 17 |
| `AccountingItemId` | `Guid?` |  |  | 18 |
| `Month` | `int` |  |  | 19 |
| `Year` | `int` |  |  | 20 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 21 |
| `Percent` | `decimal` |  |  | 23 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("AccountingItemId") .Ascending("CostCenterId") .Ascending("Month") .Ascending("SimulationPlanningId") .Ascending("ValueClassId") .Ascending("Year"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Active") .Ascending("CompanyGroupId") .Ascending("SimulationPlanningId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("SimulationPlanningId"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("CompanyGroupId") .Ascending("CostCenterId"))
```

## ValueClass

Database: tenant. Fonte dos indices: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Indexes/MongoIndexCreation.cs:2330`.

### HR.PeopleBudget.Library.SharedDomain.Entities.ValueClass

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/ValueClass.cs:7`. Bases: `EntityHRPlatform`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CompanyGroupId` | `Guid` |  |  | 9 |
| `EmployerId` | `Guid?` | [BsonDefaultValue(null)] |  | 11 |
| `Name` | `string` | [BsonDefaultValue(null)] |  | 14 |
| `Code` | `string` | [BsonDefaultValue(null)] |  | 17 |
| `Number` | `string` | [BsonDefaultValue(null)] |  | 20 |

Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Worker.Domain.Entities.ValueClass

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.Domain/Entities/ValueClass.cs:6`. Bases: `AccountingValueClassEntity`.



| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### Indices declarados

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Descending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("HRPlatformId") .Descending("HRPlatformBusinessDateUpdated"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("Number") .Ascending("CompanyGroupId") .Ascending("EmployerId") .Ascending("Active"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("_id") .Ascending("Active") .Ascending("EmployerId") .Ascending("Code"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("_id") .Ascending("CompanyGroupId") .Ascending("Active") .Ascending("EmployerId") .Ascending("Code"))
```

```csharp
new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("CompanyGroupId") .Ascending("EmployerId") .Ascending("Number") .Ascending("Active"))
```

## Entidades auxiliares e sem declaracao de indice

Estas classes foram encontradas em pastas Entities, mas nao possuem nome homonimo no criador de indices. Podem representar documentos, subdocumentos ou estruturas de apoio. Confirme o repositorio e o serializer antes de trata-las como colecoes.

### HR.PeopleBudget.Library.SharedDomain.Entities.B2B.AuthInformation

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/B2B/TenantInformation.cs:117`. Bases: .

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `TenantId` | `Guid` |  |  | 119 |
| `Name` | `string` |  |  | 120 |
| `SmallName` | `string` |  |  | 121 |
| `IsActive` | `bool` |  |  | 122 |
| `CreationDate` | `DateTime` |  |  | 123 |
### HR.PeopleBudget.Library.SharedDomain.Entities.B2B.B2B

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/B2B/B2B.cs:7`. Bases: IEquatable<B2B>.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Id` | `Guid` |  | Auto-generated Id | 12 |
| `TenantCompanyRelationshipId` | `Guid` |  | Tenant Company Relationship id | 17 |
| `PartnerAccessId` | `Guid` |  | Partner Access Id | 22 |
| `Access` | `EPartnerAccess` |  | Access enum | 27 |
| `DateCreated` | `DateTime` |  | Creation date | 32 |
### HR.PeopleBudget.Library.SharedDomain.Entities.BudgetCycleControlsLocksProcessing

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/BudgetCycleControlsLocksProcessing.cs:7`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `BudgetCycleId` | `Guid` |  |  | 22 |
| `StartCalculation` | `DateTime?` |  |  | 23 |
| `EndCalculation` | `DateTime?` |  |  | 24 |
| `Status` | `EBudgetCycleControlsLocksProcessingStatus` |  |  | 25 |
| `CalculationType` | `EBudgetCycleControlsLocksProcessingCalculationType` |  |  | 26 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.CancelAccountingLotProcessingLog

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/CancelAccountingLotProcessingLog.cs:9`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CorrelationId` | `Guid` | [BsonDefaultValue(null)] |  | 11 |
| `TenantId` | `Guid` | [BsonDefaultValue(null)] |  | 14 |
| `PersonId` | `Guid` | [BsonDefaultValue(null)] |  | 17 |
| `PersonName` | `string` | [BsonDefaultValue(null)] |  | 20 |
| `AccountingLotIds` | `List<Guid>` | [BsonDefaultValue(null)] |  | 23 |
| `TotalLotsAffected` | `int` | [BsonDefaultValue(null)] |  | 26 |
| `BudgetCycleId` | `Guid?` | [BsonDefaultValue(null)] |  | 29 |
| `HasControlsLocksActive` | `bool` | [BsonDefaultValue(null)] |  | 32 |
| `HasHeadcountControl` | `bool` | [BsonDefaultValue(null)] |  | 35 |
| `HasSalaryMassControl` | `bool` | [BsonDefaultValue(null)] |  | 38 |
| `RequestedAt` | `DateTime` | [BsonDefaultValue(null)] |  | 41 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.B2B.CarolAppLastExecution

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/B2B/TenantInformation.cs:76`. Bases: .

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Timestamp` | `DateTime` |  |  | 78 |
| `StartDate` | `DateTime` |  |  | 79 |
| `EndDate` | `DateTime` |  |  | 80 |
| `TaskId` | `string` |  |  | 81 |
| `Status` | `ECarolAppExecutionStatus` |  |  | 82 |
### HR.PeopleBudget.Library.SharedDomain.Entities.EnterpriseEnvironment.CarolEnvironment

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/EnterpriseEnvironment/CarolEnvironment.cs:5`. Bases: .

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `TenantId` | `Guid` |  |  | 7 |
| `TenantName` | `string` |  |  | 8 |
| `ApiKey` | `string` |  |  | 9 |
| `ConnectorId` | `string` |  |  | 10 |
| `ConnectorName` | `string` |  |  | 11 |
### HR.PeopleBudget.Library.SharedDomain.Entities.CheckingAccountControlsLocks

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/CheckingAccountControlsLocks.cs:10`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `BudgetCycleId` | `Guid` | [BsonDefaultValue(null)] |  | 12 |
| `CostCenterId` | `Guid` | [BsonDefaultValue(null)] |  | 14 |
| `AccountingItemId` | `Guid?` | [BsonDefaultValue(null)] |  | 16 |
| `ValueClassId` | `Guid?` | [BsonDefaultValue(null)] |  | 18 |
| `BudgetHeadCount` | `int` | [BsonDefaultValue(0)] |  | 20 |
| `BudgetSalaryMass` | `decimal` | [BsonDefaultValue(0)] |  | 22 |
| `RealizedHeadCount` | `int` | [BsonDefaultValue(0)] |  | 24 |
| `RealizedSalaryMass` | `decimal` | [BsonDefaultValue(0)] |  | 26 |
| `InitialHeadCount` | `int` | [BsonDefaultValue(0)] |  | 28 |
| `InitialSalaryMass` | `decimal` | [BsonDefaultValue(0)] |  | 30 |
| `TotalHeadCount` | `int` | [BsonDefaultValue(0)] |  | 32 |
| `TotalSalaryMass` | `decimal` | [BsonDefaultValue(0)] |  | 34 |
| `Months` | `List<CheckingAccountControlsLocksMonth>` | [BsonDefaultValue(null)] |  | 36 |
| `Requests` | `List<CheckingAccountControlsLocksRequest>` | [BsonDefaultValue(null)] |  | 38 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.EnterpriseEnvironment.ClientCredentials

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/EnterpriseEnvironment/ClientCredentials.cs:7`. Bases: .

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `ClientId` | `string` |  |  | 9 |
| `ClientSecret` | `string` |  |  | 10 |
### HR.PeopleBudget.Library.SharedDomain.Helpers.Entities.CostCenterApportionmentHelper

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain.Helpers/Entities/CostCenterApportionmentHelper.cs:7`. Bases: .

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### HR.PeopleBudget.Library.SharedDomain.Entities.CostCenterGroupImportLineErrors

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/CostCenterGroupImportLineErrors.cs:7`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CostCenterGroupImportId` | `Guid` | [BsonDefaultValue(null)] |  | 9 |
| `Message` | `string` | [BsonDefaultValue(null)] |  | 12 |
| `LineNumber` | `int` | [BsonDefaultValue(null)] |  | 14 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.CostCenterTransfer

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/CostCenterTransfer.cs:11`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CostCenterGroupsOriginId` | `List<Guid>` | [BsonDefaultValue(null)] |  | 13 |
| `CostCenterTransferEnsembleId` | `Guid` | [BsonDefaultValue(null)] |  | 16 |
| `CostCenterGroupDestinationId` | `Guid` | [BsonDefaultValue(null)] |  | 19 |
| `Status` | `ECostCenterTransferStatus` | [BsonDefaultValue(null)] |  | 22 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.CostCenterTransferEnsemble

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/CostCenterTransferEnsemble.cs:10`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CompanyGroupId` | `Guid` |  |  | 12 |
| `UserId` | `string` | [BsonDefaultValue(null)] |  | 14 |
| `TotalCostCenter` | `int` | [BsonDefaultValue(null)] |  | 17 |
| `TotalTransfered` | `int` | [BsonDefaultValue(null)] |  | 20 |
| `TotalValidated` | `int` | [BsonDefaultValue(null)] |  | 23 |
| `Status` | `ECostCenterTransferStatus` | [BsonDefaultValue(null)] |  | 26 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.CostCenterTransferError

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/CostCenterTransferError.cs:9`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CostCenterTransferId` | `Guid` | [BsonDefaultValue(null)] |  | 11 |
| `Message` | `string` | [BsonDefaultValue(null)] |  | 14 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.CostCenterTransferExecution

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/CostCenterTransferExecution.cs:9`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CostCenterTransferId` | `Guid` | [BsonDefaultValue(null)] |  | 11 |
| `CostCenterTransferEnsembleId` | `Guid` | [BsonDefaultValue(null)] |  | 14 |
| `CostCenterGroupOriginId` | `Guid` | [BsonDefaultValue(null)] |  | 17 |
| `Validated` | `bool` | [BsonDefaultValue(null)] |  | 20 |
| `CostCenterId` | `Guid` | [BsonDefaultValue(null)] |  | 23 |
| `Transfered` | `bool` | [BsonDefaultValue(null)] |  | 26 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.EntityHRPlatform

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `HRPlatformId` | `Guid` |  |  | 10 |
| `HRPlatformSource` | `EHRPPlatformSource` |  |  | 12 |
| `HRPlatformCorrelationId` | `Guid` |  |  | 14 |
| `HRPlatformBusinessDateUpdated` | `DateTime` |  |  | 16 |
| `HRPlatformIntegrationDateUpdated` | `DateTime` |  |  | 18 |
| `HRPlatformMdmDeleted` | `bool` |  |  | 20 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.EntityHRPlatformHistory

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatformHistory.cs:9`. Bases: EntityHRPlatform.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `HRLastHistoryId` | `Guid?` |  |  | 11 |

Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.ExportQueueConsolidated

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/ExportQueueConsolidated.cs:11`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `BudgetCycleId` | `Guid` |  |  | 20 |
| `ExportType` | `EExportConsolidatedType` |  |  | 21 |
| `ExportQueueId` | `IEnumerable<Guid>` | [BsonDefaultValue(null)] |  | 23 |
| `DownloadLink` | `string` | [BsonDefaultValue(null)] |  | 26 |
| `Status` | `EExportQueueStatus` |  |  | 29 |
| `PermissionDataAccessId` | `Guid?` | [BsonDefaultValue(null)] |  | 31 |
| `UserName` | `string` | [BsonDefaultValue(null)] |  | 34 |
| `Filter` | `FilterExport` | [BsonDefaultValue(null)] |  | 37 |
| `FileName` | `string` | [BsonDefaultValue(null)] |  | 40 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.ExportQueueConsolidatedDetail

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/ExportQueueConsolidatedDetail.cs:11`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `ExportQueueConsolidatedId` | `Guid` | [BsonDefaultValue(null)] |  | 33 |
| `EmployeeId` | `Guid?` | [BsonDefaultValue(null)] |  | 35 |
| `RequestCode` | `string` | [BsonDefaultValue(null)] |  | 37 |
| `EmployerId` | `Guid?` | [BsonDefaultValue(null)] |  | 39 |
| `FileOrigin` | `EConsolidatedExportFileOrigin` |  |  | 41 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.EnterpriseEnvironment.FluigEnvironment

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/EnterpriseEnvironment/FluigEnvironment.cs:5`. Bases: .

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `TenantId` | `Guid` |  |  | 7 |
| `TenantName` | `string` |  |  | 8 |
### HR.PeopleBudget.Library.SharedDomain.Entities.Formula.FormulaInformation

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Formula/FormulaInformation.cs:12`. Bases: .

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Id` | `Guid` |  |  | 15 |
| `Name` | `string` |  |  | 16 |
| `FormulaId` | `Guid` |  |  | 17 |
| `EnvironmentType` | `EEnvironmentType` |  |  | 18 |
### PeopleBudget.Worker.Formulator.Domain.Entities.FormulatorManagement

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/FormulatorManagement.cs:8`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `HashBusinessFunction` | `string` |  |  | 17 |
| `HashStandardCalculation` | `string` | [BsonDefaultValue(null)] |  | 19 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Migrations.Domain.Entities.Migration

Fonte: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Domain/Entities/Migration.cs:7`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `TenantId` | `Guid` |  |  | 9 |
| `TenantSmallName` | `string` |  |  | 10 |
| `Name` | `string` |  |  | 11 |
| `VersionSchema` | `Version` |  |  | 12 |
| `IsUp` | `bool` |  |  | 13 |
| `ApplyingDateTime` | `DateTime` |  |  | 14 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Migrations.Domain.Entities.MigrationResult

Fonte: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Domain/Entities/MigrationResult.cs:9`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CurrentVersion` | `Version` |  |  | 11 |
| `MigrationSteps` | `List<MigrationStepResult>` |  |  | 12 |
| `ServerAdress` | `string` |  |  | 13 |
| `DatabaseName` | `string` |  |  | 14 |
| `TenantId` | `Guid` |  |  | 15 |
| `Finished` | `bool` |  |  | 16 |
| `StartDate` | `DateTime` |  |  | 17 |
| `FinishDate` | `DateTime` |  |  | 18 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.OvertimeCurve

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/OvertimeCurve.cs:9`. Bases: SimulationManagementOvertime.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|


Campos herdados de `SimulationManagementOvertime` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SimulationManagementOvertime.cs:9`): `SimulationManagementId: Guid`, `OvertimeType: ESimulationManagementOvertimeType`, `EstablishmentId: Guid?`, `DepartmentId: Guid?`, `CostCenterId: Guid`, `AccountingItemId: Guid?`, `ValueClassId: Guid?`, `EmployerId: Guid?`, `Months: List<SimulationManagementOvertimeMonth>`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.B2B.PartnerAccess

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/B2B/PartnerAccess.cs:6`. Bases: IEquatable<PartnerAccess>.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Id` | `Guid` |  |  | 8 |
| `CNPJ` | `string` |  |  | 9 |
| `Code` | `string` |  |  | 10 |
| `SocialReason` | `string` |  |  | 11 |
| `OAuthClientId` | `string` |  |  | 12 |
| `IsActive` | `bool` |  |  | 13 |
| `EnableInstallmentAudit` | `bool` |  |  | 14 |
| `IsSimulationInactive` | `bool` |  |  | 15 |
### HR.PeopleBudget.Library.SharedDomain.Entities.B2B.PersonCompanyRelationship

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/B2B/PersonCompanyRelationship.cs:7`. Bases: IEquatable<PersonCompanyRelationship>.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Id` | `Guid` |  | Auto-generated Id | 12 |
| `TenantCompanyRelationshipId` | `Guid` |  | Reference to TenantCompanyRelationship Collection | 17 |
| `Registration` | `string` |  | Registration of the person related | 22 |
| `CPF` | `string` |  | CPF of the person related | 27 |
| `Active` | `bool` |  |  | 29 |
| `DateCreated` | `DateTime` |  |  | 31 |
### HR.PeopleBudget.Library.SharedDomain.Entities.ProcessingCenter

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/ProcessingCenter.cs:10`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `CompanyGroupId` | `Guid` |  |  | 12 |
| `Routine` | `EProcessingCenterRoutine` |  |  | 13 |
| `ProcessOriginId` | `Guid` |  |  | 14 |
| `ProcessName` | `string` |  |  | 15 |
| `PersonId` | `Guid` |  |  | 16 |
| `UserName` | `string` |  |  | 17 |
| `Status` | `EProcessingCenterStatus` |  |  | 18 |
| `TotalProcessing` | `int` |  |  | 19 |
| `TotalProcessed` | `int` |  |  | 20 |
| `BudgetCycleId` | `Guid?` | [BsonDefaultValue(null)] |  | 22 |
| `BudgetCycleName` | `string` | [BsonDefaultValue(null)] |  | 24 |
| `BudgetCycleStartDate` | `DateTime?` | [BsonDefaultValue(null)] |  | 26 |
| `BudgetCycleEndDate` | `DateTime?` | [BsonDefaultValue(null)] |  | 28 |
| `Progress` | `decimal` |  |  | 31 |
| `Errors` | `List<string>` |  |  | 40 |
| `Warnings` | `List<string>` |  |  | 41 |
| `StopOnFirstError` | `bool` |  |  | 43 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.EnterpriseEnvironment.RacEnvironment

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/EnterpriseEnvironment/RacEnvironment.cs:5`. Bases: .

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `TenantId` | `Guid` |  |  | 7 |
| `TenantName` | `string` |  |  | 8 |
| `ClientCredentialsAuth` | `ClientCredentials` |  |  | 9 |
| `TenantAbbreviatedName` | `string` |  |  | 10 |
### HR.PeopleBudget.Library.SharedDomain.Entities.ReferenceBaseError

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/ReferenceBaseError.cs:6`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `ReferenceBaseId` | `Guid` |  |  | 16 |
| `Message` | `string` |  |  | 17 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.RequestDataLoadConfirmation

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/RequestDataLoadConfirmation.cs:20`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Confirmed` | `bool` |  | Se a Pessoa Implantadora confirmou a conferencia dos grupos. | 23 |
| `CorrelationId` | `Guid` |  | Correlacao da carga de Empresas vigente quando o aceite foi dado. E o que amarra a confirmacao a ESTA carga: outra correlacao significa outra base, e o aceite nao vale. | 29 |
| `CompanyGroupIds` | `ICollection<Guid>` |  | Grupos de empresas conferidos. Colecao nao pode ser readonly: o driver do Mongo nao desserializa campos somente leitura. | 35 |
| `ConfirmedAt` | `DateTime?` |  | Momento da ultima confirmacao, em UTC. Nulo enquanto nunca confirmado. | 38 |
| `ConfirmedBy` | `string` |  | Nome de quem confirmou, preservado para auditoria da implantacao. | 41 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.RequestHistory

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/RequestHistory.cs:6`. Bases: Request.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `ParentEntityId` | `Guid` |  |  | 8 |

Campos herdados de `Request` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Request.cs:11`): `EmployerId: Guid`, `HRPlatformEmployerId: Guid?`, `EmployeeId: Guid?`, `Code: string`, `Type: ERequestType`, `Status: ERequestStatus`, `OpeningDate: DateTime`, `CancellationDate: DateTime?`, `CompletionDate: DateTime?`, `ExpectedDate: DateTime?`, `RequestingEmployerId: Guid?`, `RequestingEmployeeId: Guid?`, `DepartmentId: Guid?`, `EstablishmentId: Guid?`, `FunctionId: Guid?`, `CareerLevelId: Guid?`, `SalaryRangeId: Guid?`, `SalaryValue: double`, `NumberOfVacancies: int`, `NumberOfDaysNotice: int`, `DismissalReasonType: string`, `DismissalType: string`, `OriginEstablishmentId: Guid?`, `OriginDepartmentId: Guid?`, `DepartmentChangeReasonType: string`, `OriginFunctionId: Guid?`, `OriginCareerLevelId: Guid?`, `OriginSalaryRangeId: Guid?`, `FunctionChangeReasonType: string`, `OriginSalaryValue: double`, `SalaryChangeReasonType: string`, `CostCenterId: Guid?`, `AccountingItemId: Guid?`, `ValueClassId: Guid?`.


Campos herdados de `EntityHRPlatformHistory` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatformHistory.cs:9`): `HRLastHistoryId: Guid?`.


Campos herdados de `EntityHRPlatform` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/Base/EntityHRPlatform.cs:8`): `HRPlatformId: Guid`, `HRPlatformSource: EHRPPlatformSource`, `HRPlatformCorrelationId: Guid`, `HRPlatformBusinessDateUpdated: DateTime`, `HRPlatformIntegrationDateUpdated: DateTime`, `HRPlatformMdmDeleted: bool`.


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.ScenariosConsolidationCopy

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/ScenariosConsolidationCopy.cs:9`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `BudgetCycleId` | `Guid` |  |  | 19 |
| `Username` | `string` |  |  | 20 |
| `Status` | `EScenariosConsolidationCopyStatus` |  |  | 22 |
| `TotalProcessing` | `int` | [BsonDefaultValue(0)] |  | 24 |
| `TotalProcessed` | `int` | [BsonDefaultValue(0)] |  | 27 |
| `ProcessedPages` | `List<string>` | [BsonDefaultValue(null)] |  | 30 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.ScenariosConsolidationExport

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/ScenariosConsolidationExport.cs:10`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `BudgetCycleId` | `Guid` |  |  | 25 |
| `Username` | `string` |  |  | 26 |
| `DownloadLink` | `string` |  |  | 27 |
| `Filename` | `string` |  |  | 28 |
| `Status` | `EScenariosConsolidationExportStatus` |  |  | 29 |
| `TotalProcessing` | `int` | [BsonDefaultValue(0)] |  | 31 |
| `TotalProcessed` | `int` | [BsonDefaultValue(0)] |  | 34 |
| `TotalAllocationProcessing` | `int` | [BsonDefaultValue(0)] |  | 37 |
| `TotalAllocationProcessed` | `int` | [BsonDefaultValue(0)] |  | 40 |
| `CorrelationId` | `Guid?` | [BsonDefaultValue(null)] |  | 43 |
| `IntegrationType` | `EIntegrationType` | [BsonDefaultValue(EIntegrationType.FileCsv)] |  | 46 |
| `RequestId` | `string` | [BsonDefaultValue(null)] |  | 49 |
| `CenarioId` | `string` | [BsonDefaultValue(null)] |  | 52 |
| `TotalMessagesToSent` | `int` | [BsonDefaultValue(0)] |  | 55 |
| `TotalMessagesSent` | `int` | [BsonDefaultValue(0)] |  | 58 |
| `DateEndProcess` | `DateTime?` | [BsonDefaultValue(null)] |  | 61 |
| `Intention` | `GesplanRequestScenarioCosolidationOutputDTO` | [BsonDefaultValue(null)] |  | 64 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.ScenariosConsolidationExportError

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/ScenariosConsolidationExportError.cs:6`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `ScenariosConsolidationExportId` | `Guid` |  |  | 14 |
| `Message` | `string` |  |  | 15 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationManagementCalculationBridge

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationManagementCalculationBridge.cs:8`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 11 |
| `Month` | `short` |  |  | 12 |
| `Year` | `short` |  |  | 13 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 14 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationManagementCalculationConciliation

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationManagementCalculationConciliation.cs:8`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 11 |
| `Month` | `short` |  |  | 12 |
| `Year` | `short` |  |  | 13 |
| `YearMonth` | `int` | [BsonDefaultValue(null)] |  | 14 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Management.Domain.Entities.SimulationManagementClone

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/SimulationManagement.cs:7`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|


Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.SimulationManagementJobIntegration

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SimulationManagementJobIntegration.cs:7`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationManagementId` | `Guid` |  |  | 21 |
| `Status` | `ESimulationManagementJobIntegrationStatus` |  |  | 22 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.SimulationManagementOvertimeMonth

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SimulationManagementOvertimeMonth.cs:3`. Bases: .

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Month` | `string` |  |  | 11 |
| `OvertimeValue` | `decimal` |  |  | 12 |
### PeopleBudget.Management.Domain.Entities.SimulationPlanningClone

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/SimulationPlanningClone.cs:7`. Bases: SimulationPlanningEntity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

### HR.PeopleBudget.Library.SharedDomain.Entities.SimulationPlanningNominalImport

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SimulationPlanningNominalImport.cs:10`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `BudgetCycleId` | `Guid` |  |  | 12 |
| `SimulationIds` | `ICollection<Guid>` |  |  | 14 |
| `FileId` | `Guid` |  |  | 16 |
| `FileName` | `string` |  |  | 18 |
| `PersonId` | `Guid` |  |  | 20 |
| `Date` | `DateTime` |  |  | 22 |
| `Status` | `EBudgetCycleImportStatus` |  |  | 24 |
| `Progress` | `int` |  |  | 26 |
| `HeaderColumns` | `string` |  |  | 28 |
| `ValidationProcessedBytes` | `long` |  |  | 30 |
| `ImportationProcessedBytes` | `long` |  |  | 32 |
| `TotalBytes` | `long` |  |  | 34 |
| `ValidationProcessedLines` | `int` |  |  | 36 |
| `ImportationProcessedLines` | `int` |  |  | 38 |
| `TotalLines` | `int` |  |  | 40 |
| `LastImportationUpdate` | `DateTime?` |  |  | 42 |
| `ParentId` | `Guid?` |  |  | 44 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.SimulationPlanningNominalValues

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SimulationPlanningNominalValues.cs:8`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationPlanningNominalImportId` | `Guid` |  |  | 10 |
| `BudgetCycleId` | `Guid?` |  |  | 12 |
| `SimulationId` | `Guid?` |  |  | 14 |
| `EmployerId` | `Guid` |  |  | 16 |
| `EmployeeId` | `Guid` |  |  | 18 |
| `LedgerAccountId` | `Guid` |  |  | 20 |
| `CostCenterId` | `Guid` |  |  | 22 |
| `AccountingItemId` | `Guid?` |  |  | 24 |
| `ValueClassId` | `Guid?` |  |  | 26 |
| `Months` | `IEnumerable<YearMonthValue>` |  |  | 28 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.SimulationPlanningNonNominalImport

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SimulationPlanningNonNominalImport.cs:10`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `BudgetCycleId` | `Guid` |  |  | 12 |
| `SimulationIds` | `ICollection<Guid>` |  |  | 14 |
| `FileId` | `Guid` |  |  | 16 |
| `FileName` | `string` |  |  | 18 |
| `PersonId` | `Guid` |  |  | 20 |
| `Date` | `DateTime` |  |  | 22 |
| `Status` | `EBudgetCycleImportStatus` |  |  | 24 |
| `Progress` | `int` |  |  | 26 |
| `HeaderColumns` | `string` |  |  | 28 |
| `ValidationProcessedBytes` | `long` |  |  | 30 |
| `ImportationProcessedBytes` | `long` |  |  | 32 |
| `TotalBytes` | `long` |  |  | 34 |
| `ValidationProcessedLines` | `int` |  |  | 36 |
| `ImportationProcessedLines` | `int` |  |  | 38 |
| `TotalLines` | `int` |  |  | 40 |
| `LastImportationUpdate` | `DateTime?` |  |  | 42 |
| `ParentId` | `Guid?` |  |  | 44 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.SimulationPlanningNonNominalValues

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/SimulationPlanningNonNominalValues.cs:8`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationPlanningNonNominalImportId` | `Guid` |  |  | 10 |
| `BudgetCycleId` | `Guid?` |  |  | 12 |
| `SimulationId` | `Guid?` |  |  | 14 |
| `EstablishmentId` | `Guid` |  |  | 16 |
| `DepartmentId` | `Guid` |  |  | 18 |
| `LedgerAccountId` | `Guid` |  |  | 20 |
| `CostCenterId` | `Guid` |  |  | 22 |
| `EmployerId` | `Guid` |  |  | 24 |
| `AccountingItemId` | `Guid?` |  |  | 26 |
| `ValueClassId` | `Guid?` |  |  | 28 |
| `Months` | `IEnumerable<YearMonthValue>` |  |  | 30 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningStartCalculation

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Entities/SimulationPlanningStartCalculation.cs:8`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `SimulationId` | `Guid` |  |  | 11 |
| `Recalculation` | `bool` |  |  | 12 |
| `CalculationType` | `ESimulationCalculationType` |  |  | 13 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .

### HR.PeopleBudget.Library.SharedDomain.Entities.B2B.TenantCompanyRelationship

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/B2B/TenantCompanyRelationship.cs:10`. Bases: IEquatable<TenantCompanyRelationship>.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `Id` | `Guid` |  | Auto-generated Id | 15 |
| `TenantInformationId` | `Guid` |  | Reference to TenantInformation Collection | 20 |
| `CNPJ` | `string` |  | CNPJ of the company related | 25 |
| `SocialReason` | `string` |  | SocialReason of the company related | 30 |
### HR.PeopleBudget.Library.SharedDomain.Entities.UserScreenFilter

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Entities/UserScreenFilter.cs:14`. Bases: Entity.

| Propriedade | Tipo C# | Atributos | Descricao XML | Linha |
|---|---|---|---|---|

| `PersonId` | `Guid` |  |  | 16 |
| `ScreenKey` | `EUserScreenKey` |  |  | 18 |
| `Kind` | `EUserScreenFilterKind` |  |  | 20 |
| `Name` | `string` |  |  | 22 |
| `IsDefault` | `bool` |  |  | 24 |
| `Payload` | `string` |  |  | 26 |

Campos herdados de `Entity` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Domain/Domain/Models/Entity.cs:11`): `Id: Guid`, `Active: bool`, `DateCreated: DateTime`, `DateUpdated: DateTime`, `Valid: bool`, `Invalid: bool`, `ValidationResult: ValidationResult`, `DomainEvents: IReadOnlyCollection<IDomainEvent>`.


Campos herdados de `IDbDocument` (`../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/Document/IDbDocument.cs:5`): .
