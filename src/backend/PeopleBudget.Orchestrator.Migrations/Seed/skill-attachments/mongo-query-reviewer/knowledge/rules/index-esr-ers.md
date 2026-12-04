# Decisao de indice: ESR, ERS e range

## Use quando

- a query combina Equality, Sort e Range;
- a recomendacao de indice depende da ordem entre sort e range;
- existe duvida entre atender sort pelo indice ou priorizar range muito seletivo.

## Principio

Nao aplique ESR mecanicamente. Primeiro classifique os campos como Equality, Sort e Range e so entao compare candidatos com base em seletividade, custo de sort e plano real quando material.

## Estrategias

- `ESR` (`Equality  Sort  Range`): prefira quando evitar sort bloqueante/em memoria for prioritario ou a seletividade do range nao estiver comprovada.
- `ERS` (`Equality  Range  Sort`): use somente quando o range for comprovadamente muito seletivo e o conjunto reduzido tornar aceitavel um sort nao atendido diretamente pelo indice.
- `nao aplicavel`: quando nao houver simultaneamente sort e range.

## Guardrails

- Campos de igualdade vem antes dos demais; sua ordem relativa nao precisa ser escolhida por seletividade.
- Em `ERS`, declare explicitamente que sort apos o range normalmente nao e atendido diretamente pelo indice.
- Se o campo de sort for deliberadamente omitido, chame a alternativa de `ER`, nao `ERS`.
- Para esta decisao, trate `$gt`, `$gte`, `$lt`, `$lte`, `$ne`, `$nin` e `$regex` como range.
- `$in` combinado com sort depende de cardinalidade e versao; `200+` e apenas sinal conservador de atencao, nao mudanca de comportamento automaticamente confirmada.

## Evidencia util

Quando a escolha puder mudar a recomendacao:

- igualdade;
- sort e direcao;
- range;
- cardinalidade do `$in`;
- seletividade do range;
- limite/paginacao;
- custo do sort;
- indices existentes;
- metricas dos candidatos via Explain confiavel.

## Saida recomendada

Use uma secao `## Decisao de indice` e escolha somente uma das conclusoes:

- `Nao recomendar indice.`
- `Recomendacao de indice preliminar.`
- `Recomendacao de indice.`

Sem seletividade/custo de sort sustentados por evidencia, mantenha ESR/ERS como preliminar.
