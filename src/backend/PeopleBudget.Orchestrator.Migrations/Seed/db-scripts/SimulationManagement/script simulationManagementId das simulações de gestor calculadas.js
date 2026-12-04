db.getCollection("SimulationManagement").find({ 
    "Active" : true,
    "SimulationPlaninngId" : CSUUID("77CED907-6698-4DA8-BB5A-7D722259694E"),
    "Status" : { "$in" : [3, 4, 5, 6] } ,
	"ForApproval" : true
	},	
  {
    _id: 1
  })