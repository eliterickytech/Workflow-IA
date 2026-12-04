// =====================================================================
// DRHOPERACAO-XXXX — Extracao de Tabelas e Indices (mongosh)
// =====================================================================
// Uso: rodar via mongosh contra o banco do ecossistema HR-PeopleBudget.
// Gera um CSV (separador ";") em data/hr-peoplebudget/out/DRHOPERACAO-XXXX/tabelas-indices-yyyy-MM-dd.csv
//
// Base: .ai/hr-peoplebudget/templates/extracao-tabelas-indices-template.js
// CompanyGroupId: 2CD1D1F5-7CF3-4960-98C7-A870D769094E
// Rodar via Studio 3T / mongosh contra o ambiente de PRODUCAO.
// A pasta de saida (variavel directory) e criada automaticamente se nao existir:
// basta trocar DRHOPERACAO-XXXX pelo codigo da atividade.
// =====================================================================

var array = db.getCollection("TableIndexComposition").aggregate([

  /* 1: Filtro inicial */
  {
    $match: {
      Active: true,
//      TableIndexId: CSUUID("46E30267-B4F3-490A-A43C-A2DBE34CEB60")
    }
  },

  /* 2: Lookup TableIndex */
  {
    $lookup: {
      from: "TableIndex",
      localField: "TableIndexId",
      foreignField: "_id",
      as: "TableIndex"
    }
  },
  { $unwind: "$TableIndex" },

  /* 3: Match CompanyGroup */
  {
    $match: {
      "TableIndex.CompanyGroupId": CSUUID("2CD1D1F5-7CF3-4960-98C7-A870D769094E")
    }
  },

  /* 4: Lookup PurposeTable */
  {
    $lookup: {
      from: "PurposeTable",
      localField: "TableIndex.PurposeTableId",
      foreignField: "_id",
      as: "PurposeTable"
    }
  },
  { $unwind: "$PurposeTable" },

  /* 5: Lookups por ReferenceIds */
  { $lookup: { from: "Function",          localField: "ReferenceIds", foreignField: "_id", as: "FunctionRef" } },
  { $lookup: { from: "CostCenter",        localField: "ReferenceIds", foreignField: "_id", as: "CostCenterRef" } },
  { $lookup: { from: "Department",        localField: "ReferenceIds", foreignField: "_id", as: "DepartmentRef" } },
  { $lookup: { from: "Employer",          localField: "ReferenceIds", foreignField: "_id", as: "EmployerRef" } },
  { $lookup: { from: "Establishment",     localField: "ReferenceIds", foreignField: "_id", as: "EstablishmentRef" } },
  { $lookup: { from: "BenefitPlan",       localField: "ReferenceIds", foreignField: "_id", as: "BenefitPlanRef" } },
  { $lookup: { from: "Syndicate",         localField: "ReferenceIds", foreignField: "_id", as: "SyndicateRef" } },
  { $lookup: { from: "EmployeeCategory",  localField: "ReferenceIds", foreignField: "_id", as: "EmployeeCategoryRef" } },
  { $lookup: { from: "CarrierLevel",      localField: "ReferenceIds", foreignField: "_id", as: "CarrierLevelRef" } },

  /* 6: Projecao principal (1 linha por composicao) */
  {
    $project: {
      _id: 0,

      TableIndexName: "$TableIndex.Name",

      Category: {
        $switch: {
          branches: [
            { case: { $eq: ["$TableIndex.Category", 1] }, then: "Colaborador" },
            { case: { $eq: ["$TableIndex.Category", 2] }, then: "Empresa" }
          ],
          default: ""
        }
      },

      PurposeTableName: "$PurposeTable.Name",

      Reference: {
        $switch: {
          branches: [
            { case: { $eq: ["$TableIndex.Reference", 1] }, then: "Função" },
            { case: { $eq: ["$TableIndex.Reference", 2] }, then: "Centro de custo" },
            { case: { $eq: ["$TableIndex.Reference", 3] }, then: "Departamento" },
            { case: { $eq: ["$TableIndex.Reference", 4] }, then: "FormulaDefinition" },
            { case: { $eq: ["$TableIndex.Reference", 5] }, then: "Empresa" },
            { case: { $eq: ["$TableIndex.Reference", 6] }, then: "Estabelecimento" },
            { case: { $eq: ["$TableIndex.Reference", 7] }, then: "Plano de benefícios" },
            { case: { $eq: ["$TableIndex.Reference", 8] }, then: "Sindicato" },
            { case: { $eq: ["$TableIndex.Reference", 9] }, then: "Código da categoria" },
            { case: { $eq: ["$TableIndex.Reference", 10] }, then: "Nível de carreira" }
          ],
          default: ""
        }
      },

      /* ReferenceDescription */
      ReferenceDescription: {
        $reduce: {
          input: {
            $switch: {
              branches: [
                { case: { $eq: ["$TableIndex.Reference", 1] },  then: { $map: { input: "$FunctionRef",         as: "x", in: { $concat: ["$$x.Code", " - ", "$$x.Name"] } } } },
                { case: { $eq: ["$TableIndex.Reference", 2] },  then: { $map: { input: "$CostCenterRef",       as: "x", in: { $concat: ["$$x.Code", " - ", "$$x.Name"] } } } },
                { case: { $eq: ["$TableIndex.Reference", 3] },  then: { $map: { input: "$DepartmentRef",       as: "x", in: { $concat: ["$$x.Code", " - ", "$$x.Name"] } } } },
                { case: { $eq: ["$TableIndex.Reference", 5] },  then: { $map: { input: "$EmployerRef",         as: "x", in: "$$x.Name" } } },
                { case: { $eq: ["$TableIndex.Reference", 6] },  then: { $map: { input: "$EstablishmentRef",    as: "x", in: "$$x.BusinessName" } } },
                { case: { $eq: ["$TableIndex.Reference", 7] },  then: { $map: { input: "$BenefitPlanRef",      as: "x", in: "$$x.SupplierName" } } },
                { case: { $eq: ["$TableIndex.Reference", 8] },  then: { $map: { input: "$SyndicateRef",        as: "x", in: "$$x.Name" } } },
                { case: { $eq: ["$TableIndex.Reference", 9] },  then: { $map: { input: "$EmployeeCategoryRef", as: "x", in: "$$x.Description" } } },
                { case: { $eq: ["$TableIndex.Reference", 10] }, then: { $map: { input: "$CarrierLevelRef",     as: "x", in: { $concat: ["$$x.Code", " - ", "$$x.Name"] } } } }
              ],
              default: []
            }
          },
          initialValue: "",
          in: {
            $cond: [
              { $eq: ["$$value", ""] },
              "$$this",
              { $concat: ["$$value", ", ", "$$this"] }
            ]
          }
        }
      },

      StartDate: "$TableIndex.StartDate",
	  EndDate: { $ifNull: ["$TableIndex.EndDate", ""] },

      /* Status */
      Status: {
        $reduce: {
          input: {
            $filter: {
              input: [
                { $cond: [{ $in: [1, "$Status"] }, "Ativos", null] },
                { $cond: [{ $in: [2, "$Status"] }, "Dependentes", null] },
                { $cond: [{ $in: [3, "$Status"] }, "Vagas", null] }
              ],
              as: "i",
              cond: { $ne: ["$$i", null] }
            }
          },
          initialValue: "",
          in: {
            $cond: [
              { $eq: ["$$value", ""] },
              "$$this",
              { $concat: ["$$value", ", ", "$$this"] }
            ]
          }
        }
      },

      /* EmployeeCategories */
      EmployeeCategories: {
        $reduce: {
          input: {
            $filter: {
              input: [
                { $cond: [{ $in: [1, "$EmployeeCategories"] }, "CLT", null] },
                { $cond: [{ $in: [2, "$EmployeeCategories"] }, "Estágio", null] },
                { $cond: [{ $in: [3, "$EmployeeCategories"] }, "Sem vínculo", null] }
              ],
              as: "i",
              cond: { $ne: ["$$i", null] }
            }
          },
          initialValue: "",
          in: {
            $cond: [
              { $eq: ["$$value", ""] },
              "$$this",
              { $concat: ["$$value", ", ", "$$this"] }
            ]
          }
        }
      },

      /* ReferenceBenefitPlanCodes */
      ReferenceBenefitPlanCodes: {
        $cond: [
          { $gt: [{ $size: { $ifNull: ["$ReferenceBenefitPlanCodes", []] } }, 0] },
          {
            $reduce: {
              input: "$ReferenceBenefitPlanCodes",
              initialValue: "",
              in: {
                $cond: [
                  { $eq: ["$$value", ""] },
                  "$$this",
                  { $concat: ["$$value", ", ", "$$this"] }
                ]
              }
            }
          },
          ""
        ]
      },

      /* Calculation / Range (texto) */
      CalculationType: {
        $switch: {
          branches: [
            { case: { $eq: ["$CalculationType", 1] }, then: "Valor" },
            { case: { $eq: ["$CalculationType", 2] }, then: "Percentual" },
            { case: { $eq: ["$CalculationType", 3] }, then: "Faixa" }
          ],
          default: ""
        }
      },

      CalculationValue: { $ifNull: ["$CalculationValue", ""] },

      RangeType: {
        $switch: {
          branches: [
            { case: { $eq: ["$RangeType", 1] }, then: "Idade" },
            { case: { $eq: ["$RangeType", 2] }, then: "Salário Base" }
          ],
          default: ""
        }
      },

      RangeCalculationType: {
        $switch: {
          branches: [
            { case: { $eq: ["$RangeCalculationType", 1] }, then: "Inteiro" },
            { case: { $eq: ["$RangeCalculationType", 2] }, then: "Valor" },
            { case: { $eq: ["$RangeCalculationType", 3] }, then: "Percentual" }
          ],
          default: ""
        }
      },

      Ranges: { $ifNull: ["$Ranges", []] },

    ReferenceBenefitPlanName: {
      $reduce: {
        input: {
          $filter: {
            input: {
              $map: {
                input: { $ifNull: ["$BenefitPlanRef", []] },
                as: "bp",
                in: {
                  $filter: {
                    input: { $ifNull: ["$$bp.Plans", []] },
                    as: "plan",
                    cond: {
                      $in: [
                        "$$plan.Code",
                        { $ifNull: ["$ReferenceBenefitPlanCodes", []] }
                      ]
                    }
                  }
                }
              }
            },
            as: "matchedPlans",
            cond: { $gt: [{ $size: "$$matchedPlans" }, 0] }
          }
        },
        initialValue: "",
        in: {
          $cond: [
            { $eq: ["$$value", ""] },
            { $arrayElemAt: ["$$this.Name", 0] },
            { $concat: ["$$value", ", ", { $arrayElemAt: ["$$this.Name", 0] }] }
          ]
        }
      }
    }

    }
  },

  /* 7: Explode Ranges */
  {
    $unwind: {
      path: "$Ranges",
      preserveNullAndEmptyArrays: true
    }
  },

  /* 8: Projecao final (1 linha por faixa) */
  {
    $project: {
      "Nome da tabela/índice": "$TableIndexName",
      "Categoria": "$Category",
      "Finalidade": "$PurposeTableName",
      "Referência": "$Reference",
      "Itens referência": "$ReferenceDescription",
      "Código planos de benefícios": "$ReferenceBenefitPlanCodes",
      "Nome planos de benefícios": "$ReferenceBenefitPlanName",
      "Situação": "$Status",
      "Categoria do colaborador": "$EmployeeCategories",
      "Tipo de cálculo": "$CalculationType",
      "Valor": { $ifNull: [ { $toString: "$CalculationValue" }, "" ] },
      "Faixa": "$RangeType",
      "Tipo de cálculo da faixa": "$RangeCalculationType",
      "Vigência inicial": "$StartDate",
      "Vigência final": "$EndDate",
      "Faixa inicial": { $ifNull: [ { $toString: "$Ranges.Start" }, "" ] },
      "Faixa final": { $ifNull: [ { $toString: "$Ranges.End" }, "" ] },
      "Valor faixa": { $ifNull: [ { $toString: "$Ranges.Value" }, "" ] }
    }
  }
]).toArray();
var fs = require('fs');
var path = require('path');
if (array.length > 0) {
var json = array;
var fields = Object.keys(json[0]);
var replacer = function (key, value) { return value === null ? '' : value };
var csv = json.map(function (row) {
return fields.map(function (fieldName) {
return JSON.stringify(row[fieldName], replacer);
}).join(';');
});
csv.unshift(fields.join(';')); // adiciona o header
csv = csv.join('\r\n');
// Define o diretorio e o nome do arquivo
// Saida da DRHOPERACAO-XXX
var directory = 'C:/Projetos/hr-workflow-ai/data/hr-peoplebudget/out/DRHOPERACAO-XXX'; // path.join normaliza para Windows
// Nome do arquivo: tabelas-indices-yyyy-MM-dd.csv (data local da execucao)
var now = new Date();
var pad2 = function (n) { return (n < 10 ? '0' : '') + n; };
var fileName = 'tabelas-indices-' + now.getFullYear() + '-' + pad2(now.getMonth() + 1) + '-' + pad2(now.getDate()) + '.csv';
var filePath = path.join(directory, fileName); // Cria o caminho completo do arquivo
// Cria o diretorio (e os pais) caso nao exista
if (!fs.existsSync(directory)) {
fs.mkdirSync(directory, { recursive: true });
}
// Salva o CSV no diretorio especificado
fs.writeFileSync(filePath, csv);
print(`CSV salvo com sucesso no arquivo '${filePath}'.`);
}
else {
print("Result is Empty");
}
