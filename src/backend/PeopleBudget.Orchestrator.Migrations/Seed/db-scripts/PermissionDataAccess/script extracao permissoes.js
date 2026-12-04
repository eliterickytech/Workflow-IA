var array = db.getCollection("PermissionDataAccess").aggregate([

  {
    $match: {
      Active: true
    }
  },

  // PERSONS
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
          $project: { _id: 0, Name: 1 }
        }
      ],
      as: "Persons"
    }
  },

  // COMPANY GROUP
  {
    $lookup: {
      from: "CompanyGroup",
      localField: "CompanyGroups.Items",
      foreignField: "_id",
      as: "CompanyGroupsLookup"
    }
  },

  // EMPLOYER
  {
    $lookup: {
      from: "Employer",
      localField: "Employers.Items",
      foreignField: "_id",
      as: "EmployersLookup"
    }
  },

  // ESTABLISHMENT
  {
    $lookup: {
      from: "Establishment",
      localField: "Establishments.Items",
      foreignField: "_id",
      as: "EstablishmentsLookup"
    }
  },

  // DEPARTMENT
  {
    $lookup: {
      from: "Department",
      localField: "Departments.Items",
      foreignField: "_id",
      as: "DepartmentsLookup"
    }
  },

  // COST CENTER GROUP
  {
    $lookup: {
      from: "CostCenterGroup",
      localField: "CostCenterGroups.Items",
      foreignField: "_id",
      as: "CostCenterGroupsLookup"
    }
  },

  // COST CENTER
  {
    $lookup: {
      from: "CostCenter",
      localField: "CostCenters.Items",
      foreignField: "_id",
      as: "CostCentersLookup"
    }
  },

  // ACCOUNTING ITEM
  {
    $lookup: {
      from: "AccountingItem",
      localField: "AccountingItems.Items",
      foreignField: "_id",
      as: "AccountingItemsLookup"
    }
  },

  // VALUE CLASS
  {
    $lookup: {
      from: "ValueClass",
      localField: "ValueClass.Items",
      foreignField: "_id",
      as: "ValueClassLookup"
    }
  },

  {
    $sort: { Name: 1 }
  },

{
  $project: {

    _id: 0,
    "Permissão": "$Name",

    "Usuários": {
      $reduce: {
        input: { $setUnion: ["$Persons.Name", []] },
        initialValue: "",
        in: {
          $concat: [
            "$$value",
            { $cond: [{ $eq: ["$$value", ""] }, "", " / "] },
            "$$this"
          ]
        }
      }
    },

    "Grupos de Empresa": {
      $reduce: {
        input: { $setUnion: ["$CompanyGroupsLookup.Name", []] },
        initialValue: "",
        in: {
          $concat: [
            "$$value",
            { $cond: [{ $eq: ["$$value", ""] }, "", " / "] },
            "$$this"
          ]
        }
      }
    },

    "Empresas": {
      $reduce: {
        input: { $setUnion: ["$EmployersLookup.LegalName", []] },
        initialValue: "",
        in: {
          $concat: [
            "$$value",
            { $cond: [{ $eq: ["$$value", ""] }, "", " / "] },
            "$$this"
          ]
        }
      }
    },

    "Estabelecimentos": {
      $reduce: {
        input: { $setUnion: ["$EstablishmentsLookup.LegalName", []] },
        initialValue: "",
        in: {
          $concat: [
            "$$value",
            { $cond: [{ $eq: ["$$value", ""] }, "", " / "] },
            "$$this"
          ]
        }
      }
    },

    "Áreas": {
      $reduce: {
        input: { $setUnion: ["$DepartmentsLookup.Name", []] },
        initialValue: "",
        in: {
          $concat: [
            "$$value",
            { $cond: [{ $eq: ["$$value", ""] }, "", " / "] },
            "$$this"
          ]
        }
      }
    },

    "Grupos de centro de custo": {
      $reduce: {
        input: { $setUnion: ["$CostCenterGroupsLookup.Name", []] },
        initialValue: "",
        in: {
          $concat: [
            "$$value",
            { $cond: [{ $eq: ["$$value", ""] }, "", " / "] },
            "$$this"
          ]
        }
      }
    },

    "Centros de Custo": {
      $reduce: {
        input: { $setUnion: ["$CostCentersLookup.Code", []] },
        initialValue: "",
        in: {
          $concat: [
            "$$value",
            { $cond: [{ $eq: ["$$value", ""] }, "", " / "] },
            "$$this"
          ]
        }
      }
    },

    "Itens": {
      $reduce: {
        input: { $setUnion: ["$AccountingItemsLookup.Number", []] },
        initialValue: "",
        in: {
          $concat: [
            "$$value",
            { $cond: [{ $eq: ["$$value", ""] }, "", " / "] },
            "$$this"
          ]
        }
      }
    },

    "Classes": {
      $reduce: {
        input: { $setUnion: ["$ValueClassLookup.Number", []] },
        initialValue: "",
        in: {
          $concat: [
            "$$value",
            { $cond: [{ $eq: ["$$value", ""] }, "", " / "] },
            "$$this"
          ]
        }
      }
    },
    
    "Permitido visualizar todas as simulações dos gestores": {
      $cond: [
        "$ViewAllSimulationManagements",
        "Sim",
        "Não"
      ]
    }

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
var filePath = path.join(directory, 'extração permissões_23032026_novo.csv'); // Cria o caminho completo do arquivo
// Salva o CSV no diretório especificado
fs.writeFileSync(filePath, csv);
print(`CSV salvo com sucesso no arquivo '${filePath}'.`);
}
else {
print("Result is Empty");
} 