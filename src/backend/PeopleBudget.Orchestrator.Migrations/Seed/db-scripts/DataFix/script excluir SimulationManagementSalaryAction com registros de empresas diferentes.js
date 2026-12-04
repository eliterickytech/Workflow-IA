// 1️⃣ Gerar lista de IDs divergentes
var idsParaExcluir = db.getCollection("SimulationManagementSalaryAction")
.aggregate([

  {
    $match: {
      Active: true,
      SimulationManagementId: CSUUID("EAECB891-3D88-4092-BE63-8D9255C0E01D")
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
    $match: {
      $expr: {
        $not: {
          $and: [
            { $eq: ["$EmployerId", "$establishment.EmployerId"] },
            { $eq: ["$EmployerId", "$costCenter.EmployerId"] },
            { $eq: ["$EmployerId", "$accountingItem.EmployerId"] },
            { $eq: ["$EmployerId", "$valueClass.EmployerId"] }
          ]
        }
      }
    }
  },

  { $project: { _id: 1 } }

])
.toArray()
.map(x => x._id);


// 2️⃣ Conferir quantidade antes de deletar
print("Total de divergentes:", idsParaExcluir.length);


// 3️⃣ Executar delete
//if (idsParaExcluir.length > 0) {
//
//  var resultado = db.getCollection("SimulationManagementSalaryAction")
//    .deleteMany({ _id: { $in: idsParaExcluir } });
//
//  print("Registros removidos:", resultado.deletedCount);
//
//} else {
//
//  print("Nenhum registro divergente encontrado.");
//
//}