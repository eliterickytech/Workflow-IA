# Contagem, estimativa e teste de existencia

## Use quando

- codigo usa `EstimatedDocumentCount`, `CountDocuments`, `CountAsync` ou equivalente;
- a intencao e apenas saber se existe pelo menos um documento;
- contagem filtrada e substituida por estimativa de collection.

## Principio

Contagem exata, estimativa do total da collection e teste de existencia sao operacoes com objetivos diferentes. Nao substitua uma pela outra apenas por performance.

## Guardrails

- `EstimatedDocumentCount` serve para total aproximado da collection sem filtro; nao substitui contagem filtrada.
- Para existencia, prefira operacao que pare no primeiro resultado (`AnyAsync` ou consulta limitada a um documento) quando o driver/abstracao permitir e a semantica for equivalente.
- `CountDocuments`/`CountAsync` dentro de loop e sinal forte de multiplicidade e deve ser combinado com a regra de N+1 quando aplicavel.

## Evidencia util

- intencao funcional: total exato, total aproximado ou existencia;
- filtro efetivo;
- frequencia/multiplicidade somente quando material.

## Nao conclua automaticamente

Nao troque uma contagem exata por aproximacao sem autorizacao funcional.
