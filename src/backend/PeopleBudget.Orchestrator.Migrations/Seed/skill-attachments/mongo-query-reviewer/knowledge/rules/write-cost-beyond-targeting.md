# Custo de escrita alem do targeting

## Use quando

- `DeleteMany`, `UpdateMany`, `BulkWrite`, upsert em lote ou escrita sobre muitos documentos;
- `DeleteMany` usa filtro vazio, amplo, pouco seletivo ou sem indice aderente;
- o diagnostico corre risco de concluir esta otimizado apenas porque o filtro usa indice;
- ha varios indices na collection ou alto volume afetado.

## Principio

Bom `keysExamined/docsExamined` mede eficiencia de localizacao. Nao mede sozinho o custo da escrita nem torna uma delecao massiva operacionalmente segura.

## Evidencia minima

Use o baseline ja obrigatorio e, quando material:

- operacao e conjunto estimado de documentos afetados;
- seletividade/aderencia do filtro;
- quantidade e natureza dos indices atuais;
- Explain apenas para a parte de localizacao, quando util;
- contexto de concorrencia/janela operacional quando a escrita for massiva.

## Riscos a considerar

Quando sustentados pela evidencia:

- manutencao de chaves de indice;
- bytes/documentos modificados;
- pressao de storage/CPU;
- concorrencia com workload online;
- necessidade de estrategia operacional para grande volume.

## Delecao massiva

Para delecoes de alto volume, avalie quando material:

- estimativa do volume;
- estrategia de lotes/particionamento;
- observabilidade;
- concorrencia;
- janela operacional;
- idempotencia;
- necessidade de validacao do time responsavel.

## Nao conclua automaticamente

Nao declare oplog/replicacao, quantidade de indices ou storage como causa sem evidencia. Nao recomende remover indice automaticamente. Se custo de escrita for apenas hipotese, classifique como risco a validar.
