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
                    "BudgetCycleId": CSUUID("2C0873CC-776E-459D-94B2-EC291EC19ED4"),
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
                    //"BudgetAllocation.Year": 2025,
                    "BudgetAllocation.Month": 6,
                }
            },

            { "$unwind": { "path": "$BudgetAllocation.Accountings", "preserveNullAndEmptyArrays": true } },

            {
                $group: {
                    _id: {
                        Year: "$BudgetAllocation.Year",
                        Month: "$BudgetAllocation.Month",
                        ManagerName: "$ManagerName",
                        Status: "$Status",
                        EmployerId: "$BudgetAllocation.EmployerId",
                        EstablishmentId: "$BudgetAllocation.EstablishmentId",
                        CostCenterId: "$BudgetAllocation.CostCenterId",
                        AccountingItemId: "$BudgetAllocation.AccountingItemId",
                        ValueClassId: "$BudgetAllocation.ValueClassId",
                        LedgerAccountId: "$BudgetAllocation.Accountings.LedgerAccountId"
                    },
                    Value: { $sum: "$BudgetAllocation.Accountings.Money.Value" }
                }
            },

//            {
//                $match: {
//                    "Value": NumberDecimal("8249.9")
//                }
//            },

            {
                "$lookup": {
                    "from": "LedgerAccount",
                    "localField": "_id.LedgerAccountId",
                    "foreignField": "_id",
                    "as": "LedgerAccount"
                }
            },
            { "$unwind": { "path": "$LedgerAccount", "preserveNullAndEmptyArrays": true } },

            {
                "$lookup": {
                    "from": "CostCenter",
                    "localField": "_id.CostCenterId",
                    "foreignField": "_id",
                    "as": "CostCenter"
                }
            },
            { "$unwind": { "path": "$CostCenter", "preserveNullAndEmptyArrays": true } },

            {
                "$lookup": {
                    "from": "AccountingItem",
                    "localField": "_id.AccountingItemId",
                    "foreignField": "_id",
                    "as": "AccountingItem"
                }
            },
            { "$unwind": { "path": "$AccountingItem", "preserveNullAndEmptyArrays": true } },

            {
                "$lookup": {
                    "from": "ValueClass",
                    "localField": "_id.ValueClassId",
                    "foreignField": "_id",
                    "as": "ValueClass"
                }
            },
            { "$unwind": { "path": "$ValueClass", "preserveNullAndEmptyArrays": true } },

            {
                "$lookup": {
                    "from": "Establishment",
                    "localField": "_id.EstablishmentId",
                    "foreignField": "_id",
                    "as": "Establishment"
                }
            },
            { "$unwind": { "path": "$Establishment", "preserveNullAndEmptyArrays": true } },


            {
                "$match": {
                    "CostCenter.Code": "TRBD00CLD",
                    "AccountingItem.Number": "0900",
                    "ValueClass.Number": "T0111",
                    "Establishment.ExternalCode":"02501000200"
                }
            },

            {
                $match: {
                    $expr: {
                        $eq: [
                            { $replaceAll: { input: "$LedgerAccount.Code", find: ".", replacement: "" } },
                            "410601010104"
                        ]
                    }
                }
            },


            {
                $project: {
                    _id: 0,
                    Year: "$_id.Year",
                    Month: "$_id.Month",
                    Status: "$_id.Status",
                    CostCenterCode: "$CostCenter.Code",
                    AccountingItemCode: "$AccountingItem.Number",
                    ValueClassCode: "$ValueClass.Number",
                    LedgerAccountCode: "$LedgerAccount.Code",
                    EstablishmentCode: "$Establishment.ExternalCode",
                    ManagerName: "$_id.ManagerName",
                    LedgerAccountValue: "$Value"
                }
            },

        ]

    )