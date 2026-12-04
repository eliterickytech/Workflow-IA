/* ============================================================================
 * TEMPLATE - Export do Painel de Acompanhamento (Studio 3T / mongosh)
 * ----------------------------------------------------------------------------
 * Use SEMPRE este template para gerar dados do "Painel de Acompanhamento" sob
 * demanda (trabalho de excecao / Apoio). Reproduz o formato EXATO do export .CSV
 * da rotina MonitoringPanel (entregue na DRHOPERACAO-212; 1a execucao avulsa na
 * DRHOPERACAO-479). Convencao: o que muda entre issues e a pasta de saida
 * (OUTPUT_DIR) + os GUIDs/tenant da SECAO B.
 *
 * ANTES DE RODAR, substituir os placeholders:
 *   - {ISSUE}         -> codigo da issue (ex.: DRHOPERACAO-479) no OUTPUT_DIR
 *   - DB_NAME         -> tenant do cliente (ou "" para o database atual)
 *   - companyGroupId  -> CSUUID do grupo de empresa
 *   - budgetCycleId   -> CSUUID do ciclo confirmado (use a SECAO A se nao souber)
 *
 * Reproduz o export .CSV da rotina MonitoringPanel entregue na DRHOPERACAO-212
 * (worker-product) e GRAVA O ARQUIVO .CSV direto na pasta da atividade
 * (data/{{SLUG}}/out/{ISSUE}), no padrao dos demais scripts de execucao
 * (ver DRHOPERACAO-229/01-export-cadastro-pacotes.js).
 *
 * Lista: colaboradores SEM orcamento alocado = com alocacao no ciclo de
 * planejamento, mas SEM alocacao em nenhum ciclo de gestor (isPlanningOnly).
 *
 * COMO USAR no Studio 3T:
 *   1. Abrir uma "IntelliShell" conectada ao banco do produto hr-peoplebudget
 *      (no database/tenant correto, ou preencher DB_NAME na SECAO B).
 *   2. (Opcional) Rodar a SECAO A para descobrir CompanyGroupId + BudgetCycleId.
 *   3. Preencher os dois GUIDs na SECAO B (CSUUID("...")).
 *   4. Selecionar da SECAO B ate o fim e executar (F5 / Run).
 *   5. O .CSV e gravado em OUTPUT_DIR; o caminho final e impresso no console.
 *
 * FIDELIDADE ao codigo de origem:
 *   - Colecoes, campos, lookups e filtro isPlanningOnly identicos ao
 *     BudgetAllocationReadOnlyRepository.GetEmployeesWithoutAllocatedBudgetToExport.
 *   - 13 colunas na ordem do ComposeFileMonitoringPanel.
 *   - Delimitador ';' e encoding UTF-8 com BOM (StorageService usa
 *     string.Join(";", row) + Encoding.UTF8). GUIDs em CSharpLegacy -> CSUUID().
 *   - Situacao: DismissalDate == null -> "Admitido", senao -> "Demitido".
 *   Diferencas propositais: sem paginacao (resultado completo) e $sort por Nome.
 *
 * ENCODING: arquivo salvo em UTF-8. As linhas escritas levam BOM (U+FEFF) para o
 * Excel pt-BR exibir os acentos do cabecalho corretamente.
 *
 * REQUISITO: o Studio 3T precisa rodar na maquina onde OUTPUT_DIR existe e ter
 * permissao de escrita (require('fs')). Ajuste OUTPUT_DIR se rodar em outra maquina.
 * ========================================================================== */


/* ============================================================================
 * SECAO A - DESCOBERTA (rodar isolado, se nao souber os GUIDs)
 * Busque o PLANEJAMENTO pelo nome que aparece na tela (seletor de ciclo).
 * Esse nome ("Forecast 2 Ciclo 2026 - Oficial" etc.) e o SimulationPlanning.Name.
 * As linhas com Status=4 (Released) + Active=true sao as exportaveis: copie
 * CompanyGroupId + BudgetCycleId para a SECAO B. Ajuste o trecho do $regex.
 * ========================================================================== */
// db.getCollection("SimulationPlanning").find(
//   { Active: true, Name: { $regex: "NOME DO CICLO", $options: "i" } },
//   { _id: 1, Name: 1, CompanyGroupId: 1, BudgetCycleId: 1, Status: 1 }
// );


/* ============================================================================
 * SECAO B - INPUTS (PREENCHER)
 * ========================================================================== */
// "" = usa o database atual do IntelliShell. Ou informe o tenant: "tenant<guid>".
var DB_NAME = "";

// CompanyGroupId do grupo de empresa (exportQueue.Filter.CompanyGroupId)
var companyGroupId = CSUUID("00000000-0000-0000-0000-000000000000");

// BudgetCycleId do ciclo selecionado na tela / confirmado no Jira
// (exportQueue.BudgetCycleId -> SimulationPlanning.BudgetCycleId)
var budgetCycleId = CSUUID("00000000-0000-0000-0000-000000000000");

// Filtros opcionais da tela (deixe [] para exportar tudo, como no caso comum).
var filterEmployerIds      = []; // -> BudgetAllocation.EmployerId
var filterEstablishmentIds = []; // -> BudgetAllocation.EstablishmentId
var filterCostCenterIds    = []; // -> BudgetAllocation.CostCenterEmployeeId
var filterAccountItemIds   = []; // -> BudgetAllocation.AccountingItemId
var filterValueClassIds    = []; // -> BudgetAllocation.ValueClassId

// Pasta de saida do .CSV (= pasta da atividade). Trocar {ISSUE}. Sem barra no fim.
var OUTPUT_DIR = "data/{{SLUG}}/out/{ISSUE}"; // Pasta de saida (relativa a raiz do hub). Substituir {{SLUG}} e {ISSUE}


/* ============================================================================
 * SECAO C - RESOLUCAO DOS CICLOS (espelha ResolveMonitoringPanelCycles)
 * ========================================================================== */
var database = (DB_NAME && DB_NAME.length) ? db.getSiblingDB(DB_NAME) : db;
print("== DRHOPERACAO-479 - Export Painel de Acompanhamento ==");
print("Database: " + database.getName());

var planning = database.getCollection("SimulationPlanning").findOne({
  Active: true,
  CompanyGroupId: companyGroupId,
  BudgetCycleId: budgetCycleId,
  Status: 4 // ESimulationPlanningStatus.Released
});
if (!planning) {
  throw new Error("Nenhum SimulationPlanning Released (Status=4) para companyGroupId + budgetCycleId. Confira a SECAO B / SECAO A.");
}

var cyclePlanning = database.getCollection("BudgetCycle").findOne({
  Active: true,
  SimulationPlanningId: planning._id // BudgetCycle usa UM 'n'
});
if (!cyclePlanning) {
  throw new Error("Nenhum BudgetCycle ativo com SimulationPlanningId = " + planning._id + " (ciclo de planejamento nao localizado).");
}
var planningCycleId = cyclePlanning._id;

// CICLOS DE GESTOR - resolucao FIEL A TELA
// (GetAllSimulationManagementWithCycleIdsBySimulationPlanningIdAsync no management).
//  1) simulacoes de gestor do planejamento, Status in {Simulado(3),Liberado(4),Aprovado(5)} + ForApproval=true;
//  2) o ciclo de cada simulacao = BudgetCycle._id onde SimulationManagementId == simulacao._id.
// ATENCAO: NAO usar SimulationManagement.BudgetCycleId. Esse campo e a origem, NAO casa com as
// alocacoes do gestor -> a exclusao isPlanningOnly falha e o export traz o universo inteiro
// (bug confirmado no diagnostico DRHOPERACAO-479: dava 11.404 em vez de 4.957 da tela). O export
// oficial do worker tem esse mesmo bug; aqui seguimos a TELA de proposito.
// SimulationManagement usa DOIS 'n' (SimulationPlaninngId) - typo real do schema.
// .toArray() ANTES do .map(): no mongosh, cursor.map() devolve cursor (lazy), nao array.
var managerSimIds = database.getCollection("SimulationManagement").find(
  { Active: true, SimulationPlaninngId: planning._id, Status: { $in: [3, 4, 5] }, ForApproval: true },
  { _id: 1 }
).toArray().map(function (x) { return x._id; });

var managerCycles = database.getCollection("BudgetCycle").find(
  { SimulationManagementId: { $in: managerSimIds } },
  { _id: 1 }
).toArray().map(function (x) { return x._id; });

print("planning resolvido: OK | planningCycle resolvido: OK");
print("manager sims (n) = " + managerSimIds.length + " | managerCycles (n) = " + managerCycles.length);


/* ============================================================================
 * SECAO D - PIPELINE (espelha BuildEmployeesWithoutAllocatedBudgetCorePipeline
 *           + GetEmployeesWithoutAllocatedBudgetToExport)
 * ========================================================================== */
var matchStage = {
  Active: true,
  Type: 1, // EBudgetAllocationType.Employee
  $or: [
    { BudgetCycleId: planningCycleId },
    { BudgetCycleId: { $in: managerCycles } }
  ]
};
if (filterEmployerIds.length)      { matchStage.EmployerId           = { $in: filterEmployerIds }; }
if (filterEstablishmentIds.length) { matchStage.EstablishmentId      = { $in: filterEstablishmentIds }; }
if (filterCostCenterIds.length)    { matchStage.CostCenterEmployeeId = { $in: filterCostCenterIds }; }
if (filterAccountItemIds.length)   { matchStage.AccountingItemId     = { $in: filterAccountItemIds }; }
if (filterValueClassIds.length)    { matchStage.ValueClassId         = { $in: filterValueClassIds }; }

var pipeline = [
  { $match: matchStage },

  { $group: {
      _id: "$EmployeeId",
      CarrierLevelId:   { $first: "$CarrierLevelId" },
      EmployerId:       { $first: "$EmployerId" },
      FunctionId:       { $first: "$FunctionId" },
      EstablishmentId:  { $first: "$EstablishmentId" },
      CostCenterId:     { $first: "$CostCenterEmployeeId" },
      AccountingItemId: { $first: "$AccountingItemId" },
      ValueClassId:     { $first: "$ValueClassId" },
      budgetCycles:     { $addToSet: "$BudgetCycleId" }
  }},

  { $addFields: {
      isPlanningOnly: {
        $and: [
          { $in: [ planningCycleId, "$budgetCycles" ] },
          { $not: { $anyElementTrue: { $map: {
              input: managerCycles,
              as: "managerId",
              in: { $in: [ "$$managerId", "$budgetCycles" ] }
          }}}}
        ]
      }
  }},

  { $match: { isPlanningOnly: true } },

  // Employee (com Person aninhado)
  { $lookup: {
      from: "Employee",
      let: { employeeId: "$_id" },
      pipeline: [
        { $match: { $expr: { $eq: [ "$_id", "$$employeeId" ] } } },
        { $lookup: {
            from: "Person",
            let: { personId: "$PersonId" },
            pipeline: [
              { $match: { $expr: { $eq: [ "$_id", "$$personId" ] } } },
              { $limit: 1 }
            ],
            as: "Person"
        }},
        { $limit: 1 }
      ],
      as: "Employee"
  }},
  { $lookup: { from: "Employer",       localField: "EmployerId",       foreignField: "_id", as: "Employer" } },
  { $lookup: { from: "Establishment",  localField: "EstablishmentId",  foreignField: "_id", as: "Establishment" } },
  { $lookup: { from: "CostCenter",     localField: "CostCenterId",     foreignField: "_id", as: "CostCenter" } },
  { $lookup: { from: "AccountingItem", localField: "AccountingItemId", foreignField: "_id", as: "AccountingItem" } },
  { $lookup: { from: "ValueClass",     localField: "ValueClassId",     foreignField: "_id", as: "ValueClass" } },
  { $lookup: { from: "Function",       localField: "FunctionId",       foreignField: "_id", as: "Function" } },

  // Projecao final (campos ASCII; o cabecalho PT e aplicado na montagem do CSV).
  // Situacao = Admitido (sem DismissalDate) / Demitido (com DismissalDate).
  { $project: {
      _id: 0,
      Registration:              { $first: "$Employee.Registration" },
      Name:                      { $first: { $first: "$Employee.Person.Name" } },
      Situacao: { $cond: [ { $eq: [ { $ifNull: [ { $first: "$Employee.DismissalDate" }, null ] }, null ] }, "Admitido", "Demitido" ] },
      Function:                  { $first: "$Function.Name" },
      Employer:                  { $first: "$Employer.Name" },
      EstablishmentMaskedNumber: { $first: "$Establishment.Identification.Masked" },
      Establishment:             { $first: "$Establishment.BusinessName" },
      CostCenterCode:            { $first: "$CostCenter.Code" },
      CostCenter:                { $first: "$CostCenter.Name" },
      AccountingItemNumber:      { $first: "$AccountingItem.Number" },
      AccountingItem:            { $first: "$AccountingItem.Name" },
      ValueClassNumber:          { $first: "$ValueClass.Number" },
      ValueClass:                { $first: "$ValueClass.Name" }
  }},

  { $sort: { Name: 1 } }
];

var rows = database.getCollection("BudgetAllocation").aggregate(pipeline, { allowDiskUse: true }).toArray();
print("Linhas geradas: " + rows.length);


/* ============================================================================
 * SECAO E - GERAR O .CSV (delimitador ';', UTF-8 BOM, mesmas 13 colunas)
 * ========================================================================== */
// [cabecalho PT exibido no CSV, campo retornado pelo pipeline]
var COLUMNS = [
  ["Matrícula",                          "Registration"],
  ["Nome",                                    "Name"],
  ["Situação",                          "Situacao"],
  ["Função",                              "Function"],
  ["Empresa",                                 "Employer"],
  ["Nº Inscrição do estabelecimento", "EstablishmentMaskedNumber"],
  ["Estabelecimento",                         "Establishment"],
  ["Código centro de custo",             "CostCenterCode"],
  ["Centro de custo",                         "CostCenter"],
  ["Código do item",                     "AccountingItemNumber"],
  ["Item contábil",                      "AccountingItem"],
  ["Código da classe",                   "ValueClassNumber"],
  ["Classe de valor",                         "ValueClass"]
];

var DELIM = ";";
var EOL = "\r\n";

// Worker nao escapa valores; aqui apenas higienizamos delimitador/quebras para
// nao deslocar colunas caso algum nome contenha ';' ou quebra de linha.
function cell(v) {
  if (v === null || v === undefined) { return ""; }
  return String(v).replace(/[\r\n;]+/g, " ").trim();
}

var headerLine = COLUMNS.map(function (c) { return c[0]; }).join(DELIM);
var dataLines = rows.map(function (row) {
  return COLUMNS.map(function (c) { return cell(row[c[1]]); }).join(DELIM);
});

// BOM UTF-8 (U+FEFF) para o Excel pt-BR reconhecer os acentos do cabecalho.
var BOM = String.fromCharCode(0xFEFF);
var csv = BOM + [headerLine].concat(dataLines).join(EOL) + EOL;

var fs = require("fs");
function pad2(n) { return (n < 10 ? "0" : "") + n; }
var now = new Date();
var stamp = pad2(now.getDate()) + pad2(now.getMonth() + 1) + now.getFullYear() +
            "_" + pad2(now.getHours()) + pad2(now.getMinutes()) + pad2(now.getSeconds());

if (!fs.existsSync(OUTPUT_DIR)) { fs.mkdirSync(OUTPUT_DIR, { recursive: true }); }
var outputFile = OUTPUT_DIR + "\\Painel_Acompanhamento_" + stamp + ".csv";

if (rows.length > 0) {
  fs.writeFileSync(outputFile, csv);
  print("CSV salvo com sucesso (" + rows.length + " linhas): " + outputFile);
} else {
  print("Resultado vazio - nenhum colaborador sem orcamento alocado. Arquivo NAO gerado.");
}
