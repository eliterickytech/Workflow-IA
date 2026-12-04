# Expansao de cardinalidade com `$unwind`

## Use quando

- pipeline contem `$unwind`;
- arrays podem possuir varios elementos;
- filtros seletivos aparecem depois da expansao;
- volume intermediario pode dominar o custo.

## Risco

`$unwind` pode multiplicar documentos intermediarios. O custo depende da cardinalidade real do array e da ordem dos stages.

## Nao conclua automaticamente

Nao mova `$match` para antes do `$unwind` sem confirmar que a semantica permanece equivalente. Predicados sobre elementos do array podem exigir a expansao ou outro operador.

## Evidencia util

Quando material:

- ordem real do pipeline;
- filtros que podem ser aplicados antes da expansao sem alterar semantica;
- cardinalidade/tamanho dos arrays apenas se isso puder mudar a conclusao;
- Explain do pipeline real, se shape confiavel.

## Recomendacoes

Prefira reduzir o conjunto antes da expansao quando semanticamente seguro. Considere `$elemMatch`, filtros sobre array ou reordenacao apenas quando preservarem a intencao funcional.
