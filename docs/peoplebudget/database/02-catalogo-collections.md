# Catalogo auditado de colecoes do produto

Revisao: 18/10/2026. Extraido do codigo atual com Roslyn. Fonte autoritativa de nomes e indices: MongoIndexCreation.cs. Os indices abaixo sao declaracoes em codigo, nao comprovacao de que foram aplicados em um ambiente.

| Colecao | Database | Entidades encontradas | Propriedades publicas proprias | Indices declarados |
|---|---|---|---|---|
| `EnterpriseEnvironment` | controle | `HR.PeopleBudget.Library.SharedDomain.Entities.EnterpriseEnvironment.EnterpriseEnvironment` | 16 | 2 |
| `HRPlatformIntegrationError` | controle | `PeopleBudget.Worker.Domain.Entities.HRPlatform.HRPlatformIntegrationError` | 7 | 3 |
| `IntegrationError` | controle | `HR.PeopleBudget.Library.SharedDomain.Entities.Integration.IntegrationError` | 7 | 4 |
| `ProvisioningAuditLog` | controle | `PeopleBudget.Management.Domain.Entities.ProvisioningAuditLog` | 9 | 3 |
| `TenantInformation` | controle | `HR.PeopleBudget.Library.SharedDomain.Entities.B2B.TenantInformation` | 9 | 3 |
| `AccessProfile` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.AccessProfile`, `PeopleBudget.Management.Domain.Entities.AccessProfile`, `PeopleBudget.Worker.Domain.Entities.AccessProfile` | 3 | 1 |
| `AccountingEntry` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.AccountingEntry`, `PeopleBudget.Management.Domain.Entities.AccountingEntry`, `PeopleBudget.Worker.Domain.Entities.AccountingEntry` | 12 | 5 |
| `AccountingEntryDetail` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.AccountingEntryDetail`, `PeopleBudget.Management.Domain.Entities.AccountingEntryDetail`, `PeopleBudget.Worker.Domain.Entities.AccountingEntryDetail` | 6 | 3 |
| `AccountingItem` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.AccountingItem`, `PeopleBudget.Management.Domain.Entities.AccountingItem`, `PeopleBudget.Worker.Domain.Entities.AccountingItem` | 5 | 6 |
| `AccountingLot` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.AccountingLot`, `PeopleBudget.Management.Domain.Entities.AccountingLot`, `PeopleBudget.Worker.Domain.Entities.AccountingLot` | 16 | 3 |
| `AccountingLotProcessing` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.AccountingLotProcessing`, `PeopleBudget.Management.Domain.Entities.AccountingLotProcessing` | 6 | 3 |
| `AccountingLotProcessingIds` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.AccountingLotProcessingIds` | 3 | 4 |
| `AuthorizationUsePersonalDataLog` | tenant |  | 0 | 1 |
| `BenefitPlan` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.BenefitPlan` | 4 | 1 |
| `Billing` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.Billing` | 11 | 1 |
| `BridgeEvent` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.BridgeEvent` | 22 | 2 |
| `BridgeEventTypeConfiguration` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.BridgeEventTypeConfiguration` | 4 | 1 |
| `BudgetAllocation` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.BudgetAllocation`, `PeopleBudget.Management.Domain.Entities.BudgetAllocation` | 58 | 24 |
| `BudgetAllocationAccounting` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.BudgetAllocationAccounting` | 42 | 4 |
| `BudgetCycle` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.BudgetCycle`, `PeopleBudget.Management.Domain.Entities.BudgetCycle` | 16 | 3 |
| `BudgetCycleControlsLocks` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.BudgetCycleControlsLocks` | 4 | 1 |
| `BudgetCycleImport` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.BudgetCycleImport`, `PeopleBudget.Management.Domain.Entities.BudgetCycleImport` | 17 | 1 |
| `BudgetCycleImportError` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.BudgetCycleImportError` | 3 | 1 |
| `BudgetPremise` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.BudgetPremise`, `PeopleBudget.Management.Domain.Entities.BudgetPremise` | 14 | 1 |
| `BudgetPremiseGroup` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.BudgetPremiseGroup`, `PeopleBudget.Management.Domain.Entities.BudgetPremiseGroup` | 10 | 1 |
| `BudgetStep` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.BudgetStep`, `PeopleBudget.Management.Domain.Entities.BudgetStep` | 3 | 1 |
| `CarrierLevel` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.CarrierLevel`, `PeopleBudget.Management.Domain.Entities.CarrierLevel`, `PeopleBudget.Worker.Domain.Entities.CarrierLevel` | 4 | 2 |
| `CompanyGroup` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.CompanyGroup`, `PeopleBudget.Management.Domain.Entities.CompanyGroup` | 4 | 1 |
| `CompositionLedgerAccount` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.CompositionLedgerAccount` | 4 | 1 |
| `ConciliationEvent` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.ConciliationEvent` | 22 | 3 |
| `CostCenter` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.CostCenter`, `PeopleBudget.Management.Domain.Entities.CostCenter`, `PeopleBudget.Worker.Domain.Entities.CostCenter` | 4 | 12 |
| `CostCenterGroup` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.CostCenterGroup` | 5 | 3 |
| `CostCenterGroupCostCenter` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.CostCenterGroupCostCenter` | 2 | 3 |
| `CostCenterGroupImport` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.CostCenterGroupImport` | 15 | 3 |
| `CostCenterGroupImportLine` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.CostCenterGroupImportLine` | 10 | 4 |
| `Department` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.Department`, `PeopleBudget.Management.Domain.Entities.Department`, `PeopleBudget.Worker.Domain.Entities.Department` | 12 | 9 |
| `DepartmentHistory` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.DepartmentHistory` | 1 | 2 |
| `Dependent` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.Dependent`, `PeopleBudget.Worker.Product.Domain.Entities.Dependent` | 12 | 5 |
| `DependentHistory` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.DependentHistory` | 1 | 2 |
| `Employee` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.Employee`, `PeopleBudget.Management.Domain.Entities.Employee`, `PeopleBudget.Worker.Domain.Entities.Employee` | 27 | 5 |
| `EmployeeAbsence` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.EmployeeAbsence`, `PeopleBudget.Management.Domain.Entities.EmployeeAbsence`, `PeopleBudget.Worker.Domain.Entities.EmployeeAbsence` | 13 | 5 |
| `EmployeeBenefitPlan` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.EmployeeBenefitPlan`, `PeopleBudget.Management.Domain.Entities.EmployeeBenefitPlan` | 10 | 3 |
| `EmployeeBenefitPlanImport` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.EmployeeBenefitPlanImport`, `PeopleBudget.Management.Domain.Entities.EmployeeBenefitPlanImport` | 18 | 1 |
| `EmployeeBenefitPlanImportError` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.EmployeeBenefitPlanImportError` | 3 | 1 |
| `EmployeeCategory` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.EmployeeCategory`, `PeopleBudget.Management.Domain.Entities.EmployeeCategory` | 2 | 1 |
| `EmployeeCostCenterHistory` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.EmployeeCostCenterHistory` | 9 | 1 |
| `EmployeeHistory` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.EmployeeHistory` | 1 | 4 |
| `Employer` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.Employer` | 10 | 2 |
| `EmployerHistory` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.EmployerHistory` | 1 | 2 |
| `Establishment` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.Establishment`, `PeopleBudget.Management.Domain.Entities.Establishment`, `PeopleBudget.Worker.Domain.Entities.Establishment` | 12 | 2 |
| `EstablishmentHistory` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.EstablishmentHistory` | 1 | 2 |
| `ExportQueue` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.ExportQueue` | 19 | 1 |
| `ExportQueueCostCenterIds` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.ExportQueueCostCenterIds` | 2 | 1 |
| `ExportQueueIds` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.ExportQueueIds` | 3 | 1 |
| `FileRead` | tenant |  | 0 | 1 |
| `FormulatorCalculationExecute` | tenant | `PeopleBudget.Worker.Formulator.Domain.Entities.FormulatorCalculationExecute` | 9 | 3 |
| `Function` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.Function` | 5 | 4 |
| `FunctionHistory` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.FunctionHistory` | 1 | 2 |
| `GlobalParameter` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.GlobalParameter` | 3 | 1 |
| `HRPlatformIntegrationError` | tenant | `PeopleBudget.Worker.Domain.Entities.HRPlatform.HRPlatformIntegrationError` | 7 | 3 |
| `Leadership` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.Leadership`, `PeopleBudget.Worker.Domain.Entities.Leadership` | 4 | 2 |
| `LedgerAccount` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.LedgerAccount`, `PeopleBudget.Management.Domain.Entities.LedgerAccount`, `PeopleBudget.Worker.Domain.Entities.LedgerAccount` | 10 | 8 |
| `LedgerAccountGroup` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.LedgerAccountGroup`, `PeopleBudget.Management.Domain.Entities.LedgerAccountGroup` | 2 | 1 |
| `LedgerAccountGroupComposition` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.LedgerAccountGroupComposition` | 6 | 3 |
| `MessageBudetCycleImport` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.MessageBudetCycleImport` | 5 | 2 |
| `MessageCostCenterGroupImport` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.MessageCostCenterGroupImport` | 5 | 1 |
| `MessageCostCenterTransferEnsemble` | tenant | `PeopleBudget.Worker.Product.Domain.Entities.MessageCostCenterTransferEnsemble` | 2 | 1 |
| `MessageEmployeeBenefitPlanImport` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.MessageEmployeeBenefitPlanImport` | 5 | 2 |
| `MessageInitialBaseValuesCalculationMonth` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.MessageInitialBaseValuesCalculationMonth` | 5 | 1 |
| `MessageSimulationPlanningNominalImport` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.MessageSimulationPlanningNominalImport` | 5 | 1 |
| `MessageSimulationPlanningNonNominalImport` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.MessageSimulationPlanningNonNominalImport` | 5 | 1 |
| `Package` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.Package`, `PeopleBudget.Management.Domain.Entities.Package` | 4 | 4 |
| `PayrollRubric` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.PayrollRubric`, `PeopleBudget.Management.Domain.Entities.PayrollRubric`, `PeopleBudget.Worker.Domain.Entities.PayrollRubric` | 11 | 4 |
| `PayrollRubricHistory` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.PayrollRubricHistory` | 1 | 2 |
| `PermissionDataAccess` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.PermissionDataAccess`, `PeopleBudget.Management.Domain.Entities.PermissionDataAccess` | 10 | 2 |
| `Person` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.Person`, `PeopleBudget.Management.Domain.Entities.Person`, `PeopleBudget.Worker.Domain.Entities.Person`, `PeopleBudget.Worker.Formulator.Domain.Entities.Person`, `PeopleBudget.Worker.Product.Domain.Entities.Person` | 15 | 11 |
| `PersonHistory` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.PersonHistory` | 1 | 2 |
| `Position` | tenant |  | 0 | 5 |
| `PurposeTable` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.PurposeTable` | 3 | 1 |
| `ReferenceBase` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.ReferenceBase` | 17 | 1 |
| `ReferenceBaseCalculationIds` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.ReferenceBaseCalculationIds` | 2 | 3 |
| `ReferenceBaseCalculationMonth` | tenant | `PeopleBudget.Worker.Product.Domain.Entities.ReferenceBaseCalculationMonth` | 3 | 2 |
| `ReferenceBaseStructureAdjustment` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.ReferenceBaseStructureAdjustment` | 8 | 3 |
| `Registration` | tenant |  | 0 | 3 |
| `Request` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.Request`, `PeopleBudget.Worker.Domain.Entities.Request` | 34 | 4 |
| `RequestDataLoad` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.RequestDataLoad` | 8 | 2 |
| `RequestDataLoadError` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.RequestDataLoadError` | 9 | 1 |
| `RequestDataLoadProcessingIds` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.RequestDataLoadProcessingIds` | 3 | 2 |
| `SalaryRange` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.SalaryRange`, `PeopleBudget.Management.Domain.Entities.SalaryRange`, `PeopleBudget.Worker.Domain.Entities.SalaryRange` | 4 | 2 |
| `ScenarioCosolidationExportProcessingIntegrationIds` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.ScenarioCosolidationExportProcessingIntegrationIds` | 5 | 1 |
| `ScenariosConsolidation` | tenant | `PeopleBudget.Worker.Product.Domain.Entities.ScenariosConsolidation` | 10 | 2 |
| `ScenariosConsolidationExportIds` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.ScenariosConsolidationExportIds` | 3 | 1 |
| `SimulationManagement` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.SimulationManagement` | 30 | 1 |
| `SimulationManagementAlert` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.SimulationManagementAlert` | 7 | 2 |
| `SimulationManagementCalculation` | tenant | `PeopleBudget.Worker.Formulator.Domain.Entities.SimulationManagementCalculation` | 5 | 3 |
| `SimulationManagementCalculationJobVacancy` | tenant | `PeopleBudget.Worker.Formulator.Domain.Entities.SimulationManagementCalculationJobVacancy` | 4 | 2 |
| `SimulationManagementCollaborator` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.SimulationManagementCollaborator` | 6 | 2 |
| `SimulationManagementError` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.SimulationManagementError` | 2 | 2 |
| `SimulationManagementJob` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.SimulationManagementJob` | 21 | 2 |
| `SimulationManagementMonth` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.Calculations.SimulationManagementMonth` | 28 | 2 |
| `SimulationManagementOvertime` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.SimulationManagementOvertime` | 9 | 2 |
| `SimulationManagementOverTimeCalculation` | tenant | `PeopleBudget.Worker.Formulator.Domain.Entities.SimulationManagementOverTimeCalculation` | 4 | 2 |
| `SimulationManagementSalaryAction` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.SimulationManagementSalaryAction` | 8 | 3 |
| `SimulationManagementTurnoverCalculation` | tenant | `PeopleBudget.Worker.Formulator.Domain.Entities.SimulationManagementTurnoverCalculation` | 5 | 3 |
| `SimulationManagementTurnoverCurve` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.SimulationManagementTurnoverCurve` | 2 | 3 |
| `SimulationManagementTurnoverExecute` | tenant | `PeopleBudget.Worker.Formulator.Domain.Entities.SimulationManagementTurnoverExecute` | 6 | 1 |
| `SimulationManagementTurnoverMonthCalculation` | tenant | `PeopleBudget.Worker.Formulator.Domain.Entities.SimulationManagementTurnoverMonthCalculation` | 8 | 2 |
| `SimulationManagementVacationCurve` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.SimulationManagementVacationCurve` | 5 | 3 |
| `SimulationManagementVacationCurveCalculation` | tenant | `PeopleBudget.Worker.Formulator.Domain.Entities.SimulationManagementVacationCurveCalculation` | 5 | 3 |
| `SimulationManagementVacationCurveExecute` | tenant | `PeopleBudget.Worker.Formulator.Domain.Entities.SimulationManagementVacationCurveExecute` | 6 | 1 |
| `SimulationManagementVacationCurveMonthCalculation` | tenant | `PeopleBudget.Worker.Formulator.Domain.Entities.SimulationManagementVacationCurveMonthCalculation` | 8 | 2 |
| `SimulationPlanning` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.SimulationPlanning` | 44 | 2 |
| `SimulationPlanningAlert` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.SimulationPlanningAlert` | 7 | 2 |
| `SimulationPlanningCalculation` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.SimulationPlanningCalculation` | 22 | 4 |
| `SimulationPlanningCalculationDynamicSubscription` | tenant | `PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationDynamicSubscription` | 8 | 2 |
| `SimulationPlanningCalculationIds` | tenant | `PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationIds` | 6 | 4 |
| `SimulationPlanningCalculationJobVacancy` | tenant | `PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationJobVacancy` | 5 | 2 |
| `SimulationPlanningCalculationMonth` | tenant | `PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationMonth` | 5 | 3 |
| `SimulationPlanningCalculationPercentage` | tenant | `PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationPercentage` | 4 | 2 |
| `SimulationPlanningCalculationRetry` | tenant | `PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationRetry` | 2 | 2 |
| `SimulationPlanningCalculationSave` | tenant | `PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationSave` | 5 | 2 |
| `SimulationPlanningCalculationTurnover` | tenant | `PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationTurnover` | 5 | 3 |
| `SimulationPlanningCalculationTurnoverMonth` | tenant | `PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationTurnoverMonth` | 5 | 3 |
| `SimulationPlanningCalculationTurnoverPercent` | tenant | `PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationTurnoverPercent` | 7 | 3 |
| `SimulationPlanningCalculationVacationCurve` | tenant | `PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationVacationCurve` | 5 | 3 |
| `SimulationPlanningCalculationVacationCurveMonth` | tenant | `PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationVacationCurveMonth` | 5 | 3 |
| `SimulationPlanningCalculationVacationCurvePercent` | tenant | `PeopleBudget.Worker.Formulator.Domain.Entities.SimulationPlanningCalculationVacationCurvePercent` | 7 | 3 |
| `SimulationPlanningError` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.SimulationPlanningError` | 2 | 2 |
| `SimulationPlanningNominalImportError` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.SimulationPlanningNominalImportError` | 3 | 1 |
| `SimulationPlanningNonNominalImportError` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.SimulationPlanningNonNominalImportError` | 3 | 1 |
| `Syndicate` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.Syndicate`, `PeopleBudget.Management.Domain.Entities.Syndicate`, `PeopleBudget.Worker.Domain.Entities.Syndicate` | 7 | 2 |
| `SyndicateHistory` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.SyndicateHistory` | 1 | 2 |
| `TableIndex` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.TableIndex` | 7 | 1 |
| `TableIndexComposition` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.TableIndexComposition` | 11 | 1 |
| `TextCulture` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.TextCulture` | 2 | 1 |
| `TributaryAllocation` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.TributaryAllocation`, `PeopleBudget.Management.Domain.Entities.TributaryAllocation`, `PeopleBudget.Worker.Domain.Entities.TributaryAllocation` | 10 | 3 |
| `TributaryAllocationHistory` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.TributaryAllocationHistory` | 1 | 2 |
| `TurnoverPercent` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.TurnoverPercent` | 9 | 5 |
| `VacationCurvePercent` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.VacationCurvePercent` | 9 | 4 |
| `ValueClass` | tenant | `HR.PeopleBudget.Library.SharedDomain.Entities.ValueClass`, `PeopleBudget.Worker.Domain.Entities.ValueClass` | 5 | 6 |

## Cobertura e limites

Colecoes sem entidade encontrada mantem somente os fatos visiveis nos indices. Classes historicas podem herdar campos da entidade principal. O levantamento nao consulta dados de clientes nem deduz regras de negocio pelo nome dos campos.

- [Dicionario por entidade](05-campos-e-indices-auditados.md)
- [Guia funcional](README.md)
