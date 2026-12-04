// =====================================================================
// DRHOPERACAO-XXXX — Extracao de Classes de Valor (mongosh)
// =====================================================================
// Uso: abrir o IntelliShell (Studio 3T) ou o mongosh no database do tenant do cliente.
// Gera um CSV (separador ";") em data/hr-peoplebudget/out/DRHOPERACAO-XXXX/classes-de-valor-yyyy-MM-dd.csv
// Mesmo layout da extracao entregue em 01/10/2026 (classes-de-valor-tenant-totvs-01102026.csv):
// Empresa; Codigo (Number); Code; Descricao; Ativo
// Traz todas as classes (ativas e inativas). Para limitar, descomente os filtros do $match.
// A pasta de saida (variavel directory) e criada automaticamente se nao existir:
// basta trocar DRHOPERACAO-XXXX pelo codigo da atividade.
// =====================================================================

var array = db.getCollection("ValueClass").aggregate([

  /* 1: Filtro inicial (opcional) */
  {
    $match: {
//      Active: true,
//      CompanyGroupId: CSUUID("2CD1D1F5-7CF3-4960-98C7-A870D769094E")
    }
  },

  /* 2: Empresa da classe */
  {
    $lookup: {
      from: "Employer",
      localField: "EmployerId",
      foreignField: "_id",
      as: "Employer"
    }
  },
  {
    $unwind: {
      path: "$Employer",
      preserveNullAndEmptyArrays: true
    }
  },

  /* 3: Colunas do CSV */
  {
    $project: {
      _id: 0,
      "Empresa": { $ifNull: ["$Employer.LegalName", ""] },
      "Codigo (Number)": { $trim: { input: { $ifNull: ["$Number", ""] } } },
      "Code": { $ifNull: ["$Code", ""] },
      "Descricao": { $ifNull: ["$Name", ""] },
      "Ativo": { $cond: ["$Active", "Sim", "Nao"] }
    }
  },

  /* 4: Ordem: empresa e codigo */
  {
    $sort: {
      "Empresa": 1,
      "Codigo (Number)": 1
    }
  }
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
// Define o diretorio e o nome do arquivo
// Saida da DRHOPERACAO-XXXX
var directory = 'data/hr-peoplebudget/out/DRHOPERACAO-XXXX'; // path.join normaliza para Windows
// Nome do arquivo: classes-de-valor-yyyy-MM-dd.csv (data local da execucao)
var now = new Date();
var pad2 = function (n) { return (n < 10 ? '0' : '') + n; };
var fileName = 'classes-de-valor-' + now.getFullYear() + '-' + pad2(now.getMonth() + 1) + '-' + pad2(now.getDate()) + '.csv';
var filePath = path.join(directory, fileName); // Cria o caminho completo do arquivo
// Cria o diretorio (e os pais) caso nao exista
if (!fs.existsSync(directory)) {
fs.mkdirSync(directory, { recursive: true });
}
// Salva o CSV no diretorio especificado
fs.writeFileSync(filePath, csv);
print(`CSV salvo com sucesso no arquivo '${filePath}'.`);
}
else {
print("Result is Empty");
}
