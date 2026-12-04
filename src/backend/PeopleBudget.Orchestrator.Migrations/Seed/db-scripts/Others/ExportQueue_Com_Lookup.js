db.getCollection("ExportQueue")


    .aggregate([
        {
            $match: {
                "Routine": NumberInt(3),
                //"ExportType" : NumberInt(2),
            }
        },

        {
            $sort: {
                "DateUpdated": -1
            }
        },

        {
            $lookup: {
                from: "PermissionDataAccess",
                localField: "PermissionDataAccessId",
                foreignField: "_id",
                as: "PermissionDataAccess"
            }
        },
        {
            $unwind: {
                path: "$PermissionDataAccess",
                preserveNullAndEmptyArrays: true
            }
        },

        {
            $lookup: {
                from: "ReferenceBase",
                localField: "ReferenceBaseId",
                foreignField: "_id",
                as: "ReferenceBase"
            }
        },
        {
            $unwind: {
                path: "$ReferenceBase",
                preserveNullAndEmptyArrays: true
            }
        },


        {
            $lookup: {
                from: "SimulationManagement",
                localField: "SimulationManagementId",
                foreignField: "_id",
                as: "SimulationManagement"
            }
        },
        {
            $unwind: {
                path: "$SimulationManagement",
                preserveNullAndEmptyArrays: true
            }
        },


        {
            $lookup: {
                from: "SimulationPlanning",
                localField: "SimulationPlaningId",
                foreignField: "_id",
                as: "SimulationPlanning"
            }
        },
        {
            $unwind: {
                path: "$SimulationPlanning",
                preserveNullAndEmptyArrays: true
            }
        },


        {
            $lookup: {
                from: "Package",
                localField: "Filter.PackageIds",
                foreignField: "_id",
                as: "Package"
            }
        },
        {
            $unwind: {
                path: "$Package",
                preserveNullAndEmptyArrays: true
            }
        },

        {
            $project: {
                "_id": "$_id",
                "Active": "$Active",
                "DateCreated": "$DateCreated",
                "DateUpdated": "$DateUpdated",
                "BudgetCycleId": "$BudgetCycleId",
                "PermissionDataAccessId": "$PermissionDataAccessId",
                "Routine": "$Routine",
                "ExportType": "$ExportType",
                "UserName": "$UserName",
                "Name": "$Name",
                "Status": "$Status",
                "ReferenceBaseId": "$ReferenceBaseId",
                "SimulationPlaningId": "$SimulationPlaningId",
                "SimulationManagementId": "$SimulationManagementId",
                "TotalProcessing": "$TotalProcessing",
                "TotalProcessed": "$TotalProcessed",
                "DownloadLink": "$DownloadLink",
                "FileName": "$FileName",
                "PermissionDataAccessName": "$PermissionDataAccess.Name",
                "PackageName": "$Package.Name",
                //"Filter": "$Filter",
                "SimulationPlaning": "$SimulationPlaning",
                "SimulationName": {
                    $switch: {
                        branches: [
                            {
                                case: { $eq: ["$Routine", 1] },
                                then: "$ReferenceBase.Name"
                            },
                            {
                                case: { $eq: ["$Routine", 2] },
                                then: "$SimulationPlanning.Name"
                            },
                            {
                                case: { $eq: ["$Routine", 3] },
                                then: "$SimulationManagement.Name"
                            }
                        ],
                        default: null
                    }
                },
                "ManagerName": "$SimulationManagement.ManagerName"
            }
        },
        
        {
            $match: {
                "ManagerName" : "JOAO PAULO DE ANDRADE"
            }
        },

    ])

