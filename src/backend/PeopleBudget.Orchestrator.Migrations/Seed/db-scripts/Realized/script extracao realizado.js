var array = db.getCollection("BudgetAllocation").aggregate([

  // 1️⃣ Filtro inicial
  {
    $match: {
      "BudgetCycleId": CSUUID("1FBB9960-CFED-4549-99FE-6E4C07142EE7"),
//      "EmployeeId": CSUUID("FC012210-08BD-46DA-92AE-DC4C3DA965B9"),
      "YearMonth": NumberInt(202601)
    }
  },

  // 2️⃣ Lookup Employee
  {
    $lookup: {
      from: "Employee",
      localField: "EmployeeId",
      foreignField: "_id",
      as: "Employee"
    }
  },
  { $unwind: "$Employee" },

  // 3️⃣ Lookup Employer (via Employee)
  {
    $lookup: {
      from: "Employer",
      localField: "Employee.EmployerId",
      foreignField: "_id",
      as: "Employer"
    }
  },
  { $unwind: "$Employer" },

//  // 4️⃣ Lookup CostCenter Funcionário
//  {
//    $lookup: {
//      from: "CostCenter",
//      localField: "CostCenterEmployeeId",
//      foreignField: "_id",
//      as: "CostCenterEmployee"
//    }
//  },
//  { $unwind: { path: "$CostCenterEmployee", preserveNullAndEmptyArrays: true } },
//
//  // 5️⃣ Lookup AccountingItem Funcionário
//  {
//    $lookup: {
//      from: "AccountingItem",
//      localField: "AccountingItemEmployeeId",
//      foreignField: "_id",
//      as: "AccountingItemEmployee"
//    }
//  },
//  { $unwind: { path: "$AccountingItemEmployee", preserveNullAndEmptyArrays: true } },
//
//  // 6️⃣ Lookup ValueClass Funcionário
//  {
//    $lookup: {
//      from: "ValueClass",
//      localField: "ValueClassEmployeeId",
//      foreignField: "_id",
//      as: "ValueClassEmployee"
//    }
//  },
//  { $unwind: { path: "$ValueClassEmployee", preserveNullAndEmptyArrays: true } },

  // 7️⃣ Lookup CostCenter Lançamento
  {
    $lookup: {
      from: "CostCenter",
      localField: "CostCenterId",
      foreignField: "_id",
      as: "CostCenter"
    }
  },
  { $unwind: { path: "$CostCenter", preserveNullAndEmptyArrays: true } },

  // 8️⃣ Lookup AccountingItem Lançamento
  {
    $lookup: {
      from: "AccountingItem",
      localField: "AccountingItemId",
      foreignField: "_id",
      as: "AccountingItem"
    }
  },
  { $unwind: { path: "$AccountingItem", preserveNullAndEmptyArrays: true } },

  // 9️⃣ Lookup ValueClass Lançamento
  {
    $lookup: {
      from: "ValueClass",
      localField: "ValueClassId",
      foreignField: "_id",
      as: "ValueClass"
    }
  },
  { $unwind: { path: "$ValueClass", preserveNullAndEmptyArrays: true } },

  // 🔟 Unwind Accountings
  {
    $unwind: {
      path: "$Accountings",
      preserveNullAndEmptyArrays: true
    }
  },
  
  { $match : { "Accountings.LedgerAccountId" : { "$ne" : CSUUID("00000000-0000-0000-0000-000000000000") } } },

  // 1️⃣1️⃣ Lookup LedgerAccount
  {
    $lookup: {
      from: "LedgerAccount",
      localField: "Accountings.LedgerAccountId",
      foreignField: "_id",
      as: "LedgerAccount"
    }
  },
  { $unwind: { path: "$LedgerAccount", preserveNullAndEmptyArrays: true } },

  // 1️⃣2️⃣ Projeção final achatada
  {
    $project: {
      _id: 0,

      "Empresa": "$Employer.LegalName",
      "Matrícula": "$Employee.Registration",
      
//      "CC Funcionário": "$CostCenterEmployee.Code",
//      "Item Funcionário": "$AccountingItemEmployee.Number",
//      "Classe Funcionário": "$ValueClassEmployee.Number",


      "CC Lançamento": "$CostCenter.Code",
      "Item Lançamento": "$AccountingItem.Number",
      "Classe Lançamento": "$ValueClass.Number",

    "Conta Contábil": {
      $ifNull: ["$LedgerAccount.Code", ""]
    },

    "Descrição Conta Contábil": {
      $ifNull: ["$LedgerAccount.Name", ""]
    },

  "Valor realizado": {
    $replaceAll: {
      input: { $toString: "$Accountings.Money.Value" },
      find: ".",
      replacement: ","
    }
  }

    }
  },
  
    { $sort: { _id: 1, "Matrícula":1, "Conta Contábil":1} },
    { $skip: 0 },
//    { $limit: 10 }
//  { $count: "Total" }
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
// Define o diretório e o nome do arquivo
var directory = 'C:\\Fontes'; // Defina o caminho do diretório
var filePath = path.join(directory, '202601.csv'); // Cria o caminho completo do arquivo
// Salva o CSV no diretório especificado
fs.writeFileSync(filePath, csv);
print(`CSV salvo com sucesso no arquivo '${filePath}'.`);
}
else {
print("Result is Empty");
}