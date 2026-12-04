# Convencoes de modelagem e consulta

Revisao: 18/10/2026. Base: codigo dos checkouts locais. Estas convencoes nao substituem o mapeamento de cada entidade nem uma verificacao do ambiente.

## Database e isolamento

TenantInformation deriva o nome do database como tenant{TenantIdApp sem hifens}. O database peoplebudget concentra controle e integracao. Antes de consultar, confirme ambiente, tenant e database. O projeto do Workflow AI e um escopo de conhecimento; nao substitui o isolamento de tenant do produto.

## Identificadores e serializers

GuidSerializationProvider, em hr-peoplebudget-library/src/HR.PeopleBudget.Library.MongoDb/SerializationProviders/GuidSerializationProvider.cs, configura GuidRepresentation.CSharpLegacy. Campos declarados Guid seguem esse serializer quando registrado no host. Nome terminado em Id nao comprova tipo Guid; consulte o tipo C# e os atributos.

Em mongosh ou Studio 3T, preserve a representacao BSON efetiva. String, UUID standard e UUID legacy nao sao intercambiaveis. Nao monte filtros por id apenas pelo texto exibido.

## Heranca e campos nao persistidos

Entity declara Id, Active, DateCreated e DateUpdated. Propriedades de validacao e eventos tem atributos de exclusao de serializacao. EntityHRPlatform acrescenta dados da integracao. O [catalogo auditado](05-campos-e-indices-auditados.md) mostra propriedades, bases e atributos encontrados.

Nem toda classe herda de Entity. Antes de adicionar Active: true, confirme a existencia do campo. Use esse filtro para documentos ativos quando aplicavel; historico e auditoria podem exigir outro recorte.

Tipo C# nao descreve todo o BSON. Atributos, convencoes e class maps podem excluir, renomear e transformar campos. Propriedade somente leitura tambem precisa ser confrontada com o serializer. A analise sintatica nao executa essa configuracao.

## Historico, referencias e denormalizacao

Classes History representam versoes e nao devem ser somadas a entidades atuais para responder volume de negocio. Ids indicam referencias resolvidas pela aplicacao; o MongoDB nao impoe chave estrangeira. Os [diagramas](03-er-visao-geral.md) registram uma visao funcional, sem comprovar cardinalidade.

Subdocumentos podem repetir nome, codigo e estrutura da origem. Antes de alterar uma referencia, confira o comando e o processamento que propagam a mudanca. Classe em Entities pode ser estrutura auxiliar em vez de colecao independente.

## Filas, controle e retencao

Colecoes de processamento, mensagens e ids de trabalho podem ter TTL. Consulte CreateIndexModel e ExpireAfter no [catalogo](05-campos-e-indices-auditados.md). Nao generalize um prazo para todos os nomes com o mesmo prefixo.

Indice TTL declarado nao comprova aplicacao no cliente. Ausencia de documento transitorio nao comprova que o processamento nunca ocorreu. Para resultado de negocio, prefira entidade final e evidencias de execucao.

## Status e discriminadores

O [catalogo de enumeradores](06-enumeradores-auditados.md) transcreve nomes e valores do codigo. Confirme serializacao antes de usar valor numerico ou textual em filtro. Prefixo E nao comprova enum persistido como inteiro.

## Indices e eficiencia

O criador de indices declara 140 combinacoes nome/database: 135 de tenant e 5 de controle. Isso nao representa todas as colecoes possiveis. Repositorios genericos podem persistir entidades sem indice especifico. Veja [diferencas do catalogo](07-diferencas-do-catalogo.md).

Antes de recomendar indice, confira filtros, ordenacao, seletividade e indices existentes. Use plano de execucao e medicoes comparaveis. Uma execucao mais rapida nao garante melhoria. Registre consulta, parametros sanitizados, ambiente e amostras de antes/depois; preserve igualdade dos resultados.

## Limites

Este levantamento nao le dados de clientes nem aplica indices ao produto. Nomes e propriedades vem do codigo atual; regras funcionais preservadas nos guias precisam ser confrontadas com o caso de uso. Sem entidade correspondente, informamos somente o que a declaracao de indice comprova.
