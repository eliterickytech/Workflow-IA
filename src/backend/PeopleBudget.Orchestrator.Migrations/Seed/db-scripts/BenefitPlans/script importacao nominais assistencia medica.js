var array = db.getCollection("SimulationPlanningNominalValues").aggregate([

  {
    $match: {
      "SimulationId": CSUUID("77CED907-6698-4DA8-BB5A-7D722259694E"),
      "LedgerAccountId": {
        $in: [
          CSUUID("EC1FB1D2-87AE-4CE5-8C38-94A552C791C5"),
          CSUUID("CC979371-75A9-46ED-B51C-78733A658683"),
          CSUUID("93E16196-18F2-4AE4-8C31-3E573C9BAE53"),
          CSUUID("03F4FDB6-C09E-43B2-B897-CD14DA212DCE"),
          CSUUID("0E6E90F1-A658-44C6-8EBA-FEF45B254E8B"),
          CSUUID("06CF0AB7-73BA-4051-958F-BD73BE7A4DD5"),
          CSUUID("6632980A-DDBC-4EB6-8537-AD6FB86B8646"),
          CSUUID("3A70C15B-EBBE-4A60-94C1-F5E63098599B"),
          CSUUID("628AE5BF-92A6-4A86-BE37-CFB6A2B5D0DB")
        ]
      }
    }
  },
  
  { $unwind: "$Months" },

  // Employer
  {
    $lookup: {
      from: "Employer",
      localField: "EmployerId",
      foreignField: "_id",
      as: "Employer"
    }
  },
  { $unwind: { path: "$Employer", preserveNullAndEmptyArrays: true } },

  // Employee
  {
    $lookup: {
      from: "Employee",
      localField: "EmployeeId",
      foreignField: "_id",
      as: "Employee"
    }
  },
  { $unwind: { path: "$Employee", preserveNullAndEmptyArrays: true } },

  // Person (via Employee.PersonId)
  {
    $lookup: {
      from: "Person",
      localField: "Employee.PersonId",
      foreignField: "_id",
      as: "Person"
    }
  },
  { $unwind: { path: "$Person", preserveNullAndEmptyArrays: true } },

  // CostCenter
  {
    $lookup: {
      from: "CostCenter",
      localField: "CostCenterId",
      foreignField: "_id",
      as: "CostCenter"
    }
  },
  { $unwind: { path: "$CostCenter", preserveNullAndEmptyArrays: true } },

  // AccountingItem
  {
    $lookup: {
      from: "AccountingItem",
      localField: "AccountingItemId",
      foreignField: "_id",
      as: "AccountingItem"
    }
  },
  { $unwind: { path: "$AccountingItem", preserveNullAndEmptyArrays: true } },

  // ValueClass
  {
    $lookup: {
      from: "ValueClass",
      localField: "ValueClassId",
      foreignField: "_id",
      as: "ValueClass"
    }
  },
  { $unwind: { path: "$ValueClass", preserveNullAndEmptyArrays: true } },

  // Projeção final
  {
    $project: {
      _id: 0,

      EmployerLegalName: "$Employer.LegalName",

      EmployeeRegistration: "$Employee.Registration",
      EmployeeName: "$Person.Name",

      CostCenterCode: "$CostCenter.Code",
      CostCenterName: "$CostCenter.Name",

      AccountingItemNumber: "$AccountingItem.Number",
      AccountingItemName: "$AccountingItem.Name",

      ValueClassNumber: "$ValueClass.Number",
      ValueClassName: "$ValueClass.Name",

      Year: "$Months.Year",
      Month: "$Months.Month",
      Value: "$Months.Value"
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
// Define o diretório e o nome do arquivo
var directory = 'C:\\Fontes'; // Defina o caminho do diretório
var filePath = path.join(directory, 'importacao_nominais_assistencia_medica.csv'); // Cria o caminho completo do arquivo
// Salva o CSV no diretório especificado
fs.writeFileSync(filePath, csv);
print(`CSV salvo com sucesso no arquivo '${filePath}'.`);
}
else {
print("Result is Empty");
}