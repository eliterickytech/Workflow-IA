# Aggregations criticas: joins e stages bloqueantes

## Use quando

- pipeline sobre collection relevante contem `$lookup`, `$graphLookup`, `$group`, `$sort`, `$facet` ou `$unwind`;
- paginacao/limit aparece somente depois de stages potencialmente caros;
- `totalCount` compartilha stages que so parecem necessarios para a ramificacao de dados;
- o sort depende de campo produzido por join.

## Principio

Em aggregation, reduzir o volume tarde demais nao elimina o custo dos stages anteriores. Avalie primeiro cardinalidade de entrada, fan-out de joins e stages bloqueantes antes de detalhes secundarios.

## Evidencia util

Quando material:

- volume da collection raiz e da collection relacionada;
- campo estrangeiro, significado do relacionamento e fan-out real/esperado do `$lookup`;
- ordem real dos stages;
- documentos de entrada e grupos resultantes quando `$group` for relevante;
- crescimento potencial de acumuladores `$push`/`$addToSet`;
- Explain do pipeline real quando shape confiavel.

## Guardrails

- Em `$lookup` simples cujo `foreignField` seja `_id`, nao consulte os indices da collection estrangeira **apenas** para confirmar `_id_`; o indice de `_id` e um invariante padrao do MongoDB. Priorize volume de entrada, fan-out e stages posteriores.
- Consulte `collection-indexes` da collection estrangeira quando o lookup usar outro campo, pipeline com filtros/sort, collation ou quando algum outro indice puder mudar materialmente o diagnostico. Em `foreignField` diferente de `_id`, verifique se ha indice utilizavel nesse caminho quando performance do join for material.
- Sort por campo produzido por `$lookup`/`$graphLookup` nao e atendido diretamente por indice da collection raiz.
- `limit`/paginacao tardios nao protegem o custo de `$lookup`, `$group`, `$sort` ou `$unwind` anteriores.
- Se `$lookup` existe apenas para filtro/sort da ramificacao `data`, avalie se `totalCount` esta herdando joins/stages desnecessarios.
- Documento inteiro retornado apos join pode indicar overfetch, mas so trate como problema funcional se o contrato de retorno sustentar isso.
- `$group` com `$push`/`$addToSet` merece atencao ao crescimento do acumulador; ele so vira finding forte quando volume/grupo justificarem.
- Zero documentos apos `$lookup`/`$unwind` confirma ausencia de correspondencia no cenario executado, mas nao prova relacionamento incorreto. Antes de trocar `localField`/`foreignField`, confirme significado dos campos por codigo/schema/mapping e, se necessario, sample live pequeno/read-only.
- Um `$project` que cria aliases consumidos por stages seguintes nao e redundante isoladamente. So recomende remove-lo como refatoracao se tambem ajustar as referencias downstream e se isso realmente simplificar o pipeline; nao venda a remocao como ganho de performance sem evidencia.

## Nao conclua automaticamente

Sem metricas confiaveis, nao afirme spill ou estouro de memoria. Classifique como risco dependente do volume e do Explain real.
