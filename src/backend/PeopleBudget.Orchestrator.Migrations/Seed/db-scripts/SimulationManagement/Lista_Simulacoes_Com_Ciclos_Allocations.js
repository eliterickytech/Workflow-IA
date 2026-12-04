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
                    "BudgetCycleId": CSUUID("2C0873CC-776E-459D-94B2-EC291EC19ED4")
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
                    "_id": "$SimulationManagementId",
                    "DateCreated": "$DateCreated",
                    "DateUpdated": "$DateUpdated",
                    "ContextId": "$ContextId",
                    "BudgetCycleId": "$BudgetCycle._id",
                    "BudgetCycleName": "$BudgetCycle.Name",
                    "CompanyGroupId": "$CompanyGroupId",
                    "SimulationManagementId": "$SimulationManagementId",
                    "SimulationManagementName": "$SimulationManagementName",
                    "PermissionDataAccessId": "$PermissionDataAccessId",
                    "PermissionDataCalculationId": "$PermissionDataCalculationId",
                    "SimulationPlaninngId": "$SimulationPlaninngId",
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

            {
                "$unwind": "$BudgetAllocation"
            },

//            {
//                "$limit": 10
//            },
            
            {
                "$lookup": {
                    "from": "CostCenter",
                    "localField": "CostCenterEmployeeId",
                    "foreignField": "_id",
                    "as": "CostCenter"
                }
            },
            
            {
                "$unwind": { "path": "$CostCenter", "preserveNullAndEmptyArrays": true }
            },
            
            {
                "$match": {
                    "CostCenter.Code": {
                        "$in": ["831100105", "TRB100FSS"]
                    }
                }
            },
            
        ]

    )