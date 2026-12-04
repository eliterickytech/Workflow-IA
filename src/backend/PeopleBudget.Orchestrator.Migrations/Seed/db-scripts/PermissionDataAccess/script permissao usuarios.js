var array = db.getCollection("Person").aggregate([
  // 1) Filtrar apenas quem tem PortalUser
  {
    $match: {
      PortalUser: { $ne: null }
    }
  },

  // 2) Lookup na collection PermissionDataAccess
  {
    $lookup: {
      from: "PermissionDataAccess",
      localField: "PortalUser.PermissionDataAccess",
      foreignField: "_id",
      as: "Permissions"
    }
  },

  // 3) Achatar o array de permissões
  {
    $unwind: "$Permissions"
  },

  // 4) Projeção (apenas os campos necessários, nome da pessoa + nome da permissão)
  {
    $project: {
      _id: 0,
      PersonName: "$Name",
      PermissionName: "$Permissions.Name"
    }
  },

  // 5) Ordenar pelo nome da pessoa e pela permissão
  {
    $sort: {
      PersonName: 1,
      PermissionName: 1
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
var filePath = path.join(directory, 'permissao_usuarios.csv'); // Cria o caminho completo do arquivo
// Salva o CSV no diretório especificado
fs.writeFileSync(filePath, csv);
print(`CSV salvo com sucesso no arquivo '${filePath}'.`);
}
else {
print("Result is Empty");
}
