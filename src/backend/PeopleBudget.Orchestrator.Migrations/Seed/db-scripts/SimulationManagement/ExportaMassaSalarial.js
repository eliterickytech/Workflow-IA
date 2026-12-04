var array =
    db.getCollection("SimulationManagement")
        .aggregate(
            [
                {
                    "$match": {
                        "Active": true,
                        "ForApproval": true,
                        "Status": {
                            "$in": [3, 4, 5, 6]
                        },
                        "BudgetCycleId": CSUUID("C8B2D284-DE7D-4FA1-8CD2-6F9374D6C898"),
                        "ManagerName": {
                            $in: [
                                "ALAIM PORTO ALVARENGA",
                                "ANDRE TORRES RODRIGUES",
                                "ANDREA COELHO DE ARAUJO",
                                "ANGELA FERREIRA NOVO",
                                "CAIO ALEXANDRE GRIGOLI",
                                "CAMILO RIBEIRO DA SILVA",
                                "CRISTIANO TURQUETO NOBREGA",
                                "DANIEL KHYM CHO",
                                "DANIELLA FILIPINI RODRIGUES BIANCO",
                                "DUANE SANTOS DE OLIVEIRA",
                                "EDUARDO JACOMETTI DE SOUZA",
                                "ERICK FELIPE FERREIRA DOS SANTOS",
                                "EUDECIR BENJAMIN WELTER",
                                "FABIANO PEDRO ESPINDOLA",
                                "FERNANDA ALVARENGA BESERRA",
                                "FERNANDA MORINI ALEXANDRE",
                                "GABRIELA GOMES DA ROCHA",
                                "GLAUCIA GISELE BROLO ATTUY",
                                "JESSICA GIACOMET",
                                "JOAO PAULO DE ANDRADE",
                                "KAIQUE PEREIRA ALVES DE ANDRADE",
                                "KELVEN MOSCARDO RIBEIRO",
                                "LEONARDO DALMARCO DE MIRANDA",
                                "MARA MAEHARA BAIAO",
                                "MAUREN VEIGA ORLANDI",
                                "MAURICIO TSUYOSHI TAKAKURA",
                                "MAYARA CONCEICAO PEREIRA DE PAULA",
                                "MEIRE DA SILVA",
                                "MONICA MOREIRA BARBOSA BONICELLI",
                                "PATRICIA ALVES DA SILVA",
                                "PAULO RENATO BRAGA CAMILO",
                                "PRISCILA MONTEIRO ORTEGA CADINA",
                                "RAFAELA DE ANDRADE CECHINEL",
                                "RAISSA DE ANDRADE ABREU",
                                "RENATO GONCALVES GOLDZVAIG",
                                "RENATO SANTOS LUZ",
                                "ROBSON CAMPOS DA SILVA",
                                "SUELLEN SANTANA DE OLIVEIRA",
                                "THIAGO AUGUSTO LEITE QUADROS",
                                "TOBIAS JUNGE BAUM",
                                "VANESSA APARECIDA DIAS FERREIRA",
                                "Giovani Leandro Zago",
                                "Tiago Alberto de Melo"
                            ]
                        }
                    }
                },
                {
                    "$project": {
                        "_id": "$_id",
                        "DateCreated": "$DateCreated",
                        "DateUpdated": "$DateUpdated",
                        "ContextId": "$BudgetCycleId",
                        "CompanyGroupId": "$CompanyGroupId",
                        "SimulationManagementId": "$_id",
                        "SimulationManagementName": "$Name",
                        "PermissionDataAccessId": "$PermissionDataAccessId",
                        "PermissionDataCalculationId": "$PermissionDataCalculationId",
                        "SimulationPlaninngId": "$SimulationPlaninngId",
                        "ManagerName": "$ManagerName",
                        "Status": "$Status"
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
                    "$unwind": { "path": "$BudgetCycle", "preserveNullAndEmptyArrays": true }
                },
                {
                    "$match": {
                        "BudgetCycle.Active": true
                    }
                },
                {
                    "$project": {
                        "_id": 0,
                        //                    "_id": "$SimulationManagementId",
                        //                    "DateCreated": "$DateCreated",
                        //                    "DateUpdated": "$DateUpdated",
                        //                    "ContextId": "$ContextId",
                        "BudgetCycleId": "$BudgetCycle._id",
                        //                    "BudgetCycleName": "$BudgetCycle.Name",
                        //                    "CompanyGroupId": "$CompanyGroupId",
                        //                    "SimulationManagementId": "$SimulationManagementId",
                        "SimulationManagementName": "$SimulationManagementName",
                        "PermissionDataAccessId": "$PermissionDataAccessId",
                        //                    "PermissionDataCalculationId": "$PermissionDataCalculationId",
                        //                    "SimulationPlaninngId": "$SimulationPlaninngId",
                        "ManagerName": "$ManagerName",
                        "Status": "$Status"
                    }
                },

                {
                    "$lookup": {
                        "from": "BudgetAllocation",
                        "localField": "BudgetCycleId",
                        "foreignField": "BudgetCycleId",
                        "as": "BudgetAllocation"
                    }
                },
                { "$unwind": { "path": "$BudgetAllocation", "preserveNullAndEmptyArrays": true } },

                {
                    "$match": {
                        "BudgetAllocation.Active": true,
                    }
                },

                {
                    $group: {
                        _id: {
                            "Year": "$BudgetAllocation.Year",
                            "Month": "$BudgetAllocation.Month",
                            "EmployerId": "$BudgetAllocation.EmployerId",
                            "EstablishmentId": "$BudgetAllocation.EstablishmentId",
                            "DepartmentId": "$BudgetAllocation.DepartmentId",
                            "CostCenterId": "$BudgetAllocation.CostCenterEmployeeId",
                            "AccountingItemId": "$BudgetAllocation.AccountingItemEmployeeId",
                            "ValueClassId": "$BudgetAllocation.ValueClassEmployeeId",
                            "CarrierLevelId": "$BudgetAllocation.CarrierLevelId",
                            "FunctionId": "$BudgetAllocation.FunctionId",
                            "EmployeeId": "$BudgetAllocation.EmployeeId",
                            "Type": "$BudgetAllocation.Type",
                            "GradePositionCode": "$BudgetAllocation.Grade.PositionCode",
                            "GradeType": "$BudgetAllocation.Grade.Type",
                            "GradeSubType": "$BudgetAllocation.Grade.SubType",
                            "GradeSourceRequestCodes": "$BudgetAllocation.Grade.SourceRequestCodes",
                            "GradeRequestCode": "$BudgetAllocation.Grade.RequestCode",
                            "GradeId": "$BudgetAllocation.Grade._id",
                            "GradeStart": "$BudgetAllocation.Grade.Start",
                            "GradeEnd": "$BudgetAllocation.Grade.End",
                            "DismissalDate": "$BudgetAllocation.DismissalDate",

                            ManagerName: "$ManagerName",
                            SimulationName: "$SimulationManagementName",
                            "Situation": "$BudgetAllocation.Situation"
                        },
                        "Remuneration": { $sum: "$BudgetAllocation.MonthlyBaseSalary.Value" }
                    }
                },


                //                {
                //                    $group: {
                //                        _id: {
                //                            "EmployerId": "$_id.EmployerId",
                //                            "EstablishmentId": "$_id.EstablishmentId",
                //                            "DepartmentId": "$_id.DepartmentId",
                //                            "CostCenterId": "$_id.CostCenterEmployeeId",
                //                            "AccountingItemId": "$_id.AccountingItemId",
                //                            "ValueClassId": "$_id.ValueClassId",
                //                            "CarrierLevelId": "$_id.CarrierLevelId",
                //                            "FunctionId": "$_id.FunctionId",
                //                            "EmployeeId": "$_id.EmployeeId",
                //                            "Type": "$_id.Type",
                //                            "GradePositionCode": "$_id.GradePositionCode",
                //                            "GradeType": "$_id.GradeType",
                //                            "GradeSubType": "$_id.GradeType",
                //                            "GradeSourceRequestCodes": "$_id.GradeSourceRequestCodes",
                //                            "GradeRequestCode": "$_id.GradeRequestCode",
                //                            "GradeId": "$_id.GradeId",
                //                            "GradeStart": "$_id.GradeStart",
                //                            "GradeEnd": "$_id.GradeEnd",
                //                            "DismissalDate": "$_id.DismissalDate",
                //                            ManagerName: "$_id.ManagerName",
                //                            SimulationName: "$_id.SimulationName",
                //                        },
                //                        "Values": {
                //                            "$push": {
                //                                "Year": "$_id.Year",
                //                                "Month": "$_id.Month",
                //                                "Value": "$_id.Remuneration",
                //                                "Situation": "$Situation"
                //                            }
                //                        }
                //                    }
                //                },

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
                        "from": "AccountingItem",
                        "localField": "_id.AccountingItemId",
                        "foreignField": "_id",
                        "as": "AccountingItem"
                    }
                },

                {
                    "$lookup": {
                        "from": "ValueClass",
                        "localField": "_id.ValueClassId",
                        "foreignField": "_id",
                        "as": "ValueClass"
                    }
                },

                {
                    "$lookup": {
                        "from": "Establishment",
                        "localField": "_id.EstablishmentId",
                        "foreignField": "_id",
                        "as": "Establishment"
                    }
                },

                {
                    "$lookup": {
                        "from": "Employer",
                        "localField": "_id.EmployerId",
                        "foreignField": "_id",
                        "as": "Employer"
                    }
                },

                {
                    "$lookup": {
                        "from": "Department",
                        "localField": "_id.DepartmentId",
                        "foreignField": "_id",
                        "as": "Department"
                    }
                },

                {
                    "$lookup": {
                        "from": "CarrierLevel",
                        "localField": "_id.CarrierLevelId",
                        "foreignField": "_id",
                        "as": "CarrierLevel"
                    }
                },

                {
                    "$lookup": {
                        "from": "Function",
                        "localField": "_id.FunctionId",
                        "foreignField": "_id",
                        "as": "Function"
                    }
                },

                {
                    $lookup: {
                        from: "Employee",
                        let: { employeeId: "$_id.EmployeeId" },
                        pipeline: [
                            {
                                $match: {
                                    $expr: {
                                        $eq: ["$_id", "$$employeeId"]
                                    }
                                }
                            },
                            {
                                $lookup: {
                                    from: "Person",
                                    let: { personId: "$PersonId" },
                                    pipeline: [
                                        {
                                            $match: {
                                                $expr: {
                                                    $eq: ["$_id", "$$personId"]
                                                }
                                            }
                                        },
                                        { $limit: 1 }
                                    ],
                                    as: "Person"
                                }
                            },
                            { $limit: 1 }
                        ],
                        as: "Employee"
                    }
                },


                {
                    $project: {
                        _id: 0,

                        ManagerName: "$_id.ManagerName",
                        SimulationName: "$_id.SimulationName",

                        //                    EmployerId: "$_id.EmployerId",
                        //                    EstablishmentId: "$_id.EstablishmentId",
                        //                    DepartmentId: "$_id.DepartmentId",
                        //                    CostCenterId: "$_id.CostCenterId",
                        //                    AccountingItemId: "$_id.AccountingItemId",
                        //                    ValueClassId: "$_id.ValueClassId",
                        //                    CarrierLevelId: "$_id.CarrierLevelId",
                        //                    FunctionId: "$_id.FunctionId",
                        //                    EmployeeId: "$_id.EmployeeId",
                        //                    GradeId: "$_id.GradeId",
                        "Year": "$_id.Year",
                        "Month": "$_id.Month",

                        EmployerRegistration: { $first: "$Employer.Identification.Number" },
                        EmployerRegistrationMasked: { $first: "$Employer.Identification.Masked" },
                        Employer: { $first: "$Employer.Name" },

                        EstablishmentRegistration: { $first: "$Establishment.Identification.Number" },
                        EstablishmentRegistrationMasked: { $first: "$Establishment.Identification.Masked" },
                        Establishment: { $first: "$Establishment.BusinessName" },

                        Department: { $first: "$Department.Name" },

                        CostCenterCode: { $first: "$CostCenter.Code" },
                        CostCenter: { $first: "$CostCenter.Name" },

                        AccountingItemCode: { $first: "$AccountingItem.Number" },
                        AccountingItem: { $first: "$AccountingItem.Name" },

                        AccountingValueClassCode: { $first: "$ValueClass.Number" },
                        AccountingValueClass: { $first: "$ValueClass.Name" },

                        CarrerLevel: { $first: "$CarrierLevel.Name" },
                        Function: { $first: "$Function.Name" },

                        //                    PersonId: { $first: "$Employee.PersonId" },
                        Registration: { $first: "$Employee.Registration" },

                        AdmissionDate: {
                            $cond: {
                                if: { $eq: ["$_id.Type", 2] },
                                then: "$_id.GradeStart",
                                else: { $first: "$Employee.Admission.Date" }
                            }
                        },

                        DismissalDate: {
                            $cond: {
                                if: { $eq: ["$_id.Type", 2] },
                                then: "$_id.GradeEnd",
                                else: "$_id.DismissalDate"
                            }
                        },

                        Name: {
                            $cond: {
                                if: { $eq: ["$_id.Type", 2] },
                                then: "Vaga",
                                else: { $first: { $first: "$Employee.Person.Name" } }
                            }
                        },

                        Type: "$_id.Type",
                        JobType: "$_id.GradeType",
                        JobSubType: "$_id.GradeSubType",
                        RequestSource: "$_id.GradeSourceRequestCodes",
                        RequestCode: "$_id.GradeRequestCode",
                        PositionNumber: "$_id.GradePositionCode",

                        Values: { $toDouble: "$Remuneration" }
                    }
                }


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
    var filePath = path.join(directory, 'MassaSalarial.csv'); // Cria o caminho completo do arquivo
    // Salva o CSV no diretório especificado
    fs.writeFileSync(filePath, csv);
    print('CSV salvo com sucesso no arquivo');
}
else {
    print("Result is Empty");
}