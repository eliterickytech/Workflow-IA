# Auditoria documental do codigo

Execute da raiz do Workflow AI:

```powershell
dotnet run --project src/scripts-utils/documentation-audit
dotnet run --project src/scripts-utils/documentation-audit -- --output data/workflowai/out/RIC-282/documentation-audit
```

O programa le os seis checkouts do produto no diretorio irmao `hr-peoplebudget`: library, management, worker, worker-formulator, worker-product e migrations. Le tambem `src/backend` para o inventario de endpoints. Repositorio ausente interrompe a execucao. Pastas de testes, binarios e dependencias ficam fora.

Sobrescreve os catalogos 02, 05 e 06 em `docs/peoplebudget/database` e `docs/documentacao-tecnica/catalogo-de-endpoints.md`. O inventario JSON fica em `storage/documentation-audit`, ou no caminho de `--output`.

A analise Roslyn le declaracoes sintaticas. O catalogo de indices considera somente `Indexes/MongoIndexCreation.cs` e distingue database pelo metodo que o inicializa. O catalogo de campos registra propriedades publicas, atributos, comentarios XML e heranca encontrada. Classes homonimas de repositorios diferentes permanecem identificadas por namespace e fonte.

O resultado nao executa serializers, class maps ou codigo de negocio. Campos, records posicionais, propriedades geradas e mapeamentos dinamicos podem exigir verificacao manual. Uma classe em Entities pode ser subdocumento. Endpoint declarado nao comprova autorizacao ou funcionamento. Indice declarado nao comprova aplicacao em cliente.

Revise o diff e as fontes indicadas antes de publicar e reindexar. Os guias funcionais e as decisoes de vocabulario permanecem editados separadamente; nao sao sobrescritos pelo gerador.
