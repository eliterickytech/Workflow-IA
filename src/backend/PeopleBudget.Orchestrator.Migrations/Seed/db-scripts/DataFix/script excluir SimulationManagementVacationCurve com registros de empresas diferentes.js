// 1️⃣ Buscar os registros divergentes e armazenar os _ids
var idsParaExcluir = db.getCollection("SimulationManagementVacationCurve")
.aggregate([
  {
    $match: {
      Active: true,
      "SimulationManagementId" : CSUUID("8CB3DEED-6B70-4A6A-B4AD-152E553D9D76")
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
  var resultado = db.getCollection("SimulationManagementVacationCurve")
    .deleteMany({ _id: { $in: idsParaExcluir } });

  print("Registros removidos:", resultado.deletedCount);
} else {
  print("Nenhum registro divergente encontrado.");
}