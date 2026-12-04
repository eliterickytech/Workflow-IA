# Sinais de atencao no plano e no shape da query

## Use quando

- Explain confiavel mostra `COLLSCAN`, sort bloqueante/em memoria, `FETCH` relevante ou baixa seletividade;
- documentos/chaves examinados sao muito maiores que `nReturned`;
- codigo mostra leitura redundante, `$in`/`Skip` altos ou pipeline reduz volume tarde.

## Principio

Esses sinais orientam investigacao; nao possuem threshold universal. A severidade depende do volume, frequencia, contrato funcional e evidencia atual.

## Sinais relevantes

Quando confirmados:

- `COLLSCAN` em workload onde seletividade/indexacao e material;
- sort bloqueante/em memoria;
- `FETCH` excessivo ou documento inteiro sem necessidade confirmada;
- `IXSCAN` pouco seletivo;
- examinados muito acima de `nReturned`;
- `CountAsync`/`CountDocuments` dentro de loop;
- leitura redundante apos escrita;
- `$unwind`/joins/stages bloqueantes antes de reduzir volume;
- `$sort` herdado pela ramificacao de count sem necessidade;
- `$in` ou `Skip` altos quando o custo for material;
- filtro de soft delete ausente **somente** quando profile/codigo/requisito confirmar que ele e obrigatorio.

## Nao conclua automaticamente

Nao transforme a presenca isolada de um sinal em `CORRECAO NECESSARIA`. Confirme impacto e intencao antes do veredito.

`FETCH` isolado nao e falha: ele pode ser parte normal de um plano que usa indice e ainda precisa materializar documentos. So trate como finding quando o volume/custo observado e os campos necessarios tornarem esse fetch material. Nao afirme que um indice novo eliminara `FETCH` sem evidencia de consulta coberta ou Explain que sustente a afirmacao.

## Proporcionalidade

Um plano pode ter sinais tecnicamente melhoraveis sem representar um problema material. Calibre o finding pelo contexto conhecido:

- latencia/carga observada versus expectativa informada;
- volume atual e crescimento concreto esperado;
- frequencia/concurrency quando relevante;
- diferenca entre trabalho observado e resultado necessario.

Se a query atende confortavelmente ao requisito conhecido e nao ha risco concreto de escala, nao transforme `FETCH`, um indice nao cobrindo todos os predicados ou uma reducao possivel de `keysExamined/docsExamined` em `ATENCAO` por si so. Otimizacao teorica nao e automaticamente recomendacao.

Isso nao reduz severidade de bug funcional, seguranca ou consistencia confirmados.
