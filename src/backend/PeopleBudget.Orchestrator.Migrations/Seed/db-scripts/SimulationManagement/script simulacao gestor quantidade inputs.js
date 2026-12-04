var array = db.getCollection("SimulationManagement").aggregate([

  {
    $match: {
      Name: {
        $in: [
        "2026"
        ,"20/10/2025"
        ,"01 - Júpiter Protheus"
        ,"0R26 - Services testes"
        ,"1. Oficial OR_2026"
        ,"2% em Julho"
        ,"20251016 - SIMULADOR KOGA"
        ,"AF GESTAO"
        ,"Ayres2"
        ,"CCs Legado Segmentos_Gabi"
        ,"Cenário Base v2"
        ,"Centro de custo legado segmentos Diego"
        ,"Centro de custo legado segmentos Ju"
        ,"Centros de Custos Legado Sabrina OR 2026"
        ,"Colaboradores"
        ,"Colaboradores Farmer - 2026"
        ,"Comercial"
        ,"CONTABILIDADE_FISCAL"
        ,"Curva de férias Backoffie OR26"
        ,"Curva de Férias Marcelo"
        ,"DIANA D RODRIGUES"
        ,"Digital_v2"
        ,"DIREX - OR 2026"
        ,"Douglas 26"
        ,"DRGSP_OR26_04"
        ,"Engenharia"
        ,"Engenharia de Valor"
        ,"Evandro"
        ,"Exercício.ORC2026"
        ,"Ferias Fabricio"
        ,"fernanda Batista"
        ,"FP&A AR - 2026"
        ,"FP&A Proj. Sist. e Dados - Lore"
        ,"GDM AR _ rev04_PLAN"
        ,"Geral - Torres / Zampar - 21/10"
        ,"Gestão de Segmentos + CC´s legados"
        ,"Gestores - G0001"
        ,"Guilherme"
        ,"Guilherme Fortes Rocha"
        ,"Head Plataformas OR26"
        ,"HUGO FILIPE DUARTE DA SILVA"
        ,"IDG Final 2026"
        ,"Insights Fiscais OR 2026"
        ,"Julio Cesar Silva"
        ,"Júpiter_ORC_26"
        ,"Legal 26"
        ,"Luiz Alvarez"
        ,"Matos Junior"
        ,"Matuella OR26"
        ,"Oficial"
        ,"Operações - Orçamento 2026"
        ,"OR - Serviços Corporativo"
        ,"OR 2026 - CEO presidência"
        ,"OR 2026 - Diretoria Plataformas"
        ,"OR 2026 JTec v2"
        ,"OR 2026 TOTAL"
        ,"OR 26 + JAS - AQs"
        ,"OR Riscos e Compliance - Cenário 2"
        ,"OR2026"
		,"OR2026 Edu"
        ,"OR26"
        ,"OR26 - Dani Diniz"
        ,"OR26 - Diretoria Executiva SMB e Verticais"
        ,"OR26 - Fernanda Cunha - Versão 1 BAU"
        ,"OR26 - JAS - AGRO + OTL"
        ,"OR26 - TOTAL RH_V2"
        ,"OR26 - Totvs CRM e Gesplan"
        ,"OR26 - V1"
        ,"OR26 - VALIDADO PELA OPERAÇÃO"
        ,"OR26_V1_CES HEALTH"
        ,"Orç2026_SIM1"
        ,"ORC26 - simulação 1"
        ,"Orçamento - 2026"
        ,"Orçamento 2026"
        ,"Orçamento 2026 - Auditoria Interna"
        ,"Orçamento 2026 - Contas a Receber"
        ,"Orçamento 2026 - Kely"
        ,"Orçamento 2026 - Oficial"
        ,"Orçamento 2026 - RI & Sustentabilidade"
        ,"Orçamento 2026 - Suprimentos - OF"
        ,"Orçamento 2026 BH+RE"
        ,"Orçamento 2026 CES RM"
        ,"ORÇAMENTO 2026 CI, RISCOS E COMPLIANCE JAS2026"
        ,"Orçamento 2026 ERP Banking"
        ,"Orçamento 2026 PMO Plataformas"
        ,"Orçamento 2026_V1"
        ,"Orçamento 26 Mod Comiss"
        ,"Orçamento contencioso - 2026"
        ,"Orçamento FSW"
        ,"Orçamento Gente 2026"
        ,"Orçamento Hotelaria 2026"
        ,"Orçamento MD e Parcerias"
        ,"ORÇAMENTO O&G e CS 2026"
        ,"Orçamento Produto 2026"
        ,"Orçamento V1 2026 Pool EG"
        ,"Orçamento VO 2026"
        ,"Orcamento26"
        ,"Plataformas Payments"
		,"Produto"
        ,"Regiane Neves"
        ,"RIG_Orçamento_2026"
        ,"RJ Consultores + Bruno (Russia)"
        ,"Serv.Hosp"
        ,"Simulação - Luana e Cristian"
        ,"Simulação 1"
        ,"Simulação 2026"
        ,"Simulação Antenor usuário Sabrina"
        ,"Simulação Basilio"
        ,"Simulação CC Avelar"
        ,"Simulação Geral"
        ,"Simulação OR26 1"
        ,"Simulação Orçamento 2026"
        ,"Simulação PMO"
        ,"Simulação Time Juridico Contratos 2026"
        ,"Simulação William Neves - BASE"
        ,"Simulacao_Moda_1"
        ,"Simulação_OR2026"
        ,"Simulação_v1"
        ,"Simulacion de MI 2026 v1"
        ,"Societário"
        ,"Suimulação Carina"
        ,"Sumalacao_Oficial_TO_JAS_VAGAS V2 _ sem 2 HC de terceiros"
        ,"Supermercados Tribe Comercial 2026"
        ,"Suporte"
        ,"Supply"
        ,"TATIANE DE SOUZA BARROS LANDULFO"
        ,"Teste 1"
        ,"Teste Mauro"
        ,"Teste Rodolfo 2"
        ,"V1"
        ,"V2 - Comissões, RV, Produção"
        ,"VAGAS"
        ,"Vagas PMI Supply Chain OR26"
        ,"Validador OR2026"
        ,"VersãoFinal - OR26"
        ,"Vivian Moura Benfica Gazola"
        ,"Wilson Barbosa Vieira"
        ]
      },
        "ForApproval" : true,
        "Active" : true,
        "SimulationPlaninngId" : CSUUID("77CED907-6698-4DA8-BB5A-7D722259694E"),
    }
  },

  {
    $lookup: {
      from: "SimulationManagementSalaryAction",
      let: { simId: "$_id" },
      pipeline: [
        {
          $match: {
            $expr: {
              $eq: ["$SimulationManagementId", "$$simId"]
            }
          }
        },
        {
          $count: "total"
        }
      ],
      as: "salaryActionStats"
    }
  },
  
  {
    $lookup: {
      from: "SimulationManagementJob",
      let: { simId: "$_id" },
      pipeline: [
        {
          $match: {
            $expr: {
              $eq: ["$SimulationManagementId", "$$simId"]
            }
          }
        },
        {
          $count: "total"
        }
      ],
      as: "jobStats"
    }
  },
  
  {
    $lookup: {
      from: "SimulationManagementVacationCurve",
      let: { simId: "$_id" },
      pipeline: [
        {
          $match: {
            $expr: {
              $eq: ["$SimulationManagementId", "$$simId"]
            }
          }
        },
        {
          $count: "total"
        }
      ],
      as: "vacationCurveStats"
    }
  },
  
  {
    $lookup: {
      from: "SimulationManagementTurnoverCurve",
      let: { simId: "$_id" },
      pipeline: [
        {
          $match: {
            $expr: {
              $eq: ["$SimulationManagementId", "$$simId"]
            }
          }
        },
        {
          $count: "total"
        }
      ],
      as: "turnoverCurveStats"
    }
  },
  
  {
    $lookup: {
      from: "SimulationManagementTurnoverCurve",
      let: { simId: "$_id" },
      pipeline: [
        {
          $match: {
            $expr: {
              $eq: ["$SimulationManagementId", "$$simId"]
            }
          }
        },
        {
          $count: "total"
        }
      ],
      as: "turnoverCurveStats"
    }
  },
  
  {
    $lookup: {
      from: "SimulationManagementCollaborator",
      let: { simId: "$_id" },
      pipeline: [
        {
          $match: {
            $expr: {
              $eq: ["$SimulationManagementId", "$$simId"]
            }
          }
        },
        {
          $count: "total"
        }
      ],
      as: "collaboratorStats"
    }
  },
  
  {
    $lookup: {
      from: "SimulationManagementOvertime",
      let: { simId: "$_id" },
      pipeline: [
        {
          $match: {
            $expr: {
              $eq: ["$SimulationManagementId", "$$simId"]
            }
          }
        },
        {
          $count: "total"
        }
      ],
      as: "overtimeStats"
    }
  },

  {
    $project: {
      _id: 0,
      Name: 1,
      JobCount: {
        $ifNull: [
          { $arrayElemAt: ["$jobStats.total", 0] },
          0
        ]
      },
      VacationCurveCount: {
        $ifNull: [
          { $arrayElemAt: ["$vacationCurveStats.total", 0] },
          0
        ]
      },
      TurnoverCurveCount: {
        $ifNull: [
          { $arrayElemAt: ["$turnoverCurveStats.total", 0] },
          0
        ]
      },
      CollaboratorCount: {
        $ifNull: [
          { $arrayElemAt: ["$collaboratorStats.total", 0] },
          0
        ]
      },
      OvertimeCount: {
        $ifNull: [
          { $arrayElemAt: ["$overtime.total", 0] },
          0
        ]
      },
      SalaryActionCount: {
        $ifNull: [
          { $arrayElemAt: ["$salaryActionStats.total", 0] },
          0
        ]
      },

    }
  },
  
  {
    $sort: {
      "Name" : 1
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
// Define o diretório e o nome do arquivo
var directory = 'C:\\Fontes'; // Defina o caminho do diretório
var filePath = path.join(directory, 'simulacao_gestor_quantidade_inputs.csv'); // Cria o caminho completo do arquivo
// Salva o CSV no diretório especificado
fs.writeFileSync(filePath, csv);
print(`CSV salvo com sucesso no arquivo '${filePath}'.`);
}
else {
print("Result is Empty");
}