// 1️⃣ Buscar os registros divergentes e armazenar os _ids
var idsParaExcluir = db.getCollection("SimulationManagementTurnoverCurve")
.aggregate([
  {
    $match: {
      Active: true,
      "SimulationManagementId" : CSUUID("5DA286AB-C278-4CB1-A37A-03380D375D47")
    }
  },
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
        $or: [
          { $ne: ["$costCenter.EmployerId", "$accountingItem.EmployerId"] },
          { $ne: ["$costCenter.EmployerId", "$valueClass.EmployerId"] },
          { $ne: ["$accountingItem.EmployerId", "$valueClass.EmployerId"] }
        ]
      }
    }
  },

  { $project: { _id: 1 } }

])
.toArray()
.map(x => x._id);


// 2️⃣ Ver quantos serão excluídos
print("Total de registros para excluir:", idsParaExcluir.length);


// 3️⃣ Executar delete (só execute se tiver certeza!)
if (idsParaExcluir.length > 0) {
  var resultado = db.getCollection("SimulationManagementTurnoverCurve")
    .deleteMany({ _id: { $in: idsParaExcluir } });

  print("Registros removidos:", resultado.deletedCount);
} else {
  print("Nenhum registro divergente encontrado.");
}