var array = db.getCollection("EmployeeBenefitPlan").aggregate([

  {
    $lookup: {
      from: "Employee",
      localField: "EmployeeId",
      foreignField: "_id",
      as: "Employee"
    }
  },
  { $unwind: "$Employee" },

  {
    $lookup: {
      from: "Employer",
      localField: "Employee.EmployerId",
      foreignField: "_id",
      as: "Employer"
    }
  },
  { $unwind: "$Employer" },

  {
    $lookup: {
      from: "Dependent",
      localField: "DependentId",
      foreignField: "_id",
      as: "Dependent"
    }
  },
  {
    $unwind: {
      path: "$Dependent",
      preserveNullAndEmptyArrays: true
    }
  },

  {
    $lookup: {
      from: "PurposeTable",
      localField: "PurposeTableId",
      foreignField: "_id",
      as: "PurposeTable"
    }
  },
  {
    $unwind: {
      path: "$PurposeTable",
      preserveNullAndEmptyArrays: true
    }
  },

  {
    $project: {
      _id: 0,
      "CNPJ do Empregador": "$Employer.Identification.Number",
      "Matricula do Colaborador": "$Employee.Registration",

      // 👇 aqui o ajuste
      "CPF do Dependente": {
        $ifNull: ["$Dependent.Identification.Number", ""]
      },

      "Finalidade (Beneficio)": {
        $ifNull: ["$PurposeTable.Code", ""]
      },

      "Codigo do Plano": "$BenefitPlanCode"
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
var filePath = path.join(directory, 'extração EmployeeBenefitPlan.csv'); // Cria o caminho completo do arquivo
// Salva o CSV no diretório especificado
fs.writeFileSync(filePath, csv);
print(`CSV salvo com sucesso no arquivo '${filePath}'.`);
}
else {
print("Result is Empty");
}