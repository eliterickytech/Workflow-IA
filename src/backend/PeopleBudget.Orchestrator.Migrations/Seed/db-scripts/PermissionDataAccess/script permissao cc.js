var array = db.getCollection("PermissionDataAccess").aggregate([
    {
        $match: { "Name": { "$in" : [
            "SEGMENTOS PROFESSIONAL SERVICES E JÚPITER",
            "SEGMENTOS SUPPLY CHAIN + PROGRAMA JÚPITER DataSul"] }
        }
    },
  // 1. Expande a lista de CostCenters.Items
  {
    $unwind: "$CostCenters.Items"
  },

  // 2. Lookup CostCenter pelo _id
  {
    $lookup: {
      from: "CostCenter",
      localField: "CostCenters.Items",
      foreignField: "_id",
      as: "costCenter"
    }
  },

  // 3. Descompacta costCenter
  {
    $unwind: "$costCenter"
  },

  // 4. Lookup Employer a partir de costCenter.EmployerId
  {
    $lookup: {
      from: "Employer",
      localField: "costCenter.EmployerId",
      foreignField: "_id",
      as: "employer"
    }
  },

  // 5. Descompacta employer
  {
    $unwind: "$employer"
  },

  // 6. Projeção achatada
  {
    $project: {
      _id: 0,
      PermissionName: "$Name",
      CostCenterCode: "$costCenter.Code",
      EmployerLegalName: "$employer.LegalName",
      EmployerIdentificationNumber: "$employer.Identification.Number"
    }
  },

  // 7. Ordenação
  {
    $sort: {
      PermissionName: 1,
      CostCenterCode: 1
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
var filePath = path.join(directory, 'permissao_ccs.csv'); // Cria o caminho completo do arquivo
// Salva o CSV no diretório especificado
fs.writeFileSync(filePath, csv);
print(`CSV salvo com sucesso no arquivo '${filePath}'.`);
}
else {
print("Result is Empty");
}