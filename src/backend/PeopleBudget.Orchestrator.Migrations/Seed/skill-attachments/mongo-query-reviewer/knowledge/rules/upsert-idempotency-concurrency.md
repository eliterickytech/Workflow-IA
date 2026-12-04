# Upsert, idempotencia e concorrencia

## Use quando

- operacao usa `upsert`;
- dois ou mais executores podem processar a mesma chave logica;
- duplicidade e risco funcional;
- filtro de upsert representa identidade de negocio.

## Principio

`upsert` por si so nao garante unicidade logica sob concorrencia. Se duas operacoes concorrentes nao encontram um documento e a colecao nao possui restricao compativel, duplicidade pode continuar possivel.

## Nao conclua automaticamente

Nao declare race condition apenas por existir `upsert`. Confirme se ha concorrencia material ou requisito de idempotencia.

## Evidencia util

- filtro efetivo do upsert;
- indice unique compativel com a chave logica, incluindo partial filter quando aplicavel;
- comportamento esperado para retries/duplicatas;
- padrao de concorrencia quando material.

## Recomendacoes

Se unicidade logica for requisito confirmado, prefira garanti-la no banco com indice unique compativel, alem da logica da aplicacao. Nao proponha indice unique sem confirmar a regra funcional e dados existentes.
