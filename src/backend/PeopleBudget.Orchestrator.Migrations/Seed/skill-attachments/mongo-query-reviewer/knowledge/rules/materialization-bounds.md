# Materializacao, limite e contrato de retorno

## Use quando

- query materializa muitos documentos sem `limit`/paginacao aparente;
- `ToList`/`ToListAsync` ocorre antes de reduzir o conjunto;
- existe duvida se o metodo deve realmente retornar todos os resultados.

## Principio

Materializacao sem limite nao e automaticamente erro. A severidade depende do contrato funcional e do volume esperado.

## Calibracao

- Com alto volume confirmado e sem limite funcional, trate materializacao irrestrita como problema material.
- Se a intencao estiver explicitamente em `GetAll*`, `ListAll*`, `FindAll*` ou contrato equivalente, nao crie finding apenas por ausencia de limit; avalie o volume e a finalidade.
- Sem intencao explicita de retornar tudo, mantenha no maximo uma atencao de `limite nao confirmado` ate validar contrato e cardinalidade.
- Materializacao sincrona (`ToList`) dentro de fluxo assincrono e um finding independente do limite.

## Evidencia util

- contrato/caller;
- volume live e referencia de producao quando disponiveis;
- filtros/projecao;
- momento da materializacao no fluxo.

## Nao conclua automaticamente

Nao imponha paginacao a metodos cujo contrato exige todos os dados. Da mesma forma, nao trate nome do metodo sozinho como prova suficiente quando caller/teste indicar comportamento diferente.
