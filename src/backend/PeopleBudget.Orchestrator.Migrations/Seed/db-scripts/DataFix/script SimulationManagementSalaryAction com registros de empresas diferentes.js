db.getCollection("SimulationManagementSalaryAction").aggregate([
  {
    $match: {
      Active: true,
      "SimulationManagementId" : CSUUID("EAECB891-3D88-4092-BE63-8D9255C0E01D")
    }
  },

  {
    $lookup: {
      from: "Establishment",
      localField: "EstablishmentId",
      foreignField: "_id",
      as: "establishment"
    }
  },
  { $unwind: "$establishment" },

  {
    $lookup: {
      from: "CostCenter",
      localField: "CostCenterId",
      foreignField: "_id",
      as: "costCenter"
    }
  },
  { $unwind: "$costCenter" },


  {
    $lookup: {
      from: "AccountingItem",
      localField: "AccountingItemId",
      foreignField: "_id",
      as: "accountingItem"
    }
  },
  { $unwind: "$accountingItem" },


  {
    $lookup: {
      from: "ValueClass",
      localField: "ValueClassId",
      foreignField: "_id",
      as: "valueClass"
    }
  },
  { $unwind: "$valueClass" },


  {
    $project: {
      EmployerId: "$EmployerId",
      EstablishmentEmployerId: "$establishment.EmployerId",
      CostCenterEmployerId: "$costCenter.EmployerId",
      AccountingItemEmployerId: "$accountingItem.EmployerId",
      ValueClassEmployerId: "$valueClass.EmployerId"
    }
  },

  // Filtrar quando NÃO são todos iguais
  {
    $match: {
      $expr: {
        $not: {
          $and: [
            { $eq: ["$EmployerId", "$EstablishmentEmployerId"] },
            { $eq: ["$EmployerId", "$CostCenterEmployerId"] },
            { $eq: ["$EmployerId", "$AccountingItemEmployerId"] },
            { $eq: ["$EmployerId", "$ValueClassEmployerId"] }
          ]
        }
      }
    }
  },

//  { $count: "TotalDivergentes" }

])