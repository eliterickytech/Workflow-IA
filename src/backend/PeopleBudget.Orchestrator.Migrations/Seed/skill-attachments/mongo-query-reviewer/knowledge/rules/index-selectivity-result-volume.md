# Indice, seletividade e volume retornado

## Use quando

- ha indice aparentemente compativel, mas a query continua pesada;
- `$in` possui muitos valores;
- filtros tem baixa cardinalidade;
- a consulta retorna parcela relevante da collection.

## Principio

Ter `IXSCAN` nao significa que o custo seja baixo. Se o filtro precisa retornar muitos documentos, o volume de leitura/fetch pode dominar mesmo com indice correto.

## Evidencia util

Quando material:

- documentos retornados;
- `keysExamined` e `docsExamined` via Explain confiavel;
- cardinalidade apenas dos campos que podem mudar a decisao;
- projecao e tamanho dos documentos quando relevantes.

## Nao conclua automaticamente

Nao recomende novo indice apenas porque a query e lenta. Se o resultado necessario e grande por definicao, outro indice pode ter beneficio marginal.

## Recomendacoes

Avalie reducao funcional do conjunto, projecao, pre-agregacao ou mudanca de fluxo somente quando o requisito permitir. Indice novo precisa demonstrar beneficio alem do indice atual. Antes de propor o key pattern, confira todos os predicados/sort materialmente relevantes; um campo pode ser omitido deliberadamente, mas a recomendacao deve explicar a omissao em vez de ignora-lo.

## Proporcionalidade da recomendacao

Mesmo quando um indice candidato parece tecnicamente melhor, recomende-o apenas se houver beneficio material provavel para o cenario conhecido. Query rapida, volume atual pequeno/moderado e expectativa atendida nao justificam indice adicional apenas para aperfeicoar o plano.

Crescimento futuro explicitamente esperado pode tornar a decisao relevante, mas nao substitui seletividade/Explain representativos quando eles forem necessarios para uma recomendacao definitiva.
