# Sobreposicao e possivel redundancia de indices

## Use quando

- a recomendacao cogita criar novo indice;
- dois indices tem prefixos muito semelhantes;
- ha preocupacao com custo de escrita/storage/manutencao;
- a collection possui muitos indices e isso pode ser material para o workload.

## Principio

Um indice cujo key pattern parece prefixo de outro pode ser **candidato** a redundancia, mas key pattern e quantidade de indices sozinhos nao bastam para decidir remocao.

## Antes de chamar de redundante

Compare, quando aplicavel:

- `unique`;
- `partialFilterExpression`;
- `sparse`;
- collation;
- TTL;
- wildcard/text/geo;
- direcao e necessidade de sort;
- multikey;
- shard key;
- workloads sazonais ou especificos que dependam daquele indice.

## Limiar de atencao

Mais de 12 indices pode ser tratado como **sinal operacional de atencao**, nao como limite tecnico. Use-o apenas para justificar revisao de sobreposicao/custo, nunca para recomendar remocao automatica.

## Regra de seguranca

Use o termo `candidato a redundancia` enquanto nao houver evidencia suficiente do workload. O reviewer e read-only e nunca deve executar `dropIndex`.

## Recomendacoes

Antes de sugerir novo indice, verifique se um indice existente ja atende prefixo/ordenacao necessaria. Antes de sugerir remocao, exija evidencia mais ampla do que a query atual.
## Relacao com seletividade e partial index

Se um novo indice completo parece se sobrepor fortemente aos existentes, avalie se um partial index poderia reduzir materialmente storage/manutencao **somente** quando houver predicado estavel e recorrente. Carregue `partial-index-candidate.md` nesse caso. Nao use partial para contornar sobreposicao sem confirmar seletividade e compatibilidade do workload.
