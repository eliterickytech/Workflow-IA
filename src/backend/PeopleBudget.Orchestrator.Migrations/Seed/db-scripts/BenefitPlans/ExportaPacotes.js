var array =
db.getCollection("SimulationManagement")
    .aggregate(
        [
            {
                "$match": {
                    "Active": true,
                    "ForApproval": true,
                    "Status": {
                        "$in": [3, 4, 5, 6]
                    },
                    "BudgetCycleId": CSUUID("C8B2D284-DE7D-4FA1-8CD2-6F9374D6C898"),
                    "ManagerName": {
                        $in: [
                            "ALAIM PORTO ALVARENGA",
                            "ANDRE TORRES RODRIGUES",
                            "ANDREA COELHO DE ARAUJO",
                            "ANGELA FERREIRA NOVO",
                            "CAIO ALEXANDRE GRIGOLI",
                            "CAMILO RIBEIRO DA SILVA",
                            "CRISTIANO TURQUETO NOBREGA",
                            "DANIEL KHYM CHO",
                            "DANIELLA FILIPINI RODRIGUES BIANCO",
                            "DUANE SANTOS DE OLIVEIRA",
                            "EDUARDO JACOMETTI DE SOUZA",
                            "ERICK FELIPE FERREIRA DOS SANTOS",
                            "EUDECIR BENJAMIN WELTER",
                            "FABIANO PEDRO ESPINDOLA",
                            "FERNANDA ALVARENGA BESERRA",
                            "FERNANDA MORINI ALEXANDRE",
                            "GABRIELA GOMES DA ROCHA",
                            "GLAUCIA GISELE BROLO ATTUY",
                            "JESSICA GIACOMET",
//                            "JOAO PAULO DE ANDRADE",
//                            "KAIQUE PEREIRA ALVES DE ANDRADE",
//                            "KELVEN MOSCARDO RIBEIRO",
//                            "LEONARDO DALMARCO DE MIRANDA",
//                            "MARA MAEHARA BAIAO",
//                            "MAUREN VEIGA ORLANDI",
//                            "MAURICIO TSUYOSHI TAKAKURA",
//                            "MAYARA CONCEICAO PEREIRA DE PAULA",
//                            "MEIRE DA SILVA",
//                            "MONICA MOREIRA BARBOSA BONICELLI",
//                            "PATRICIA ALVES DA SILVA",
//                            "PAULO RENATO BRAGA CAMILO",
//                            "PRISCILA MONTEIRO ORTEGA CADINA",
//                            "RAFAELA DE ANDRADE CECHINEL",
//                            "RAISSA DE ANDRADE ABREU",
//                            "RENATO GONCALVES GOLDZVAIG",
//                            "RENATO SANTOS LUZ",
//                            "ROBSON CAMPOS DA SILVA",
//                            "SUELLEN SANTANA DE OLIVEIRA",
//                            "THIAGO AUGUSTO LEITE QUADROS",
//                            "TOBIAS JUNGE BAUM",
//                            "VANESSA APARECIDA DIAS FERREIRA",
//                            "Giovani Leandro Zago",
//                            "Tiago Alberto de Melo"
                        ]
                    }
                }
            },
            {
                "$project": {
                    "_id": "$_id",
                    "DateCreated": "$DateCreated",
                    "DateUpdated": "$DateUpdated",
                    "ContextId": "$BudgetCycleId",
                    "CompanyGroupId": "$CompanyGroupId",
                    "SimulationManagementId": "$_id",
                    "SimulationManagementName": "$Name",
                    "PermissionDataAccessId": "$PermissionDataAccessId",
                    "PermissionDataCalculationId": "$PermissionDataCalculationId",
                    "SimulationPlaninngId": "$SimulationPlaninngId",
                    "ManagerName": "$ManagerName",
                    "Status": "$Status"
                }
            },
            {
                "$lookup": {
                    "from": "BudgetCycle",
                    "localField": "SimulationManagementId",
                    "foreignField": "SimulationManagementId",
                    "as": "BudgetCycle"
                }
            },
            {
                "$unwind": { "path": "$BudgetCycle", "preserveNullAndEmptyArrays": true }
            },
            {
                "$match": {
                    "BudgetCycle.Active": true
                }
            },
            {
                "$project": {
                    "_id": 0,
                    //                    "_id": "$SimulationManagementId",
                    //                    "DateCreated": "$DateCreated",
                    //                    "DateUpdated": "$DateUpdated",
                    //                    "ContextId": "$ContextId",
                    "BudgetCycleId": "$BudgetCycle._id",
                    //                    "BudgetCycleName": "$BudgetCycle.Name",
                    //                    "CompanyGroupId": "$CompanyGroupId",
                    //                    "SimulationManagementId": "$SimulationManagementId",
                    "SimulationManagementName": "$SimulationManagementName",
                    "PermissionDataAccessId": "$PermissionDataAccessId",
                    //                    "PermissionDataCalculationId": "$PermissionDataCalculationId",
                    //                    "SimulationPlaninngId": "$SimulationPlaninngId",
                    "ManagerName": "$ManagerName",
                    "Status": "$Status"
                }
            },

            {
                "$lookup": {
                    "from": "BudgetAllocation",
                    "localField": "BudgetCycleId",
                    "foreignField": "BudgetCycleId",
                    "as": "BudgetAllocation"
                }
            },
            { "$unwind": { "path": "$BudgetAllocation", "preserveNullAndEmptyArrays": true } },

            {
                "$match": {
                    "BudgetAllocation.Active": true,
                }
            },

            {
                "$addFields": {
                    "AccountingFilters": {
                        "$filter": {
                            "input": "$BudgetAllocation.Accountings",
                            "as": "item",
                            "cond": {
                                "$in": ["$$item.LedgerAccountId", [
                                    CSUUID("54430600-EAE5-43E1-9909-945421155BBE"),
                                    CSUUID("4CBD2F00-EFC9-450E-9918-63AB55EE9099"),
                                    CSUUID("FB2C4A00-CADA-4275-8FF4-34ED8E4F595B"),
                                    CSUUID("EA379000-A5F7-45ED-BAFF-2572792F19A7"),
                                    CSUUID("374E9600-46D9-4D4C-A1B0-755F335C954F"),
                                    CSUUID("714ECF00-9A98-43AA-91BD-8A62703108B9"),
                                    CSUUID("0F41EA00-8E0E-4F39-8828-B7504B08CA4B"),
                                    CSUUID("E0957901-B7E9-43FD-AC38-AE5E32294C5D"),
                                    CSUUID("ECA4E701-737F-4DB6-8DCE-0ABA64FC62A3"),
                                    CSUUID("F7CE1902-A8DB-417B-B8BE-209325B5D51A"),
                                    CSUUID("597F9F02-0CE1-4211-A691-3A87FE21521D"),
                                    CSUUID("1EBC2603-F9B1-40FA-9DD3-1E77B5836639"),
                                    CSUUID("666C6003-15E1-42C1-984A-FDA2A5FAB2CF"),
                                    CSUUID("BAF76903-0109-4DB9-A3B0-D438F362A989"),
                                    CSUUID("9D801E04-326C-4C65-8AB4-DB1891EE1F80"),
                                    CSUUID("47D08904-260F-4200-A36E-4D71C1DE22BC"),
                                    CSUUID("E833A304-FA5F-44E4-852F-497E6AC51659"),
                                    CSUUID("5706A804-86A9-4B8B-A6CB-FE87FDD8C9BC"),
                                    CSUUID("6FF1F304-6982-42B4-B6E6-348E9DB202F2"),
                                    CSUUID("BBC33305-9697-40FC-B583-3A4CA6C592F5"),
                                    CSUUID("C9AC4205-5E74-4358-9208-AEE3FAE6A9D3"),
                                    CSUUID("8A4AB105-C661-458B-AF6D-B8E7FA7CF052"),
                                    CSUUID("E4D8E005-44CE-4B57-8472-64E06DBE12F5"),
                                    CSUUID("57522B06-67D3-4466-8AFA-3033A3196E64"),
                                    CSUUID("27EC8606-1F7E-4FFC-BC76-E48034219C09"),
                                    CSUUID("D39B4D07-5259-421B-9B3C-0BE98EA50DC9"),
                                    CSUUID("BB66AF07-E7BB-4458-8C21-D6FEC94EA8F2"),
                                    CSUUID("E882C407-593A-414F-BA7F-215ADE259E57"),
                                    CSUUID("2D70F607-3F31-47B4-B66D-09000A193105"),
                                    CSUUID("0D345708-A8E5-49E6-B358-8216812B1E72"),
                                    CSUUID("43AC7808-2772-43E5-AD47-48E17DD57BC8"),
                                    CSUUID("101CE708-3EA0-4B36-9340-DC19A22DF0E2"),
                                    CSUUID("2D473A09-B3F4-46BD-842D-B7E746987C56"),
                                    CSUUID("2D4E8C09-BE6A-4E10-9C68-E29BF5448289"),
                                    CSUUID("FB151E0A-E474-47F7-812B-6FFA11FB85E5"),
                                    CSUUID("CF4B4C0A-5BAF-4180-9AD2-DF3E66A39DAC"),
                                    CSUUID("7554810A-023D-45AF-8DB8-5D5BA5BDE52B"),
                                    CSUUID("3F86A80A-287D-4512-8EE3-06B0392E01B2"),
                                    CSUUID("8D80E70A-4E6D-4E05-A320-40C3E9062E91"),
                                    CSUUID("5B86030B-CEDC-4FF4-AC53-F9710EBF3229"),
                                    CSUUID("BEA3320B-65F1-4529-9921-22E4D0BB638B"),
                                    CSUUID("DEBF480B-F219-4D2C-9829-A36B8952860E"),
                                    CSUUID("E24CB40B-FE76-4C72-8C13-CCED97D79F31"),
                                    CSUUID("1755640C-167C-45CB-B902-1836072443E2"),
                                    CSUUID("90B36D0C-8214-4F86-8ECE-AF46950794B6"),
                                    CSUUID("32B2960C-8071-4728-987B-B8658578BB18"),
                                    CSUUID("C5F5EB0D-9646-4564-8D74-E3AC6B306AE4"),
                                    CSUUID("19D3290E-3014-4F43-B6C5-30E81B5BFB6B"),
                                    CSUUID("5F9C400E-8DBA-41F0-B0CE-9972541A850F"),
                                    CSUUID("A9C54C0E-3D41-4E50-86EF-7F017D27E2B6"),
                                    CSUUID("F9545E0E-01EC-444D-B963-D422CF8D952D"),
                                    CSUUID("EB9D740F-77B4-47CE-8AA9-D56808417221"),
                                    CSUUID("64CFC20F-09DE-4C40-BA9F-5846F2C091C1"),
                                    CSUUID("FB350310-CD51-4ABA-9196-577EC6620903"),
                                    CSUUID("54781310-CBD5-45F2-BDD3-F4D243270BB5"),
                                    CSUUID("EC2E5710-9F78-4C8C-9C88-37DB0EDB97AD"),
                                    CSUUID("7CB45810-0497-4176-A581-59F01632B0D0"),
                                    CSUUID("4DEAFC10-850E-471C-A8EF-9C3E292FC2E8"),
                                    CSUUID("BBA8C311-7C0F-4662-8E2F-5D8883EEA3DF"),
                                    CSUUID("CA2E3212-52A5-4329-A60E-7410FE5CA033"),
                                    CSUUID("3DBD4F12-9438-4168-87DD-2A8AAB4A3660"),
                                    CSUUID("06F0F112-04F2-40FA-88EC-FB74BCC7F671"),
                                    CSUUID("B5CF3B14-FB67-46AE-BE0E-182A7DE73632"),
                                    CSUUID("4AD87314-76BF-42C7-AE6B-C13DE9721CAF"),
                                    CSUUID("19CA2D15-8208-4366-96D2-B545D732D972"),
                                    CSUUID("55544215-4F09-4325-8A09-6CBF77AFBDC7"),
                                    CSUUID("E9078F15-B875-44FA-8CA1-EECB9A5B4049"),
                                    CSUUID("8B5C9215-9D40-4996-8325-AD4609B5370C"),
                                    CSUUID("7BD40A16-77C8-4A9A-B75F-20D0393DC981"),
                                    CSUUID("EFB21517-993C-4391-BD1E-94FEDD5500BD"),
                                    CSUUID("AE8D1C17-9C27-448C-96F3-B0727D770CC2"),
                                    CSUUID("CA912117-52C9-4DD0-B9B4-8628497B6F2D"),
                                    CSUUID("85D04817-0AEE-4278-92AF-7482E3CE1E22"),
                                    CSUUID("EED88B17-B67A-4E8F-834D-779A9DF9F095"),
                                    CSUUID("E493A218-90EA-4197-A64C-DE9A07278B4F"),
                                    CSUUID("21B1B118-23EA-4D0F-9B0F-90957FE6F28B"),
                                    CSUUID("8180DB18-1308-40AF-B9AD-75A120FB19D0"),
                                    CSUUID("E284E718-336C-44A6-B8F5-D4DC2C1FAD0F"),
                                    CSUUID("D8FD881A-636B-4BD1-815D-996ABD3D14C6"),
                                    CSUUID("FC22A01A-5DC5-4C22-96B2-74D4DA05B4E9"),
                                    CSUUID("CB4DBA1B-7586-45F0-A36A-844FE1717AEA"),
                                    CSUUID("38687C1C-AC71-4724-8EC8-5FFFCAFEB61A"),
                                    CSUUID("7614CD1C-16C3-423D-9B29-1F19A422F1FE"),
                                    CSUUID("251F6E1D-D8B6-410D-B368-EB3350287823"),
                                    CSUUID("B9F18A1D-9A89-4ED6-93A9-232CF9D38015"),
                                    CSUUID("D9EEA81D-F814-46CB-81D3-8D0AEA83182F"),
                                    CSUUID("B3BD0E1E-A9CA-4CFF-ADA0-A7D530190D2A"),
                                    CSUUID("4431281E-A31A-4BF0-A382-87E7FB86F61F"),
                                    CSUUID("C28FDF1E-675E-4413-9A67-9FB6162C2DD5"),
                                    CSUUID("9876691F-A4D1-460B-8D24-CAB12969A411"),
                                    CSUUID("B7BA941F-4660-420E-8C3A-A8528675CE85"),
                                    CSUUID("37413420-296D-43F9-B7E5-95ECB096E20D"),
                                    CSUUID("A476AF20-EC99-411D-9E6D-AAEB128E7F1A"),
                                    CSUUID("33B9B320-C211-4633-BC13-72DD8E1EB3A2"),
                                    CSUUID("C7BFC020-0A57-4C60-9248-83C8A260E4B7"),
                                    CSUUID("6466CC20-90FD-405A-9C33-F9C91AB4F13F"),
                                    CSUUID("7D254121-62D4-40FB-A4B1-C22C81AF4397"),
                                    CSUUID("D0444A21-4181-43A1-81ED-68BC78CBB158"),
                                    CSUUID("D5025D21-6218-4A3F-BA64-BCE9C15F6EFC"),
                                    CSUUID("EFBAB721-A6F1-4BDF-B53B-265335A29F74"),
                                    CSUUID("CDCF9022-A7ED-4FC3-912C-ED468050F2B9"),
                                    CSUUID("F9991823-EDFD-48D4-81E9-B31B64E80C76"),
                                    CSUUID("06B12E23-1811-4066-B24F-C84A07E74FAD"),
                                    CSUUID("01FACF23-6F7B-428E-9678-20D981F0619C"),
                                    CSUUID("A7990F24-6382-4F95-A467-AA6A182DF195"),
                                    CSUUID("ECF94D24-3BBB-4A4A-B91D-6C83AD488A6A"),
                                    CSUUID("9B9E9D24-A9D5-4CE7-AA1F-EBF648ECBBC3"),
                                    CSUUID("941FD724-1DD2-4FD6-9605-D02838B14A72"),
                                    CSUUID("2F41F424-18E9-4FC1-9418-B5011F6E1B30"),
                                    CSUUID("B5994825-FF40-4199-8388-2363E323B95B"),
                                    CSUUID("35FE5625-0415-4DEB-8EE6-5BD91F71D36F"),
                                    CSUUID("2F65BA25-A4FE-48AF-BB31-9E87A35416E1"),
                                    CSUUID("CCD5EC25-D97D-495F-9D6E-07585019D6E1"),
                                    CSUUID("DD85A626-4B35-4877-A809-0015220AD1B2"),
                                    CSUUID("84D5DD26-5D89-4198-88AD-DA8D8B3F10E6"),
                                    CSUUID("1EDE0C27-A572-49F2-B7AC-CBAFA5A3566E"),
                                    CSUUID("7AD88C27-68E6-449B-B291-F917F2E8B62B"),
                                    CSUUID("04FB9E27-5AF9-4007-A697-D095FBF85164"),
                                    CSUUID("3F646428-C1B1-4E0F-9154-4EABB923E317"),
                                    CSUUID("A11F7E28-C8FB-466B-8E9C-78F627ECED6D"),
                                    CSUUID("69E78D28-B4CE-41F5-BD5B-C0936CB23B30"),
                                    CSUUID("8D6CAB28-939C-447B-8F07-F1526811B195"),
                                    CSUUID("A03DE228-31FF-4F96-A3B6-556C75CBA5A1"),
                                    CSUUID("E73BF428-322D-459F-88E7-A469A48FB888"),
                                    CSUUID("BA3F3929-A930-4827-A337-11DB638E5E6A"),
                                    CSUUID("75DFB929-F218-4AAA-B185-791D6D78B4D3"),
                                    CSUUID("86B9C829-D122-46DD-83A4-44AB142EC073"),
                                    CSUUID("89A11A2B-F1EA-4B31-A35E-3B9350ACAF50"),
                                    CSUUID("548F1B2B-088D-4282-8008-3D390D0200D9"),
                                    CSUUID("B14E8F2B-0BA0-42F5-8C74-332F72F81961"),
                                    CSUUID("16FD682C-BAAC-410F-8060-96549FE475BF"),
                                    CSUUID("5F51A32C-31F4-4B75-AA68-EE048AA99C92"),
                                    CSUUID("7456D22C-ED6D-4AE5-8512-6B6D954B2A5C"),
                                    CSUUID("B8C8EB2C-DC5D-493E-A701-C1E1A9233071"),
                                    CSUUID("09291A2D-222C-49D9-9FE3-D387E23FB444"),
                                    CSUUID("86711B2D-CC20-4090-9DC1-5FC75135E52A"),
                                    CSUUID("D5A5652D-89BC-44B9-A79B-9ACC591619F2"),
                                    CSUUID("E508EA2D-E286-4FEA-A617-4475EC8077D1"),
                                    CSUUID("58D10B2E-F70A-41BD-96DB-81CD7B5CF1BA"),
                                    CSUUID("3D29B02E-3287-4BF8-8743-F2B742EF9D27"),
                                    CSUUID("6F07292F-3DDC-46CF-B07E-7C56CE68F8C5"),
                                    CSUUID("484E392F-74B2-4145-B1F7-536AE448EA54"),
                                    CSUUID("97243F2F-9F6B-4E01-A25C-836DB0688C1C"),
                                    CSUUID("7734482F-8D3A-4832-8E83-223A8715806D"),
                                    CSUUID("957A8630-660B-40A6-B97B-B28CF2736A24"),
                                    CSUUID("CBA3EF30-BA98-4053-B883-687BA184EAF7"),
                                    CSUUID("9840F030-98EC-4C4A-B165-99F7C999BEE4"),
                                    CSUUID("9F3F7231-AD12-4382-9C28-C954ECFE9FCD"),
                                    CSUUID("0E2AFB31-2135-4F23-94AA-A74143F99127"),
                                    CSUUID("61296432-F3C1-4B4B-9DED-07C0475F43EA"),
                                    CSUUID("07C7F032-EFAC-4CEA-8F55-A5E347E79974"),
                                    CSUUID("F14AFB32-A379-4483-A277-370B93D3E273"),
                                    CSUUID("AA430733-7F39-44A0-8AB3-21697AC52215"),
                                    CSUUID("138A7C33-EAF5-4DE7-8523-40197C1B7BF5"),
                                    CSUUID("92578434-0B46-4D29-9274-6C3B98FB0B07"),
                                    CSUUID("DB3DA434-CB9F-42C9-9FD9-F549CCE06A7E"),
                                    CSUUID("8D86B434-D2D7-48D1-9031-30A3C31AAD69"),
                                    CSUUID("9F79FB34-106F-491D-90C8-60A7DAA0225C"),
                                    CSUUID("9E9C3E35-5C82-4ECC-A49B-7835CF9276C2"),
                                    CSUUID("2B98E635-0229-4EEA-8780-31B149C58C16"),
                                    CSUUID("D9A01036-7EFB-4B7F-9864-011F2CD77E3D"),
                                    CSUUID("66F82536-D820-48FB-B398-F563FC979EE2"),
                                    CSUUID("59859436-8599-4A09-9F7B-1F3C6E5690A9"),
                                    CSUUID("09272D37-E057-43A6-AB80-98D6AE6218AE"),
                                    CSUUID("74333C37-D992-4448-AB41-A5AD4AE8069D"),
                                    CSUUID("D026D537-5582-47CD-ABA7-F6B1155B64E8"),
                                    CSUUID("BE2ADE37-56F7-494C-B418-1AA5F93AE502"),
                                    CSUUID("DA435739-4AAD-462D-A4FE-713173E55D91"),
                                    CSUUID("FF54303A-B20F-42C2-A61C-FD8C23BB3132"),
                                    CSUUID("26A53E3A-101B-4B45-96A8-C710BAC7C1F7"),
                                    CSUUID("278F7C3A-E99B-431C-AE8D-88F39E326B6E"),
                                    CSUUID("2C7BBC3A-3872-4DA7-A206-290CAE4E798C"),
                                    CSUUID("9C392F3B-9D87-483D-BC81-69A533D25E99"),
                                    CSUUID("BA1C5C3B-A539-4D84-8703-790BA7AD1705"),
                                    CSUUID("5B5BF73B-9784-4505-A7DE-FA3E00F3DD90"),
                                    CSUUID("BE3F5F3C-529C-45EB-9ECE-EA38012BCCD1"),
                                    CSUUID("926EC53C-6417-425E-B9E5-EB42C8EE7E3C"),
                                    CSUUID("C05FD13C-8DD6-4408-A667-51D31F50104A"),
                                    CSUUID("D000DB3C-74D8-4002-8DD0-0F65D654E379"),
                                    CSUUID("273CE23C-BC46-4097-822A-5039E3D9525B"),
                                    CSUUID("1188283D-DE4B-4C39-9660-7843A8F4118B"),
                                    CSUUID("8A13713D-B0E1-4E7A-9153-8B9131B86C81"),
                                    CSUUID("AD31B83D-0061-47C2-AEC1-BD4327733AAD"),
                                    CSUUID("0A44493E-6938-413E-BB06-B84DF0E70B16"),
                                    CSUUID("EDF89E3F-1841-4391-AE21-2609236EA947"),
                                    CSUUID("23AE4640-F47D-4E10-9479-A80C6D06ED3A"),
                                    CSUUID("594BD440-73F2-438D-BE5F-056C79FFE51C"),
                                    CSUUID("E8359742-D112-4924-89AF-1B6C9207FFB6"),
                                    CSUUID("1A1DF743-8D5E-4855-B1F4-68890EE7A57F"),
                                    CSUUID("2D777F44-0B9C-42E6-9AB7-488663749CEB"),
                                    CSUUID("FD430845-E7BA-4F00-85D4-0B70DEE25358"),
                                    CSUUID("52421645-A30F-47EB-9AC3-BD9F1A89AAF0"),
                                    CSUUID("C9A55C45-B45B-46EB-84E5-3F7BC1FF85DD"),
                                    CSUUID("750F1C46-5FE1-47A4-91CE-B7E66D123368"),
                                    CSUUID("C75D5946-EDE5-4337-8AB9-ED3373896BCB"),
                                    CSUUID("45957B46-622A-44AB-BA6D-A672041A019D"),
                                    CSUUID("B9ADF146-D997-4251-9A25-3A5FEA97E83A"),
                                    CSUUID("A3290A47-E55D-49DF-83B2-3D0915A83029"),
                                    CSUUID("8A804D47-B2BC-4643-AF18-9F92B2652413"),
                                    CSUUID("B4565947-8002-4E2E-8376-F5CFC7650D40"),
                                    CSUUID("F48F5947-16F1-42CE-A4A0-7127FD663423"),
                                    CSUUID("CEA86F47-0F51-4835-9A6B-D79C5DC8FD14"),
                                    CSUUID("19C97B48-3D96-4787-8A3C-95596E1B0B2E"),
                                    CSUUID("7B079948-D2C1-4ED2-BB1E-A0D358B6368B"),
                                    CSUUID("C27C3249-1B26-4BCB-818C-C1ABA24F42E7"),
                                    CSUUID("A6F57449-2477-4AD5-937F-1200440D190F"),
                                    CSUUID("8DCDAF49-89E2-4310-971C-EF551DDA66E4"),
                                    CSUUID("CDA8D149-1738-4416-840F-C7FDF59A8E68"),
                                    CSUUID("E0DF074A-4609-4D92-8360-A91DCA1DDF7E"),
                                    CSUUID("870AA34A-E5A6-4C9E-B9C4-38E4F80A6A25"),
                                    CSUUID("4116A54A-ED7E-4446-AF77-2BD96895555D"),
                                    CSUUID("F089584B-0E64-46BF-AF34-63F50F7BDD9F"),
                                    CSUUID("8905C14B-43A9-438C-BF45-9EE574E3E8B6"),
                                    CSUUID("6DE2C24B-F0CC-4610-A07B-405DF17610D4"),
                                    CSUUID("29D0C74C-2DED-49DA-A8BE-1D2058B1C7E6"),
                                    CSUUID("29E8FB4C-D745-4D1C-9F5A-537AAB592610"),
                                    CSUUID("E106FF4C-FC0B-4EAD-88ED-B46E38C686C3"),
                                    CSUUID("A56D2A4D-0756-4E81-BE3E-CED33DA92EAD"),
                                    CSUUID("46E35F4D-6DB5-4B22-B0D3-0DF8A6E17F2C"),
                                    CSUUID("E9D9524E-AEC2-427E-A51A-59BD2981707A"),
                                    CSUUID("1BAE634E-085B-4783-8491-EC26FAB1B1C0"),
                                    CSUUID("72AA6E4E-0121-470E-9F9C-D4A1D85BC692"),
                                    CSUUID("C1F6434F-AE19-4819-8638-2565448844DB"),
                                    CSUUID("D0009B4F-FE67-4F0F-87ED-FE93787CA0B4"),
                                    CSUUID("09990E50-78CD-4656-8DED-1A4F2CEA91B5"),
                                    CSUUID("5F82A650-785A-4C8C-BB82-56760E75B14D"),
                                    CSUUID("9BF06651-DECF-4272-ACB8-EA33C992B47C"),
                                    CSUUID("DB6CAA51-597E-452B-8D18-BB830D7C5B14"),
                                    CSUUID("A072D151-DD69-4E4B-96A6-833D92B403B4"),
                                    CSUUID("C0CBEB51-6AEE-4380-A177-9A8F82BB9A25"),
                                    CSUUID("D44B8553-9B4E-4AEC-870C-B97A4A4F447F"),
                                    CSUUID("0E293654-8F66-47BF-A0B1-CD23BFB3B471"),
                                    CSUUID("FFD7A854-2C53-4A85-8F37-AB6277ADC28F"),
                                    CSUUID("71381955-A08C-4D26-857B-ED8760476E64"),
                                    CSUUID("48519255-3A83-4BA9-A9ED-723D2BE5A257"),
                                    CSUUID("81602856-52AF-4A5C-9D68-8C984E0067CD"),
                                    CSUUID("FD365556-5E2A-467D-B059-CC431197CEAD"),
                                    CSUUID("43D8BD56-3873-4FF0-AC0D-0914B54007C2"),
                                    CSUUID("A224C756-2BF4-4895-AA69-1A311E344531"),
                                    CSUUID("CFE3C856-33F6-4635-BA13-6B7E5B006256"),
                                    CSUUID("464FCC56-13ED-4485-BDCF-04B508A8C5E2"),
                                    CSUUID("D594EB56-9290-4241-B6AE-B3A120D4F98A"),
                                    CSUUID("C5363E57-9BCD-4F1A-9B09-70D667018D7A"),
                                    CSUUID("CB06EA57-BDE8-4992-8D98-A9DDE1A69093"),
                                    CSUUID("F4276958-81F4-4F5E-ACD4-C7A9D2B6153B"),
                                    CSUUID("A7C9A558-7FF6-42E3-A659-CE4136F18CC6"),
                                    CSUUID("6027B558-B5E3-41AB-BB18-3FC7238A7AD6"),
                                    CSUUID("1A9CE258-EFEF-4A1E-A4B6-134FE19BE774"),
                                    CSUUID("164E3559-EDDB-45DC-B5A7-54EB99340B7A"),
                                    CSUUID("A6778459-486F-496B-A6C9-220252784A17"),
                                    CSUUID("363F1F5A-DC0A-4039-9531-B0CD90818821"),
                                    CSUUID("53DF0C5B-143C-4F3F-A734-5CE1771DE965"),
                                    CSUUID("7255205B-F2A0-41E8-8913-CAD9044410BA"),
                                    CSUUID("81B4CE5B-D5FB-4715-8C5B-69C4139556FF"),
                                    CSUUID("69D7295C-BC2A-4968-81D4-321686C8D199"),
                                    CSUUID("B977585C-6CCC-4DE1-B7F8-6200CC6A313B"),
                                    CSUUID("368B635D-C508-4BDC-9637-29687EE61651"),
                                    CSUUID("F4DBAB5D-709A-4A8B-925E-F625C057A991"),
                                    CSUUID("F06AB05D-D868-41C0-AC61-24992423F8DC"),
                                    CSUUID("88B9065E-9FC9-4C3C-9763-D3B535BDD01E"),
                                    CSUUID("5F7B905E-726C-4C56-B998-E7907ED2BA8E"),
                                    CSUUID("EF95A15E-C2CE-4AE5-8E97-2CBE7B5C1F90"),
                                    CSUUID("3129C05E-62EF-43EC-A2AD-A3147DA53B56"),
                                    CSUUID("3E55DA5E-B622-4C74-86B8-EAAC141313E4"),
                                    CSUUID("5AE0E85E-3642-4AB7-8445-D4E706F2CAE0"),
                                    CSUUID("0E5EE95E-990B-4213-B0CF-253CF274D364"),
                                    CSUUID("C9813B5F-6D9C-4D75-9259-E9F606C5F596"),
                                    CSUUID("5D4B595F-9B60-4D81-818C-41ACCAAB5180"),
                                    CSUUID("A65D605F-6B19-4340-B48D-F642FA0CD89C"),
                                    CSUUID("8C4AE75F-BF63-447A-B1B7-019B006B6E03"),
                                    CSUUID("9D74B760-EF57-48A8-ADEF-9AC199B5C35A"),
                                    CSUUID("BFAB3F61-57F9-4868-86E3-0A860079971E"),
                                    CSUUID("C2A05361-4AC0-45E3-ACE2-D371A98D35E9"),
                                    CSUUID("0B08EC61-EA06-4B77-BB94-E6000DFA8482"),
                                    CSUUID("B0977462-B65F-42AC-AEB1-35C78CD57344"),
                                    CSUUID("06AFAD62-D771-416D-9D14-64A4F53D63B6"),
                                    CSUUID("4D67FA62-CA1E-464F-842C-09A6CE18C669"),
                                    CSUUID("6A687063-064F-49B2-9B16-58438802C586"),
                                    CSUUID("9BA48263-1261-4E94-83D4-A4CC7728421D"),
                                    CSUUID("8033CD64-34F5-413A-AA0F-29302131287A"),
                                    CSUUID("F2751165-6F81-41D6-8C7F-F0A84DF98619"),
                                    CSUUID("28D02065-6664-42CC-B873-47E9F06F5F1C"),
                                    CSUUID("B6EEC965-0020-43AA-B2A3-F05EE9A0B2E8"),
                                    CSUUID("D97FC366-5841-47EF-85F9-3AE07480C4E7"),
                                    CSUUID("9878FB66-E285-42FE-BCE8-94F526706794"),
                                    CSUUID("720A9C67-7A0E-4824-BE4F-B1135C31E721"),
                                    CSUUID("C2DAAB67-9A8E-4071-B126-38D96210D097"),
                                    CSUUID("37CEBD67-E04E-4FDA-8D7D-419C3F24D555"),
                                    CSUUID("393EAE68-7420-4185-AC1C-F7D04478D82C"),
                                    CSUUID("1DF1B168-E241-4493-92F9-EF20B7E3091C"),
                                    CSUUID("647AB169-FC6D-4E95-8B34-6A59667F3D1F"),
                                    CSUUID("824B936A-3ED1-43C4-9F8A-A4E1B57F92F0"),
                                    CSUUID("76F0B46A-6964-486B-9CA3-A153E8EABEB8"),
                                    CSUUID("48C0FE6A-4667-4C21-92C1-993DF75C6695"),
                                    CSUUID("A429156C-0712-4C17-943C-220497B438D3"),
                                    CSUUID("00A0776C-A88D-4144-BEA7-7EB07838A9DF"),
                                    CSUUID("B354376D-4425-4BFE-AC17-93F81DFA812E"),
                                    CSUUID("EC11596D-584F-415A-96F3-2D93B678B495"),
                                    CSUUID("4E546A6D-C8BD-45AD-8791-F20DD7BCA736"),
                                    CSUUID("86FA686E-8A6A-416C-B70D-30E6A27D0A00"),
                                    CSUUID("DF92D56E-4E0D-405F-9A3D-EDEE10E0375D"),
                                    CSUUID("52D8DF6E-B9A9-48F9-8CFE-042BD2B60AB0"),
                                    CSUUID("82BDA16F-F95C-40F7-A2AF-405F4F7C5AA1"),
                                    CSUUID("AC35E66F-39B0-45ED-9CBF-A354FB53956A"),
                                    CSUUID("52EB0F70-7A89-4232-BF1E-1E73F1486ACB"),
                                    CSUUID("60DD2F70-F178-4656-A872-A3969A8ABF9F"),
                                    CSUUID("B8E93070-8761-4625-B8F0-98EF60C95096"),
                                    CSUUID("1FAB3170-8751-4DA8-BC7D-1F3A64941B7C"),
                                    CSUUID("AB5B3B70-0F57-436A-AFB1-0F194B8FFCC7"),
                                    CSUUID("B0825670-6771-46C6-A1CF-F92F994137B7"),
                                    CSUUID("E6B75C70-1206-4C39-994E-B5F7CB65FC68"),
                                    CSUUID("6396E370-8AF5-44D4-B7D4-FEF24BD8F0FB"),
                                    CSUUID("098AEE70-0B7B-499B-8113-40D0EB275842"),
                                    CSUUID("DA700271-7A29-422A-A4C6-4C859A60F1BC"),
                                    CSUUID("23453971-08F5-49F7-9A0C-300F4B40B1E5"),
                                    CSUUID("C96E6A71-23D2-42C8-97F9-FAE2F63EF08A"),
                                    CSUUID("F9909E71-0192-4181-A73E-10F02CEF9BDF"),
                                    CSUUID("291CB171-02BC-49D7-AFA4-92CEC893B42D"),
                                    CSUUID("653ADE71-B788-4C96-B0C6-D2B33F0E5C5E"),
                                    CSUUID("87C0CC72-DF1F-4CC0-A8A2-F86CA0A75A35"),
                                    CSUUID("A9641D73-BDC5-45D2-808F-C0ADE7A9F36F"),
                                    CSUUID("6E1B4D73-3E18-4828-94BC-29DF05074D40"),
                                    CSUUID("76E97D73-D493-43D5-B77B-4A348099F8EB"),
                                    CSUUID("B5B7FB74-2CE6-4026-AD04-AC861238A094"),
                                    CSUUID("B724FD75-1525-46DF-A463-A687D1BB8B58"),
                                    CSUUID("60DD3C76-D922-4D83-A5CD-7C160AC667FF"),
                                    CSUUID("8E056A76-50D2-4A95-94C9-106B3F2CD601"),
                                    CSUUID("46261577-B196-42B1-80A1-AC76FE063263"),
                                    CSUUID("907C4677-133C-4F4D-8C8B-1E884281C156"),
                                    CSUUID("B21EF177-2858-482F-B793-37347F10602E"),
                                    CSUUID("C5554F78-53A8-4FE1-AE05-AC544ABDF3B8"),
                                    CSUUID("50DD9478-FC42-4CBC-BCF5-99E88E8B93B2"),
                                    CSUUID("E9D41F79-5AC1-4848-ACAA-B21D734B388E"),
                                    CSUUID("50272679-7182-458C-B8CA-8DDFD1371773"),
                                    CSUUID("6D7C5579-BC53-4E8D-B865-12B56CFE9FA8"),
                                    CSUUID("9017C879-444C-442A-9F52-25C375846E4A"),
                                    CSUUID("8C2AD179-5A1E-4284-931B-D4FE80F981BF"),
                                    CSUUID("4602E579-EE19-4FCD-9FF9-538BBE52156D"),
                                    CSUUID("28EC4F7A-C120-4320-AB68-5C7AD9FCD6DD"),
                                    CSUUID("F3BE5F7A-E6E0-4668-B5E3-2CE22A66589A"),
                                    CSUUID("2CF90B7B-67E1-4E73-9278-7BD8E534B216"),
                                    CSUUID("EF7B687B-B986-444F-83CE-E1DBC1E98C57"),
                                    CSUUID("46742D7C-F810-4BA3-ABEE-65C32131089F"),
                                    CSUUID("CE95427C-4565-48AC-BFB6-9D0ED72C53FF"),
                                    CSUUID("015C7F7D-5B53-40E8-AE76-B86BBC8144F0"),
                                    CSUUID("15A18C7D-C77C-47D0-8691-4A667FB1AD3E"),
                                    CSUUID("96EA9D7D-5CC2-4DD6-B154-20E006641099"),
                                    CSUUID("A79C077E-4E45-4487-B6B1-CBC21CA34B2D"),
                                    CSUUID("CE4B147E-F290-4B94-B411-F7EB8AFCFDDF"),
                                    CSUUID("84A9BA7E-4908-4493-BFD7-CE2D8FC4862B"),
                                    CSUUID("7E60CC7E-F92C-4027-BBE5-0067C05B55EA"),
                                    CSUUID("FBC9D07E-7AF8-4AF8-8C22-81F67F1ED95A"),
                                    CSUUID("CB79DE7E-03B1-49E1-9DC7-E9086F51AA12"),
                                    CSUUID("BDB1317F-8BEB-4098-9567-E0A3E9FA9D28"),
                                    CSUUID("C56B467F-1758-4972-941A-1D8A8530478C"),
                                    CSUUID("EB01707F-7138-4C4E-A8E7-33AEE945E8B8"),
                                    CSUUID("B0F9CA7F-AB05-4E4A-9E39-2131FC1163E6"),
                                    CSUUID("EE031D80-CBD3-4B53-8BF6-0F104F3409A1"),
                                    CSUUID("EE03B280-0C63-4DDE-85AE-EAB74C042881"),
                                    CSUUID("C46EBC80-2472-4394-A64B-EF7F5FDB072D"),
                                    CSUUID("72EDE080-9039-4448-80F2-F55DB9F01B07"),
                                    CSUUID("4BD86181-120E-41CD-AF13-84959E013EC6"),
                                    CSUUID("F943DC81-4265-4B87-A594-C3BD3C8966C3"),
                                    CSUUID("09804182-DA59-41F2-A12E-C7DAE55DE0A9"),
                                    CSUUID("C09C6082-37FA-4ED0-8A08-B8B50F759821"),
                                    CSUUID("5482C683-48D0-445F-B83C-5720944CFFA0"),
                                    CSUUID("2A98E183-0E5C-475B-96CD-C2F589632A02"),
                                    CSUUID("48924484-6F48-4570-A413-33356024DE9F"),
                                    CSUUID("9A9CBA84-4E6A-4694-BD32-4673E61D54CF"),
                                    CSUUID("89DEFB84-3863-41B7-B8A4-968413B222E8"),
                                    CSUUID("F6CA2185-1767-41B4-A6E5-763B472404B9"),
                                    CSUUID("F3878885-83F1-46CF-9494-8047F67D058F"),
                                    CSUUID("22CA8A85-1892-4A32-8224-14B363502B78"),
                                    CSUUID("EDD9FA85-9C64-4780-B0F1-F8CAA2920AEE"),
                                    CSUUID("DBF10787-29C2-41BF-9931-60DF82E991EC"),
                                    CSUUID("47D34787-B76C-49D1-85E8-0AFFE0DC5B0D"),
                                    CSUUID("ACDA4D87-2507-4EAD-90AB-B1D81C9A97B1"),
                                    CSUUID("7F93E087-991C-4C6B-8D40-B843CD4855EE"),
                                    CSUUID("DCB94D88-A859-4B08-B05C-DC5FD6F4B02C"),
                                    CSUUID("B5FB6788-D1C6-40EA-BCF3-53B232EDEEDE"),
                                    CSUUID("89D37688-104A-4165-B51C-3D128DDB7DEC"),
                                    CSUUID("0F5EC688-5896-44D0-AFF1-20DFC64611A1"),
                                    CSUUID("5730D588-CCAC-4AF8-AFAA-1DD1643E34E3"),
                                    CSUUID("1EBD8789-12EE-4A63-BB2E-7AE4D690B72D"),
                                    CSUUID("9F798889-BE77-43E6-8051-633656688DE8"),
                                    CSUUID("B571D189-5B03-45F2-9087-923EDD1AF5C9"),
                                    CSUUID("EDFED789-1964-46E1-9F96-860E75439C0C"),
                                    CSUUID("1147DB89-7125-4771-83F5-786451E04161"),
                                    CSUUID("E394148A-DE98-4F50-8191-DE8F8C7C04D9"),
                                    CSUUID("5A7B3E8A-03C6-41D8-8AC7-3ADBA993A249"),
                                    CSUUID("B436F78A-BEF6-4BF4-AD62-BA8F3FBEAF5C"),
                                    CSUUID("5322758B-59D2-43AE-B30A-768CD5657A57"),
                                    CSUUID("8CDC888B-741F-451F-84CB-ED2C72EC56BC"),
                                    CSUUID("4546DD8B-8D26-41A7-A5AF-3C476DEA9BEC"),
                                    CSUUID("97CD258C-BFD5-4471-8ABF-3E583B5C6393"),
                                    CSUUID("84DC318C-B6E8-438E-93DB-8C162EF9F18C"),
                                    CSUUID("A1154D8C-0DB8-4F31-8A1B-121C50B0B159"),
                                    CSUUID("6FC8958C-F536-4B0C-9D15-7BD151B6013B"),
                                    CSUUID("5269EF8C-C059-4DE7-961A-E4725B16F86C"),
                                    CSUUID("E329B58D-6809-419E-AF66-14986847CD36"),
                                    CSUUID("F3CD378F-87AB-4198-98E3-3C0E3B7F3051"),
                                    CSUUID("1DAB398F-DDF9-4343-A497-7FFFEF8B7E8C"),
                                    CSUUID("8D346D8F-A5F5-47FC-9864-40121B2B6DB0"),
                                    CSUUID("600C4790-ECA8-4AEE-9206-596E763B28F4"),
                                    CSUUID("C02A8B90-D917-4AC8-A1B8-9C7D01312078"),
                                    CSUUID("0AC3AB90-39A1-446D-B868-224535D00C45"),
                                    CSUUID("4C883991-1C4F-46F3-ADD1-FFD837CFB6F5"),
                                    CSUUID("4F589491-04F0-4FAB-BA61-CF9C71CDD4CB"),
                                    CSUUID("31669A91-46ED-457C-B9F4-7DA91451FAB8"),
                                    CSUUID("89980592-A40D-4C0B-94F1-9E71492ED900"),
                                    CSUUID("E29EDB92-D334-4ED7-B46D-E9FD2F0E6920"),
                                    CSUUID("ED43FB92-809A-454C-96BE-5C407D6340CF"),
                                    CSUUID("69BE4393-D76D-4FB9-B86E-B3CC38828E32"),
                                    CSUUID("448C5C93-1D60-495B-BDDF-0A28ACEE775D"),
                                    CSUUID("52FC6393-949D-445D-949E-0A5BA8B014D6"),
                                    CSUUID("365E9293-884B-4AE3-9AF2-CD634A6A35D0"),
                                    CSUUID("9936AF93-F762-4B38-A441-355291BC97E5"),
                                    CSUUID("896ED293-16C4-47C4-812C-2D0CFFC7F0FA"),
                                    CSUUID("3EB75194-8D48-426D-A698-A55AFC52EDCC"),
                                    CSUUID("6F29A294-4A58-4EA3-9EB9-C5859B46B03A"),
                                    CSUUID("EE32AB94-90D7-4F38-98D8-F3D7AF17DABA"),
                                    CSUUID("FDA6ED94-BBD1-4999-A454-9CFCCF7C5FF6"),
                                    CSUUID("DFCC4395-C0E7-485D-B93E-63E694D765F0"),
                                    CSUUID("1E7D9C95-5EB3-47D4-8A24-D4F31D1B6C15"),
                                    CSUUID("13641196-3129-4BD5-9E05-29C625965DCD"),
                                    CSUUID("D1981B97-5EDF-446B-94DF-88A2E4C683B8"),
                                    CSUUID("09CA4797-9346-49E0-944F-CEFA662B6C4B"),
                                    CSUUID("6C369B97-6E4C-43AB-8D76-03BA910FE934"),
                                    CSUUID("28E8A697-05FD-4AE2-B25B-63B01FC6570C"),
                                    CSUUID("3AADC297-BBE6-4AEF-8B9D-8D36FDCC5415"),
                                    CSUUID("1F95D097-59DF-4521-8A85-0303C2853E1B"),
                                    CSUUID("13C01E98-8C4E-4658-964B-50FF8F9AD95A"),
                                    CSUUID("B9002298-6822-465D-B287-1B828DB8D095"),
                                    CSUUID("B4583998-F0FD-4E34-B2A0-C8C22FE2DA4A"),
                                    CSUUID("674F6498-6EE1-429A-9332-D9B94D48BDB0"),
                                    CSUUID("A4846D98-293D-4263-A21A-37C12AE433BC"),
                                    CSUUID("A9808898-63DE-4672-B06C-432B5F27279C"),
                                    CSUUID("89091D99-738C-4A6C-A786-3758483D1CB5"),
                                    CSUUID("A3384599-F887-4019-A12B-3C5FD7180FC7"),
                                    CSUUID("24006599-F6B1-4DD1-978E-48C3E062A3FB"),
                                    CSUUID("2E6E539A-5D5E-4A82-B7CB-9390CC8191E7"),
                                    CSUUID("4D327C9A-BA6C-4CE1-9661-9DCE38A184C5"),
                                    CSUUID("C004869A-D617-40C9-92F8-9FB5A8303829"),
                                    CSUUID("65A0869A-9669-4D03-9B4A-2DC6C5370AC0"),
                                    CSUUID("6247AF9A-7DF6-469D-B5AF-877694323C61"),
                                    CSUUID("6932049B-6442-46E2-AE51-CB4E7DDDCDE5"),
                                    CSUUID("79604F9B-99D9-4C5F-BC0F-92210A2D763E"),
                                    CSUUID("28C6E89B-F895-4861-8483-CA8B8B11EBCF"),
                                    CSUUID("32FEFF9B-03E8-493C-8117-775040C1062D"),
                                    CSUUID("22FE6B9C-C647-4085-AC13-CADE96AA0609"),
                                    CSUUID("DD91459D-9A5E-40DB-B8CE-D3B0A0B97780"),
                                    CSUUID("00E48C9D-B45E-4DCB-809C-8EA7C18C1EBF"),
                                    CSUUID("8D44879E-0037-4307-9ADC-4BC4D7C2AE3B"),
                                    CSUUID("6F08939E-B031-4648-83BE-270D6F35D52E"),
                                    CSUUID("C8C8C29E-111A-4251-9464-3C8649C702DF"),
                                    CSUUID("B509839F-28A1-4B12-95AD-EB561641F0A4"),
                                    CSUUID("DAC1CE9F-CAD3-4827-A48D-6A6C4395C488"),
                                    CSUUID("EAEE10A0-FAA7-4E32-AFAB-15FD11EEFD47"),
                                    CSUUID("FA0D5FA0-8908-41A4-8225-696C8484926D"),
                                    CSUUID("CB2DE4A0-36A9-44BB-B46F-EABEA8754ED4"),
                                    CSUUID("FCFD09A1-9393-4D73-8CED-9818BAA6A9D1"),
                                    CSUUID("223D15A1-895B-406F-93F0-4CFF8AD60B3B"),
                                    CSUUID("D29826A1-F148-4E60-861F-5CBB85C9DEE7"),
                                    CSUUID("6FB339A2-3D48-44B0-85B7-9814EEA34CE7"),
                                    CSUUID("6945D0A2-C09E-4BD8-8A15-818F6CFECCC6"),
                                    CSUUID("0B2445A3-C335-4878-A815-3F5983C31F98"),
                                    CSUUID("F9D351A3-410B-4A5B-9F0A-C42FB9DFD68D"),
                                    CSUUID("7F93D4A3-C91E-406E-9279-3243A7639E8F"),
                                    CSUUID("01001BA4-889F-48BF-9506-4A7AA55B3B61"),
                                    CSUUID("0BD368A5-59A9-4FB4-A676-38D4CD8F3EEE"),
                                    CSUUID("D13DDBA5-CEC3-4C4B-83D3-B7BCBB5AF162"),
                                    CSUUID("0A5532A6-B434-44D1-8F13-2E2F9F62B8BF"),
                                    CSUUID("53EA52A6-4C92-4F2C-A647-BE6637B3D2DB"),
                                    CSUUID("9D207BA6-0CC6-4E03-A04F-15772E94D3BE"),
                                    CSUUID("C7A77DA6-5852-44F5-9D63-4568A9F3A6E3"),
                                    CSUUID("B80FB2A6-FCCD-40BC-9E2E-3224D4B7F0D7"),
                                    CSUUID("1573DFA7-6978-464B-A273-6150B0CA981B"),
                                    CSUUID("F0477DA8-9801-4D5E-8CF0-B0507158E65F"),
                                    CSUUID("04F7A5A8-0AF6-4BBF-8DD3-EDA018BE657F"),
                                    CSUUID("9F791AA9-096F-4A16-9D72-0171B0C40623"),
                                    CSUUID("C4905DA9-55B2-4863-9D76-1E06CFB627A9"),
                                    CSUUID("5B6360AA-551B-4762-A628-1E1DA28F09D4"),
                                    CSUUID("FB39B2AA-07E9-4B3E-A115-1E00E1B4BC04"),
                                    CSUUID("3A19E6AA-6B26-4740-B386-54A31A353C09"),
                                    CSUUID("F10014AB-6F4D-4312-B8BF-D9C5AE492F72"),
                                    CSUUID("3FA416AB-A1A8-4D7C-940A-792C594DE9FF"),
                                    CSUUID("4D5635AB-5EB2-4420-972B-1BB8D532806A"),
                                    CSUUID("8E8593AB-75E2-4062-87E3-B25482D15857"),
                                    CSUUID("D25D52AC-26AF-44EB-AF7A-CEEA8C0578EA"),
                                    CSUUID("2D3D81AC-8920-4F2E-8419-2C6E11D48D1A"),
                                    CSUUID("30B791AC-BC8B-43DE-90B1-E799057ECCA1"),
                                    CSUUID("4C63B2AC-2BCF-4CC5-AEE7-E06C05A2FCC1"),
                                    CSUUID("73FE4DAD-F7CE-4E22-A234-0B3FF1D7C3D3"),
                                    CSUUID("E6028AAD-E42E-462B-845E-80D109F8578B"),
                                    CSUUID("34B1BDAD-2876-4407-BF64-5DD06D428BB4"),
                                    CSUUID("0F31FFAD-4E77-450F-A990-8F4A3B068AEE"),
                                    CSUUID("976142AE-1348-4384-8C48-3E9E270DF4E0"),
                                    CSUUID("9624C3AE-129C-4719-BCFE-1AE3D4ECEACE"),
                                    CSUUID("8BCDD6AF-99BB-4C93-852C-C5AA05CCF36F"),
                                    CSUUID("F794E1AF-AE42-4901-B235-2D15C4D7664F"),
                                    CSUUID("705346B0-F406-4551-BF47-960ABFE03A5F"),
                                    CSUUID("CAA261B0-2BCB-4474-BCD8-2106D80DDBEC"),
                                    CSUUID("05A2BCB1-BFD5-46FF-B256-7B14443BF2F7"),
                                    CSUUID("54437EB2-4563-44B0-B3A6-6018C7BFE193"),
                                    CSUUID("8E954FB3-3F82-44C0-9D52-247342B63FA5"),
                                    CSUUID("318D1FB4-526F-4675-90C0-DD3088211234"),
                                    CSUUID("885038B4-9B3E-48FC-9B61-8A714E4D7640"),
                                    CSUUID("FA4C6FB4-5CCA-412F-817E-87C003B0180E"),
                                    CSUUID("D5FF85B4-9619-49C5-9A10-FB9CFFA5E082"),
                                    CSUUID("C223B2B4-A559-4A87-88AB-9744B0ED31CB"),
                                    CSUUID("9351BBB4-4F12-4297-85FF-99FB6496300E"),
                                    CSUUID("96C3E0B4-E7E0-428D-B955-DA3E0B4165E7"),
                                    CSUUID("6C9BF0B4-236F-41F4-B5FD-413BE733D10A"),
                                    CSUUID("DCEB0CB5-EB27-4128-8C5B-3CF0963D406E"),
                                    CSUUID("0FF410B5-8B6D-451D-9188-476DF68AC0C0"),
                                    CSUUID("07E2C1B5-CD05-41BA-BE62-D68226152A64"),
                                    CSUUID("60361DB6-CE50-4B34-9B72-E80D42481F1C"),
                                    CSUUID("5763B1B6-9058-425C-A7D4-63A1563212C6"),
                                    CSUUID("EE8EC4B6-8425-4E98-BDAC-3D980F1D8DDE"),
                                    CSUUID("346F41B7-62DA-459C-8FAE-B373CF99478B"),
                                    CSUUID("6B4977B7-6281-42B9-975D-0094C23AC1E3"),
                                    CSUUID("AC9681B7-A1BC-4068-A519-584DC10E26D0"),
                                    CSUUID("F2618EB7-D731-48F8-9659-E426FBA03256"),
                                    CSUUID("038A28B8-27E0-48E0-A2F5-FB2BFE7DCBE2"),
                                    CSUUID("B1EA42B8-FF9D-44FE-8064-1D451937B31A"),
                                    CSUUID("6D1E53B8-5B6B-4CA6-B5B8-777E69D3544D"),
                                    CSUUID("77B465B8-B23A-455C-A5C2-589FFD7334DC"),
                                    CSUUID("D42781B8-5F90-4E0F-B841-191A216F3A36"),
                                    CSUUID("F68C9EB8-0D50-40A8-9066-25651C830503"),
                                    CSUUID("0FE8B9B8-4BA7-4DDF-891F-F9CB32A5D425"),
                                    CSUUID("25C822B9-FCA2-4830-96FB-5E2DED31DB73"),
                                    CSUUID("E7523EB9-4059-4508-9032-EDC252BDD4E8"),
                                    CSUUID("AC4C40B9-1001-466E-90AE-6F2A1A5F30A1"),
                                    CSUUID("E4DE06BA-D373-4B5F-9F57-3FF86C4ADA1F"),
                                    CSUUID("558C10BB-2FB3-4014-A62A-9FC1D086BB57"),
                                    CSUUID("E29A18BB-9555-4C03-9F3B-17076F4C32E0"),
                                    CSUUID("4CB563BB-009D-4EAF-A8F2-0DDDE9602560"),
                                    CSUUID("463B36BC-C924-4EB1-ACF1-A91B9FC4DCD5"),
                                    CSUUID("454777BC-A90F-4492-A2CA-D29E0A9BD7E0"),
                                    CSUUID("AB373CBD-5960-4F49-8BDB-2B548D6B1D6B"),
                                    CSUUID("699744BD-2872-4D79-9942-589486BBC72A"),
                                    CSUUID("2F5F7FBD-674D-4F46-9D57-85EC7C893575"),
                                    CSUUID("A77248BE-10FE-4D9C-8838-321EDD7BBE6A"),
                                    CSUUID("BF4E63BE-5396-447A-916D-2CA1EF21E110"),
                                    CSUUID("4E090DBF-1C0B-4134-B8BD-C95DD9EC62EA"),
                                    CSUUID("09AC96BF-775C-4CA3-9533-169F6F24FFF6"),
                                    CSUUID("4415F2BF-79D3-4B22-BDA8-03A82943E4BA"),
                                    CSUUID("98D2A7C0-9F88-43D1-B955-3A67BB673FDA"),
                                    CSUUID("A37EEEC0-2497-4B43-BE79-ADA2A41240D1"),
                                    CSUUID("E9D7C3C1-B2F9-4C39-87DB-5FCED6BC7F60"),
                                    CSUUID("D4DF6FC2-96FE-494F-B26F-B9AE62DA9ED0"),
                                    CSUUID("6A1379C2-D913-4850-B3BC-CAC01CEF623E"),
                                    CSUUID("062FC1C2-E28E-418C-AA25-F8FAFDAF850B"),
                                    CSUUID("52C2C1C3-A86F-48A0-954D-41D70D67C6D9"),
                                    CSUUID("026C5EC4-A6D8-4B1F-B140-A18FC9C2A901"),
                                    CSUUID("01315FC4-4050-4F98-BBD8-1C490EFD287C"),
                                    CSUUID("EB01E8C4-3A7A-4C4F-8110-1143DE91AFBA"),
                                    CSUUID("A12813C5-8178-48A5-977C-60CE80F57564"),
                                    CSUUID("460565C5-B9BE-4DE9-AC78-E19584C6441B"),
                                    CSUUID("2A0C6EC7-D7DD-4951-AFC5-B07705DF573A"),
                                    CSUUID("90AD81C7-D084-46E6-B0B9-F26602FC4861"),
                                    CSUUID("B99FBDC7-518E-4127-93AD-B7D205572523"),
                                    CSUUID("7B840DC8-370F-431E-B747-999B2304928D"),
                                    CSUUID("F5F214C8-BAD7-4E75-8E1A-C0BE0F781A93"),
                                    CSUUID("DF2339C8-3AD6-4781-B0E0-20CDE395C75B"),
                                    CSUUID("C3D63CC8-643F-4E55-951B-10E7C51BCE95"),
                                    CSUUID("9C35B6C8-4A19-4686-8200-6A4C79423032"),
                                    CSUUID("08B9D3C8-3C1A-4225-9618-96DA733602C1"),
                                    CSUUID("248DC5C9-7FD1-42EF-A8A1-0A4AE4D325BC"),
                                    CSUUID("73F9F2C9-6AC9-4FD9-92AB-EEBADCD9D787"),
                                    CSUUID("FF3FF3CA-740E-4DB8-8994-91B894B49B28"),
                                    CSUUID("49643ECB-202D-42DF-98A9-EA650AD73B07"),
                                    CSUUID("DF652DCC-12C9-43A5-884D-08D5DCB620AD"),
                                    CSUUID("4FA053CC-648F-4B0A-AE7E-94BA9B3A9C81"),
                                    CSUUID("1A5154CC-70E8-4079-A90D-E39A6D4D35C6"),
                                    CSUUID("BC6F91CC-4416-405C-85B8-2422AF7EF948"),
                                    CSUUID("843F92CC-70A3-4F5F-8AF2-904696D3DA8F"),
                                    CSUUID("C547EFCC-0526-4FCB-909D-16D69F4D86A0"),
                                    CSUUID("6DAFB0CD-EC37-49B4-82F2-917DA7E5E2B4"),
                                    CSUUID("3574CECD-30BF-4525-8FA0-D3746CE5F0EE"),
                                    CSUUID("043332CE-A275-4D3A-B7A0-502C81465EB4"),
                                    CSUUID("49B832CE-669E-41A6-8EDC-BEBC262F23E9"),
                                    CSUUID("6AD538CE-D352-4675-A5AD-D9FD14505E37"),
                                    CSUUID("07DF38CE-B9E0-4824-B951-9E42BE60F508"),
                                    CSUUID("78085ECE-EA93-4D9F-8523-6750A593C3C4"),
                                    CSUUID("DF2B62CE-0442-4118-ACC9-935D03061FF5"),
                                    CSUUID("1187E8CE-FF52-4019-AB30-B7A911196A6A"),
                                    CSUUID("247E16CF-7105-4EF7-BD0E-D4A267CD1A0C"),
                                    CSUUID("EE236CCF-C491-4BBF-9EAF-CAFC6FDCC03D"),
                                    CSUUID("0B3EBCCF-15C5-4F6D-A7E8-630F1DAF4F31"),
                                    CSUUID("0B04CECF-EDA2-4261-A5A4-6A49870CBF45"),
                                    CSUUID("756612D0-4B6F-41B0-B162-2E25447CA7B0"),
                                    CSUUID("7E1E77D0-C470-4517-91A3-179947455D19"),
                                    CSUUID("2E39A5D0-1B1C-459D-9689-067C630656FD"),
                                    CSUUID("0352FDD0-D7B9-404F-A466-0A1C780A3059"),
                                    CSUUID("E88703D1-8DA7-4B3A-922C-6FBA48A971E4"),
                                    CSUUID("1DA432D1-B984-4A2A-93FE-46A1C34DF4B0"),
                                    CSUUID("7703A1D1-0540-42D9-B36C-0A86499B302A"),
                                    CSUUID("91E8BFD1-3EC2-4B55-A7DC-CA5F0CC2245B"),
                                    CSUUID("E7BCDBD1-AEA9-4F04-9803-1B80F82DB322"),
                                    CSUUID("56998DD2-54FB-4838-8669-458C3B798545"),
                                    CSUUID("738B91D2-31EC-4263-A54A-AF2E0758212C"),
                                    CSUUID("3CF8AFD2-007B-4C94-B4DF-5ACB137DB1A6"),
                                    CSUUID("F6CDD5D2-E8C9-4B7A-BF4D-253E532B91BA"),
                                    CSUUID("3971F6D2-2CCD-48F3-8000-789FE2F1EC87"),
                                    CSUUID("C36212D3-B1EB-430C-8C57-DCB1D107AF21"),
                                    CSUUID("21CB0AD4-5D90-4C79-9622-F46F00709477"),
                                    CSUUID("18D139D4-243B-4040-8764-2B4AC207CE49"),
                                    CSUUID("EC6858D4-EB49-478B-B697-72AA06044723"),
                                    CSUUID("DBD308D5-4714-4F64-B41F-0CC6E2849CEF"),
                                    CSUUID("2F46B4D5-775D-4CE8-A459-9A599BFCE924"),
                                    CSUUID("63B101D6-2B77-4864-9697-0BBF630906B0"),
                                    CSUUID("75331ED6-0B76-43F0-AA21-913453E709E2"),
                                    CSUUID("25C851D6-9DCA-4654-B674-23B94BECDD3C"),
                                    CSUUID("6755FDD6-DE94-4C4F-9F1A-F7978E739CDB"),
                                    CSUUID("ED2A32D7-2E4F-4E09-A93F-EB5F9FE62CEA"),
                                    CSUUID("F1D967D7-932A-4FBD-B7CF-EEEA18A291D1"),
                                    CSUUID("8C1CD3D7-9984-4D4E-9C17-4049B5B127EA"),
                                    CSUUID("FD9344D8-DB83-40F9-A9BB-B3B957DFB8F1"),
                                    CSUUID("BB76DBD8-1E4D-4D9B-A1BB-E6039E8E08CF"),
                                    CSUUID("130411D9-8840-41D1-823C-A6204B26EFAB"),
                                    CSUUID("64B161D9-9C71-4824-ABC9-34FF3DF671B8"),
                                    CSUUID("290B6ED9-7E1F-49C5-8B3D-02B0FABAAA0E"),
                                    CSUUID("6600BCD9-55CA-48EB-A5A2-C4C35F4A22D1"),
                                    CSUUID("253B31DA-5123-467A-8F5B-81D47F71DB5B"),
                                    CSUUID("F00013DB-01DC-4C58-A493-B5D394B2BB8E"),
                                    CSUUID("98BE41DB-2F75-40AD-BE46-9DAE4D97061F"),
                                    CSUUID("07768DDB-50AF-4095-8152-9F0EF759B3F9"),
                                    CSUUID("8ECAB5DB-120B-4C12-B94C-35120876D38C"),
                                    CSUUID("B598EFDB-BDA8-4D6C-8D2D-9FA302015250"),
                                    CSUUID("0A90F4DB-A5C7-4664-8315-1858D855459D"),
                                    CSUUID("10BB03DC-A196-4DAA-B04D-DA6B81F20CB7"),
                                    CSUUID("2A4F07DC-2169-45BA-8B4D-0A207B6B221C"),
                                    CSUUID("C4CA6CDC-02A4-4CF0-A987-94C170F396FD"),
                                    CSUUID("08AB96DC-B5AE-445B-A9A0-D02B7F7DF51E"),
                                    CSUUID("D72C11DD-7096-4BE1-86D2-B033F6C5EE3E"),
                                    CSUUID("AE6D0EDE-0E8F-49C9-A578-F918B5B0A4EF"),
                                    CSUUID("576CABDE-23B0-4397-B050-A0CAE65A41A0"),
                                    CSUUID("84E3C9DE-586F-4AED-A427-105FE8033728"),
                                    CSUUID("B375D7DE-441A-4886-A76C-A5601823D50C"),
                                    CSUUID("4FC505DF-B2BC-48D9-8777-45FD7598F33D"),
                                    CSUUID("F5183BDF-5E56-4F19-93D9-AAEBCE3AB0C4"),
                                    CSUUID("0E6DADDF-A071-41C7-AC65-1BF5BDF7A697"),
                                    CSUUID("A2361CE0-0E26-4D3D-B04D-DFB5917ED771"),
                                    CSUUID("96AC83E0-94F9-4441-8F57-75357C7E21E3"),
                                    CSUUID("B73C8AE0-97C9-4FB4-A7E3-056E407370E0"),
                                    CSUUID("08B637E1-0A77-41B4-9B94-BD1F490E1179"),
                                    CSUUID("7CB675E1-E655-4499-889F-F3459A866A46"),
                                    CSUUID("128515E2-A2B6-47F6-BF43-4036F6BEE753"),
                                    CSUUID("169851E2-B8E1-492A-96EF-0B03D56560D7"),
                                    CSUUID("BBAF75E2-BF7A-4BD7-9841-8EF450CFCAD1"),
                                    CSUUID("B2BA8DE2-24D0-46E8-8FE4-4CC7A93DC814"),
                                    CSUUID("9F29EDE2-49D0-4B5D-97C0-081FB70E3F35"),
                                    CSUUID("D319EFE2-FB38-4B2D-B0EF-1BA47100265E"),
                                    CSUUID("1DCC9EE3-D6E2-4C32-9227-71109EB4675D"),
                                    CSUUID("5CB558E4-AAE8-46F2-9B65-69BDBEBCD230"),
                                    CSUUID("D74F63E4-3F3C-4A08-8C1F-75EDF6C3C553"),
                                    CSUUID("05587BE4-FCC7-40DA-B336-E0D82A580F73"),
                                    CSUUID("B76907E6-B77B-487D-8199-18BC00ED2E7D"),
                                    CSUUID("289257E7-D7FA-4846-8E72-3F7B4707C5C0"),
                                    CSUUID("6BA6D1E7-10C4-4CDB-AF0F-A837B72B846E"),
                                    CSUUID("C5FE05E9-954F-43B4-96D8-575834DB774D"),
                                    CSUUID("6FB727E9-B762-4054-A677-F556B0660393"),
                                    CSUUID("7E775DE9-314B-4DF3-9190-600C5E387F90"),
                                    CSUUID("E7D194E9-EA00-44FA-928A-668E1207C02B"),
                                    CSUUID("D29BBAE9-4A69-4093-ABD4-163097B8FD06"),
                                    CSUUID("15E6C3E9-0BDC-4876-94F8-705C7107AFA8"),
                                    CSUUID("371A04EA-E099-4F87-87A4-5AB3347EB1F4"),
                                    CSUUID("B11CA6EB-2EF3-47C7-8214-7C0DC6A339E9"),
                                    CSUUID("5CBCD2EB-3991-44C3-93CC-5AC15D221754"),
                                    CSUUID("91E9A3EC-3E62-4839-A0B4-4A3BF633CC78"),
                                    CSUUID("5715AAEC-6982-44DC-93A1-7763150BEEF8"),
                                    CSUUID("287C23ED-F115-4BC2-8F79-26E9A03E6DB7"),
                                    CSUUID("D7CE9AED-F2D5-4545-944B-0AE11DDA15EF"),
                                    CSUUID("A1FEA3ED-1590-41D6-A56E-95D4EE0C4F16"),
                                    CSUUID("EBF5CCEE-9AA8-4F40-94FC-CB17BF74FE03"),
                                    CSUUID("1569E3EE-1445-4E0E-9CFD-B22928DAB72F"),
                                    CSUUID("02DE27EF-AA8A-48CD-8FBC-0DEEAE8FD409"),
                                    CSUUID("040C40EF-F9FF-4130-A478-B45D72C7D041"),
                                    CSUUID("C1A0D5EF-9EA9-45A1-A607-3FF11CD06514"),
                                    CSUUID("FEFBECEF-BB08-4751-8BAF-3E02924211E0"),
                                    CSUUID("51B1A2F0-85C5-460E-8D5E-C3D995AFF12F"),
                                    CSUUID("4630BFF0-FE6B-4952-A7D9-A04381116A4D"),
                                    CSUUID("C8D8DEF0-5EB3-44ED-8888-634254DD3589"),
                                    CSUUID("6FDFE0F0-FAF5-4C10-869F-7EC545844111"),
                                    CSUUID("4B9341F1-9199-4B7A-8813-DE979C656368"),
                                    CSUUID("50F573F1-E3A6-4789-BE3A-3A460F96F4A7"),
                                    CSUUID("81031FF2-E29E-4FEF-8CE9-177C8C2A79FA"),
                                    CSUUID("3D0C1FF2-769C-4F83-AC96-91EC4DCC65DB"),
                                    CSUUID("D8CA41F2-58C2-4D6C-A351-ADFC46CF091A"),
                                    CSUUID("A473F3F2-2092-4C99-962E-F79960BA9706"),
                                    CSUUID("DF732EF3-67B5-4E05-B33E-CD73832F9617"),
                                    CSUUID("CD6E30F3-4A38-4360-BF98-A6620709FADD"),
                                    CSUUID("E76CC3F3-E505-4CDC-85D4-2004F87F7823"),
                                    CSUUID("C4DF0AF4-5D39-469D-82F4-4DCC2FC66F0B"),
                                    CSUUID("4BFED3F5-A032-4752-8023-2A34CE409905"),
                                    CSUUID("12F1FEF5-0B6D-4310-AD74-0FF4025E3A48"),
                                    CSUUID("447570F6-1272-4C25-BCD5-FFF6368E518A"),
                                    CSUUID("23758CF6-18BB-4974-9C91-E0C3FB1105C3"),
                                    CSUUID("73441BF7-603F-410D-BCB1-FA58098111FE"),
                                    CSUUID("D58EB1F8-D33A-4BB4-BA7A-0DCF510444E8"),
                                    CSUUID("271E61F9-F273-4F63-9980-BE6D44167D72"),
                                    CSUUID("F7208CF9-95D2-4603-9283-5E927E1D500B"),
                                    CSUUID("BAFE40FA-73A1-49D3-9859-314BC51BCBDC"),
                                    CSUUID("34AAFAFA-A1F8-4A7D-A58D-E29435260AB2"),
                                    CSUUID("F073FFFA-B076-48F8-9502-73BAB95B106C"),
                                    CSUUID("666C22FB-6C01-4044-BD63-09167588CC8B"),
                                    CSUUID("78DD74FB-F32A-41CC-A6A3-3806A3FEC0BC"),
                                    CSUUID("BF52BCFB-1F7D-4F5A-8B30-14B32F6CB96C"),
                                    CSUUID("B6233CFC-1116-478A-8D3F-9E7C02EE3364"),
                                    CSUUID("B58E01FD-850D-4653-811D-DE191BFAED1C"),
                                    CSUUID("C4F41EFD-E1E1-4DF3-8413-A9F51F31B992"),
                                    CSUUID("EBC292FD-6E6E-4475-8E1C-7ED66F859393"),
                                    CSUUID("390D06FE-76D4-4725-8F49-2EF64011232E"),
                                    CSUUID("A5E927FE-9BE9-466E-88C7-2DB90B4C9519"),
                                    CSUUID("FDE656FE-6031-4CC7-8384-F7D4144AA04F"),
                                    CSUUID("18D164FE-04D0-4CBF-8CC2-EB739BE710AB"),
                                    CSUUID("5F0BC8FE-BFC4-42DF-A14D-8F0751D13CC8"),
                                    CSUUID("727F33FF-9649-4FA3-BE2D-6C57BAFF9AB0"),
                                    CSUUID("4C9937FF-5A18-4C48-B01A-1BB688432A95"),
                                    CSUUID("54D5A5FF-2567-4737-A47F-8C309F13E994"),
                                    CSUUID("4D34AFFF-E50A-4CF8-84FB-D56C0D9614C1"),
                                    CSUUID("78A642CF-C6BF-4E53-A369-17952CA9681C"),
                                    CSUUID("DE22D1C7-ED8C-4625-902D-D3E15D36AD35"),
                                    CSUUID("9886225D-F1C0-4FC9-9CD1-0C3D1BC0F0EF"),
                                    CSUUID("9FE8CF03-8328-4597-8694-44E4AF76D658"),
                                    CSUUID("C5235F3D-C8CC-4FEE-913C-F5FCAD75012F"),
                                    CSUUID("A51F6653-AAE6-45EF-864C-C42263DBF77B"),
                                    CSUUID("0C9EA7F2-303D-4A40-8258-3B42DF3EC745"),
                                    CSUUID("0C6E419C-068E-4CA7-B9A6-F670DC533AE5"),
                                    CSUUID("107B297B-7E24-4481-99B7-7C232A5EB0CE"),
                                    CSUUID("E614A0F2-DE72-4170-B757-4914F7D1881C"),
                                    CSUUID("3A436AE6-1369-421A-A1D5-834CB41F6A11"),
                                    CSUUID("23CE490A-AA6F-4BC2-A1A1-8B22521AF381"),
                                    CSUUID("F456F517-EA65-4921-9017-6ECEAAE81ACC"),
                                    CSUUID("717AD99E-B3FF-4D26-83B2-E2281AAC8194"),
                                    CSUUID("A0A8E760-B910-42D0-87D2-E165041DA467"),
                                    CSUUID("DEFB3E0F-A64E-4CFB-AE9D-A97E3BA61F22")
                                ]
                                ]
                            }
                        }
                    }
                }
            },

            {
                "$unwind": "$AccountingFilters"
            },


            {
                "$group": {
                    "_id": {
                        "Year": "$BudgetAllocation.Year",
                        "Month": "$BudgetAllocation.Month",
                        "LedgerAccountId": "$AccountingFilters.LedgerAccountId",
                        "EmployerId": "$BudgetAllocation.EmployerId",
                        "EstablishmentId": "$BudgetAllocation.EstablishmentId",
                        "DepartmentId": "$BudgetAllocation.DepartmentId",
                        "CostCenterId": "$BudgetAllocation.CostCenterId",
                        "AccountingItemId": "$BudgetAllocation.AccountingItemId",
                        "ValueClassId": "$BudgetAllocation.ValueClassId",
                        "CarrierLevelId": "$BudgetAllocation.CarrierLevelId",
                        "FunctionId": "$BudgetAllocation.FunctionId",
                        "EmployeeId": "$BudgetAllocation.EmployeeId",
                        "Type": "$BudgetAllocation.Type",
                        "GradePositionCode": "$BudgetAllocation.Grade.PositionCode",
                        "GradeId": "$BudgetAllocation.Grade._id",
                        "GradeStart": "$BudgetAllocation.Grade.Start",
                        "GradeEnd": "$BudgetAllocation.Grade.End",
                        "DismissalDate": "$BudgetAllocation.DismissalDate",
                        ManagerName: "$ManagerName",
                        SimulationName: "$SimulationManagementName",
                    },
                    "Situation": {
                        "$first": "$BudgetAllocation.Situation"
                    },
                    "Value": {
                        "$sum": "$BudgetAllocation.AccountingFilters.Money.Value"
                    }
                }
            },

            {
                "$lookup": {
                    "from": "Employer",
                    "localField": "_id.EmployerId",
                    "foreignField": "_id",
                    "as": "Employer"
                }
            },

            {
                "$lookup": {
                    "from": "Establishment",
                    "localField": "_id.EstablishmentId",
                    "foreignField": "_id",
                    "as": "Establishment"
                }
            },
            {
                "$lookup": {
                    "from": "Department",
                    "localField": "_id.DepartmentId",
                    "foreignField": "_id",
                    "as": "Department"
                }
            },
            {
                "$lookup": {
                    "from": "CostCenter",
                    "localField": "_id.CostCenterId",
                    "foreignField": "_id",
                    "as": "CostCenter"
                }
            },
            {
                "$lookup": {
                    "from": "AccountingItem",
                    "localField": "_id.AccountingItemId",
                    "foreignField": "_id",
                    "as": "AccountingItem"
                }
            },
            {
                "$lookup": {
                    "from": "ValueClass",
                    "localField": "_id.ValueClassId",
                    "foreignField": "_id",
                    "as": "ValueClass"
                }
            },
            {
                "$lookup": {
                    "from": "CarrierLevel",
                    "localField": "_id.CarrierLevelId",
                    "foreignField": "_id",
                    "as": "CarrierLevel"
                }
            },
            {
                "$lookup": {
                    "from": "Function",
                    "localField": "_id.FunctionId",
                    "foreignField": "_id",
                    "as": "Function"
                }
            },
            {
                "$lookup": {
                    "from": "Employee",
                    "let": {
                        "employeeId": "$_id.EmployeeId"
                    },
                    "pipeline": [{
                        "$match": {
                            "$expr": {
                                "$eq": ["$_id", "$$employeeId"]
                            }
                        }
                    }, {
                        "$lookup": {
                            "from": "Person",
                            "let": {
                                "personId": "$PersonId"
                            },
                            "pipeline": [{
                                "$match": {
                                    "$expr": {
                                        "$eq": ["$_id", "$$personId"]
                                    }
                                }
                            }, {
                                "$limit": 1
                            }
                            ],
                            "as": "Person"
                        }
                    }, {
                        "$limit": 1
                    }
                    ],
                    "as": "Employee"
                }
            },
            {
                "$lookup": {
                    "from": "LedgerAccount",
                    "localField": "_id.LedgerAccountId",
                    "foreignField": "_id",
                    "as": "LedgerAccount"
                }
            },

            {
                "$project": {
                    "_id": 0,

                    ManagerName: "$_id.ManagerName",
                    SimulationName: "$_id.SimulationName",


                    //            "EmployerId": "$_id.EmployerId",
                    //            "EstablishmentId": "$_id.EstablishmentId",
                    //            "DepartmentId": "$_id.DepartmentId",
                    //            "CostCenterId": "$_id.CostCenterId",
                    //            "AccountingItemId": "$_id.AccountingItemId",
                    //            "ValueClassId": "$_id.ValueClassId",
                    //            "CarrierLevelId": "$_id.CarrierLevelId",
                    //            "FunctionId": "$_id.FunctionId",
                    //            "EmployeeId": "$_id.EmployeeId",
                    //            "LedgerAccountId": "$_id.LedgerAccountId",

                    "EmployerRegistration": {
                        "$first": "$Employer.Identification.Number"
                    },
                    "EmployerRegistrationMasked": {
                        "$first": "$Employer.Identification.Masked"
                    },
                    "Employer": {
                        "$first": "$Employer.Name"
                    },
                    "Establishment": {
                        "$first": "$Establishment.BusinessName"
                    },
                    "EstablishmentRegistration": {
                        "$first": "$Establishment.Identification.Number"
                    },
                    "EstablishmentRegistrationMasked": {
                        "$first": "$Establishment.Identification.Masked"
                    },
                    "Department": {
                        "$first": "$Department.Name"
                    },
                    "CostCenterCode": {
                        "$first": "$CostCenter.Code"
                    },
                    "CostCenter": {
                        "$first": "$CostCenter.Name"
                    },
                    "AccountingItemCode": {
                        "$first": "$AccountingItem.Number"
                    },
                    "AccountingItem": {
                        "$first": "$AccountingItem.Name"
                    },
                    "AccountingValueClassCode": {
                        "$first": "$ValueClass.Number"
                    },
                    "AccountingValueClass": {
                        "$first": "$ValueClass.Name"
                    },
                    "CarrierLevel": {
                        "$first": "$CarrierLevel.Name"
                    },
                    "Function": {
                        "$first": "$Function.Name"
                    },
                    "PersonId": {
                        "$first": "$Employee.PersonId"
                    },
                    "Registration": {
                        "$first": "$Employee.Registration"
                    },
                    "AdmissionDate": {
                        "$cond": {
                            "if": {
                                "$eq": ["$_id.Type", 2]
                            },
                            "then": "$_id.GradeStart",
                            "else": {
                                "$first": "$Employee.Admission.Date"
                            }
                        }
                    },
                    "DismissalDate": {
                        "$cond": {
                            "if": {
                                "$eq": ["$_id.Type", 2]
                            },
                            "then": "$_id.GradeEnd",
                            "else": "$_id.DismissalDate"
                        }
                    },
                    "LedgerAccountCode": {
                        "$first": "$LedgerAccount.Code"
                    },
                    "LedgerAccountName": {
                        "$first": "$LedgerAccount.Name"
                    },
                    "Name": {
                        "$cond": {
                            "if": {
                                "$eq": ["$_id.Type", 2]
                            },
                            "then": "Vaga",
                            "else": {
                                "$first": {
                                    "$first": "$Employee.Person.Name"
                                }
                            }
                        }
                    },
                    "Type": "$_id.Type",
                    "PositionNumber": "$_id.GradePositionCode",
                    "Values": { $toDouble: "$Values" },
                    "GradeId": "$_id.GradeId",
                    "PackageName": "Gente"
                }
            }


        ]

    )
.toArray();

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
    var directory = 'C:\\Projetos'; // Defina o caminho do diretório
    var filePath = path.join(directory, 'PacoteGente.csv'); // Cria o caminho completo do arquivo
    // Salva o CSV no diretório especificado
    fs.writeFileSync(filePath, csv);
    print('CSV salvo com sucesso no arquivo');
}
else {
    print("Result is Empty");
}
