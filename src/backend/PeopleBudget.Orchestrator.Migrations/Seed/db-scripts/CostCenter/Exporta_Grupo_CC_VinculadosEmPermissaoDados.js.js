var array = db.Person.aggregate([
    {
        $match: {
            Active: true,
            "PortalUser.UserId": { $ne: null }
        }
    },
    {
        $addFields: {
            FirstPermissionDataAccessId: {
                $arrayElemAt: ["$PortalUser.PermissionDataAccess", 0]
            }
        }
    },
    {
        $lookup: {
            from: "PermissionDataAccess",
            localField: "FirstPermissionDataAccessId",
            foreignField: "_id",
            as: "PermissionDataAccess"
        }
    },
    {
        $unwind: "$PermissionDataAccess"
    },
    {
        $unwind: "$PermissionDataAccess.CostCenterGroups"
    },
    {
        $unwind: "$PermissionDataAccess.CostCenterGroups.Items"
    },
    {
        $lookup: {
            from: "CostCenterGroup",
            localField: "PermissionDataAccess.CostCenterGroups.Items",
            foreignField: "_id",
            as: "CostCenterGroup"
        }
    },
    {
        $unwind: "$CostCenterGroup"
    },
    {
        $project: {
            _id: 0,
            PersonName: "$Name",
            PermissionName: "$PermissionDataAccess.Name",
            CostCenterGroupName: "$CostCenterGroup.Name"
        }
    },
    {
        $sort: { PersonName: 1 }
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
var directory = 'C:\\Projetos'; // Defina o caminho do diretório
var filePath = path.join(directory, 'CostCenterGroupsVinculatedsInPermissionDataAccess.csv'); // Cria o caminho completo do arquivo
// Salva o CSV no diretório especificado
fs.writeFileSync(filePath, csv);
print('CSV salvo com sucesso');
}
else {
print("Result is Empty");
}