# Semantica de `null`, missing e nullable

## Use quando

- filtro compara campo com `null` ou usa `.HasValue`/`.Value`;
- diferenca entre BSON `null`, campo ausente e valor default do CLR altera o resultado esperado;
- indice partial/sparse depende da presenca do campo.

## Principio

`null`, campo ausente, array vazio e valores default como `Guid.Empty`, `0` e `false` sao estados diferentes. Preserve essa distincao antes de propor filtros equivalentes.

## Evidencia util

Quando material:

- intencao funcional: aceitar `null`, missing ou ambos;
- shape real do filtro quando a traducao estiver ambigua;
- documentacao MongoDB quando a semantica for decisiva;
- indice partial/sparse atual, se envolvido;
- versao do MongoDB quando comportamento de `null`/`undefined` puder importar.

## Guardrails

- Igualdade com `null` pode abranger `null` e missing; `$exists: true` significa campo presente, inclusive quando o valor e `null`.
- Para distinguir somente BSON `null` presente, nao cite apenas `$exists`; a condicao precisa preservar explicitamente presenca e valor.
- Nao substitua `.HasValue`, `.Value`, `== null`, `!= null` ou coalescencia sem preservar documentos ausentes e comportamento funcional.
- Partial/sparse index so deve ser recomendado quando o predicado da query for compativel com o filtro/propriedade do indice.

## Nao conclua automaticamente

Sem comando BSON/traducao atual confiavel, descreva o comportamento de missing como esperado/documentado quando aplicavel, nao como comportamento atual confirmado da aplicacao.
