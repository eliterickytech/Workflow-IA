# Enumeradores do produto no codigo atual

Revisao: 18/10/2026. Valores explicitos sao transcritos da declaracao C#. Valores implicitos seguem a sequencia da linguagem. O armazenamento BSON deve ser confirmado nos serializers antes de usar estes valores em uma consulta. Nomes iguais em fontes diferentes nao sao mesclados.

## AccountingLotProcessingModeEnum

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Infrastructure/Services/GooglePubSub/Enums/AccountingLotProcessingModeEnum.cs:9`.

```csharp
Nominal = 0,
NonNominal = 1
```

## AuditLogActionsEnum

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Utils/Services/Sgdp/AuditLogActionsEnum.cs:9`.

```csharp
Load (valor implicito na sequencia C#),
Persist (valor implicito na sequencia C#),
Update (valor implicito na sequencia C#),
Remove (valor implicito na sequencia C#),
Receive (valor implicito na sequencia C#),
Sent (valor implicito na sequencia C#)
```

## DataPrivacyGroupEnum

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Utils/DataPrivacy/DataPrivacyEnums.cs:94`.

```csharp
Complementary = 1,
Principal = 2,
Functional = 3
```

## DependentTypeEnum

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/DependentTypeEnum.cs:3`.

```csharp
Spouse = 1,
Partner = 2,
Son = 3
```

## DetailedClassificationEnum

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Utils/DataPrivacy/DataPrivacyEnums.cs:6`.

```csharp
NoClassification = 1,
Name = 2,
Identification = 3,
Address = 4,
LocalizationData = 5,
ElectronicIdentification = 6,
ConnectionToken = 7,
PhoneNumber = 8,
RacialOriginOrEthnicity = 9,
ReligiousConviction = 10,
PhilosophicalConviction = 11,
PoliticalConviction = 12,
UnionAffiliation = 13,
HealthData = 14,
SexualLife = 15,
GeneticData = 16,
BiometricData = 17,
SexualOrientation = 18,
OpenDescription = 19,
Image = 20,
PersonalIdentifiable = 21,
InternalSystemKey = 22
```

## EAccess

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EAccess.cs:5`.

```csharp
Admin = 1,
Approver = 2,
Employee = 3,
Provisioner = 4
```

## EAccessDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EAccessDTO.cs:3`.

```csharp
Administrator = 1,
Approver = 2,
Collaborator = 3,
Provisioner = 4
```

## EAccessDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.CrossCutting/Enums/Portal/EAccessDTO.cs:3`.

```csharp
Administrator = 1,
Approver = 2,
Collaborator = 3,
Provisioner = 4
```

## EAccountingLotProcessingMode

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EAccountingLotProcessingMode.cs:3`.

```csharp
Nominal = 0,
NonNominal = 1
```

## EAccountingLotProcessingModeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EAccountingLotProcessingModeDTO.cs:3`.

```csharp
Nominal (valor implicito na sequencia C#),
NonNominal (valor implicito na sequencia C#)
```

## EAccountingLotProcessingStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EAccountingLotProcessingStatus.cs:3`.

```csharp
Pending = 0,
Processing = 1,
Ready = 2,
Error = 3,
BeforeProcessing = 4,
BeforeCanceling = 5,
Canceling = 6,
Canceled = 7
```

## EAccountingLotProcessingStatusDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EAccountingLotProcessingStatusDTO.cs:3`.

```csharp
Pending = 0,
Processing = 1,
Ready = 2,
Error = 3,
BeforeProcessing = 4,
BeforeCanceling = 5,
Canceling = 6,
Canceled = 7
```

## EAccountingLotStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EAccountingLotStatus.cs:9`.

```csharp
Pending = 0,
IntegrationError = 1,
Processing = 2,
ProcessingError = 3,
Concluded = 4
```

## EAccountingLotStatusDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EAccountingLotStatusDTO.cs:3`.

```csharp
Pending = 0,
IntegrationError = 1,
Processing = 2,
ProcessingError = 3,
Concluded = 4
```

## EAdminHost

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EAdminHost.cs:3`.

```csharp
RAC = 1,
Email = 2
```

## EAuthorizationAction

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EAuthorizationAction.cs:3`.

```csharp
Authorization = 1,
Revocation = 2
```

## EAuthorizationType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EAuthorizationType.cs:3`.

```csharp
Manual = 1,
Automatic = 2
```

## EBankAccountType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EBankAccountType.cs:3`.

```csharp
CurrentAccount = 1,
SavingsAccount = 2
```

## EBankAccountTypeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EBankAccountTypeDTO.cs:3`.

```csharp
CurrentAccount = 1,
SavingsAccount = 2
```

## EBenefitPlanType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EBenefitPlanType.cs:6`.

```csharp
Benefit = 1,
Additional = 2
```

## EBridgeEventsFilterDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Filters/Portal/Dashboard/Bridge/EBridgeEventsFilterDTO.cs:3`.

```csharp
All = 0,
UnionAdjustment = 1,
SalaryAdjustment = 2,
ProjectedJobs = 3,
Turnover = 4,
Transfer = 5,
Loan = 6,
Dismissals = 7
```

## EBridgeEventType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EBridgeEventType.cs:3`.

```csharp
Balance = 1,
ProjectedJobs = 2,
Admissions = 3,
UnionAdjustment = 4,
MeritSalaryAction = 5,
PromotionSalaryAction = 6,
EntryTransfer = 7,
ExitTransfer = 8,
Dismissals = 9,
Absences = 10,
OverTime = 11,
GradingSalaryAction = 12,
TurnOver = 13,
CostCenterSalaryAction = 14,
EntryLoan = 17,
ExitLoan = 18
```

## EBridgeEventType

Fonte: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Migrations/Migrations_1_43_0.cs:161`.

```csharp
Balance = 1,
ProjectedJobs = 2,
Admissions = 3,
UnionAdjustment = 4,
MeritSalaryAction = 5,
PromotionSalaryAction = 6,
EntryTransfer = 7,
ExitTransfer = 8,
Dismissals = 9,
Absences = 10,
OverTime = 11,
GradingSalaryAction = 12,
CostCenterSalaryAction = 14,
ThirteenthAdjustmentProvisioning = 15,
VacationAdjustmentProvisioning = 16,
EntryLoan = 17,
ExitLoan = 18
```

## EBudgetAllocationCategory

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EBudgetAllocationCategory.cs:3`.

```csharp
Monthly = 1,
Weekly = 2,
Diary = 3,
Hourly = 4
```

## EBudgetAllocationCategoryDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/EBudgetAllocationCategoryDTO.cs:3`.

```csharp
Monthly = 1,
Weekly = 2,
Diary = 3,
Hourly = 4
```

## EBudgetAllocationCategoryDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-product/PeopleBudget.Worker.Product.Application/DataAccessServices/DTOEntities/Enums/EBudgetAllocationCategoryDTO.cs:3`.

```csharp
Monthly = 1,
Weekly = 2,
Diary = 3,
Hourly = 4
```

## EBudgetAllocationGradeSubType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EBudgetAllocationGradeSubType.cs:3`.

```csharp
Regular = 1,
Split (valor implicito na sequencia C#),
Inplit (valor implicito na sequencia C#)
```

## EBudgetAllocationGradeSubType

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/EBudgetAllocationGradeSubType.cs:3`.

```csharp
Regular = 1,
Split (valor implicito na sequencia C#),
Inplit (valor implicito na sequencia C#)
```

## EBudgetAllocationGradeSubType

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-product/PeopleBudget.Worker.Product.Application/DataAccessServices/DTOEntities/Enums/EBudgetAllocationGradeSubType.cs:3`.

```csharp
Regular = 1,
Split (valor implicito na sequencia C#),
Inplit (valor implicito na sequencia C#)
```

## EBudgetAllocationGradeType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EBudgetAllocationGradeType.cs:3`.

```csharp
Increase = 1,
Replacement (valor implicito na sequencia C#)
```

## EBudgetAllocationGradeType

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/EBudgetAllocationGradeType.cs:3`.

```csharp
Increase = 1,
Replacement (valor implicito na sequencia C#)
```

## EBudgetAllocationGradeType

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-product/PeopleBudget.Worker.Product.Application/DataAccessServices/DTOEntities/Enums/EBudgetAllocationGradeType.cs:3`.

```csharp
Increase = 1,
Replacement (valor implicito na sequencia C#)
```

## EBudgetAllocationSituation

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EBudgetAllocationSituation.cs:3`.

```csharp
Admitted = 1,
Fired = 2,
Transferred = 3,
Absence = 4
```

## EBudgetAllocationSituationDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/EBudgetAllocationSituationDTO.cs:3`.

```csharp
Admitted = 1,
Fired = 2,
Transferred = 3,
Absence = 4,
Job = 5
```

## EBudgetAllocationSituationDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-product/PeopleBudget.Worker.Product.Application/DataAccessServices/DTOEntities/Enums/EBudgetAllocationSituationDTO.cs:3`.

```csharp
Admitted = 1,
Fired = 2,
Transferred = 3,
Absence = 4,
Job = 5
```

## EBudgetAllocationType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EBudgetAllocationType.cs:3`.

```csharp
Employee = 1,
Job = 2,
Other = 3
```

## EBudgetAllocationTypeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/EBudgetAllocationTypeDTO.cs:3`.

```csharp
Employee = 1,
Job = 2,
Other = 3
```

## EBudgetAllocationTypeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-product/PeopleBudget.Worker.Product.Application/DataAccessServices/DTOEntities/Enums/EBudgetAllocationTypeDTO.cs:3`.

```csharp
Employee = 1,
Job = 2,
Other = 3
```

## EBudgetCycleControlsLocksProcessingCalculationType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EBudgetCycleControlsLocksProcessingCalculationType.cs:3`.

```csharp
AccountingLot = 1,
BudgetCycle = 2,
Request = 3
```

## EBudgetCycleControlsLocksProcessingStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EBudgetCycleControlsLocksProcessingStatus.cs:3`.

```csharp
Pending = 1,
Processing = 2,
Finished = 3
```

## EBudgetCycleImportControl

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EBudgetCycleImportControl.cs:3`.

```csharp
Validation = 1,
Importation = 2
```

## EBudgetCycleImportStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EBudgetCycleImportStatus.cs:9`.

```csharp
None = 1,
Standby = 2,
Validating = 3,
ValidationError = 4,
Importing = 5,
ImportationError = 6,
Canceled = 7,
Deleted = 8,
Replaced = 9,
Ready = 10,
Canceling = 11
```

## EBudgetCycleImportStatusDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EBudgetCycleImportStatusDTO.cs:9`.

```csharp
Standby = 1,
Validating = 2,
ValidationError = 3,
Importing = 4,
ImportationError = 5,
Canceled = 6,
Ready = 7
```

## EBudgetCycleImportStatusDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-product/PeopleBudget.Worker.Product.CrossCutting/DTOEntities/Portal/BudgetCycleImportDTO.cs:40`.

```csharp
None = 1,
Standby (valor implicito na sequencia C#),
Validating (valor implicito na sequencia C#),
ValidationError (valor implicito na sequencia C#),
Importing (valor implicito na sequencia C#),
ImportationError (valor implicito na sequencia C#),
Canceled (valor implicito na sequencia C#),
Deleted (valor implicito na sequencia C#),
Replaced (valor implicito na sequencia C#),
Ready (valor implicito na sequencia C#)
```

## EBudgetCycleStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EBudgetCycleStatus.cs:9`.

```csharp
PAST = 1,
CURRENT = 2,
BUILDING = 3
```

## EBudgetCycleStatusDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EBudgetCycleStatusDTO.cs:9`.

```csharp
PAST = 1,
CURRENT = 2,
BUILDING = 3
```

## EBudgetPremiseFormat

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EBudgetPremiseFormat.cs:9`.

```csharp
Value = 1,
Percentage = 2
```

## EBudgetPremiseFormatDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EBudgetPremiseFormatDTO.cs:9`.

```csharp
Value = 1,
Percentage = 2
```

## EBudgetPremiseFormulaType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EBudgetPremiseFormulaType.cs:9`.

```csharp
None = 0,
Formula = 1,
FormulaGroup = 2
```

## EBudgetPremiseFormulaTypeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EBudgetPremiseFormulaTypeDTO.cs:9`.

```csharp
None = 0,
Formula = 1,
FormulaGroup = 2
```

## EBudgetPremiseType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EBudgetPremiseType.cs:9`.

```csharp
LedgetAccounting (valor implicito na sequencia C#),
VacationCurve (valor implicito na sequencia C#),
Turnover (valor implicito na sequencia C#)
```

## EBudgetPremiseTypeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EBudgetPremiseTypeDTO.cs:9`.

```csharp
LedgetAccounting (valor implicito na sequencia C#),
VacationCurve (valor implicito na sequencia C#),
Turnover (valor implicito na sequencia C#)
```

## EBudgetSituation

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EBudgetSituation.cs:9`.

```csharp
OPEN = 1,
PREPARATION = 2,
PREMISES = 3,
PLANNING_MOVIMENT = 4,
MANAGEMENT_MOVEMENT = 5,
CLOSED = 6
```

## EBudgetSituationDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EBudgetSituationDTO.cs:9`.

```csharp
OPEN = 1,
PREPARATION = 2,
PREMISES = 3,
PLANNING_MOVIMENT = 4,
MANAGEMENT_MOVEMENT = 5,
CLOSED = 6
```

## EBudgetStepType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EBudgetStepType.cs:3`.

```csharp
ManagerInputs = 0
```

## EBudgetType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EBudgetType.cs:3`.

```csharp
BUDGET = 1,
FORECAST = 2,
REALIZED = 3,
BESTGUESS = 4,
REFERENCE = 5,
PLANNINGSIMULATION = 6,
SIMULATIONMANAGEMENT = 7
```

## EBudgetTypeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EBudgetTypeDTO.cs:3`.

```csharp
BUDGET = 1,
FORECAST = 2,
REALIZED = 3,
BESTGUESS = 4,
REFERENCE = 5,
PLANNINGSIMULATION = 6,
SIMULATIONMANAGEMENT = 7,
MAINSCENARIOCOMPARISON = 8,
FIRSTSCENARIOCOMPARISON = 9,
SECONDCENARIOCOMPARISON = 10
```

## ECalculationType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/ECalculationType.cs:3`.

```csharp
Value = 1,
Percent = 2,
Range = 3,
PercentAndValue = 4
```

## ECalculationTypeId

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Enums/ECalculationTypeId.cs:3`.

```csharp
ExecuteFormulator (valor implicito na sequencia C#),
ImportedValues (valor implicito na sequencia C#)
```

## ECarolAppExecutionStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/ECarolAppExecutionStatus.cs:3`.

```csharp
Started = 1,
SuccessfullyExecuted = 2,
NotExecuted = 3,
ExecutionFailed = 4
```

## ECarolAppExecutionStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ECarolAppExecutionStatus.cs:3`.

```csharp
Started = 1,
SuccessfullyExecuted = 2,
NotExecuted = 3,
ExecutionFailed = 4
```

## ECheckingAccountApprovalTypeStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/ECheckingAccountApprovalTypeStatus.cs:3`.

```csharp
ExceptionApproval = 1,
AutomaticApproval = 2,
NoControlApproval = 3
```

## ECompositionLedgerAccountType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/ECompositionLedgerAccountType.cs:3`.

```csharp
VacationCurve = 1,
FormulaDefinition = 2
```

## EConciliationEventSubType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EConciliationEventSubType.cs:3`.

```csharp
Total = 0,
MonthlyProvision = 1,
ProvisionAdjustment = 2,
InitialWagesAndSalaries = 3,
SalaryAdjustment = 4,
TradeUnionAdjustment = 5,
Jobs = 6
```

## EConciliationEventSubType

Fonte: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Migrations/Migrations_1_62_0.cs:94`.

```csharp
Total = 0,
MonthlyProvision = 1,
ProvisionAdjustment = 2,
InitialWagesAndSalaries = 3,
SalaryAdjustment = 4,
TradeUnionAdjustment = 5,
Jobs = 6
```

## EConciliationEventType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EConciliationEventType.cs:3`.

```csharp
ThirteenthProvision = 1,
ThirteenthCLTProvision = 2,
ThirteenthUnlinkedProvision = 3,
ThirteenthInternProvision = 4,
VacationProvision = 5,
VacationCLTProvision = 6,
VacationUnlinkedProvision = 7,
VacationInternProvision = 8,
WagesAndSalaries = 9,
WagesAndSalariesCLT = 10,
WagesAndSalariesUnlinked = 11,
WagesAndSalariesIntern = 12,
Other = 99
```

## EConciliationEventType

Fonte: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Migrations/Migrations_1_62_0.cs:78`.

```csharp
ThirteenthProvision = 1,
ThirteenthCLTProvision = 2,
ThirteenthUnlinkedProvision = 3,
ThirteenthInternProvision = 4,
VacationProvision = 5,
VacationCLTProvision = 6,
VacationUnlinkedProvision = 7,
VacationInternProvision = 8,
WagesAndSalaries = 9,
WagesAndSalariesCLT = 10,
WagesAndSalariesUnlinked = 11,
WagesAndSalariesIntern = 12
```

## EConciliationStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EConciliationStatus.cs:3`.

```csharp
DiscountAndInstallmentMatch = 1,
DiscountLessThanInstallment = 2,
DiscountGreaterThanInstallment = 3,
DiscountNotPaid = 4,
DiscountWithoutContract = 5
```

## EConsolidatedExportFileOrigin

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EConsolidatedExportFileOrigin.cs:10`.

```csharp
SimulationManagementFile = 1,
SimulationPlanningFile = 2
```

## EContractClosed

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EContractClosed.cs:3`.

```csharp
InternProcess = 1,
PartnerProcess = 2
```

## EContractStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EContractStatus.cs:3`.

```csharp
Open = 1,
Closed = 2,
Transferred = 3
```

## EContractStatusDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/EContractStatusDTO.cs:3`.

```csharp
Open = 1,
Closed = 2,
Transferred = 3
```

## ECostCenterGroupImportLineType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ECostCenterGroupImportLineType.cs:3`.

```csharp
Principal = 0,
Level = 1,
CostCenter = 2
```

## ECostCenterGroupImportStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/ECostCenterGroupImportStatus.cs:3`.

```csharp
None = 1,
Standby = 2,
Validating = 3,
ValidationError = 4,
Importing = 5,
ImportationError = 6,
Canceled = 7,
Deleted = 8,
Replaced = 9,
Ready = 10
```

## ECostCenterTransferStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/ECostCenterTransferStatus.cs:3`.

```csharp
Draft = 1,
AwaitingProcessing (valor implicito na sequencia C#),
Processing (valor implicito na sequencia C#),
Done (valor implicito na sequencia C#),
Canceled (valor implicito na sequencia C#),
Error (valor implicito na sequencia C#),
InternalError (valor implicito na sequencia C#)
```

## ECulture

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ECulture.cs:9`.

```csharp
PT_BR = 1,
EN_US = 2,
ES_ES = 3
```

## ECultureDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/ECultureDTO.cs:9`.

```csharp
PT_BR = 1,
EN_US = 2,
ES_ES = 3
```

## ECurrency

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ECurrency.cs:3`.

```csharp
BRL = 1,
USD = 2,
EUR = 3
```

## ECurrencyDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/ECurrencyDTO.cs:3`.

```csharp
BRL = 1,
USD = 2,
EUR = 3
```

## EDashboardSituationDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EDashboardSituationDTO.cs:3`.

```csharp
Admitted (valor implicito na sequencia C#),
Absence (valor implicito na sequencia C#),
Job (valor implicito na sequencia C#)
```

## EDashboardType

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EDashboardType.cs:3`.

```csharp
SimulationManagement (valor implicito na sequencia C#),
ScenariosConsolidation (valor implicito na sequencia C#)
```

## EDataLoadErrorCode

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EDataLoadErrorCode.cs:7`.

```csharp
Unknown = 0,
RequiredField = 1,
ForeignKeyMissing = 2,
BusinessRule = 3,
DuplicateKey = 4
```

## EDataLoadSection

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Application/Queries/Portal/RequestDataLoad/DataLoadSequence.cs:9`.

```csharp
Organization = 0,
Base = 1,
Employees = 2,
Accounting = 3
```

## EDataLoadStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EDataLoadStatus.cs:6`.

```csharp
NotStarted = 0,
Requested = 1,
InProgress = 2,
Completed = 3,
CompletedWithErrors = 4,
Error = 5
```

## EDefinitionType

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Infrastructure/Services/GooglePubSubFormulator/Messages/FormulatorStandardFormulaMessage.cs:18`.

```csharp
Default = 1
```

## EDynamicSubscriptionStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Enums/EDynamicSubscriptionStatus.cs:3`.

```csharp
WaitingFormulator (valor implicito na sequencia C#),
Created (valor implicito na sequencia C#),
Error (valor implicito na sequencia C#)
```

## EEmailProvisioning

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EEmailProvisioning.cs:3`.

```csharp
CallbackRac = 1,
CallbackCarol = 2
```

## EEmployeeBenefitPlanImportControl

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EEmployeeBenefitPlanImportControl.cs:3`.

```csharp
Validation = 1,
Importation = 2
```

## EEmployeeBenefitPlanImportStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EEmployeeBenefitPlanImportStatus.cs:6`.

```csharp
None = 1,
Standby = 2,
Validating = 3,
ValidationError = 4,
Importing = 5,
ImportationError = 6,
Canceled = 7,
Deleted = 8,
Replaced = 9,
Ready = 10
```

## EEmployeeCategory

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EEmployeeCategory.cs:6`.

```csharp
EmpGeralCLT = 101,
EmpRuralLei11718 = 102,
EmpAprendiz = 103,
EmpDomestico = 104,
EmpContratoLei9601 = 105,
TrabTempLei6019 = 106,
EmpVerdeAmareloSemFGTS = 107,
EmpVerdeAmareloComFGTS = 108,
EmpIntermitente = 111,
AvulsoPortuario = 201,
AvulsoNaoPortuario = 202,
ServTitularEfetivo = 301,
ServCargoComissao = 302,
MandatoEletivo = 303,
ServMandatoComissao = 304,
ServConselhoRep = 305,
ServTempLeiPropria = 306,
Militar = 307,
Conscrito = 308,
AgenteOutros = 309,
ServEventual = 310,
JuizDispEleitoral = 311,
AuxiliarLocal = 312,
ServInstrutor = 313,
DirSindicalInfo = 401,
TrabCedidoInfo = 410,
DirSindicalEspecial = 501,
ContribAutonomoGeral = 701,
ContribTranspPassageiros = 711,
ContribTranspCarga = 712,
ContribDiretorComFGTS = 721,
ContribDiretorSemFGTS = 722,
ContribEmpresario = 723,
ContribCoopTrabalho = 731,
ContribTranspCoop = 734,
ContribCoopProd = 738,
ContribMEI = 741,
ContribMagistradoApos = 751,
ContribAssociado = 761,
ContribConselhoTutelar = 771,
MinistroReligioso = 781,
Estagiario = 901,
MedResidente = 902,
Bolsista = 903,
CursoFormacao = 904,
BenefServicoCivil = 906
```

## EEmployeeContractType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EEmployeeContractType.cs:3`.

```csharp
Unknown = 1,
Intermittent = 2
```

## EEmployeeContractTypeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/EEmployeeContractTypeDTO.cs:3`.

```csharp
Unknown = 1,
Intermittent = 2
```

## EEmployeePaymentUnit

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EEmployeePaymentUnit.cs:3`.

```csharp
Hourly = 1,
Daily = 2,
Weekly = 3,
Fortnightly = 4,
Monthly = 5,
Laborer = 6
```

## EEmployeeStatusCode

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/EEmployeeStatusCode.cs:3`.

```csharp
Active = 0,
Absent = 1,
Dismissed = 2
```

## EEmployeeType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EEmployeeType.cs:3`.

```csharp
Unknown = 1,
Intern = 2,
Learner = 3,
SelfEmployment = 4
```

## EEmployeeTypeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/EEmployeeTypeDTO.cs:3`.

```csharp
Unknown = 1,
Intern = 2,
Learner = 3,
SelfEmployment = 4
```

## EEmploymentType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EEmploymentType.cs:4`.

```csharp
CLT = 1,
Internship = 2,
NoRelationship = 3
```

## EEmploymentTypeDto

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EEmploymentTypeDto.cs:9`.

```csharp
CLT = 1,
Internship = 2,
NoRelationship = 3
```

## EEnterpriseEnvironmentStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EEnterpriseEnvironmentStatus.cs:3`.

```csharp
RacEnvironmentRequested = 1,
RacEnvironmentOK = 2,
RacEnvironmentError = 3,
CarolEnvironmentRequested = 4,
CarolEnvironmentOK = 5,
CarolEnvironmentError = 6
```

## EEnvironmentType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EEnvironmentType.cs:7`.

```csharp
Development = 1,
Staging = 2,
Production = 3
```

## EErpSource

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EErpSource.cs:3`.

```csharp
RM = 1,
Protheus = 2,
DataSul = 3
```

## EExportConsolidatedType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EExportConsolidatedType.cs:3`.

```csharp
SalaryMass = 1,
PeoplePackage (valor implicito na sequencia C#),
BenefitPackage (valor implicito na sequencia C#)
```

## EExportQueueRoutineDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EExportQueueRoutineDTO.cs:3`.

```csharp
ReferenceBase = 1,
SimulationPlanning (valor implicito na sequencia C#),
SimulationManagement (valor implicito na sequencia C#),
CostCenterGroup (valor implicito na sequencia C#),
AccompanimentPerformed (valor implicito na sequencia C#),
PermissionDataAccess (valor implicito na sequencia C#),
ScenarioConsolidated (valor implicito na sequencia C#),
MonitoringPanel = 10
```

## EExportQueueStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EExportQueueStatus.cs:9`.

```csharp
AwaitingProcessing = 1,
Processing (valor implicito na sequencia C#),
Done (valor implicito na sequencia C#),
Error (valor implicito na sequencia C#),
Expired (valor implicito na sequencia C#),
Canceled (valor implicito na sequencia C#)
```

## EExportQueueStatusDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EExportQueueStatusDTO.cs:3`.

```csharp
AwaitingProcessing = 1,
Processing (valor implicito na sequencia C#),
Done (valor implicito na sequencia C#),
Error (valor implicito na sequencia C#),
Expired (valor implicito na sequencia C#),
Canceled (valor implicito na sequencia C#)
```

## EExportQueueTypeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EExportQueueTypeDTO.cs:3`.

```csharp
SalaryMass = 1,
Package (valor implicito na sequencia C#)
```

## EExportType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EExportType.cs:3`.

```csharp
SalaryMass = 1,
Package (valor implicito na sequencia C#),
CostCenterGroup (valor implicito na sequencia C#),
PermissionDataAccess (valor implicito na sequencia C#),
MonitoringPanel = 5
```

## EExportTypeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/EExportTypeDTO.cs:3`.

```csharp
SalaryMass = 1,
Package (valor implicito na sequencia C#)
```

## EForApprovalFilter

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EForApprovalFilter.cs:3`.

```csharp
All = 0,
ForApprovalOnly = 1,
NotForApprovalOnly = 2
```

## EFormulatorCalculationType

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.CrossCutting/Enums/EFormulatorCalculationType.cs:3`.

```csharp
None = 0,
Formula = 1,
Roadmap = 2
```

## EFormulatorCalculationType

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Infrastructure/Services/GooglePubSubFormulator/Enums/EFormulatorCalculationType.cs:9`.

```csharp
Formula = 1,
Roadmap = 2
```

## EFormulatorDefinitionType

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Infrastructure/Services/GooglePubSubFormulator/Enums/EFormulatorDefinitionType.cs:9`.

```csharp
Default = 1,
Customized = 2,
Internal = 3
```

## EGenderDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EGenderDTO.cs:3`.

```csharp
Male = 1,
Female = 2
```

## EGlobalParameterType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EGlobalParameterType.cs:3`.

```csharp
VacationCurve = 1,
Turnover = 2,
Overtime = 3,
ProportionalityForDaysWorked = 4,
FieldDefaultValues = 5,
Integrations = 6,
ManagerInputs = 7,
Dismissals = 8
```

## EHeadcountSituationCollaboratorDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/EHeadcountSituationCollaboratorDTO.cs:9`.

```csharp
Admitted = 0,
Absent = 1,
Dismissed = 3
```

## EHRAnalysisStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EHRAnalysisStatus.cs:3`.

```csharp
Approved = 1,
Rejected = 2
```

## EHRAnalysisType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EHRAnalysisType.cs:3`.

```csharp
Manual = 1,
Automatic = 2,
Partner = 3
```

## EHRPlatformSubscriptionScopedConsumerQueue

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.CrossCutting/HRPlatformGooglePubSub/Enums/EHRPlatformSubscriptionScopedConsumerQueue.cs:3`.

```csharp
CurrentData (valor implicito na sequencia C#),
DataLoad (valor implicito na sequencia C#),
Recover (valor implicito na sequencia C#),
UnifiedSubscription (valor implicito na sequencia C#)
```

## EHRPPlatformSource

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EHRPPlatformSource.cs:3`.

```csharp
Manual = 0,
RM = 1,
Protheus = 2,
Datasul = 3,
Others = 4
```

## EIdentificationDocumentType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EIdentificationDocumentType.cs:3`.

```csharp
RG = 1,
CNH = 2,
Other = 3
```

## EIdentificationDocumentTypeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EIdentificationDocumentTypeDTO.cs:7`.

```csharp
RG = 1,
CNH = 2,
Other = 3
```

## EIdentificationType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EIdentificationType.cs:3`.

```csharp
CNPJ = 1,
CPF = 2,
CNO = 4
```

## EIdentificationTypeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EIdentificationTypeDTO.cs:3`.

```csharp
CNPJ = 1,
CPF = 2,
CNO = 4
```

## EIdentificationTypeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Application/DataAccessServices/DTOEntities/Enums/EIdentificationTypeDTO.cs:3`.

```csharp
CNPJ = 1,
CPF = 2,
CNO = 4
```

## EIdentificationTypeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-product/PeopleBudget.Worker.Product.Application/DataAccessServices/DTOEntities/Enums/EIdentificationTypeDTO.cs:3`.

```csharp
CNPJ = 1,
CPF = 2,
CNO = 4
```

## EIdentificationTypeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.CrossCutting/Enums/Portal/EIdentificationTypeDTO.cs:3`.

```csharp
CNPJ = 1,
CPF = 2,
CNO = 4
```

## EInstallmentAuditStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EInstallmentAuditStatus.cs:3`.

```csharp
Error = 1,
Success = 2
```

## EInstallmentAuditStatusDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EInstallmentAuditStatusDTO.cs:3`.

```csharp
Error = 1,
Success = 2
```

## EInstallmentsAuditType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EInstallmentsAuditType.cs:3`.

```csharp
InstallmentsValuesNotMatch = 1,
InstallmentsPartnerNotFound = 2,
InstallmentsPayrollloanNotFound = 3,
InstallmentsValuesMatch = 4
```

## EInstallmentsAuditTypeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EInstallmentsAuditTypeDTO.cs:3`.

```csharp
InstallmentsValuesNotMatch = 1,
InstallmentsPartnerNotFound = 2,
InstallmentsPayrollloanNotFound = 3,
InstallmentsValuesMatch = 4
```

## EInstallmentStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EInstallmentStatus.cs:3`.

```csharp
Open = 1,
Paid = 2,
Error = 3
```

## EIntegrationStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EIntegrationStatus.cs:9`.

```csharp
NotSent = 1,
Sent (valor implicito na sequencia C#)
```

## EIntegrationType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EIntegrationType.cs:3`.

```csharp
FileCsv = 1,
Gesplan = 2
```

## EJobContractType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EJobContractType.cs:3`.

```csharp
InOffice = 0,
Hybrid = 1,
Remote = 2
```

## EJobContractTypeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EJobContractTypeDTO.cs:3`.

```csharp
InOffice (valor implicito na sequencia C#),
Hybrid (valor implicito na sequencia C#),
Remote (valor implicito na sequencia C#)
```

## ELanguageType

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Infrastructure/Services/GooglePubSubFormulator/Messages/FormulatorStandardFormulaMessage.cs:12`.

```csharp
Formula = 1,
CSharp = 2
```

## ELedgerAccountNature

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ELedgerAccountNature.cs:3`.

```csharp
Credit = 1,
Debit = 2
```

## ELedgerAccountNatureDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/ELedgerAccountNatureDTO.cs:3`.

```csharp
Credit = 1,
Debit = 2
```

## ELoanEvent

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/ELoanEvent.cs:3`.

```csharp
Simulation = 1,
PersonData = 2,
LoanRequest = 3,
ContractTerms = 4,
ContractSign = 5,
ContractApproved = 6,
ContractRejected = 7,
ContractConcludedApproved = 8,
ContractConcludedRejected = 9,
ContractPaid = 10,
PartnerRejectedInIntegration = 11,
LoanRequestApprovedByHRCreditasOnExternalPortal = 12
```

## ELoanRequestDeleteSource

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ELoanRequestDeleteSource.cs:3`.

```csharp
AdminConsignado = 1,
PortalHR = 2
```

## ELoanRequestPartnerStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ELoanRequestPartnerStatus.cs:3`.

```csharp
Approved = 1,
Rejected = 2,
InvalidData = 3
```

## ELoanRequestPartnerStatusDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/ELoanRequestPartnerStatusDTO.cs:3`.

```csharp
Approved = 1,
Rejected = 2
```

## ELoanRequestSource

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ELoanRequestSource.cs:3`.

```csharp
Partner = 1,
MyHR = 2
```

## ELoanRequestStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ELoanRequestStatus.cs:3`.

```csharp
WaitingDocumentSubmit = 1,
SentDocuments = 2,
WaitingSignature = 3,
HRAnalysis = 4,
RejectedByHR = 5,
PartnerAnalysis = 6,
ApprovedByPartner = 7,
RejectedByPartner = 8,
Deposited = 9,
RejectedInvalidData = 10
```

## ELoanRequestStatusRejectedDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/ELoanRequestStatusRejectedDTO.cs:3`.

```csharp
ByPartner = 1,
InvalidData = 2
```

## ELogStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/ELogStatus.cs:3`.

```csharp
Success = 1,
Error = 2
```

## EMaritalStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EMaritalStatus.cs:3`.

```csharp
Single = 1,
Married = 2,
Divorced = 3,
Separated = 4,
Widower = 5
```

## EMaritalStatusDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EMaritalStatusDTO.cs:3`.

```csharp
Single = 1,
Married = 2,
Divorced = 3,
Separated = 4,
Widower = 5
```

## EMaritalStatusDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/EMaritalStatusDTO.cs:3`.

```csharp
Single = 1,
Married = 2,
Divorced = 3,
Separated = 4,
Widower = 5
```

## EMaritalStatusDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Application/DataAccessServices/DTOEntities/Enums/EMaritalStatusDTO.cs:3`.

```csharp
Single = 1,
Married = 2,
Divorced = 3,
Separated = 4,
Widower = 5
```

## EMaritalStatusDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-product/PeopleBudget.Worker.Product.Application/DataAccessServices/DTOEntities/Enums/EMaritalStatusDTO.cs:3`.

```csharp
Single = 1,
Married = 2,
Divorced = 3,
Separated = 4,
Widower = 5
```

## EMessageCostCenterTransferEnsembleType

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-product/PeopleBudget.Worker.Product.CrossCutting/Enums/EMessageCostCenterTransferEnsembleType.cs:3`.

```csharp
Orchestration (valor implicito na sequencia C#),
Validation (valor implicito na sequencia C#),
Transfer (valor implicito na sequencia C#)
```

## EMessageImportControlType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EMessageImportControlType.cs:3`.

```csharp
OrchestratorValidation = 0,
OrchestratorImportation = 1,
Validation = 2,
Importation = 3,
CancelExecution = 4
```

## EMessageType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EMessageType.cs:3`.

```csharp
Information = 1,
Warning = 2,
Error = 3
```

## EmployeeBenefitPlanCsvColumn

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-product/PeopleBudget.Worker.Product.CrossCutting/DTOEntities/GooglePubSub/EmployeeBenefitPlanImportLineDataDTO.cs:13`.

```csharp
Employer = 0,
CostCenter = 1,
SyndicateCnpj = 2,
Employee = 3,
Dependent = 4,
BenefitType = 5,
PurposeCode = 6,
PlanCode = 7,
StartPeriod = 8,
EndPeriod = 9
```

## EmployerRegistrationTypeEnum

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EmployerRegistrationTypeEnum.cs:3`.

```csharp
CNPJ = 1,
CPF = 2
```

## ENationalityDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/ENationalityDTO.cs:3`.

```csharp
Brazilian = 1,
Foreign = 2,
Naturalized = 3
```

## EParameterName

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EParameterName.cs:3`.

```csharp
LedgerAccount = 1,
ProportionalityForDaysWorked = 2,
LedgerAccountGroup = 3,
RequiredFieldDepartment = 4,
RequiredFieldCarrierLevel = 5,
RequiredFieldFunction = 6,
ContractType = 7,
Gesplan = 8,
InvertSignals = 9,
CostCenterGroupingRuleByCodeAndDescription = 10,
AllowCopyManagerInputsBudget = 11,
AllowCopyManagerInputsForecast = 12,
Dismissals = 13
```

## EParameterValueType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EParameterValueType.cs:3`.

```csharp
Guid = 1,
String = 2,
Int = 3,
Decimal = 4,
DateTime = 5,
Bool = 6
```

## EPartnerAccess

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EPartnerAccess.cs:3`.

```csharp
Active = 1,
Inactive = 2
```

## EPayrollLoanInstallmentStatusDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EPayrollLoanInstallmentStatusDTO.cs:3`.

```csharp
Opened = 1,
Paid = 2,
Error = 3
```

## EPhoneType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EPhoneType.cs:3`.

```csharp
Landline = 1,
CellPhone = 2
```

## EPolicyParameters

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EPolicyParameters.cs:5`.

```csharp
None = 0,
MaxInstallment = 1 << 0,
MaxSalaryPercent = 1 << 1,
MaxSimultaneousLoan = 1 << 2,
MinimumMonthCompany = 1 << 3
```

## EPolicyParametersDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EPolicyParametersExceptionTypeDTO.cs:5`.

```csharp
None = 0,
MaxInstallment = 1 << 0,
MaxSalaryPercent = 1 << 1,
MaxSimultaneousLoan = 1 << 2,
MinimumMonthCompany = 1 << 3
```

## EPortalAccess

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EPortalAccess.cs:5`.

```csharp
None = 0,
Users = 1 << 0,
Dashboards = 1 << 1,
LoanRequests = 1 << 2,
Policies = 1 << 3,
Loans = 1 << 4,
Employees = 1 << 5,
Conciliations = 1 << 6
```

## EPortalAccessDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EPortalAccessDTO.cs:5`.

```csharp
None = 0,
Users = 1 << 0,
Dashboards = 1 << 1,
LoanRequests = 1 << 2,
Policies = 1 << 3,
Loans = 1 << 4,
Employees = 1 << 5,
Conciliations = 1 << 6
```

## EPortalAccessDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Application/DataAccessServices/DTOEntities/Enums/EPortalAccessDTO.cs:5`.

```csharp
None = 0,
Users = 1 << 0,
Dashboards = 1 << 1,
LoanRequests = 1 << 2,
Policies = 1 << 3,
Loans = 1 << 4,
Employees = 1 << 5,
Conciliations = 1 << 6
```

## EPortalAccessDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-product/PeopleBudget.Worker.Product.Application/DataAccessServices/DTOEntities/Enums/EPortalAccessDTO.cs:5`.

```csharp
None = 0,
Users = 1 << 0,
Dashboards = 1 << 1,
LoanRequests = 1 << 2,
Policies = 1 << 3,
Loans = 1 << 4,
Employees = 1 << 5,
Conciliations = 1 << 6
```

## EProcessingCenterRoutine

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EProcessingCenterRoutine.cs:3`.

```csharp
SimulationManagementInputsCopy (valor implicito na sequencia C#),
CostCenterTransfer (valor implicito na sequencia C#),
ControlsAndLocks (valor implicito na sequencia C#)
```

## EProcessingCenterRoutineDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EProcessingCenterRoutineDTO.cs:3`.

```csharp
All = 0,
ControlsAndLocks = 1
```

## EProcessingCenterStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EProcessingCenterStatus.cs:3`.

```csharp
AwaitingProcessing = 1,
Processing = 2,
Done = 3,
Error = 4,
Expired = 5,
Canceled = 6
```

## EProcessingCenterStatusDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/EProcessingCenterStatusDTO.cs:3`.

```csharp
AwaitingProcessing = 1,
Processing = 2,
Done = 3,
Error = 4,
Expired = 5,
Canceled = 6
```

## EProcessType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EProcessType.cs:9`.

```csharp
SimulationPlanning = 1,
SimulationManager (valor implicito na sequencia C#),
ReferenceBase (valor implicito na sequencia C#),
BudgetCycleImport (valor implicito na sequencia C#)
```

## EProfileMenus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EProfileMenus.cs:3`.

```csharp
BudgetCycle = 1,
Users = 2,
GlobalParameters = 4,
Companies = 5,
Establishments = 6,
Groups = 7,
AssumptionsCalculations = 8,
Assumptions = 9,
ComparisonViews = 12,
Communication = 13,
AccompanimentPerformed = 14,
Imports = 17,
BudgetStep = 18,
CostCenterGroups = 19,
Package = 20,
RealizedProcessing = 21,
ReferenceBase = 22,
RoadMap = 23,
SimulationPlanning = 24,
SimulationManagement = 25,
TableIndex = 26,
PurposeTable = 27,
CompositionLedgerAccount = 28,
BenefitPlan = 29,
ScenariosConsolidation = 30,
LedgerAccountGroupComposition = 31,
LedgerAccountGroup = 32,
BudgetCycleControlsLocks = 34,
CheckingAccountControlsLocks = 35,
Exports = 36,
Persons = 37,
ProcessingCenter = 38,
MonitoringPanel = 39,
VarianceAnalysis = 40,
BridgeSalaryMass = 41,
IntegrationCenter = 42
```

## EProfileMenus

Fonte: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Migrations/Migrations_1_39_0.cs:49`.

```csharp
ScenariosConsolidation = 30
```

## EProfileMenus

Fonte: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Migrations/Migrations_1_53_0.cs:23`.

```csharp
VarianceAnalysis = 40,
BridgeSalaryMass = 41
```

## EProfileMenus

Fonte: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Migrations/Migrations_1_54_0.cs:48`.

```csharp
ScenariosConsolidation = 30
```

## EProject

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EProject.cs:3`.

```csharp
Management = 1,
Worker = 2,
WorkerProduct = 3,
WorkerFormulator = 4
```

## EPropertyResidenceDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EPropertyResidenceDTO.cs:3`.

```csharp
Own = 1,
Rental = 2
```

## EProvisioningAuditAction

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Entities/ProvisioningAuditLog.cs:8`.

```csharp
Create = 0,
Update = 1,
Deactivate = 2,
Import = 3,
AccessViolation = 4
```

## EProvisioningType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Infrastructure/Services/Rac/Shared/EProvisioningType.cs:3`.

```csharp
RAC = 1,
Carol = 2
```

## ERangeCalculationType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/ERangeCalculationType.cs:3`.

```csharp
Integer = 1,
Value = 2,
Percent = 3
```

## ERangeType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/ERangeType.cs:3`.

```csharp
Age = 1,
SalaryBase = 2,
FormulaDefinition = 3
```

## EReasonChange

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EReasonChange.cs:3`.

```csharp
Merit = 1,
Framework = 2,
Promotion = 3
```

## EReasonDismissal

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EReasonDismissal.cs:3`.

```csharp
DismissalWithJustCause = 1,
DismissalWithoutJustCause = 2,
Resignation = 3
```

## EReasonSalaryIncrease

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Enums/EReasonSalaryIncrease.cs:5`.

```csharp
CostCenterSalaryAction = EBridgeEventType.CostCenterSalaryAction,
MeritSalaryAction = EBridgeEventType.MeritSalaryAction,
GradingSalaryAction = EBridgeEventType.GradingSalaryAction,
PromotionSalaryAction = EBridgeEventType.PromotionSalaryAction,
EntryTransfer = EBridgeEventType.EntryTransfer,
ExitTransfer = EBridgeEventType.ExitTransfer,
Dismissals = EBridgeEventType.Dismissals,
EntryLoan = EBridgeEventType.EntryLoan,
ExitLoan = EBridgeEventType.ExitLoan,
Balance = EBridgeEventType.Balance
```

## EReasonStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EReasonStatus.cs:3`.

```csharp
Paid = 1,
SentToPayroll = 2,
DismissedEmployee = 3,
NoPayrollGenerated = 4,
NotEndorsedDismissedEmployee = 5,
NotEndorsedNoPayrollDiscount = 6,
EmployeeTransferred = 7,
EmployeeNotFound = 8
```

## ERedisCacheProcessName

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.Domain/Enums/ERedisCacheProcessName.cs:3`.

```csharp
SimulationManagementPermissionDataAccessUserBC (valor implicito na sequencia C#)
```

## ERedisCacheProcessName

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Enums/ERedisCacheProcessName.cs:3`.

```csharp
GetBudgetAllocation (valor implicito na sequencia C#),
GetBudgetAllocationCostCenterItemClass (valor implicito na sequencia C#),
GetBudgetAllocationCycleData (valor implicito na sequencia C#),
GetBudgetAllocationEmployeeData (valor implicito na sequencia C#),
GetBudgetCycleStartDate (valor implicito na sequencia C#),
GetBudgetPremiseGroup (valor implicito na sequencia C#),
GetBudgetPremisses (valor implicito na sequencia C#),
GetCompanyGroupId (valor implicito na sequencia C#),
GetDependents (valor implicito na sequencia C#),
GetEmployee (valor implicito na sequencia C#),
GetGlobalParameter (valor implicito na sequencia C#),
GetLedgerAccountGroupComposition (valor implicito na sequencia C#),
GetLedgerAccountIds (valor implicito na sequencia C#),
GetSyndicate (valor implicito na sequencia C#),
GetTableIndexComposition (valor implicito na sequencia C#),
HasEmployeeBenefitPlanWithPlanCode (valor implicito na sequencia C#),
HasEmployeeBenefitPlanWithPurposeCode (valor implicito na sequencia C#),
PackageRepositoryGetAllPackageByBudgetCycleId (valor implicito na sequencia C#),
BudgetAllocationRepositoryGetPermissionDataAccess (valor implicito na sequencia C#),
EmployeeRepositoryGetPermissionDataAccess (valor implicito na sequencia C#),
PremiseGroupRepositoryGetById (valor implicito na sequencia C#),
JobVacancyCommandGetPremiseGroup (valor implicito na sequencia C#),
SimulationManagementOverTimeCommandGetPremiseGroup (valor implicito na sequencia C#),
ScenarioSimulationCalculationNonNominalValuesCommandGetPremiseGroup (valor implicito na sequencia C#),
ScenarioSimulationCalculationJobVacancyCommandGetPremiseGroup (valor implicito na sequencia C#),
ScenarioSimulationCalculationJobVacancyCommandGetGlobalParameterName (valor implicito na sequencia C#),
SimulationManagementOverTimeCommandGetGlobalParameter (valor implicito na sequencia C#),
GetAllPackagesByBudgetCycleId (valor implicito na sequencia C#),
GetPackageIdByLedgerAccountIdFromCacheAsync (valor implicito na sequencia C#),
CheckEnableBridge (valor implicito na sequencia C#),
GetDepartmentNameByIdAsync (valor implicito na sequencia C#),
GetCostCenterDetailByIdAsync (valor implicito na sequencia C#),
GetAccountingItemDetailByIdAsync (valor implicito na sequencia C#),
GetValueClassDetailByIdAsync (valor implicito na sequencia C#),
GetEmployerDetailByIdAsync (valor implicito na sequencia C#),
GetEstablishmentDetailByIdAsync (valor implicito na sequencia C#),
GetCareerLevelNameByIdAsync (valor implicito na sequencia C#),
GetFunctionNameByIdAsync (valor implicito na sequencia C#),
GetEmployeeDetailByIdAsync (valor implicito na sequencia C#),
GetBudgetAllocationLedgerAccountDetailByIdFromCacheAsync (valor implicito na sequencia C#),
CheckEnableVariationAnalysis (valor implicito na sequencia C#),
GetPackageLedgerAccountIdsByBudgetCycleId (valor implicito na sequencia C#),
GetEmployeeCategoryByIdAsync (valor implicito na sequencia C#)
```

## ERedisCacheProcessName

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-product/PeopleBudget.Worker.Product.Infrastructure/Services/RedisCache/ERedisCacheProcessName.cs:3`.

```csharp
GetBudgetCycleWithCompanyGroupIdStartEndDate (valor implicito na sequencia C#),
GetEstabilishmentWithEmployerIdAndEstabilishmentsByCompanyGroupIdRegistration (valor implicito na sequencia C#),
GetLedgerAccountByCompanyGroupIdEmployerIdLedgerAccountCode (valor implicito na sequencia C#),
GetCostCenterIdByCompanyGroupIdEmployerIdCostCenterCode (valor implicito na sequencia C#),
GetAccountingItemIdByCompanyGroupIdEmployerIdAccountingItemNumber (valor implicito na sequencia C#),
GetAccountingValueClassIdByCompanyGroupIdEmployerIdAccountingValueClassNumber (valor implicito na sequencia C#),
GetEmployeeDtoByCompanyGroupIdRegistration (valor implicito na sequencia C#),
GetEmployeeByCompanyGroupIdRegistration (valor implicito na sequencia C#),
GetCostCenterIdFromDepartmentByEmployeeCostCenterId (valor implicito na sequencia C#),
ExistsCompanyGroup (valor implicito na sequencia C#),
GetTotvsCodeByCompanyId (valor implicito na sequencia C#),
GetGlobalParametersValueByCompanyGroupIdTypeName (valor implicito na sequencia C#),
GetEmployeeIdByCompanyGroupIdRegistration (valor implicito na sequencia C#),
GetEmployerIdByIdentification (valor implicito na sequencia C#),
GetEstablishmentIdsByCompanyGroupId (valor implicito na sequencia C#),
GetEstabilishmentIdByRegistration (valor implicito na sequencia C#),
GetEmployeeWithDismissalDatePersonIdByRegistrationAndEstablishmentId (valor implicito na sequencia C#),
ExistsPerson (valor implicito na sequencia C#),
GetCostCenterIdsByCompanyGroupIdAndCode (valor implicito na sequencia C#),
GetGlobalParametersValuesByCompanyGroupIdAndTypeAndName (valor implicito na sequencia C#),
GetEmployeeIdsListByRegistrationAndEstablishmentId (valor implicito na sequencia C#),
GetDepartmentIdByCode (valor implicito na sequencia C#),
GetSyndicateIdByIdentification (valor implicito na sequencia C#),
GetCostCenterIdByEmployerIdAndCode (valor implicito na sequencia C#),
GetEmployeeIdByEmployerIdAndRegistration (valor implicito na sequencia C#),
GetDependentIdByEmployeeIdAndIdentification (valor implicito na sequencia C#),
GetBenefitPlanIdByCodeAndType (valor implicito na sequencia C#),
GetPurposeTableIdByCode (valor implicito na sequencia C#),
GetPackageIdByLedgerAccountIdFromCacheAsync (valor implicito na sequencia C#),
GetAllPackagesByBudgetCycleIdFromCacheAsync (valor implicito na sequencia C#),
GetCurrentPageExportQueueConsolidatedAsync (valor implicito na sequencia C#),
GetManagerExportationContextByBudgetCycleIdAndExportQueueId (valor implicito na sequencia C#)
```

## EReferenceBaseCompositionVersion

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EReferenceBaseCompositionVersion.cs:3`.

```csharp
Realized = 0,
BudgetCycle = 1
```

## EReferenceBaseStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EReferenceBaseStatus.cs:3`.

```csharp
InDraft = 0,
Ready = 1,
Processing = 2,
Error = 3,
AwaitingProcessing = 4,
Canceling = 6,
Canceled = 7
```

## ERequestExceptionStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ERequestExceptionStatus.cs:3`.

```csharp
Pending = 1,
Approved = 2,
Disapproved = 3,
ProcessingApproval = 4
```

## ERequestExceptionStatusDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/ERequestExceptionStatusDTO.cs:3`.

```csharp
Pending = 1,
Approved = 2,
Disapproved = 3,
ProcessingApproval = 4
```

## ERequestJobType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ERequestJobType.cs:3`.

```csharp
Manually = 1,
Integration = 2,
Copied = 3
```

## ERequestJobType

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/ERequestJobType.cs:3`.

```csharp
Manually = 1,
Integration (valor implicito na sequencia C#)
```

## ERequestJobTypeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/ERequestJobTypeDTO.cs:4`.

```csharp
Manually = 1,
Integration = 2
```

## ERequestStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ERequestStatus.cs:9`.

```csharp
InProgress = 1,
Disapproved = 2,
Approved = 3,
Completed = 4,
Pending = 5,
Canceled = 6,
Suspended = 7,
ConsultingBudget = 8,
BudgetNotApproved = 9
```

## ERequestStatusDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/ERequestStatusDTO.cs:3`.

```csharp
InProgress = 1,
Disapproved = 2,
Approved = 3,
Completed = 4,
Pending = 5,
Canceled = 6,
Suspended = 7,
ConsultingBudget = 8,
BudgetNotApproved = 9
```

## ERequestStatusDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/ERequestStatusDTO.cs:3`.

```csharp
InProgress = 1,
Disapproved = 2,
Approved = 3,
Completed = 4,
Pending = 5,
Canceled = 6,
Suspended = 7,
ConsultingBudget = 8,
BudgetNotApproved = 9
```

## ERequestType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ERequestType.cs:10`.

```csharp
StaffIncrease = 1,
Replacement = 2,
Dismissal = 3,
ChangeEmployeeData = 4,
Transfer = 5
```

## ERequestTypeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/ERequestTypeDTO.cs:3`.

```csharp
StaffIncrease = 1,
Replacement = 2,
Dismissal = 3,
ChangeEmployeeData = 4,
Transfer = 5
```

## ERequestTypeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/ERequestTypeDTO.cs:3`.

```csharp
StaffIncrease = 1,
Replacement = 2,
Dismissal = 3,
ChangeEmployeeData = 4,
Transfer = 5
```

## ERoutine

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ERoutine.cs:3`.

```csharp
ReferenceBase = 1,
SimulationPlanning (valor implicito na sequencia C#),
SimulationManagement (valor implicito na sequencia C#),
CostCenterGroup (valor implicito na sequencia C#),
AccompanimentPerformed (valor implicito na sequencia C#),
PermissionDataAccess (valor implicito na sequencia C#),
ScenarioConsolidated (valor implicito na sequencia C#),
MonitoringPanel = 10
```

## ERoutineDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/ERoutineDTO.cs:3`.

```csharp
ReferenceBase = 1,
SimulationPlanning (valor implicito na sequencia C#),
SimulationManagement (valor implicito na sequencia C#),
CostCenterGroup (valor implicito na sequencia C#),
AccompanimentPerformed (valor implicito na sequencia C#),
PermissionDataAccess (valor implicito na sequencia C#),
ScenarioConsolidation (valor implicito na sequencia C#),
ComparisonViews (valor implicito na sequencia C#),
ControlsLocks (valor implicito na sequencia C#),
MonitoringPanel = 10
```

## EScenarioCosolidationOutput

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EScenarioCosolidationOutput.cs:3`.

```csharp
Pending (valor implicito na sequencia C#),
Sending (valor implicito na sequencia C#),
Sent (valor implicito na sequencia C#),
Error (valor implicito na sequencia C#)
```

## EScenariosConsolidationCopyStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EScenariosConsolidationCopyStatus.cs:3`.

```csharp
Processing (valor implicito na sequencia C#),
Done (valor implicito na sequencia C#),
Error (valor implicito na sequencia C#),
NoDataFound (valor implicito na sequencia C#),
Expired (valor implicito na sequencia C#)
```

## EScenariosConsolidationExportStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EScenariosConsolidationExportStatus.cs:3`.

```csharp
Pending = 0,
Processing (valor implicito na sequencia C#),
Done (valor implicito na sequencia C#),
Error (valor implicito na sequencia C#),
NoDataFound (valor implicito na sequencia C#),
Expired (valor implicito na sequencia C#)
```

## ESimulationCalculationType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ESimulationCalculationType.cs:9`.

```csharp
SimulationPlanning (valor implicito na sequencia C#),
SimulationManagement (valor implicito na sequencia C#)
```

## ESimulationManagementApprovalStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/ESimulationManagementApprovalStatus .cs:3`.

```csharp
AwaitingRelease = 0,
Pending = 1,
Approved = 2,
Disapproved = 3
```

## ESimulationManagementJobIntegrationStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ESimulationManagementJobIntegrationStatus.cs:3`.

```csharp
Processing = 1,
Done (valor implicito na sequencia C#)
```

## ESimulationManagementOvertimeType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ESimulationManagementOvertimeType.cs:9`.

```csharp
Hour = 1,
Value = 2
```

## ESimulationManagementOvertimeTypeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/ESimulationManagementOvertimeTypeDTO.cs:3`.

```csharp
Hour = 1,
Value (valor implicito na sequencia C#)
```

## ESimulationManagementStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ESimulationManagementStatus.cs:3`.

```csharp
InDraft = 0,
Processing = 1,
Error = 2,
Simulated = 3,
Released = 4,
Approved = 5,
Disapproved = 6,
AwaitingProcessing = 7,
Canceling = 8,
Canceled = 9
```

## ESimulationManagementStatusDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/ESimulationManagementStatusDTO.cs:3`.

```csharp
InDraft = 0,
Processing = 1,
Error = 2,
Simulated = 3,
Released = 4,
Approved = 5,
Disapproved = 6,
AwaitingProcessing = 7
```

## ESimulationPlanningStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ESimulationPlanningStatus.cs:3`.

```csharp
InDraft = 0,
Ready = 1,
Processing = 2,
Error = 3,
Released = 4,
AwaitingProcessing = 5,
Canceling = 6,
Canceled = 7,
Releasing = 8
```

## ESimulationPlanningStatusDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/Portal/ESimulationPlanningStatusDTO.cs:3`.

```csharp
InDraft = 0,
Ready = 1,
Processing = 2,
Error = 3,
Released = 4,
AwaitingProcessing = 5,
Canceling (valor implicito na sequencia C#),
Canceled (valor implicito na sequencia C#),
Releasing (valor implicito na sequencia C#)
```

## ESituationStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ESituationStatus.cs:3`.

```csharp
Active = 1,
Dismissed = 2,
Vacation = 3,
Transferred = 4,
Away = 5
```

## ESituationStatusDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/ESituationStatusDTO.cs:3`.

```csharp
Active = 1,
Dismissed = 2,
Vacation = 3,
Transferred = 4,
Away = 5
```

## EStatusCodeNotification

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EStatusCodeNotification.cs:3`.

```csharp
BadRequest = 400,
NotFound = 404
```

## EStatusProcess

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/EStatusProcess.cs:9`.

```csharp
Processing = 1,
Ready (valor implicito na sequencia C#),
Error (valor implicito na sequencia C#),
Canceled (valor implicito na sequencia C#)
```

## EStepFindCompositionType

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Enums/EStepFindCompositionType.cs:3`.

```csharp
WithAccountingItemAndValueClass (valor implicito na sequencia C#),
OnlyAccountingItem (valor implicito na sequencia C#),
OnlyValueClass (valor implicito na sequencia C#),
WithoutAccountingItemAndValueClass (valor implicito na sequencia C#),
OnlyEmployer (valor implicito na sequencia C#)
```

## ETableIndexCategory

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/ETableIndexCategory.cs:3`.

```csharp
Employee = 1,
Employer = 2
```

## ETableIndexReference

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/ETableIndexReference.cs:3`.

```csharp
Position = 1,
CostCenter = 2,
Department = 3,
FormulaDefinition = 4,
Employer = 5,
Establishment = 6,
BenefitPlan = 7,
Syndicate = 8,
EmployeeCategory = 9,
CarrierLevel = 10,
Additional = 11
```

## ETableIndexStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/ETableIndexStatus.cs:3`.

```csharp
Active = 1,
Dependent = 2,
Job = 3
```

## ETargetComposition

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Enums/ETargetComposition.cs:3`.

```csharp
Employer (valor implicito na sequencia C#),
Employee (valor implicito na sequencia C#),
Dependent (valor implicito na sequencia C#)
```

## ETerminationReason

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ETerminationReason.cs:3`.

```csharp
ResignationRequest = 1,
Dismissal = 2,
JustCause = 3,
Agreement = 4,
ContractEnd = 5,
ContractBreak = 6,
Retirement = 7,
Death = 8
```

## ETerminationStatusPartner

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ETerminationStatusPartner.cs:3`.

```csharp
NotAuthorized = 1,
AuthorizedOnTermination = 2,
AuthorizedOnPayrollIntegration = 3,
AuthorizedOnPayrollResult = 4
```

## ETermType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ETermType.cs:3`.

```csharp
CCB = 1,
DebitAuth = 2,
ConsignmentAuth = 3
```

## ETransferOrLoanType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ETransferOrLoanType.cs:3`.

```csharp
Transfer = 1,
Loan = 2
```

## ETransferOrLoanTypeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/ETransferOrLoanTypeDTO.cs:3`.

```csharp
Transfer = 1,
Loan = 2
```

## ETReportsBusinessObjects

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Enums/TReports/ETReportsBusinessObjects.cs:3`.

```csharp
bookPremises = 0
```

## ETypeAdjustment

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ETypeAdjustment.cs:3`.

```csharp
Percent = 1,
Value = 2
```

## ETypeAdvanceNotice

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Enums/ETypeAdvanceNotice.cs:3`.

```csharp
Worked = 1,
Compensated = 2,
Mixed = 3
```

## EUserBCViewTypeDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Filters/Portal/Dashboard/Bridge/EUserBCViewTypeDTO.cs:3`.

```csharp
FinancialPlanning = 0,
Manager = 1
```

## EUserScreenFilterKind

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EUserScreenFilterKind.cs:3`.

```csharp
LastUsed = 0,
Named = 1
```

## EUserScreenKey

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Enums/EUserScreenKey.cs:3`.

```csharp
PayrollBridge = 0,
DataReconciliation = 1
```

## FluigRole

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Infrastructure/Services/Fluig/Enumerations/FluigRole.cs:3`.

```csharp
USER (valor implicito na sequencia C#),
COMPANY_ADMIN (valor implicito na sequencia C#),
ACTING_ADMIN (valor implicito na sequencia C#),
PARTNER_ADMIN (valor implicito na sequencia C#),
ADMIN (valor implicito na sequencia C#)
```

## FluigStatus

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Infrastructure/Services/Fluig/Enumerations/FluigStatus.cs:3`.

```csharp
INVITED (valor implicito na sequencia C#),
ACTIVATED (valor implicito na sequencia C#),
DISABLED (valor implicito na sequencia C#)
```

## HRPlatformDataModelDTO

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.CrossCutting/DTOEntities/ExternalServices/HRPlatform/HRPlatformDataModelDTO.cs:3`.

```csharp
Employer (valor implicito na sequencia C#),
Establishment (valor implicito na sequencia C#),
Allocation (valor implicito na sequencia C#),
Function (valor implicito na sequencia C#),
TaxAllotment (valor implicito na sequencia C#),
Person (valor implicito na sequencia C#),
Employee (valor implicito na sequencia C#),
Dependent (valor implicito na sequencia C#),
Absence (valor implicito na sequencia C#),
Leadership (valor implicito na sequencia C#),
PayrollRubric (valor implicito na sequencia C#),
Syndicate (valor implicito na sequencia C#),
AccountingAccount (valor implicito na sequencia C#),
AccountingItem (valor implicito na sequencia C#),
CostCenter (valor implicito na sequencia C#),
AccountingValueClass (valor implicito na sequencia C#),
AccountingEntry (valor implicito na sequencia C#),
AccountingEntryDetail (valor implicito na sequencia C#),
AccountingLot (valor implicito na sequencia C#),
SalaryRange (valor implicito na sequencia C#),
Request (valor implicito na sequencia C#),
CareerLevel (valor implicito na sequencia C#),
Remuneration (valor implicito na sequencia C#),
Termination (valor implicito na sequencia C#),
Payment (valor implicito na sequencia C#),
EmployeeBaseTax (valor implicito na sequencia C#),
AccountingGroupComposition (valor implicito na sequencia C#),
CustomPayrollloan (valor implicito na sequencia C#),
FunctionMovementHistory (valor implicito na sequencia C#),
SalaryMovementHistory (valor implicito na sequencia C#),
CostCenterMovementHistory (valor implicito na sequencia C#)
```

## HRPlatformSource

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.Infrastructure/Services/HRPlatformGooglePubsub/Models/HRPlatformSource.cs:3`.

```csharp
RM = 1,
Protheus = 2,
DataSul = 3,
Others = 4
```

## LgpdFramingEnum

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Utils/DataPrivacy/DataPrivacyEnums.cs:54`.

```csharp
Ignored = 1,
ContractEnforcement = 2,
LegalObligation = 3,
Consent = 4,
PublicPolicyEnforcement = 5,
ResearchGroupStudy = 6,
LawEnforcement = 7,
LifeProtection = 8,
ForHealthAuthority = 9,
LegitimateInterest = 10,
CreditProtection = 11
```

## LocalizationLibraryMessagesEnum

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedCrossCutting/Localization/LocalizationLibraryMessagesEnum.cs:3`.

```csharp
IntegrationIdRequired (valor implicito na sequencia C#),
LedgerAccountGroupIdRequired (valor implicito na sequencia C#),
LedgerAccountIdRequired (valor implicito na sequencia C#),
EmployerIdRequired (valor implicito na sequencia C#),
CostCenterIdRequired (valor implicito na sequencia C#),
AccountingItemIdRequired (valor implicito na sequencia C#),
ValueClassIdRequired (valor implicito na sequencia C#),
FileTypeNotAvailable (valor implicito na sequencia C#),
TermUnsupportedFileType (valor implicito na sequencia C#),
AccountingEntryIdMustBeInformed (valor implicito na sequencia C#),
FileTypeNotSupported (valor implicito na sequencia C#),
FileNotExists (valor implicito na sequencia C#),
OnlyCsvExtensionFileIsAllowed (valor implicito na sequencia C#),
StartByteEqualsOrGreaterThanZeroAndLessThanTotalFile (valor implicito na sequencia C#),
AmountBytesGreaterThanZeroAndLessOrEqualThanConfiguratedLimitPartialFile (valor implicito na sequencia C#),
NameIsNullOrEmpty (valor implicito na sequencia C#),
NameSizeTooBig (valor implicito na sequencia C#),
HeadcountReferenceDateInvalid (valor implicito na sequencia C#),
InitialVacancyDateInvalid (valor implicito na sequencia C#),
ExpectedVacancyDateInvalid (valor implicito na sequencia C#),
ContextCompanyGroupIdInvalidInvalid (valor implicito na sequencia C#),
ContextBudgetCycleIdInvalid (valor implicito na sequencia C#),
CompositionsIsNull (valor implicito na sequencia C#),
CompositionsContainsDuplicatedMonth (valor implicito na sequencia C#),
VersionInvalid (valor implicito na sequencia C#),
MonthsIsNull (valor implicito na sequencia C#),
MonthsInvalid (valor implicito na sequencia C#),
MonthsIsDuplicated (valor implicito na sequencia C#),
BudgetCycleIdIsNullOnComposition (valor implicito na sequencia C#),
BudgetCycleIdInvalidOnComposition (valor implicito na sequencia C#),
NameIsNullOrEmptyOnStructureAdjustment (valor implicito na sequencia C#),
NameSizeTooBigOnStructureAdjustment (valor implicito na sequencia C#),
LoggedUserIsNullOrEmpty (valor implicito na sequencia C#),
LoggedUserSizeTooBig (valor implicito na sequencia C#),
StartDateInvalidOnStructureAdjustment (valor implicito na sequencia C#),
EndDateInvalidOnStructureAdjustment (valor implicito na sequencia C#),
EndDateLessThenStartDateOnStructureAdjustment (valor implicito na sequencia C#),
StructureAdjustmentSourceIsNull (valor implicito na sequencia C#),
StructureAdjustmentDestinationIsNull (valor implicito na sequencia C#),
EmployerIdInvalidOnSourceStructureAdjustment (valor implicito na sequencia C#),
EstablishmentIdInvalidOnSourceStructureAdjustment (valor implicito na sequencia C#),
DepartmentIdInvalidOnSourceStructureAdjustment (valor implicito na sequencia C#),
CostCenterIdInvalidOnSourceStructureAdjustment (valor implicito na sequencia C#),
AccountingItemIdInvalidOnSourceStructureAdjustment (valor implicito na sequencia C#),
ValueClassIdInvalidOnSourceStructureAdjustment (valor implicito na sequencia C#),
EmployeeIdInvalidOnSourceStructureAdjustment (valor implicito na sequencia C#),
EmployerIdInvalidOnDestinationStructureAdjustment (valor implicito na sequencia C#),
EstablishmentIdInvalidOnDestinationStructureAdjustment (valor implicito na sequencia C#),
DepartmentIdInvalidOnDestinationStructureAdjustment (valor implicito na sequencia C#),
CostCenterIdInvalidOnDestinationStructureAdjustment (valor implicito na sequencia C#),
AccountingItemIdInvalidOnDestinationStructureAdjustment (valor implicito na sequencia C#),
ValueClassIdInvalidOnDestinationStructureAdjustment (valor implicito na sequencia C#),
StatusInvalid (valor implicito na sequencia C#),
PremisseGroupIdInvalid (valor implicito na sequencia C#),
ReferenceBaseIdInvalid (valor implicito na sequencia C#),
OneOrMoreFieldRequiredOnDestinationStructureAdjustment (valor implicito na sequencia C#),
IdCompanygroupIsNotNull (valor implicito na sequencia C#),
BudgetCycleIdIsNotNull (valor implicito na sequencia C#),
CodeOfPurposeTableIsNullOrEmpty (valor implicito na sequencia C#),
CodeOfPurposeTableSizeTooBig (valor implicito na sequencia C#),
NameOfPurposeTableIsNullOrEmpty (valor implicito na sequencia C#),
NameOfPurposeTableSizeTooBig (valor implicito na sequencia C#),
CategoryOfPurposeTableIsNull (valor implicito na sequencia C#),
CategoryOfPurposeTableInvalid (valor implicito na sequencia C#),
CategoryIsInvalid (valor implicito na sequencia C#),
ReferenceIsInvalid (valor implicito na sequencia C#),
StartDateIsNullOrEmpty (valor implicito na sequencia C#),
StartDateGreaterThanOrEqualEndDate (valor implicito na sequencia C#),
EndDateIsNullOrEmpty (valor implicito na sequencia C#),
PurposeTableIdInvalid (valor implicito na sequencia C#),
EmployeeCategoryIsInvalid (valor implicito na sequencia C#),
EstablishmentFieldIsMandatory (valor implicito na sequencia C#),
PositionCodeMustBe30characteres (valor implicito na sequencia C#),
RequestCodeMustBe30characteres (valor implicito na sequencia C#),
SalaryFieldIsMandatory (valor implicito na sequencia C#),
CostCenterFieldIsMandatory (valor implicito na sequencia C#),
StartDateFieldIsMandatory (valor implicito na sequencia C#),
StartDateFieldMustBeInCorrectFormat (valor implicito na sequencia C#),
EndDateFieldMustBeInCorrectFormat (valor implicito na sequencia C#),
StartRangeMustBeSmallerThanEndRange (valor implicito na sequencia C#),
ReferenceIdsCannotBeEmpty (valor implicito na sequencia C#),
ReferenceIdCannotBeEmpty (valor implicito na sequencia C#),
CalculationTypeIsInvalid (valor implicito na sequencia C#),
CalculationValueCannotBeNull (valor implicito na sequencia C#),
CalculationAdditionalValueCannotBeNull (valor implicito na sequencia C#),
RangeTypeIsInvalid (valor implicito na sequencia C#),
RangeCalculationTypeIsInvalid (valor implicito na sequencia C#),
RangesCannotBeEmpty (valor implicito na sequencia C#),
LedgerAccountsCannotBeEmpty (valor implicito na sequencia C#),
BonusDaysIsRequired (valor implicito na sequencia C#),
BonusDaysOutOfRange (valor implicito na sequencia C#),
VacationDaysOutOfRange (valor implicito na sequencia C#),
VacationMonthOutOfRange (valor implicito na sequencia C#),
FractionOutOfRange (valor implicito na sequencia C#),
ReasonIsInvalid (valor implicito na sequencia C#),
TypeAdvanceNoticeIsInvalid (valor implicito na sequencia C#),
DismissalDateIsInvalid (valor implicito na sequencia C#),
NumberDaysWorkedOutOfRange (valor implicito na sequencia C#),
JustificationIsRequired (valor implicito na sequencia C#),
TransferOrLoanTypeIsNull (valor implicito na sequencia C#),
TransferOrLoanTypeIsInvalid (valor implicito na sequencia C#),
TransferOrLoanStartDateIsNull (valor implicito na sequencia C#),
TransferOrLoanStartDateIsInvalid (valor implicito na sequencia C#),
TransferOrLoanEndDateIsInvalid (valor implicito na sequencia C#),
TransferOrLoanEndDateLessThenStartDate (valor implicito na sequencia C#),
TransferOrLoanJustificationIsNull (valor implicito na sequencia C#),
TransferOrLoanDestinationIsNull (valor implicito na sequencia C#),
EmployerIdInvalidOnDestinationTransferOrLoan (valor implicito na sequencia C#),
EstablishmentIdInvalidOnDestinationTransferOrLoan (valor implicito na sequencia C#),
DepartmentIdInvalidOnDestinationTransferOrLoan (valor implicito na sequencia C#),
CostCenterIdInvalidOnDestinationTransferOrLoan (valor implicito na sequencia C#),
AccountingItemIdInvalidOnDestinationTransferOrLoan (valor implicito na sequencia C#),
ValueClassIdInvalidOnDestinationTransferOrLoan (valor implicito na sequencia C#),
CarrierLevelIdInvalidOnDestinationTransferOrLoan (valor implicito na sequencia C#),
FunctionIdInvalidOnDestinationTransferOrLoan (valor implicito na sequencia C#),
InvalidReasonValueOnChangePositionSalary (valor implicito na sequencia C#),
ChangePositionSalaryJustificationMustBeProvided (valor implicito na sequencia C#),
InvalidTypeAdjustmentValueOnChangePositionSalary (valor implicito na sequencia C#),
AdjustmentValueOnChangePositionSalaryMustBeProvided (valor implicito na sequencia C#),
ChangePositionSalaryUpdateDateMustBeProvided (valor implicito na sequencia C#),
CostCenterGroupIdInvalid (valor implicito na sequencia C#),
CostCenterIdInvalid (valor implicito na sequencia C#),
AccountingItemIdInvalid (valor implicito na sequencia C#),
ValueClassIdInvalid (valor implicito na sequencia C#),
OvertimeTypeInvalid (valor implicito na sequencia C#),
GlobalParameterTypeIsInvalid (valor implicito na sequencia C#),
ListOfParametersIsInvalid (valor implicito na sequencia C#),
ParameterNameIsInvalid (valor implicito na sequencia C#),
ParameterValueTypeIsInvalid (valor implicito na sequencia C#),
PermissionDataAccessIdIsNotNull (valor implicito na sequencia C#),
InvalidRequestJobType (valor implicito na sequencia C#),
LedgerAccountGroupCodeMustBeInformed (valor implicito na sequencia C#),
LedgerAccountGroupNameMustBeInformed (valor implicito na sequencia C#),
LedgerAccountGroupNameMustHaveAMinimumOfCharacters (valor implicito na sequencia C#),
FormulatorLedgerAccountInvalidFill (valor implicito na sequencia C#),
BudgetPremiseFormatIsNullOrEmpty (valor implicito na sequencia C#),
BudgetPremiseDescriptionIsNullOrEmpty (valor implicito na sequencia C#),
BudgetPremiseCalculationTypeIsNullOrEmpty (valor implicito na sequencia C#),
BudgetPremiseFormulatorLedgerAccountsIsNullOrEmpty (valor implicito na sequencia C#),
BudgetPremiseRoadmapIdIsNullOrEmpty (valor implicito na sequencia C#),
FormulatorLedgerAccountLedgerAccountIdIsInvalid (valor implicito na sequencia C#),
FormulatorLedgerAccountLedgerAccountGroupIdIsInvalid (valor implicito na sequencia C#),
GlobalParameterMustHaveOnlyOneParameter (valor implicito na sequencia C#),
ParameterNameIsInvalidForType (valor implicito na sequencia C#),
ParameterValueTypeIsInvalidForType (valor implicito na sequencia C#),
ParameterMultipleValuesIsInvalidForType (valor implicito na sequencia C#),
ParameterValuesIsNull (valor implicito na sequencia C#),
ParameterValuesIsInvalidForType (valor implicito na sequencia C#),
GenericInvalidFieldNotification (valor implicito na sequencia C#),
BudgetCycleIdIsRequired (valor implicito na sequencia C#),
DateIsRequired (valor implicito na sequencia C#),
FileIdIsRequired (valor implicito na sequencia C#),
PersonIdIsRequired (valor implicito na sequencia C#),
FileNameIsRequired (valor implicito na sequencia C#),
YearIsInvalid (valor implicito na sequencia C#),
MonthIsInvalid (valor implicito na sequencia C#),
DepartmentFieldIsMandatory (valor implicito na sequencia C#),
EndDateCannotBeLessThanStartDate (valor implicito na sequencia C#),
SimulationManagementFieldIsMandatory (valor implicito na sequencia C#),
RoutineIsRequired (valor implicito na sequencia C#),
ExportTypeIsRequired (valor implicito na sequencia C#),
RefereceBaseIdIsNotNull (valor implicito na sequencia C#),
SimulationPlaningIdIsNotNull (valor implicito na sequencia C#),
SimulationManagementIdIsNotNull (valor implicito na sequencia C#),
PackageIdIsNotNull (valor implicito na sequencia C#),
JobsCutOffDateDateInvalid (valor implicito na sequencia C#),
ProcessingCenterNullCompanyGroupIdValidationError (valor implicito na sequencia C#),
ProcessingCenterNullPersonIdValidationError (valor implicito na sequencia C#),
ProcessingCenterNullProcessOriginIdValidationError (valor implicito na sequencia C#),
ProcessingCenterUserNameIsNullOrEmptyValidationError (valor implicito na sequencia C#),
ProcessingCenterTotalProcessingMustBeGreaterThanOrEqualToZeroValidationError (valor implicito na sequencia C#),
ProcessingCenterTotalProcessedMustBeGreaterThanOrEqualToZeroValidationError (valor implicito na sequencia C#),
ProcessingCenterRoutineMustBeAValidEProcessingCenterRoutineValidationError (valor implicito na sequencia C#),
ProcessingCenterStatusMustBeAValidEProcessingCenterStatusValidationError (valor implicito na sequencia C#),
ProcessingCenterProcessNameIsNullOrEmptyValidationError (valor implicito na sequencia C#),
ProcessingCenterErrorsMustBeInitializedValidationError (valor implicito na sequencia C#),
EmployerIdMustBeProvided (valor implicito na sequencia C#),
DismissalValueIsLessThanZero (valor implicito na sequencia C#),
BridgeEventTypeInvalid (valor implicito na sequencia C#),
BridgeEventNameNotNull (valor implicito na sequencia C#),
BridgeEventNameIsFull (valor implicito na sequencia C#),
BridgeEventOrderInvalid (valor implicito na sequencia C#)
```

## LocalizationMessagesEnum

Fonte: `../hr-peoplebudget/hr-peoplebudget-management/PeopleBudget.Management.CrossCutting/Localization/LocalizationMessagesEnum.cs:3`.

```csharp
RequiredFieldMissing (valor implicito na sequencia C#),
CPFCannotBeEmpty (valor implicito na sequencia C#),
SalaryCannotBeNegativeOrZero (valor implicito na sequencia C#),
CNPJCannotBeEmpty (valor implicito na sequencia C#),
CNPJNotFound (valor implicito na sequencia C#),
EmployeeNotFound (valor implicito na sequencia C#),
PayrollLoanNotFound (valor implicito na sequencia C#),
InstallmentNotFound (valor implicito na sequencia C#),
PersonNotFound (valor implicito na sequencia C#),
PersonNameCannotBeEmpty (valor implicito na sequencia C#),
PolicyParameterViolatedMaxInstallment (valor implicito na sequencia C#),
PolicyParameterViolatedMaxSalaryPercent (valor implicito na sequencia C#),
PolicyParameterViolatedMaxSimultaneousLoan (valor implicito na sequencia C#),
PolicyParameterViolatedMinimumMonthCompany (valor implicito na sequencia C#),
WithoutPolicyParameterViolated (valor implicito na sequencia C#),
LoanRequestAlreadyEvaluatedByHR (valor implicito na sequencia C#),
LoanRequestJustificationIsRequired (valor implicito na sequencia C#),
ContractNotFound (valor implicito na sequencia C#),
ContractNotFoundToRegistration (valor implicito na sequencia C#),
InstallmentNotFoundToRegistration (valor implicito na sequencia C#),
ThereIsAtLeastOneActiveContract (valor implicito na sequencia C#),
ThereIsAtLeastOneActiveLoanRequest (valor implicito na sequencia C#),
PayrollloanActiveAndUserActive (valor implicito na sequencia C#),
PayrollloanActiveButUserInactive (valor implicito na sequencia C#),
PayrollloanCompanyInactive (valor implicito na sequencia C#),
PartnerCommunicatecError (valor implicito na sequencia C#),
PartnerNotFound (valor implicito na sequencia C#),
PartnerNotAvailable (valor implicito na sequencia C#),
PartnerSimulationInactive (valor implicito na sequencia C#),
LoanRequestChangeStatusInvalid (valor implicito na sequencia C#),
LoanRequestDeleteStatusInvalid (valor implicito na sequencia C#),
IdentificationDocumentNotFound (valor implicito na sequencia C#),
LoanRequestNotFound (valor implicito na sequencia C#),
UnsentDocumentLoanRequest (valor implicito na sequencia C#),
ContractTermsNotSent (valor implicito na sequencia C#),
ContractTermsNotFound (valor implicito na sequencia C#),
NoTermsToSignWereFound (valor implicito na sequencia C#),
EmailNotFound (valor implicito na sequencia C#),
EmailAuthorizationNotFound (valor implicito na sequencia C#),
TenantInformationNotFound (valor implicito na sequencia C#),
CompanyNotFound (valor implicito na sequencia C#),
HasNoAccessToCNPJ (valor implicito na sequencia C#),
RegistrationNotFoundForCNPJAndCPF (valor implicito na sequencia C#),
ProcessCannotBeExecutedBecauseAlreadyHasContractsOrInstallmentsInserted (valor implicito na sequencia C#),
ContractSuccessfullyCreated (valor implicito na sequencia C#),
InstallmentSuccessfullyCreated (valor implicito na sequencia C#),
AutomaticApprovalWhenHaveNoActivePolicy (valor implicito na sequencia C#),
PolicyParametersViolated (valor implicito na sequencia C#),
TenantNotFound (valor implicito na sequencia C#),
ProvisioningEmailCannotSent (valor implicito na sequencia C#),
AddressNotFound (valor implicito na sequencia C#),
CompanyWithoutPartner (valor implicito na sequencia C#),
LoanRequestDoesNotAcceptNewTerms (valor implicito na sequencia C#),
InstallmentNotFoundToPeriod (valor implicito na sequencia C#),
InconsistencyCNPJ (valor implicito na sequencia C#),
LoanRequestDocumentNotFound (valor implicito na sequencia C#),
IncompleteRegistrationDataForLoanRequest (valor implicito na sequencia C#),
MotherName (valor implicito na sequencia C#),
MaritalStatus (valor implicito na sequencia C#),
BirthDate (valor implicito na sequencia C#),
Email (valor implicito na sequencia C#),
Phone (valor implicito na sequencia C#),
RG (valor implicito na sequencia C#),
PropertySeparator (valor implicito na sequencia C#),
LoanRequestChangeStatusToApprovedInvalid (valor implicito na sequencia C#),
LoanRequestChangeStatusToRejectedInvalid (valor implicito na sequencia C#),
IssueDate (valor implicito na sequencia C#),
Issuer (valor implicito na sequencia C#),
IssueState (valor implicito na sequencia C#),
Number (valor implicito na sequencia C#),
EmployeePartnerNotFound (valor implicito na sequencia C#),
ContractDuplicated (valor implicito na sequencia C#),
RegistrationCanNotChange (valor implicito na sequencia C#),
InconsistencyContractCode (valor implicito na sequencia C#),
EmployeeTypeIntern (valor implicito na sequencia C#),
EmployeeTypeLearner (valor implicito na sequencia C#),
EmployeeTypeSelfEmployment (valor implicito na sequencia C#),
EmployeeContractTypeIntermittent (valor implicito na sequencia C#),
PolicyNotFoundToSimulation (valor implicito na sequencia C#),
StartTimeGreaterThanOrEqualEndTime (valor implicito na sequencia C#),
StepDateUpdatedGreaterThanOrEqualEndTime (valor implicito na sequencia C#),
AllStepFieldsAreMandatoryTogether (valor implicito na sequencia C#),
PolicyParametersExceptionNotFound (valor implicito na sequencia C#),
RegistrationNumberAlreadyExists (valor implicito na sequencia C#),
CodeAlreadyExistsForTheClass (valor implicito na sequencia C#),
EmployerDoesNotExist (valor implicito na sequencia C#),
EstablishmentDoesNotExist (valor implicito na sequencia C#),
CarrierLevelNotFound (valor implicito na sequencia C#),
CodeAlreadyExistsForAnotherCarrierLevel (valor implicito na sequencia C#),
CodeAlreadyExistsForAnotherSalaryRange (valor implicito na sequencia C#),
PayrollRubricDoesNotExist (valor implicito na sequencia C#),
CompanyGroupIdNotFound (valor implicito na sequencia C#),
AccountingItemAlreadySameCodeCompanyGroup (valor implicito na sequencia C#),
AccountingValueClassAlreadySameCodeCompanyGroup (valor implicito na sequencia C#),
RegistryNotFound (valor implicito na sequencia C#),
AccountingLotCodeAlreadyExistsForAnotherEmployer (valor implicito na sequencia C#),
AccountingLotNotFound (valor implicito na sequencia C#),
CostCenterNotFound (valor implicito na sequencia C#),
AccountingItemNotFound (valor implicito na sequencia C#),
HolidayCurveNotFound (valor implicito na sequencia C#),
SalaryActionNotFound (valor implicito na sequencia C#),
AccountingValueClassNotFound (valor implicito na sequencia C#),
LedgerAccountNotFound (valor implicito na sequencia C#),
UnableDeletePremiseAssociatedWithPremiseGroups (valor implicito na sequencia C#),
AccountingEntryNotFound (valor implicito na sequencia C#),
AccountingEntryDetailNotFound (valor implicito na sequencia C#),
BudgetCycleNotFound (valor implicito na sequencia C#),
CompanyGroupEmployerNotFound (valor implicito na sequencia C#),
PackageAlreadyExists (valor implicito na sequencia C#),
UserDuplicated (valor implicito na sequencia C#),
GroupCompaniesCannotBeExcluded (valor implicito na sequencia C#),
CompanyGroupNotFound (valor implicito na sequencia C#),
MustAddEstablishment (valor implicito na sequencia C#),
MustAddCompany (valor implicito na sequencia C#),
EstablishmentsFoundAnotherGroup (valor implicito na sequencia C#),
CompanyGroupAlreadyExists (valor implicito na sequencia C#),
PermissionDataAccessAlreadyExists (valor implicito na sequencia C#),
PermissionDataAccessNotFound (valor implicito na sequencia C#),
GenericNotFound (valor implicito na sequencia C#),
GenericRequisitionNotFound (valor implicito na sequencia C#),
UserExistByPermissionDataAccess (valor implicito na sequencia C#),
BudgetStepAlreadyExists (valor implicito na sequencia C#),
BudgetStepTypeAlreadyExists (valor implicito na sequencia C#),
UnableDeleteStepAssociatedWithBudgetCycle (valor implicito na sequencia C#),
UnableUpdateStepNameAssociatedWithBudgetCycle (valor implicito na sequencia C#),
UnableUpdateStepType (valor implicito na sequencia C#),
CycleCurrentPastStatusCanOnlyReleased (valor implicito na sequencia C#),
OnlyCyclesBudgetForecastCanReleased (valor implicito na sequencia C#),
OnlyCyclesBudgetForecastCanClosed (valor implicito na sequencia C#),
CycleCurrentStatusCanOnlyClosed (valor implicito na sequencia C#),
OnlyCyclesBudgetForecastCanReactivated (valor implicito na sequencia C#),
OnlyCyclesClosedCanReactivated (valor implicito na sequencia C#),
TaxAllotmentCodeExist (valor implicito na sequencia C#),
InvalidEstablishment (valor implicito na sequencia C#),
InvalidEmployer (valor implicito na sequencia C#),
DependentAlreadyRegistered (valor implicito na sequencia C#),
CostCenterGroupAlreadyExists (valor implicito na sequencia C#),
CostCenterExistsInAnotherGroup (valor implicito na sequencia C#),
CostCenterGroupMasterLevelAlreadyExists (valor implicito na sequencia C#),
CostCenterGroupChildLevelsExists (valor implicito na sequencia C#),
PersonAlreadyExists (valor implicito na sequencia C#),
IdentificationNumberCannotBeEmpty (valor implicito na sequencia C#),
LedgerAccountAssociatedAnotherPackage (valor implicito na sequencia C#),
UserAlreadyExists (valor implicito na sequencia C#),
UserCannotEditOrRemoveData (valor implicito na sequencia C#),
SurnameCannotBeEmpty (valor implicito na sequencia C#),
BudgetTypeInvalidToImport (valor implicito na sequencia C#),
CostCenterGroupParentNotFound (valor implicito na sequencia C#),
ImportStatusIsInvalidForCancellation (valor implicito na sequencia C#),
BudgetImportStatusIsNotValidForAction (valor implicito na sequencia C#),
InvalidFileTypeCSV (valor implicito na sequencia C#),
InvalidTypeOnImportCostCenterGroup (valor implicito na sequencia C#),
InvalidNameOnImportCostCenterGroup (valor implicito na sequencia C#),
InvalidParentNameOnImportCostCenterGroup (valor implicito na sequencia C#),
InvalidCostCenterCodeOnImportCostCenterGroup (valor implicito na sequencia C#),
DuplicateRecordsOnImportCostCenterGroup (valor implicito na sequencia C#),
DuplicateCodeRecordsOnImportCostCenterGroup (valor implicito na sequencia C#),
DuplicateMasterRecordsOnImportCostCenterGroup (valor implicito na sequencia C#),
NameAlreadyExistsOnImportCostCenterGroup (valor implicito na sequencia C#),
CostCenterNotExistsOnImportCostCenterGroup (valor implicito na sequencia C#),
CostCenterExistsInAnotherGroupOnImportCostCenterGroup (valor implicito na sequencia C#),
EstablishmentRegistrationNumberNotInformedOnImportCostCenterGroup (valor implicito na sequencia C#),
ApproverEmployeeRegistrationNumberNotInformedOnImportCostCenterGroup (valor implicito na sequencia C#),
ApproverEmployeeIsDismissedOnImportCostCenterGroup (valor implicito na sequencia C#),
ApproverEmployeeNotFoundByRegistrationNumberAndEstablishmentIdOnImportCostCenterGroup (valor implicito na sequencia C#),
EstablishmentNotFoundByRegistrationNumberOnImportCostCenterGroup (valor implicito na sequencia C#),
EmployerNotFoundByEmployeeEmployerIdOnImportCostCenterGroup (valor implicito na sequencia C#),
EstablishmentNotInCompanyGroupOnImportCostCenterGroup (valor implicito na sequencia C#),
EmployerNotInCompanyGroupOnImportCostCenterGroup (valor implicito na sequencia C#),
NameMaxLengthOnImportCostCenterGroup (valor implicito na sequencia C#),
FileIsEmpty (valor implicito na sequencia C#),
RecordTypeNotFound (valor implicito na sequencia C#),
BydgetTypeNotFound (valor implicito na sequencia C#),
CycleWithTheSameName (valor implicito na sequencia C#),
StartDateEqualEndDate (valor implicito na sequencia C#),
StepFirstPeriodEqualFinalPeriod (valor implicito na sequencia C#),
DuplicateSteps (valor implicito na sequencia C#),
AccountingLotProcessingHasStarted (valor implicito na sequencia C#),
AccountingLotNotExistsForProcessing (valor implicito na sequencia C#),
DepartmentDoesNotExist (valor implicito na sequencia C#),
StructureAdjustmentNameIsDuplciated (valor implicito na sequencia C#),
ReferenceBaseAlreadyExists (valor implicito na sequencia C#),
CompositiomMonthOutOfBudgetCycleContext (valor implicito na sequencia C#),
SimulationPlanningAlreadyExists (valor implicito na sequencia C#),
ReferenceBaseNotFound (valor implicito na sequencia C#),
PremisseGroupNotFound (valor implicito na sequencia C#),
SimulationManagementAlreadyExists (valor implicito na sequencia C#),
CodeOfPurposeTableAlreadyExists (valor implicito na sequencia C#),
NameOfPurposeTableAlreadyExists (valor implicito na sequencia C#),
PurposeTableExistsInTableIndex (valor implicito na sequencia C#),
TableIndexAlreadyExists (valor implicito na sequencia C#),
TableIndexNotFound (valor implicito na sequencia C#),
TableIndexCompositionAlreadyExists (valor implicito na sequencia C#),
PurposeTableNotFound (valor implicito na sequencia C#),
SyndicateDoesNotExist (valor implicito na sequencia C#),
DuplicateRangesWereFound (valor implicito na sequencia C#),
OverlappingRangesWereFound (valor implicito na sequencia C#),
CompositionLedgerAccountAlreadyExists (valor implicito na sequencia C#),
CompositionLedgerAccountVacationCurveAlreadyExists (valor implicito na sequencia C#),
CompositionLedgerAccountFormulaDefinitionAlreadyExistsWithName (valor implicito na sequencia C#),
CompositionLedgerAccountLedgerAccountsAlreadyExists (valor implicito na sequencia C#),
FunctionNotFound (valor implicito na sequencia C#),
SimulationManagementIdIsNullOrInvalid (valor implicito na sequencia C#),
SimulationManagementNotFound (valor implicito na sequencia C#),
EmployeeIdIsNullOrInvalid (valor implicito na sequencia C#),
OneOrMoreFieldsInTransferOrLoanDestinationMustBeDifferent (valor implicito na sequencia C#),
SimulationPlanningNotFound (valor implicito na sequencia C#),
SimulationPlanningAlreadyReleased (valor implicito na sequencia C#),
SimulationPlanningNotReadyForRelease (valor implicito na sequencia C#),
SimulationPlanningNotReleased (valor implicito na sequencia C#),
SimulationPlanningNotReversed (valor implicito na sequencia C#),
SimulationPlanningNotReversedHasProcess (valor implicito na sequencia C#),
SimulationPlanningIsReleased (valor implicito na sequencia C#),
BudgetCycleIsPastOrCurrentNotDelete (valor implicito na sequencia C#),
SimulationPlanningLinkedToSimulationManagement (valor implicito na sequencia C#),
SimulationStatusIsNotValidForAction (valor implicito na sequencia C#),
SimulationScenarioMaximumRecordExceeded (valor implicito na sequencia C#),
SimulationPlanningMaximumRecordExceeded (valor implicito na sequencia C#),
TableIndexCompositionAlreadyExistsSameCategory (valor implicito na sequencia C#),
BenefitPlanSupplierNameAlreadyExists (valor implicito na sequencia C#),
BenefitSupplierNameAlreadyExists (valor implicito na sequencia C#),
AdditionalSupplierNameAlreadyExists (valor implicito na sequencia C#),
BenefitPlanCodeAlreadyExists (valor implicito na sequencia C#),
BenefitPlanAdditionalCodeAlreadyExists (valor implicito na sequencia C#),
BenefitPlanNotFound (valor implicito na sequencia C#),
BenefitPlanCannotBeDeletedLinkedToTableIndex (valor implicito na sequencia C#),
BenefitPlanCannotBeDeletedLinkedToEmployeeBenefitPlan (valor implicito na sequencia C#),
BenefitPlanCannotBeDeletedLinkedToJobsBenefitPlan (valor implicito na sequencia C#),
BenefitPlanCannotBeUpdatedLinkedToJobsBenefitPlan (valor implicito na sequencia C#),
StartDateGreaterThanEndDate (valor implicito na sequencia C#),
GlobalParameterNotFound (valor implicito na sequencia C#),
ParameterWithSameNameAreNotAllowed (valor implicito na sequencia C#),
ParameterNotFound (valor implicito na sequencia C#),
ParametersCannotBeNullOrEmpty (valor implicito na sequencia C#),
CostCenterGroupNotFound (valor implicito na sequencia C#),
InvalidMonthYearFormat (valor implicito na sequencia C#),
InvalidStatusToDuplication (valor implicito na sequencia C#),
ProcessingSimulationPlanningCanNotBeDeleted (valor implicito na sequencia C#),
TurnoverCurveNotFound (valor implicito na sequencia C#),
AccountingLotDontHaveEntryCount (valor implicito na sequencia C#),
MedicalAssistancePurposeTableDescription (valor implicito na sequencia C#),
DentalAssistancePurposeTableDescription (valor implicito na sequencia C#),
PrivatePensionPurposeTableDescription (valor implicito na sequencia C#),
LifeInsurancePurposeTableDescription (valor implicito na sequencia C#),
MealVoucherPurposeTableDescription (valor implicito na sequencia C#),
FoodVoucherPurposeTableDescription (valor implicito na sequencia C#),
TransportVoucherPurposeTableDescription (valor implicito na sequencia C#),
EmployerINSSPurposeTableDescription (valor implicito na sequencia C#),
GuaranteeFundPurposeTableDescription (valor implicito na sequencia C#),
UnionReadjustmentPurposeTableDescription (valor implicito na sequencia C#),
HazardPayPurposeTableDescription (valor implicito na sequencia C#),
OnConsolidationSimulationManagementMustBeForApproval (valor implicito na sequencia C#),
OnConsolitationSimulationManagementMustBeReleased (valor implicito na sequencia C#),
SimulationManagementNotFoundById (valor implicito na sequencia C#),
JustificationIsRiquiredWithLength (valor implicito na sequencia C#),
SimulationManagementAlreadyReleased (valor implicito na sequencia C#),
SimulationManagementNotReadyForRelease (valor implicito na sequencia C#),
SimulationManagementNotReleased (valor implicito na sequencia C#),
SimulationManagementAlreadyApproved (valor implicito na sequencia C#),
SimulationManagementNotForApproval (valor implicito na sequencia C#),
JobStartDateOrJobEndDateInvalid (valor implicito na sequencia C#),
NotValidSalary (valor implicito na sequencia C#),
LedgerAccountGroupCodeAlreadyExists (valor implicito na sequencia C#),
LedgerAccountGroupNameAlreadyExists (valor implicito na sequencia C#),
LedgerAccountGroupNotFound (valor implicito na sequencia C#),
LedgerAccountAlreadyExists (valor implicito na sequencia C#),
LedgerAccountGroupCannotBeDeletedLinkedToBudgetPremise (valor implicito na sequencia C#),
LedgerAccountGroupCannotBeDeletedLinkedToGlobalParameter (valor implicito na sequencia C#),
BudgetPremiseNameAlreadyExists (valor implicito na sequencia C#),
LedgerAccountGroupCompositionNotFound (valor implicito na sequencia C#),
LedgerAccountGroupCompositionLedgerAccountGroupIdNotFound (valor implicito na sequencia C#),
LedgerAccountGroupCompositionLedgerAccountIdNotFound (valor implicito na sequencia C#),
LedgerAccountGroupCompositionEmployerIdNotFound (valor implicito na sequencia C#),
LedgerAccountGroupCompositionCostCenterIdNotFound (valor implicito na sequencia C#),
LedgerAccountGroupCompositionAccountingItemIdNotFound (valor implicito na sequencia C#),
LedgerAccountGroupCompositionValueClassIdNotFound (valor implicito na sequencia C#),
LedgerAccountGroupCompositionAlreadyExists (valor implicito na sequencia C#),
LedgerAccountGroupCompositionInconsistentLedgerAccountEmployer (valor implicito na sequencia C#),
LedgerAccountGroupCompositionDuplicateCompositions (valor implicito na sequencia C#),
LedgerAccountGroupCompositionCostCenterNotAllowed (valor implicito na sequencia C#),
LedgerAccountGroupCompositionEmployerCannotChange (valor implicito na sequencia C#),
LedgerAccountGroupCompositionCannotDeleteLinkedToPremisesOrParameters (valor implicito na sequencia C#),
LedgerAccountGroupCompositionCannotDeleteLinkedToPremises (valor implicito na sequencia C#),
LedgerAccountGroupCompositionCannotDeleteLinkedToParameters (valor implicito na sequencia C#),
LedgerAccountGroupCompositionNoActiveLedgerAccountsFound (valor implicito na sequencia C#),
LedgerAccountGroupCompositionOnlyOneGlobalLedgerAccountAllowed (valor implicito na sequencia C#),
LedgerAccountGroupCompositionNoLedgerAccountFoundForEmployer (valor implicito na sequencia C#),
LedgerAccountGroupCompositionMultipleLedgerAccountsFoundForEmployer (valor implicito na sequencia C#),
CannotDeleteImportOneOrMoreSimulationsPlanningsAreNotInDraft (valor implicito na sequencia C#),
BudgetTypeCycleWithDateIntersection (valor implicito na sequencia C#),
CurrentReleasedBudgetTypeCycleWithDateIntersection (valor implicito na sequencia C#),
EstablishmentFieldIsMandatory (valor implicito na sequencia C#),
DepartmentFieldIsMandatory (valor implicito na sequencia C#),
CostCenterFieldIsMandatory (valor implicito na sequencia C#),
FunctionFieldIsMandatory (valor implicito na sequencia C#),
CarrerLevelFieldIsMandatory (valor implicito na sequencia C#),
OvertimeTypeInvalid (valor implicito na sequencia C#),
AccountingItemFieldIsMandatory (valor implicito na sequencia C#),
ValueClassFieldIsMandatory (valor implicito na sequencia C#),
PropertyMustBeProvided (valor implicito na sequencia C#),
ReferenceBaseCannotBeDeletedBecauseIsBindedToSimulationPlanning (valor implicito na sequencia C#),
ThisActionCannotBePerformed (valor implicito na sequencia C#),
EstablishmentNotFound (valor implicito na sequencia C#),
DepartmentNotFound (valor implicito na sequencia C#),
ProcessingReferenceBaseConnotBeChanged (valor implicito na sequencia C#),
OvertimeNotFound (valor implicito na sequencia C#),
EstablishmentEmployerIsDifferentFromJobEmployer (valor implicito na sequencia C#),
DepartmentEmployerIsDifferentFromJobEmployer (valor implicito na sequencia C#),
CostCenterEmployerIsDifferentFromJobEmployer (valor implicito na sequencia C#),
AccountingItemEmployerIsDifferentFromJobEmployer (valor implicito na sequencia C#),
ValueClassEmployerIsDifferentFromJobEmployer (valor implicito na sequencia C#),
CarrierLevelEmployerIsDifferentFromJobEmployer (valor implicito na sequencia C#),
FunctionEmployerIsDifferentFromJobEmployer (valor implicito na sequencia C#),
DepartmentEstablishmentIsDifferentFromJobEstablishment (valor implicito na sequencia C#),
Error500Message (valor implicito na sequencia C#),
SimulationPlanningCannotBeEditedWhenProcessing (valor implicito na sequencia C#),
SimulationPlanningCannotBeEditedWhenReleased (valor implicito na sequencia C#),
SimulationPlanningCannotBeEditedWhenCanceling (valor implicito na sequencia C#),
SimulationPlanningCannotBeCalculatedWhenProcessing (valor implicito na sequencia C#),
SimulationPlanningCannotBeCalculatedWhenReleased (valor implicito na sequencia C#),
SimulationManagementCannotBeCalculatedWhenProcessing (valor implicito na sequencia C#),
SimulationManagementCannotBeCalculatedWhenReleased (valor implicito na sequencia C#),
SimulationCannotBeCanceledInvalidStatus (valor implicito na sequencia C#),
SimulationPlanningLinkedToSimulationManagementIsNotReleased (valor implicito na sequencia C#),
ThereIsNotSimulationPlanningLinkedToSimulationManagement (valor implicito na sequencia C#),
BudgetPremiseGroupCannotBeDeletedBecauseIsBindedToSimulationPlanning (valor implicito na sequencia C#),
SimulationPlanningCannotBeCalculatedWhenReferenceBaseNotCalculated (valor implicito na sequencia C#),
DismissedEmployee (valor implicito na sequencia C#),
EmployeeEmployerNotBelongsToCostCenterGroupCompanyGroup (valor implicito na sequencia C#),
EmployeeEstablishmentNotBelongsToCostCenterGroupCompanyGroup (valor implicito na sequencia C#),
SimulationManagementForApprovalCannotBeDeleted (valor implicito na sequencia C#),
ExportFileIsBeingProcessed (valor implicito na sequencia C#),
ConsolidationCopyIsBeingProcessed (valor implicito na sequencia C#),
ConsolidationCopyIsDone (valor implicito na sequencia C#),
HasSimulationManagementNotApproved (valor implicito na sequencia C#),
BudgetCycleIsNotBuilding (valor implicito na sequencia C#),
ThereAreScenariosPendingApproval (valor implicito na sequencia C#),
ProcessingConsolidation (valor implicito na sequencia C#),
ConsolidationAlreadyCompleted (valor implicito na sequencia C#),
ProcessingConsolidationError (valor implicito na sequencia C#),
ThereAreNoScenariosForConsolidation (valor implicito na sequencia C#),
BudgetCycleImportAlreadyExists (valor implicito na sequencia C#),
JobNotFound (valor implicito na sequencia C#),
SalaryActionNotCreatedEmptyList (valor implicito na sequencia C#),
CollaboratorNotFound (valor implicito na sequencia C#),
ReferenceBaseCalculationCannotBeCanceledInvalidStatus (valor implicito na sequencia C#),
DataPermissionVinculatedToCostCenterGroup (valor implicito na sequencia C#),
ExportQueueAlreadyExists (valor implicito na sequencia C#),
ExportCannotBeCanceled (valor implicito na sequencia C#),
ExportCannotBeFound (valor implicito na sequencia C#),
ExportProcessingExpired (valor implicito na sequencia C#),
SimulationManagementJobIntegrationAlreadyRequested (valor implicito na sequencia C#),
CollaboratorMovementsOutsideTransferOrLoanPeriod (valor implicito na sequencia C#),
CollaboratorMovementsWithinTransferOrLoanPeriod (valor implicito na sequencia C#),
CollaboratotCanNotTransferLoaned (valor implicito na sequencia C#),
BenefitPlanPlanCodeMandatory (valor implicito na sequencia C#),
CostCenterNotFoundByCode (valor implicito na sequencia C#),
CostCenterGroupNotFoundByParentName (valor implicito na sequencia C#),
InvalidJobEmployeeCategory (valor implicito na sequencia C#),
TooManyScenariosForApproval (valor implicito na sequencia C#),
UnionAjustmentCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
MeritBaseSalaryBudgetPremiseDescription (valor implicito na sequencia C#),
PromotionBaseSalaryBudgetPremiseDescription (valor implicito na sequencia C#),
GradingBaseSalaryBudgetPremiseDescription (valor implicito na sequencia C#),
TransferWithSalaryIncreaseBudgetPremiseDescription (valor implicito na sequencia C#),
GetCurrentCLTBaseSalaryBudgetPremiseDescription (valor implicito na sequencia C#),
GetCurrentInternBaseSalaryBudgetPremiseDescription (valor implicito na sequencia C#),
GetCurrentNoBondBaseSalaryBudgetPremiseDescription (valor implicito na sequencia C#),
PayrollINSSCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
PayrollFGTSCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
CLTThirteenthProvisionCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
NoBondThirteenthProvisionCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
ThirteenthINSSProvisionCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
ThirteenthFGTSProvisionCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
CLTVacationProvisionCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
InternVacationProvisionCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
NoBondVacationProvisionCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
CLTVacationOneThirdProvisionCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
NoBondVacationOneThirdProvisionCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
VacationINSSProvisionCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
VacationFGTSProvisionCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
MedicalAssistanceCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
MedicalAssistanceForVacanciesCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
DentalAssistanceCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
DentalAssistanceForVacanciesCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
PrivatePensionCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
PrivatePensionForVacanciesCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
LifeInsuranceCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
LifeInsuranceForVacanciesCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
TransportationVoucherCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
TransportationVoucherForVacanciesCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
MealVoucherCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
MealVoucherForVacanciesCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
HomeOfficeCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
VacationCurveBudgetPremiseDescription (valor implicito na sequencia C#),
TurnoverBudgetPremiseDescription (valor implicito na sequencia C#),
TransportVoucherCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
TransportVoucherForVacanciesCalculationBudgetPremiseDescription (valor implicito na sequencia C#),
UnionAjustmentCalculationBudgetPremiseName (valor implicito na sequencia C#),
MeritBaseSalaryBudgetPremiseName (valor implicito na sequencia C#),
PromotionBaseSalaryBudgetPremiseName (valor implicito na sequencia C#),
GradingBaseSalaryBudgetPremiseName (valor implicito na sequencia C#),
TransferWithSalaryIncreaseBudgetPremiseName (valor implicito na sequencia C#),
GetCurrentCLTBaseSalaryBudgetPremiseName (valor implicito na sequencia C#),
GetCurrentInternBaseSalaryBudgetPremiseName (valor implicito na sequencia C#),
GetCurrentNoBondBaseSalaryBudgetPremiseName (valor implicito na sequencia C#),
PayrollINSSCalculationBudgetPremiseName (valor implicito na sequencia C#),
PayrollFGTSCalculationBudgetPremiseName (valor implicito na sequencia C#),
CLTThirteenthProvisionCalculationBudgetPremiseName (valor implicito na sequencia C#),
NoBondThirteenthProvisionCalculationBudgetPremiseName (valor implicito na sequencia C#),
ThirteenthINSSProvisionCalculationBudgetPremiseName (valor implicito na sequencia C#),
ThirteenthFGTSProvisionCalculationBudgetPremiseName (valor implicito na sequencia C#),
CLTVacationProvisionCalculationBudgetPremiseName (valor implicito na sequencia C#),
NoBondVacationProvisionCalculationBudgetPremiseName (valor implicito na sequencia C#),
VacationINSSProvisionCalculationBudgetPremiseName (valor implicito na sequencia C#),
VacationFGTSProvisionCalculationBudgetPremiseName (valor implicito na sequencia C#),
InternVacationProvisionCalculationBudgetPremiseName (valor implicito na sequencia C#),
CLTVacationOneThirdProvisionCalculationBudgetPremiseName (valor implicito na sequencia C#),
NoBondVacationOneThirdProvisionCalculationBudgetPremiseName (valor implicito na sequencia C#),
MedicalAssistanceCalculationBudgetPremiseName (valor implicito na sequencia C#),
DentalAssistanceCalculationBudgetPremiseName (valor implicito na sequencia C#),
MealVoucherCalculationBudgetPremiseName (valor implicito na sequencia C#),
LifeInsuranceCalculationBudgetPremiseName (valor implicito na sequencia C#),
PrivatePensionCalculationBudgetPremiseName (valor implicito na sequencia C#),
MedicalAssistanceForVacanciesCalculationBudgetPremiseName (valor implicito na sequencia C#),
DentalAssistanceForVacanciesCalculationBudgetPremiseName (valor implicito na sequencia C#),
PrivatePensionForVacanciesCalculationBudgetPremiseName (valor implicito na sequencia C#),
LifeInsuranceForVacanciesCalculationBudgetPremiseName (valor implicito na sequencia C#),
TransportVoucherCalculationBudgetPremiseName (valor implicito na sequencia C#),
TransportVoucherForVacanciesCalculationBudgetPremiseName (valor implicito na sequencia C#),
MealVoucherForVacanciesCalculationBudgetPremiseName (valor implicito na sequencia C#),
HomeOfficeCalculationBudgetPremiseName (valor implicito na sequencia C#),
VacationCurveBudgetPremiseName (valor implicito na sequencia C#),
TurnoverBudgetPremiseName (valor implicito na sequencia C#),
GetDateStartCycleBusinessFunctionName (valor implicito na sequencia C#),
GetDateStartCycleBusinessFunctionDescription (valor implicito na sequencia C#),
GetDependentsBusinessFunctionName (valor implicito na sequencia C#),
GetDependentsBusinessFunctionDescription (valor implicito na sequencia C#),
GetEmployeeBusinessFunctionName (valor implicito na sequencia C#),
GetEmployeeBusinessFunctionDescription (valor implicito na sequencia C#),
GetEmployeeSyndicateBusinessFunctionName (valor implicito na sequencia C#),
GetEmployeeSyndicateBusinessFunctionDescription (valor implicito na sequencia C#),
GetEmployeeAllocationTableValueCALCFGTSBusinessFunctionName (valor implicito na sequencia C#),
GetEmployeeAllocationTableValueCALCFGTSBusinessFunctionDescription (valor implicito na sequencia C#),
GetEmployeeAllocationTableValueCALCINSSBusinessFunctionName (valor implicito na sequencia C#),
GetEmployeeAllocationTableValueCALCINSSBusinessFunctionDescription (valor implicito na sequencia C#),
GetEmployeeAllocationTableValueINSSONERABusinessFunctionName (valor implicito na sequencia C#),
GetEmployeeAllocationTableValueINSSONERABusinessFunctionDescription (valor implicito na sequencia C#),
GetProportionalityForDaysWorkedBusinessFunctionName (valor implicito na sequencia C#),
GetProportionalityForDaysWorkedBusinessFunctionDescription (valor implicito na sequencia C#),
GetAllocationBusinessFunctionName (valor implicito na sequencia C#),
GetAllocationBusinessFunctionDescription (valor implicito na sequencia C#),
GroupNameBudgetPremise (valor implicito na sequencia C#),
GroupDescriptionBudgetPremise (valor implicito na sequencia C#),
BudgetPremiseGroupNotFoundBudgetPremiseName (valor implicito na sequencia C#),
BudgetPremiseGroupNameAlreadyExists (valor implicito na sequencia C#),
PackageBudgetCycleIdIsNull (valor implicito na sequencia C#),
PackageNotFoundForCycle (valor implicito na sequencia C#),
HeadcountReferenceDateDiffersFromReferenceBaseCompositions (valor implicito na sequencia C#),
ReferenceBaseMissingComposition (valor implicito na sequencia C#),
JobsCutOffDateDateInvalid (valor implicito na sequencia C#),
SimulationPlanningIsNotReleased (valor implicito na sequencia C#),
CostCenterGroupAlreadyInProcess (valor implicito na sequencia C#),
SimulationManagementNotFoundForInputCopy (valor implicito na sequencia C#),
BudgetCycleTypeMustBeBudgetOrForecast (valor implicito na sequencia C#),
BudgetCycleStatusMustBeCurrent (valor implicito na sequencia C#),
CostCenterTransferCannotStart (valor implicito na sequencia C#),
CostCenterTransferEnsembleCannotBeCreated (valor implicito na sequencia C#),
CostCenterAlreadyTrasnfering (valor implicito na sequencia C#),
CostCenterTransferProcessingCannotBeDeleted (valor implicito na sequencia C#),
CostCenterTransferEnsembleNotFound (valor implicito na sequencia C#),
CostCenterTransferNotFound (valor implicito na sequencia C#),
CostCenterTranferProcessingCannotBeEdited (valor implicito na sequencia C#),
CostCenterGroupDestinationCannotBeInOrigin (valor implicito na sequencia C#),
OriginDestinationCombinationAlreadyExists (valor implicito na sequencia C#),
CostCenterTransferDoneCannotBeDeleted (valor implicito na sequencia C#),
CostCenterGroupOriginMustBeProvided (valor implicito na sequencia C#),
CostCenterTransferIdMustBeProvided (valor implicito na sequencia C#),
ChangePositionSalaryDateMustBeLessThanDismissalDate (valor implicito na sequencia C#),
VacationMonthMustBeLessThanDismissalDate (valor implicito na sequencia C#),
CollaboratorMovementsAfterDismissalDate (valor implicito na sequencia C#),
DismissalGlobalParameterNotConfigured (valor implicito na sequencia C#),
HaventPermissionForApproval (valor implicito na sequencia C#),
CostCenterTransferEnsembleProcessingOrDoneCannobBeEdited (valor implicito na sequencia C#),
NoInputsSelectedForCopy (valor implicito na sequencia C#),
ManagerInputsCopyNotAllowedForBudgetCycle (valor implicito na sequencia C#),
ManagerInputsCopyNotAllowedForForecastCycle (valor implicito na sequencia C#),
AccountingLotAreBeingSynchronized (valor implicito na sequencia C#),
TransferOrLoanNotFound (valor implicito na sequencia C#),
ChangePositionSalaryNotFound (valor implicito na sequencia C#),
ChangePositionSalaryAlreadyExistsForMonth (valor implicito na sequencia C#),
ChangePositionSalaryLimitReached (valor implicito na sequencia C#),
DateDoesNotBelongToBudgetCyclePeriod (valor implicito na sequencia C#),
LoanIntersectionDetected (valor implicito na sequencia C#),
TransferredOrLoanedCollaboratorCanNotBeTransferredOrLoaned (valor implicito na sequencia C#),
LoanStartDateMustBeFirstDayOfMonth (valor implicito na sequencia C#),
LoanEndDateMustBeLastDayOfMonth (valor implicito na sequencia C#),
OnlyOneTransferAllowed (valor implicito na sequencia C#),
StructureAdjustmentIsOutOfDateRange (valor implicito na sequencia C#),
ThereAreNoCollaboratorsInStructureAdjustmentComposition (valor implicito na sequencia C#),
ThereAreCollaboratorsAlreadyInAnotherStructureAdjustment (valor implicito na sequencia C#),
BudgetCycleRealizedNotFound (valor implicito na sequencia C#),
AccountingLotProcessingNotFound (valor implicito na sequencia C#),
CompanyGroupForEmployerNotFound (valor implicito na sequencia C#),
Turnover (valor implicito na sequencia C#),
VacationCurve (valor implicito na sequencia C#),
Overtime (valor implicito na sequencia C#),
Dismissals (valor implicito na sequencia C#),
CycleRequiresImportOrConsolidationForRelease (valor implicito na sequencia C#),
CycleRequiresImportOrConsolidationForCurrent (valor implicito na sequencia C#),
CycleDuplicatedForPeriod (valor implicito na sequencia C#),
ReturnToConstructionNotAllowed (valor implicito na sequencia C#),
ReturnToConstructionRequiresUnrelease (valor implicito na sequencia C#),
CycleHasDataCannotReturnToConstruction (valor implicito na sequencia C#),
PackageWithoutLedgerAccounts (valor implicito na sequencia C#),
TableIndexNameNationalMinimumWage (valor implicito na sequencia C#),
TableIndexNameHazardPay (valor implicito na sequencia C#),
BenefitPlanSupplierNameHealthHazard (valor implicito na sequencia C#),
BenefitPlanNameMinimumHazardLevel (valor implicito na sequencia C#),
BenefitPlanNameMediumHazardLevel (valor implicito na sequencia C#),
BenefitPlanNameMaximumHazardLevel (valor implicito na sequencia C#),
MinimumWagePurposeTableDescription (valor implicito na sequencia C#),
HazardPayPremiseName (valor implicito na sequencia C#),
HazardPayPremiseDescription (valor implicito na sequencia C#),
HasSimulationsWithThisPermission (valor implicito na sequencia C#),
HasSimulationsWithThisManagerName (valor implicito na sequencia C#),
SimulationPlaninsIsProcessing (valor implicito na sequencia C#),
SimulationManagementIsApprovedOrReproved (valor implicito na sequencia C#),
SimulationManagementIsProcessing (valor implicito na sequencia C#),
AccountingItemEmployerOrValueClassEmployerDoesNotMatchCostCenterEmployer (valor implicito na sequencia C#),
BenefitPlanSupplierNameDanger (valor implicito na sequencia C#),
BenefitPlanNameDanger30 (valor implicito na sequencia C#),
DangerPayPurposeTableDescription (valor implicito na sequencia C#),
TableIndexNameDangerPay (valor implicito na sequencia C#),
DangerPayPremiseName (valor implicito na sequencia C#),
DangerPayPremiseDescription (valor implicito na sequencia C#),
ImportFileAlreadyReplaced (valor implicito na sequencia C#),
ErrorCreatingGlobalParameters (valor implicito na sequencia C#),
BenefitPlanSupplierNameGratificationBonus (valor implicito na sequencia C#),
BenefitPlanSupplierNameGratificationBonus40 (valor implicito na sequencia C#),
GratificationBonusPurposeTableDescription (valor implicito na sequencia C#),
GratificationBonusPremiseName (valor implicito na sequencia C#),
TableIndexNameGratificationBonus (valor implicito na sequencia C#),
UnableDeletePremiseWithBridgeEnabled (valor implicito na sequencia C#),
ErrorLoadEnvironmentServerConfiguration (valor implicito na sequencia C#),
SimulationPlanningErrorCalculationDuplicateFormula (valor implicito na sequencia C#),
PremiseGruopErrorRegistrationDuplicateFormula (valor implicito na sequencia C#),
SimulationsWithNonDraftStatusFound (valor implicito na sequencia C#),
ForecastPackageCannotRemoveExistingAccounts (valor implicito na sequencia C#),
ForecastPackageDeletionNotAllowed (valor implicito na sequencia C#),
CostCenterSalaryActionName (valor implicito na sequencia C#),
CostCenterSalaryActionDescription (valor implicito na sequencia C#),
TransferOrLoanBudgetPremiseName (valor implicito na sequencia C#),
TransferOrLoanBudgetPremiseDescription (valor implicito na sequencia C#),
ProjectedJobsBudgetPremiseName (valor implicito na sequencia C#),
ProjectedJobsBudgetPremiseDescription (valor implicito na sequencia C#),
TerminationsBudgetPremiseName (valor implicito na sequencia C#),
TerminationsBudgetPremiseDescription (valor implicito na sequencia C#),
NoVacanciesWereFoundIntegration (valor implicito na sequencia C#),
RequestDataLoadEntitiesRequired (valor implicito na sequencia C#),
RequestDataLoadInvalidEntity (valor implicito na sequencia C#),
RequestDataLoadNotPublished (valor implicito na sequencia C#),
RequestDataLoadEntityBlocked (valor implicito na sequencia C#),
RequestDataLoadExclusiveRunning (valor implicito na sequencia C#),
RequestDataLoadGroupConfirmationWithoutGroup (valor implicito na sequencia C#),
DataLoadErrorCodeUnknown (valor implicito na sequencia C#),
DataLoadErrorCodeRequiredField (valor implicito na sequencia C#),
DataLoadErrorCodeForeignKeyMissing (valor implicito na sequencia C#),
DataLoadErrorCodeBusinessRule (valor implicito na sequencia C#),
DataLoadErrorCodeDuplicateKey (valor implicito na sequencia C#),
DataLoadErrorDescriptionRequiredField (valor implicito na sequencia C#),
DataLoadErrorDescriptionForeignKeyMissing (valor implicito na sequencia C#),
DataLoadErrorDescriptionBusinessRule (valor implicito na sequencia C#),
DataLoadErrorDescriptionDuplicateKey (valor implicito na sequencia C#),
DataLoadErrorDescriptionUnknown (valor implicito na sequencia C#),
DataLoadErrorActionRequiredField (valor implicito na sequencia C#),
DataLoadErrorActionForeignKeyMissing (valor implicito na sequencia C#),
DataLoadErrorActionBusinessRule (valor implicito na sequencia C#),
DataLoadErrorActionDuplicateKey (valor implicito na sequencia C#),
DataLoadErrorActionUnknown (valor implicito na sequencia C#),
PessoaImplantadoraProvisioningForbidden (valor implicito na sequencia C#),
PessoaImplantadoraAccessDenied (valor implicito na sequencia C#),
PessoaImplantadoraProvisioningSuccess (valor implicito na sequencia C#),
UserScreenFilterScreenKeyInvalid (valor implicito na sequencia C#),
UserScreenFilterPayloadRequired (valor implicito na sequencia C#),
IntegratedJobCannotBeEdited (valor implicito na sequencia C#),
InconsistentAccountingLotCounters (valor implicito na sequencia C#),
NotHavePremiseTypeTurnover (valor implicito na sequencia C#),
NotHavePremiseTypeVacationCurve (valor implicito na sequencia C#)
```

## LocalizationMessagesEnum

Fonte: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.CrossCutting/Localization/LocalizationMessagesEnum.cs:3`.

```csharp
RequiredFieldMissing (valor implicito na sequencia C#)
```

## LocalizationMessagesEnum

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.CrossCutting/Localization/LocalizationMessagesEnum.cs:3`.

```csharp
RequiredFieldMissing (valor implicito na sequencia C#),
ContextNotFound (valor implicito na sequencia C#),
ContextParameterNotFound (valor implicito na sequencia C#),
NewSalaryParameterNotFound (valor implicito na sequencia C#),
RequiredParameter (valor implicito na sequencia C#),
SimulationAlreadyProcessing (valor implicito na sequencia C#),
CompositionAccountsVacationCurveNotFound (valor implicito na sequencia C#),
BudgetAllocationVacationCurveNotFound (valor implicito na sequencia C#),
UnableCalculateVacationCurveGlobalParameter (valor implicito na sequencia C#),
UnableCalculateTurnoverGlobalParameter (valor implicito na sequencia C#),
BudgetAllocationTurnoverNotFound (valor implicito na sequencia C#),
UnableCalculateTurnoverRealizedNotFound (valor implicito na sequencia C#),
UnableCalculateOverTimeGlobalParameterNotFound (valor implicito na sequencia C#),
UnableCalculateVacationCurveReferenceBaseNotFound (valor implicito na sequencia C#),
ErrorsOccurredSendingMessagesFormulator (valor implicito na sequencia C#),
LedgerAccountGroupCompositionNotFound (valor implicito na sequencia C#),
LedgerAccountNotFoundForGroupEmployer (valor implicito na sequencia C#),
LedgerAccountNotFoundForGroup (valor implicito na sequencia C#),
ErrorsOccurredSendingMessagesPubSub (valor implicito na sequencia C#),
ThereWasCrashDuringCalculationTryAgainLater (valor implicito na sequencia C#),
ThereWasCrashDuringCalculation (valor implicito na sequencia C#),
FormulatorCalculationHasErrors (valor implicito na sequencia C#),
VacationCurve (valor implicito na sequencia C#),
Error500Message (valor implicito na sequencia C#),
RequestWasNotConsidered (valor implicito na sequencia C#),
UnableFindAllocationsForCalculationReviewRegistrations (valor implicito na sequencia C#),
EmployeeIgnoredTransferOrLoan (valor implicito na sequencia C#),
UnsynchronizedPremiseGroup (valor implicito na sequencia C#),
Dismissal (valor implicito na sequencia C#),
EmployeeIgnoredDismissed (valor implicito na sequencia C#),
EmployeeIgnoredDismissedPreviousMonth (valor implicito na sequencia C#),
NoCollaboratorsWereFound (valor implicito na sequencia C#),
ThereWasErrorDuringDynamicSubscriptionCreatorTryAgainLater (valor implicito na sequencia C#),
DetailedError (valor implicito na sequencia C#)
```

## LocalizationMessagesEnum

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-product/PeopleBudget.Worker.Product.CrossCutting/Localization/LocalizationMessagesEnum.cs:3`.

```csharp
RequiredFieldMissing (valor implicito na sequencia C#),
EmployerDoesNotExist (valor implicito na sequencia C#),
EstablishmentDoesNotExist (valor implicito na sequencia C#),
LedgerAccountDoesNotExist (valor implicito na sequencia C#),
CostCenterDoesNotExist (valor implicito na sequencia C#),
AccountingItemDoesNotExist (valor implicito na sequencia C#),
AccountingClassDoesNotExist (valor implicito na sequencia C#),
EmployeeDoesNotExist (valor implicito na sequencia C#),
FileLayoutIsNotValid (valor implicito na sequencia C#),
FileLayoutColumnYearMonthIsNotValid (valor implicito na sequencia C#),
FileColumnYearMonthIsNotValidForBudgetCycle (valor implicito na sequencia C#),
ImportNotFoundCanceledOrInvalidFileId (valor implicito na sequencia C#),
ImportIdentificationNotFoundCanceledOrInvalidFileId (valor implicito na sequencia C#),
ImportExceedMaximumNumberErrors (valor implicito na sequencia C#),
ImportExceedMaximumNumberErrorsSimple (valor implicito na sequencia C#),
TotalColumnsIsLessThenMinimumOrDiffersFromFile (valor implicito na sequencia C#),
InvalidFormatValueForRowColumn (valor implicito na sequencia C#),
AccountinLotProcessingNotFound (valor implicito na sequencia C#),
BudgetCycleRealizedNotFound (valor implicito na sequencia C#),
AccountingEntryDetailNotFound (valor implicito na sequencia C#),
DependentDoesNotExist (valor implicito na sequencia C#),
PurposeTableDoesNotExist (valor implicito na sequencia C#),
BenefitPlanDoesNotExist (valor implicito na sequencia C#),
DepartmentDoesNotExist (valor implicito na sequencia C#),
CostCenterNotFoundForEmployee (valor implicito na sequencia C#),
Error500Message (valor implicito na sequencia C#),
InvalidFileMissingColumns (valor implicito na sequencia C#),
InvalidFileExcessColumns (valor implicito na sequencia C#),
InvalidFileEmptyColumns (valor implicito na sequencia C#),
InvalidFileEmptyYearMonth (valor implicito na sequencia C#),
InvalidFileMissingYearMonthColumns (valor implicito na sequencia C#),
LineImportFailed (valor implicito na sequencia C#),
FileHeaderError (valor implicito na sequencia C#),
ValueNotAllowerForYearMonthColumnBeforeJobExpectedDate (valor implicito na sequencia C#),
NotAllowedForEmployeeAndJob (valor implicito na sequencia C#),
NotAllowedTransferDateOutBeforeTransferDateEntered (valor implicito na sequencia C#),
NotAllowedForJobToFillEmployeeDates (valor implicito na sequencia C#),
ValueNotAllowerForYearMonthColumnAfterDimissalDate (valor implicito na sequencia C#),
ValueNotAllowerForYearMonthColumnAfterTransferDateOut (valor implicito na sequencia C#),
ValueNotAllowerForYearMonthColumnBeforeTransferDateEntered (valor implicito na sequencia C#),
InvalidColumnForSalaryMass (valor implicito na sequencia C#),
NoAllocationsWereFoundComposition (valor implicito na sequencia C#),
NoAllocationsWereFoundFilter (valor implicito na sequencia C#),
SimulationPlanningNotFound (valor implicito na sequencia C#),
SimulationPlanningAlreadyReleased (valor implicito na sequencia C#),
SimulationPlanningNotReadyForRelease (valor implicito na sequencia C#),
CompanyGroupNotFound (valor implicito na sequencia C#),
BudgetCycleNotFound (valor implicito na sequencia C#),
ThereWasCrashDuringCalculation (valor implicito na sequencia C#),
CostCenterGroupMasterLevelAlreadyExists (valor implicito na sequencia C#),
DuplicateMasterRecordsOnImportCostCenterGroup (valor implicito na sequencia C#),
DuplicateMasterRecordsOnFileImportCostCenterGroup (valor implicito na sequencia C#),
CostCenterNotFoundOnImportCostCenterGroup (valor implicito na sequencia C#),
CostCenterExistsInAnotherGroupOnImportCostCenterGroup (valor implicito na sequencia C#),
CostCenterExistsInAnotherGroupOnFileImportCostCenterGroup (valor implicito na sequencia C#),
EstablishmentRegistrationNumberNotInformedOnImportCostCenterGroup (valor implicito na sequencia C#),
ApproverEmployeeRegistrationNumberNotInformedOnImportCostCenterGroup (valor implicito na sequencia C#),
EstablishmentNotFoundByRegistrationNumberOnImportCostCenterGroup (valor implicito na sequencia C#),
EstablishmentNotInCompanyGroupOnImportCostCenterGroup (valor implicito na sequencia C#),
ApproverEmployeeNotFoundByRegistrationNumberAndEstablishmentIdOnImportCostCenterGroup (valor implicito na sequencia C#),
ApproverEmployeeIsDismissedOnImportCostCenterGroup (valor implicito na sequencia C#),
FileDoesntContainsPrincipal (valor implicito na sequencia C#),
FileContainsPrincipal (valor implicito na sequencia C#),
RequiredFieldMissingOnImportCostCenterGroup (valor implicito na sequencia C#),
PersonApproverNotFound (valor implicito na sequencia C#),
CostCenterDuplicatedInLevelGroupOnFileImportCostCenterGroup (valor implicito na sequencia C#),
CostCenterGroupDestinationDoesNotExist (valor implicito na sequencia C#),
CostCenterGroupDestinationIsTheSameAsOrigin (valor implicito na sequencia C#),
ThereWasCrashDuringProcessing (valor implicito na sequencia C#),
NoJobInputsFoundForCopyInCurrentBudgetCyclePeriod (valor implicito na sequencia C#),
NoCollaboratorInputsFoundForCopyInCurrentBudgetCyclePeriod (valor implicito na sequencia C#),
NoSalaryActionInputsFoundForCopyInCurrentBudgetCyclePeriod (valor implicito na sequencia C#),
NoTurnoverCurveInputsFoundForCopyInCurrentBudgetCyclePeriod (valor implicito na sequencia C#),
SimulationManagementCopyInputsProcessingStarted (valor implicito na sequencia C#),
SimulationManagementCopyInputsProcessingCompleted (valor implicito na sequencia C#),
SimulationManagementCopyInputsProcessingFailed (valor implicito na sequencia C#),
BudgetCycleNotFoundForTargetSimulation (valor implicito na sequencia C#),
ErrorCopyingTurnoverCurve (valor implicito na sequencia C#),
NoOvertimeInputsFoundForCopyInCurrentBudgetCyclePeriod (valor implicito na sequencia C#),
NoVacationCurveInputsFoundForCopyInCurrentBudgetCyclePeriod (valor implicito na sequencia C#),
FileLayoutDoesNotMatchWithGlobalParameters (valor implicito na sequencia C#),
InvalidFileColumnDifferentFromExpectedOne (valor implicito na sequencia C#),
OnlyOneAssociationFieldAllowed (valor implicito na sequencia C#),
InvalidBenefitPlanType (valor implicito na sequencia C#),
InvalidYearMonthFormat (valor implicito na sequencia C#),
EndPeriodMustBeGreaterOrEqualStartPeriod (valor implicito na sequencia C#),
InvalidCNPJFormat (valor implicito na sequencia C#),
InvalidCPFFormat (valor implicito na sequencia C#),
CNPJMustContainOnlyDigits (valor implicito na sequencia C#),
CPFMustContainOnlyDigits (valor implicito na sequencia C#),
SyndicateNotFoundByCNPJ (valor implicito na sequencia C#),
AdditionalDoesNotExist (valor implicito na sequencia C#),
ScenarioConsolidatedExportFileTitle (valor implicito na sequencia C#),
ScenarioConsolidatedSalaryMassTitle (valor implicito na sequencia C#),
ScenarioConsolidatedSalaryPeoplePackage (valor implicito na sequencia C#),
ScenarioConsolidatedSalaryBenefitPackage (valor implicito na sequencia C#),
ScenarioConsolidatedNotFoundElegibleFiles (valor implicito na sequencia C#),
ScenarioConsolidatedHasIncompleteQueues (valor implicito na sequencia C#),
ScenarioConsolidatedHasNotFiles (valor implicito na sequencia C#)
```

## LocalizationMessagesEnum

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker/PeopleBudget.Worker.CrossCutting/Localization/LocalizationMessagesEnum.cs:3`.

```csharp
RequiredFieldMissing (valor implicito na sequencia C#),
CPFCannotBeEmpty (valor implicito na sequencia C#),
SalaryCannotBeNegativeOrZero (valor implicito na sequencia C#),
CNPJCannotBeEmpty (valor implicito na sequencia C#),
CNPJNotFound (valor implicito na sequencia C#),
EmployeeNotFound (valor implicito na sequencia C#),
PayrollLoanNotFound (valor implicito na sequencia C#),
InstallmentNotFound (valor implicito na sequencia C#),
PersonNotFound (valor implicito na sequencia C#),
PersonNameCannotBeEmpty (valor implicito na sequencia C#),
PolicyParameterViolatedMaxInstallment (valor implicito na sequencia C#),
PolicyParameterViolatedMaxSalaryPercent (valor implicito na sequencia C#),
PolicyParameterViolatedMaxSimultaneousLoan (valor implicito na sequencia C#),
PolicyParameterViolatedMinimumMonthCompany (valor implicito na sequencia C#),
WithoutPolicyParameterViolated (valor implicito na sequencia C#),
LoanRequestAlreadyEvaluatedByHR (valor implicito na sequencia C#),
LoanRequestJustificationIsRequired (valor implicito na sequencia C#),
ContractNotFound (valor implicito na sequencia C#),
ContractNotFoundToRegistration (valor implicito na sequencia C#),
InstallmentNotFoundToRegistration (valor implicito na sequencia C#),
ThereIsAtLeastOneActiveContract (valor implicito na sequencia C#),
ThereIsAtLeastOneActiveLoanRequest (valor implicito na sequencia C#),
PayrollloanActiveAndUserActive (valor implicito na sequencia C#),
PayrollloanActiveButUserInactive (valor implicito na sequencia C#),
PayrollloanCompanyInactive (valor implicito na sequencia C#),
PartnerCommunicatecError (valor implicito na sequencia C#),
PartnerNotFound (valor implicito na sequencia C#),
PartnerNotAvailable (valor implicito na sequencia C#),
PartnerSimulationInactive (valor implicito na sequencia C#),
LoanRequestChangeStatusInvalid (valor implicito na sequencia C#),
LoanRequestDeleteStatusInvalid (valor implicito na sequencia C#),
IdentificationDocumentNotFound (valor implicito na sequencia C#),
LoanRequestNotFound (valor implicito na sequencia C#),
UnsentDocumentLoanRequest (valor implicito na sequencia C#),
ContractTermsNotSent (valor implicito na sequencia C#),
ContractTermsNotFound (valor implicito na sequencia C#),
NoTermsToSignWereFound (valor implicito na sequencia C#),
EmailNotFound (valor implicito na sequencia C#),
EmailAuthorizationNotFound (valor implicito na sequencia C#),
TenantInformationNotFound (valor implicito na sequencia C#),
CompanyNotFound (valor implicito na sequencia C#),
HasNoAccessToCNPJ (valor implicito na sequencia C#),
RegistrationNotFoundForCNPJAndCPF (valor implicito na sequencia C#),
ProcessCannotBeExecutedBecauseAlreadyHasContractsOrInstallmentsInserted (valor implicito na sequencia C#),
ContractSuccessfullyCreated (valor implicito na sequencia C#),
InstallmentSuccessfullyCreated (valor implicito na sequencia C#),
AutomaticApprovalWhenHaveNoActivePolicy (valor implicito na sequencia C#),
PolicyParametersViolated (valor implicito na sequencia C#),
TenantNotFound (valor implicito na sequencia C#),
ProvisioningEmailCannotSent (valor implicito na sequencia C#),
AddressNotFound (valor implicito na sequencia C#),
CompanyWithoutPartner (valor implicito na sequencia C#),
LoanRequestDoesNotAcceptNewTerms (valor implicito na sequencia C#),
InstallmentNotFoundToPeriod (valor implicito na sequencia C#),
InconsistencyCNPJ (valor implicito na sequencia C#),
LoanRequestDocumentNotFound (valor implicito na sequencia C#),
IncompleteRegistrationDataForLoanRequest (valor implicito na sequencia C#),
MotherName (valor implicito na sequencia C#),
MaritalStatus (valor implicito na sequencia C#),
BirthDate (valor implicito na sequencia C#),
Email (valor implicito na sequencia C#),
Phone (valor implicito na sequencia C#),
RG (valor implicito na sequencia C#),
PropertySeparator (valor implicito na sequencia C#),
LoanRequestChangeStatusToApprovedInvalid (valor implicito na sequencia C#),
LoanRequestChangeStatusToRejectedInvalid (valor implicito na sequencia C#),
IssueDate (valor implicito na sequencia C#),
Issuer (valor implicito na sequencia C#),
IssueState (valor implicito na sequencia C#),
Number (valor implicito na sequencia C#),
EmployeePartnerNotFound (valor implicito na sequencia C#),
ContractDuplicated (valor implicito na sequencia C#),
RegistrationCanNotChange (valor implicito na sequencia C#),
InconsistencyContractCode (valor implicito na sequencia C#),
EmployeeTypeIntern (valor implicito na sequencia C#),
EmployeeTypeLearner (valor implicito na sequencia C#),
EmployeeTypeSelfEmployment (valor implicito na sequencia C#),
EmployeeContractTypeIntermittent (valor implicito na sequencia C#),
PolicyNotFoundToSimulation (valor implicito na sequencia C#),
StartTimeGreaterThanOrEqualEndTime (valor implicito na sequencia C#),
StepDateUpdatedGreaterThanOrEqualEndTime (valor implicito na sequencia C#),
AllStepFieldsAreMandatoryTogether (valor implicito na sequencia C#),
PolicyParametersExceptionNotFound (valor implicito na sequencia C#),
RegistrationNumberAlreadyExists (valor implicito na sequencia C#),
CodeAlreadyExistsForTheClass (valor implicito na sequencia C#),
EmployerDoesNotExist (valor implicito na sequencia C#),
HRPlatformRequestDataLoadNotSent (valor implicito na sequencia C#),
HRPlatformBusinessErrorNotSent (valor implicito na sequencia C#),
HRPlatformRecoverNotSent (valor implicito na sequencia C#),
EstablishmentAlreadySameRegistrationNumber (valor implicito na sequencia C#),
LedgerAccountAlreadySameRegistrationNumber (valor implicito na sequencia C#),
CostCenterAlreadySameRegistrationCode (valor implicito na sequencia C#),
TributaryAllocationAlreadySameRegistrationCode (valor implicito na sequencia C#),
DepartmentAlreadySameRegistrationCode (valor implicito na sequencia C#),
FunctionAlreadySameRegistrationCode (valor implicito na sequencia C#),
SalaryRangeAlreadySameRegistrationCode (valor implicito na sequencia C#),
EmployeeAbsenceAlreadyExists (valor implicito na sequencia C#),
DependentAlreadySameRegistrationDocument (valor implicito na sequencia C#),
SyndicateAlreadySameRegistrationName (valor implicito na sequencia C#),
SyndicateNameIsNull (valor implicito na sequencia C#),
SyndicateTaxIdIsNull (valor implicito na sequencia C#),
ERPSourceIsNull (valor implicito na sequencia C#),
PayrollRubricAlreadySameCode (valor implicito na sequencia C#),
DocumentIsAlreadyRegistered (valor implicito na sequencia C#),
EmployeeAlreadySameRegistrationNumber (valor implicito na sequencia C#),
CompanyGroupIdNotFound (valor implicito na sequencia C#),
AccountingItemAlreadySameCodeCompanyGroup (valor implicito na sequencia C#),
AccountingValueClassAlreadySameCodeCompanyGroup (valor implicito na sequencia C#),
LeadershipAlreadySameEmployee (valor implicito na sequencia C#),
AccountingEntryNotFound (valor implicito na sequencia C#),
AccountingLotNotFound (valor implicito na sequencia C#),
AccountingLotCodeAlreadyExistsForAnotherEmployer (valor implicito na sequencia C#),
CodeAlreadyExistsForAnotherCarrierLevel (valor implicito na sequencia C#),
LedgerAccountGroupCompositionAlreadySameCombination (valor implicito na sequencia C#),
Error500Message (valor implicito na sequencia C#),
EmployeeCostCenterHistoryAlreadyExists (valor implicito na sequencia C#)
```

## ModuleEnum

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Utils/DataPrivacy/DataPrivacyEnums.cs:80`.

```csharp
Performance = 1,
Goals = 2,
General = 3
```

## PeopleBudgetEnvironmentType

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Infrastructure/Services/PeopleBudgetEnvironment/Enumerations/PeopleBudgetEnvironmentType.cs:3`.

```csharp
UNDEFINED (valor implicito na sequencia C#),
NORMAL (valor implicito na sequencia C#),
DEMO (valor implicito na sequencia C#),
HOMOLOG (valor implicito na sequencia C#)
```

## Permission

Fonte: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Migrations/Migrations_1_31_0.cs:59`.

```csharp
View (valor implicito na sequencia C#),
Export (valor implicito na sequencia C#)
```

## PremiseBridgeEventType

Fonte: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Migrations/Migrations_1_38_0.cs:217`.

```csharp
Balance = 1,
ProjectedJobs (valor implicito na sequencia C#),
Admissions (valor implicito na sequencia C#),
UnionAdjustment (valor implicito na sequencia C#),
MeritSalaryAction (valor implicito na sequencia C#),
PromotionSalaryAction (valor implicito na sequencia C#),
EntryTransfer (valor implicito na sequencia C#),
ExitTransfer (valor implicito na sequencia C#),
Dismissals (valor implicito na sequencia C#),
Absences (valor implicito na sequencia C#),
OverTime (valor implicito na sequencia C#),
GradingSalaryAction (valor implicito na sequencia C#),
TransferWithSalaryIncrease (valor implicito na sequencia C#),
CostCenterSalaryAction (valor implicito na sequencia C#),
ThirteenthAdjustmentProvisioning (valor implicito na sequencia C#),
VacationAdjustmentProvisioning (valor implicito na sequencia C#)
```

## PremiseBridgeEventType

Fonte: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Migrations/Migrations_1_42_0.cs:51`.

```csharp
TurnOver = 13
```

## PremiseBridgeEventType

Fonte: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Migrations/Migrations_1_44_0.cs:97`.

```csharp
Balance = 1,
ProjectedJobs (valor implicito na sequencia C#),
Admissions (valor implicito na sequencia C#),
UnionAdjustment (valor implicito na sequencia C#),
MeritSalaryAction (valor implicito na sequencia C#),
PromotionSalaryAction (valor implicito na sequencia C#),
EntryTransfer (valor implicito na sequencia C#),
ExitTransfer (valor implicito na sequencia C#),
Dismissals (valor implicito na sequencia C#),
Absences (valor implicito na sequencia C#),
OverTime (valor implicito na sequencia C#),
GradingSalaryAction (valor implicito na sequencia C#),
TransferWithSalaryIncrease (valor implicito na sequencia C#),
CostCenterSalaryAction (valor implicito na sequencia C#),
ThirteenthAdjustmentProvisioning (valor implicito na sequencia C#),
VacationAdjustmentProvisioning (valor implicito na sequencia C#)
```

## PremiseCalculationType

Fonte: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Migrations/Migrations_1_38_0.cs:205`.

```csharp
None (valor implicito na sequencia C#),
Formula (valor implicito na sequencia C#),
FormulaGroup (valor implicito na sequencia C#)
```

## PremiseCalculationType

Fonte: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Migrations/Migrations_1_43_0.cs:147`.

```csharp
None (valor implicito na sequencia C#),
Formula (valor implicito na sequencia C#),
FormulaGroup (valor implicito na sequencia C#)
```

## PremiseCalculationType

Fonte: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Migrations/Migrations_1_44_0.cs:85`.

```csharp
None (valor implicito na sequencia C#),
Formula (valor implicito na sequencia C#),
FormulaGroup (valor implicito na sequencia C#)
```

## PremiseFormat

Fonte: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Migrations/Migrations_1_38_0.cs:200`.

```csharp
Value = 1,
Percentage (valor implicito na sequencia C#)
```

## PremiseFormat

Fonte: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Migrations/Migrations_1_43_0.cs:141`.

```csharp
Value = 1,
Percentage (valor implicito na sequencia C#)
```

## PremiseFormat

Fonte: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Migrations/Migrations_1_44_0.cs:80`.

```csharp
Value = 1,
Percentage (valor implicito na sequencia C#)
```

## PremiseType

Fonte: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Migrations/Migrations_1_38_0.cs:211`.

```csharp
LedgetAccounting (valor implicito na sequencia C#),
VacationCurve (valor implicito na sequencia C#),
Turnover (valor implicito na sequencia C#)
```

## PremiseType

Fonte: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Migrations/Migrations_1_43_0.cs:154`.

```csharp
LedgetAccounting (valor implicito na sequencia C#),
VacationCurve (valor implicito na sequencia C#),
Turnover (valor implicito na sequencia C#)
```

## PremiseType

Fonte: `../hr-peoplebudget/hr-peoplebudget-migrations/PeopleBudget.Migrations.Application/Migrations/Migrations_1_44_0.cs:91`.

```csharp
LedgetAccounting (valor implicito na sequencia C#),
VacationCurve (valor implicito na sequencia C#),
Turnover (valor implicito na sequencia C#)
```

## ProductProcessEnum

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Domain/Enums/ProductProcessEnum.cs:9`.

```csharp
None = 0,
ScenarioSimulationCalculation = 1
```

## StorageBucketFolderEnum

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.SharedDomain/Services/GoogleCloudStorage/Enums/StorageBucketFolderEnum.cs:3`.

```csharp
Documents = 1,
Temporary = 2
```

## SubscriptionFormulatorEnum

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Infrastructure/Services/GooglePubSubFormulator/Enums/SubscriptionFormulatorEnum.cs:3`.

```csharp
Sample (valor implicito na sequencia C#),
CalculationResult (valor implicito na sequencia C#),
CalculationExecuteError (valor implicito na sequencia C#),
RoadmapSaveError (valor implicito na sequencia C#),
CalculationCreate (valor implicito na sequencia C#),
RoadmapResult (valor implicito na sequencia C#),
CalculationDynamicSubscriptionCreatorResult (valor implicito na sequencia C#)
```

## TopicEnum

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Infrastructure/Services/GooglePubSub/Enums/TopicEnum.cs:3`.

```csharp
BudgetCycleImport (valor implicito na sequencia C#),
BudgetCycleImportValidation (valor implicito na sequencia C#),
BudgetCycleImportImportation (valor implicito na sequencia C#),
DataPrivacyLogAudit (valor implicito na sequencia C#),
AccountingLotProcessing (valor implicito na sequencia C#),
AccountingLotProcessingEnty (valor implicito na sequencia C#),
AccountingLotProcessingEntryDetail (valor implicito na sequencia C#),
ReferenceBaseCalculation (valor implicito na sequencia C#),
ReferenceBaseCalculationMonth (valor implicito na sequencia C#),
ReferenceBaseCalculationMonthEmployee (valor implicito na sequencia C#),
ReferenceBaseCalculationCopy (valor implicito na sequencia C#),
ReferenceBaseCalculationCheckFinished (valor implicito na sequencia C#),
ScenarioSimulationCalculation (valor implicito na sequencia C#),
ScenarioSimulationCalculationExecute (valor implicito na sequencia C#),
ScenarioSimulationCalculationSave (valor implicito na sequencia C#),
ScenarioSimulationCalculationPercentages (valor implicito na sequencia C#),
ScenarioSimulationCalculationSendVacationCurvePercent (valor implicito na sequencia C#),
ScenarioSimulationCalculationVacationCurvePercent (valor implicito na sequencia C#),
ScenarioSimulationCalculationVacationCurve (valor implicito na sequencia C#),
ScenarioSimulationCalculationVacationCurveCheckFinishedMonth (valor implicito na sequencia C#),
ScenarioSimulationCalculationVacationCurveRetryLock (valor implicito na sequencia C#),
ScenarioSimulationCalculationVacationCurveSave (valor implicito na sequencia C#),
ScenarioSimulationCalculationSendTurnoverPercent (valor implicito na sequencia C#),
ScenarioSimulationCalculationTurnoverPercent (valor implicito na sequencia C#),
ScenarioSimulationCalculationTurnover (valor implicito na sequencia C#),
ScenarioSimulationCalculationTurnoverCheckFinishedMonth (valor implicito na sequencia C#),
ScenarioSimulationCalculationTurnoverRetryLock (valor implicito na sequencia C#),
ScenarioSimulationCalculationTurnoverSave (valor implicito na sequencia C#),
SimulationManagementCalculation (valor implicito na sequencia C#),
SimulationManagementCalculationCopy (valor implicito na sequencia C#),
SimulationManagementCalculationVacationCurve (valor implicito na sequencia C#),
SimulationManagementCalculationVacationCurveMonth (valor implicito na sequencia C#),
SimulationManagementCalculationVacationCurveSave (valor implicito na sequencia C#),
SimulationManagementCalculationTurnover (valor implicito na sequencia C#),
SimulationManagementCalculationTurnoverMonth (valor implicito na sequencia C#),
SimulationManagementCalculationTurnoverSave (valor implicito na sequencia C#),
SynchronizeFormulatorRoadMap (valor implicito na sequencia C#),
AccountingLotCanceling (valor implicito na sequencia C#),
SimulationManagementCalculationOverTime (valor implicito na sequencia C#),
EmployeeBenefitPlanImport (valor implicito na sequencia C#),
EmployeeBenefitPlanImportValidation (valor implicito na sequencia C#),
EmployeeBenefitPlanImportImportation (valor implicito na sequencia C#),
ScenarioSimulationCalculationJobVacancy (valor implicito na sequencia C#),
SimulationManagementCalculationJobVacancy (valor implicito na sequencia C#),
SimulationManagementCheckCanceled (valor implicito na sequencia C#),
ScenarioSimulationCalculationMonth (valor implicito na sequencia C#),
ScenarioSimulationCheckFinished (valor implicito na sequencia C#),
AccountingLotDeleted (valor implicito na sequencia C#),
SimulationPlanningNominalImport (valor implicito na sequencia C#),
SimulationPlanningNominalImportValidation (valor implicito na sequencia C#),
SimulationPlanningNominalImportImportation (valor implicito na sequencia C#),
SimulationPlanningNonNominalImport (valor implicito na sequencia C#),
SimulationPlanningNonNominalImportValidation (valor implicito na sequencia C#),
SimulationPlanningNonNominalImportImportation (valor implicito na sequencia C#),
SimulationPlanningRelease (valor implicito na sequencia C#),
SimulationPlanningReleaseExecute (valor implicito na sequencia C#),
SimulationPlanningReleaseCheckFinished (valor implicito na sequencia C#),
ScenarioSimulationCalculationRetryError (valor implicito na sequencia C#),
ScenarioSimulationCalculationRetryLock (valor implicito na sequencia C#),
ScenarioSimulationCalculationImportedValues (valor implicito na sequencia C#),
ScenarioSimulationCheckCanceled (valor implicito na sequencia C#),
AccessProfileUpdated (valor implicito na sequencia C#),
RacUserPermissionsSync (valor implicito na sequencia C#),
CheckingAccountControlsLocksCalculateBudget (valor implicito na sequencia C#),
CheckingAccountControlsLocksCalculateBudgetMonth (valor implicito na sequencia C#),
CheckingAccountControlsLocksCalculateBudgetMonthEmployee (valor implicito na sequencia C#),
CheckingAccountControlsLocksCalculateRealized (valor implicito na sequencia C#),
CheckingAccountControlsLocksCalculateRealizedMonth (valor implicito na sequencia C#),
CheckingAccountControlsLocksCalculateRealizedMonthEmployee (valor implicito na sequencia C#),
CheckingAccountControlsLocksCalculateRequest (valor implicito na sequencia C#),
CheckingAccountControlsLocksRequestResponse (valor implicito na sequencia C#),
CheckingAccountControlsLocksCalculateInitial (valor implicito na sequencia C#),
CheckingAccountControlsLocksCalculateProjectionApprovedRequests (valor implicito na sequencia C#),
CheckingAccountControlsLocksCalculateProjectionApprovedRequestsMonth (valor implicito na sequencia C#),
CheckingAccountControlsLocksCalculateChargeBackRequest (valor implicito na sequencia C#),
CheckingAccountControlsLocksApproveRequestIfNotApproved (valor implicito na sequencia C#),
CheckingAccountControlsLocksChargeBackAccountingLotCanceled (valor implicito na sequencia C#),
ScenariosConsolidationExport (valor implicito na sequencia C#),
BillingConsumption (valor implicito na sequencia C#),
ScenariosConsolidationExportProcessing (valor implicito na sequencia C#),
ScenariosConsolidationCopy (valor implicito na sequencia C#),
ScenariosConsolidationCopyProcessing (valor implicito na sequencia C#),
ReferenceBaseCalculationCheckCanceled (valor implicito na sequencia C#),
ExportQueue (valor implicito na sequencia C#),
ExportQueueProcessing (valor implicito na sequencia C#),
ScenarioCosolidationNotFound (valor implicito na sequencia C#),
ScenarioCosolidationExporProcessingIntegration (valor implicito na sequencia C#),
CostCenterGroupImport (valor implicito na sequencia C#),
CostCenterGroupImportValidation (valor implicito na sequencia C#),
CostCenterGroupImportImportation (valor implicito na sequencia C#),
CostCenterTransferEnsemble (valor implicito na sequencia C#),
CostCenterTransferExecution (valor implicito na sequencia C#),
SimulationManagementTransfer (valor implicito na sequencia C#),
SimulationManagementCopyInputs (valor implicito na sequencia C#),
SimulationManagementCopyTurnoverCurve (valor implicito na sequencia C#),
SimulationManagementCopyVacationCurve (valor implicito na sequencia C#),
SimulationManagementCopyOvertime (valor implicito na sequencia C#),
SimulationManagementCopyJob (valor implicito na sequencia C#),
SimulationManagementCopyCollaborator (valor implicito na sequencia C#),
SimulationManagementCopySalaryAction (valor implicito na sequencia C#),
ExportQueueConsolidated (valor implicito na sequencia C#),
TenantPrepare (valor implicito na sequencia C#),
TenantPrepareResponse (valor implicito na sequencia C#),
TenantPrepareMigrations (valor implicito na sequencia C#),
ScenarioSimulationCalculationBridge (valor implicito na sequencia C#),
ScenarioSimulationCalculationConciliation (valor implicito na sequencia C#),
BudgetCycleImportCancel (valor implicito na sequencia C#),
RequestDataLoad (valor implicito na sequencia C#)
```

## TopicFormulatorEnum

Fonte: `../hr-peoplebudget/hr-peoplebudget-worker-formulator/PeopleBudget.Worker.Formulator.Infrastructure/Services/GooglePubSubFormulator/Enums/TopicFormulatorEnum.cs:3`.

```csharp
Sample (valor implicito na sequencia C#),
FunctionClientSave (valor implicito na sequencia C#),
CalculationExecute (valor implicito na sequencia C#),
RoadmapSave (valor implicito na sequencia C#),
FormulaSave (valor implicito na sequencia C#),
CalculationCancel (valor implicito na sequencia C#),
CalculationDynamicSubscriptionCreator (valor implicito na sequencia C#),
CalculationExecutionFinished (valor implicito na sequencia C#)
```

## TypeEnum

Fonte: `../hr-peoplebudget/hr-peoplebudget-library/src/HR.PeopleBudget.Library.Utils/DataPrivacy/DataPrivacyEnums.cs:87`.

```csharp
Normal = 1,
Personal = 2,
Sensible = 3
```
