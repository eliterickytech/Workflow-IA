# Strings, regex e collation

## Use quando

- a query usa igualdade textual, `Contains`, `StartsWith`, `EndsWith` ou regex;
- existe `ToLower`/`ToUpper` aplicado ao campo;
- a recomendacao depende de collation ou comparacao case-insensitive;
- texto fornecido pelo usuario e incorporado a regex.

## Principio

Operacoes de string parecidas no codigo podem produzir shapes e aderencia a indice diferentes. Antes de concluir sobre uso de indice, preserve a semantica funcional e confirme a traducao do driver quando ela for material e estiver disponivel de forma simples.

## Evidencia util

Quando material:

- tipo real de comparacao: igualdade, prefixo, sufixo, substring ou regex;
- shape atual da regex, incluindo ancora de prefixo quando confirmada;
- collation efetiva da operacao e do indice;
- traducao atual do MongoDB.Driver quando houver ambiguidade;
- Explain apenas sobre shape confiavel.

## Guardrails

- Regex case-sensitive com prefixo literal ancorado pode restringir melhor a busca; regex sem prefixo, `Contains` e `EndsWith` tendem a exigir varredura mais ampla.
- `$regex` case-insensitive nao deve ser tratado como automaticamente compativel com indice case-insensitive/collation.
- `ToLower`/`ToUpper` sobre o campo pode prejudicar aderencia ao indice; nao reescreva automaticamente sem confirmar semantica e suporte da versao do driver.
- Se texto do usuario representar literal, preserve essa intencao e escape metacaracteres antes de construir regex.
- Teste que comprova busca parcial/`contains` nao prova, sozinho, que metacaracteres sejam sintaxe funcional de regex. Se essa diferenca puder mudar a recomendacao, confirme a intencao antes do veredito.
- Nao pule diretamente para text search/Atlas Search ou outra tecnologia. Primeiro confirme semantica, shape e custo do caminho atual; alternativa de tecnologia so entra quando houver inadequacao material sustentada e requisito compativel.

## Nao conclua automaticamente

Sem collation efetiva, traducao confiavel e, quando necessario, Explain real, classifique compatibilidade com indice como **nao confirmada**, e nao como incompatibilidade provada.
