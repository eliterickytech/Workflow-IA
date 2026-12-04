db.getCollection("SimulationPlanning")
    .aggregate(
        [{
            "$match": {
                "Active": true,
                "Status": {
                    "$in": [4]
                },
                "BudgetCycleId": CSUUID("C8B2D284-DE7D-4FA1-8CD2-6F9374D6C898")
            }
        },

        {
            "$project": {
                "_id": "$_id",
                "Status": "$Status",
                "ContextId": "$BudgetCycleId",
                "CompanyGroupId": "$CompanyGroupId",
                "SimulationPlanningId": "$_id",
                "SimulationPlanningName": "$Name"
            }
        },

        {
            "$lookup": {
                "from": "BudgetCycle",
                "localField": "SimulationPlanningId",
                "foreignField": "SimulationPlanningId",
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
                "_id": "$SimulationPlanningId",
                "Status": "$Status",
                "ContextId": "$ContextId",
                "BudgetCycleId": "$BudgetCycle._id",
                "BudgetCycleName": "$BudgetCycle.Name",
                "CompanyGroupId": "$CompanyGroupId",
                "SimulationPlanningName": "$SimulationManagementName"
            }
        }
        ]

    )