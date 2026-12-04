// Query para listar os CC duplicados nas permissões de dados, por simulação de gestor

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
                    "SimulationManagementId": "$_id",
                    "SimulationManagementName": "$Name",
                    "PermissionDataAccessId": "$PermissionDataAccessId",
                    "PermissionDataCalculationId": "$PermissionDataCalculationId",
                    "ManagerName": "$ManagerName"
                }
            },
            {
                "$lookup": {
                    "from": "BudgetCycle",
                    "localField": "SimulationManagementId",
                    "foreignField": "SimulationManagementId",
                    "as": "BudgetCycle"
                }
            },
            {
                "$unwind": {
                    "path": "$BudgetCycle",
                    "preserveNullAndEmptyArrays": true
                }
            },

            {
                "$match": {
                    "BudgetCycle.Active": true
                }
            },

            {
                "$project": {
                    "_id": "$SimulationManagementId",
                    "Status": "$Status",
                    "ContextId": "$ContextId",
                    "BudgetCycleId": "$BudgetCycle._id", // Ciclo da simulação para BudgetAllocation
                    "BudgetCycleName": "$BudgetCycle.Name",
                    "CompanyGroupId": "$CompanyGroupId",
                    "SimulationManagementId": "$SimulationManagementId",
                    "SimulationManagementName": "$SimulationManagementName",
                    "PermissionDataAccessId": "$PermissionDataAccessId",
                    "PermissionDataCalculationId": "$PermissionDataCalculationId",
                    "ManagerName": "$ManagerName"
                }
            },

            {
                "$lookup": {
                    "from": "PermissionDataAccess",
                    "localField": "PermissionDataCalculationId",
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
                "$project": {
                    "_id": "$_id",
                    "Status": "$Status",
                    "ContextId": "$ContextId",
                    "BudgetCycleId": "$BudgetCycle._id",
                    "BudgetCycleName": "$BudgetCycle.Name",
                    "CompanyGroupId": "$CompanyGroupId",
                    "SimulationManagementId": "$SimulationManagementId",
                    "SimulationManagementName": "$SimulationManagementName",
                    "PermissionDataAccessId": "$PermissionDataAccessId",
                    "PermissionDataCalculationId": "$PermissionDataCalculationId",
                    "ManagerName": "$ManagerName",
                    "PermissionDataCalculationName": "$PermissionDataAccess.Name",
                    "CostCenters": "$PermissionDataAccess.CostCenters",
                }
            },

            {
                "$unwind": {
                    "path": "$CostCenters.Items",
                    "preserveNullAndEmptyArrays": true
                }
            },

            {
                "$group": {
                    "_id": {
                        "CostCenterId": "$CostCenters.Items"
                    },
                    "TotalDuplicated": { "$sum": 1 },
                    "Names": {
                        "$push": {
                            "SimulationManagementName": "$SimulationManagementName",
                            "ManagerName": "$ManagerName",
                            "PermissionDataCalculationName": "$PermissionDataCalculationName",
                        }
                    }
                }
            },

            {
                "$match": {
                    "TotalDuplicated": { "$gt": 1 }
                }
            },

            {
                "$lookup": {
                    "from": "CostCenter",
                    "localField": "_id.CostCenterId",
                    "foreignField": "_id",
                    "as": "CostCenter"
                }
            },

            {
                "$lookup": {
                    "from": "Employer",
                    "localField": "CostCenter.EmployerId",
                    "foreignField": "_id",
                    "as": "Employer"
                }
            },

            {
                "$project": {
                    "_id": 0,
                    "CostCenterId": "$_id.CostCenterId",
                    "CostCenterCode": { "$first": "$CostCenter.Code" },
                    "CostCenterName": { "$first": "$CostCenter.Name" },
                    "EmployerIdentification": { "$first": "$Employer.Identification.Masked" },
                    "EmployerName": { "$first": "$Employer.LegalName" },
                    "Names": 1
                }
            },

            {
                "$unwind": {
                    "path": "$Names",
                    "preserveNullAndEmptyArrays": true
                }
            },

            {
                "$project": {
                    "CostCenterId": 1,
                    "CostCenterCode": 1,
                    "CostCenterName": 1,
                    "EmployerIdentification": 1,
                    "EmployerName": 1,
                    "SimulationManagementName": "$Names.SimulationManagementName",
                    "ManagerName": "$Names.ManagerName",
                    "PermissionDataCalculationName": "$Names.PermissionDataCalculationName"
                }
            },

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
    var filePath = path.join(directory, 'CostCenterDuplicatedInPermissionDataAccess_20251021_1330.csv'); // Cria o caminho completo do arquivo
    
    // Salva o CSV no diretório especificado
    fs.writeFileSync(filePath, csv);
    print('CSV salvo com sucesso');
}
else {
    print("Result is Empty");
}
