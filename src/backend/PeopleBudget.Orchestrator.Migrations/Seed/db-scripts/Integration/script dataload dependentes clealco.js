var array = db.getCollection("HRPlatformIntegrationError").aggregate([
  {
    $match: {
      DateCreated: { $gt: ISODate("2025-12-01T00:00:00.000+0000") },
      TenantId: CSUUID("4C2B31C9-C8E5-4998-865D-F75B536147C7"),
      EntityType: "Dependent"
    }
  },

  // === EXTRAI O ID ===
  {
    $addFields: {
      idStart: { $indexOfBytes: [ "$IntegrationObject.Payload", "\"id\":\"" ] }
    }
  },
  {
    $addFields: {
      idValueStart: {
        $add: ["$idStart", { $strLenBytes: "\"id\":\"" }]
      }
    }
  },
  {
    $addFields: {
      idValueEnd: {
        $indexOfBytes: [
          "$IntegrationObject.Payload",
          "\"",
          "$idValueStart"
        ]
      }
    }
  },
  {
    $addFields: {
      extractedId: {
        $substrBytes: [
          "$IntegrationObject.Payload",
          "$idValueStart",
          { $subtract: ["$idValueEnd", "$idValueStart"] }
        ]
      }
    }
  },

  // === EXTRAI O NAME ===
  {
    $addFields: {
      nameStart: { $indexOfBytes: [ "$IntegrationObject.Payload", "\"name\":\"" ] }
    }
  },
  {
    $addFields: {
      nameValueStart: {
        $add: ["$nameStart", { $strLenBytes: "\"name\":\"" }]
      }
    }
  },
  {
    $addFields: {
      nameValueEnd: {
        $indexOfBytes: [
          "$IntegrationObject.Payload",
          "\"",
          "$nameValueStart"
        ]
      }
    }
  },
  {
    $addFields: {
      extractedName: {
        $substrBytes: [
          "$IntegrationObject.Payload",
          "$nameValueStart",
          { $subtract: ["$nameValueEnd", "$nameValueStart"] }
        ]
      }
    }
  },

  // AGRUPAMENTO
  {
    $group: {
      _id: "$extractedId",
      anyDoc: { $first: "$$ROOT" },
      count: { $sum: 1 }
    }
  },

  // PROJEÇÃO FINAL
  {
    $project: {
      _id: 0,
      PayloadId: "$_id",
      Name: "$anyDoc.extractedName",
      FirstError: { $arrayElemAt: ["$anyDoc.ErrorList", 0] },
    }
  },

  { $sort: { Name: 1 } }
]).toArray();
var fs = require('fs');
var path = require('path');
if (array.length > 0) {
var json = array;
var fields = Object.keys(json[0]);
var replacer = function (key, value) { return value === null ? '' : value };
var csv = json.map(function (row) {
return fields.map(function (fieldName) {
return JSON.stringify(row[fieldName], replacer);
}).join(';');
});
csv.unshift(fields.join(';')); // adiciona o header
csv = csv.join('\r\n');
// Define o diretório e o nome do arquivo
var directory = 'C:\\Fontes'; // Defina o caminho do diretório
var filePath = path.join(directory, 'dependentes.csv'); // Cria o caminho completo do arquivo
// Salva o CSV no diretório especificado
fs.writeFileSync(filePath, csv);
print(`CSV salvo com sucesso no arquivo '${filePath}'.`);
}
else {
print("Result is Empty");
}