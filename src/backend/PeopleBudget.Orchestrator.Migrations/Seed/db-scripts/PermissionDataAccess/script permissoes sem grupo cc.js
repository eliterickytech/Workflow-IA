var array = db.getCollection("PermissionDataAccess").aggregate([
  {
    $match: {
      Active: true,
      "CostCenterGroups.Items": { $size: 0 }
    }
  },
  {
    $lookup: {
      from: "Person",
      let: { permissionId: "$_id" },
      pipeline: [
        {
          $match: {
            $expr: {
              $and: [
                { $ne: ["$PortalUser", null] },
                {
                  $or: [
                    {
                      $in: [
                        "$$permissionId",
                        { $ifNull: ["$PortalUser.PermissionDataAccess", []] }
                      ]
                    },
                    {
                      $eq: [
                        "$PortalUser.PermissionDataCalculationId",
                        "$$permissionId"
                      ]
                    }
                  ]
                }
              ]
            }
          }
        },
        {
          $project: {
            _id: 0,
            Name: 1
          }
        }
      ],
      as: "Persons"
    }
  },
  {
    $sort: {
      Name: 1
    }
  },
  {
    $project: {
        "_id" : 0,
      PermissionName: "$Name",
      Persons: {
        $reduce: {
          input: "$Persons.Name",
          initialValue: "",
          in: {
            $concat: [
              "$$value",
              {
                $cond: [
                  { $eq: ["$$value", ""] },
                  "",
                  " / "
                ]
              },
              "$$this"
            ]
          }
        }
      }
    }
  },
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
var filePath = path.join(directory, 'permissoes_sem_grupo_cc.csv'); // Cria o caminho completo do arquivo
// Salva o CSV no diretório especificado
fs.writeFileSync(filePath, csv);
print(`CSV salvo com sucesso no arquivo '${filePath}'.`);
}
else {
print("Result is Empty");
}