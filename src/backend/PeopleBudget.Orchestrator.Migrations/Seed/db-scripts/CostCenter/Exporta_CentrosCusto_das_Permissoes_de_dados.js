db.PermissionDataAccess.aggregate([
  {
    $match: {
      Active: true,
      "Name" : {
                    $in: [
                        "AR_RMR_FRANQUIAS_CANAIS COMERCIAL",
                        "AR_SERVIÇOS CORPORATIVOS",
                        "AUDITORIA",
                        "BC's N1 AR",
                        "BC's N1 Plataformas",
                        "BC's N1 Segmentos",
                        "CEO AUDITORIA, CONTROLES INTERNOS E CONSELHOS E COMITES",
                        "CLOUD + PROJETOS",
                        "CONTROLES INTERNOS E COMPLIANCE",
                        "DIGITAL COMMERCE",
                        "DIRETORIA DE PLANEJAMENTO E CONTROLADORIA",
                        "AR - DIRETORIA",
                        "AR - MI",
                        "AR_ DRG LE & DRG Setor Publico",
                        "AR_CUSTOMER SUCESS + ÓLEO E GÁS",
                        "AR_DIRETORIA COMERCIAL + DIRETORIA DE OPERAÇÕES",
                        "AR_DRG BH & DRG NE",
                        "AR_EV & Digital",
                        "AR_GERAÇÃO DE DEMANDA",
                        "AR_RMR_DRG IP",
                        "AR_DRG Diretoria Executiva SMB",
                        "INTEGRACOES - ERP BANKING",
                        "JUR - CIVEL, CONTENCIOSO, TRIBUTARIO E TRABALHISTA",
                        "JUR - DIRETORIA JURIDICA",
                        "JUR - SOCIETARIO",
                        "JUR CONTRATOS",
                        "M&A",
                        "MARKETING (Anterior)",
                        "PLANEJAMENTO - AR",
                        "PLANEJAMENTO CORPORATIVO E CONTROLADORIA",
                        "PLANEJAMENTO E CONTROLADORIA",
                        "PLANEJAMENTO PLATAFORMAS E TECHFIN",
                        "PLANEJAMENTO PROJETOS",
                        "PLATAFORMAS",
                        "PLATAFORMAS_GESTÃO PRODUTO RH",
                        "PLATAFORMAS_JCT_CONSOLIDADO",
                        "PMO IM INTEGRACOES",
                        "PMO PLATAFORMAS + Projeto Gestão",
                        "PRODUTOS E SOLUÇÕES CROSS",
                        "DIRETORIA TI, ENGENHARIA E JCT",
                        "DRG RJ",
                        "DRG RS_SAUDE",
                        "DRG SP",
                        "FSW BH PDS E PROFESSIONAL SERVICES",
                        "GESTOR_PLATAFORMAS_CLOUD",
                        "GESTÃO DE RI E SUSTENTABILIDADE",
                        "Gestao_AF",
                        "Global",
                        "HEALTHCARE",
                        "HEALTHCARE - CINTIA",
                        "IDEIA + Projetos",
                        "RH&MKT_CONSULTORIAS + RECRUTAMENTO",
                        "RH&MKT_CULTURA E CHANGE",
                        "RH&MKT_DESIGN RH",
                        "RH&MKT_FULL",
                        "RH_FULL",
                        "RIG",
                        "Segmentos (Antigo)",
                        "Segmentos Produção",
                        "Suporte e Sustentação Plataformas",
                        "TECHFIN E SUPPLIER",
                        "TECNOLOGIA & RESEARCH + PROJETOS",
                        "TI + PROJETOS - GESTOR 1",
                        "TI + Produto RH",
                        "Totvs Large Enterprise e Setor Publico",
                        "UNIBUSINESS",
                        "PROGRAMA JUPITER - PROTHEUS",
                        "PROJETO INSIGHTS",
                        "Perfil Piloto",
                        "Plataformas_Programa Júpiter",
                        "Plataformas_Projeto Gestão de Risco",
                        "Plataformas_Projeto IPaas API Gateway",
                        "SEGMENTOS PROFESSIONAL SERVICES E JÚPITER",
                        "EXPERIÊNCIA DO CLIENTE ANA LUISA",
                        "EXPERIÊNCIA DO CLIENTE JACKELINE SILVA",
                        "EXPERIÊNCIA DO CLIENTE TAIANE ALVES",
                        "EXPERIÊNCIA DO CLIENTE VANESSA MARTINS",
                        "EXPERIÊNCIA DO CLIENTE SUELLEN",
                        "RISCOS E COMPLIANCE",
                        "PLATAFORMA RH - Capital e Experiência Humana",
                        "PLATAFORMA RH - Folha de Pagamento e Rotinas",
                        "PLATAFORMA RH - Jornadas de Trabalho",
                        "PLATAFORMA RH - Arquitetura e Plataforma",
                        "PLATAFORMA RH - Sucesso do Cliente",
                        "PLATAFORMA RH - Comercial",
                        "PLATAFORMA RH - Operações Cross",
                        "PLATAFORMA RH - Planejamento, Novos Negócios e Expertise",
                        "CEO_CONSELHO E COMITES, POOL E ESPAÇO GOURMET",
                        "TI_GESTÃO MAUREN",
                        "DIRETORIA CST",
                        "ADM GENTE E CENTRAL DE ARQUIVOS",
                        "GESTAO DE SERVICOS JURIDICOs, GENTE E SESMT",
                        "SUPRIMENTOS",
                        "GESTAO ACF E VIAGENS",
                        "FACILITIES",
                        "PROCUREMENT, FACILITIES E VIAGENS",
                        "GESTAO DE ADQUIRIDAS",
                        "GESTAO DE CONTRATOS, FATURAMENTO E SENHAS",
                        "GESTAO DE RECEITA RECORRENTE",
                        "APURACAO DE RESULTADOS",
                        "PMO LOCAL",
                        "GESTAO DE RECEITAS E APURACAO DE RESULTADOS",
                        "COMISSOES",
                        "TESOURARIA",
                        "GESTAO CONTAS A RECEBER",
                        "CONTROLES FINANCEIROS",
                        "SEGMENTOS VeD",
                        "SEGMENTOS AGROINDUSTRIA",
                        "SEGMENTOS SUPPLY CHAIN + PROGRAMA JÚPITER DataSul",
                        "SEGMENTOS VeD CLOUD",
                        "SEGMENTOS VeD GESTAO SUPORTE GUILHERME FORTES ROCHA",
                        "SEGMENTOS VeD GESTAO SUPORTE RENATO BELFORTE",
                        "SEGMENTOS VeD GESTAO SUPORTE JULIO CESAR DA SILVA",
                        "SEGMENTOS VeD GESTAO CUSTOMER SUCCESS VED",
                        "SEGMENTOS VeD GESTAO CES DISTRIBUICAO VED",
                        "SEGMENTOS VeD CSO",
                        "SEGMENTOS VeD LUIZ ALVAREZ",
                        "SEGMENTOS VeD LEANDRO DOS ANJOS MOURA",
                        "SEGMENTOS VeD WILSON BARBOSA VIEIRA",
                        "SEGMENTOS VeD SLEDE DOS SANTOS POMA",
                        "SEGMENTOS VeD MODA",
                        "SEGMENTOS VeD RENATO ALVES DA SILVA",
                        "SEGMENTOS VeD MARCIO VINICIUS OLIVEIRA SENA",
                        "SEGMENTOS VeD JEFFERSON ALEXANDRE DOS SANTOS",
                        "SEGMENTOS VeD SILAS HENRIQUE DE OLIVEIRA LOPES",
                        "SEGMENTOS VeD CARINA CAMILLO CLEMENTINO",
                        "SEGMENTOS VeD GPG LIBONI",
                        "DIRETORIA EXECUTIVA SMB E VERTICAIS",
                        "SUPERMERCADOS E HOSPITALITY",
                        "SUPERMERCADOS - ENGENHARIA",
                        "SUPERMERCADOS - FSW",
                        "SUPERMERCADOS - IMPLANTACAO",
                        "SUPERMERCADOS - OPERACOES",
                        "SUPERMERCADOS - PDV CANAIS DE VENDAS E PARCERIAS",
                        "SUPERMERCADOS - PRIME E ASSAI",
                        "SUPERMERCADOS - RESULTADO",
                        "SUPERMERCADOS - SUPORTE",
                        "SUPERMERCADOS - TRIBE COMERCIAL",
                        "SUPERMERCADOS - VENDAS",
                        "SUPERMERCADOS - VENDAS BASE",
                        "SUPERMERCADOS - VENDAS NORTE",
                        "GESTAO DE SERVICOS SUPERMERCADO",
                        "GESTAO GESTAO COMERCIAL SUPERMERCADO",
                        "HOSPITALITY THIAGO ROCHA",
                        "HOSPITALITY RONALD CARINI",
                        "HOSPITALITY MICHELLE SILVA",
                        "HOSPITALITY GABRIEL HERNANDES",
                        "HOSPITALITY QUESLEI MACIEL",
                        "HOSPITALITY CARLOS ROBERTO SOBRINHO",
                        "HOSPITALITY RODOLFO ANTUNES",
                        "HOSPITALITY AYRES MELLO",
                        "HOSPITALITY DIEGO TASCH",
                        "SEGMENTOS ESTRATÉGIA DE SEGMENTOS",
                        "SEGMENTOS VeD HUGO",
                        "EXPERIÊNCIA DO CLIENTE IARA",
                        "EXPERIÊNCIA DO CLIENTE JULIANA",
                        "SEGMENTOS DIGITAL COMMERCE",
                    ]
                },
      $or: [
        { "CostCenters.AllowAll": false, "CostCenters.Items.0": { $exists: true } },
        { "CostCenterGroups.AllowAll": false, "CostCenterGroups.Items.0": { $exists: true } }
      ]
    }
  },
  // Para expandir o processamento de cada documento
  { $unwind: { path: "$_id", preserveNullAndEmptyArrays: true } },

  // Primeiro tratamos permissões diretas por CostCenter
  {
    $lookup: {
      from: "CostCenter",
      let: { ccIds: "$CostCenters.Items" },
      pipeline: [
        { $match: { $expr: { $and: [{ $in: ["$_id", "$$ccIds"] }, { $eq: ["$Active", true] }] } } },
        { $project: { _id: 1, Code: 1, Name: 1 } }
      ],
      as: "DirectCostCenters"
    }
  },

  // Agora tratamos permissões via grupos
  {
    $lookup: {
      from: "CostCenterGroup",
      let: { groupIds: "$CostCenterGroups.Items" },
      pipeline: [
        { $match: { $expr: { $and: [{ $in: ["$_id", "$$groupIds"] }, { $eq: ["$Active", true] }] } } },
        {
          $graphLookup: {
            from: "CostCenterGroup",
            startWith: "$_id",
            connectFromField: "_id",
            connectToField: "ParentGroupId",
            as: "Descendants",
            restrictSearchWithMatch: { Active: true }
          }
        },
        {
          $project: {
            AllGroups: { $concatArrays: [["$_id"], "$Descendants._id"] },
            Name: 1
          }
        }
      ],
      as: "GroupHierarchy"
    }
  },

  // Resolvendo os centros de custo de todos os grupos (incluindo descendentes)
  {
    $lookup: {
      from: "CostCenterGroupCostCenter",
      let: {
        allGroupIds: {
          $reduce: {
            input: "$GroupHierarchy.AllGroups",
            initialValue: [],
            in: { $setUnion: ["$$value", "$$this"] }
          }
        }
      },
      pipeline: [
        { $match: { $expr: { $and: [{ $in: ["$CostCenterGroupId", "$$allGroupIds"] }, { $eq: ["$Active", true] }] } } },
        { $project: { CostCenterId: 1, CostCenterGroupId: 1 } }
      ],
      as: "GroupCostCenters"
    }
  },

  // Buscar os CostCenters dos grupos
  {
    $lookup: {
      from: "CostCenter",
      let: { ids: "$GroupCostCenters.CostCenterId" },
      pipeline: [
        { $match: { $expr: { $and: [{ $in: ["$_id", "$$ids"] }, { $eq: ["$Active", true] }] } } },
        { $project: { _id: 1, Code: 1, Name: 1 } }
      ],
      as: "GroupCostCenterDetails"
    }
  },

  // Unificar os resultados
  {
    $project: {
      PermissionDataAccessName: "$Name",
      CostCenters: {
        $setUnion: [
          "$DirectCostCenters",
          "$GroupCostCenterDetails"
        ]
      }
    }
  },
  { $unwind: "$CostCenters" },
  {
    $lookup: {
      from: "CostCenterGroupCostCenter",
      localField: "CostCenters._id",
      foreignField: "CostCenterId",
      as: "CostCenterGroupLink"
    }
  },
  {
    $lookup: {
      from: "CostCenterGroup",
      localField: "CostCenterGroupLink.CostCenterGroupId",
      foreignField: "_id",
      as: "CostCenterGroup"
    }
  },
  {
    $project: {
      PermissionDataAccessName: 1,
      CostCenterGroupName: { $arrayElemAt: ["$CostCenterGroup.Name", 0] },
      CostCenterCode: "$CostCenters.Code",
      CostCenterName: "$CostCenters.Name"
    }
  }
])
