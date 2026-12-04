# Partial index como candidato

## Use quando

- uma recomendacao de novo indice envolve predicado estavel e recorrente, como estado logico, tipo, existencia ou subconjunto funcional;
- um indice completo incluiria muitos documentos que as queries alvo nunca precisam;
- custo de storage/manutencao do indice pode ser material;
- a escolha entre indice completo e partial depende da distribuicao dos dados.

## Principio

Partial index e uma alternativa para indexar somente o subconjunto de documentos que satisfaz um filtro. Ele so e util para a query quando o predicado da operacao for compativel com o `partialFilterExpression`.

Nao confunda **baixa cardinalidade** com **boa oportunidade de partial index**. O que importa para esta decisao e quanto o predicado recorrente reduz o conjunto indexado e se esse subconjunto representa de forma estavel o workload alvo.

## Evidencia util

Colete somente quando puder mudar a recomendacao:

- count total da collection;
- count do subconjunto que satisfaz o candidato a `partialFilterExpression`;
- proporcao aproximada coberta pelo filtro;
- frequencia/estabilidade do predicado nas queries relevantes, resolvida por codigo/callers/profile/workload;
- indices atuais e possivel sobreposicao;
- custo de escrita/storage quando material;
- Explain representativo da query alvo quando shape e parametros forem confiaveis.

Nao execute cardinalidade global de todos os campos por ritual. Um count filtrado do predicado candidato costuma responder melhor a pergunta de seletividade do partial.

## Guardrails

- Nao recomende partial index apenas porque existe `Active`, `Status`, soft delete, campo nullable ou campo de baixa cardinalidade.
- Nao recomende partial index se a query alvo nao implicar/for compativel com o filtro partial necessario para retornar resultados completos.
- Nao substitua automaticamente indice completo por partial: outros workloads podem consultar documentos fora do subconjunto.
- Nao trate reducao pequena do conjunto como beneficio material sem evidencia.
- Nao recomende `unique` + partial sem confirmar tambem a regra funcional de unicidade no subconjunto e os dados existentes.
- Nao execute DDL nem altere indices.

## Decisao

Use uma destas conclusoes:

- **Nao recomendar partial index:** filtro nao e estavel/recorrente, nao reduz materialmente o conjunto ou outros workloads exigem cobertura completa.
- **Partial index candidato / recomendacao preliminar:** a alternativa faz sentido, mas seletividade, workload ou plano ainda nao estao suficientemente confirmados.
- **Recomendacao de partial index:** compatibilidade funcional do filtro, reducao material do conjunto e evidencias de plano/workload necessarias estao suficientemente sustentadas.

A existencia desta rule nunca transforma partial index em preferencia automatica sobre indice completo.
