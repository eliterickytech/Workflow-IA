db.getCollection("SimulationManagement")
    .aggregate(
        [{
            "$match": {
                "Active": true,
                "ForApproval": true,
                /*"Status": {
                    "$in": [3, 4, 5, 6]
                },*/
                "BudgetCycleId": CSUUID("C8B2D284-DE7D-4FA1-8CD2-6F9374D6C898")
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
            "$unwind": "$BudgetCycle"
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
                "BudgetCycleId": "$BudgetCycle._id",
                "BudgetCycleName": "$BudgetCycle.Name",
                "CompanyGroupId": "$CompanyGroupId",
                "SimulationManagementId": "$SimulationManagementId",
                "SimulationManagementName": "$SimulationManagementName",
                "PermissionDataAccessId": "$PermissionDataAccessId",
                "PermissionDataCalculationId": "$PermissionDataCalculationId",
                "ManagerName": "$ManagerName"
            }
        }
        ]

    )