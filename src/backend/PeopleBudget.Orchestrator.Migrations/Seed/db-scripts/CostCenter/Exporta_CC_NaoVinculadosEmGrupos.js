var array = db.CostCenter.aggregate([
    {
        $match: {
            Active: true,
            CompanyGroupId : CSUUID("2CD1D1F5-7CF3-4960-98C7-A870D769094E")
        }
    },
    {
        $lookup: {
            from: "Employer",
            localField: "EmployerId",
            foreignField: "_id",
            as: "Employers"
        }
    },
    {
        $unwind: "$Employers"
    },
    {
        $lookup: {
            from: "CostCenterGroupCostCenter",
            let: { ccId: "$_id" },
            pipeline: [
                {
                    $match: {
                        $expr: {
                            $and: [
                                { $eq: ["$CostCenterId", "$$ccId"] },
                                { $eq: ["$Active", true] } // Apenas vínculos ativos
                            ]
                        }
                    }
                }
            ],
            as: "groupLinks"
        }
    },
    {
        $match: {
            groupLinks: { $size: 0 } // sem vínculo
        }
    },
    {
        $project: {
            _id: 0,
            Code: 1,
            Name: 1,
            EmployerName: "$Employers.Name",
            EmployerIdentification: "$Employers.Identification.Masked",
        }
    }
])
.toArray();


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
var filePath = path.join(directory, 'CostCenterNotVinculatedInGroup.csv'); // Cria o caminho completo do arquivo
// Salva o CSV no diretório especificado
fs.writeFileSync(filePath, csv);
print('CSV salvo com sucesso');
}
else {
print("Result is Empty");
}
