# Coalescencia de `$sort` e `$limit`

## Use quando

- uma aggregation ordena muitos documentos e retorna apenas os primeiros N;
- `$sort` e `$limit` estao adjacentes ou existe proposta de aproxima-los;
- custo de sort ou memoria e material para o cenario.

## Principio

Quando `$sort` e seguido por `$limit` de forma compativel, o otimizador pode manter apenas os N melhores resultados durante a ordenacao. A presenca desse padrao pode significar que a otimizacao ja existe; mover stages so e valido se preservar o conjunto e a ordem dos resultados.

## Evidencia util

- pipeline real e dependencias entre stages;
- Explain confiavel que mostre o plano otimizado quando a decisao depender dele;
- quantidade de documentos antes do sort, valor de N e volume retornado;
- indice capaz de atender a ordenacao, quando aplicavel;
- semantica dos stages entre `$sort` e `$limit`.

## Guardrails

- `$sort` seguido por `$limit` nao e finding por si so; pode ser exatamente o shape desejado.
- Nao afirme coalescencia efetiva apenas pela aparencia do codigo quando o Explain for material.
- Nao mova `$limit` antes de `$match`, `$unwind`, `$group`, `$lookup`, `$project` ou outro stage se isso puder mudar quais documentos chegam ao resultado.
- Um `$project` pode criar ou remover o campo de ordenacao; analise dependencias antes de reordenar.
- Top-N reduz o trabalho de ordenacao, mas nao elimina o custo de stages anteriores nem prova que o sort atende ao SLA.
- Nao atribua spill ou pressao de memoria sem metricas confiaveis.

## Conclusao

Primeiro verifique se top-N ja esta efetivamente aplicado. So recomende reordenacao quando houver beneficio material e equivalencia semantica demonstravel.