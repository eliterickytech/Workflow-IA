// Conclui o cancelamento interrompido de um lote contabil do realizado (HR PeopleBudget).
//
// Quando usar
//   O lote foi excluido ou reenviado pelo HR Platform, o worker-product comecou o cancelamento
//   (CancelAccountingLotProcessingCommandHandler), gravou Status 6 (Cancelando) e parou no meio.
//   Enquanto o processamento ficar em 6 o lote nao pode ser reprocessado e o realizado da
//   competencia continua com os valores dele.
//
// O que faz (as mesmas operacoes do sistema, na mesma ordem)
//   1. Estorna os controles e travas: para cada funcionario do lote no realizado da competencia,
//      -1 headcount e -salario base da alocacao principal, da competencia ate o fim de cada ciclo
//      com controles e travas do grupo de empresas; depois RealizedHeadCount = ultimo mes
//      (ConsumerControlsLocksChargeBackAccountingLotCanceledCommandHandler).
//   2. Apaga BudgetAllocation do realizado na competencia cujos Accountings sao todos do lote.
//   3. Remove os Accountings do lote dos demais BudgetAllocation do realizado na competencia.
//   4. Apaga AccountingLotProcessingIds do lote.
//   5. Marca o AccountingLotProcessing como Cancelado (7), liberando o reprocessamento.
//
// Como executar
//   1. Preencher os PARAMETROS abaixo.
//   2. Rodar com APPLY = false (padrao) e conferir a saida: cada etapa mostra o que sera alterado.
//   3. Trocar para APPLY = true e rodar de novo no Studio 3T (IntelliShell conectado ao cluster).
//      Cada etapa grava backup antes de alterar e registra a execucao; rodar de novo nao repete
//      etapa ja concluida.
//   4. Conferir a "Conferencia final" (esperado: tudo 0 e status 7).
//   5. Pedir o reprocessamento do lote pela tela "Processamento do realizado".
//
// Desfazer: os documentos originais ficam em <colecao>_bkp_<ISSUE> (campo SourceId).

// ===================== PARAMETROS =====================
var TENANT_DB = 'tenantXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXX'; // base do cliente (TenantInformation.DataBaseName)
var LOT_CODE = '000000000';                              // codigo do lote contabil (AccountingLot.Code)
var ISSUE = 'DRHOPERACAO-000';                           // ISSUE do atendimento: nomeia backup e log
var COMPETENCE_YEAR = null;                              // so se houver mais de um processamento em Cancelando
var COMPETENCE_MONTH = null;                             // idem (1 a 12)
var CHARGE_BACK_CONTROLS_LOCKS = true;                   // estornar controles e travas (padrao do sistema)
var APPLY = false;                                       // false = dry-run; true = grava
// ======================================================

if (typeof FORCE_DRY_RUN !== 'undefined' && FORCE_DRY_RUN === true) APPLY = false;

var STATUS_CANCELING = 6;
var STATUS_CANCELED = 7;
var BLOCKING_STATUSES = [1, 2, 4, 5, 6];
var BUDGET_TYPE_REALIZED = 3;
var CYCLE_STATUS_CURRENT = 2;
var ALLOCATION_TYPE_EMPLOYEE = 1;

var ISSUE_TAG = String(ISSUE).toUpperCase().replace(/[^A-Z0-9]/g, '');
var BACKUP_SUFFIX = '_bkp_' + ISSUE_TAG;
var EXECUTION_LOG = ISSUE_TAG + '_execucao';

var tenantDb = db.getSiblingDB(TENANT_DB);

function b64(x) { return x == null ? 'null' : (typeof x.base64 === 'function' ? x.base64() : x.toString('base64')); }
function same(a, b) { return b64(a) === b64(b); }
function uuid(x) {
  if (x == null) return 'null';
  var hex = typeof x.hex === 'function' ? x.hex() : x.toString('hex');
  if (x.sub_type === 3 || x.sub_type === 0x03) {
    var b = hex.match(/../g);
    hex = [b[3], b[2], b[1], b[0], b[5], b[4], b[7], b[6]].join('') + b.slice(8).join('');
  }
  return hex.slice(0, 8) + '-' + hex.slice(8, 12) + '-' + hex.slice(12, 16) + '-' + hex.slice(16, 20) + '-' + hex.slice(20);
}
function decimalText(value) { return value == null ? '0' : (String(value).replace(/[^0-9.\-]/g, '') || '0'); }
function salaryOf(allocation) { return allocation && allocation.MonthlyBaseSalary ? decimalText(allocation.MonthlyBaseSalary.Value) : '0'; }
function nullIfEmpty(id) { return id == null || b64(id) === 'AAAAAAAAAAAAAAAAAAAAAA==' ? null : id; }
function stepKey(step) { return LOT_CODE + ':' + step; }
function stepDone(step) { return tenantDb.getCollection(EXECUTION_LOG).countDocuments({ _id: stepKey(step) }) > 0; }
function markStep(step, detail) { tenantDb.getCollection(EXECUTION_LOG).insertOne({ _id: stepKey(step), ExecutedAt: new Date(), Detail: detail }); }

function backup(collectionName, docs) {
  var stamp = new Date();
  docs.forEach(function (d) {
    var copy = Object.assign({}, d);
    copy.SourceId = d._id;
    copy.BackupAt = stamp;
    delete copy._id;
    tenantDb.getCollection(collectionName + BACKUP_SUFFIX).insertOne(copy);
  });
  print('     backup: ' + docs.length + ' doc(s) em ' + collectionName + BACKUP_SUFFIX);
}

function monthsUntil(year, month, endDate) {
  var months = [];
  var y = year;
  var m = month;
  var endY = endDate.getFullYear();
  var endM = endDate.getMonth() + 1;
  while (y * 100 + m <= endY * 100 + endM) {
    months.push({ Year: y, Month: m });
    m++;
    if (m > 12) { m = 1; y++; }
  }
  return months;
}

// Alocacao principal do funcionario (EmployeeAllocationsService.FindMainAllocation): centro de
// custo do cadastro, do rateio de maior percentual, do departamento ou do historico do mes; sem
// correspondencia, a alocacao com maior soma de Accountings; senao a primeira.
function costCenterOf(employee) {
  if (!employee) return null;
  if (employee.CostCenterId) return employee.CostCenterId;
  if (employee.CostCenterApportionment && employee.CostCenterApportionment.length) {
    var top = employee.CostCenterApportionment.slice().sort(function (a, b) { return (b.Percentage || 0) - (a.Percentage || 0); })[0];
    if (top && top.CostCenterId) return top.CostCenterId;
  }
  if (employee.AllocationId) {
    var dept = tenantDb.Department.findOne({ _id: employee.AllocationId, Active: true }, { CostCenterId: 1 });
    if (dept && dept.CostCenterId) return dept.CostCenterId;
  }
  return null;
}

function accountingsTotal(allocation) {
  return allocation.Accountings.reduce(function (s, ac) { return s + (ac.Money ? parseFloat(decimalText(ac.Money.Value)) : 0); }, 0);
}

function mainAllocation(employeeId, allocations, year, month) {
  if (allocations.length > 1) {
    var employee = tenantDb.Employee.findOne({ _id: employeeId });
    var costCenterId = costCenterOf(employee);
    if (!costCenterId) {
      var start = new Date(year, month - 1, 1, 0, 0, 0);
      var end = new Date(year, month, 0, 23, 59, 59);
      var history = tenantDb.EmployeeHistory.find({ _id: employeeId, DateUpdated: { $gte: start, $lte: end } }).sort({ DateUpdated: -1 }).toArray();
      for (var i = 0; i < history.length && !costCenterId; i++) costCenterId = costCenterOf(history[i]);
    }
    if (costCenterId) {
      var byCostCenter = allocations.filter(function (a) { return same(a.CostCenterId, costCenterId); })[0];
      if (byCostCenter) return byCostCenter;
    }
    var withAccountings = allocations.filter(function (a) { return a.Accountings && a.Accountings.length; });
    if (withAccountings.length) {
      return withAccountings.sort(function (a, b) { return accountingsTotal(b) - accountingsTotal(a); })[0];
    }
  }
  return allocations[0];
}

// ===================== RESOLUCAO =====================
print('=== Concluir cancelamento do lote ' + LOT_CODE + ' - ' + TENANT_DB + ' - ' + ISSUE + ' - modo ' + (APPLY ? 'APPLY (grava)' : 'DRY-RUN (nao grava)') + ' ===');

var errors = [];
var warnings = [];
var alreadyDone = false;

var lots = tenantDb.AccountingLot.find({ Code: LOT_CODE, Active: true }).toArray();
if (lots.length === 0) errors.push('lote ' + LOT_CODE + ' nao encontrado (ativo) em ' + TENANT_DB);
if (lots.length > 1) errors.push('mais de um lote ativo com o codigo ' + LOT_CODE + ': ' + lots.map(function (l) { return uuid(l._id); }).join(', '));
var lot = lots.length === 1 ? lots[0] : null;

var processing = null;
if (lot) {
  var processingFilterBase = { Active: true, 'AccountingLot._id': lot._id };
  if (COMPETENCE_YEAR != null) processingFilterBase.Year = COMPETENCE_YEAR;
  if (COMPETENCE_MONTH != null) processingFilterBase.Month = COMPETENCE_MONTH;
  var processings = tenantDb.AccountingLotProcessing.find(processingFilterBase).toArray();
  var canceling = processings.filter(function (p) { return p.Status === STATUS_CANCELING; });
  var canceled = processings.filter(function (p) { return p.Status === STATUS_CANCELED; });
  if (canceling.length === 1) {
    processing = canceling[0];
  } else if (canceling.length > 1) {
    errors.push(canceling.length + ' processamentos em Cancelando (6): informe COMPETENCE_YEAR e COMPETENCE_MONTH (' + canceling.map(function (p) { return p.Month + '/' + p.Year; }).join(', ') + ')');
  } else if (canceled.length && stepDone('5-status')) {
    alreadyDone = true;
  } else {
    errors.push('nenhum processamento ativo do lote em Cancelando (6). Encontrados: ' + (processings.length ? processings.map(function (p) { return p.Month + '/' + p.Year + ' status ' + p.Status; }).join(', ') : 'nenhum'));
  }
}

var realized = tenantDb.BudgetCycle.findOne({ Active: true, Type: BUDGET_TYPE_REALIZED });
if (!realized) errors.push('ciclo do realizado (Type 3) ativo nao encontrado');

var companyGroup = lot ? tenantDb.CompanyGroup.findOne({ Active: true, Employers: lot.EmployerId }) : null;
if (lot && !companyGroup) errors.push('grupo de empresas do empregador do lote nao encontrado');

var plan = [];
var controlsCycles = [];
var allocationScope = null;

if (processing && realized && companyGroup) {
  var YEAR = processing.Year;
  var MONTH = processing.Month;
  allocationScope = { BudgetCycleId: realized._id, Year: YEAR, Month: MONTH };

  var outside = tenantDb.BudgetAllocation.countDocuments({ BudgetCycleId: realized._id, Year: YEAR, Month: { $ne: MONTH }, 'Accountings.AccountingLotId': lot._id });
  if (outside > 0) errors.push(outside + ' BudgetAllocation do realizado ' + YEAR + ' com Accountings do lote fora de ' + MONTH + '/' + YEAR + ' - analisar antes');

  if (CHARGE_BACK_CONTROLS_LOCKS) {
    controlsCycles = tenantDb.BudgetCycle.find({ CompanyGroupId: companyGroup._id, Status: CYCLE_STATUS_CURRENT, Released: true, IsCheckingAccountCalculationFinished: true }, { Name: 1, EndDate: 1 }).toArray();

    var employeeAllocations = tenantDb.BudgetAllocation.find({
      BudgetCycleId: realized._id, Active: true, Month: MONTH, Year: YEAR, Type: ALLOCATION_TYPE_EMPLOYEE,
      EmployerId: { $in: companyGroup.Employers || [] }, 'Accountings.AccountingLotId': lot._id
    }).toArray();

    var byEmployee = {};
    employeeAllocations.forEach(function (a) {
      var k = b64(a.EmployeeId);
      if (!byEmployee[k]) byEmployee[k] = { EmployeeId: a.EmployeeId, Allocations: [] };
      byEmployee[k].Allocations.push(a);
    });

    Object.keys(byEmployee).sort().forEach(function (k) {
      var entry = byEmployee[k];
      var main = mainAllocation(entry.EmployeeId, entry.Allocations, YEAR, MONTH);
      controlsCycles.forEach(function (cycle) {
        var account = tenantDb.CheckingAccountControlsLocks.findOne({
          BudgetCycleId: cycle._id, CostCenterId: main.CostCenterId,
          AccountingItemId: nullIfEmpty(main.AccountingItemId), ValueClassId: nullIfEmpty(main.ValueClassId)
        });
        if (!account) {
          errors.push('conta corrente de controles e travas inexistente no ciclo "' + cycle.Name + '" para o funcionario ' + uuid(entry.EmployeeId) + ' (o sistema criaria zerada e deixaria negativa) - analisar antes');
          return;
        }
        var months = monthsUntil(YEAR, MONTH, cycle.EndDate);
        months.forEach(function (mo) {
          var month = (account.Months || []).filter(function (x) { return x.Year === mo.Year && x.Month === mo.Month; })[0];
          if (!month) warnings.push('mes ' + mo.Month + '/' + mo.Year + ' nao existe na conta ' + uuid(account._id) + ' (o sistema tambem nao altera)');
          else if (month.RealizedHeadCount < 1) errors.push('mes ' + mo.Month + '/' + mo.Year + ' da conta ' + uuid(account._id) + ' sem headcount realizado para estornar');
        });
        plan.push({ cycle: cycle, accountId: account._id, employeeId: entry.EmployeeId, salary: salaryOf(main), months: months });
      });
    });
    if (Object.keys(byEmployee).length === 0) warnings.push('nenhum funcionario do lote no realizado ' + MONTH + '/' + YEAR + ': nao ha controles e travas a estornar');
    if (controlsCycles.length === 0) warnings.push('o grupo de empresas nao tem ciclo com controles e travas calculado: nao ha o que estornar');
  }
}

if (alreadyDone) {
  print('Nada a fazer: o cancelamento deste lote ja foi concluido por este script (status 7). Veja ' + EXECUTION_LOG + '.');
} else if (errors.length > 0) {
  print('ABORTADO - validacoes falharam:');
  errors.forEach(function (e) { print('  - ' + e); });
} else if (processing) {
  var lotId = lot._id;
  var processingFilter = { _id: processing._id, Active: true, Status: STATUS_CANCELING, 'AccountingLot._id': lotId };
  var allocationsOnlyThisLot = Object.assign({}, allocationScope, { 'Accountings.0': { $exists: true }, Accountings: { $not: { $elemMatch: { AccountingLotId: { $ne: lotId } } } } });
  var allocationsWithThisLot = Object.assign({}, allocationScope, { 'Accountings.AccountingLotId': lotId });
  var lotAccountingsCount = function (filter) {
    var agg = tenantDb.BudgetAllocation.aggregate([
      { $match: filter },
      { $project: { n: { $size: { $filter: { input: '$Accountings', cond: { $eq: ['$$this.AccountingLotId', lotId] } } } } } },
      { $group: { _id: null, n: { $sum: '$n' } } }
    ]).toArray();
    return agg.length ? agg[0].n : 0;
  };

  print('Lote ' + uuid(lotId) + ' | processamento ' + uuid(processing._id) + ' | competencia ' + processing.Month + '/' + processing.Year + ' | status ' + processing.Status);
  print('Grupo de empresas ' + uuid(companyGroup._id) + ' | ciclo do realizado ' + uuid(realized._id));
  warnings.forEach(function (w) { print('  aviso: ' + w); });

  // 1
  print('1. Controles e travas: ' + (CHARGE_BACK_CONTROLS_LOCKS ? plan.length + ' estorno(s) em ' + controlsCycles.length + ' ciclo(s)' : 'desligado (CHARGE_BACK_CONTROLS_LOCKS = false)') + (stepDone('1-controles-travas') ? ' [ja executado]' : ''));
  plan.forEach(function (p) {
    var first = p.months[0];
    var last = p.months[p.months.length - 1];
    print('     ciclo "' + p.cycle.Name + '" conta ' + uuid(p.accountId) + ' funcionario ' + uuid(p.employeeId) + ': -1 HC e -' + p.salary + ' por mes, ' + first.Month + '/' + first.Year + ' a ' + last.Month + '/' + last.Year);
  });
  if (APPLY && CHARGE_BACK_CONTROLS_LOCKS && plan.length && !stepDone('1-controles-travas')) {
    var accountIds = [];
    plan.forEach(function (p) { if (!accountIds.some(function (id) { return same(id, p.accountId); })) accountIds.push(p.accountId); });
    backup('CheckingAccountControlsLocks', tenantDb.CheckingAccountControlsLocks.find({ _id: { $in: accountIds } }).toArray());
    plan.forEach(function (p) {
      var negativeSalary = NumberDecimal('-' + p.salary);
      p.months.forEach(function (mo) {
        var r = tenantDb.CheckingAccountControlsLocks.updateOne(
          { _id: p.accountId, Months: { $elemMatch: { Month: mo.Month, Year: mo.Year } } },
          { $inc: {
              'Months.$.RealizedHeadCount': NumberInt(-1),
              'Months.$.RealizedSalaryMass': negativeSalary,
              'Months.$.TotalHeadCount': NumberInt(-1),
              'Months.$.TotalSalaryMass': negativeSalary,
              RealizedSalaryMass: negativeSalary,
              TotalSalaryMass: negativeSalary
          } });
        if (r.modifiedCount !== 1) print('     aviso: mes ' + mo.Month + '/' + mo.Year + ' conta ' + uuid(p.accountId) + ' modified=' + r.modifiedCount);
      });
    });
    accountIds.forEach(function (id) {
      var doc = tenantDb.CheckingAccountControlsLocks.findOne({ _id: id });
      var lastMonth = (doc.Months || []).slice().sort(function (a, b) { return (b.Year * 100 + b.Month) - (a.Year * 100 + a.Month); })[0];
      if (lastMonth) tenantDb.CheckingAccountControlsLocks.updateOne({ _id: id }, { $set: { RealizedHeadCount: lastMonth.RealizedHeadCount } });
    });
    markStep('1-controles-travas', { estornos: plan.length, contas: accountIds.length });
    print('     aplicado em ' + accountIds.length + ' conta(s)');
  }

  // 2
  var onlyThisLot = tenantDb.BudgetAllocation.find(allocationsOnlyThisLot).toArray();
  print('2. BudgetAllocation ' + processing.Month + '/' + processing.Year + ' somente com este lote (apagar): ' + onlyThisLot.length + (stepDone('2-apagar-alocacoes') ? ' [ja executado]' : ''));
  if (APPLY && !stepDone('2-apagar-alocacoes')) {
    backup('BudgetAllocation', onlyThisLot);
    var r2 = tenantDb.BudgetAllocation.deleteMany(allocationsOnlyThisLot);
    print('     apagados: ' + r2.deletedCount);
    markStep('2-apagar-alocacoes', { deleted: r2.deletedCount });
  }

  // 3
  var withThisLot = tenantDb.BudgetAllocation.find(allocationsWithThisLot).toArray();
  print('3. BudgetAllocation ' + processing.Month + '/' + processing.Year + ' com Accountings do lote (remover Accountings): ' + withThisLot.length + ' doc(s), ' + lotAccountingsCount(allocationsWithThisLot) + ' Accountings' + (stepDone('3-remover-accountings') ? ' [ja executado]' : ''));
  if (APPLY && !stepDone('3-remover-accountings')) {
    backup('BudgetAllocation', withThisLot);
    var r3 = tenantDb.BudgetAllocation.updateMany(allocationScope, { $pull: { Accountings: { AccountingLotId: lotId } } });
    print('     matched=' + r3.matchedCount + ' modified=' + r3.modifiedCount);
    markStep('3-remover-accountings', { modified: r3.modifiedCount });
  }

  // 4
  var processingIds = tenantDb.AccountingLotProcessingIds.find({ AccountingLotId: lotId }).toArray();
  print('4. AccountingLotProcessingIds do lote (apagar): ' + processingIds.length + (stepDone('4-processing-ids') ? ' [ja executado]' : ''));
  if (APPLY && !stepDone('4-processing-ids')) {
    backup('AccountingLotProcessingIds', processingIds);
    var r4 = tenantDb.AccountingLotProcessingIds.deleteMany({ AccountingLotId: lotId });
    print('     apagados: ' + r4.deletedCount);
    markStep('4-processing-ids', { deleted: r4.deletedCount });
  }

  // 5
  print('5. AccountingLotProcessing ' + processing.Status + ' -> ' + STATUS_CANCELED);
  if (APPLY) {
    backup('AccountingLotProcessing', [processing]);
    var r5 = tenantDb.AccountingLotProcessing.updateOne(processingFilter, { $set: { Status: NumberInt(STATUS_CANCELED), DateUpdated: new Date() } });
    print('     matched=' + r5.matchedCount + ' modified=' + r5.modifiedCount);
    markStep('5-status', { modified: r5.modifiedCount });
  }

  print('=== Conferencia final' + (APPLY ? '' : ' (estado atual, nada foi gravado)') + ' ===');
  print('   Accountings do lote no realizado ' + processing.Month + '/' + processing.Year + ': ' + lotAccountingsCount(allocationsWithThisLot));
  print('   BudgetAllocationAccounting do lote: ' + tenantDb.BudgetAllocationAccounting.countDocuments({ AccountingLotId: lotId }));
  print('   AccountingLotProcessingIds do lote: ' + tenantDb.AccountingLotProcessingIds.countDocuments({ AccountingLotId: lotId }));
  print('   Processamentos que bloqueiam o lote: ' + tenantDb.AccountingLotProcessing.countDocuments({ Active: true, 'AccountingLot._id': lotId, Status: { $in: BLOCKING_STATUSES } }));
  print('   Status do processamento: ' + tenantDb.AccountingLotProcessing.findOne({ _id: processing._id }).Status);
}
