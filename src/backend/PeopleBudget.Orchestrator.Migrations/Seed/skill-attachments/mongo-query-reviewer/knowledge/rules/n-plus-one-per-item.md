# N+1 por operacao MongoDB per-item

## Use quando

- o mesmo acesso MongoDB e executado uma vez por item de uma colecao/loop;
- a multiplicidade de execucao e deterministica e proporcional ao numero de itens;
- existe possibilidade semantica de consultar ou escrever em lote.

## Principio

Quando uma operacao MongoDB e executada `per-item`, o custo total cresce com a quantidade de itens mesmo que cada operacao isolada seja barata.

## Evidencia util

- loop/caller que determina a multiplicidade;
- numero esperado de itens quando material;
- shape da operacao repetida;
- possibilidade funcional de usar `$in`, bulk ou outra operacao em lote sem alterar semantica.

## Diagnostico seguro

Se a multiplicidade `per-item` estiver confirmada no codigo, trate o padrao N+1 como deterministico. A severidade operacional ainda depende de quantidade de itens, frequencia e custo de cada operacao.

## Recomendacoes

Quando a semantica permitir, prefira consolidar a leitura/escrita em lote. Nao force batching se ele alterar ordenacao, atomicidade, isolamento ou comportamento funcional esperado.
