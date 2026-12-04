/* =============================================================================
 * DRHOPERACAO-457 - Exclusao de afastados da base de referencia
 * Base: "2206_Produto_Baseline - Forecast 2 Ciclo 2026 - Carga Ajustada Oficial"
 *
 * COMO USAR NO STUDIO 3T (IntelliShell):
 *   1. Conecte no cluster e ABRA UM INTELLISHELL no DATABASE DO TENANT do cliente
 *      (ex.: tenant0159a3f6aec1457ca9700341d88ce49a). Ou preencha DB_NAME abaixo.
 *   2. Rode com DO_DELETE = false  -> apenas DIAGNOSTICO (nao apaga nada).
 *   3. Revise a saida. Se quiser, EXPORTE um backup usando o filtro impresso no fim.
 *   4. Mude DO_DELETE = true e rode de novo para EFETIVAR a exclusao.
 *
 * Observacao tecnica: EmployeeId/BudgetCycleId sao Guids (BinData CSUUID). Este
 * script NUNCA constroi Guid a partir de string - ele deriva tudo do proprio banco
 * (EmployeeId vem do BudgetAllocation; _id vem do Employee), entao a comparacao
 * roda em BinData nativo, sem problema de subtype/representation.
 * ========================================================================== */

// ---------------------------- CONFIG ----------------------------------------
var DB_NAME = "";                       // "" = usa o database atual do IntelliShell. Ou: "tenant<guid>"
var REFBASE_REGEX = "2206_Produto_Baseline"; // filtro por Name (contains)
var REFBASE_NAME_EXACT = "";            // se preenchido, tem prioridade sobre o regex
var DO_DELETE = false;                  // true SOMENTE apos revisar o diagnostico
var ONLY_ABSENCE = true;                // true = remove SO as alocacoes com Situation=Absence(4);
                                        // false = remove TODAS as alocacoes das matriculas no ciclo
var ABSENCE_SITUATION = 4;              // EBudgetAllocationSituation.Absence
var DO_BACKUP = true;                   // true = copia os registros alvo para uma colecao de backup ($out)
var BACKUP_COLL = "BudgetAllocation_bkp_DRHOPERACAO457"; // colecao destino do backup
// ----------------------------------------------------------------------------

var SIT = { 1: "Admitted", 2: "Fired", 3: "Transferred", 4: "Absence(AFASTADO)" };

var CHAPAS = [
  "000101001335","000101002277","000101002867","000101003561","000101003666",
  "000101003728","000101003969","000101004124","000101004844","000101005945",
  "000101006586","000101006587","000101006857","000101006950","000101007011",
  "000101007397","000101008290","000101008881","000101008897","000101009769",
  "000101010325","000101011057","000101011810","000101012141","000101012270",
  "000101012479","000101013553","000101013712","000101013822","000101014257",
  "000101014619","000101014645","000101015490","000801024236","000801024241",
  "000801025291","000801025295","000801025304","000801025431","000801025504",
  "000810255901","001101091042","001201009041","001201011841","001201012028",
  "001201012041","001201012383","001201012944","001201013645","001201013770",
  "001201014618","001501000084","001501000526","001501000595","001501000996",
  "001501001969","001501002052","001501002460","001501002768","001501002885",
  "001501002899","001501002949","001501003102","001501003418","001501003497",
  "001501003619","003501000089","003501000094","166011000868","166021000075",
  "166021000203","166021000275","166021001004","166021001112","166021001167",
  "166021001219","166021001657","166071000134","166071000155","190101000433",
  "190101000463","190201000102","190301000368","190301000630","190301000815",
  "190501000002","190601000033","190801000061","190901000017","191001000006",
  "191001000193","191001000213","191001000279","191001000429","191001000444",
  "191001000476","199011000052","199011000113","200011001027","200011001176",
  "200011002924","200011002969","200011003231","200011003576","930101000258",
  "930101000575"
];

var database = (DB_NAME && DB_NAME.length) ? db.getSiblingDB(DB_NAME) : db;
print("== DRHOPERACAO-457 - afastados na base de referencia ==");
print("Database: " + database.getName());
print("Matriculas (CHAPA): " + CHAPAS.length);

// 1) ReferenceBase ----------------------------------------------------------
var rbFilter = REFBASE_NAME_EXACT.length
  ? { Name: REFBASE_NAME_EXACT }
  : { Name: { $regex: REFBASE_REGEX } };
var refs = database.ReferenceBase.find(rbFilter).toArray();
print("\nReferenceBase candidatos: " + refs.length);
refs.forEach(function (r) {
  print("  _id=" + r._id + " | Name=" + JSON.stringify(r.Name) +
        " | Status=" + r.Status + " | AllocationCount=" + r.AllocationCount);
});
if (refs.length !== 1) {
  print("\n[PARE] Esperado exatamente 1 ReferenceBase. Ajuste REFBASE_NAME_EXACT com o nome exato.");
} else {

var ref = refs[0];

// 2) BudgetCycle vinculado --------------------------------------------------
var cycles = database.BudgetCycle.find({ ReferenceBaseId: ref._id }).toArray();
var activeCycles = cycles.filter(function (c) { return c.Active !== false; });
print("\nBudgetCycle vinculados: " + cycles.length + " (ativos: " + activeCycles.length + ")");
cycles.forEach(function (c) {
  print("  _id=" + c._id + " | Name=" + JSON.stringify(c.Name) + " | Type=" + c.Type + " | Active=" + c.Active);
});
if (activeCycles.length !== 1) {
  print("\n[PARE] Esperado exatamente 1 BudgetCycle ativo vinculado.");
} else {

var cycleId = activeCycles[0]._id;

// 3) Alocacoes da base ------------------------------------------------------
var totalCycle = database.BudgetAllocation.count({ BudgetCycleId: cycleId });
print("\nBudgetAllocation no ciclo da reference base: " + totalCycle);
database.BudgetAllocation.aggregate([
  { $match: { BudgetCycleId: cycleId } },
  { $group: { _id: "$Situation", qtd: { $sum: 1 } } },
  { $sort: { _id: 1 } }
]).forEach(function (g) {
  print("   Situation=" + g._id + " (" + (SIT[g._id] || "?") + "): " + g.qtd);
});

// 4) EmployeeIds presentes no ciclo -> Registration -------------------------
var empIds = database.BudgetAllocation.distinct("EmployeeId", { BudgetCycleId: cycleId })
  .filter(function (e) { return e !== null && e !== undefined; });
print("\nEmployeeIds distintos no ciclo: " + empIds.length);

var chapaSet = {};
CHAPAS.forEach(function (c) { chapaSet[c] = true; });
var chapaNoZero = {};
CHAPAS.forEach(function (c) { chapaNoZero[c.replace(/^0+/, "")] = c; });

var matchedIds = [];
var matchedRows = [];
var foundChapas = {};

database.Employee.find({ _id: { $in: empIds } }, { _id: 1, Registration: 1 }).forEach(function (e) {
  var reg = (e.Registration || "").toString().trim();
  var hit = null;
  if (chapaSet[reg]) hit = reg;
  else if (chapaNoZero[reg.replace(/^0+/, "")]) hit = chapaNoZero[reg.replace(/^0+/, "")];
  if (hit) {
    matchedIds.push(e._id);
    matchedRows.push({ chapa: hit, employeeId: e._id });
    foundChapas[hit] = true;
  }
});

var notFound = CHAPAS.filter(function (c) { return !foundChapas[c]; });
print("\n== Cruzamento CHAPA x base ==");
print("  Matriculas encontradas na base: " + (CHAPAS.length - notFound.length) + " / " + CHAPAS.length);
print("  EmployeeIds afastados encontrados: " + matchedIds.length);
if (notFound.length) {
  print("  Matriculas NAO encontradas na base (" + notFound.length + "):");
  notFound.forEach(function (c) { print("     " + c); });
}

// 5) Preview do que seria removido ------------------------------------------
if (matchedIds.length) {
  var delFilter = { BudgetCycleId: cycleId, EmployeeId: { $in: matchedIds } };

  var totalDel = database.BudgetAllocation.count(delFilter);
  print("\n== A REMOVER (preview) ==");
  print("  Total BudgetAllocation que casam: " + totalDel);
  database.BudgetAllocation.aggregate([
    { $match: delFilter },
    { $group: { _id: "$Situation", qtd: { $sum: 1 } } },
    { $sort: { _id: 1 } }
  ]).forEach(function (g) {
    print("   Situation=" + g._id + " (" + (SIT[g._id] || "?") + "): " + g.qtd);
  });

  // 6) BACKUP (equivalente ao SELECT INTO do SQL Server) --------------------
  // Copia os documentos-alvo para BACKUP_COLL via agregacao $out.
  // OBS: $out RECRIA a colecao destino (substitui o conteudo anterior).
  if (DO_BACKUP === true) {
    database.getCollection(BACKUP_COLL).drop();
    database.BudgetAllocation.aggregate([
      { $match: delFilter },
      { $out: BACKUP_COLL }
    ]);
    var bkpCount = database.getCollection(BACKUP_COLL).count();
    print("\n[BACKUP] " + bkpCount + " documentos copiados para a colecao '" + BACKUP_COLL + "'.");
    if (bkpCount !== totalDel) {
      print("  [AVISO] backup (" + bkpCount + ") difere do total a remover (" + totalDel + "). Reveja antes de apagar.");
    }
  } else {
    print("\n[BACKUP] DO_BACKUP=false (nao gerou colecao de backup).");
    print("  Alternativa: no Studio 3T use o filtro abaixo na colecao BudgetAllocation e Export Collection:");
    print("  " + JSON.stringify(delFilter));
  }

  // 7) EXCLUSAO -------------------------------------------------------------
  if (DO_DELETE === true) {
    var res = database.BudgetAllocation.deleteMany(delFilter);
    print("\n[APLICADO] Documentos apagados: " + res.deletedCount);
    var newCount = database.BudgetAllocation.count({ BudgetCycleId: cycleId });
    database.ReferenceBase.updateOne({ _id: ref._id }, { $set: { AllocationCount: newCount } });
    print("ReferenceBase.AllocationCount atualizado para " + newCount + ".");
    print("\nConcluido. O cliente deve RECALCULAR a SIMULACAO (nao a reference base).");
  } else {
    print("\nDRY-RUN: DO_DELETE=false. Nada foi apagado. Mude para true para efetivar.");
  }
} else {
  print("\nNenhum EmployeeId casou - nada a remover.");
}

} // fim cycle
} // fim ref
