# Conhecimento de engenharia MongoDB  indice sob demanda

Este catalogo contem **heuristicas de engenharia**, nao vereditos automaticos.

Use-o somente depois de entender a query e coletar o baseline obrigatorio. Reconheca um padrao apenas quando houver sinais concretos no codigo/evidencia atual. Depois carregue **somente** a regra correspondente.

## Principio

> Conhecimento orienta a investigacao. Evidencia sustenta a conclusao.

Uma regra deste catalogo pode:

- sugerir quais riscos merecem atencao;
- indicar qual evidencia adicional pode mudar a decisao;
- lembrar falsos positivos comuns;
- evitar recomendacoes simplistas.

Uma regra deste catalogo **nao pode**:

- substituir indices/count/storage live;
- substituir Explain quando o plano real for material;
- substituir intencao funcional;
- transformar semelhanca com caso anterior em causa atual confirmada;
- justificar criacao/remocao de indice sem evidencia suficiente.

## Padroes disponiveis

| Sinal observado | Regra a carregar |
|---|---|
| Delete/Update/Bulk de muitos documentos ou `DeleteMany` amplo | `rules/write-cost-beyond-targeting.md` |
| `$unwind` ou expansao de arrays com risco de multiplicar o pipeline | `rules/unwind-cardinality-explosion.md` |
| `upsert` + concorrencia/idempotencia/chave logica | `rules/upsert-idempotency-concurrency.md` |
| Indice existe, mas seletividade/volume retornado pode dominar o custo | `rules/index-selectivity-result-volume.md` |
| Paginacao com `Count()` separado ou `$facet` para dados + total | `rules/pagination-count-cost.md` |
| Filtros em `null`, campo ausente ou `Exists` | `rules/null-missing-semantics.md` |
| Arrays/multikey, multiplos predicados ou compound index com caminhos de array | `rules/multikey-same-element.md` |
| Targeting aparentemente bom, mas latencia/custo continuam altos | `rules/good-targeting-storage-cost.md` |
| Novo indice sugerido, muitos indices ou prefixos muito parecidos | `rules/index-overlap-redundancy.md` |
| Igualdade textual, `Contains`, prefixo/sufixo, regex ou collation | `rules/string-regex-collation.md` |
| `$lookup`/`$graphLookup`/`$group`/`$sort`/`$facet` em pipeline relevante | `rules/aggregation-joins-blocking-stages.md` |
| Operacao MongoDB executada uma vez por item/loop | `rules/n-plus-one-per-item.md` |
| `readConcern`, `readPreference`, sessao/transacao, hint/timeout/allowDiskUse | `rules/execution-options-consistency.md` |
| Recomendacao de indice com Equality + Sort + Range | `rules/index-esr-ers.md` |
| Novo indice com predicado estavel/recorrente que pode excluir parte material da collection | `rules/partial-index-candidate.md` |
| Explain/shape mostra sinais como COLLSCAN, sort bloqueante, FETCH ou baixa seletividade | `rules/query-plan-red-flags.md` |
| Materializacao sem limite, `ToList` precoce ou contrato de retorno incerto | `rules/materialization-bounds.md` |
| `EstimatedDocumentCount`, `CountDocuments` ou intencao de existencia | `rules/count-existence-semantics.md` |
| `FETCH` material e candidato de indice/projecao que pode tornar a query coberta | `rules/covered-query-candidate.md` |
| `$exists: true` material e indice sparse pode alterar seletividade/custo | `rules/sparse-index-exists.md` |
| Aggregation com `$sort` + `$limit` e decisao sobre top-N/reordenacao | `rules/aggregation-top-n-sort.md` |
| `findOneAndUpdate`/`findAndModify` retorna documento aparentemente nao consumido | `rules/write-return-document-cost.md` |

## Economia

Se nenhum padrao acima for material para a revisao, nao carregue regras adicionais.

Se mais de um padrao for material, carregue apenas os arquivos correspondentes. Nao leia o catalogo inteiro por ritual.
