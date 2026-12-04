# Opcoes de execucao e consistencia

## Use quando

- a query depende de `readConcern`, `readPreference`, sessao/transacao ou causal consistency;
- aparecem `hint`, `maxTime`, `allowDiskUse`, `batchSize` ou `comment`;
- leitura ocorre logo apos escrita e a garantia de consistencia pode mudar a recomendacao.

## Principio

Configuracao observada no codigo nao e necessariamente a opcao efetiva do comando. Client, database, collection, sessao e wrappers podem aplicar defaults ou overrides.

## Evidencia util

Registre sempre a fonte e separe:

- opcoes observadas estaticamente;
- opcoes confirmadas no comando/runtime;
- requisito funcional de consistencia;
- garantia de read-your-writes quando material.

## Guardrails

- Ausencia da opcao no metodo significa **nao observada**, nao necessariamente ausente em runtime.
- `hint`, timeout e `allowDiskUse` nao comprovam ganho por si so; avalie resultado operacional/plano quando material.
- Nao recomende `readPreference`/`readConcern` sem preservar o requisito de consistencia.
- Chamadas sequenciais em C# nao provam read-your-writes; verifique sessao, causal consistency, transacao e preferencia de leitura quando isso importar.
- Nunca exponha `comment`, hints ou valores de opcao que carreguem identificadores/dados sensiveis; use apenas shape sanitizado.

## Classificacao do requisito

Quando necessario, descreva o requisito como `unknown`, `eventual`, `read-your-writes`, `majority`, `snapshot` ou `linearizable`. Sem evidencia funcional suficiente, use `unknown`.
