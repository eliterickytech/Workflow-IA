db.getCollection("Employee").find({ "Registration" : "180701000149" })
db.getCollection("SimulationManagementCollaborator").find({ "EmployeeId" : CSUUID("51A5708C-4903-4A2C-B8FA-73993A59B495") })

db.getCollection("SimulationManagement").find({ "Name" : "GDM AR _ rev01" })
db.getCollection("BudgetCycle").find({ "SimulationManagementId" : CSUUID("D76EB236-B042-436B-891B-C45A6AC23271") }, { "_id" : 1 })

db.getCollection("BudgetAllocation").find({ 
    "BudgetCycleId" : CSUUID("CFAECB6B-EC8C-4982-8934-134889B827AA"),
//   "EmployeeId" : CSUUID("51A5708C-4903-4A2C-B8FA-73993A59B495"),
	"YearMonth" : 202510,
//	"Type" : { "$in": [1, 2] },
		"Type" :  1
     }, {"Accountings" : 0}).sort({ "YearMonth": -1 })  

db.getCollection("BudgetCycle").find({ "ReferenceBaseId" : CSUUID("EEE07CF8-D287-4104-9DB1-1D6A7661C9AE") },)
     
db.getCollection("SimulationManagementCollaborator").find({ "EmployeeId" : CSUUID("74999E76-A3BF-42D9-8F84-1DF750645150") })

db.getCollection("SimulationManagementCollaborator").find({ "TransferOrLoan" : { "$ne" : null } })
