# Query coberta como candidata, nao como objetivo automatico

## Use quando

- o Explain confiavel mostra `FETCH` com custo material;
- filtro, sort e projecao conhecidos permitem avaliar cobertura;
- ampliar um indice existente ou propor um novo indice esta em discussao.

## Principio

Uma query so e coberta quando o plano consegue responder filtro, sort e campos retornados pelo indice, sem buscar os documentos. Cobertura pode reduzir fetch e transferencia, mas nao justifica aumentar um indice sem beneficio material comprovado.

## Evidencia util

Quando a cobertura puder mudar a decisao:

- shape real e projecao efetiva, incluindo o tratamento de `_id`;
- indice e plano usados;
- presenca e custo material de `FETCH` no cenario representativo;
- campos retornados e necessidade funcional de cada um;
- multikey, collation, `null`/missing e outros fatores que possam impedir cobertura;
- frequencia de leitura, volume retornado e custo adicional de escrita/storage do candidato.

## Guardrails

- Um indice conter os campos do filtro nao torna a query coberta; projecao e sort tambem fazem parte do shape.
- `_id` retornado implicitamente impede cobertura quando nao pertence ao indice candidato. So proponha exclui-lo se o contrato funcional permitir.
- Indice multikey pode cobrir alguns shapes, mas projetar o proprio array ou usar operadores incompativeis pode exigir `FETCH`; confirme pelo plano.
- Nao inclua campos grandes ou numerosos no indice apenas para perseguir cobertura.
- Nao prometa eliminar `FETCH` sem Explain do shape confiavel ou outra evidencia equivalente do plano.
- Mesmo com cobertura tecnicamente possivel, compare sobreposicao, tamanho do indice e custo de escrita.

## Conclusao

Trate cobertura como propriedade verificavel de um candidato. Sem custo de fetch material e beneficio proporcional, nao recomende alterar indice ou projecao apenas para obter uma query coberta.