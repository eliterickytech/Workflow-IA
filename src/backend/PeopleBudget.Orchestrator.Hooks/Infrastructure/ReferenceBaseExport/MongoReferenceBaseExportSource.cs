using System.Globalization;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools.ReferenceBaseExport;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.ReferenceBaseExport;

/// <summary>
/// Leitura do banco do produto com as mesmas consultas do worker-product
/// (<c>BudgetAllocationReadOnlyRepository</c>, <c>BudgetCycleToDashboardRepository</c>,
/// <c>PermissionDataAccessDTOExtensions</c>, <c>CostCenterGroupRepository</c>). So le: nenhum
/// metodo grava. Guids em representacao CSharpLegacy (binario subtype 3), como no produto.
/// </summary>
public sealed class MongoReferenceBaseExportSource(IMongoDatabase database) : IReferenceBaseExportSource
{
  private const int ReferenceCycleType = 5;
  private const int PlanningSimulationCycleType = 6;
  private const int SimulationManagementCycleType = 7;
  private const int RealizedCycleType = 3;
  private const int ClosedSituation = 6;
  private const int CurrentStatus = 2;

  private IMongoCollection<BsonDocument> Collection(string name) => database.GetCollection<BsonDocument>(name);

  private IMongoCollection<BsonDocument> Allocations
    => Collection("BudgetAllocation").WithReadPreference(ReadPreference.SecondaryPreferred);

  /// <inheritdoc />
  public ExportQueueTemplate? GetExportQueue(Guid id)
  {
    var doc = FindById("ExportQueue", id);
    if (doc is null)
      return null;

    var filterDoc = doc.GetValue("Filter", BsonNull.Value) as BsonDocument ?? new BsonDocument();
    var filter = new ExportFilter
    {
      StartDate = ReadYearMonth(filterDoc.GetValue("StartDate", BsonNull.Value)),
      EndDate = ReadYearMonth(filterDoc.GetValue("EndDate", BsonNull.Value)),
      CompanyGroupId = ReadGuid(filterDoc.GetValue("CompanyGroupId", BsonNull.Value)),
      EmployerIds = ReadGuids(filterDoc, "EmployerIds"),
      EstablishmentIds = ReadGuids(filterDoc, "EstablishmentIds"),
      DepartmentIds = ReadGuids(filterDoc, "DepartmentIds"),
      CostCenterGroupIds = ReadGuids(filterDoc, "CostCenterGroupIds"),
      CostCenterIds = ReadGuids(filterDoc, "CostCenterIds"),
      AccountItemIds = ReadGuids(filterDoc, "AccountItemIds"),
      ValueClassIds = ReadGuids(filterDoc, "ValueClassIds"),
      PackageIds = ReadGuids(filterDoc, "PackageIds"),
      LedgerAccountIds = ReadGuids(filterDoc, "LedgerAccountIds"),
      BudgetAllocationSituation = ReadInts(filterDoc, "BudgetAllocationSituation"),
      BudgetAllocationType = ReadInts(filterDoc, "BudgetAllocationType"),
    };

    return new ExportQueueTemplate(
      id,
      ReadGuid(doc.GetValue("BudgetCycleId", BsonNull.Value)),
      ReadGuid(doc.GetValue("PermissionDataAccessId", BsonNull.Value)),
      ReadGuid(doc.GetValue("ReferenceBaseId", BsonNull.Value)),
      ReadString(doc.GetValue("UserName", BsonNull.Value)),
      ReadString(doc.GetValue("Name", BsonNull.Value)),
      filter);
  }

  /// <inheritdoc />
  public BudgetCycleInfo? GetBudgetCycle(Guid id)
  {
    var doc = FindById("BudgetCycle", id);
    if (doc is null)
      return null;
    return new BudgetCycleInfo(
      id,
      ReadInt(doc.GetValue("Type", BsonNull.Value)),
      ReadDate(doc.GetValue("StartDate", BsonNull.Value)) ?? DateTime.MinValue,
      ReadDate(doc.GetValue("EndDate", BsonNull.Value)) ?? DateTime.MinValue);
  }

  /// <inheritdoc />
  public IReadOnlyList<Guid> GetDashboardBudgetCycleIds(BudgetCycleInfo cycle)
  {
    var match = new BsonDocument
    {
      { "Active", true },
      { "Situation", ClosedSituation },
      { "Status", CurrentStatus },
      { "Released", true },
    };

    switch (cycle.Type)
    {
      case ReferenceCycleType:
      case PlanningSimulationCycleType:
        match.Add("_id", Id(cycle.Id));
        break;
      case SimulationManagementCycleType:
        throw new InvalidOperationException("Ciclo de simulacao do gestor nao faz parte da exportacao da Base de Referencia.");
      default:
        match.Add("$or", new BsonArray
        {
          new BsonDocument("_id", Id(cycle.Id)),
          new BsonDocument("ContextBudgetCycleId", Id(cycle.Id)),
          new BsonDocument("Type", RealizedCycleType),
        });
        break;
    }

    var pipeline = new[]
    {
      new BsonDocument("$match", match),
      new BsonDocument("$sort", new BsonDocument("StartDate", -1)),
      BsonDocument.Parse("{ $group: { _id: '$Type', StartDate: { $first: '$StartDate' }, BudgetCycleId: { $first: '$_id' }, Name: { $first: '$Name' } } }"),
      BsonDocument.Parse("{ $project: { _id: '$BudgetCycleId', Type: '$_id', Name: '$Name', StartDate: '$StartDate' } }"),
      new BsonDocument("$sort", new BsonDocument("Type", 1)),
    };

    return Collection("BudgetCycle").Aggregate<BsonDocument>(pipeline).ToList()
      .Select(d => ReadGuid(d["_id"]))
      .OfType<Guid>()
      .ToList();
  }

  /// <inheritdoc />
  public PermissionScope? GetPermission(Guid id)
  {
    var doc = FindById("PermissionDataAccess", id);
    if (doc is null)
      return null;

    var permission = new PermissionScope
    {
      Name = ReadString(doc.GetValue("Name", BsonNull.Value)),
      CompanyGroups = ReadScope(doc, "CompanyGroups"),
      Employers = ReadScope(doc, "Employers"),
      Establishments = ReadScope(doc, "Establishments"),
      Departments = ReadScope(doc, "Departments"),
      CostCenterGroups = ReadScope(doc, "CostCenterGroups"),
      CostCenters = ReadScope(doc, "CostCenters"),
      AccountingItems = ReadScope(doc, "AccountingItems"),
      ValueClass = ReadScope(doc, "ValueClass"),
    };

    ApplyCompanyGroupPermission(permission);
    ApplyCostCenterGroupsPermission(permission);
    return permission;
  }

  /// <inheritdoc />
  public CompanyGroupInfo? GetCompanyGroup(Guid id)
  {
    var doc = FindById("CompanyGroup", id);
    if (doc is null)
      return null;
    return new CompanyGroupInfo(id, ReadGuids(doc, "Employers"), ReadGuids(doc, "Establishments"));
  }

  /// <inheritdoc />
  public IReadOnlyList<PackageInfo> FindActivePackages(Guid budgetCycleId, string name)
  {
    var filter = new BsonDocument
    {
      { "BudgetCycleId", Id(budgetCycleId) },
      { "Active", true },
      { "Name", name },
    };
    return Collection("Package").Find(filter).ToList()
      .Select(d => new PackageInfo(
        ReadGuid(d["_id"]) ?? Guid.Empty,
        ReadString(d.GetValue("Name", BsonNull.Value)) ?? name,
        ReadGuids(d, "LedgerAccountIds")))
      .ToList();
  }

  /// <inheritdoc />
  public string? GetReferenceBaseName(Guid id)
    => FindById("ReferenceBase", id) is { } doc ? ReadString(doc.GetValue("Name", BsonNull.Value)) : null;

  /// <inheritdoc />
  public IReadOnlyList<Guid> GetCostCenterIds(AllocationQuery query, int pageIndex, int pageSize)
  {
    var pipeline = new List<BsonDocument> { new("$match", Conditions(query, getCostCenterIds: true)) };
    AddLedgerAccountUnwind(pipeline, query);

    var costCenterField = query.ExportType == ReferenceBaseExportType.SalaryMass ? "$CostCenterEmployeeId" : "$CostCenterId";
    pipeline.Add(new BsonDocument("$group", new BsonDocument("_id", new BsonDocument("CostCenterId", costCenterField))));
    pipeline.Add(new BsonDocument("$sort", new BsonDocument("_id.CostCenterId", -1)));
    pipeline.Add(new BsonDocument("$skip", pageSize * (pageIndex - 1)));
    pipeline.Add(new BsonDocument("$limit", pageSize));
    pipeline.Add(BsonDocument.Parse("{ $project: { _id: 0, CostCenterId: '$_id.CostCenterId' } }"));

    return Allocations.Aggregate<BsonDocument>(pipeline).ToList()
      .Select(d => ReadGuid(d.GetValue("CostCenterId", BsonNull.Value)))
      .OfType<Guid>()
      .ToList();
  }

  /// <inheritdoc />
  public long CountRows(AllocationQuery query)
  {
    var pipeline = new List<BsonDocument> { new("$match", Conditions(query, getCostCenterIds: false)) };
    AddLedgerAccountUnwind(pipeline, query);

    pipeline.Add(query.ExportType == ReferenceBaseExportType.SalaryMass
      ? BsonDocument.Parse(@"{ $group: { _id: {
          EmployerId: '$EmployerId', EstablishmentId: '$EstablishmentId', DepartmentId: '$DepartmentId',
          CostCenterId: '$CostCenterEmployeeId', AccountingItemId: '$AccountingItemEmployeeId', ValueClassId: '$ValueClassEmployeeId',
          CarrierLevelId: '$CarrierLevelId', FunctionId: '$FunctionId', EmployeeId: '$EmployeeId', Type: '$Type',
          GradePositionCode: '$Grade.PositionCode', GradeType: '$Grade.Type', GradeSubType: '$Grade.SubType',
          GradeSourceRequestCodes: '$Grade.SourceRequestCodes', GradeRequestCode: '$Grade.RequestCode', GradeId: '$Grade._id',
          GradeStart: '$Grade.Start', GradeEnd: '$Grade.End', DismissalDate: '$DismissalDate' } } }")
      : BsonDocument.Parse(@"{ $group: { _id: {
          EmployerId: '$EmployerId', EstablishmentId: '$EstablishmentId', DepartmentId: '$DepartmentId',
          CostCenterId: '$CostCenterId', AccountingItemId: '$AccountingItemId', ValueClassId: '$ValueClassId',
          CarrierLevelId: '$CarrierLevelId', FunctionId: '$FunctionId', EmployeeId: '$EmployeeId',
          LedgerAccountId: '$Accountings.LedgerAccountId', Type: '$Type', GradePositionCode: '$Grade.PositionCode',
          GradeId: '$Grade._id', GradeStart: '$Grade.Start', GradeEnd: '$Grade.End', DismissalDate: '$DismissalDate' } } }"));
    pipeline.Add(BsonDocument.Parse("{ $group: { _id: 'null', Count: { $sum: 1 } } }"));
    pipeline.Add(BsonDocument.Parse("{ $project: { _id: 0, Count: '$Count' } }"));

    var result = Allocations.Aggregate<BsonDocument>(pipeline).FirstOrDefault();
    return result is null ? 0 : result["Count"].ToInt64();
  }

  /// <inheritdoc />
  public IReadOnlyList<ReferenceBaseExportRow> GetPage(AllocationQuery query, int pageIndex, int pageSize)
  {
    var pipeline = query.ExportType == ReferenceBaseExportType.SalaryMass
      ? SalaryMassPipeline(query, pageIndex, pageSize)
      : PackagePipeline(query, pageIndex, pageSize);

    return Allocations.Aggregate<BsonDocument>(pipeline).ToList()
      .Select(MapRow)
      .ToList();
  }

  private List<BsonDocument> SalaryMassPipeline(AllocationQuery query, int pageIndex, int pageSize)
  {
    var pipeline = new List<BsonDocument>
    {
      new("$match", Conditions(query, getCostCenterIds: false)),
      BsonDocument.Parse("{ $lookup: { from: 'BudgetCycle', localField: 'BudgetCycleId', foreignField: '_id', as: 'BudgetCycle' } }"),
      BsonDocument.Parse("{ $unwind: '$BudgetCycle' }"),
      BsonDocument.Parse("{ $sort: { DateUpdated: -1, _id: 1 } }"),
      BsonDocument.Parse(@"{ $group: {
        _id: {
          Year: '$Year', Month: '$Month', EmployerId: '$EmployerId', EstablishmentId: '$EstablishmentId', DepartmentId: '$DepartmentId',
          CostCenterId: '$CostCenterEmployeeId', AccountingItemId: '$AccountingItemEmployeeId', ValueClassId: '$ValueClassEmployeeId',
          CarrierLevelId: '$CarrierLevelId', FunctionId: '$FunctionId', EmployeeId: '$EmployeeId', Type: '$Type',
          GradePositionCode: '$Grade.PositionCode', GradeType: '$Grade.Type', GradeSubType: '$Grade.SubType',
          GradeSourceRequestCodes: '$Grade.SourceRequestCodes', GradeRequestCode: '$Grade.RequestCode', GradeId: '$Grade._id',
          GradeStart: '$Grade.Start', GradeEnd: '$Grade.End', DismissalDate: '$DismissalDate',
          BudgetCycleType: '$BudgetCycle.Type', Remuneration: '$MonthlyBaseSalary.Value' },
        Situation: { $first: '$Situation' } } }"),
      BsonDocument.Parse(@"{ $sort: {
        '_id.EmployerId': 1, '_id.EstablishmentId': 1, '_id.DepartmentId': 1, '_id.CostCenterId': 1, '_id.AccountingItemId': 1,
        '_id.ValueClassId': 1, '_id.CarrierLevelId': 1, '_id.FunctionId': 1, '_id.EmployeeId': 1, '_id.Type': 1, '_id.GradeId': 1,
        '_id.Year': 1, '_id.Month': 1, '_id.BudgetCycleType': 1 } }"),
      BsonDocument.Parse(@"{ $group: {
        _id: {
          EmployerId: '$_id.EmployerId', EstablishmentId: '$_id.EstablishmentId', DepartmentId: '$_id.DepartmentId',
          CostCenterId: '$_id.CostCenterId', AccountingItemId: '$_id.AccountingItemId', ValueClassId: '$_id.ValueClassId',
          CarrierLevelId: '$_id.CarrierLevelId', FunctionId: '$_id.FunctionId', EmployeeId: '$_id.EmployeeId', Type: '$_id.Type',
          GradePositionCode: '$_id.GradePositionCode', GradeType: '$_id.GradeType', GradeSubType: '$_id.GradeSubType',
          GradeSourceRequestCodes: '$_id.GradeSourceRequestCodes', GradeRequestCode: '$_id.GradeRequestCode', GradeId: '$_id.GradeId',
          GradeStart: '$_id.GradeStart', GradeEnd: '$_id.GradeEnd', DismissalDate: '$_id.DismissalDate' },
        Situation: { $first: '$Situation' },
        BaseRemuneration: { $first: '$_id.Remuneration' },
        Values: { $push: { Year: '$_id.Year', Month: '$_id.Month', Value: '$_id.Remuneration', BudgetCycleType: '$_id.BudgetCycleType' } } } }"),
      BsonDocument.Parse("{ $set: { Values: { $sortArray: { input: '$Values', sortBy: { Year: 1, Month: 1, BudgetCycleType: 1 } } } } }"),
      BsonDocument.Parse(@"{ $sort: {
        '_id.EmployerId': 1, '_id.EstablishmentId': 1, '_id.DepartmentId': 1, '_id.CostCenterId': 1, '_id.AccountingItemId': 1,
        '_id.ValueClassId': 1, '_id.CarrierLevelId': 1, '_id.FunctionId': 1, '_id.EmployeeId': 1, '_id.GradeId': 1, '_id.Type': 1,
        '_id.GradeStart': 1, '_id.GradeEnd': 1, '_id.DismissalDate': 1, '_id.GradePositionCode': 1, '_id.GradeRequestCode': 1 } }"),
      new("$skip", pageSize * (pageIndex - 1)),
      new("$limit", pageSize),
    };

    AddReferenceLookups(pipeline, includeLedgerAccount: false);

    pipeline.Add(BsonDocument.Parse(@"{ $project: {
      _id: 0,
      Employer: { $first: '$Employer.Name' },
      EmployerId: '$_id.EmployerId',
      EmployerIdentification: { $first: '$Employer.Identification.Number' },
      Establishment: { $first: '$Establishment.BusinessName' },
      EstablishmentIdentification: { $first: '$Establishment.Identification.Number' },
      Department: { $first: '$Department.Name' },
      DepartmentCode: { $first: '$Department.Code' },
      CostCenter: { $first: '$CostCenter.Name' },
      CostCenterCode: { $first: '$CostCenter.Code' },
      AccountingItem: { $first: '$AccountingItem.Name' },
      AccountingItemCode: { $first: '$AccountingItem.Number' },
      ValueClass: { $first: '$ValueClass.Name' },
      ValueClassCode: { $first: '$ValueClass.Number' },
      CarrierLevel: { $first: '$CarrierLevel.Name' },
      CarrierLevelCode: { $first: '$CarrierLevel.Code' },
      Function: { $first: '$Function.Name' },
      FunctionCode: { $first: '$Function.Code' },
      Registration: '$Employee.Registration',
      AdmissionDate: { $cond: { if: { $eq: ['$_id.Type', 2] }, then: '$_id.GradeStart', else: '$Employee.Admission.Date' } },
      DismissalDate: { $cond: { if: { $eq: ['$_id.Type', 2] }, then: '$_id.GradeEnd', else: '$_id.DismissalDate' } },
      EmployeeId: '$_id.EmployeeId',
      Name: { $cond: { if: { $eq: ['$_id.Type', 2] }, then: 'Vaga', else: '$Employee.Person.Name' } },
      Type: '$_id.Type',
      PositionNumber: '$_id.GradePositionCode',
      RequestCode: '$_id.GradeRequestCode',
      Situation: '$Situation',
      Values: '$Values',
      ReasonAbsence: '$EmployeeAbsence.ReasonCode',
      AbsenceStartDate: '$EmployeeAbsence.AbsenceStartDate',
      AbsenceEndDate: '$EmployeeAbsence.AbsenceEndDate',
      Remuneration: { $cond: { if: { $eq: ['$_id.Type', 2] }, then: '$BaseRemuneration', else: '$Employee.Remuneration.MonthlyFixedValue.Value' } } } }"));

    return pipeline;
  }

  private List<BsonDocument> PackagePipeline(AllocationQuery query, int pageIndex, int pageSize)
  {
    var pipeline = new List<BsonDocument> { new("$match", Conditions(query, getCostCenterIds: false)) };
    AddLedgerAccountUnwind(pipeline, query);

    pipeline.AddRange(
    [
      BsonDocument.Parse("{ $lookup: { from: 'BudgetCycle', localField: 'BudgetCycleId', foreignField: '_id', as: 'BudgetCycle' } }"),
      BsonDocument.Parse("{ $unwind: '$BudgetCycle' }"),
      BsonDocument.Parse("{ $sort: { DateUpdated: -1, _id: 1 } }"),
      BsonDocument.Parse(@"{ $group: {
        _id: {
          Year: '$Year', Month: '$Month', EmployerId: '$EmployerId', EstablishmentId: '$EstablishmentId', DepartmentId: '$DepartmentId',
          CostCenterId: '$CostCenterId', AccountingItemId: '$AccountingItemId', ValueClassId: '$ValueClassId',
          CarrierLevelId: '$CarrierLevelId', FunctionId: '$FunctionId', EmployeeId: '$EmployeeId',
          LedgerAccountId: '$Accountings.LedgerAccountId', Type: '$Type', GradePositionCode: '$Grade.PositionCode',
          GradeId: '$Grade._id', GradeStart: '$Grade.Start', GradeEnd: '$Grade.End', DismissalDate: '$DismissalDate',
          BudgetCycleType: '$BudgetCycle.Type' },
        Situation: { $first: '$Situation' },
        GradeType: { $first: '$Grade.Type' },
        GradeSubType: { $first: '$Grade.SubType' },
        GradeSourceRequestCodes: { $first: '$Grade.SourceRequestCodes' },
        GradeRequestCode: { $first: '$Grade.RequestCode' },
        Value: { $sum: '$Accountings.Money.Value' },
        MonthlyLotIds: { $addToSet: '$Accountings.AccountingLotId' } } }"),
      BsonDocument.Parse(@"{ $sort: {
        '_id.EmployerId': 1, '_id.EstablishmentId': 1, '_id.DepartmentId': 1, '_id.CostCenterId': 1, '_id.AccountingItemId': 1,
        '_id.ValueClassId': 1, '_id.CarrierLevelId': 1, '_id.FunctionId': 1, '_id.EmployeeId': 1, '_id.Type': 1,
        '_id.LedgerAccountId': 1, '_id.GradeId': 1, '_id.Year': 1, '_id.Month': 1, '_id.BudgetCycleType': 1 } }"),
      BsonDocument.Parse(@"{ $group: {
        _id: {
          EmployerId: '$_id.EmployerId', EstablishmentId: '$_id.EstablishmentId', DepartmentId: '$_id.DepartmentId',
          CostCenterId: '$_id.CostCenterId', AccountingItemId: '$_id.AccountingItemId', ValueClassId: '$_id.ValueClassId',
          CarrierLevelId: '$_id.CarrierLevelId', FunctionId: '$_id.FunctionId', EmployeeId: '$_id.EmployeeId',
          LedgerAccountId: '$_id.LedgerAccountId', Type: '$_id.Type', GradePositionCode: '$_id.GradePositionCode',
          GradeId: '$_id.GradeId', GradeStart: '$_id.GradeStart', GradeEnd: '$_id.GradeEnd', DismissalDate: '$_id.DismissalDate' },
        Situation: { $first: '$Situation' },
        GradeType: { $first: '$GradeType' },
        GradeSubType: { $first: '$GradeSubType' },
        GradeSourceRequestCodes: { $first: '$GradeSourceRequestCodes' },
        GradeRequestCode: { $first: '$GradeRequestCode' },
        Values: { $push: { Year: '$_id.Year', Month: '$_id.Month', Value: '$Value', BudgetCycleType: '$_id.BudgetCycleType', MonthlyLotIds: '$MonthlyLotIds' } } } }"),
      BsonDocument.Parse(@"{ $sort: {
        '_id.EmployerId': 1, '_id.EstablishmentId': 1, '_id.DepartmentId': 1, '_id.CostCenterId': 1, '_id.AccountingItemId': 1,
        '_id.ValueClassId': 1, '_id.CarrierLevelId': 1, '_id.FunctionId': 1, '_id.EmployeeId': 1, '_id.Type': 1,
        '_id.LedgerAccountId': 1, '_id.GradeId': 1, '_id.GradeStart': 1, '_id.GradeEnd': 1, '_id.DismissalDate': 1,
        '_id.GradePositionCode': 1, GradeRequestCode: 1 } }"),
      new("$skip", pageSize * (pageIndex - 1)),
      new("$limit", pageSize),
      BsonDocument.Parse(@"{ $lookup: {
        from: 'AccountingLot',
        let: { allLotIds: { $reduce: { input: '$Values', initialValue: [], in: { $setUnion: ['$$value', '$$this.MonthlyLotIds'] } } } },
        pipeline: [
          { $match: { $expr: { $in: ['$_id', '$$allLotIds'] } } },
          { $project: { _id: 1, Code: 1 } } ],
        as: 'LotInfos' } }"),
      BsonDocument.Parse(@"{ $set: { Values: { $map: { input: '$Values', as: 'v', in: { $mergeObjects: [
        { Year: '$$v.Year', Month: '$$v.Month', Value: '$$v.Value', BudgetCycleType: '$$v.BudgetCycleType' },
        { AccountingLotCode: { $reduce: {
            input: { $setDifference: [
              { $map: { input: { $filter: { input: '$LotInfos', as: 'lot', cond: { $in: ['$$lot._id', '$$v.MonthlyLotIds'] } } }, as: 'matchedLot', in: '$$matchedLot.Code' } },
              ['', null] ] },
            initialValue: '',
            in: { $cond: [ { $eq: ['$$value', ''] }, '$$this', { $concat: ['$$value', ' / ', '$$this'] } ] } } } } ] } } } } }"),
      BsonDocument.Parse("{ $unset: 'LotInfos' }"),
    ]);

    AddReferenceLookups(pipeline, includeLedgerAccount: true);

    pipeline.Add(BsonDocument.Parse(@"{ $project: {
      _id: 0,
      Employer: { $first: '$Employer.Name' },
      EmployerIdentification: { $first: '$Employer.Identification.Number' },
      Establishment: { $first: '$Establishment.BusinessName' },
      EstablishmentIdentification: { $first: '$Establishment.Identification.Number' },
      Department: { $first: '$Department.Name' },
      DepartmentCode: { $first: '$Department.Code' },
      CostCenter: { $first: '$CostCenter.Name' },
      CostCenterCode: { $first: '$CostCenter.Code' },
      AccountingItem: { $first: '$AccountingItem.Name' },
      AccountingItemCode: { $first: '$AccountingItem.Number' },
      ValueClass: { $first: '$ValueClass.Name' },
      ValueClassCode: { $first: '$ValueClass.Number' },
      CarrierLevel: { $first: '$CarrierLevel.Name' },
      CarrierLevelCode: { $first: '$CarrierLevel.Code' },
      Function: { $first: '$Function.Name' },
      FunctionCode: { $first: '$Function.Code' },
      LedgerAccount: { $first: '$LedgerAccount.Name' },
      LedgerAccountCode: { $first: '$LedgerAccount.Code' },
      Registration: '$Employee.Registration',
      AdmissionDate: { $cond: { if: { $eq: ['$_id.Type', 2] }, then: '$_id.GradeStart', else: '$Employee.Admission.Date' } },
      DismissalDate: { $cond: { if: { $eq: ['$_id.Type', 2] }, then: '$_id.GradeEnd', else: '$_id.DismissalDate' } },
      Name: { $cond: { if: { $eq: ['$_id.Type', 2] }, then: 'Vaga', else: '$Employee.Person.Name' } },
      Type: '$_id.Type',
      PositionNumber: '$_id.GradePositionCode',
      RequestCode: '$GradeRequestCode',
      Situation: '$Situation',
      Values: '$Values' } }"));

    return pipeline;
  }

  private static void AddReferenceLookups(List<BsonDocument> pipeline, bool includeLedgerAccount)
  {
    pipeline.Add(BsonDocument.Parse(@"{ $lookup: {
      from: 'Employee',
      let: { employeeId: '$_id.EmployeeId' },
      pipeline: [
        { $match: { $expr: { $eq: ['$_id', '$$employeeId'] } } },
        { $lookup: {
            from: 'Person',
            let: { personId: '$PersonId' },
            pipeline: [ { $match: { $expr: { $eq: ['$_id', '$$personId'] } } }, { $limit: 1 } ],
            as: 'Person' } },
        { $limit: 1 } ],
      as: 'Employee' } }"));
    pipeline.Add(BsonDocument.Parse("{ $set: { Employee: { $first: '$Employee' } } }"));
    pipeline.Add(BsonDocument.Parse("{ $set: { 'Employee.Person': { $first: '$Employee.Person' } } }"));

    foreach (var (from, localField) in new[]
    {
      ("Employer", "_id.EmployerId"),
      ("Establishment", "_id.EstablishmentId"),
      ("Department", "_id.DepartmentId"),
      ("CostCenter", "_id.CostCenterId"),
      ("AccountingItem", "_id.AccountingItemId"),
      ("ValueClass", "_id.ValueClassId"),
      ("CarrierLevel", "_id.CarrierLevelId"),
      ("Function", "_id.FunctionId"),
    })
    {
      pipeline.Add(Lookup(from, localField));
    }

    if (includeLedgerAccount)
      pipeline.Add(Lookup("LedgerAccount", "_id.LedgerAccountId"));
  }

  private static BsonDocument Lookup(string from, string localField)
    => new("$lookup", new BsonDocument
    {
      { "from", from },
      { "localField", localField },
      { "foreignField", "_id" },
      { "as", from },
    });

  private static void AddLedgerAccountUnwind(List<BsonDocument> pipeline, AllocationQuery query)
  {
    if (query.ExportType != ReferenceBaseExportType.Package || query.LedgerAccountIds.Count == 0)
      return;
    pipeline.Add(new BsonDocument("$unwind", "$Accountings"));
    pipeline.Add(new BsonDocument("$match", new BsonDocument("Accountings.LedgerAccountId", new BsonDocument("$in", Ids(query.LedgerAccountIds)))));
  }

  private BsonDocument Conditions(AllocationQuery query, bool getCostCenterIds)
  {
    var isSalaryMass = query.ExportType == ReferenceBaseExportType.SalaryMass;
    var match = new BsonDocument
    {
      { "Active", new BsonDocument("$eq", true) },
      { "YearMonth", new BsonDocument { { "$gte", query.StartDate }, { "$lte", query.EndDate } } },
      { "BudgetCycleId", new BsonDocument("$in", Ids(query.BudgetCycleIds)) },
    };

    if (isSalaryMass)
    {
      if (query.BudgetAllocationType.Count > 0)
        match.Add("Type", new BsonDocument("$in", new BsonArray(query.BudgetAllocationType)));
      if (query.BudgetAllocationSituation.Count > 0)
        match.Add("Situation", new BsonDocument("$in", new BsonArray(query.BudgetAllocationSituation)));
    }

    if (query.EmployerIds.Count > 0)
      match.Add("EmployerId", new BsonDocument("$in", Ids(query.EmployerIds)));
    if (query.EstablishmentIds.Count > 0)
      match.Add("EstablishmentId", new BsonDocument("$in", Ids(query.EstablishmentIds)));
    if (query.DepartmentIds.Count > 0)
      match.Add("DepartmentId", new BsonDocument("$in", Ids(query.DepartmentIds)));

    var costCenterIds = query.CostCenterIds.ToList();
    var hasCostCenterFilters = costCenterIds.Count > 0 || query.CostCenterGroupIds.Count > 0;

    if (query.CostCenterGroupIds.Count > 0)
    {
      var byGroup = CostCenterIdsOfGroups(query.CostCenterGroupIds);
      costCenterIds = costCenterIds.Count > 0 ? costCenterIds.Intersect(byGroup).ToList() : byGroup;
    }

    var costCenterField = isSalaryMass ? "CostCenterEmployeeId" : "CostCenterId";
    if (costCenterIds.Count > 0)
      match.Add(costCenterField, new BsonDocument("$in", Ids(costCenterIds)));
    else if (hasCostCenterFilters)
      match.Add(costCenterField, new BsonDocument("$in", new BsonArray()));
    else if (getCostCenterIds)
      match.Add(costCenterField, new BsonDocument("$ne", BsonNull.Value));

    if (query.AccountItemIds.Count > 0)
      match.Add(isSalaryMass ? "AccountingItemEmployeeId" : "AccountingItemId", new BsonDocument("$in", Ids(query.AccountItemIds)));
    if (query.ValueClassIds.Count > 0)
      match.Add(isSalaryMass ? "ValueClassEmployeeId" : "ValueClassId", new BsonDocument("$in", Ids(query.ValueClassIds)));

    return match;
  }

  private void ApplyCompanyGroupPermission(PermissionScope permission)
  {
    if (permission.CompanyGroups is null || permission.CompanyGroups.AllowAll)
      return;

    var groups = Collection("CompanyGroup")
      .Find(new BsonDocument("_id", new BsonDocument("$in", Ids(permission.CompanyGroups.Items))))
      .ToList();

    var employers = permission.Employers ?? throw new InvalidOperationException("Permissao de dados sem o eixo Employers.");
    var establishments = permission.Establishments ?? throw new InvalidOperationException("Permissao de dados sem o eixo Establishments.");

    if (employers.AllowAll)
    {
      employers.AllowAll = false;
      employers.Items = groups.SelectMany(g => ReadGuids(g, "Employers")).ToList();
    }

    if (establishments.AllowAll)
    {
      establishments.AllowAll = false;
      establishments.Items = groups.SelectMany(g => ReadGuids(g, "Establishments")).ToList();
    }
  }

  private void ApplyCostCenterGroupsPermission(PermissionScope permission)
  {
    var groups = permission.CostCenterGroups;
    var costCenters = permission.CostCenters;

    if (groups is not null && costCenters is not null && !groups.AllowAll && costCenters.AllowAll)
    {
      costCenters.AllowAll = false;
      costCenters.Items = CostCenterIdsOfGroups(groups.Items);
      return;
    }

    if (groups is null && costCenters is not null)
    {
      costCenters.AllowAll = false;
      costCenters.Items = [];
    }
  }

  private List<Guid> CostCenterIdsOfGroups(IEnumerable<Guid> rootGroupIds)
  {
    var groupIds = new List<Guid>();
    var groups = Collection("CostCenterGroup");

    void Collect(Guid id)
    {
      groupIds.Add(id);
      var children = groups.Find(new BsonDocument { { "Active", true }, { "ParentGroupId", Id(id) } }).ToList();
      foreach (var child in children)
      {
        if (ReadGuid(child["_id"]) is { } childId)
          Collect(childId);
      }
    }

    foreach (var id in rootGroupIds)
      Collect(id);

    return Collection("CostCenterGroupCostCenter")
      .Find(new BsonDocument { { "Active", true }, { "CostCenterGroupId", new BsonDocument("$in", Ids(groupIds)) } })
      .ToList()
      .Select(d => ReadGuid(d.GetValue("CostCenterId", BsonNull.Value)))
      .OfType<Guid>()
      .Distinct()
      .ToList();
  }

  private BsonDocument? FindById(string collection, Guid id)
    => Collection(collection).Find(new BsonDocument("_id", Id(id))).FirstOrDefault();

  private static ReferenceBaseExportRow MapRow(BsonDocument doc)
  {
    var values = doc.GetValue("Values", BsonNull.Value) is BsonArray array
      ? array.OfType<BsonDocument>()
        .Select(v => new ExportMonthValue(
          ReadInt(v.GetValue("Year", BsonNull.Value)),
          ReadInt(v.GetValue("Month", BsonNull.Value)),
          ReadDecimal(v.GetValue("Value", BsonNull.Value))))
        .ToList()
      : [];

    return new ReferenceBaseExportRow
    {
      Type = ReadInt(doc.GetValue("Type", BsonNull.Value)),
      Situation = ReadInt(doc.GetValue("Situation", BsonNull.Value)),
      PositionNumber = ReadString(doc.GetValue("PositionNumber", BsonNull.Value)),
      Registration = ReadString(doc.GetValue("Registration", BsonNull.Value)),
      Name = ReadString(doc.GetValue("Name", BsonNull.Value)),
      CarrierLevel = ReadString(doc.GetValue("CarrierLevel", BsonNull.Value)),
      Function = ReadString(doc.GetValue("Function", BsonNull.Value)),
      AdmissionDate = ReadDate(doc.GetValue("AdmissionDate", BsonNull.Value)),
      DismissalDate = ReadDate(doc.GetValue("DismissalDate", BsonNull.Value)),
      Employer = ReadString(doc.GetValue("Employer", BsonNull.Value)),
      EstablishmentIdentification = ReadString(doc.GetValue("EstablishmentIdentification", BsonNull.Value)),
      Establishment = ReadString(doc.GetValue("Establishment", BsonNull.Value)),
      Department = ReadString(doc.GetValue("Department", BsonNull.Value)),
      CostCenterCode = ReadString(doc.GetValue("CostCenterCode", BsonNull.Value)),
      CostCenter = ReadString(doc.GetValue("CostCenter", BsonNull.Value)),
      AccountingItemCode = ReadString(doc.GetValue("AccountingItemCode", BsonNull.Value)),
      AccountingItem = ReadString(doc.GetValue("AccountingItem", BsonNull.Value)),
      ValueClassCode = ReadString(doc.GetValue("ValueClassCode", BsonNull.Value)),
      ValueClass = ReadString(doc.GetValue("ValueClass", BsonNull.Value)),
      LedgerAccountCode = ReadString(doc.GetValue("LedgerAccountCode", BsonNull.Value)),
      LedgerAccount = ReadString(doc.GetValue("LedgerAccount", BsonNull.Value)),
      Values = values,
    };
  }

  private static BsonBinaryData Id(Guid id) => new(id, GuidRepresentation.CSharpLegacy);

  private static BsonArray Ids(IEnumerable<Guid> ids) => new(ids.Select(Id));

  private static Guid? ReadGuid(BsonValue value)
    => value is BsonBinaryData binary
      ? binary.SubType switch
      {
        BsonBinarySubType.UuidLegacy => binary.ToGuid(GuidRepresentation.CSharpLegacy),
        BsonBinarySubType.UuidStandard => binary.ToGuid(GuidRepresentation.Standard),
        _ => null,
      }
      : null;

  private static List<Guid> ReadGuids(BsonDocument doc, string field)
    => doc.GetValue(field, BsonNull.Value) is BsonArray array
      ? array.Select(ReadGuid).OfType<Guid>().ToList()
      : [];

  private static List<int> ReadInts(BsonDocument doc, string field)
    => doc.GetValue(field, BsonNull.Value) is BsonArray array
      ? array.Where(v => v.IsNumeric).Select(v => v.ToInt32()).ToList()
      : [];

  private static DataAccessScope? ReadScope(BsonDocument doc, string field)
  {
    if (doc.GetValue(field, BsonNull.Value) is not BsonDocument scope)
      return null;
    return new DataAccessScope
    {
      AllowAll = scope.GetValue("AllowAll", false).ToBoolean(),
      Items = ReadGuids(scope, "Items"),
    };
  }

  private static ExportYearMonth? ReadYearMonth(BsonValue value)
    => value is BsonDocument doc && doc.Contains("Year") && doc.Contains("Month")
      ? new ExportYearMonth(ReadInt(doc["Year"]), ReadInt(doc["Month"]))
      : null;

  private static int ReadInt(BsonValue value) => value.IsNumeric ? value.ToInt32() : 0;

  private static decimal ReadDecimal(BsonValue value)
    => value switch
    {
      BsonDecimal128 d => (decimal)d.Value,
      BsonDouble d => (decimal)d.Value,
      BsonInt32 i => i.Value,
      BsonInt64 l => l.Value,
      _ => 0m,
    };

  private static DateTime? ReadDate(BsonValue value)
    => value is BsonDateTime date ? date.ToUniversalTime() : null;

  private static string? ReadString(BsonValue value)
    => value switch
    {
      BsonNull or BsonUndefined => null,
      BsonString s => s.Value,
      BsonInt32 i => i.Value.ToString(CultureInfo.InvariantCulture),
      BsonInt64 l => l.Value.ToString(CultureInfo.InvariantCulture),
      BsonDouble d => d.Value.ToString(CultureInfo.InvariantCulture),
      BsonDecimal128 m => m.Value.ToString(),
      _ => value.ToString(),
    };
}
