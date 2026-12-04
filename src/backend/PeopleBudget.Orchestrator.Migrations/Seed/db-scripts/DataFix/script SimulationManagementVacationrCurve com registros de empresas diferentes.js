db.getCollection("SimulationManagementVacationCurve").aggregate([
  {
    $match: {
      Active: true,
      "SimulationManagementId" : CSUUID("8CB3DEED-6B70-4A6A-B4AD-152E553D9D76")
    }
  },
  // Lookup CostCenter
  {
    $lookup: {
      from: "CostCenter",
      localField: "CostCenterId",
      foreignField: "_id",
      as: "costCenter"
    }
  },
  { $unwind: "$costCenter" },

  // Lookup AccountingItem
  {
    $lookup: {
      from: "AccountingItem",
      localField: "AccountingItemId",
      foreignField: "_id",
      as: "accountingItem"
    }
  },
  { $unwind: "$accountingItem" },

  // Lookup ValueClass
  {
    $lookup: {
      from: "ValueClass",
      localField: "ValueClassId",
      foreignField: "_id",
      as: "valueClass"
    }
  },
  { $unwind: "$valueClass" },

  // Projetar EmployerIds
  {
    $project: {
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
            { $eq: ["$CostCenterEmployerId", "$AccountingItemEmployerId"] },
            { $eq: ["$CostCenterEmployerId", "$ValueClassEmployerId"] }
          ]
        }
      }
    }
  }

])