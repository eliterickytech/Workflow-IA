var array =
db.getCollection("SimulationManagement")
    .aggregate(
        [{
            "$match": {
                "Active": true,
                "ForApproval": true, // Principal?
                "Status": {
                    "$in": [3, 4, 5, 6] // Simulado, Liberado, Aprovado, Reprovado
                },
                "BudgetCycleId": CSUUID("C8B2D284-DE7D-4FA1-8CD2-6F9374D6C898"), // Id do ciclo de contexto
            }
        },
        {
            "$project": {
                "_id": "$_id",
                "Status": "$Status",
                "ContextId": "$BudgetCycleId",
                "CompanyGroupId": "$CompanyGroupId",
                "SimulationManagementName": "$Name",
                "PermissionDataAccessId": "$PermissionDataAccessId",
                "ManagerName": "$ManagerName"
            }
        },

        {
            "$lookup": {
                "from": "PermissionDataAccess",
                "localField": "PermissionDataAccessId",
                "foreignField": "_id",
                "as": "PermissionDataAccess"
            }
        },
        {
            "$unwind": {
                "path": "$PermissionDataAccess",
                "preserveNullAndEmptyArrays": true
            }
        },

        {
            "$unwind": {
                "path": "$PermissionDataAccess.CompanyGroups.Items",
                "preserveNullAndEmptyArrays": true
            }
        },

        {
            "$unwind": {
                "path": "$PermissionDataAccess.Employers.Items",
                "preserveNullAndEmptyArrays": true
            }
        },

        {
            "$unwind": {
                "path": "$PermissionDataAccess.Establishments.Items",
                "preserveNullAndEmptyArrays": true
            }
        },

        {
            "$unwind": {
                "path": "$PermissionDataAccess.Departments.Items",
                "preserveNullAndEmptyArrays": true
            }
        },

        {
            "$unwind": {
                "path": "$PermissionDataAccess.CostCenterGroups.Items",
                "preserveNullAndEmptyArrays": true
            }
        },

        {
            "$unwind": {
                "path": "$PermissionDataAccess.CostCenters.Items",
                "preserveNullAndEmptyArrays": true
            }
        },

        {
            "$unwind": {
                "path": "$PermissionDataAccess.AccountingItems.Items",
                "preserveNullAndEmptyArrays": true
            }
        },

        {
            "$unwind": {
                "path": "$PermissionDataAccess.ValueClass.Items",
                "preserveNullAndEmptyArrays": true
            }
        },


        {
            "$lookup": {
                "from": "CompanyGroup",
                "localField": "PermissionDataAccess.CompanyGroups.Items",
                "foreignField": "_id",
                "as": "CompanyGroup"
            }
        },

        {
            "$lookup": {
                "from": "Employer",
                "localField": "PermissionDataAccess.Employers.Items",
                "foreignField": "_id",
                "as": "Employer"
            }
        },

        {
            "$lookup": {
                "from": "Establishment",
                "localField": "PermissionDataAccess.Establishments.Items",
                "foreignField": "_id",
                "as": "Establishment"
            }
        },

        {
            "$lookup": {
                "from": "Department",
                "localField": "PermissionDataAccess.Departments.Items",
                "foreignField": "_id",
                "as": "Department"
            }
        },

        {
            "$lookup": {
                "from": "CostCenterGroup",
                "localField": "PermissionDataAccess.CostCenterGroups.Items",
                "foreignField": "_id",
                "as": "CostCenterGroup"
            }
        },

        {
            "$lookup": {
                "from": "CostCenter",
                "localField": "PermissionDataAccess.CostCenters.Items",
                "foreignField": "_id",
                "as": "CostCenter"
            }
        },

        {
            "$lookup": {
                "from": "AccountingItem",
                "localField": "PermissionDataAccess.AccountingItems.Items",
                "foreignField": "_id",
                "as": "AccountingItem"
            }
        },

        {
            "$lookup": {
                "from": "ValueClass",
                "localField": "PermissionDataAccess.ValueClass.Items",
                "foreignField": "_id",
                "as": "ValueClass"
            }
        },

        {
            "$project": {
                "_id": 0,
                "Name": "$PermissionDataAccess.Name",
                "SimulationName": "$SimulationManagementName",
                "ManagerName": "$ManagerName",

                "CompanyGroupAllowAll": "$PermissionDataAccess.CompanyGroups.AllowAll",
                "CompanyGroupName": { "$first": "$CompanyGroup.Name" },

                "EmployerAllowAll": "$PermissionDataAccess.Employers.AllowAll",
                "EmployerName": { "$first": "$Employer.LegalName" },

                "EstablishmentAllowAll": "$PermissionDataAccess.Establishments.AllowAll",
                "EstablishmentName": { "$first": "$Establishment.LegalName" },

                "DepartmentAllowAll": "$PermissionDataAccess.Departments.AllowAll",
                "DepartmentName": { "$first": "$Department.Name" },

                "CostCenterGroupAllowAll": "$PermissionDataAccess.CostCenterGroups.AllowAll",
                "CostCenterGroupName": { "$first": "$CostCenterGroup.Name" },

                "CostCenterAllowAll": "$PermissionDataAccess.CostCenters.AllowAll",
                "CostCenterGroupName": { "$first": "$CostCenter.Name" },

                "AccountingItemAllowAll": "$PermissionDataAccess.AccountingItems.AllowAll",
                "AccountingItemGroupName": { "$first": "$AccountingItem.Name" },

                "ValueClassAllowAll": "$PermissionDataAccess.ValueClass.AllowAll",
                "ValueClassGroupName": { "$first": "$ValueClass.Name" },

            }
        },

//        {
//            "$group": {
//                "_id": {
//
//                    "Name": "$Name",
//                    "SimulationName": "$SimulationName",
//                    "ManagerName": "$ManagerName",
//                    "CompanyGroupName": "$CompanyGroupName",
//                    "EmployerName": "$EmployerName",
//                    "EstablishmentName": "$EstablishmentName",
//                    "DepartmentName": "$DepartmentName",
//                    "CostCenterGroupName": "$CostCenterGroupName",
//                    "CostCenterGroupName": "$CostCenterGroupName",
//                    "AccountingItemGroupName": "$AccountingItemGroupName",
//                    "ValueClassGroupName": "$ValueClassGroupName",
//
//                },
//
//                "CompanyGroupAllowAll": { "$first": "$CompanyGroupAllowAll" },
//                "EmployerAllowAll": { "$first": "$EmployerAllowAll" },
//                "EstablishmentAllowAll": { "$first": "$EstablishmentAllowAll" },
//                "DepartmentAllowAll": { "$first": "$DepartmentAllowAll" },
//                "CostCenterGroupAllowAll": { "$first": "$CostCenterGroupAllowAll" },
//                "CostCenterAllowAll": { "$first": "$CostCenterAllowAll" },
//                "AccountingItemAllowAll": { "$first": "$AccountingItemAllowAll" },
//                "ValueClassAllowAll": { "$first": "$ValueClassAllowAll" },
//            }
//        }

        ]

    )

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
    var filePath = path.join(directory, 'PermissionDataAccess_20251211.csv'); // Cria o caminho completo do arquivo
    
    // Salva o CSV no diretório especificado
    fs.writeFileSync(filePath, csv);
    print('CSV salvo com sucesso');
}
else {
    print("Result is Empty");
}
