# Paginacao e custo de contagem

## Use quando

- paginacao executa `Count()` separado + busca paginada;
- pipeline usa `$facet` para `data` + `count`;
- `totalCount` herda `$sort`, `$lookup`, `$unwind` ou projecoes que nao parecem necessarias;
- total exato pode repetir trabalho significativo.

## Principio

A paginacao pode executar duas operacoes materialmente semelhantes ou fazer a ramificacao de count herdar trabalho que so e necessario para os dados. Isso nao e automaticamente problema; depende do volume, seletividade, frequencia e necessidade funcional do total exato.

## Evidencia util

- implementacao real do wrapper de paginacao quando acessivel; se o profile apontar codigo compartilhado e o wrapper for material, resolva-o ali de forma direcionada antes de criar finding;
- se `Count()` e fetch usam o mesmo filtro;
- stages herdados pela ramificacao de count;
- Explain de cada operacao/ramificacao apenas quando material;
- necessidade funcional de total exato.

## Guardrails

- Nao trate `$facet` ou `Count()` separado como anti-pattern universal.
- Nao conclua sobre ordenacao, `Count()`, `Skip/Take` ou shape final apenas pela chamada do wrapper quando a implementacao material ainda puder ser inspecionada.
- Se joins/sort/projecoes so participam da ramificacao `data`, avalie se o count pode evita-los sem alterar semantica.
- `limit` tardio nao reduz o custo de stages bloqueantes ja executados.

## Recomendacoes

Se o custo duplicado for material, considere alternativas somente apos confirmar a necessidade do total e o comportamento real da paginacao.
